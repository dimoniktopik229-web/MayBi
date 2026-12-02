using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;

namespace MayBi;

internal static class VisibilitySyncDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Visibility fixtures require isolated diagnostics.");
        var finder=app.MayFinder??throw new InvalidOperationException("MayFinder was not initialized.");
        var pins=finder.EdgeMonitoring??throw new InvalidOperationException("Monitoring was not initialized.");
        app.Settings.ReduceMotion=true;app.Settings.EcoMode=false;app.Settings.StartMenuEnabled=true;
        app.Settings.HideFullscreen=true;app.Settings.HideMaximized=true;app.Settings.MayFinderMonitoringMoveEnabled=false;
        app.Settings.MayFinderControlsAutoHide=app.Settings.MayFinderLeftCapsuleAutoHide=app.Settings.MayFinderMonitoringAutoHide=app.Settings.StartMenuAutoHide=true;
        app.Settings.MayFinderMonitoringAutoHideOverrides.Clear();app.ChangeSettings();app.OpenStartMenu();app.StartMenu!.Collapse();
        var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];
        app.Settings.StartMenuMonitor=screen.DeviceName;app.ChangeSettings();
        var display=new Rect(screen.Bounds.X,screen.Bounds.Y,screen.Bounds.Width,screen.Bounds.Height);
        var work=new Rect(screen.WorkingArea.X,screen.WorkingArea.Y,screen.WorkingArea.Width,screen.WorkingArea.Height);
        pins.DiagnosticShow(work,Native.Scale(screen),"TopLeft",["C:","D:"],(MayFinderEdgeDemand)63);
        island.DiagnosticVisibilityEngaged=finder.DiagnosticVisibilityEngaged=pins.DiagnosticVisibilityEngaged=false;
        var visibility=VisibilityCoordinator.For(app);long sequence=0;int delivered=0;bool dispatch=true;
        void Observe(VisibilitySnapshot snapshot){delivered++;dispatch&=visibility.IsDispatching&&ReferenceEquals(snapshot,visibility.Current);}
        visibility.Changed+=Observe;
        VisibilitySnapshot Cover()=>new(++sequence,1000+sequence*16,new(42),new(42),new(42),work,display,screen.DeviceName,true,true);
        string State()=>" [island="+island.IsTucked+", finder="+finder.AutomaticTuckState+", startVisible="+app.StartMenu.IsVisible+", pins="+string.Join(",",pins.AutomaticTuckStates.Select(pin=>pin.Key+":"+pin.Value))+"]";
        try
        {
            visibility.DiagnosticPublish(Cover());
            check("Visibility sync applies one fullscreen decision to island Finder Start and monitoring together",island.IsTucked&&finder.AutomaticTuckState is (true,true)&&visibility.DiagnosticFullscreenCloaked(app.StartMenu)&&pins.AutomaticTuckStates.Values.All(value=>value));
            check("Visibility sync hidden monitoring releases every shared hardware stream",finder.Widgets.EdgeDemand==MayFinderEdgeDemand.None);
            app.Settings.MayFinderControlsAutoHide=false;app.Settings.StartMenuAutoHide=false;app.Settings.MayFinderMonitoringAutoHideOverrides["gpu"]=false;app.ChangeSettings();
            visibility.DiagnosticPublish(Cover());
            check("Visibility sync keeps each Finder Start and pin opt-out independent"+State(),island.IsTucked&&finder.AutomaticTuckState is (true,false)&&app.StartMenu.IsVisible&&!pins.AutomaticTuckStates["gpu"]&&pins.AutomaticTuckStates["cpu"]);
            island.DiagnosticVisibilityEngaged=finder.DiagnosticVisibilityEngaged=pins.DiagnosticVisibilityEngaged=true;
            island.RevealTuckedPreview();visibility.DiagnosticPublish(Cover());
            check("Visibility sync hover engagement reveals and retains participating surfaces together",!island.IsTucked&&finder.AutomaticTuckState is (false,false)&&pins.AutomaticTuckStates.Values.All(value=>!value));
            island.DiagnosticVisibilityEngaged=finder.DiagnosticVisibilityEngaged=pins.DiagnosticVisibilityEngaged=false;
            visibility.DiagnosticPublish(Cover());
            check("Visibility sync rapid hover leave reverses to the same covering decision without losing opt-outs"+State(),island.IsTucked&&finder.AutomaticTuckState is (true,false)&&pins.AutomaticTuckStates["cpu"]&&!pins.AutomaticTuckStates["gpu"]);
            var clear=Cover() with{Frame=Rect.Empty,WindowBounds=Rect.Empty,Maximized=false,Eligible=false};visibility.DiagnosticPublish(clear);
            check("Visibility sync restore and move uncover all applicable surfaces in the same decision turn",!island.IsTucked&&finder.AutomaticTuckState is (false,false)&&app.StartMenu.IsVisible&&pins.AutomaticTuckStates.Values.All(value=>!value));
            app.Settings.EcoMode=true;app.ChangeSettings();visibility.DiagnosticPublish(Cover());
            check("Visibility sync Eco keeps reduced effects while removing independent visibility delay"+State(),!Motion.Enabled&&island.IsTucked&&finder.AutomaticTuckState is (true,false)&&pins.AutomaticTuckStates["cpu"]);
            visibility.DiagnosticPublish(clear with{Sequence=++sequence,Timestamp=2000});
            check("Visibility sync all synthetic decisions use the identical published sample and dispatch phase",delivered==7&&dispatch);
            await FullscreenFixture(app,island,finder,pins,visibility,Cover,clear,check);
            // Games use a separate suppression state: no remaining edge, no
            // hover wake, and no dependency on an automatic-tuck preference.
            app.Settings.HideFullscreen=app.Settings.HideMaximized=false;
            app.Settings.MayFinderControlsAutoHide=app.Settings.MayFinderLeftCapsuleAutoHide=app.Settings.MayFinderMonitoringAutoHide=app.Settings.StartMenuAutoHide=false;
            app.ChangeSettings();island.DiagnosticVisibilityEngaged=finder.DiagnosticVisibilityEngaged=pins.DiagnosticVisibilityEngaged=true;
            var game=Cover() with{Game=true,Maximized=false,Frame=new(display.Left+120,display.Top+120,640,480),WindowBounds=new(display.Left+120,display.Top+120,640,480)};
            visibility.DiagnosticPublish(game);
            check("Foreground game windowed fixture removes island capsules Start and every monitoring HWND despite hover and tuck opt-outs",island.GameSuppressed&&!island.IsVisible&&!finder.TrafficWindow.IsVisible&&!finder.ToolsWindow.IsVisible&&!finder.FlyoutWindow.IsVisible&&!app.StartMenu.IsVisible&&!pins.IsVisible&&pins.FloatingWindows.All(window=>!window.IsVisible));
            check("Foreground game pauses the shared monitoring scheduler and audio spectrum without changing saved preferences",app.GameForegroundPaused&&finder.Widgets.GamePaused&&finder.Widgets.EdgeDemand==MayFinderEdgeDemand.None&&!app.Audio.SpectrumEnabled);
            island.RevealTuckedPreview();visibility.DiagnosticPublish(game with{Sequence=++sequence});
            check("Foreground game cannot be awakened by the tucked-edge hover path",!island.IsVisible&&!island.IsPeeking&&!finder.ToolsWindow.IsVisible&&!pins.IsVisible);
            visibility.DiagnosticPublish(clear with{Sequence=++sequence,Game=false});
            check("Foreground game alt-tab restores overlays and resumes the same shared scheduler",!app.GameForegroundPaused&&!finder.Widgets.GamePaused&&!island.GameSuppressed&&island.IsVisible&&finder.ToolsWindow.IsVisible&&app.StartMenu.IsVisible&&pins.IsVisible);
            island.ToggleVisibility();visibility.DiagnosticPublish(game with{Sequence=++sequence});visibility.DiagnosticPublish(clear with{Sequence=++sequence,Game=false});
            check("Foreground game return preserves a prior manual hide",island.UserHidden&&!island.IsVisible&&!finder.ToolsWindow.IsVisible&&!app.GameForegroundPaused);
            island.ToggleVisibility();
            // A captioned covering window can start the normal animated Start
            // hide before an alt-tab to a windowed game requires a hard hide.
            app.Settings.ReduceMotion=false;app.Settings.EcoMode=false;app.Settings.StartMenuAutoHide=true;app.Settings.HideFullscreen=true;app.ChangeSettings();
            visibility.DiagnosticPublish(Cover() with{Captioned=true});
            if(Motion.Enabled)check("Start covering-window hide is initially still animating",app.StartMenu.IsVisible);
            visibility.DiagnosticPublish(game with{Sequence=++sequence});
            check("Windowed game interrupts an already requested Start tuck without waiting for its animation",!app.StartMenu.IsVisible);
            app.Settings.ReduceMotion=true;app.Settings.EcoMode=true;app.Settings.StartMenuAutoHide=false;app.Settings.HideFullscreen=false;app.ChangeSettings();
            visibility.DiagnosticPublish(clear with{Sequence=++sequence,Game=false});
            check("Start returns after the interrupted tuck and game suppression",app.StartMenu.IsVisible);
            await Task.Delay(40);
            StartVisualDiagnostics.Save(finder.ToolsWindow,Path.Combine(directory,"visibility-sync-controls.png"));
            StartVisualDiagnostics.Save(pins,Path.Combine(directory,"visibility-sync-monitoring.png"));
            if(app.StartMenu.IsVisible)StartVisualDiagnostics.Save(app.StartMenu,Path.Combine(directory,"visibility-sync-start.png"));
            File.WriteAllText(Path.Combine(directory,"visibility-sync-timing.txt"),"Shared samples delivered: "+delivered+Environment.NewLine+"One coalesced foreground/location/minimize source; same snapshot reference and timestamp for every participant."+Environment.NewLine+"Automatic animation duration follows AnimationMs. Eco/reduced motion applies the shared decision without tweening."+Environment.NewLine);
        }
        finally
        {
            visibility.Changed-=Observe;island.DiagnosticVisibilityEngaged=finder.DiagnosticVisibilityEngaged=pins.DiagnosticVisibilityEngaged=null;
        }
    }

    private static async Task FullscreenFixture(App app,OverlayWindow island,MayFinderWindow finder,MayFinderEdgeMonitoring pins,VisibilityCoordinator visibility,Func<VisibilitySnapshot> cover,VisibilitySnapshot clear,Action<string,bool> check)
    {
        app.Settings.MayFinderControlsAutoHide=app.Settings.MayFinderLeftCapsuleAutoHide=app.Settings.MayFinderMonitoringAutoHide=app.Settings.StartMenuAutoHide=false;
        app.Settings.MayFinderMonitoringAutoHideOverrides.Clear();app.Settings.FloatingNoteEnabled=true;app.Settings.TuckEdge=9;app.ChangeSettings();
        visibility.DiagnosticPublish(clear);
        var note=app.Tools.DesktopNotes.Create();app.Tools.DesktopNotes.Pin(note,true);
        var noteWindow=app.Tools.DesktopNotes.Windows.Single(window=>window.NoteId==note.Id);
        var untouched=new Window{Title="Synthetic explicit dialog exemption",Width=120,Height=80,ShowInTaskbar=false,ShowActivated=false};
        untouched.Show();
        app.Tools.PublishActivity("fullscreen-synthetic-event","Synthetic fullscreen fixture","timer","00:20","Synthetic content",()=>{});
        try
        {
            finder.ShowPanel("control");visibility.DiagnosticPublish(cover());await Task.Delay(40);
            bool Cloaked(Window window)=>visibility.DiagnosticFullscreenCloaked(window)&&NativeCloaked(new System.Windows.Interop.WindowInteropHelper(window).Handle);
            bool BackdropCloaked(Window window){var handle=MayFinderGlass.BackdropHandle(window);return handle==IntPtr.Zero||NativeCloaked(handle);}
            check("Fullscreen native mask removes all capsule Start pin and pinned-note HWNDs despite local opt-outs",Cloaked(island)&&Cloaked(finder.ToolsWindow)&&(!finder.TrafficWindow.IsVisible||Cloaked(finder.TrafficWindow))&&Cloaked(app.StartMenu!)&&Cloaked(noteWindow)&&(!pins.IsVisible||Cloaked(pins))&&pins.FloatingWindows.Where(window=>window.IsVisible).All(Cloaked));
            check("Fullscreen mask removes separate native glass HWNDs as well as WPF content",(island.IslandMaterialHandle==IntPtr.Zero||NativeCloaked(island.IslandMaterialHandle))&&BackdropCloaked(finder.ToolsWindow)&&BackdropCloaked(app.StartMenu!)&&BackdropCloaked(noteWindow)&&pins.FloatingWindows.All(BackdropCloaked));
            check("Fullscreen entry dismisses stale flyouts without cloaking explicit dialogs",!finder.FlyoutWindow.IsVisible&&!visibility.DiagnosticFullscreenCloaked(untouched)&&!NativeCloaked(new System.Windows.Interop.WindowInteropHelper(untouched).Handle));
            var activity=finder.Activities?.FrontWindow;
            check("Fullscreen activity capsule has no native remnant",activity==null||!activity.IsVisible||Cloaked(activity));
            check("Unknown fullscreen app also pauses background monitoring and spectrum while hidden",visibility.Current.FullscreenManaged&&app.GameForegroundPaused&&finder.Widgets.GamePaused&&!app.Audio.SpectrumEnabled);
            var wake=visibility.DiagnosticFullscreenWakeZones.FirstOrDefault(zone=>!zone.IsEmpty,Rect.Empty);
            check("Fullscreen hidden surfaces retain finite transparent pointer wake zones",!wake.IsEmpty&&visibility.DiagnosticFullscreenWakeZones.All(zone=>zone.IsEmpty||zone.Width<4000&&zone.Height<2200));
            visibility.DiagnosticFullscreenPointer(new(wake.Left+wake.Width/2,wake.Top+wake.Height/2));
            check("Fullscreen deliberate edge hover reveals native surfaces and pinned note without changing preferences",visibility.Current.FullscreenRevealed&&!visibility.DiagnosticFullscreenCloaked(island)&&!visibility.DiagnosticFullscreenCloaked(finder.ToolsWindow)&&!visibility.DiagnosticFullscreenCloaked(noteWindow)&&!island.IsTucked&&app.Settings.TuckEdge==9&&!app.Settings.MayFinderControlsAutoHide&&note.Pinned);
            check("Revealing fullscreen surfaces resumes the shared runtime",!app.GameForegroundPaused&&!finder.Widgets.GamePaused);
            // Model leaving the editor for an explicit synthetic external
            // action. Do not clear WPF logical focus: the runtime must reject
            // any retained inactive focus itself.
            untouched.Activate();
            string focusBeforeLeave=visibility.DiagnosticFullscreenFocusEvidence;
            visibility.DiagnosticFullscreenPointer(new(-100000,-100000));
            check("Fullscreen pointer leave removes every remaining edge again [reveal="+visibility.Current.FullscreenRevealed+", island="+Cloaked(island)+", start="+Cloaked(app.StartMenu!)+", note="+Cloaked(noteWindow)+", focus before="+focusBeforeLeave+"]",!visibility.Current.FullscreenRevealed&&Cloaked(island)&&Cloaked(app.StartMenu!)&&Cloaked(noteWindow));
            visibility.DiagnosticPublish(cover() with{Game=true});
            check("Fullscreen games use the complete discoverable mask while windowed suppression remains separate",!island.GameSuppressed&&Cloaked(island)&&app.GameForegroundPaused);
            wake=visibility.DiagnosticFullscreenWakeZones.First(zone=>!zone.IsEmpty);visibility.DiagnosticFullscreenPointer(new(wake.Left+wake.Width/2,wake.Top+wake.Height/2));
            check("Fullscreen game hover can reveal MayBi without leaving a stuck paused scheduler",visibility.Current.FullscreenRevealed&&!visibility.DiagnosticFullscreenCloaked(island)&&!app.GameForegroundPaused);
            visibility.DiagnosticPublish(clear);
            check("Leaving fullscreen restores native visibility and the saved local opt-outs",!visibility.DiagnosticFullscreenCloaked(island)&&!NativeCloaked(new System.Windows.Interop.WindowInteropHelper(island).Handle)&&!visibility.DiagnosticFullscreenCloaked(noteWindow)&&!island.IsTucked&&!app.Settings.StartMenuAutoHide&&!app.Settings.MayFinderControlsAutoHide&&note.Pinned);
            visibility.DiagnosticPublish(cover() with{Captioned=true});
            check("A maximized titled window on an auto-hide-taskbar desktop retains normal tuck preferences",!visibility.Current.FullscreenManaged&&!visibility.DiagnosticFullscreenCloaked(island)&&!visibility.DiagnosticFullscreenCloaked(app.StartMenu!));
        }
        finally{visibility.DiagnosticPublish(clear);app.Tools.RemoveActivity("fullscreen-synthetic-event");app.Tools.DesktopNotes.Delete(note);untouched.Close();}
    }
    private static bool NativeCloaked(IntPtr window)=>window!=IntPtr.Zero&&DwmGetWindowAttribute(window,14,out int value,sizeof(int))==0&&(value&1)!=0;
    [DllImport("dwmapi.dll")]private static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out int value,int size);
}
