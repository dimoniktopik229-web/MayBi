using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;

namespace MayBi;

// Starts and stops the screen recording from anywhere with one shortcut.
// Uses RegisterHotKey on a hidden message window, never a keyboard hook, and
// stays silent while another MayBi shortcut already uses the combination.
internal sealed class RecordingHotkey : IDisposable
{
    private const int HotkeyId=0x4D52;
    private readonly App app;
    private HwndSource? source;
    private bool registered,disposed;
    private string configuration="",error="";
    internal bool Registered=>registered;
    internal string Status=>!app.Settings.CaptureHotkeyEnabled?"Shortcut is disabled."
        :error.Length>0?error:registered?"Windows registered this shortcut.":"Windows registration is unavailable.";

    internal RecordingHotkey(App app)
    {
        this.app=app;
        app.SettingsChanged+=Configure;
        Configure();
    }

    private void Configure()
    {
        if(disposed||app.DiagnosticMode)return;
        var s=app.Settings;
        bool conflict=HotkeyPolicy.ConflictTarget(s,"Recording")!=null;
        string next=s.CaptureHotkeyEnabled+"|"+s.CaptureHotkeyModifiers+"|"+s.CaptureHotkeyKey+"|"+conflict;
        if(next==configuration)return;
        configuration=next;error="";
        Unregister();
        if(!s.CaptureHotkeyEnabled)return;
        if(conflict){error="Recording shortcut conflicts with another MayBi shortcut. Choose another combination.";return;}
        try
        {
            // A message-only window is enough for WM_HOTKEY and never shows.
            source??=new HwndSource(new HwndSourceParameters("MayBi.RecordingShortcut"){ParentWindow=new IntPtr(-3),Width=0,Height=0});
            source.AddHook(Message);
            registered=RegisterHotKey(source.Handle,HotkeyId,WindowsShellHotkeyPolicy.Modifiers(s.CaptureHotkeyModifiers)|0x4000,(uint)s.CaptureHotkeyKey[0]);
            if(!registered)error="Recording shortcut is in use by another app. Choose another combination.";
        }
        catch(Exception ex){registered=false;error="Recording shortcut could not be registered.";app.Store.Log(ex);}
    }

    private IntPtr Message(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled)
    {
        if(disposed||message!=0x0312||wParam.ToInt32()!=HotkeyId)return IntPtr.Zero;
        handled=true;
        // Leave the hotkey message first; the area picker may need the foreground.
        app.Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(Toggle));
        return IntPtr.Zero;
    }

    private async void Toggle()
    {
        if(disposed||app.Tools is not {} tools)return;
        try{await tools.ToggleRecording();}
        catch(Exception ex){app.Store.Log(ex);}
    }

    private void Unregister()
    {
        if(registered&&source!=null)UnregisterHotKey(source.Handle,HotkeyId);
        registered=false;
        source?.RemoveHook(Message);
    }

    public void Dispose()
    {
        if(disposed)return;
        app.SettingsChanged-=Configure;
        Unregister();
        source?.Dispose();source=null;
        disposed=true;
    }

    [DllImport("user32.dll",SetLastError=true)]private static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")]private static extern bool UnregisterHotKey(IntPtr hwnd,int id);
}
