using System;
using System.Runtime.InteropServices;

namespace MayBi;

// Counts top-level window changes (foreground, show, hide, move, minimize, maximize) so that a check
// which walks every window can be skipped while nothing on the desktop has changed.
// Hooks are out of context and land on the thread that created the signal, which needs a message loop.
internal sealed class WindowChangeSignal:IDisposable
{
    private readonly WinEventProc callback;
    private IntPtr system,objects,cloaking;
    internal long Version {get;private set;}
    internal bool Live=>system!=IntPtr.Zero&&objects!=IntPtr.Zero&&cloaking!=IntPtr.Zero;

    internal WindowChangeSignal()
    {
        callback=Changed;
        // EVENT_SYSTEM_FOREGROUND .. EVENT_SYSTEM_MINIMIZEEND, and EVENT_OBJECT_SHOW .. EVENT_OBJECT_LOCATIONCHANGE.
        system=SetWinEventHook(0x0003,0x0017,IntPtr.Zero,callback,0,0,0);
        objects=SetWinEventHook(0x8002,0x800B,IntPtr.Zero,callback,0,0,0);
        // EVENT_OBJECT_CLOAKED / UNCLOAKED: switching virtual desktops hides windows without a hide event.
        cloaking=SetWinEventHook(0x8017,0x8018,IntPtr.Zero,callback,0,0,0);
    }

    private void Changed(IntPtr hook,uint type,IntPtr window,int objectId,int childId,uint thread,uint time)
    {
        // Only whole windows count; carets, cursors and controls inside a window do not.
        if(objectId!=0||childId!=0||window==IntPtr.Zero)return;
        Version++;
    }

    public void Dispose()
    {
        if(system!=IntPtr.Zero){UnhookWinEvent(system);system=IntPtr.Zero;}
        if(objects!=IntPtr.Zero){UnhookWinEvent(objects);objects=IntPtr.Zero;}
        if(cloaking!=IntPtr.Zero){UnhookWinEvent(cloaking);cloaking=IntPtr.Zero;}
    }

    private delegate void WinEventProc(IntPtr hook,uint type,IntPtr window,int objectId,int childId,uint thread,uint time);
    [DllImport("user32.dll")]private static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,WinEventProc callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll")]private static extern bool UnhookWinEvent(IntPtr hook);
}

// When the last window walk can be reused: the same displays and rules, no window change since,
// and not older than the safety limit (a change Windows does not announce is caught within it).
internal static class CoverageReuse
{
    internal static readonly TimeSpan Limit=TimeSpan.FromSeconds(5);
    internal static bool Allowed(bool live,long version,long seenVersion,string key,string seenKey,DateTime now,DateTime seenAt)=>
        live&&version==seenVersion&&key==seenKey&&now-seenAt<Limit&&now>=seenAt;
}
