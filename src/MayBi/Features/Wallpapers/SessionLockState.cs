using System;
using System.Runtime.InteropServices;

namespace MayBi;

// Whether this Windows session is locked right now, asked from Windows itself.
internal static class SessionLockState
{
    // WTSINFOEXW: Level, then WTSINFOEX_LEVEL1_W { SessionId, SessionState, SessionFlags, ... }.
    private const int FlagsOffset=12,Locked=0,Unlocked=1;

    // WTSINFOW: eight numbers, three names (32, 17 and 21 letters), then the times of connecting, disconnecting, last input and sign-in.
    private const int LogonOffset=200;

    internal static bool? Read()=>Query(25,FlagsOffset+4,buffer=>Interpret(Marshal.ReadInt32(buffer,FlagsOffset)));

    // When the user signed in. It stays the same until the next sign-in, also with the lock screen, sleep and a changed clock.
    internal static DateTimeOffset? LogonTime()=>Query<DateTimeOffset>(24,LogonOffset+8,buffer=>
        Marshal.ReadInt64(buffer,LogonOffset) is > 0 and var time?DateTimeOffset.FromFileTime(time).ToUniversalTime():null);

    private static T? Query<T>(int what,int size,Func<IntPtr,T?> read) where T:struct
    {
        IntPtr buffer=IntPtr.Zero;
        try
        {
            if(!WTSQuerySessionInformation(IntPtr.Zero,-1,what,out buffer,out int bytes)||buffer==IntPtr.Zero||bytes<size)return null;
            return read(buffer);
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
