using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;

namespace MayBi;

// Uses RegisterHotKey and a hidden broadcast receiver, never a keyboard hook.
// Created only in the normal application role, after isolated diagnostics exit.
internal sealed class WindowsShellController : IDisposable
{
    private const int HotkeyId=0x4D42;
    private readonly App app;
    private readonly TaskbarVisibilitySession session;
    private readonly DispatcherTimer retry;
    private HwndSource? source;
    private uint shellCreated;
    private bool registered,disposed;
    private string configuration="",error="";
    internal event Action? Changed;
    internal bool Hidden=>session.Hidden;
    internal bool ShortcutRegistered=>registered;
    internal string Status=>error.Length>0?error:session.Status;
    internal string Shortcut=>app.Settings.WindowsTaskbarHotkeyModifiers+"+"+app.Settings.WindowsTaskbarHotkeyKey;

    internal WindowsShellController(App app)
    {
        this.app=app;
        retry=new DispatcherTimer(DispatcherPriority.Background,app.Dispatcher){Interval=TimeSpan.FromSeconds(1)};
        retry.Tick+=Tick;
        if(app.DiagnosticMode){session=new(new NativeTaskbarWindows());return;}
        try{session=new(new NativeTaskbarWindows(),new WindowsTaskbarLease(app.Store.DirectoryPath));}
        catch(Exception ex)
        {
            // A damaged recovery file must never be overwritten by a new hide
            // cycle. Leave the feature unavailable until it can be recovered.
            session=new(new NativeTaskbarWindows());error="Windows taskbar recovery needs attention. Restart MayBi or Windows Explorer.";app.Store.Log(ex);return;
        }
        app.SettingsChanged+=Configure;
        Configure();
    }
    private void Configure()
    {
        if(disposed || app.DiagnosticMode)return;
        var s=app.Settings;
        bool conflict=WindowsShellHotkeyPolicy.Conflicts(s);
        string next=s.WindowsTaskbarHideEnabled+"|"+s.WindowsTaskbarHotkeyModifiers+"|"+s.WindowsTaskbarHotkeyKey+"|"+conflict;
        if(next==configuration)return;
        configuration=next;error="";
        // Restore before changing the recovery shortcut, including conflicts
        // with newly configured island shortcuts. Keep recovery if restoration
        // fails; the timer retries before releasing the registration.
        if(!TryRestore())
        {configuration="";retry.Start();Changed?.Invoke();return;}
        Unregister();
        if(!s.WindowsTaskbarHideEnabled){retry.Stop();Changed?.Invoke();return;}
        if(conflict)
        {error="Taskbar shortcut conflicts with another MayBi shortcut. Choose another combination.";retry.Stop();Changed?.Invoke();return;}
        try
        {
            EnsureReceiver();
            registered=RegisterHotKey(source!.Handle,HotkeyId,WindowsShellHotkeyPolicy.Modifiers(s.WindowsTaskbarHotkeyModifiers)|0x4000,(uint)s.WindowsTaskbarHotkeyKey[0]);
            if(!registered)
            {error="Taskbar shortcut unavailable. Choose another combination before hiding Windows taskbars.";retry.Stop();Changed?.Invoke();return;}
            session.SetHidden(true,true);retry.Start();Guard();
        }
        catch(Exception ex)
        {
            bool restored=TryRestore();app.Store.Log(ex);
            error=restored?"Windows taskbars could not be hidden safely. They have been restored.":"Windows taskbar restoration is pending";
            if(session.OwnedCount>0)retry.Start();else{Unregister();retry.Stop();}
        }
        Changed?.Invoke();
    }
    private void EnsureReceiver()
    {
        if(source!=null)return;
        shellCreated=RegisterWindowMessage("TaskbarCreated");
        if(shellCreated==0)throw new InvalidOperationException("Taskbar recovery message registration failed.");
        // A message-only window does not receive TaskbarCreated broadcasts.
        // This is an invisible top-level tool window with no taskbar button.
        source=new HwndSource(new HwndSourceParameters("MayBi.WindowsTaskbarRecovery")
        {WindowStyle=unchecked((int)0x80000000),ExtendedWindowStyle=0x80,Width=0,Height=0});
        source.AddHook(Message);
    }
    private IntPtr Message(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled)
    {
        if(disposed)return IntPtr.Zero;
        if(message==0x0312 && wParam.ToInt32()==HotkeyId)
        {handled=true;Toggle();}
        else if(shellCreated!=0 && (uint)message==shellCreated)
        {try{session.ShellAnnounced();}catch(Exception ex){TryRestore();app.Store.Log(ex);}Changed?.Invoke();}
        return IntPtr.Zero;
    }
    internal void Toggle()
    {
        if(disposed || app.DiagnosticMode || !registered || !app.Settings.WindowsTaskbarHideEnabled)return;
        error="";
        try{session.SetHidden(!session.Hidden,registered);Guard();}
        catch(Exception ex){TryRestore();app.Store.Log(ex);}
        Changed?.Invoke();
    }
    // Hidden taskbars get a guard process, so they come back even if MayBi is ended by force.
    private void Guard()
    {
        if(!disposed&&!app.DiagnosticMode&&session.Hidden&&session.OwnedCount>0)TaskbarGuard.Ensure(app.Store.DirectoryPath);
    }
    internal void Restore()
    {
        if(disposed || app.DiagnosticMode)return;
        error="";TryRestore();Changed?.Invoke();
    }
    // For the buttons a person presses by hand. Panels that are already on the screen come back without a question.
    internal void AskAndRestore(System.Windows.Window? owner=null)
    {
        if(disposed || app.DiagnosticMode)return;
        if(RestoreNeedsAnswer(session.Hidden,session.OwnedCount))
        {
            string text=Localization.Text("Show the Windows taskbars again? MayBi will stop hiding them until you hide them again or restart MayBi."),title=Localization.Text("Restore Windows taskbars");
            var answer=owner==null
                ?System.Windows.MessageBox.Show(text,title,System.Windows.MessageBoxButton.YesNo,System.Windows.MessageBoxImage.Question,System.Windows.MessageBoxResult.No)
                :System.Windows.MessageBox.Show(owner,text,title,System.Windows.MessageBoxButton.YesNo,System.Windows.MessageBoxImage.Question,System.Windows.MessageBoxResult.No);
            if(answer!=System.Windows.MessageBoxResult.Yes)return;
        }
        Restore();
    }
    internal static bool RestoreNeedsAnswer(bool hidden,int owned)=>hidden&&owned>0;
    /// <summary>Last-chance restore from a crash handler on any thread. Never throws.</summary>
    internal void EmergencyRestore()
    {
        try{if(!disposed)session.Restore();}catch{}
    }
    private void Tick(object? sender,EventArgs args)
    {
        if(disposed || app.DiagnosticMode)return;
        string before=Status;bool hidden=session.Hidden;
        try
        {
            session.Refresh();Guard();
            if(!app.Settings.WindowsTaskbarHideEnabled && session.OwnedCount==0){Unregister();retry.Stop();}
            if(configuration.Length==0 && session.OwnedCount==0)Configure();
        }
        catch(Exception ex){TryRestore();app.Store.Log(ex);}
        if(before!=Status || hidden!=session.Hidden)Changed?.Invoke();
    }
    private void Unregister()
    {
        if(registered && source!=null)UnregisterHotKey(source.Handle,HotkeyId);
        registered=false;
    }
    private bool TryRestore()
    {
        try{return session.Restore();}
        catch(Exception ex){app.Store.Log(ex);error="Windows taskbar recovery needs attention. Restart MayBi or Windows Explorer.";return false;}
    }
    public void Dispose()
    {
        if(disposed)return;
        app.SettingsChanged-=Configure;
        retry.Stop();retry.Tick-=Tick;
        TryRestore(); // First exit action in App, before shell/overlay cleanup.
        Unregister();
        if(source!=null){source.RemoveHook(Message);source.Dispose();source=null;}
        disposed=true;
    }
    [DllImport("user32.dll",SetLastError=true)]private static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")]private static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]private static extern uint RegisterWindowMessage(string message);
}
