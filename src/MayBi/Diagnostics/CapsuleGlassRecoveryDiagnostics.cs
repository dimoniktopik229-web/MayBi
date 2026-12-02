using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

// Fault injection affects only these process-owned synthetic windows. Screen
// evidence is refused unless the opaque fixture covers every captured pixel.
internal static class CapsuleGlassRecoveryDiagnostics
{
    private sealed class BrightCheckerboard:FrameworkElement
    {
        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(UI.Brush("#D7E1E4"),null,new Rect(RenderSize));
            for(int y=0;y<ActualHeight;y+=10)for(int x=0;x<ActualWidth;x+=10)
                if((x/10+y/10)%2==0)dc.DrawRectangle(UI.Brush("#F7FAFB"),null,new Rect(x,y,Math.Min(10,ActualWidth-x),Math.Min(10,ActualHeight-y)));
        }
    }
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!MayFinderCompositionDiagnostics.CanRunVisibleFixture(Environment.GetCommandLineArgs()))throw new InvalidOperationException("Glass startup fixture requires --isolated-diagnostics and --allow-visible-composition-fixture.");
        var conditions=SettingsBackdrop.ReadConditions();
        if(!OperatingSystem.IsWindowsVersionAtLeast(10,0,22000)||conditions.HighContrast||!conditions.Transparency||conditions.EnergySaver||conditions.Remote)
            throw new InvalidOperationException("Native startup evidence requires local Windows 11 with system transparency available; no system setting will be changed.");
        var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];double scale=Native.Scale(screen);var area=screen.WorkingArea;
        var fixture=new StableWindow{Title="MayBi synthetic startup glass checkerboard",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Left=(area.Left+32)/scale,Top=(area.Top+64)/scale,Width=840,Height=260,Topmost=true,ShowInTaskbar=false,ShowActivated=false,Background=Brushes.White,Content=new BrightCheckerboard()};
        var probes=new List<StableWindow>();var evidence=new List<object>();
        async Task Settle(int ms=160){await Task.Delay(ms);DwmFlush();}
        System.Drawing.Rectangle Bounds(Window window)
        {if(!Native.GetWindowRect(new WindowInteropHelper(window).Handle,out var r))throw new InvalidOperationException("Missing synthetic HWND.");return new(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top);}
        void Covered(System.Drawing.Rectangle rect)
        {
            if(!fixture.IsVisible||!Bounds(fixture).Contains(rect)||!screen.Bounds.Contains(rect))throw new InvalidOperationException("Synthetic startup checkerboard does not fully cover the capture.");
            bool reached=false,foreign=false;uint own=(uint)Environment.ProcessId;var handle=new WindowInteropHelper(fixture).Handle;
            EnumWindows((window,_)=>
            {
                if(window==handle){reached=true;return false;}
                if(!Native.IsWindowVisible(window)||!Native.GetWindowRect(window,out var r)||!new System.Drawing.Rectangle(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top).IntersectsWith(rect))return true;
                DwmGetWindowAttribute(window,14,out int cloaked,4);if(cloaked!=0)return true;
                GetWindowThreadProcessId(window,out uint process);if(process!=own){foreign=true;return false;}return true;
            },IntPtr.Zero);
            if(!reached||foreign)throw new InvalidOperationException("Foreign content overlaps synthetic startup fixture; capture refused.");
        }
        System.Drawing.Bitmap Capture(string name)
        {
            var rect=Bounds(fixture);Covered(rect);DwmFlush();var image=new System.Drawing.Bitmap(rect.Width,rect.Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try{using(var graphics=System.Drawing.Graphics.FromImage(image))graphics.CopyFromScreen(rect.Location,System.Drawing.Point.Empty,rect.Size);Covered(rect);image.Save(Path.Combine(directory,name+".png"));return image;}
            catch{image.Dispose();throw;}
        }
        StableWindow Probe(int index,string caption,bool fail=false)
        {
            var label=UI.Text(caption,12,Brushes.White);label.HorizontalAlignment=HorizontalAlignment.Center;label.VerticalAlignment=VerticalAlignment.Center;
            var card=(SurfaceBorder)MayFinderAppearance.Card(label,18,true);
            var window=new StableWindow{Title="MayBi synthetic "+caption,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Left=fixture.Left+24+index*264,Top=fixture.Top+72,Width=240,Height=62,AllowsTransparency=true,Background=Brushes.Transparent,Topmost=true,ShowInTaskbar=false,ShowActivated=false,Content=card};
            MayFinderGlass.Attach(window,18,()=>card.Contour);if(fail)MayFinderGlass.DiagnosticFailNextCreation(window);probes.Add(window);return window;
        }
        void ApplyOften(Window window){for(int repeat=0;repeat<100;repeat++)MayFinderGlass.Apply(window);}
        try
        {
            app.MayFinder?.HidePanel();app.MayFinder?.TrafficWindow.Hide();app.MayFinder?.ToolsWindow.Hide();app.StartMenu?.Hide();app.ActiveSettingsWindow?.Hide();island.Hide();
            app.Settings.MayFinderStyle="Glass";app.Settings.EcoMode=false;app.Settings.ReduceMotion=true;Motion.Configure(app.Settings);
            fixture.Show();await Settle();using var baseline=Capture("glass-startup-bright-baseline");
            var failed=Probe(0,"Synthetic traffic",true);var controls=Probe(1,"Synthetic controls");var activity=Probe(2,"Synthetic activity");
            failed.Show();controls.Show();activity.Show();
            await Settle();
            check("A single startup compositor failure keeps only its own capsule in recoverable fallback",!MayFinderGlass.BackdropActive(failed)&&MayFinderGlass.RecoveryPending(failed)&&MayFinderGlass.BackdropActive(controls)&&MayFinderGlass.BackdropActive(activity));
            int firstAttempts=MayFinderGlass.CreationAttemptCount(failed);ApplyOften(failed);
            check("Frequent producer refreshes cannot bypass pending native retry backoff",firstAttempts==1&&MayFinderGlass.CreationAttemptCount(failed)==firstAttempts);
            // Wait on actual dispatcher-timer recovery, never the accelerated
            // diagnostic clock used later to cover retry-budget exhaustion.
            var automaticRecoveryWait=Stopwatch.StartNew();var beforeAutomaticRecovery=MayFinderGlass.RecoveryDetails(failed);
            while(automaticRecoveryWait.ElapsedMilliseconds<3000&&(!MayFinderGlass.BackdropActive(failed)||MayFinderGlass.RecoveryPending(failed)))await Task.Delay(25);
            var afterAutomaticRecovery=MayFinderGlass.RecoveryDetails(failed);
            evidence.Add(new{Stage="Automatic timer recovery",WaitMilliseconds=automaticRecoveryWait.ElapsedMilliseconds,Before=beforeAutomaticRecovery,After=afterAutomaticRecovery});
            check("Unchanged Glass policy recovers automatically after the compositor becomes ready",MayFinderGlass.BackdropActive(failed)&&afterAutomaticRecovery.CreationAttempts==2&&!afterAutomaticRecovery.Pending&&afterAutomaticRecovery.TimerTicks>=1);
            await Settle();
            using var recovered=Capture("glass-startup-bright-recovered");var fixtureBounds=Bounds(fixture);
            foreach(var probe in probes)
            {
                var rect=Bounds(probe);rect.Offset(-fixtureBounds.Left,-fixtureBounds.Top);
                double Contrast(System.Drawing.Bitmap image)
                {
                    var samples=new List<double>();int y=rect.Bottom-(int)Math.Round(10*scale);
                    for(int x=rect.Left+(int)(40*scale);x<rect.Right-(int)(40*scale);x++){var c=image.GetPixel(x,y);samples.Add((c.R+c.G+c.B)/3d);}
                    double mean=samples.Average();return Math.Sqrt(samples.Average(value=>(value-mean)*(value-mean)));
                }
                double ratio=Contrast(recovered)/Math.Max(1,Contrast(baseline));var handle=MayFinderGlass.BackdropHandle(probe);
                check("Recovered native glass visibly blurs the bright synthetic backdrop: "+probe.Title,Native.IsWindowVisible(handle)&&ratio<.7);
                // A capsule's top edge deliberately fills the notch shoulders,
                // including (0,0). Probe the real transparent lower corners.
                var contour=((SurfaceBorder)probe.Content).Contour;
                var leftCorner=new Point(1,probe.ActualHeight-1);var rightCorner=new Point(probe.ActualWidth-1,probe.ActualHeight-1);var center=new Point(probe.ActualWidth/2,probe.ActualHeight/2);
                IntPtr NativeHit(Point local)
                {
                    var physical=probe.PointToScreen(local);
                    return SendMessage(new WindowInteropHelper(probe).Handle,0x84,IntPtr.Zero,MayFinderCompositionDiagnostics.HitPoint((int)Math.Round(physical.X),(int)Math.Round(physical.Y)));
                }
                check("Recovered capsule retains shaped click-through corners: "+probe.Title,
                    !contour.FillContains(leftCorner)&&!contour.FillContains(rightCorner)&&contour.FillContains(center)&&
                    !MayFinderGlass.Contains(probe,leftCorner)&&!MayFinderGlass.Contains(probe,rightCorner)&&MayFinderGlass.Contains(probe,center)&&
                    NativeHit(leftCorner)==new IntPtr(-1)&&NativeHit(rightCorner)==new IntPtr(-1)&&NativeHit(center)!=new IntPtr(-1));
                evidence.Add(new{probe.Title,Attempts=MayFinderGlass.CreationAttemptCount(probe),Native=MayFinderGlass.BackdropActive(probe),NativeVisible=Native.IsWindowVisible(handle),ContrastRatio=ratio,Status=MayFinderGlass.Status(probe)});
            }
            int attempts=MayFinderGlass.CreationAttemptCount(failed);var nativeCounts=MayFinderGlass.NativePositionCounts(failed);ApplyOften(failed);await Settle(700);
            check("Successful Glass has no pending retry or repeated native creation/position work",!MayFinderGlass.RecoveryPending(failed)&&MayFinderGlass.CreationAttemptCount(failed)==attempts&&MayFinderGlass.NativePositionCounts(failed)==nativeCounts);

            foreach(bool stall in new[]{false,true})
            {
                int beforeCommitFailure=MayFinderGlass.CreationAttemptCount(failed);
                MayFinderGlass.DiagnosticFailNextCommit(failed,stall);MayFinderGlass.Apply(failed);
                var pendingHandle=MayFinderGlass.BackdropHandle(failed);
                check("Initial composition "+(stall?"timeout":"failure")+" never exposes an uncommitted native HWND",MayFinderGlass.FirstCommitPending(failed)&&!Native.IsWindowVisible(pendingHandle));
                var wait=Stopwatch.StartNew();
                while(wait.ElapsedMilliseconds<4500&&(!MayFinderGlass.BackdropActive(failed)||MayFinderGlass.RecoveryPending(failed)))await Task.Delay(25);
                check("Initial composition "+(stall?"timeout":"failure")+" recovers through the bounded startup retry",MayFinderGlass.BackdropActive(failed)&&!MayFinderGlass.RecoveryPending(failed)&&MayFinderGlass.CreationAttemptCount(failed)==beforeCommitFailure+2);
                evidence.Add(new{Stage=stall?"Initial commit timeout recovery":"Initial commit failure recovery",WaitMilliseconds=wait.ElapsedMilliseconds,Details=MayFinderGlass.RecoveryDetails(failed)});
            }

            MayFinderGlass.DiagnosticFailNextCommit(failed,failures:100);int commitBudgetStart=MayFinderGlass.CreationAttemptCount(failed);MayFinderGlass.Apply(failed);await Settle(25);
            for(int retry=0;retry<6;retry++){MayFinderGlass.DiagnosticRetryNow(failed);await Settle(25);}
            int commitBudgetEnd=MayFinderGlass.CreationAttemptCount(failed);ApplyOften(failed);MayFinderGlass.DiagnosticRetryNow(failed);await Settle(25);
            check("Repeated asynchronous commit failure also stops after the six scheduled retries",commitBudgetEnd-commitBudgetStart==7&&MayFinderGlass.CreationAttemptCount(failed)==commitBudgetEnd&&!MayFinderGlass.RecoveryPending(failed));
            MayFinderGlass.DiagnosticAllowCreation(failed);SendMessage(new WindowInteropHelper(failed).Handle,0x31E,IntPtr.Zero,IntPtr.Zero);await Settle();
            check("DWM readiness rearms native glass after asynchronous commit retry exhaustion",MayFinderGlass.BackdropActive(failed)&&!MayFinderGlass.RecoveryPending(failed));

            MayFinderGlass.DiagnosticFailNextCreation(failed,100);MayFinderGlass.Apply(failed);int exhaustedStart=MayFinderGlass.CreationAttemptCount(failed);
            for(int retry=0;retry<6;retry++){ApplyOften(failed);MayFinderGlass.DiagnosticRetryNow(failed);}
            int exhausted=MayFinderGlass.CreationAttemptCount(failed);ApplyOften(failed);MayFinderGlass.DiagnosticRetryNow(failed);
            check("Repeated native failure stops after six scheduled retries even with frequent producer refreshes",exhausted-exhaustedStart==6&&MayFinderGlass.CreationAttemptCount(failed)==exhausted&&!MayFinderGlass.RecoveryPending(failed));
            // A real WM_DWMCOMPOSITIONCHANGED notification re-arms recovery even
            // with the same style/policy, after the finite startup budget expired.
            MayFinderGlass.DiagnosticAllowCreation(failed);
            SendMessage(new WindowInteropHelper(failed).Handle,0x31E,IntPtr.Zero,IntPtr.Zero);await Settle();
            check("DWM readiness notification restores Glass after exhausted startup recovery",MayFinderGlass.BackdropActive(failed)&&!MayFinderGlass.RecoveryPending(failed));
            foreach(string style in new[]{"Dark","Light"})
            {
                app.Settings.MayFinderStyle=style;MayFinderGlass.Apply(failed);
                check("Explicit "+style+" disables native glass and its retries",!MayFinderGlass.BackdropActive(failed)&&!MayFinderGlass.RecoveryPending(failed));
            }
            app.Settings.MayFinderStyle="Glass";app.Settings.EcoMode=true;Motion.Configure(app.Settings);MayFinderGlass.Apply(failed);
            check("Eco policy disables native material and retry scheduling",!MayFinderGlass.BackdropActive(failed)&&!MayFinderGlass.RecoveryPending(failed));
            app.Settings.EcoMode=false;app.Settings.AccessibilityHighContrast=true;Motion.Configure(app.Settings);Accessibility.Configure(app.Settings);MayFinderGlass.Apply(failed);
            check("Application high contrast disables native material and retry scheduling",!MayFinderGlass.BackdropActive(failed)&&!MayFinderGlass.RecoveryPending(failed));
            app.Settings.AccessibilityHighContrast=false;Accessibility.Configure(app.Settings);MayFinderGlass.Apply(failed);await Settle();
            check("Leaving explicit safety policy restores the chosen Glass style",MayFinderGlass.BackdropActive(failed)&&!MayFinderGlass.RecoveryPending(failed)&&app.Settings.MayFinderStyle=="Glass");
            MayFinderGlass.DiagnosticFailNextCommit(failed,stall:true);MayFinderGlass.Apply(failed);failed.Close();probes.Remove(failed);await Settle(25);
            check("Closing a capsule cancels its pending initial commit and startup recovery",!MayFinderGlass.FirstCommitPending(failed)&&!MayFinderGlass.RecoveryPending(failed));
        }
        finally
        {
            foreach(var probe in probes)probe.Close();fixture.Close();
            app.Settings.EcoMode=false;app.Settings.AccessibilityHighContrast=false;Accessibility.Configure(app.Settings);Motion.Configure(app.Settings);
            File.WriteAllText(Path.Combine(directory,"glass-startup-recovery-proof.json"),JsonSerializer.Serialize(evidence,new JsonSerializerOptions{WriteIndented=true}));
        }
    }
    private delegate bool WindowEnum(IntPtr window,IntPtr data);
    [DllImport("user32.dll")]private static extern bool EnumWindows(WindowEnum callback,IntPtr data);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    [DllImport("user32.dll")]private static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wp,IntPtr lp);
    [DllImport("dwmapi.dll")]private static extern int DwmFlush();
    [DllImport("dwmapi.dll")]private static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out int value,int size);
}
