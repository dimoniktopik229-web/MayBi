using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MayBi;

// The recording component is a C++/CLI library. Its runtime cleanup is registered on ProcessExit and,
// on 18 December 2026, threw DllNotFoundException while MayBi was closing, which ended the exit with a
// fatal crash report. These checks reproduce that shape with a stand-in, without recording anything.
internal static class CaptureExitTests
{
    internal const string ProbeArgument = "--capture-exit-probe";

    internal static void Run(Action<string, Action> test)
    {
        test("MayBi closes cleanly when the recording component's cleanup fails at exit", () =>
        {
            int code = RunProbe();
            if (code != 0) throw new Exception($"The probe process ended with 0x{code:X8} instead of 0: a cleanup failure at exit still crashes MayBi.");
        });
    }

    // Starts this same executable in the probe role and returns its exit code.
    private static int RunProbe()
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!, ProbeArgument)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        using var process = Process.Start(start) ?? throw new Exception("The probe process did not start.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(30_000))
        {
            try { process.Kill(true); } catch { }
            throw new Exception("The probe process did not exit within 30 seconds.");
        }
        process.WaitForExit();
        _ = output.Result; _ = error.Result;
        return process.ExitCode;
    }

    [DllImport("kernel32.dll")] private static extern uint GetErrorMode();
    [DllImport("kernel32.dll")] private static extern uint SetErrorMode(uint mode);

    // The probe role: registers a cleanup that fails the way the recorder's did, then returns normally.
    internal static bool TryRunProbe(string[] args)
    {
        if (args.Length != 1 || args[0] != ProbeArgument) return false;
        // A regression ends with an exit code, never a Windows error window.
        try { SetErrorMode(GetErrorMode() | 0x8003); } catch { }
        var cleanup = new ModuleUninitializer(popFirst: true, subscribe: true);
        cleanup.Push((EventHandler)((_, _) => throw new DllNotFoundException("Stand-in for the recorder's missing library at exit.")));
        Environment.ExitCode = 0;
        return true;
    }

    // Same shape as <CrtImplementationDetails>.ModuleUninitializer in a C++/CLI library: a stack of
    // cleanups that its constructor subscribes to ProcessExit. popFirst=false keeps a failing cleanup
    // on the stack, so a second run would fail again.
    internal sealed class ModuleUninitializer : System.Collections.Stack
    {
        private readonly bool popFirst;

        internal ModuleUninitializer(bool popFirst, bool subscribe)
        {
            this.popFirst = popFirst;
            if (subscribe) AppDomain.CurrentDomain.ProcessExit += SingletonDomainUnload;
        }

        internal EventHandler Handler => SingletonDomainUnload;

        private void SingletonDomainUnload(object? source, EventArgs arguments)
        {
            lock (this)
            {
                while (Count != 0)
                {
                    if (popFirst) ((EventHandler)Pop()!)(source, arguments);
                    else { ((EventHandler)Peek()!)(source, arguments); Pop(); }
                }
            }
        }
    }
}
