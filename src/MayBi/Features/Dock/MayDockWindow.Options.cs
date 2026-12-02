using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class MayDockWindow
{
    private readonly Button recentButton;
    private string recentArrowEdge="";
    private bool RecentAtStart=>SurfaceSettings.MayDockRecentDockSide=="Start";

    internal (bool Horizontal,int Segments,int Recent,double IconWidth,double IndicatorOpacity,double IndicatorWidth,double IndicatorHeight) DiagnosticPanelOptions()
    {
        if(!coordinator.Fixture)throw new InvalidOperationException();
        var tile=tiles.Values.FirstOrDefault(t=>t.Entry.Windows.Length>0);
        return(horizontal,SurfaceSettings.MayDockSegmented?(rail.Data as GeometryGroup)?.Children.Count??0:0,recentButton.Visibility==Visibility.Visible?1:0,tile?.ArtworkWidth??0,tile?.IndicatorOpacity??0,tile?.IndicatorWidth??0,tile?.IndicatorHeight??0);
    }
    internal bool DiagnosticRecentContinuity()
    {
        if(!coordinator.Fixture||!recentButton.IsVisible||recentLength<=0)return false;
        var glyph=recentButton.TranslatePoint(new(recentButton.ActualWidth/2,recentButton.ActualHeight/2),rail);
        double center=horizontal?glyph.X:glyph.Y,join=RecentAtStart?recentLength:railWidth-recentLength;
        if(RecentAtStart?center>=join:center<=join)return false;
        double bodyStart=RecentAtStart?recentLength:0,bodyEnd=RecentAtStart?railWidth:railWidth-recentLength;
        double start=RailContentStart();
        var neighbor=RecentNeighbor(start,bodyStart,bodyEnd);
        double target=neighbor==null?join:Math.Clamp(start+neighbor.Center,bodyStart+1,bodyEnd-1);
        var from=Math.Min(center,target)-1;var to=Math.Max(center,target)+1;
        for(double axis=from;axis<=to;axis+=.5)
            if(!rail.Data.FillContains(horizontal?new Point(axis,glyph.Y):new Point(glyph.X,axis)))return false;
        return true;
    }
    internal bool DiagnosticRecentClearOfTiles()
    {
        if(!coordinator.Fixture||!recentButton.IsVisible||recentButton.Content is not Visual glyph)return false;
        var glyphBounds=glyph.TransformToAncestor(surface).TransformBounds(VisualTreeHelper.GetDescendantBounds(glyph));
        return motionItems.Where(item=>item.Size>0).All(item=>
        {
            var tile=item.Element.TransformToAncestor(surface).TransformBounds(VisualTreeHelper.GetDescendantBounds(item.Element));
            var overlap=Rect.Intersect(glyphBounds,tile);
            return overlap.IsEmpty||overlap.Width<=0||overlap.Height<=0;
        });
    }
    internal (string? Count,int Windows,bool Halo,bool TopBadge) DiagnosticRichIndicator()
        =>coordinator.Fixture?tiles.Values.MaxBy(tile=>tile.Entry.Windows.Length)?.IndicatorPresentation??default:default;
    private Button CreateRecentArrow()
    {
        var button=CreateButton(Localization.Text("Recent files"),20,20);
        button.Margin=new(0);button.Visibility=Visibility.Collapsed;
        button.Click+=(_,_)=>RecentFilesMenu(button);
        button.GotKeyboardFocus+=(_,_)=>RefreshRecentFocus();button.LostKeyboardFocus+=(_,_)=>RefreshRecentFocus();
        button.PreviewMouseRightButtonUp+=(_,e)=>{var menu=new ContextMenu();menu.Items.Add(RecentPlacementMenu());menu.Items.Add(Menu("Hide recent files addon",()=>{SurfaceSettings.MayDockRecentFilesEnabled=false;app.ChangeSettings();}));PresentMenu(button,menu);e.Handled=true;};
        return button;
    }
    private void RefreshRecentFocus()=>UpdateMagnification(surface.IsMouseOver?System.Windows.Input.Mouse.GetPosition(line):null,invalidate:true);
    private void ConfigureRecentArrow()
    {
        var s=SurfaceSettings;
        recentButton.Visibility=s.MayDockRecentFilesEnabled&&s.MayDockRecentAddonEdge=="Dock"?Visibility.Visible:Visibility.Collapsed;
        string look=s.MayDockEdge+"/"+MayFinderAppearance.EffectiveStyle+"/"+Accessibility.HighContrast;
        if(look==recentArrowEdge)return;
        recentArrowEdge=look;
        recentButton.Content=RecentFilesArrowVisual.Create(s.MayDockEdge,15,MayFinderAppearance.Ink);
        SetTooltip(recentButton,Localization.Text("Recent files"));
    }
    private void PositionRecentArrow()
    {
        if(recentLength<=0)return;
        double depth=railCross*RecentFilesArrowVisual.DepthFraction;
        recentButton.Width=horizontal?recentLength:depth;recentButton.Height=horizontal?depth:recentLength;
        recentButton.HorizontalAlignment=horizontal?(RecentAtStart?HorizontalAlignment.Left:HorizontalAlignment.Right):HorizontalAlignment.Center;
        recentButton.VerticalAlignment=horizontal?VerticalAlignment.Center:(RecentAtStart?VerticalAlignment.Top:VerticalAlignment.Bottom);
    }
    private MenuItem RecentPlacementMenu()
    {
        var parent=new MenuItem{Header=Localization.Text("Recent arrow position")};
        var s=SurfaceSettings;
        void Add(string label,string edge,string? side=null)
        {
            var item=Menu(label,()=>{s.MayDockRecentAddonEdge=edge;if(side!=null)s.MayDockRecentDockSide=side;s.MayDockRecentFilesEnabled=true;app.ChangeSettings();});
            item.IsCheckable=true;item.IsChecked=s.MayDockRecentFilesEnabled&&s.MayDockRecentAddonEdge==edge&&(side==null||s.MayDockRecentDockSide==side);
            parent.Items.Add(item);
        }
        Add("Start of dock","Dock","Start");Add("End of dock","Dock","End");
        var separate=new MenuItem{Header=Localization.Text("Separate display edge")};
        parent.Items.Add(new Separator());parent.Items.Add(separate);
        foreach(string edge in DockPlacement.Edges)
        {
            var item=Menu(edge,()=>{s.MayDockRecentAddonEdge=edge;s.MayDockRecentFilesEnabled=true;app.ChangeSettings();});
            item.IsCheckable=true;item.IsChecked=s.MayDockRecentFilesEnabled&&s.MayDockRecentAddonEdge==edge;separate.Items.Add(item);
        }
        return parent;
    }
    private async void RecentFilesMenu(FrameworkElement anchor)
    {
        var menu=new ContextMenu{MaxHeight=480,MinWidth=220,MaxWidth=360};
        var heading=new MenuItem{Header=Localization.Text("Recent files"),IsEnabled=false};menu.Items.Add(heading);
        var loading=new MenuItem{Header=Localization.Text("Loading recent files…"),IsEnabled=false};menu.Items.Add(loading);PresentMenu(anchor,menu);
        if(coordinator.Fixture){loading.Header=Localization.Text("No recent local files.");return;}
        try
        {
            var files=await DockRecentFiles.ReadAsync();if(!menu.IsOpen)return;menu.Items.Remove(loading);
            if(files.Length==0)menu.Items.Add(new MenuItem{Header=Localization.Text("No recent local files."),IsEnabled=false});
            foreach(var file in files)
            {
                var selected=file;var row=new MenuItem{Header=file.Name.Length>48?file.Name[..45]+"…":file.Name,ToolTip=file.Target,Icon=Icons.Create("file-text",15,MayFinderAppearance.Ink)};
                row.Click+=(_,_)=>coordinator.Open(selected);menu.Items.Add(row);
            }
        }
        catch{if(menu.IsOpen)loading.Header=Localization.Text("Recent files could not be read.");}
    }
    private void UpdateSegmentedRail()
    {
        RailSlot[] slots=SurfaceSettings.MayDockSegmented?motionItems.Select(item=>new RailSlot(item.Center,item.Length,item.Size>0,
            ReferenceEquals(item.Element,separatorItem)||customDividers.Values.Contains(item.Element))).ToArray():[];
        rail.Data=CreateRailGeometry(SurfaceSettings,horizontal,railWidth,railCross,recentLength,RailContentStart(),slots);
    }
    internal readonly record struct RailSlot(double Center,double Length,bool Icon,bool Divider);

    internal static Geometry CreateRailGeometry(IMayDockSurfaceSettings settings,bool horizontal,double length,double cross,
        double recentLength,double contentStart,IReadOnlyList<RailSlot> slots)
    {
        if(!double.IsFinite(length)||!double.IsFinite(cross)||length<=0||cross<=0)return Geometry.Empty;

        bool atStart=settings.MayDockRecentDockSide=="Start";
        double segmentStart=0,bodyStart=atStart?recentLength:0,bodyEnd=atStart?length:length-recentLength;
        var group=new GeometryGroup{FillRule=FillRule.Nonzero};
        void Segment(double end)
        {
            double from=Math.Max(segmentStart,bodyStart),to=Math.Min(end,bodyEnd);
            if(to-from<2)return;
            var rect=horizontal?new Rect(from,.5,to-from,cross-1):new Rect(.5,from,cross-1,to-from);
            double radius=Math.Min(cross/2,settings.MayDockCornerRadius);
            Geometry segment=new RectangleGeometry(rect,radius,radius);
            if(recentLength>0&&(atStart?segmentStart==0:end==length))
                segment=new CombinedGeometry(GeometryCombineMode.Union,segment,
                    RecentFilesArrowVisual.Tail(horizontal,atStart,0,0,length,cross,recentLength,settings.MayDockCornerRadius));
            group.Children.Add(segment);
        }
        if(settings.MayDockSegmented)
        {
            double attachedThrough=atStart?bodyEnd:bodyStart;
            if(recentLength>0)
            {
                for(int index=0;index<slots.Count;index++)
                {
                    var slot=slots[atStart?index:slots.Count-1-index];
                    double center=contentStart+slot.Center,half=slot.Length/2;
                    if(!slot.Icon||center+half<=bodyStart||center-half>=bodyEnd)continue;
                    attachedThrough=center+(atStart?half:-half);
                    break;
                }
            }
            // A clipped divider at the viewport edge must not detach the arrow.
            foreach(var slot in slots)
            {
                if(!slot.Divider)continue;
                double gap=Math.Max(8,slot.Length),center=contentStart+slot.Center;
                double from=Math.Max(bodyStart,center-gap/2),to=Math.Min(bodyEnd,center+gap/2);
                if(to<=from)continue;
                if(recentLength>0&&(atStart?from<Math.Max(bodyStart+12,attachedThrough):to>Math.Min(bodyEnd-12,attachedThrough)))continue;
                if(to<=segmentStart)continue;
                Segment(Math.Max(from,segmentStart));segmentStart=to;
            }
        }
        Segment(length);group.Freeze();
        return group;
    }
    private double RailContentStart()
    {
        double axis=horizontal?Width:Height,offset=horizontal?scroll.HorizontalOffset:scroll.VerticalOffset;
        return (RecentAtStart?recentLength:0)+reserve-offset-(axis-railWidth)/2;
    }
    private DockMotionItem? RecentNeighbor(double start,double bodyStart,double bodyEnd)
    {
        for(int i=0;i<motionItems.Count;i++)
        {
            var item=motionItems[RecentAtStart?i:motionItems.Count-1-i];
            double center=start+item.Center,half=item.Length/2;
            if(item.Size>0&&center+half>bodyStart&&center-half<bodyEnd)return item;
        }
        return null;
    }
    private Rect AxisRect(double axis,double cross,double length,double depth)=>horizontal?new(axis,cross,length,depth):new(cross,axis,depth,length);
    private Geometry RecentTail(double axis,double cross,double length,double depth)
        =>RecentFilesArrowVisual.Tail(horizontal,RecentAtStart,axis,cross,length,depth,recentLength,SurfaceSettings.MayDockCornerRadius);
    private MenuItem PanelOptionsMenu()
    {
        var menu=new MenuItem{Header=Localization.Text("Dock layout and motion")};
        var edges=new MenuItem{Header=Localization.Text("Dock screen edge")};
        foreach(string edge in DockPlacement.Edges)
        {
            var selected=edge;var item=Menu(edge,()=>{SurfaceSettings.MayDockEdge=selected;app.ChangeSettings();});item.IsCheckable=true;item.IsChecked=SurfaceSettings.MayDockEdge==edge;edges.Items.Add(item);
        }
        menu.Items.Add(edges);
        void Toggle(string label,bool value,Action<bool> set){var item=new MenuItem{Header=Localization.Text(label),IsCheckable=true,IsChecked=value};item.Click+=(_,_)=>{set(item.IsChecked);app.ChangeSettings();};menu.Items.Add(item);}
        Toggle("Segmented dock",SurfaceSettings.MayDockSegmented,v=>SurfaceSettings.MayDockSegmented=v);
        Toggle("Recent files arrow addon",SurfaceSettings.MayDockRecentFilesEnabled,v=>SurfaceSettings.MayDockRecentFilesEnabled=v);
        menu.Items.Add(RecentPlacementMenu());
        Toggle("Preview folders on hover",SurfaceSettings.MayDockFolderHoverPreview,v=>SurfaceSettings.MayDockFolderHoverPreview=v);
        menu.Items.Add(Menu("Reset dock position",()=>{SurfaceSettings.MayDockOffsetX=SurfaceSettings.MayDockOffsetY=0;app.ChangeSettings();}));
        return menu;
    }
}
