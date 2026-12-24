using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace MayBi;

// Spark's outings beyond the island. About every quarter of an hour, when the
// person has been still for a few seconds, she hops out of the island head onto
// the dock and the active window's top edge, rests and walks there, trails a
// dragged window on a spring and hops home. She never goes out in games,
// fullscreen video or while MayBi is hidden, and vanishes at once if one starts.
// Off unless the person turns on PetSparkWalks.
public sealed partial class OverlayWindow
{
    private enum SparkDeskStep {Home,Hop,Rest,Walk}
    private SparkDesktopWindow? sparkDesk;
    private readonly DispatcherTimer sparkDeskClock=new(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(20)};
    private readonly DispatcherTimer sparkDeskFrame=new(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(16)};
    private readonly Random sparkDeskRandom=new();
    private DateTime sparkDeskDue=DateTime.MaxValue;
    private SparkDeskStep sparkDeskStep=SparkDeskStep.Home;
    private IReadOnlyList<SparkVisit> sparkDeskVisits=[];
    private int sparkDeskVisit,sparkDeskPart;
    private long sparkDeskStepStarted,sparkDeskLastFrame,sparkDeskLastCheck,sparkDeskQuietSince,sparkDeskHoverSince,sparkDeskNextBlink;
    private double sparkDeskStepLength,sparkDeskHopFlight,sparkDeskHopHeight,sparkDeskFraction,sparkDeskWalkFrom,sparkDeskWalkTo,sparkDeskWalkPhase,sparkDeskHeadOpacity=1;
    private Point sparkDeskHopFrom,sparkDeskFeet;
    private Point? sparkDeskLastTarget;
    private bool sparkDeskHopOut,sparkDeskHopHome,sparkDeskStartled,sparkDeskWindowOk;
    private SparkPerchKind sparkDeskPerch;
    private IntPtr sparkDeskWindow;
    private SparkSpring sparkDeskSpring;
    private Forms.Screen? sparkDeskScreen;
    // While she is away a warm dot keeps her place in the island; clicking it calls her home.
    private readonly Ellipse sparkDeskDot=new(){Width=6,Height=6,IsHitTestVisible=false,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
        Fill=new SolidColorBrush(Color.FromRgb(0xFF,0xC8,0x6F)),Effect=new DropShadowEffect{Color=Color.FromRgb(0xFF,0xC8,0x6F),BlurRadius=9,ShadowDepth=0,Opacity=.9}};
    internal bool SparkDesktopAway=>sparkDeskStep!=SparkDeskStep.Home;
    // Diagnostics only: a recorded outing in isolated runs, with a fixture dock.
    private bool sparkDeskDiagnostic;
    private MayDockCoordinator? sparkDeskDockSource;
    internal string SparkDesktopPhase=>sparkDeskStep==SparkDeskStep.Home?"home":sparkDeskStep==SparkDeskStep.Hop?(sparkDeskHopHome?"hop:home":"hop:"+sparkDeskPerch.ToString().ToLowerInvariant()):
        (sparkDeskStep==SparkDeskStep.Walk?"walk:":"rest:")+sparkDeskPerch.ToString().ToLowerInvariant()+(sparkDeskStartled?":startled":"");
    internal Point? DiagnosticSparkDesktopHead=>closedAssistant.IsVisible&&closedAssistant.ActualWidth>0?closedAssistant.PointToScreen(new Point(closedAssistant.ActualWidth/2,closedAssistant.ActualHeight/2)):null;
    internal int DiagnosticSparkDesktopRecalls {get;private set;}
    // Presses the island head through UI Automation, the same Click a mouse press raises.
    internal void DiagnosticPressSparkHead()
    {
        if(!DiagnosticRun||assistantCharacterButton==null)return;
        (new System.Windows.Automation.Peers.ButtonAutomationPeer(assistantCharacterButton).GetPattern(System.Windows.Automation.Peers.PatternInterface.Invoke) as System.Windows.Automation.Provider.IInvokeProvider)?.Invoke();
    }
    internal string DiagnosticSparkDesktopGates=>$"spark={app.Settings.PetCharacter=="Spark"} walks={app.Settings.PetSparkWalks} reduce={app.Settings.ReduceMotion}/{app.Settings.PetEditorReduceMotion} motion={Motion.Enabled} (system animation {SystemParameters.ClientAreaAnimation}, simplify {Motion.SimplifyEffects}) "+
        $"visible={IsVisible} locked={app.WindowsSessionLocked} hidden={userHidden}/{environmentHidden} tuck={TuckRequested} dockEdit={dockEditing} gamePause={app.GameForegroundPaused} video={app.Settings.VideoModeEnabled} fullscreen={SparkDeskFullscreenForeground()} head={closedAssistant.IsVisible}";
    internal bool DiagnosticSparkDesktopWouldStart=>SparkDeskAllowed&&SparkDeskSafe&&!SparkDeskFullscreenForeground();
    internal bool DiagnosticSparkDesktopOuting(IReadOnlyList<SparkVisit> plan,MayDockCoordinator? dock)
    {
        if(!DiagnosticRun)return false;
        sparkDeskDiagnostic=true;sparkDeskDockSource=dock;
        if(SparkDesktopAway||!DiagnosticSparkDesktopWouldStart)return false;
        return SparkDeskGoOut(plan);
    }

