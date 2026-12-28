using System.Linq;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// Page widths are stable reading/form widths, never the length of a live title
// or countdown. Height is measured from the current page at that finite width.
internal static class AdaptiveIslandLayout
{
    internal static double BodyWidth(string page,string route,int focusCount=1)=>page switch
    {
        "assistant"=>630,
        "voice"=>430,
        "commands"=>460,
        "classic"=>470,
        "focus"=>focusCount>1?430:310,
        "stopwatch"=>300,
        "status" or "mixer"=>430,
        "quick-access"=>route switch
        {
            ""=>360,
            "tools"=>340,
            "tools-record" or "tools-workspaces" or "tools-warnings" or "tools-activities"=>500,
            "tools-ocr" or "tools-note" or "tools-phone"=>430,
            _=>400
        },
        "weather"=>760,
        "calendar" or "clips" or "files"=>460,
        "notes" or "tasks" or "links"=>400,
        "access"=>400,
        _=>360
    };
    internal static double FitWidth(double requested,double available)=>Math.Min(Math.Max(1,available),Math.Max(1,requested));
    internal static double Width(double bodyWidth,double padding,double scale,double available)=>
        FitWidth(bodyWidth*scale+2*padding,available);
    internal static double Height(double content,double frame,double scale,double available,double closed)=>
        Math.Min(Math.Max(1,available),Math.Max(closed,Math.Max(184,Math.Ceiling(content*scale+frame))));
}

