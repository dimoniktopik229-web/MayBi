using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;

namespace MayBi;

internal static class MayFinderPinHideDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Pin hide fixtures require isolated diagnostics.");
        var pins=app.MayFinder?.EdgeMonitoring??throw new InvalidOperationException("Monitoring was not initialized.");
        var visibility=VisibilityCoordinator.For(app);var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];double scale=Native.Scale(screen);
        var display=new Rect(screen.Bounds.X,screen.Bounds.Y,screen.Bounds.Width,screen.Bounds.Height);var work=new Rect(screen.WorkingArea.X,screen.WorkingArea.Y,screen.WorkingArea.Width,screen.WorkingArea.Height);
        app.Settings.ReduceMotion=true;app.Settings.MayFinderMonitoringMoveEnabled=false;app.Settings.MayFinderMonitoringAutoHide=true;app.Settings.MayFinderMonitoringAutoHideOverrides.Clear();app.Settings.MayFinderMonitoringPositions.Clear();
        app.Settings.HideFullscreen=true;app.ChangeSettings();
        void Position(string id,double x,double y)=>app.Settings.MayFinderMonitoringPositions[id]=MayFinderMonitoringPlacement.Save(screen.DeviceName,work,MayFinderMonitoringPlacement.ClampAndSnap(work,scale,new(id=="network"?64:36,36),new(x,y),false,16));
        Position("cpu",display.Left+20*scale,work.Top+work.Height*.45);Position("ram",display.Right-56*scale,work.Top+work.Height*.45);
        Position("gpu",work.Left+work.Width*.45,display.Top+20*scale);Position("network",work.Left+work.Width*.45,display.Bottom-56*scale);
        Position("disk-activity",work.Left+work.Width*.6,work.Top+work.Height*.6);app.ChangeSettings();
        pins.DiagnosticShow(work,scale,"TopLeft",["C:","D:"],(MayFinderEdgeDemand)63,true);await Task.Delay(40);
        var originalPin=pins.DiagnosticPinWindow("cpu");
        app.SetDesktopLibraryVisible(true);await Task.Delay(60);
        check("Opening the library suppresses every monitoring pin",pins.FloatingWindows.All(w=>!w.IsVisible));
        app.Settings.MayDockLibrarySortMode="NameAscending";app.ChangeSettings();await Task.Delay(60);
        check("Changing library sort does not re-create or flash monitoring windows",pins.FloatingWindows.All(w=>!w.IsVisible)&&ReferenceEquals(originalPin,pins.DiagnosticPinWindow("cpu")));
        app.SetDesktopLibraryVisible(false);await Task.Delay(60);
        check("Closing the library restores the retained monitoring windows",ReferenceEquals(originalPin,pins.DiagnosticPinWindow("cpu"))&&originalPin.IsVisible);
        string stored=JsonSerializer.Serialize(app.Settings.MayFinderMonitoringPositions);pins.DiagnosticPointer(new(display.Left-100,display.Top-100));
        string[] previewIds=["cpu","ram","gpu","network","disk-activity"];
        void Capture(string phase){foreach(string id in previewIds)StartVisualDiagnostics.Save(pins.DiagnosticPinWindow(id),Path.Combine(directory,"pin-hide-"+phase+"-"+id+".png"),backdrop:UI.Brush("#27343D"));}
        var covered=new VisibilitySnapshot(1,1000,new(42),new(42),new(42),work,display,screen.DeviceName,true,true);visibility.DiagnosticPublish(covered);
        foreach(var item in new[]{("cpu",MonitoringPinHideMode.Left),("ram",MonitoringPinHideMode.Right),("gpu",MonitoringPinHideMode.Top),("network",MonitoringPinHideMode.Bottom)})
        {
            var state=pins.DiagnosticHideState(item.Item1);var plan=MayFinderMonitoringHide.Plan(display,state.RestBounds,scale,new(item.Item1=="network"?64:36,36));
            check("Pin hide native runtime follows nearest physical edge for "+item.Item1,plan.Mode==item.Item2&&state.Translation==plan.Offset&&state.Opacity==1&&!state.Contour.IsEmpty());
            check("Pin hide native presentation remains small and contains original position for "+item.Item1,state.Presentation.Contains(state.RestBounds)&&state.Presentation.Width<=130*scale+2&&state.Presentation.Height<=102*scale+2);
        }
        var center=pins.DiagnosticHideState("disk-activity");
        check("Pin hide desktop center fades glyphs and native glass to zero with an empty click-through contour",center.Translation==new Vector()&&center.Opacity==0&&center.BackdropOpacity==0&&center.Contour.IsEmpty());
        Capture("hidden");
        var promoted=pins.FloatingWindows.OfType<MayFinderFloatingPin>().Where(window=>window.PixelBounds.X<work.Left+20*scale).ToArray();
        check("Pin hide default capacity pins use the same edge policy without saving free positions",promoted.Length>=1&&!app.Settings.MayFinderMonitoringPositions.ContainsKey("disk")&&pins.DiagnosticHideState("disk").Translation.X<0);
        check("Pin hide promoted windows first become visible at their final native presentation bounds",promoted.All(window=>!window.FirstVisibleBounds.IsEmpty&&window.FirstVisibleBounds==MayFinderWindow.ScreenBounds(window)));
        foreach(var item in new[]{("cpu",MonitoringPinHideMode.Left),("ram",MonitoringPinHideMode.Right),("gpu",MonitoringPinHideMode.Top),("network",MonitoringPinHideMode.Bottom)})
        {
            var state=pins.DiagnosticHideState(item.Item1);var restCenter=new Point(state.RestBounds.X+state.RestBounds.Width/2,state.RestBounds.Y+state.RestBounds.Height/2);
            var peek=item.Item2 switch{MonitoringPinHideMode.Left=>new Point(display.Left+scale,restCenter.Y),MonitoringPinHideMode.Right=>new Point(display.Right-scale,restCenter.Y),MonitoringPinHideMode.Top=>new Point(restCenter.X,display.Top+scale),_=>new Point(restCenter.X,display.Bottom-scale)};
            pins.DiagnosticPointer(peek);bool entered=!pins.AutomaticTuckStates[item.Item1];
            pins.DiagnosticPointer(new((peek.X+restCenter.X)/2,(peek.Y+restCenter.Y)/2));bool corridor=!pins.AutomaticTuckStates[item.Item1];
            pins.DiagnosticPointer(restCenter);bool resting=!pins.AutomaticTuckStates[item.Item1];
            pins.DiagnosticPointer(new(display.Left-100,display.Top-100));bool left=pins.AutomaticTuckStates[item.Item1];
            check("Pin hide edge hover remains revealed from peek through corridor to rest then hides on leave for "+item.Item1,entered&&corridor&&resting&&left&&JsonSerializer.Serialize(app.Settings.MayFinderMonitoringPositions)==stored);
        }
        var defaultRest=pins.DiagnosticHideState("disk").RestBounds;pins.DiagnosticPointer(new(display.Left+scale,defaultRest.Y+defaultRest.Height/2));
        check("Pin hide default capacity row returns from its shared edge corridor without saving coordinates",!pins.AutomaticTuckStates["disk"]&&!pins.AutomaticTuckStates["disk:D:"]&&!app.Settings.MayFinderMonitoringPositions.ContainsKey("disk"));
        pins.DiagnosticPointer(new(display.Left-100,display.Top-100));
        pins.DiagnosticPointer(new(center.RestBounds.X+center.RestBounds.Width/2,center.RestBounds.Y+center.RestBounds.Height/2));var shown=pins.DiagnosticHideState("disk-activity");
        check("Pin hide synthetic pointer enter reveals a center pin without translating it",shown.Opacity==1&&shown.BackdropOpacity==1&&shown.Translation==new Vector()&&!shown.Contour.IsEmpty());
        pins.DiagnosticPointer(new(display.Left-100,display.Top-100));center=pins.DiagnosticHideState("disk-activity");
        check("Pin hide synthetic pointer leave fades again without an invisible input blocker",center.Opacity==0&&center.BackdropOpacity==0&&center.Contour.IsEmpty());
        app.Settings.ReduceMotion=false;app.ChangeSettings();
        if(Motion.Enabled)
        {
            // Settings changes now retain the existing pins, rather than
            // recreating them to manufacture a new hide animation. Start a
            // real reveal/hide transition before sampling its midpoint.
            foreach(string id in previewIds)
            {
                pins.DiagnosticSetTucked(id,false);pins.DiagnosticHideProgress(id,1);
                pins.DiagnosticSetTucked(id,true);pins.DiagnosticHideProgress(id,.5);
            }
            Capture("midpoint");
            pins.DiagnosticHideProgress("disk-activity",.5);var midpoint=pins.DiagnosticHideState("disk-activity");
            check("Pin hide center runtime tween fades both native material and glyphs in place",midpoint.Opacity>0&&midpoint.Opacity<1&&Math.Abs(midpoint.BackdropOpacity-midpoint.Opacity)<.001&&midpoint.Translation==new Vector());
            pins.DiagnosticSetTucked("disk-activity",false);var reversed=pins.DiagnosticHideState("disk-activity");
            check("Pin hide runtime reveal reverses from the current fade without an endpoint flash",Math.Abs(reversed.Opacity-midpoint.Opacity)<.001);
        }
        app.Settings.ReduceMotion=true;app.ChangeSettings();visibility.DiagnosticPublish(covered with{Sequence=2,Eligible=false,Frame=Rect.Empty,WindowBounds=Rect.Empty});
        check("Pin hide restore returns temporary default windows to the original capacity row",pins.FloatingWindows.Count==5&&JsonSerializer.Serialize(app.Settings.MayFinderMonitoringPositions)==stored);
        await Task.Delay(40);int index=0;foreach(var window in pins.FloatingWindows)StartVisualDiagnostics.Save(window,Path.Combine(directory,"pin-hide-rest-"+index+++".png"));
        StartVisualDiagnostics.Save(pins,Path.Combine(directory,"pin-hide-default-row.png"));
    }
}