    private bool SparkDeskAllowed=>app.Settings.PetCharacter=="Spark"&&app.Settings.PetSparkWalks&&!app.Settings.ReduceMotion&&!app.Settings.PetEditorReduceMotion&&Motion.Enabled&&(!DiagnosticRun||sparkDeskDiagnostic);
    private bool SparkDeskSafe=>IsVisible&&!app.WindowsSessionLocked&&!userHidden&&!environmentHidden&&!TuckRequested&&!dockEditing&&!app.GameForegroundPaused&&!app.Settings.VideoModeEnabled;
    private bool SparkDeskCanStart=>SparkDeskAllowed&&SparkDeskSafe&&closedAssistant.IsVisible&&!closedAssistant.Asleep&&!expanded&&!peeking&&!assistantOpen&&!assistantPeeking&&!sparkWalkActive&&app.Assistant.State==AssistantState.Idle&&PetIdleInput.Seconds()>=3&&!SparkDeskFullscreenForeground();
    private double SparkDeskScale=>VisualTreeHelper.GetDpi(this).DpiScaleX;

    private void InitializeSparkDesktop()
    {
        sparkDeskClock.Tick+=(_,_)=>SparkDeskClockTick();
        sparkDeskFrame.Tick+=(_,_)=>SparkDeskFrameTick();
        app.SettingsChanged+=SparkDeskSettingsChanged;
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)SparkDeskVanish();};
        Closed+=(_,_)=>
        {
            SparkDeskVanish(false);sparkDeskClock.Stop();app.SettingsChanged-=SparkDeskSettingsChanged;
            sparkDesk?.Close();sparkDesk=null;
        };
        SparkDeskSettingsChanged();
    }

    private void SparkDeskSettingsChanged()
    {
        SparkDeskVanish(false);
        if(!SparkDeskAllowed){sparkDeskClock.Stop();sparkDeskDue=DateTime.MaxValue;return;}
        if(!sparkDeskClock.IsEnabled){sparkDeskDue=DateTime.Now+SparkDesktopWalk.FirstOuting;sparkDeskClock.Start();}
    }

    private void SparkDeskClockTick()
    {
        if(!SparkDeskAllowed){sparkDeskClock.Stop();return;}
        if(SparkDesktopAway||DateTime.Now<sparkDeskDue)return;
        // A busy moment only delays the outing by a little.
        if(!SparkDeskCanStart||!SparkDeskGoOut())sparkDeskDue=DateTime.Now+TimeSpan.FromMinutes(2);
    }

    // Clicking the island head while Spark is away calls her home.
    private bool SparkDeskRecall()
    {
        DiagnosticSparkDesktopRecalls++;
        if(!SparkDesktopAway)return false;
        if(!(sparkDeskStep==SparkDeskStep.Hop&&sparkDeskHopHome))SparkDeskBeginHop(home:true);
        return true;
    }

    private bool SparkDeskGoOut(IReadOnlyList<SparkVisit>? plan=null)
    {
        sparkDeskScreen=Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle);
        var home=SparkDeskHome();if(home==null)return false;
        var window=SparkDeskPickWindow();
        bool dock=SparkDeskLine(SparkPerchKind.Dock,true)!=null;
        sparkDeskVisits=plan??SparkDesktopWalk.Plan(window!=IntPtr.Zero,dock,sparkDeskRandom);
        if(sparkDeskVisits.Count==0)return false;
        sparkDeskWindow=window;sparkDeskWindowOk=window!=IntPtr.Zero;
        if(sparkDesk==null)
        {
            sparkDesk=new SparkDesktopWindow();
            sparkDesk.Poked+=SparkDeskPoked;
            sparkDesk.SentHome+=()=>{if(SparkDesktopAway)SparkDeskBeginHop(home:true);};
        }
        sparkDesk.Spark.Character="Spark";sparkDesk.Spark.ReduceMotion=false;sparkDesk.Spark.ApplyPetSettings();
        sparkDeskHeadOpacity=closedAssistant.Opacity;closedAssistant.Opacity=0;SparkDeskShowDot(true);
        sparkDeskFeet=home.Value;sparkDesk.Pose(.55,.55,0,0);sparkDesk.ShowAt(home.Value,SparkDeskScale);
        sparkDeskVisit=-1;sparkDeskLastFrame=Environment.TickCount64;sparkDeskFrame.Start();
        SparkDeskNextVisit(emerging:true);
        return true;
    }

    private void SparkDeskFrameTick()
    {
        long now=Environment.TickCount64;double dt=(now-sparkDeskLastFrame)/1000d;sparkDeskLastFrame=now;
        if(sparkDesk==null||!SparkDesktopAway){sparkDeskFrame.Stop();return;}
        if(!SparkDeskAllowed||!SparkDeskSafe){SparkDeskVanish();return;}
        // One Spark at a time: the in-island walk never plays while she is out.
        if(sparkWalkActive)StopIslandSparkWalk();
        bool check=now-sparkDeskLastCheck>=250;
        if(check)
        {
            sparkDeskLastCheck=now;
            if(SparkDeskFullscreenForeground()){SparkDeskVanish();return;}
            sparkDeskScreen=Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle);
            SparkDeskShowDot(true);
            // The person reached for the island, or it is her bedtime: Spark goes back to her place.
            if((assistantOpen||assistantPeeking||expanded||closedAssistant.Asleep)&&!(sparkDeskStep==SparkDeskStep.Hop&&sparkDeskHopHome)){SparkDeskBeginHop(home:true);return;}
        }
        double seconds=(now-sparkDeskStepStarted)/1000d,scale=SparkDeskScale;
        if(sparkDeskStep==SparkDeskStep.Hop)SparkDeskHopFrame(seconds,scale);
        else SparkDeskPerchFrame(seconds,dt,scale,check,now);
    }

    private void SparkDeskBeginHop(bool home=false,bool emerging=false)
    {
        if(sparkDesk==null)return;
        sparkDeskHopHome=home;sparkDeskHopOut=emerging;sparkDeskStartled=false;
        var target=SparkDeskHopTarget();
        if(target==null){if(home)SparkDeskVanish();else SparkDeskNextVisit();return;}
        if(sparkDesk.Spark.Pressed)sparkDesk.Spark.Press(false);
        sparkDesk.Spark.StopCountdownGesture();
        double scale=SparkDeskScale;
        sparkDeskHopFrom=sparkDeskFeet;
        sparkDeskHopFlight=SparkDesktopWalk.FlightSeconds(sparkDeskHopFrom,target.Value,scale);
        sparkDeskHopHeight=SparkDesktopWalk.HopHeight(sparkDeskHopFrom,target.Value,scale);
        sparkDeskStep=SparkDeskStep.Hop;sparkDeskStepStarted=Environment.TickCount64;
    }

    private Point? SparkDeskHopTarget()
    {
        if(sparkDeskHopHome)return SparkDeskHome();
        var line=SparkDeskLine(sparkDeskPerch,false);
        return line==null?null:new Point(line.Value.Left+(line.Value.Right-line.Value.Left)*sparkDeskFraction,line.Value.Y);
    }

    private void SparkDeskHopFrame(double seconds,double scale)
    {
        var target=SparkDeskHopTarget();
        if(target==null){if(sparkDeskHopHome)SparkDeskVanish();else SparkDeskNextVisit();return;}
        var pose=SparkDesktopWalk.Hop(seconds,sparkDeskHopFlight);
        double size=sparkDeskHopOut?SparkDesktopWalk.EmergeScale(pose.Travel):sparkDeskHopHome?SparkDesktopWalk.EmergeScale(1-pose.Travel):1;
        sparkDeskFeet=SparkDesktopWalk.HopPoint(sparkDeskHopFrom,target.Value,sparkDeskHopHeight,pose);
        sparkDesk!.Pose(pose.ScaleX*size,pose.ScaleY*size,0,(1-pose.Lift)*size);
        sparkDesk.PlaceFeet(sparkDeskFeet,scale);
        if(!pose.Landed)return;
        if(sparkDeskHopHome){SparkDeskArriveHome();return;}
        sparkDeskSpring.Snap(target.Value);sparkDeskLastTarget=target;sparkDeskFeet=target.Value;
        var visit=sparkDeskVisits[sparkDeskVisit];
        if(sparkDeskPart==0)SparkDeskRest(visit.RestBefore);else SparkDeskRest(visit.RestAfter);
    }

    private void SparkDeskRest(double seconds,bool keepReaction=false)
    {
        sparkDeskStep=SparkDeskStep.Rest;sparkDeskStepLength=seconds;sparkDeskStepStarted=Environment.TickCount64;
        if(!keepReaction)sparkDesk?.Spark.StopCountdownGesture();
        sparkDeskNextBlink=Environment.TickCount64+1200;
    }

    private void SparkDeskPerchFrame(double seconds,double dt,double scale,bool check,long now)
    {
        if(check&&sparkDeskPerch==SparkPerchKind.Window)sparkDeskWindowOk=SparkDeskWindowUsable(sparkDeskWindow,true,out _)&&!SparkDeskSeatCovered(scale);
        var line=SparkDeskLine(sparkDeskPerch,false);
        if(line==null){SparkDeskNextVisit();return;}
        var (left,right,y)=line.Value;
        double previous=sparkDeskFraction;
        if(sparkDeskStep==SparkDeskStep.Walk)
            sparkDeskFraction=sparkDeskWalkFrom+(sparkDeskWalkTo-sparkDeskWalkFrom)*Math.Clamp(seconds/Math.Max(.1,sparkDeskStepLength),0,1);
        var target=new Point(left+(right-left)*sparkDeskFraction,y);
        double jump=sparkDeskLastTarget is Point last?(target-last).Length:0;
        sparkDeskLastTarget=target;
        // A window that jumps far (snapped, moved by a shortcut) gets a hop, not a stretch.
        if(jump>320*scale){SparkDeskBeginHop();return;}
        bool dragged=sparkDeskPerch==SparkPerchKind.Window&&jump-Math.Abs(sparkDeskFraction-previous)*(right-left)>2.5*scale;
        if(dragged)
        {
            sparkDeskQuietSince=now;
            if(!sparkDeskStartled){sparkDeskStartled=true;sparkDesk!.Spark.Press(true);if(sparkDeskStep==SparkDeskStep.Walk)SparkDeskFinishWalk();}
        }
        else if(sparkDeskStartled&&now-sparkDeskQuietSince>600){sparkDeskStartled=false;sparkDesk!.Spark.Press(false);}
        sparkDeskSpring.Step(target,dt);
        var feet=sparkDeskSpring.Position;
        feet.Y=Math.Min(feet.Y,target.Y+6*scale);
        sparkDeskFeet=feet;
        double lean=SparkDesktopWalk.Lean(feet.X-target.X,scale);
        if(sparkDeskStep==SparkDeskStep.Walk)
        {
            double moved=Math.Abs(sparkDeskFraction-previous)*(right-left);
            sparkDeskWalkPhase+=moved/(56*scale);
            sparkDesk!.Spark.SeekPetScene(.25+.5*(sparkDeskWalkPhase%1));
            lean+=Math.Sign(sparkDeskWalkTo-sparkDeskWalkFrom)*3;
        }
        sparkDesk!.Pose(1,1,lean,1);
        sparkDesk.PlaceFeet(feet,scale);
        if(sparkDeskStep==SparkDeskStep.Rest)SparkDeskRestDetails(now,scale);
        if(sparkDeskStep==SparkDeskStep.Rest&&SparkDeskShy(now,scale,right-left))return;
        if(seconds<sparkDeskStepLength||sparkDeskStartled)return;
        if(sparkDeskStep==SparkDeskStep.Walk){SparkDeskFinishWalk();return;}
        var visit=sparkDeskVisits[sparkDeskVisit];
        if(sparkDeskPart==0&&Math.Abs(visit.To-sparkDeskFraction)*(right-left)>40*scale)
        {
            sparkDeskPart=1;sparkDeskWalkFrom=sparkDeskFraction;sparkDeskWalkTo=visit.To;
            sparkDeskStepLength=SparkDesktopWalk.WalkSeconds(sparkDeskWalkFrom,sparkDeskWalkTo,right-left,scale);
            sparkDeskStep=SparkDeskStep.Walk;sparkDeskStepStarted=now;
            sparkDesk.Spark.PlayPetCue(PetCue.IslandWalk);
            return;
        }
        if(sparkDeskPart==0){sparkDeskPart=2;SparkDeskRest(visit.RestAfter);return;}
        SparkDeskNextVisit();
    }

    private void SparkDeskFinishWalk(bool keepReaction=false)
    {
        sparkDeskPart=2;
        SparkDeskRest(sparkDeskVisit>=0&&sparkDeskVisit<sparkDeskVisits.Count?sparkDeskVisits[sparkDeskVisit].RestAfter:4,keepReaction);
        if(sparkDeskStartled)sparkDesk?.Spark.Press(true);
    }

    // While resting she blinks now and then and looks toward the cursor.
    private void SparkDeskRestDetails(long now,double scale)
    {
        if(sparkDesk==null||sparkDeskStartled)return;
        if(now>=sparkDeskNextBlink){sparkDesk.Spark.Blink();sparkDeskNextBlink=now+3000+sparkDeskRandom.Next(3000);}
        if(now-sparkDeskLastCheck<16&&Native.GetCursorPos(out var cursor))
            sparkDesk.Spark.LookAt((cursor.X-sparkDeskFeet.X)/(600*scale),(cursor.Y-(sparkDeskFeet.Y-38*scale))/(400*scale));
    }

    // A cursor that lingers next to her makes her hop a little way along the edge.
    private bool SparkDeskShy(long now,double scale,double length)
    {
        if(!Native.GetCursorPos(out var cursor)){sparkDeskHoverSince=0;return false;}
        var head=new Point(sparkDeskFeet.X,sparkDeskFeet.Y-38*scale);
        bool near=(new Point(cursor.X,cursor.Y)-head).Length<56*scale;
        if(!near){sparkDeskHoverSince=0;return false;}
        if(sparkDeskHoverSince==0){sparkDeskHoverSince=now;return false;}
        if(now-sparkDeskHoverSince<350||length<160*scale)return false;
        sparkDeskHoverSince=0;
        double step=Math.Min(.35,Math.Max(.2,140*scale/length));
        sparkDeskFraction=Math.Clamp(sparkDeskFraction>.5?sparkDeskFraction-step:sparkDeskFraction+step,.08,.92);
        SparkDeskBeginHop();
        return true;
    }

    private void SparkDeskPoked()
    {
        // The poke reaction is already playing; she stops walking to watch you.
        if(sparkDeskStep==SparkDeskStep.Walk)SparkDeskFinishWalk(keepReaction:true);
        else if(sparkDeskStep==SparkDeskStep.Rest)sparkDeskStepStarted=Environment.TickCount64;
    }

    private void SparkDeskNextVisit(bool emerging=false)
    {
        while(++sparkDeskVisit<sparkDeskVisits.Count)
        {
            var visit=sparkDeskVisits[sparkDeskVisit];
            if(visit.Kind==SparkPerchKind.Window)
            {
                sparkDeskWindow=SparkDeskPickWindow();sparkDeskWindowOk=sparkDeskWindow!=IntPtr.Zero;
                if(!sparkDeskWindowOk)continue;
            }
            else if(SparkDeskLine(SparkPerchKind.Dock,true)==null)continue;
            sparkDeskPerch=visit.Kind;sparkDeskFraction=visit.From;sparkDeskPart=0;sparkDeskWalkPhase=0;
            SparkDeskBeginHop(emerging:emerging);
            return;
        }
        SparkDeskBeginHop(home:true);
    }

    private void SparkDeskArriveHome()
    {
        sparkDesk?.Put();closedAssistant.Opacity=sparkDeskHeadOpacity;SparkDeskShowDot(false);
        sparkDeskStep=SparkDeskStep.Home;sparkDeskFrame.Stop();
        sparkDeskDue=DateTime.Now+SparkDesktopWalk.NextOuting(sparkDeskRandom);
        if(closedAssistant.IsVisible)closedAssistant.Blink();
    }

    private void SparkDeskVanish(bool reschedule=true)
    {
        sparkDeskFrame.Stop();
        if(!SparkDesktopAway&&sparkDesk?.IsVisible!=true)return;
        sparkDesk?.Put();closedAssistant.Opacity=sparkDeskHeadOpacity;SparkDeskShowDot(false);sparkDeskStep=SparkDeskStep.Home;
        if(reschedule&&SparkDeskAllowed)sparkDeskDue=DateTime.Now+SparkDesktopWalk.NextOuting(sparkDeskRandom);
    }

    private void SparkDeskShowDot(bool show)
    {
        if(!show||!closedAssistant.IsVisible||closedAssistant.ActualWidth<=0){assistantCharacterHost.Children.Remove(sparkDeskDot);return;}
        if(!assistantCharacterHost.Children.Contains(sparkDeskDot))assistantCharacterHost.Children.Add(sparkDeskDot);
        var center=closedAssistant.TranslatePoint(new Point(closedAssistant.ActualWidth/2,closedAssistant.ActualHeight/2),assistantCharacterHost);
        sparkDeskDot.Margin=new Thickness(center.X-sparkDeskDot.Width/2,center.Y-sparkDeskDot.Height/2,0,0);
    }

    private Point? SparkDeskHome()
    {
        if(!closedAssistant.IsVisible||closedAssistant.ActualWidth<=0||PresentationSource.FromVisual(closedAssistant)==null)return null;
        return closedAssistant.PointToScreen(new Point(closedAssistant.ActualWidth/2,closedAssistant.ActualHeight*.92));
    }

    private (double Left,double Right,double Y)? SparkDeskLine(SparkPerchKind kind,bool full)
    {
        double scale=SparkDeskScale;var screen=sparkDeskScreen;if(screen==null)return null;
        if(kind==SparkPerchKind.Dock)
        {
            var bar=(sparkDeskDockSource??app.DesktopDock)?.Dock?.VisibleBarPixels??Rect.Empty;
            var dock=SparkDesktopWalk.DockSeat(bar,ToRect(screen.Bounds),scale);
            return dock==null?null:(dock.Value.Left,dock.Value.Right,bar.Top);
        }
        if(!(full?SparkDeskWindowUsable(sparkDeskWindow,true,out var frame):sparkDeskWindowOk&&SparkDeskWindowUsable(sparkDeskWindow,false,out frame)))return null;
        var seat=SparkDesktopWalk.WindowSeat(frame,ToRect(screen.WorkingArea),scale);
        return seat==null?null:(seat.Value.Left,seat.Value.Right,frame.Top);
    }

    private IntPtr SparkDeskPickWindow()
    {
        var window=Native.GetForegroundWindow();
        if(!SparkDeskWindowUsable(window,true,out var frame)||sparkDeskScreen==null)return IntPtr.Zero;
        return SparkDesktopWalk.WindowSeat(frame,ToRect(sparkDeskScreen.WorkingArea),SparkDeskScale)==null?IntPtr.Zero:window;
    }

    // full adds the slower checks: someone else's visible window on Spark's display, not maximized, not cloaked.
    private bool SparkDeskWindowUsable(IntPtr window,bool full,out Rect frame)
    {
        frame=Rect.Empty;
        if(window==IntPtr.Zero||!Native.IsWindowVisible(window)||Native.IsIconic(window))return false;
        if(SparkDeskNative.FrameBounds(window,9,out var r,Marshal.SizeOf<Native.Rect>())!=0&&!Native.GetWindowRect(window,out r))return false;
        if(r.Right<=r.Left||r.Bottom<=r.Top)return false;
        frame=new Rect(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top);
        if(!full)return true;
        if(!Native.IsExternalWindow(window)||SparkDeskNative.IsZoomed(window))return false;
        if(SparkDeskNative.Cloaked(window,14,out int cloaked,4)==0&&cloaked!=0)return false;
        return sparkDeskScreen!=null&&Forms.Screen.FromHandle(window).DeviceName==sparkDeskScreen.DeviceName;
    }

    // Another window over the edge where she stands would leave her standing on nothing.
    private bool SparkDeskSeatCovered(double scale)
    {
        var point=new Native.Point{X=(int)Math.Round(sparkDeskFeet.X),Y=(int)Math.Round(sparkDeskFeet.Y+12*scale)};
        var under=SparkDeskNative.WindowFromPoint(point);
        if(under==IntPtr.Zero)return false;
        var root=SparkDeskNative.GetAncestor(under,2);
        if(root==sparkDeskWindow)return false;
        // MayBi's own overlays (window glow, focus dim, soft windows) are not other windows.
        SparkDeskNative.GetWindowThreadProcessId(root,out uint process);
        return process!=Environment.ProcessId;
    }

    // Games and videos: a window with no caption covering its whole display.
    private static bool SparkDeskFullscreenForeground()
    {
        var window=Native.GetForegroundWindow();
        if(!Native.IsExternalWindow(window)||!Native.GetWindowRect(window,out var r))return false;
        bool captioned=(Native.GetWindowLong(window,-16)&0x00C00000)==0x00C00000;
        return SparkDesktopWalk.CoversDisplay(new Rect(r.Left,r.Top,Math.Max(0,r.Right-r.Left),Math.Max(0,r.Bottom-r.Top)),ToRect(Forms.Screen.FromHandle(window).Bounds),captioned);
    }

    private static Rect ToRect(System.Drawing.Rectangle rectangle)=>new(rectangle.X,rectangle.Y,rectangle.Width,rectangle.Height);

    private static class SparkDeskNative
    {
        [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]internal static extern int FrameBounds(IntPtr window,int attribute,out Native.Rect rect,int size);
        [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]internal static extern int Cloaked(IntPtr window,int attribute,out int value,int size);
        [DllImport("user32.dll")]internal static extern bool IsZoomed(IntPtr window);
        [DllImport("user32.dll")]internal static extern IntPtr WindowFromPoint(Native.Point point);
        [DllImport("user32.dll")]internal static extern IntPtr GetAncestor(IntPtr window,uint flags);
        [DllImport("user32.dll")]internal static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
    }
}
