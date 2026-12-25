using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace MayBi;

// Runs the real desktop effect windows for a few seconds on an isolated profile: they must be
// click-through, never topmost, sit right above the desktop icons, pause on request and stay cheap.
internal static class DesktopEffectsDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Desktop effect checks require isolated diagnostics.");
        Directory.CreateDirectory(directory);
        var settings=app.Settings;
        settings.DesktopEffect="Snow";settings.DesktopEffectPauseCovered=false;settings.DesktopEffectPauseGames=true;settings.DesktopEffectPauseBattery=false;settings.GameBoostEnabled=false;
        using var effects=new DesktopEffectsController(app);
        await Task.Delay(1500);
        int screens=System.Windows.Forms.Screen.AllScreens.Length;
        check("One effect window per display",effects.WindowCount==screens);
        check("Windows animations are on for this check",Motion.Enabled);
        var windows=effects.Windows.ToArray();
        check("Effect windows are shown and animating",windows.All(w=>w.IsVisible&&w.Running&&w.Layer.IsRunning||!Motion.Enabled));
        foreach(var window in windows)
        {
            int extended=GetWindowLong(window.Handle,-20);
            check("Effect window is click-through, layered, never activated and a tool window",(extended&0x20)!=0&&(extended&0x80000)!=0&&(extended&0x08000000)!=0&&(extended&0x80)!=0);
            check("Effect window is not topmost",(extended&0x8)==0);
            GetWindowRect(window.Handle,out var rect);
            var point=new POINT{X=(rect.Left+rect.Right)/2,Y=(rect.Top+rect.Bottom)/2};
            check("A click at the middle of the display does not land on the effect",WindowFromPoint(point)!=window.Handle);
            check("Effect window sits right above the desktop icons",DesktopEffectsWindow.WindowAbove(DesktopEffectsWindow.DesktopIconsHost())==window.Handle||windows.Length>1);
        }
        check("Effect draws particles",windows.All(w=>w.Layer.ParticleCount>0));
        await Task.Delay(500);
        double running=await Measure(effects,6000);
        Game(app,true);effects.Refresh();
        check("Gaming mode pauses every display",effects.PauseReason=="Game"&&windows.All(w=>!w.IsVisible&&!w.Running));
        double paused=await Measure(effects,4000);
        Game(app,false);effects.Refresh();
        check("Leaving Gaming mode resumes",windows.All(w=>w.IsVisible&&w.Running)||!Motion.Enabled);
        foreach(var kind in new[]{"Rain","Sakura","Leaves","Fireflies","Stars","Fog"})
        {
            settings.DesktopEffect=kind;effects.SettingsChanged();await Task.Delay(400);
            check(kind+" draws particles",windows.All(w=>w.Layer.ParticleCount>0&&w.Layer.Current.Kind==kind));
        }
        await Settle(app,effects,settings,check);
        await Load(effects,settings,directory,check);
        settings.DesktopEffect="Seasons";effects.SettingsChanged();await Task.Delay(400);
        check("By season draws the effect of the season",effects.Kind==DesktopEffectPolicy.Season(DateTime.Now,settings.WeatherLatitude)&&effects.Windows.All(w=>w.Layer.Current.Kind==effects.Kind));
        settings.DesktopEffect="None";effects.SettingsChanged();
        check("Turning the effect off closes its windows",effects.WindowCount==0);
        File.WriteAllText(Path.Combine(directory,"desktop-effects-load.txt"),$"running {running:0.00}% of all cores; paused {paused:0.00}%");
        check($"A paused effect costs a fraction (running {running:0.0}% of all cores, paused {paused:0.0}%)",paused<running/2);
    }

    // What a game in front does; video mode keeps the app from taking it back at its next look around.
    private static void Game(App app,bool on){app.Settings.VideoModeEnabled=on;app.SetGameForegroundPaused(on);}

    // A window of our own stands in for a program's window: snow gathers on it, falls when it moves, comes back,
    // and goes with the switch. Rain breaks on it instead.
    private static async Task Settle(App app,DesktopEffectsController effects,Settings settings,Action<string,bool> check)
    {
        settings.DesktopEffect="Snow";settings.DesktopEffectSettle=false;effects.SettingsChanged();
        check("Nothing settles while the switch is off",effects.Settle==null);
        var window=new System.Windows.Window{Title="Settle check",ShowActivated=false,Width=420,Height=220,Left=120,Top=160};
        try
        {
            window.Show();settings.DesktopEffectSettle=true;effects.SettingsChanged();
            var handle=new System.Windows.Interop.WindowInteropHelper(window).Handle;
            SettledEdgeWindow? Edge()=>effects.Settle?.Edges.FirstOrDefault(edge=>edge.Target.Window==handle);
            await Task.Delay(1500);
            var first=Edge();
            check("Snow gathers on a window",first!=null&&first.Edge.Gathered is >0 and <.5);
            check("The snow stands right above its window",first!=null&&Below(first.Handle)==handle);
            if(first!=null)
            {
                int extended=GetWindowLong(first.Handle,-20);
                check("Settled snow is click-through, never activated and not topmost",(extended&0x20)!=0&&(extended&0x08000000)!=0&&(extended&0x80)!=0&&(extended&0x8)==0);
                GetWindowRect(first.Handle,out var rect);
                check("The snow's window matches the edge",Math.Abs(rect.Left+(rect.Right-rect.Left)/2.0-(first.Target.Frame.X+first.Target.Frame.Width/2))<=2&&rect.Top<first.Target.Frame.Y&&rect.Bottom>first.Target.Frame.Y);
            }
            await Task.Delay(5500);
            check("The snow is full after about six seconds",Edge()?.Edge.Gathered>.98);
            window.Left+=60;await Task.Delay(550);
            check("Moving the window drops its snow",effects.Settle?.Falling==1&&Edge()!=first);
            await Task.Delay(2200);
            check("New snow gathers where the window stands now",effects.Settle?.Falling==0&&Edge() is {} again&&again!=first&&again.Edge.Gathered<.5);
            settings.DesktopEffect="Rain";effects.SettingsChanged();await Task.Delay(900);
            check("Rain breaks on the window instead",Edge()!=null&&Edge()!.Edge.Gathered==1);
            Game(app,true);effects.Refresh();
            check("Gaming mode clears what settled",effects.Settle==null);
            Game(app,false);effects.Refresh();await Task.Delay(900);
            window.WindowState=System.Windows.WindowState.Minimized;await Task.Delay(900);
            check("A minimized window keeps nothing",effects.Settle!=null&&Edge()==null);
            settings.DesktopEffectSettle=false;effects.SettingsChanged();
            check("Turning the switch off clears everything",effects.Settle==null);
        }
        finally{window.Close();settings.DesktopEffectSettle=false;}
    }

    // The same machine, the same seconds: how the finer looks compare with the classic one.
    private static async Task Load(DesktopEffectsController effects,Settings settings,string directory,Action<string,bool> check)
    {
        var lines=new System.Collections.Generic.List<string>();var cost=new System.Collections.Generic.Dictionary<string,double>();int usual=settings.DesktopEffectIntensity;
        // "Few" tells what the window itself costs, apart from what falls in it.
        foreach(string kind in new[]{"Snow","Rain"})
        foreach(var (style,intensity,settle) in Settings.DesktopEffectParticleStyles.Select(style=>(style,usual,false)).Append(("Soft",5,false)).Append(("Soft",usual,true)))
        {
            settings.DesktopEffect=kind;settings.DesktopEffectParticleStyle=style;settings.DesktopEffectIntensity=intensity;settings.DesktopEffectSettle=settle;effects.SettingsChanged();await Task.Delay(800);
            double load=await Measure(effects,5000);
            if(intensity==usual&&!settle)cost[kind+style]=load;
            string line=$"{kind} {style}{(intensity<usual?" few":"")}{(settle?" with settling":"")}: {load:0.00}% of all cores, {effects.Windows.Sum(w=>w.Layer.ParticleCount)} particles, renderer tier {System.Windows.Media.RenderCapability.Tier>>16}";
            lines.Add(line);check("Measured "+line,effects.Windows.All(w=>w.Layer.IsRunning||!Motion.Enabled));
        }
        // Without a graphics card (a build server) the processor draws everything, so only the ratio says something.
        foreach(string kind in new[]{"Snow","Rain"})check($"{kind} Soft costs {cost[kind+"Soft"]/Math.Max(.1,cost[kind+"Classic"]):0.0} times Classic, Depth {cost[kind+"Depth"]/Math.Max(.1,cost[kind+"Classic"]):0.0}",cost[kind+"Soft"]<3*Math.Max(1,cost[kind+"Classic"]));
        settings.DesktopEffectParticleStyle="Soft";settings.DesktopEffectIntensity=usual;settings.DesktopEffectSettle=false;
        File.WriteAllLines(Path.Combine(directory,"desktop-effects-styles.txt"),lines);
    }

    // The next visible window under this one.
    private static IntPtr Below(IntPtr window)
    {
        do window=GetWindow(window,2);while(window!=IntPtr.Zero&&!IsWindowVisible(window));
        return window;
    }

    private static async Task<double> Measure(DesktopEffectsController effects,int ms)
    {
        var process=Process.GetCurrentProcess();process.Refresh();
        var start=process.TotalProcessorTime;var clock=Stopwatch.StartNew();
        await Task.Delay(ms);
        process.Refresh();
        return (process.TotalProcessorTime-start).TotalMilliseconds/clock.Elapsed.TotalMilliseconds/Environment.ProcessorCount*100;
    }

    [StructLayout(LayoutKind.Sequential)]private struct POINT{public int X,Y;}
    [StructLayout(LayoutKind.Sequential)]private struct RECT{public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")]private static extern IntPtr GetWindow(IntPtr window,uint command);
    [DllImport("user32.dll")]private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")]private static extern int GetWindowLong(IntPtr window,int index);
    [DllImport("user32.dll")]private static extern bool GetWindowRect(IntPtr window,out RECT rect);
    [DllImport("user32.dll")]private static extern IntPtr WindowFromPoint(POINT point);
}
