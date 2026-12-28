using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GlyphPath = System.Windows.Shapes.Path;

namespace MayBi;

internal static class DockPanelOptionsDiagnostics
{
    internal static async Task Run(App app,MayDockCoordinator manager,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!manager.Fixture)throw new InvalidOperationException();
        var s=app.Settings;var original=DockSavedLayoutPolicy.Capture(s);
        try
        {
            s.MayDockSegmented=true;s.MayDockRecentFilesEnabled=true;s.MayDockRecentDockSide="Center";s.MayDockSeparatorSize=20;s.MayDockZonePercent=70;
            s.MayDockRunningSizePercent=85;s.MayDockPinnedSizePercent=75;s.MayDockUtilitySizePercent=80;
            s.MayDockIndicatorStyle="Square";s.MayDockIndicatorThickness=4;s.MayDockIndicatorOpacity=65;
            s.MayDockEdge="Bottom";s.MayDockSeparateRunning=true;
            app.ChangeSettings();await Task.Delay(130);
            var joinedDock=manager.Dock!;
            check("Automatic pinned and running divider leaves one continuous Dock surface",
                joinedDock.TileCount>1&&joinedDock.DiagnosticPanelOptions().Segments==1);
            joinedDock.DiagnosticLook(true);StartVisualDiagnostics.Save(joinedDock,Path.Combine(directory,"maydock-continuous-running.png"));joinedDock.DiagnosticLook(false);
            s.MayDockDividers["utility:settings"]=MayDockDividerKind.LargeSpace;
            foreach(string edge in DockPlacement.Edges)
            {
                s.MayDockEdge=edge;s.MayDockOffsetX=edge is "Top" or "Bottom"?120:18;s.MayDockOffsetY=edge is "Left" or "Right"?100:12;
                app.ChangeSettings();await Task.Delay(130);var dock=manager.Dock!;var state=dock.DiagnosticPanelOptions();
                check("Dock options orient and segment the "+edge+" edge without escaping the work area",state.Horizontal==DockPlacement.Horizontal(edge)&&state.Segments>=2&&state.Recent==1&&dock.WorkPixels.Contains(dock.DesiredPixels));
                check("Dock running section size and indicator opacity apply on "+edge,state.IconWidth<=s.MayDockIconSize*.86&&Math.Abs(state.IndicatorOpacity-.65)<.001&&state.IndicatorWidth==state.IndicatorHeight);
                var arrows=Diagnostics.Descendants(dock).OfType<Button>().Where(button=>System.Windows.Automation.AutomationProperties.GetName(button)==Localization.Text("Recent files")).ToArray();
                var arrow=arrows.SingleOrDefault();
                check("Integrated Recent sits outside the scrollable app row and inside the Dock shape on "+edge,arrow!=null&&!HasAncestor<ScrollViewer>(arrow)&&MayFinderGlass.Contains(dock,arrow.TranslatePoint(new(arrow.ActualWidth/2,arrow.ActualHeight/2),dock)));
                check("Integrated Recent joins the rail continuously on "+edge,dock.DiagnosticRecentContinuity());
                dock.DiagnosticLook(true);StartVisualDiagnostics.Save(dock,Path.Combine(directory,"maydock-segmented-"+edge.ToLowerInvariant()+".png"));dock.DiagnosticLook(false);
            }
            await CheckRecent(app,manager,directory,check);
            s.MayDockEdge="Right";s.MayDockRecentDockSide="Center";s.MayDockZonePercent=20;
            s.MayDockPins.AddRange(Enumerable.Range(1,24).Select(index=>new Shortcut{Name=$"Overflow app {index}",Target=$@"C:\Fixture\Overflow{index}.exe"}));
            app.ChangeSettings();await Task.Delay(120);
            var narrowDock=manager.Dock!;
            var scroll=Diagnostics.Descendants(narrowDock).OfType<ScrollViewer>().Single();
            var centerArrow=Diagnostics.Descendants(narrowDock).OfType<Button>().Single(button=>System.Windows.Automation.AutomationProperties.GetName(button)==Localization.Text("Recent files"));
            var startOrigin=centerArrow.TranslatePoint(new(0,0),narrowDock);
            scroll.ScrollToEnd();await Task.Delay(80);var scrolledOrigin=centerArrow.TranslatePoint(new(0,0),narrowDock);
            check("The Recent lip stays integrated and stationary while the app viewport overflows and scrolls",narrowDock.DiagnosticRecentContinuity()&&startOrigin==scrolledOrigin&&(scroll.ScrollableHeight>0||scroll.ScrollableWidth>0));
            centerArrow.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            var recentMenu=centerArrow.ContextMenu;
            var popups=recentMenu?.CustomPopupPlacementCallback?.Invoke(new(300,110),new(centerArrow.ActualWidth,centerArrow.ActualHeight),new());
            check("Recent button activation opens the menu toward the workspace",centerArrow.Focusable&&recentMenu?.IsOpen==true&&popups is [{Point.X:<0}]);
            if(recentMenu!=null)recentMenu.IsOpen=false;
            narrowDock.DiagnosticLook(true);StartVisualDiagnostics.Save(narrowDock,Path.Combine(directory,"maydock-segmented-recent-overflow.png"));narrowDock.DiagnosticLook(false);
            s.MayDockIndicatorStyle="None";app.ChangeSettings();await Task.Delay(80);
            check("Hidden running indicator style removes the indicator without hiding running tiles",manager.Dock!.DiagnosticPanelOptions().IndicatorOpacity==0&&manager.Dock.TileCount>0);
            s.MayDockIndicatorStyle="Count";app.ChangeSettings();await Task.Delay(80);
            var counter=manager.Dock!.DiagnosticRichIndicator();
            check("Count running indicator shows the exact group size at the edge without a duplicate badge",counter.Windows>0&&counter.Count==counter.Windows.ToString()&&!counter.TopBadge&&!counter.Halo);
            s.MayDockIndicatorStyle="Halo";app.ChangeSettings();await Task.Delay(80);
            check("Halo running indicator surrounds the running tile and leaves no duplicate line",manager.Dock!.DiagnosticRichIndicator().Halo&&manager.Dock.DiagnosticPanelOptions().IndicatorOpacity==0);
            s.MayDockRecentFilesEnabled=false;s.MayDockSegmented=false;app.ChangeSettings();await Task.Delay(80);
            var disabled=manager.Dock!.DiagnosticPanelOptions();check("Disabling dock addons releases the arrow and segmented geometry",disabled.Recent==0&&disabled.Segments==0);
        }
        finally{MayDockDisplayProfilePolicy.Copy(original,s);app.ChangeSettings();}
    }
    internal static async Task RunRecentOnly(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode)throw new InvalidOperationException();
        var settings=app.Settings;
        settings.MayDockEnabled=true;
        settings.MayDockVisibility="Always";
        settings.MayDockRecentFilesEnabled=true;
        settings.MayDockSegmented=true;
        settings.MayDockDividers["utility:settings"]=MayDockDividerKind.LargeSpace;
        settings.MayDockPins=[
            new(){Name="Fixture folder",Target=@"C:\Fixture\Folder"},
            new(){Name="Fixture editor",Target=@"C:\Fixture\Editor.exe"},
            new(){Name="Fixture notes",Target=@"C:\Fixture\Notes.exe"}];
        settings.ReduceMotion=false;
        settings.EcoMode=false;
        settings.InteractionMotion="Subtle";
        app.ChangeSettings();
        using var manager=new MayDockCoordinator(app,true);
        manager.SetFixture([]);
        await CheckRecent(app,manager,directory,check,checkHover:true);
    }
    private static async Task CheckRecent(App app,MayDockCoordinator manager,string directory,Action<string,bool> check,bool checkHover=false)
    {
        var s=app.Settings;
        foreach(string side in new[]{"Center","Corner"})
        foreach(string edge in DockPlacement.Edges)
        {
            s.MayDockEdge=edge;s.MayDockRecentDockSide=side;app.ChangeSettings();await Task.Delay(100);
            var insetDock=manager.Dock!;
            var arrow=Diagnostics.Descendants(insetDock).OfType<Button>().Single(button=>System.Windows.Automation.AutomationProperties.GetName(button)==Localization.Text("Recent files"));
            check("Integrated "+side+" arrow is inside native hit contour on "+edge,MayFinderGlass.Contains(insetDock,arrow.TranslatePoint(new(arrow.ActualWidth/2,arrow.ActualHeight/2),insetDock)));
            string name="maydock-recent-"+side.ToLowerInvariant()+"-"+edge.ToLowerInvariant();
            insetDock.DiagnosticLook(true);
            var closedFit=insetDock.DiagnosticRecentFits();
            check($"Integrated {side} shows the whole closed arrow and rail outline on {edge} ({closedFit.Detail})",
                closedFit.Fits&&insetDock.DiagnosticRecentMenu().GlyphVisible);
            if(side=="Corner")check("Integrated corner arrow clears the end tile on "+edge,insetDock.DiagnosticRecentClearOfTiles());
            StartVisualDiagnostics.Save(insetDock,Path.Combine(directory,name+"-closed.png"));
            if(checkHover)
            {
                var glyph=Diagnostics.Descendants((FrameworkElement)arrow.Content).OfType<GlyphPath>().Last();
                Action? capture=side=="Center"&&edge=="Bottom"
                    ?()=>StartVisualDiagnostics.Save(insetDock,Path.Combine(directory,name+"-closed-hover.png")):null;
                await CheckHover(arrow,glyph,insetDock,$"{side} closed on {edge}",check,()=>DockFit(insetDock),capture);
            }
            insetDock.DiagnosticLook(false);
            insetDock.DiagnosticRecentToggle();await Task.Delay(180);
            var menu=insetDock.DiagnosticRecentMenu();
            check("Integrated "+side+" opens five synthetic recent files on "+edge,menu.Open&&menu.Files==5);
            check("Integrated "+side+" keeps its open arrow on the assigned surface on "+edge,menu.Open&&menu.GlyphVisible==(side=="Corner"));
            if(side=="Center")check("The soft lip moves from the dock to the open panel on "+edge,!insetDock.DiagnosticShowsRecentLip());
            insetDock.DiagnosticLook(true);
            if(side=="Corner")
            {
                var openFit=insetDock.DiagnosticRecentFits();
                check($"Integrated corner fits the whole open arrow on {edge} ({openFit.Detail})",openFit.Fits);
                if(checkHover)
                {
                    var glyph=Diagnostics.Descendants((FrameworkElement)arrow.Content).OfType<GlyphPath>().Last();
                    await CheckHover(arrow,glyph,insetDock,$"{side} open on {edge}",check,()=>DockFit(insetDock));
                }
            }
            StartVisualDiagnostics.Save(insetDock,Path.Combine(directory,name+".png"));insetDock.DiagnosticLook(false);
            insetDock.DiagnosticRecentCapture(Path.Combine(directory,name+"-panel.png"));
            var popup=arrow.ContextMenu!;
            var closed=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnClosed(object sender,RoutedEventArgs args)=>closed.TrySetResult();
            popup.Closed+=OnClosed;
            try
            {
                if(side=="Center")
                {
                    var close=popup.Template.FindName("CloseRecentFiles",popup) as Button;
                    if(checkHover&&close!=null&&VisualTreeHelper.GetParent(close) is FrameworkElement lip)
                    {
                        var outline=Diagnostics.Descendants(lip).OfType<GlyphPath>().ToArray();
                        var glyph=outline.Last();
                        await CheckHover(close,glyph,lip,$"{side} open on {edge}",check,()=>
                        {
                            var bounds=PaintedBounds(glyph,lip);
                            return (outline.First().RenderedGeometry.FillContains(new RectangleGeometry(bounds)),
                                $"popup lip glyph {bounds}");
                        });
                    }
                    var invoke=close?.IsVisible==true
                        ?(UIElementAutomationPeer.CreatePeerForElement(close)??new ButtonAutomationPeer(close)).GetPattern(PatternInterface.Invoke) as IInvokeProvider
                        :null;
                    check("The open soft lip has an accessible close control on "+edge,invoke!=null);
                    invoke?.Invoke();
                }
                else insetDock.DiagnosticRecentToggle();
                bool didClose=await Task.WhenAny(closed.Task,Task.Delay(1000))==closed.Task;
                var restored=insetDock.DiagnosticRecentMenu();
                check("Integrated "+side+" closes its menu and returns keyboard focus on "+edge,didClose&&!restored.Open&&arrow.IsKeyboardFocused);
                check("The closed dock restores the arrow and its selected shape on "+edge,
                    didClose&&restored.GlyphVisible&&insetDock.DiagnosticShowsRecentLip()==(side=="Center"));
            }
            finally{popup.Closed-=OnClosed;if(popup.IsOpen)popup.IsOpen=false;}
        }
        if(checkHover)
        {
            var dock=manager.Dock!;
            var arrow=Diagnostics.Descendants(dock).OfType<Button>()
                .Single(button=>System.Windows.Automation.AutomationProperties.GetName(button)==Localization.Text("Recent files"));
            s.ReduceMotion=true;app.ChangeSettings();
            var glyph=Diagnostics.Descendants((FrameworkElement)arrow.Content).OfType<GlyphPath>().Last();
            await CheckHover(arrow,glyph,dock,"with Reduce Motion",check,()=>DockFit(dock));
            s.ReduceMotion=false;s.InteractionMotion="Off";app.ChangeSettings();
            glyph=Diagnostics.Descendants((FrameworkElement)arrow.Content).OfType<GlyphPath>().Last();
            await CheckHover(arrow,glyph,dock,"with interaction feedback off",check,()=>DockFit(dock));
        }
    }
    private static (bool Fits,string Detail) DockFit(MayDockWindow dock)
    {
        var fit=dock.DiagnosticRecentFits();
        bool clear=dock.DiagnosticRecentClearOfTiles();
        return (fit.Fits&&clear,$"fits {fit.Fits}, artwork clear {clear}, {fit.Detail}");
    }

    // Button bounds include transparent hit targets, and the source artwork
    // can also have transparent margins. Compare only pixels that both draw.
    internal static bool DrawingsOverlap(Visual first,Visual second,Visual ancestor,Rect overlap)
    {
        const int samplingScale=3;
        int width=(int)Math.Ceiling(overlap.Width*samplingScale);
        int height=(int)Math.Ceiling(overlap.Height*samplingScale);
        byte[] Sample(Visual source)
        {
            var drawing=new DrawingVisual();
            var bounds=VisualTreeHelper.GetDescendantBounds(source);
            var map=source.TransformToAncestor(ancestor);
            var origin=map.Transform(new Point());
            var x=map.Transform(new Point(1,0))-origin;
            var y=map.Transform(new Point(0,1))-origin;
            using(var dc=drawing.RenderOpen())
            {
                dc.PushTransform(new MatrixTransform(x.X,x.Y,y.X,y.Y,origin.X-overlap.X,origin.Y-overlap.Y));
                dc.DrawRectangle(new VisualBrush(source),null,bounds);
                dc.Pop();
            }
            var bitmap=new RenderTargetBitmap(width,height,96*samplingScale,96*samplingScale,PixelFormats.Pbgra32);
            bitmap.Render(drawing);
            var bytes=new byte[width*height*4];
            bitmap.CopyPixels(bytes,width*4,0);
            return bytes;
        }
        var firstPixels=Sample(first);
        var secondPixels=Sample(second);
        for(int index=3;index<firstPixels.Length;index+=4)
            if(firstPixels[index]>=32&&secondPixels[index]>=32)return true;
        return false;
    }

    private static Rect PaintedBounds(GlyphPath glyph,Visual ancestor)
        =>glyph.TransformToAncestor(ancestor).TransformBounds(VisualTreeHelper.GetContentBounds(glyph));

    private static async Task CheckHover(Button target,GlyphPath glyph,FrameworkElement host,string label,
        Action<string,bool> check,Func<(bool Fits,string Detail)> fits,Action? capture=null)
    {
        Visual glyphReference=target.IsAncestorOf(glyph)?target:host;
        var rest=PaintedBounds(glyph,glyphReference);
        Rect HitBounds()=>target.TransformToAncestor(host).TransformBounds(new Rect(target.RenderSize));
        var hitBounds=HitBounds();
        bool motion=Motion.Enabled&&Motion.Interaction!="Off";
        async Task WaitForScale(double expected)
        {
            long deadline=Environment.TickCount64+650;
            while(glyph.RenderTransform is ScaleTransform scale
                &&(Math.Abs(scale.ScaleX-expected)>.001||Math.Abs(scale.ScaleY-expected)>.001)
                &&Environment.TickCount64<deadline)
                await Task.Delay(16);
        }
        static bool SameBounds(Rect a,Rect b)=>!a.IsEmpty&&!b.IsEmpty&&Math.Abs(a.X-b.X)<.05&&Math.Abs(a.Y-b.Y)<.05
            &&Math.Abs(a.Width-b.Width)<.05&&Math.Abs(a.Height-b.Height)<.05;
        var hover=new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=Mouse.MouseEnterEvent};
        var leave=new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=Mouse.MouseLeaveEvent};
        target.RaiseEvent(hover);
        try
        {
            await WaitForScale(motion?(Motion.Interaction=="Expressive"?1.12:1.10):1);
            var peak=PaintedBounds(glyph,glyphReference);
            bool size=motion?peak.Width>rest.Width*1.07&&peak.Width<rest.Width*1.14
                &&peak.Height>rest.Height*1.07&&peak.Height<rest.Height*1.14:SameBounds(peak,rest);
            var currentHit=HitBounds();
            var clearance=fits();
            check($"Recent hover scales only the glyph and keeps it clear ({label}; size {size}, glyph {rest} -> {peak}, hit {hitBounds} -> {currentHit}; {clearance.Detail})",
                !rest.IsEmpty&&size&&SameBounds(currentHit,hitBounds)&&clearance.Fits);
            capture?.Invoke();
        }
        finally{target.RaiseEvent(leave);}
        await WaitForScale(1);
        var restored=PaintedBounds(glyph,glyphReference);
        check($"Recent hover returns to its original size ({label}; glyph {rest} -> {restored})",SameBounds(restored,rest));
    }
    private static bool HasAncestor<T>(DependencyObject element) where T:DependencyObject
    {
        for(var parent=System.Windows.Media.VisualTreeHelper.GetParent(element);parent!=null;parent=System.Windows.Media.VisualTreeHelper.GetParent(parent))
            if(parent is T)return true;
        return false;
    }
}
