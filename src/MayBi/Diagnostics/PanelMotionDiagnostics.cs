using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MayBi;

internal static class PanelMotionDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Panel motion checks require isolated synthetic diagnostics.");
        var finder=app.MayFinder??throw new InvalidOperationException("MayFinder was not created.");
        var original=JsonSerializer.Serialize(app.Settings);int frameLimit=Motion.FrameLimit;CornerStartWindow? menu=null;
        using var process=Process.GetCurrentProcess();var measurements=new List<object>();
        try
        {
            app.Settings.EcoMode=false;app.Settings.Performance="Maksimal";app.Settings.ReduceMotion=false;app.Settings.AnimationMs=420;
            app.Settings.StartMenuEnabled=true;app.Settings.StartMenuAutoHide=false;app.Settings.StartMenuPhonePanel=false;
            app.Settings.HideFullscreen=app.Settings.HideMaximized=false;app.ChangeSettings();
            await NotificationOpeningDiagnostics.Run(app,directory,check);
            finder.HidePanel();await Task.Delay(400);
            foreach(string id in new[]{"tray","control","language"})
            {
                int builds=finder.PanelBuildCount,reveals=finder.PanelRevealCount;
                finder.ShowPanel(id);var content=finder.FlyoutWindow.Content;
                for(int i=0;i<20;i++)finder.ShowPanel(id);
                await Task.Delay(420);
                check($"{id}: twenty duplicate opens retain one page and one entrance",finder.PanelBuildCount-builds==1&&finder.PanelRevealCount-reveals==1&&ReferenceEquals(content,finder.FlyoutWindow.Content));
                finder.FlyoutWindow.UpdateLayout();finder.DiagnosticPositionCapsules();
                int forcedLayouts=finder.DiagnosticPopupLayouts;var panelBounds=MayFinderWindow.ScreenBounds(finder.FlyoutWindow);
                for(int repeat=0;repeat<40;repeat++)finder.DiagnosticPositionCapsules();
                check($"{id}: repeated identical anchor placement does not force popup layout or move the panel",!panelBounds.IsEmpty&&panelBounds==MayFinderWindow.ScreenBounds(finder.FlyoutWindow)&&finder.DiagnosticPopupLayouts==forcedLayouts);
                int settledShapes=MayFinderGlass.ShapeUpdateCount(finder.FlyoutWindow);long allocated=GC.GetTotalAllocatedBytes(false);var cpu=process.TotalProcessorTime;var watch=Stopwatch.StartNew();
                for(int i=0;i<100;i++)finder.ShowPanel(id);
                await Task.Delay(80);watch.Stop();
                int duplicateShapes=MayFinderGlass.ShapeUpdateCount(finder.FlyoutWindow)-settledShapes;
                check($"{id}: settled repeated opens do not restart native shape animation",duplicateShapes<=1&&ReferenceEquals(content,finder.FlyoutWindow.Content));
                app.Settings.MayFinderStyle=app.Settings.MayFinderStyle=="Light"?"Glass":"Light";app.ChangeSettings();await Task.Delay(80);
                check($"{id}: settings retain page identity and entrance count",ReferenceEquals(content,finder.FlyoutWindow.Content)&&finder.PanelBuildCount-builds==1&&finder.PanelRevealCount-reveals==1);
                var newInvoker=Diagnostics.Descendants(finder.ToolsWindow).OfType<Button>().First(b=>UI.Identity(b)==(id=="tray"?"System tray":id=="language"?"Keyboard language":"Control center"));
                finder.ShowPanel(id,newInvoker);await Task.Delay(30);
                check($"{id}: rebuilt toolbar invoker reanchors the retained page",ReferenceEquals(content,finder.FlyoutWindow.Content)&&finder.PanelBuildCount-builds==1&&finder.FlyoutWindow.IsVisible&&double.IsFinite(finder.FlyoutWindow.Left));
                measurements.Add(new{page=id,duplicateOpenRequests=120,pageBuilds=finder.PanelBuildCount-builds,revealStarts=finder.PanelRevealCount-reveals,settledDuplicateShapeUpdates=duplicateShapes,settledDuplicateWallMs=watch.Elapsed.TotalMilliseconds,settledDuplicateCpuMs=(process.TotalProcessorTime-cpu).TotalMilliseconds,settledDuplicateAllocatedBytes=GC.GetTotalAllocatedBytes(false)-allocated});
                finder.HidePanel();finder.HidePanel();await Task.Delay(190);
                check($"{id}: duplicate close settles hidden and releases its visual tree",!finder.FlyoutWindow.IsVisible&&finder.FlyoutWindow.Content==null);
                finder.ShowPanel(id);check($"{id}: reopening rebuilds a fresh visible page",finder.FlyoutWindow.IsVisible&&finder.FlyoutWindow.Content!=null&&!ReferenceEquals(content,finder.FlyoutWindow.Content));
                finder.HidePanel();await Task.Delay(190);
            }

            finder.ShowPanel("control");await Task.Delay(55);finder.HidePanel();await Task.Delay(35);finder.ShowPanel("language");await Task.Delay(400);
            check("A superseded close cannot hide a newly opened page",finder.FlyoutWindow.IsVisible&&Diagnostics.Descendants(finder.FlyoutWindow).OfType<TextBlock>().Any(t=>t.Text==Localization.Text("Input language")));
            finder.HidePanel();finder.ShowPanel("notifications");var notifications=finder.NotificationWindow;object? noticeContent=notifications?.Content;
            for(int i=0;i<20;i++)finder.ShowPanel("notifications");await Task.Delay(190);
            check("Notifications remain visible after the previous popup close completes",notifications?.IsVisible==true&&!finder.FlyoutWindow.IsVisible&&finder.FlyoutWindow.Content==null&&ReferenceEquals(noticeContent,notifications.Content));
            finder.HidePanel();finder.ShowPanel("tray");await Task.Delay(45);finder.HidePanel();finder.ShowPanel("notifications");finder.HidePanel();finder.ShowPanel("language");await Task.Delay(400);
            check("Rapid tray, notifications and language reversals settle on the final page",finder.FlyoutWindow.IsVisible&&finder.NotificationWindow?.IsVisible!=true);
            finder.HidePanel();await Task.Delay(190);

            // Exercise the same queue as the low-level callback with isolated
            // coordinates. Disposal must cancel an already queued dismissal.
            int staleCloses=0;var hook=new OutsideClick(finder.ToolsWindow,()=>staleCloses++,isolatedSynthetic:true);
            try
            {
                MouseDown(hook,new Point(-30000,-30000));
                hook.Dispose();await Task.Delay(40);check("Disposed outside-click owner cancels its already queued close",staleCloses==0);
            }
            finally{hook.Dispose();}

            int geometryThread=0,closeCount=0;
            int ownerThread=Environment.CurrentManagedThreadId;
            var outsidePoint=new Point(-30000,-30000);
            Point observedPoint=default;
            using(var deferred=new OutsideClick(island,()=>closeCount++,additionalScreenArea:point=>
            {
                geometryThread=Environment.CurrentManagedThreadId;
                observedPoint=point;
                return false;
            },isolatedSynthetic:true))
            {
                var press=Task.Run(()=>MouseDown(deferred,outsidePoint));
                bool returned;
                try{returned=press.Wait(TimeSpan.FromSeconds(1));}
                catch(AggregateException){returned=false;}
                check("The outside-click callback returns while the UI dispatcher is busy",returned&&geometryThread==0&&closeCount==0);
                await Task.Delay(40);
                check("Outside geometry and dismissal use the original coordinates on the owner dispatcher",geometryThread==ownerThread&&observedPoint==outsidePoint&&closeCount==1);
            }

            int pointerWakeCount=0;
            using(var pointerWatcher=new OutsideClick(finder.ToolsWindow,()=>{},pointerMoved:()=>pointerWakeCount++,isolatedSynthetic:true))
            {
                pointerWatcher.InjectForDiagnostic(0x200,default);
                await Task.Delay(40);
                check("Pointer moves leave rendering idle while wake is disabled",pointerWakeCount==0);
                pointerWatcher.SetPointerWakeEnabled(true);
                for(int i=0;i<20;i++)pointerWatcher.InjectForDiagnostic(0x200,default);
                await Task.Delay(40);
                check("A burst of pointer moves coalesces to one rendering wake",pointerWakeCount==1);
            }

            foreach(string id in new[]{"tray","notifications"})
            {
                var opener=Diagnostics.Descendants(finder.ToolsWindow).OfType<Button>().Single(b=>UI.Identity(b)==(id=="tray"?"System tray":"Notifications"));
                opener.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(380);
                var owner=id=="notifications"?finder.NotificationWindow!:finder.FlyoutWindow;object? content=owner.Content;int builds=finder.PanelBuildCount,reveals=finder.PanelRevealCount;
                using var watcher=finder.WatchPanelOutside(owner);
                MouseDown(watcher,opener.PointToScreen(new Point(opener.ActualWidth/2,opener.ActualHeight/2)));
                // Deliberately drain the queued outside-close before mouse-up.
                // This reproduces the real hook/Click ordering behind the flash.
                await Task.Delay(220);
                check($"{id}: opener mouse-down keeps its panel visible before mouse-up",owner.IsVisible);
                opener.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(40);
                check($"{id}: the same opener gesture preserves content without another entrance",owner.IsVisible&&ReferenceEquals(content,owner.Content)&&finder.PanelBuildCount==builds&&finder.PanelRevealCount==reveals);
                MouseDown(watcher,new Point(-30000,-30000));await Task.Delay(220);
                check($"{id}: a genuine outside mouse-down still closes the panel",!owner.IsVisible);
            }

            menu=new CornerStartWindow(app,true);menu.SetRecentFixture(new[]{new StartRecentItem("Synthetic recent document","C:/synthetic/document.txt","Downloaded",DateTime.Today)});menu.Show();await Task.Delay(100);
            int menuCues=0;void Cue(PetCue cue){if(cue==PetCue.Menu)menuCues++;}app.PetReaction+=Cue;
            try
            {
                menu.Open(false);for(int i=0;i<20;i++)menu.Open(false);await Task.Delay(450);
                check("Start duplicate opens publish one menu action and settle fully open",menuCues==1&&menu.IsOpen&&menu.RevealProgress>.999);
                menu.SearchBox.Text="Retained synthetic search";menu.Open(false);check("Duplicate Start open preserves the current search",menu.SearchBox.Text=="Retained synthetic search");
                for(int i=0;i<8;i++){menu.Collapse();await Task.Delay(12);menu.Open(false);await Task.Delay(12);}await Task.Delay(450);
                check("Rapid Start reversals discard stale close completions",menu.IsOpen&&menu.RevealProgress>.999&&menu.SearchBox.IsVisible);
                menu.Collapse();menu.Collapse();await Task.Delay(400);int paint=menu.PaintCount,shape=MayFinderGlass.ShapeUpdateCount(menu);var position=MayFinderGlass.NativePositionCounts(menu);
                await Task.Delay(300);var afterPosition=MayFinderGlass.NativePositionCounts(menu);
                check("Collapsed Start retains no paint or native region animation work",!menu.IsOpen&&menu.RevealProgress<.001&&menu.PaintCount==paint&&MayFinderGlass.ShapeUpdateCount(menu)==shape);
                measurements.Add(new{page="Start",idleWindowMs=300,idlePaintUpdates=menu.PaintCount-paint,idleShapeUpdates=MayFinderGlass.ShapeUpdateCount(menu)-shape,idleBackdropSyncRequests=afterPosition.Requests-position.Requests,idleBackdropPositionUpdates=afterPosition.Updates-position.Updates});
            }
            finally{app.PetReaction-=Cue;}

            var animation=new DoubleAnimation();Motion.FrameLimit=144;StartMotion.Pace(animation);
            check("Non-Eco Start motion preserves the configured high refresh cap",Timeline.GetDesiredFrameRate(animation)==144);
            app.Settings.EcoMode=true;Motion.Configure(app.Settings);menu.Open(false);finder.ShowPanel("control");
            check("Eco still opens Start and popup immediately without motion",!Motion.Enabled&&Motion.SimplifyEffects&&menu.RevealProgress==1&&finder.FlyoutWindow.Content is FrameworkElement popup&&popup.RenderTransform==Transform.Identity);
            menu.Collapse();finder.HidePanel();check("Eco still closes Start and popup immediately",menu.RevealProgress==0&&!finder.FlyoutWindow.IsVisible);
            app.Settings.EcoMode=false;app.Settings.ReduceMotion=true;Motion.Configure(app.Settings);menu.Open(false);finder.ShowPanel("language");
            check("Reduced motion keeps immediate visibility",!Motion.Enabled&&menu.RevealProgress==1&&finder.FlyoutWindow.IsVisible);menu.Collapse();finder.HidePanel();

            app.Settings.ReduceMotion=false;Motion.Configure(app.Settings);
            using var surfaceMotion=new SurfaceMotion();var transform=new TranslateTransform();surfaceMotion.Go(transform,TranslateTransform.XProperty,0,420);
            check("Settled surface destinations do not subscribe a rendering callback",!surfaceMotion.Active);
            int supersededCompletions=0;surfaceMotion.Go(transform,TranslateTransform.XProperty,100,420);surfaceMotion.OnComplete(()=>supersededCompletions++);surfaceMotion.Snap(transform,TranslateTransform.XProperty,0);await Task.Delay(40);
            check("Snapping the final surface channel cancels a stale completion",!surfaceMotion.Active&&supersededCompletions==0);
            string code=MayFinderWindow.LayoutCode(0x422);long before=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<100;i++)_ = MayFinderWindow.LayoutCode(0x422);
            check("Repeated Ukrainian keyboard labels reuse the cached culture result",code=="UK"&&GC.GetAllocatedBytesForCurrentThread()-before<256);
            File.WriteAllText(Path.Combine(directory,"panel-motion.json"),JsonSerializer.Serialize(new{fixture="Isolated synthetic windows; no native tray actions or system changes. WPF callbacks are not GPU presentation.",measurements},new JsonSerializerOptions{WriteIndented=true}));
        }
        finally
        {
            menu?.DisposeMenu();finder.HidePanel();var saved=JsonSerializer.Deserialize<Settings>(original)!;
            foreach(var property in typeof(Settings).GetProperties().Where(p=>p.CanRead&&p.CanWrite))property.SetValue(app.Settings,property.GetValue(saved));
            app.ChangeSettings();Motion.FrameLimit=frameLimit;
        }
    }
    private static void MouseDown(OutsideClick watcher,Point screenPoint)
    {
        var pointer=new Native.Point{X=(int)Math.Round(screenPoint.X),Y=(int)Math.Round(screenPoint.Y)};
        watcher.InjectForDiagnostic(0x201,pointer);
    }
}
