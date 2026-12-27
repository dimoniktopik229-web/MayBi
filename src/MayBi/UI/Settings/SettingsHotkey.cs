using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;

namespace MayBi;

// Ctrl+Alt+S opens the settings from anywhere with the cursor in the search field.
// Uses RegisterHotKey on a hidden message window, never a keyboard hook, and gives way
// to any shortcut of the person that already uses the combination.
internal sealed class SettingsHotkey:IDisposable
{
    internal const string Modifiers="Ctrl+Alt",Key="S";
    private const int HotkeyId=0x4D53;
    private readonly App app;
    private HwndSource? source;
    private bool configured,taken,registered,disposed;

    internal SettingsHotkey(App app)
    {
        this.app=app;
        app.SettingsChanged+=Configure;
        Configure();
    }

    internal bool Registered=>registered;
    internal static bool GivesWay(Settings settings)=>HotkeyPolicy.Bindings(settings).Any(own=>own.Enabled&&own.Modifiers==Modifiers&&own.Key==Key);

    private void Configure()
    {
        if(disposed||app.DiagnosticMode)return;
        bool next=GivesWay(app.Settings);
        if(configured&&next==taken)return;
        configured=true;taken=next;
        Unregister();
        if(taken)return;
        try
        {
            source??=new HwndSource(new HwndSourceParameters("MayBi.SettingsShortcut"){ParentWindow=new IntPtr(-3),Width=0,Height=0});
            source.AddHook(Message);
            registered=RegisterHotKey(source.Handle,HotkeyId,WindowsShellHotkeyPolicy.Modifiers(Modifiers)|0x4000,Key[0]);
        }
        catch(Exception ex){registered=false;app.Store.Log(ex);}
    }

    private IntPtr Message(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled)
    {
        if(disposed||message!=0x0312||wParam.ToInt32()!=HotkeyId)return IntPtr.Zero;
        handled=true;
        app.Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(app.ShowSettingsSearch));
        return IntPtr.Zero;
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
