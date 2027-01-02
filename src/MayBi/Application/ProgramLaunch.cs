using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

// MayBi starts programs in the place of Explorer, so they have to start the way Explorer starts them.
internal static class ProgramLaunch
{
    // Windows answers only when the program is loaded or its permission question is closed. Each start waits on a thread of its own:
    // on the interface thread the island, the dock and the closing of Start would wait with it.
    internal static Task Run(Action start)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try { start(); done.SetResult(); }
            catch (Exception error) { done.SetException(error); }
        }) { IsBackground = true, Name = "MayBi program start" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }

    // «No» in the permission window of Windows is an answer, not a failure.
    internal static bool Declined(Exception error) => error is Win32Exception { NativeErrorCode: 1223 };
}

public sealed partial class App
{
    internal Task<bool> Open(Shortcut shortcut, bool administrator = false)
    {
        // «Run» of Windows, found in Start or kept in the dock, opens the same window as Win + R: ours only while the keys are ours.
        if (runKeys != null && shortcut.Target.EndsWith(@"\System Tools\Run.lnk", StringComparison.OrdinalIgnoreCase)) { OpenRunDialog(); return Task.FromResult(true); }
        return Launch(() => ShortcutService.Open(shortcut, administrator));
    }

    internal async Task<bool> Launch(Action start)
    {
        try { await ProgramLaunch.Run(start); return true; }
        catch (Exception error) when (ProgramLaunch.Declined(error)) { }
        catch (Exception error) { if (!quitting) { Store.Log(error); Notify(Localization.Text("Could not open item"), error.Message); } }
        return false;
    }
}

// Explorer reads the environment again when an installer changes it (a longer PATH, for example), while a running program
// keeps the one it was started with. What MayBi starts inherits MayBi's, so before a start the changes are taken over.
internal static class WindowsEnvironment
{
    private static readonly object gate = new();
    private static IReadOnlyDictionary<string, string>? seen;

    internal static void Refresh()
    {
        lock (gate)
        {
            if (Read() is not { Count: > 0 } now) return;
            foreach (var (name, value) in Changes(now, seen, Environment.GetEnvironmentVariable)) Environment.SetEnvironmentVariable(name, value);
            seen = now;
        }
    }

    // A variable MayBi or its own starter set apart from Windows stays, and only what Windows itself took away is removed.
    internal static List<(string Name, string? Value)> Changes(IReadOnlyDictionary<string, string> now, IReadOnlyDictionary<string, string>? before, Func<string, string?> current)
    {
        var changes = new List<(string, string?)>();
        foreach (var (name, value) in now)
            if ((before == null || !before.TryGetValue(name, out string? old) || old != value) && current(name) != value) changes.Add((name, value));
        if (before != null)
            foreach (var (name, value) in before)
                if (!now.ContainsKey(name) && current(name) == value) changes.Add((name, null));
        return changes;
    }

    private static unsafe Dictionary<string, string>? Read()
    {
        if (!OpenProcessToken(GetCurrentProcess(), 0x2 | 0x8, out IntPtr token)) return null;
        try
        {
            if (!CreateEnvironmentBlock(out IntPtr block, token, false)) return null;
            try { return Parse(new((char*)block, int.MaxValue)); }
            finally { DestroyEnvironmentBlock(block); }
        }
        finally { CloseHandle(token); }
    }

    // NAME=value, each ended by a zero, the last one by two. Names with «=» in front are Windows' own notes about drives.
    internal static Dictionary<string, string> Parse(ReadOnlySpan<char> block)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        while (block.Length > 0 && block[0] != '\0')
        {
            int end = block.IndexOf('\0');
            var entry = end < 0 ? block : block[..end];
            int split = entry.IndexOf('=');
            if (split > 0) values[entry[..split].ToString()] = entry[(split + 1)..].ToString();
            if (end < 0) break;
            block = block[(end + 1)..];
        }
        return values;
    }

    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("userenv.dll", SetLastError = true)] private static extern bool CreateEnvironmentBlock(out IntPtr block, IntPtr token, bool inherit);
    [DllImport("userenv.dll")] private static extern bool DestroyEnvironmentBlock(IntPtr block);
}

// Started by the MayBi startup service, MayBi comes from Task Scheduler, and a task runs at a lowered priority unless it says otherwise.
// Then the whole interface gives way to every other program, and so does each program opened from MayBi: a start hands the priority down.
internal static class OrdinaryPriority
{
    internal static void Restore()
    {
        try
        {
            using var own = Process.GetCurrentProcess();
            if (own.PriorityClass is ProcessPriorityClass.BelowNormal or ProcessPriorityClass.Idle) own.PriorityClass = ProcessPriorityClass.Normal;
            if (Thread.CurrentThread.Priority < ThreadPriority.Normal) Thread.CurrentThread.Priority = ThreadPriority.Normal;
            var now = Now(own);
            if (now.Disk is 0 or 1) SetDisk(own, 2);
            if (now.Memory is > 0 and < 5) SetMemory(own, 5);
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException or EntryPointNotFoundException) { /* MayBi then works as it was started. */ }
    }

    // 2 is the ordinary turn at the disk and 5 the ordinary hold on memory; a task gets 1 and 2. Nothing known is -1.
    internal static (ProcessPriorityClass Class, int Disk, int Memory) Now(Process process)
    {
        int disk = 0, memory = 0;
        if (NtQueryInformationProcess(process.Handle, 33, ref disk, 4, IntPtr.Zero) != 0) disk = -1;
        if (!GetProcessInformation(process.Handle, 0, ref memory, 4)) memory = -1;
        return (process.PriorityClass, disk, memory);
    }
    internal static void SetDisk(Process process, int value) => NtSetInformationProcess(process.Handle, 33, ref value, 4);
    internal static void SetMemory(Process process, int value) => SetProcessInformation(process.Handle, 0, ref value, 4);

    [DllImport("ntdll.dll")] private static extern int NtQueryInformationProcess(IntPtr process, int kind, ref int value, int size, IntPtr written);
    [DllImport("ntdll.dll")] private static extern int NtSetInformationProcess(IntPtr process, int kind, ref int value, int size);
    [DllImport("kernel32.dll")] private static extern bool GetProcessInformation(IntPtr process, int kind, ref int value, int size);
    [DllImport("kernel32.dll")] private static extern bool SetProcessInformation(IntPtr process, int kind, ref int value, int size);
}
