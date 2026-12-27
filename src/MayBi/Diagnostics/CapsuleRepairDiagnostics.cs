using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace MayBi;
internal static class CapsuleRepairDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Capsule repair fixtures require isolated synthetic diagnostics.");
        var finder=app.MayFinder??throw new InvalidOperationException("MayFinder is unavailable.");
        var surface=finder.Activities??throw new InvalidOperationException("Activity surface is unavailable.");var tools=app.Tools;var s=app.Settings;
        void Check(string name,bool value)=>check("Capsule repair: "+name,value);
        T Control<T>(string id) where T:Control
        {
            // Workspace tiles own their forms even when the editor is detached from the visual tree.
            var window=app.ActiveSettingsWindow!;
            var control=Diagnostics.LogicalDescendants(window).OfType<T>().SingleOrDefault(c=>AutomationProperties.GetAutomationId(c)==id)
                ??throw new InvalidOperationException($"Missing capsule setting: {id}");
            Diagnostics.ExpandSettingsAncestors(control);
            window.UpdateLayout();
            if(!control.IsVisible)throw new InvalidOperationException($"Capsule setting did not open: {id}");
            return control;
        }
        void Click(string id)=>Control<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        async Task Settle(){await Task.Delay(100);island.UpdateLayout();}
        async Task Apply()
        {
            var window=app.ActiveSettingsWindow!;
            var apply=Diagnostics.Descendants(window).OfType<Button>().Single(b=>UI.Identity(b)=="Apply changes");
            if(!window.HasUnappliedChanges||!apply.IsEnabled)throw new InvalidOperationException("Capsule edit did not stage a change.");
            apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Settle();
            if(window.HasUnappliedChanges||!app.SettingsSaveSucceeded)throw new InvalidOperationException("Capsule edit was not saved.");
        }
        bool Displays(string source)
        {
            var labels=Diagnostics.Descendants(finder.TrafficWindow).OfType<TextBlock>().Where(t=>t.IsVisible).ToArray();
            return MayFinderSlotSettings.ActiveSource(s)==source&&labels.Any(t=>t.Text==Localization.Text(MayFinderSlotSettings.Caption(source)))
                &&labels.Any(t=>Equals(t.Tag,"CapsuleReading")&&!string.IsNullOrWhiteSpace(t.Text));
        }
        try
        {
            s.ReduceMotion=true;s.HideFullscreen=s.HideMaximized=s.AlwaysTucked=false;s.SmartActivities=false;s.TwoStageHover=false;s.PetLiveReactions=false;s.MayFinderStyle="Dark";
            s.MayFinderLeftSlot="Weather";s.MayFinderTrafficEnabled=true;s.CapsuleLeftWheel="None";s.CapsuleLeftOrder=["Media","Network","Downloads"];app.ChangeSettings();island.Collapse();await Settle();
            Check("normalizing a legacy profile retains Weather and drops retired Downloads",s.MayFinderLeftSlot=="Weather"&&s.CapsuleLeftOrder.SequenceEqual(new[]{"Media","Network","Weather"}));
            Check("no active producer leaves the right capsule hidden",!surface.FrontWindow.IsVisible);
            var syntheticAdapter=new MayFinderAdapter("fixture-updated","Synthetic Ethernet",1,6,0,true,true,true,56789,12345);
            s.MayFinderLeftSlot="Network";app.ChangeSettings();await Settle();
            int slotBefore=finder.DiagnosticSlotRefreshes,keyboardBefore=finder.DiagnosticKeyboardRefreshes;
            finder.Widgets.SetNetworkFixture(new[]{syntheticAdapter},[]);
            Check("a synthetic network sample refreshes only the network capsule, not keyboard polling",finder.DiagnosticSlotRefreshes==slotBefore+1&&finder.DiagnosticKeyboardRefreshes==keyboardBefore);
            // Exercise recovery without accessing a real process or the shell.
            var process=new NetworkProcessIdentity(42,100,"synthetic.exe");
            var icon=new DrawingImage();int loads=0;
            var icons=new NetworkProcessIconCache(_=>Task.FromResult<ImageSource?>(++loads==1?null:icon));
            Check("a temporary icon miss is throttled, retried and replaced by a cached image",
                await icons.Get(process,0)==null&&await icons.Get(process,1000)==null&&loads==1
                &&ReferenceEquals(await icons.Get(process,240_000),icon)&&ReferenceEquals(await icons.Get(process,480_000),icon)&&loads==2);
            s.MayFinderLeftSlot="Weather";app.ChangeSettings();await Settle();
            app.ShowSettings("ActivityCapsules");await Settle();
            Click("capsule-tab:3");await Settle();
            var retainedLeft=finder.TrafficWindow.Content;var retainedControls=finder.ToolsWindow.Content;
            Control<ComboBox>("CapsuleLeftActive").SelectedValue="Volume";await Settle();
            Check("Show now stages the selection without changing the live capsule",MayFinderSlotSettings.ActiveSource(s)=="Weather"&&Control<ComboBox>("CapsuleLeftActive").SelectedValue is "Volume");
            await Apply();
            Check("Apply updates the live left capsule caption and reading",Displays("Volume"));
            Check("changing the left selection retains both capsule visual trees",ReferenceEquals(retainedLeft,finder.TrafficWindow.Content)&&ReferenceEquals(retainedControls,finder.ToolsWindow.Content));
            slotBefore=finder.DiagnosticSlotRefreshes;keyboardBefore=finder.DiagnosticKeyboardRefreshes;
            for(int burst=0;burst<20;burst++)app.PublishUpdate(RuntimeChange.Media|RuntimeChange.Productivity|RuntimeChange.Calendar);
            finder.Widgets.SetNetworkFixture(new[]{syntheticAdapter},[]);
            Check("twenty unrelated updates and a network sample leave volume and keyboard polling idle",finder.DiagnosticSlotRefreshes==slotBefore&&finder.DiagnosticKeyboardRefreshes==keyboardBefore);
            app.PublishUpdate(RuntimeChange.Audio);
            Check("an audio change updates volume immediately without native keyboard polling",finder.DiagnosticSlotRefreshes==slotBefore+1&&finder.DiagnosticKeyboardRefreshes==keyboardBefore);
            app.PublishUpdate(RuntimeChange.Clock);
            Check("the regular clock retains the Windows keyboard and volume fallback",finder.DiagnosticSlotRefreshes==slotBefore+2&&finder.DiagnosticKeyboardRefreshes==keyboardBefore+1);
            var oldAdd=Control<Button>("CapsuleLeftAdd");var oldUp=Control<Button>("CapsuleLeftUp:Volume");
            // Apply normalizes the order and rebuilds the page. Retained handlers must
            // edit the replacement list on the same draft, not their original list.
            Control<ComboBox>("CapsuleAction:Left capsule wheel").SelectedIndex=1;
            await Apply();
            Check("the wheel action is saved before reordering",s.CapsuleLeftWheel=="Next"&&s.CapsuleLeftOrder.SequenceEqual(new[]{"Media","Network","Weather","Volume"}));
            oldUp.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Apply();
            Check("changing an action then moving a row edits the current normalized list",s.CapsuleLeftOrder.SequenceEqual(new[]{"Media","Network","Volume","Weather"}));
            oldAdd.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Apply();
            Check("an existing Add handler survives normalization and page replacement",s.CapsuleLeftOrder.SequenceEqual(new[]{"Media","Network","Volume","Weather","Focus"}));
            Control<ComboBox>("CapsuleLeftItem:Volume").SelectedIndex=Array.IndexOf(MayFinderSlotSettings.Sources,"Battery");await Apply();
            Check("editing the selected row changes the live source and text",Displays("Battery"));
            Click("CapsuleLeftRemove:Battery");await Apply();
            Check("removing the current source selects a retained row without readding it",!s.CapsuleLeftOrder.Contains("Battery")&&s.CapsuleLeftOrder.Contains(s.MayFinderLeftSlot));
            app.ShowSettings("MayFinder");await Settle();
            Click("finder-source:Quiet");await Apply();
            Check("the original MayFinder picker uses the same editable selection",s.MayFinderLeftSlot=="Quiet"&&s.CapsuleLeftOrder.Contains("Quiet"));
            var wheelTarget=(FrameworkElement)((Border)finder.TrafficWindow.Content).Child;
            var previous=s.MayFinderLeftSlot;
            void Wheel(int delta)=>wheelTarget.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice,Environment.TickCount,delta){RoutedEvent=UIElement.PreviewMouseWheelEvent});
            Wheel(30);Wheel(30);Wheel(30);
            Check("the left capsule accumulates high-resolution wheel movement before switching",s.MayFinderLeftSlot==previous);
            Wheel(30);await Settle();
            Check("a full wheel notch switches once and keeps the same input target",s.MayFinderLeftSlot!=previous&&ReferenceEquals(wheelTarget,((Border)finder.TrafficWindow.Content).Child));
            // The picker uses Apply; the wheel persists the subsequent live selection.
            string expectedSource=s.MayFinderLeftSlot;var expectedOrder=s.CapsuleLeftOrder.ToArray();var saveWait=Stopwatch.StartNew();
            bool Committed(Settings value)=>value.MayFinderLeftSlot==expectedSource&&value.CapsuleLeftOrder.SequenceEqual(expectedOrder)&&value.CapsuleLeftWheel=="Next";
            while(!Committed(app.Store.Load<Settings>("settings"))&&saveWait.ElapsedMilliseconds<3000)await Task.Delay(25);
            var reloaded=app.Store.Load<Settings>("settings");reloaded.Normalize();
            Check("real settings save and reload retain selection, order and gestures",app.SettingsSaveSucceeded&&Committed(reloaded));
            if(!Committed(reloaded))File.WriteAllText(Path.Combine(directory,"synthetic-settings-save-difference.txt"),$"Expected source: {expectedSource}\nActual source: {reloaded.MayFinderLeftSlot}\nExpected order: {string.Join(",",expectedOrder)}\nActual order: {string.Join(",",reloaded.CapsuleLeftOrder)}\nExpected wheel: Next\nActual wheel: {reloaded.CapsuleLeftWheel}\nWaited ms: {saveWait.ElapsedMilliseconds}");
            app.ShowSettings("ActivityCapsules");await Settle();StartVisualDiagnostics.Save(app.ActiveSettingsWindow!,Path.Combine(directory,"capsule-settings.png"));app.ActiveSettingsWindow?.Close();
            tools.StartEvent("Synthetic repair event",300,DateTimeOffset.UtcNow);await Settle();
            Check("starting the actual safe event producer shows its native capsule",surface.FrontWindow.IsVisible&&tools.ActivityRegistry.Front(s)?.Id=="event-countdown");
            var physical=surface.FrontWindow.PointToScreen(new Point());var display=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)physical.X,(int)physical.Y)).Bounds;
            Check("the activity is placed in its reserved space beside the island",surface.FrontWindow.Left>island.Left&&display.Contains((int)physical.X,(int)physical.Y)&&!new Rect(finder.ToolsWindow.Left,finder.ToolsWindow.Top,finder.ToolsWindow.ActualWidth,finder.ToolsWindow.ActualHeight).IntersectsWith(new Rect(surface.FrontWindow.Left,surface.FrontWindow.Top,96,36)));
            StartVisualDiagnostics.Save(surface.FrontWindow,Path.Combine(directory,"actual-event-front.png"));
            CaptureAnchor(app,island,finder,surface,Path.Combine(directory,"actual-event-anchor-composite.png"));
            s.AlwaysTucked=true;app.ChangeSettings();await Settle();tools.PauseEvent();
            Check("automatic tuck hides the activity and producer refresh cannot reopen it",!surface.FrontWindow.IsVisible&&!surface.ReelWindow.IsVisible);
            s.AlwaysTucked=false;app.ChangeSettings();await Settle();Check("returning from tuck restores the active capsule",surface.FrontWindow.IsVisible);
            island.Reveal(false);await Settle();tools.ResumeEvent();Check("opening the island suppresses the activity through producer updates",!surface.FrontWindow.IsVisible);
            island.Collapse();await Settle();Check("collapsing the island restores the still-active event",surface.FrontWindow.IsVisible);
            var savedEvent=app.Store.Load<MayBiEventState>("tools-event");tools.CancelEvent();app.Store.Save("tools-event",savedEvent);tools.ReloadDiagnosticEvent();await Settle();
            Check("restoring a persisted event uses the producer initialization path and shows the capsule",surface.FrontWindow.IsVisible&&tools.EventState.Name=="Synthetic repair event"&&tools.ActivityRegistry.Front(s)?.Id=="event-countdown");
            island.Hide();tools.PauseEvent();Check("a hidden owner cannot be resurrected by an activity update",!surface.FrontWindow.IsVisible&&!surface.ReelWindow.IsVisible);island.Show();await Settle();
            Check("showing the owner restores valid activity placement",surface.FrontWindow.IsVisible);
            s.ActivityEnabledKinds.Remove("event");app.ChangeSettings();Check("disabling the active kind hides the right capsule",!surface.FrontWindow.IsVisible);s.ActivityEnabledKinds.Add("event");app.ChangeSettings();Check("reenabling it restores the actual event",surface.FrontWindow.IsVisible);
            // A native owner that has not reached Loaded reproduces the startup gap.
            var owner=new StableWindow{Width=120,Height=40,ShowActivated=false,ShowInTaskbar=false,WindowStyle=WindowStyle.None};
            // WPF requires the owner's native handle before assigning Owner;
            // creating that handle does not show the window or raise Loaded.
            new WindowInteropHelper(owner).EnsureHandle();
            Check("startup fixture has a native owner handle before WPF Loaded",!owner.IsLoaded&&!owner.IsVisible);
            using(var startup=new ActivityCapsuleSurface(app,owner,tools,_=>{}))
            {
                startup.SetVisible(true);startup.Place(new Rect(400,100,200,38),new Rect(0,0,1920,1080),true);tools.ResumeEvent();
                Check("startup producer updates never show a capsule before its owner is loaded",!startup.FrontWindow.IsVisible);
                owner.Show();await Settle();startup.Place(new Rect(400,100,200,38),new Rect(0,0,1920,1080),true);
                Check("a valid placement after Loaded reveals the startup activity",startup.FrontWindow.IsVisible&&Math.Abs(startup.FrontWindow.Left-606)<.01);
                startup.Place(new Rect(0,0,90,38),new Rect(0,0,90,80),true);startup.SetVisible(false);startup.SetVisible(true);
                Check("a visibility refresh cannot revive an activity after placement failed",!startup.FrontWindow.IsVisible);
                owner.Hide();tools.PauseEvent();Check("hidden startup owners also suppress later real producer updates",!startup.FrontWindow.IsVisible);
            }
            owner.Close();tools.CancelEvent();await Settle();Check("cancelling the final real producer hides both activity windows",!surface.FrontWindow.IsVisible&&!surface.ReelWindow.IsVisible);
        }
        finally{tools.CancelEvent();app.ActiveSettingsWindow?.Close();s.AlwaysTucked=false;island.Show();}
    }
    private static void CaptureAnchor(App app,OverlayWindow island,MayFinderWindow finder,ActivityCapsuleSurface surface,string path)
    {
        var crop=new Rect((island.ActualWidth-island.MayFinderAnchorWidth)/2,0,island.MayFinderAnchorWidth,app.Settings.Height);
        var dpi=VisualTreeHelper.GetDpi(island);var islandBounds=new Rect(island.PointToScreen(crop.TopLeft),new Size(crop.Width*dpi.DpiScaleX,crop.Height*dpi.DpiScaleY));
        static Rect Physical(Window window){window.UpdateLayout();var scale=VisualTreeHelper.GetDpi(window);return new Rect(window.PointToScreen(new Point()),new Size(window.ActualWidth*scale.DpiScaleX,window.ActualHeight*scale.DpiScaleY));}
        var left=Physical(finder.TrafficWindow);var front=Physical(surface.FrontWindow);var controls=Physical(finder.ToolsWindow);
        var total=Rect.Union(Rect.Union(islandBounds,left),Rect.Union(front,controls));total.Inflate(12,12);
        var drawing=new DrawingVisual();using(var dc=drawing.RenderOpen())
        {
            dc.DrawRectangle(UI.Brush("#536F79"),null,new Rect(0,0,total.Width,total.Height));
            void Draw(Visual visual,Rect viewbox,Rect bounds){bounds.Offset(-total.X,-total.Y);dc.DrawRectangle(new VisualBrush(visual){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=viewbox,Stretch=Stretch.Fill},null,bounds);}
            Draw(island,crop,islandBounds);
            foreach(var window in new[]{finder.TrafficWindow,surface.FrontWindow,finder.ToolsWindow})if(window.IsVisible)Draw(window,new Rect(0,0,window.ActualWidth,window.ActualHeight),Physical(window));
        }
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(total.Width),(int)Math.Ceiling(total.Height),96,96,PixelFormats.Pbgra32);bitmap.Render(drawing);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using(var output=File.Create(path))encoder.Save(output);
        File.WriteAllText(Path.ChangeExtension(path,"json"),System.Text.Json.JsonSerializer.Serialize(new{note="Actual owned WPF visuals at measured physical screen coordinates on a synthetic backdrop; no desktop capture or invented positions.",islandBounds,left,front,controls,leftVisible=finder.TrafficWindow.IsVisible,frontVisible=surface.FrontWindow.IsVisible,controlsVisible=finder.ToolsWindow.IsVisible},new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
    }
}
