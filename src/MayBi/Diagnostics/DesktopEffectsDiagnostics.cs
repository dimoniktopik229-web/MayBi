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
        settings.GameBoostEnabled=true;effects.Refresh();
        check("Gaming mode pauses every display",effects.PauseReason=="Game"&&windows.All(w=>!w.IsVisible&&!w.Running));
        double paused=await Measure(effects,4000);
        settings.GameBoostEnabled=false;effects.Refresh();
        check("Leaving Gaming mode resumes",windows.All(w=>w.IsVisible&&w.Running)||!Motion.Enabled);
        foreach(var kind in new[]{"Rain","Sakura","Leaves","Fireflies","Stars","Fog"})
        {
            settings.DesktopEffect=kind;effects.SettingsChanged();await Task.Delay(400);
            check(kind+" draws particles",windows.All(w=>w.Layer.ParticleCount>0&&w.Layer.Current.Kind==kind));
        }
        settings.DesktopEffect="Seasons";effects.SettingsChanged();await Task.Delay(400);
        check("By season draws the effect of the season",effects.Kind==DesktopEffectPolicy.Season(DateTime.Now,settings.WeatherLatitude)&&effects.Windows.All(w=>w.Layer.Current.Kind==effects.Kind));
        settings.DesktopEffect="None";effects.SettingsChanged();
        check("Turning the effect off closes its windows",effects.WindowCount==0);
        File.WriteAllText(Path.Combine(directory,"desktop-effects-load.txt"),$"running {running:0.00}% of all cores; paused {paused:0.00}%");
        check($"Effects stay light (running {running:0.0}% of all cores, paused {paused:0.0}%)",running<6);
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
    [DllImport("user32.dll")]private static extern int GetWindowLong(IntPtr window,int index);
    [DllImport("user32.dll")]private static extern bool GetWindowRect(IntPtr window,out RECT rect);
    [DllImport("user32.dll")]private static extern IntPtr WindowFromPoint(POINT point);
}
