using System;
using System.Runtime.InteropServices;

namespace MayBi;

// Whether this Windows session is locked right now, asked from Windows itself.
internal static class SessionLockState
{
    // WTSINFOEXW: Level, then WTSINFOEX_LEVEL1_W { SessionId, SessionState, SessionFlags, ... }.
    private const int FlagsOffset=12,Locked=0,Unlocked=1;

    internal static bool? Read()
    {
        IntPtr buffer=IntPtr.Zero;
        try
        {
            if(!WTSQuerySessionInformation(IntPtr.Zero,-1,25,out buffer,out int bytes)||buffer==IntPtr.Zero||bytes<FlagsOffset+4)return null;
            return Interpret(Marshal.ReadInt32(buffer,FlagsOffset));
        }
        catch(Exception ex) when(ex is DllNotFoundException or EntryPointNotFoundException){return null;}
        finally{if(buffer!=IntPtr.Zero)WTSFreeMemory(buffer);}
    }

    // WTS_SESSIONSTATE_LOCK and WTS_SESSIONSTATE_UNLOCK; anything else (unknown) leaves the state as it was.
    internal static bool? Interpret(int flags)=>flags switch{Locked=>true,Unlocked=>false,_=>null};

    [DllImport("wtsapi32.dll",CharSet=CharSet.Unicode,SetLastError=true,EntryPoint="WTSQuerySessionInformationW")]
    private static extern bool WTSQuerySessionInformation(IntPtr server,int session,int infoClass,out IntPtr buffer,out int bytes);
    [DllImport("wtsapi32.dll")]private static extern void WTSFreeMemory(IntPtr memory);
}
