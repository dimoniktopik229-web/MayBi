using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
namespace MayBi;
internal static class ProbeTrace
{
    private static readonly string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "maybi-trace.txt");
    private static readonly object gate = new();
    private delegate IntPtr Hook(int code, IntPtr w, IntPtr l);
    private static Hook? sent, posted;
    [StructLayout(LayoutKind.Sequential)] private struct Sent { public IntPtr L, W; public uint Message; public IntPtr Window; }
    [StructLayout(LayoutKind.Sequential)] private struct Posted { public IntPtr Window; public uint Message; public IntPtr W, L; }
    [DllImport("user32.dll")] private static extern IntPtr SetWindowsHookEx(int kind, Hook hook, IntPtr module, uint thread);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder t, int n);
    private static string Name(IntPtr h) { var t = new StringBuilder(60); GetWindowText(h, t, 60); Native.GetWindowRect(h, out var r); return $"{h:X} '{t}' {r.Left},{r.Top},{r.Right},{r.Bottom} ex {Native.GetWindowLong(h, -20):X}"; }
    internal static void Start()
    {
        sent = (c, w, l) => { if (c >= 0) { var m = Marshal.PtrToStructure<Sent>(l); if (m.Message is 0x21 or 0x6 or 0x1C || m.Message == 0x215) Add($"SENT {m.Message:X} {m.W:X} {m.L:X} to {Name(m.Window)}" + (m.Message == 6 && m.W != 0 ? " by " + Where() : "")); } return CallNextHookEx(0, c, w, l); };
        posted = (c, w, l) => { if (c >= 0 && w != 0) { var m = Marshal.PtrToStructure<Posted>(l); if (m.Message is 0x201 or 0x202 or 0xA1) Add($"POSTED {m.Message:X} to {Name(m.Window)}"); } return CallNextHookEx(0, c, w, l); };
        SetWindowsHookEx(4, sent, 0, GetCurrentThreadId()); SetWindowsHookEx(3, posted, 0, GetCurrentThreadId());
    }
    private static string Where() => string.Join(" < ", Array.FindAll(Environment.StackTrace.Split('\n'), line => line.Contains("MayBi.") && !line.Contains("ProbeTrace"))).Replace("\r", "").Replace("   at ", "");
    internal static void Add(string text) { lock (gate) File.AppendAllText(path, $"{DateTime.Now:HH:mm:ss.fff} front {Native.GetForegroundWindow():X} {text}{Environment.NewLine}"); }
}
