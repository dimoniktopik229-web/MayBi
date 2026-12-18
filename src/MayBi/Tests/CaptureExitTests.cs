using System;
using System.Collections.Generic;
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
        test("A failing recorder cleanup at exit is caught, logged once and the remaining cleanups still run", () =>
        {
            bool laterRan = false;
            var cleanup = new ModuleUninitializer(popFirst: true, subscribe: false);
            cleanup.Push((EventHandler)((_, _) => laterRan = true));
            cleanup.Push((EventHandler)((_, _) => throw new DllNotFoundException("stand-in")));
            var reported = new List<Exception>();
            int failures = CaptureNativeBootstrap.DrainComponentUninitializers(new Delegate[] { cleanup.Handler }, null, EventArgs.Empty, reported.Add);
            if (failures != 1 || reported.Count != 1 || reported[0] is not DllNotFoundException) throw new Exception("The cleanup failure was not caught and reported exactly once.");
            if (!laterRan) throw new Exception("A cleanup after the failing one was skipped.");
            if (cleanup.Count != 0) throw new Exception("Cleanups were left for the library's own exit handler.");
            cleanup.Handler(null, EventArgs.Empty); // the library's own handler, which the runtime still calls later
        });
        test("A recorder cleanup that keeps failing is dropped instead of failing the exit again", () =>
        {
            int calls = 0;
            var cleanup = new ModuleUninitializer(popFirst: false, subscribe: false);
            cleanup.Push((EventHandler)((_, _) => { calls++; throw new DllNotFoundException("stand-in"); }));
            int failures = CaptureNativeBootstrap.DrainComponentUninitializers(new Delegate[] { cleanup.Handler }, null, EventArgs.Empty, _ => { });
            if (failures != 1 || calls != 1) throw new Exception($"A stuck cleanup ran {calls} times instead of once.");
            if (cleanup.Count != 0) throw new Exception("The stuck cleanup stayed and would fail again in the library's own handler.");
            cleanup.Handler(null, EventArgs.Empty);
        });
        test("Only C++/CLI module cleanups are run early at exit", () =>
        {
            bool otherRan = false;
            var stack = new System.Collections.Stack();
            stack.Push(1);
            EventHandler other = (_, _) => otherRan = true;
            EventHandler drainsStack = (_, _) => { stack.Clear(); otherRan = true; };
            int failures = CaptureNativeBootstrap.DrainComponentUninitializers(new Delegate[] { other, drainsStack }, null, EventArgs.Empty, _ => { });
            if (failures != 0 || otherRan || stack.Count != 1) throw new Exception("An unrelated exit handler was run or changed.");
        });
        test("The exit guard runs ahead of the recorder's own cleanup on this runtime", () =>
        {
            var handlers = CaptureNativeBootstrap.ProcessExitHandlers();
            int guard = Array.FindIndex(handlers, h => h.Method.Name == nameof(CaptureNativeBootstrap.FinishComponentCleanup) && h.Method.DeclaringType == typeof(CaptureNativeBootstrap));
            if (guard < 0) throw new Exception("The exit guard is not among this runtime's ProcessExit handlers, so it would never run.");
            int recorder = Array.FindIndex(handlers, CaptureNativeBootstrap.IsComponentUninitializer);
            if (recorder >= 0 && recorder < guard) throw new Exception("The recorder's own cleanup runs before the exit guard.");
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
