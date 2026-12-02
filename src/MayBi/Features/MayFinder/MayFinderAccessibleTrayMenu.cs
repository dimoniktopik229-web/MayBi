using System;
using System.Runtime.InteropServices;
namespace MayBi;
internal enum TrayAccessibleMenuStage:byte { None,InvalidSelection,Initialization,Search,NotFound,Ambiguous,Interface,Menu,Deadline,RegistrationChanged,Unavailable,WorkerBusyOrDeadline }
// Numeric diagnostics only: no tooltip, title, path or UIA name is serialized.
internal sealed record TrayAccessibleMenuResult(TrayAccessibleMenuStage Stage,int HResult,int Attempts,int Matches)
{
    internal bool Succeeded=>Stage==TrayAccessibleMenuStage.Menu&&HResult==0;
}
internal static class MayFinderAccessibleTrayMenu
{
    [StructLayout(LayoutKind.Sequential)]private struct Identifier{internal uint Size;internal IntPtr Window;internal uint Uid;internal Guid Guid;}
    [StructLayout(LayoutKind.Sequential)]private struct NativeResult{internal int Stage,HResult,Attempts,Matches;}
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]private delegate int Show(ref Identifier identity,uint shellPid,uint milliseconds,out NativeResult result);
    private static readonly object gate=new();private static IntPtr module;private static Show? show;
    internal static TrayAccessibleMenuResult TryShow(MayFinderTrayBackend.IconIdentity identity,long deadline)
    {
        if(identity.Guid==Guid.Empty&&identity.Window==IntPtr.Zero||Environment.TickCount64>=deadline)return new(TrayAccessibleMenuStage.InvalidSelection,unchecked((int)0x80070057),0,0);
        try
        {
            lock(gate){if(show==null){module=NativeLibrary.Load(TrayCaptureNativeLibrary.Extract());show=Marshal.GetDelegateForFunctionPointer<Show>(NativeLibrary.GetExport(module,"MayBiShowRegisteredTrayMenu"));}}
            GetWindowThreadProcessId(GetShellWindow(),out uint pid);long remaining=deadline-Environment.TickCount64;
            if(pid==0||remaining<=0)return new(TrayAccessibleMenuStage.Deadline,unchecked((int)0x80131505),0,0);
            var selected=new Identifier{Size=(uint)Marshal.SizeOf<Identifier>(),Window=identity.Window,Uid=identity.Uid,Guid=identity.Guid};
            show(ref selected,pid,(uint)Math.Min(1200,remaining),out var result);
            return new(result.Stage is >=0 and <=11?(TrayAccessibleMenuStage)result.Stage:TrayAccessibleMenuStage.Unavailable,result.HResult,Math.Clamp(result.Attempts,0,2),Math.Clamp(result.Matches,0,2));
        }
        catch(Exception error)when(error is InvalidOperationException or System.ComponentModel.Win32Exception or System.IO.IOException or UnauthorizedAccessException or PlatformNotSupportedException or EntryPointNotFoundException or BadImageFormatException){return new(TrayAccessibleMenuStage.Unavailable,error.HResult,0,0);}
    }
    [DllImport("user32.dll")]private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
}
