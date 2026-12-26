using System;
using System.Linq;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MayBi;

internal enum StartPowerAction { Shutdown,Restart,Sleep,Hibernate,UpdateShutdown,UpdateRestart,Lock,SignOut }
internal enum StartPowerUnit { Seconds,Minutes,Hours }
internal static class StartPowerDuration
{
    internal static bool TryParse(string value,StartPowerUnit unit,out TimeSpan duration)
    {
        duration=TimeSpan.Zero;if(!int.TryParse(value,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out int amount)||amount<0)return false;
        long seconds=(long)amount*(unit==StartPowerUnit.Hours?3600:unit==StartPowerUnit.Minutes?60:1);if(seconds>86400)return false;duration=TimeSpan.FromSeconds(seconds);return true;
    }
}
internal static class StartPower
{
    internal static string Name(StartPowerAction action)=>action switch{StartPowerAction.Shutdown=>"Shut down",StartPowerAction.Restart=>"Restart",StartPowerAction.Sleep=>"Sleep",StartPowerAction.Hibernate=>"Hibernate",StartPowerAction.UpdateShutdown=>"Update and shut down",StartPowerAction.Lock=>"Lock",StartPowerAction.SignOut=>"Sign out",_=>"Update and restart"};
    internal static uint Flags(StartPowerAction action)=>action switch{StartPowerAction.Shutdown=>8,StartPowerAction.Restart=>4,StartPowerAction.UpdateShutdown=>8|64,StartPowerAction.UpdateRestart=>4|64,_=>0};
    internal static bool UpdatesPending=>StartPowerUpdates.Cached;
    internal static void Execute(StartPowerAction action)
    {
        if(action==StartPowerAction.Lock){if(!LockWorkStation())throw new Win32Exception(Marshal.GetLastWin32Error());return;}
        // Not forced: apps with unsaved work can still stop the sign-out.
        if(action==StartPowerAction.SignOut){if(!ExitWindowsEx(0,0x80000000))throw new Win32Exception(Marshal.GetLastWin32Error());return;}
        EnableShutdownPrivilege();
        if(action is StartPowerAction.Sleep or StartPowerAction.Hibernate){if(!SetSuspendState(action==StartPowerAction.Hibernate,false,false))throw new Win32Exception(Marshal.GetLastWin32Error());return;}
        uint error=InitiateShutdown(null,null,0,Flags(action),0x80000000);if(error!=0)throw new Win32Exception((int)error);
    }
    private static void EnableShutdownPrivilege()
    {
        if(!OpenProcessToken(GetCurrentProcess(),0x20|8,out var token))throw new Win32Exception(Marshal.GetLastWin32Error());
        try{if(!LookupPrivilegeValue(null,"SeShutdownPrivilege",out var luid))throw new Win32Exception(Marshal.GetLastWin32Error());var privileges=new TokenPrivileges{Count=1,Luid=luid,Attributes=2};if(!AdjustTokenPrivileges(token,false,ref privileges,0,IntPtr.Zero,IntPtr.Zero)||Marshal.GetLastWin32Error()!=0)throw new Win32Exception(Marshal.GetLastWin32Error());}finally{CloseHandle(token);}
    }
    [StructLayout(LayoutKind.Sequential)]private struct Luid{internal uint Low;internal int High;}
    [StructLayout(LayoutKind.Sequential)]private struct TokenPrivileges{internal uint Count;internal Luid Luid;internal uint Attributes;}
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,EntryPoint="InitiateShutdownW")]private static extern uint InitiateShutdown(string? machine,string? message,uint grace,uint flags,uint reason);
    [DllImport("kernel32.dll")]private static extern IntPtr GetCurrentProcess();
    [DllImport("user32.dll",SetLastError=true)]private static extern bool LockWorkStation();
    [DllImport("user32.dll",SetLastError=true)]private static extern bool ExitWindowsEx(uint flags,uint reason);
    [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
    [DllImport("advapi32.dll",SetLastError=true)]private static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]private static extern bool LookupPrivilegeValue(string? system,string name,out Luid luid);
    [DllImport("advapi32.dll",SetLastError=true)]private static extern bool AdjustTokenPrivileges(IntPtr token,bool disable,ref TokenPrivileges state,uint length,IntPtr previous,IntPtr returned);
    [DllImport("powrprof.dll",SetLastError=true)][return:MarshalAs(UnmanagedType.U1)]private static extern bool SetSuspendState([MarshalAs(UnmanagedType.U1)]bool hibernate,[MarshalAs(UnmanagedType.U1)]bool force,[MarshalAs(UnmanagedType.U1)]bool disableWake);
}
public sealed partial class SessionState
{
    public SavedPowerTimer? PowerTimer {get;set;}
}
public sealed record SavedPowerTimer(string Action,DateTimeOffset Due,double Seconds,DateTimeOffset Logon)
{
    // A timer belongs to the sign-in it was set in: after the PC was off it must not turn the PC off again.
    // The uptime can't tell that, because Fast Startup keeps it running through a shutdown.
    internal static readonly TimeSpan Grace=TimeSpan.FromMinutes(1),Late=TimeSpan.FromMinutes(10);
    // How long is left, or nothing when the timer is out of date. One that ran out while MayBi restarted gets a last minute.
    internal TimeSpan? Remaining(DateTimeOffset now,DateTimeOffset? logon)
    {
        if(logon is not {} signedIn||(signedIn-Logon).Duration()>TimeSpan.FromSeconds(1)||!Enum.TryParse<StartPowerAction>(Action,out var action)||!Enum.IsDefined(action))return null;
        var left=Due-now;if(left>TimeSpan.FromDays(1)||left<-Late)return null;
        return left>Grace?left:Grace;
    }
}
internal sealed class StartPowerTimer:IDisposable
{
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    private readonly Action<StartPowerAction> execute;
    private readonly Action<Exception> error;
    private readonly Func<string>? appearanceChoice;
    private readonly Func<int>? rareChance;
    internal PowerReactionSession Reactions {get;}
    internal DateTimeOffset? Due {get;private set;}
    internal double DurationSeconds {get;private set;}
    internal StartPowerAction Action {get;private set;}
    internal event Action? Changed;
    internal StartPowerTimer(Action<StartPowerAction> execute,Action<Exception> error,Func<int,int>? random=null,Func<string>? appearanceChoice=null,Func<int>? rareChance=null){this.rareChance=rareChance;this.appearanceChoice=appearanceChoice;Reactions=new(random);this.execute=execute;this.error=error;timer.Tick+=(_,_)=>Tick(DateTimeOffset.UtcNow);}
    internal void Schedule(StartPowerAction action,int minutes,DateTimeOffset now,bool automatic=true)
    {
        if(minutes<0||minutes>1440)throw new ArgumentOutOfRangeException(nameof(minutes));
        ScheduleDuration(action,TimeSpan.FromMinutes(minutes),now,automatic);
    }
    internal void ScheduleDuration(StartPowerAction action,TimeSpan duration,DateTimeOffset now,bool automatic=true)
    {if(duration<TimeSpan.Zero||duration>TimeSpan.FromDays(1))throw new ArgumentOutOfRangeException(nameof(duration));Cancel();Action=action;DurationSeconds=duration.TotalSeconds;Reactions.Begin(duration,now,appearanceChoice?.Invoke()??"Auto",rareChance?.Invoke()??15);Due=now+duration;if(automatic)timer.Start();Changed?.Invoke();Tick(now);}
    internal SavedPowerTimer? Saved(DateTimeOffset? logon)=>Due is {} due&&logon is {} signedIn?new(Action.ToString(),due,DurationSeconds,signedIn):null;
    internal bool Resume(SavedPowerTimer? saved,DateTimeOffset now,DateTimeOffset? logon,bool automatic=true)
    {
        if(saved?.Remaining(now,logon) is not {} left)return false;
        ScheduleDuration(Enum.Parse<StartPowerAction>(saved.Action),left,now,automatic);
        DurationSeconds=Math.Max(saved.Seconds,left.TotalSeconds);Changed?.Invoke();return true;
    }
    internal void Tick(DateTimeOffset now){if(Due is not DateTimeOffset due||now<due){Changed?.Invoke();return;}var action=Action;Cancel();
        // A PC that slept past the deadline must not turn off or sleep again the moment its owner wakes it.
        if(now-due>SavedPowerTimer.Late)return;
        try{execute(action);}catch(Exception ex){error(ex);}}
    internal void RunNow(StartPowerAction action){try{execute(action);}catch(Exception ex){error(ex);}}
    internal void Cancel(){timer.Stop();Reactions.Clear();Due=null;Changed?.Invoke();}
    public void Dispose(){timer.Stop();Due=null;Changed=null;}
}
// Standalone host for isolated timer diagnostics. The product uses the inline drop below.
internal sealed class StartPowerWindow:StableWindow
{
    internal const double PowerWidth=504;
    internal StartPowerWindow(StartPowerTimer timer,StartPowerAction initial)
    {
        Title=Localization.Text("Power timer");Width=PowerWidth;SizeToContent=SizeToContent.Height;WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;
        var view=new StartPowerView(timer,initial,Close,new(true,true,true,true));Content=new Border{Background=UI.Brush("#0C0D0F"),CornerRadius=new(24),Child=view};Closed+=(_,_)=>view.Dispose();
    }
}
internal sealed partial class CornerStartWindow
{
    private StartPowerTimer? powerTimer;
    private StartPowerFlyout? powerFlyout;
    private Button powerButton=null!;
    private Action? restorePowerReadability,releasePowerMotionCache;
    internal bool PowerContentBlurActive=>restorePowerReadability!=null&&content.Effect is BlurEffect;
    internal bool PowerForegroundSharp=>root.Effect==null&&powerFlyout?.Effect==null;
    internal bool PowerFlyoutOpen=>powerFlyout!=null;
    internal FrameworkElement? PowerFlyoutVisual=>powerFlyout;
    internal void OpenPowerTimer(){if(powerFlyout==null)ShowPower(true);}
    internal void DiagnosticShowPower(StartPowerTimer timer,bool showTimer=true){if(!diagnostic)throw new InvalidOperationException();powerTimer=timer;ShowPower(showTimer);}
    private bool PreparePowerReadability()
    {
        RestorePowerReadability();
        // Material blur is independent of animation preferences. Only the sibling
        // launcher content is blurred; the timer's text and controls stay sharp.
        if(app.Settings.MayFinderStyle!="Glass"||Motion.SimplifyEffects||Accessibility.HighContrast||(RenderCapability.Tier>>16)==0)return false;
        var effect=content.Effect;var cache=content.CacheMode;
        restorePowerReadability=()=>{content.Effect=effect;content.CacheMode=cache;};
        releasePowerMotionCache=()=>cache=null;
        var blur=new BlurEffect{Radius=16,KernelType=KernelType.Gaussian,RenderingBias=RenderingBias.Performance};blur.Freeze();
        content.CacheMode=new BitmapCache{EnableClearType=false,RenderAtScale=Math.Min(2,VisualTreeHelper.GetDpi(content).DpiScaleX)};content.Effect=blur;
        return true;
    }
    private void RestorePowerReadability(){var restore=restorePowerReadability;restorePowerReadability=null;releasePowerMotionCache=null;restore?.Invoke();}
    private void ReleaseContentMotionCache(){if(restorePowerReadability==null)content.CacheMode=null;else releasePowerMotionCache?.Invoke();}
    private void ShowPower(bool showTimer=false)
    {
        if(powerFlyout!=null){HidePower();return;}
        EnsureContent();
        powerTimer??=app.PowerTimer;
        bool above=powerButton.TranslatePoint(new Point(0,powerButton.ActualHeight/2),root).Y>WindowHeight*.55,left=CornerStartLayout.Left(app.Settings.StartMenuCorner);
        var anchor=powerButton.TranslatePoint(new Point(powerButton.ActualWidth/2,above?0:powerButton.ActualHeight),root);
        var view=new StartPowerView(powerTimer,powerTimer.Due!=null?powerTimer.Action:StartPowerAction.Shutdown,()=>HidePower(),diagnostic?new StartPowerCapabilities(true,true,true,true):null,app.Settings.StartPowerConfirm,showTimer);
        double width=Math.Min(StartPowerWindow.PowerWidth,viewportWidth-32);
        // A long view (updates waiting, own time) moves over the header before its choices have to scroll.
        double available=Math.Max(1,WindowHeight-2*StartPowerFlyout.Edge);view.Room=available;double height=Math.Max(1,Math.Min(view.NaturalHeight(width),available));
        double inset=content.Margin.Left;
        double x=Math.Clamp(left?anchor.X-18:anchor.X-width+18,inset+16,inset+Math.Max(16,viewportWidth-width-16));
        var bounds=new Rect(x,StartPowerFlyout.Top(anchor.Y,above,height,WindowHeight),width,height);
        bool blurred=PreparePowerReadability();
        powerFlyout=new StartPowerFlyout(view,anchor,bounds,above,denseFallback:app.Settings.MayFinderStyle=="Glass"&&!Accessibility.HighContrast&&!blurred,disposedAction:RestorePowerReadability,hostHeight:WindowHeight);root.Children.Add(powerFlyout);powerFlyout.Open();view.Focus();
    }
    internal void HidePower(bool immediate=false)
    {
        var flyout=powerFlyout;if(flyout==null){RestorePowerReadability();return;}
        void Remove(){root.Children.Remove(flyout);flyout.Dispose();RestorePowerReadability();if(ReferenceEquals(powerFlyout,flyout))powerFlyout=null;if(opened)powerButton.Focus();}
        if(immediate)Remove();else flyout.Close(Remove);
    }
}