public sealed partial class OverlayWindow
{
    private readonly DispatcherTimer adaptiveResize=new(){Interval=TimeSpan.FromMilliseconds(140)};
    private bool sizingPanel;
    private double PanelHeightLimit
    {
        get
        {
            var screen=Native.ChooseScreen(app.Settings);
            double available=Math.Max(1,screen.WorkingArea.Height/Native.Scale(screen)-16);
            return HeightLimit(available);
        }
    }
    private double HeightLimit(double available)=>app.Settings.PanelAutoHeight?available:Math.Min(app.Settings.PanelMaxHeight,available);
    private string SizingPage=>assistantOpen?"assistant":commandOpen?"commands":classicMixerOpen?"mixer":
        !app.Settings.CompactLayout && hoverPanelWidget==null?"classic":
        activePage=="tools"?toolsMode:!app.Settings.CompactLayout && hoverPanelWidget!=null?PageFor(hoverPanelWidget):activePage;
    private void InitializeAdaptiveSizing()
    {
        // Actual content size changes include async source lists, validation,
        // expanded sections and edited notes. No polling or per-frame measuring.
        body.SizeChanged+=(_,_)=>
        {
            if(!sizingPanel && expanded && app.Settings.PanelAutoHeight){adaptiveResize.Stop();adaptiveResize.Start();}
        };
        adaptiveResize.Tick+=(_,_)=>
        {
            adaptiveResize.Stop();
            if(!expanded || !IsVisible || !app.Settings.PanelAutoHeight)return;
            double width=expandedWidth,height=expandedHeight;Dimensions(true);
            if(Math.Abs(width-expandedWidth)>.5 || Math.Abs(height-expandedHeight)>1)AnimatePanelSize();
        };
        Closed+=(_,_)=>adaptiveResize.Stop();
    }
    private double NavigationHeight()
    {
        double height=0;
        foreach(FrameworkElement child in body.Children)if(child!=compactPageHost && child.Visibility!=Visibility.Collapsed)
        {child.Measure(new Size(bodyWidth,double.PositiveInfinity));height+=child.DesiredSize.Height;}
        return height;
    }
    private double MeasurePanelContent(bool invalidate)
    {
        double height=0;var constraint=new Size(bodyWidth,double.PositiveInfinity);
        foreach(FrameworkElement child in body.Children)
        {
            if(child.Visibility==Visibility.Collapsed)continue;
            FrameworkElement measured=child;
            if(child==compactPageHost){if(!compactPages.TryGetValue(activePage,out var page))continue;measured=page;}
            if(invalidate)measured.InvalidateMeasure();measured.Measure(constraint);height+=measured.DesiredSize.Height;
        }
        return height;
    }
    private void SizeToolViewports()
    {
        double? navigation=null,heightLimit=null;
        foreach(UIElement child in toolsContent.Children)
        {
            if(child is not ScrollViewer viewport || viewport==clipboardScroll)continue;
            if(!app.Settings.PanelAutoHeight){viewport.MaxHeight=toolsMode=="files"?Math.Clamp((app.Settings.PanelMaxHeight-160)/app.Settings.PanelScale,84,380):Math.Clamp((app.Settings.PanelMaxHeight-180)/app.Settings.PanelScale,72,360);continue;}
            navigation??=app.Settings.CompactLayout?NavigationHeight():0;
            heightLimit??=PanelHeightLimit;
            double reserved=navigation.Value;
            foreach(FrameworkElement sibling in toolsContent.Children)if(sibling!=viewport)
            {sibling.Measure(new Size(bodyWidth,double.PositiveInfinity));reserved+=sibling.DesiredSize.Height;}
            viewport.MaxHeight=Math.Max(1,(heightLimit.Value-PanelFramePadding)/app.Settings.PanelScale-reserved-toolsContent.Margin.Top-toolsContent.Margin.Bottom);
        }
    }
    private void AnimatePanelSize()
    {
        if(!expanded)return;
        double duration=Math.Min(300,app.Settings.AnimationMs);
        motion.Go(surface,IslandSurface.SurfaceWidthProperty,expandedWidth,duration);
        motion.Go(surface,IslandSurface.SurfaceHeightProperty,expandedHeight,duration);
        motion.OnComplete(()=>{});
    }
    private void Dimensions(bool contentChanged=false)
    {
        if(sizingPanel)return;sizingPanel=true;
        try
        {
            UpdateAmbientMotion();var s=app.Settings;
            var screen=Native.ChooseScreen(s);double dpi=Native.Scale(screen);
            double screenHeight=Math.Max(1,screen.WorkingArea.Height/dpi-16);
            double availableWidth=Math.Max(1,screen.WorkingArea.Width/dpi-24),availableHeight=HeightLimit(screenHeight);
            if(!s.PanelAutoHeight && (assistantOpen || VoiceRoomOpen))availableHeight=screenHeight;
            double oldBodyWidth=bodyWidth;
            if(s.PanelAutoHeight)
            {
                string page=SizingPage;
                double preferred=AdaptiveIslandLayout.BodyWidth(page,quickAccessHost?.CurrentRoute??"",PanelWidgets.Count(w=>PageFor(w.Id)=="focus"));
                expandedWidth=assistantOpen?Math.Min(availableWidth,AssistantView.PanelSize(s).Width):AdaptiveIslandLayout.Width(preferred,s.PanelPadding,s.PanelScale,availableWidth);
                if(ShowLyricsLayout)expandedWidth=Math.Min(availableWidth,expandedWidth+280*s.PanelScale);
            }
            else expandedWidth=assistantOpen || VoiceRoomOpen?AssistantView.PanelSize(s,VoiceRoomOpen).Width:MediaLyricsLayout.Width(s,availableWidth,ShowLyricsLayout);
            // Specialized pages retain their preferred sizes, while the monitor
            // budget remains the final authority even below their own minimums.
            expandedWidth=AdaptiveIslandLayout.FitWidth(expandedWidth,availableWidth);
            bodyWidth=Math.Max(1,(expandedWidth-s.PanelPadding*2)/s.PanelScale);body.Width=bodyWidth;
            if(body.LayoutTransform is ScaleTransform scaling)scaling.ScaleX=scaling.ScaleY=s.PanelScale;
            else body.LayoutTransform=new ScaleTransform(s.PanelScale,s.PanelScale);
            if(Math.Abs(oldBodyWidth-bodyWidth)>.5)foreach(var reflow in bodyReflow)reflow();
            ArrangeMediaLyrics();SizeClipboardViewport();SizeWeatherViewport();SizeSystemViewport();SizeToolViewports();
            double pageBudget=Math.Max(1,(availableHeight-PanelFramePadding)/s.PanelScale);
            if(s.CompactLayout)pageBudget=Math.Max(1,pageBudget-NavigationHeight());
            quickAccessHost?.FitTo(bodyWidth,pageBudget);
            if(VoiceRoomOpen && compactPages.TryGetValue("voice",out var voice))voice.Height=double.NaN;
            if(mainNoteEditor!=null){mainNoteEditor.Height=s.PanelAutoHeight?double.NaN:136;mainNoteEditor.MinHeight=s.PanelAutoHeight?136:0;mainNoteEditor.MaxHeight=s.PanelAutoHeight?Math.Max(136,pageBudget-90):double.PositiveInfinity;}
            double desired=assistantOpen?AssistantView.PanelSize(s).Height:
                s.PanelAutoHeight?AdaptiveIslandLayout.Height(MeasurePanelContent(contentChanged),PanelFramePadding,s.PanelScale,availableHeight,s.Height):
                VoiceRoomOpen?AssistantView.PanelSize(s,true).Height:s.PanelMaxHeight;
            expandedHeight=Math.Min(availableHeight,Math.Max(s.Height,desired));
            scroll.Width=Math.Max(1,expandedWidth-s.PanelPadding*2);scroll.Height=Math.Max(0,expandedHeight-PanelFramePadding);scroll.Margin=new(0,PanelFramePadding==44?20:10,0,0);
            SizeVoiceViewport();
            // Grow the transparent HWND before animating its contour. Shrinking
            // the host during a return animation could clip the outgoing page.
            if(expanded){if(Width<WindowHostWidth)Width=WindowHostWidth;if(Height<HostHeight)Height=HostHeight;}
        }
        finally{sizingPanel=false;}
    }
}
