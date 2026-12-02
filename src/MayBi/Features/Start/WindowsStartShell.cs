using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace MayBi;

// Shell interface identifiers/method order referenced from RetroBar StartMenuMonitor.cs.
// MayBi adapter: direct Start view only, explicit HRESULT/visibility checks and scoped COM lifetime.
// Reference notice and Apache 2.0 license: START-SHELL-APACHE-LICENSE.txt.
internal static class WindowsStartShell
{
    internal static bool LastVisible {get;private set;}
    internal static int LastError {get;private set;}
    internal static int LastForegroundError {get;private set;}
    internal static Task<bool> Show()=>ShellWorker.Run(()=>
    {
        object? shell=null,launcher=null;LastVisible=false;LastError=0;
        try
        {
            foreach(string name in new[]{"explorer","StartMenuExperienceHost"})foreach(var process in Process.GetProcessesByName(name))using(process)AllowSetForegroundWindow((uint)process.Id);
            shell=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("c2f03a33-21f5-47fa-b4bb-156362a2f239"))!);
            var service=new Guid("6f86e01c-c649-4d61-be23-f1322ddeca9d");var iid=typeof(ILauncher).GUID;
            LastError=((IServiceProvider)shell!).QueryService(ref service,ref iid,out launcher);
            if(LastError<0 || launcher==null)return false;
            var pointer=Marshal.GetIUnknownForObject(launcher);try{CoAllowSetForegroundWindow(pointer,IntPtr.Zero);}finally{Marshal.Release(pointer);}
            var start=(ILauncher)launcher;
            start.IsVisible(out bool visible);
            if(!visible){LastError=start.ShowStartView(11,4);if(LastError<0)return false;}
            LastForegroundError=start.SetForeground();
            for(int attempt=0;attempt<30;attempt++)
            {
                start.IsVisible(out visible);if(visible){LastVisible=true;return true;}
                System.Threading.Thread.Sleep(30);
            }
            return false;
        }
        catch(Exception ex){LastError=Marshal.GetHRForException(ex);return false;}
        finally{ShellWorker.Release(launcher);ShellWorker.Release(shell);}
    });
    [ComImport,Guid("6d5140c1-7436-11ce-8034-00aa006009fa"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IServiceProvider{[PreserveSig]int QueryService(ref Guid service,ref Guid iid,[MarshalAs(UnmanagedType.IUnknown)]out object? result);}
    [ComImport,Guid("d8d60399-a0f1-f987-5551-321fd1b49864"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ILauncher
    {
        [PreserveSig]int ShowStartView(uint method,uint flags);
        [PreserveSig]int Dismiss(uint method);
        [PreserveSig]int Dismiss2(uint method);
        [PreserveSig]int DismissSynchronouslyWithoutTransition();
        [PreserveSig]int IsVisible([MarshalAs(UnmanagedType.Bool)]out bool visible);
        [PreserveSig]int OnStartButtonPressed(uint show,uint dismiss);
        [PreserveSig]int SetForeground();
    }
    [DllImport("user32.dll")]private static extern bool AllowSetForegroundWindow(uint process);
    [DllImport("ole32.dll")]private static extern int CoAllowSetForegroundWindow(IntPtr instance,IntPtr reserved);
}
