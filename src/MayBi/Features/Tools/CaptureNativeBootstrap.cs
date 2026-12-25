using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Security.Cryptography;

namespace MayBi;

internal static class CaptureNativeBootstrap
{
    private const string FileName = "ScreenRecorderLib.dll";
    // The mixed-mode loader can fail even below MAX_PATH while loading the native module.
    internal const int MaximumLoadPathLength = 240;

    // The recorder is a C++/CLI library built for .NET Framework. Its runtime registers its own native cleanup on
    // ProcessExit, and on 18 December 2026 that cleanup threw DllNotFoundException while MayBi was closing: an
    // exception from a ProcessExit handler is unhandled, so a normal exit ended as a fatal crash. Subscribing here,
    // before the recorder can load, puts FinishComponentCleanup ahead of it: it runs that cleanup under a catch,
    // and the library's own handler then finds nothing left to do.
    private static readonly System.Reflection.FieldInfo? ProcessExitField =
        typeof(AppDomain).GetField("ProcessExit", BindingFlags.Instance | BindingFlags.NonPublic);

    [ModuleInitializer]
    internal static void Initialize()
    {
        AssemblyLoadContext.Default.Resolving += Resolve;
        AppDomain.CurrentDomain.ProcessExit += FinishComponentCleanup;
    }

    internal static void FinishComponentCleanup(object? sender, EventArgs arguments)
    {
        try { DrainComponentUninitializers(ProcessExitHandlers(), sender, arguments, NoteCleanupFailure); }
        catch { }
    }

    // The handlers subscribed to ProcessExit, in the order the runtime will call them. Empty when this runtime
    // keeps them somewhere else; the exit then behaves as before.
    internal static Delegate[] ProcessExitHandlers()
    {
        try { return (ProcessExitField?.GetValue(AppDomain.CurrentDomain) as Delegate)?.GetInvocationList() ?? []; }
        catch { return []; }
    }

    internal static bool IsComponentUninitializer(Delegate handler) =>
        handler is EventHandler && handler.Target is Stack &&
        handler.Method.Name == "SingletonDomainUnload" && handler.Method.DeclaringType?.Name == "ModuleUninitializer";

    // Runs each C++/CLI module cleanup until its stack is empty. Every call takes cleanups off the stack before it
    // runs them, so a failure only stops that call; the next one goes on with the rest. A cleanup that stays on the
    // stack after failing is dropped, because the process is ending anyway. Other handlers are left alone.
    internal static int DrainComponentUninitializers(IEnumerable<Delegate> handlers, object? sender, EventArgs arguments, Action<Exception> report)
    {
        int failures = 0;
        foreach (var handler in handlers)
        {
            if (!IsComponentUninitializer(handler)) continue;
            var pending = (Stack)handler.Target!;
            for (int attempt = 0; attempt < 64 && pending.Count > 0; attempt++)
            {
                int before = pending.Count;
                try { ((EventHandler)handler)(sender, arguments); }
                catch (Exception error)
                {
                    failures++;
                    try { report(error); } catch { }
                    if (pending.Count >= before) break;
                }
            }
            if (pending.Count != 0) pending.Clear();
        }
        return failures;
    }

    private static void NoteCleanupFailure(Exception error)
    {
        // One line in errors.log; the message stays out of it like in crash reports, the type names the failure.
        try { (System.Windows.Application.Current as App)?.Store?.Note("The screen recorder's cleanup failed while MayBi was closing; the exit went on normally. " + error.GetType().FullName); }
        catch { }
    }

    private static Assembly? Resolve(AssemblyLoadContext context, AssemblyName name)
    {
        if (name.Name != "ScreenRecorderLib") return null;
        using var payload = typeof(CaptureNativeBootstrap).Assembly.GetManifestResourceStream("MayBi.ScreenRecorderLib.dll")
            ?? throw new FileNotFoundException("The screen recording component is missing. Reinstall MayBi.");
        using var buffer = new MemoryStream();
        payload.CopyTo(buffer);
        var bytes = buffer.ToArray();
        byte[] checksum = SHA256.HashData(bytes);
        string digest = Convert.ToHexString(checksum);
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MayBi");
        var arguments = Environment.GetCommandLineArgs();
        if (Array.IndexOf(arguments, "--isolated-diagnostics") >= 0)
        {
            int at = Array.IndexOf(arguments, "--diagnostics");
            root = at >= 0 && at + 1 < arguments.Length ? Path.GetFullPath(arguments[at + 1]) : Path.Combine(Path.GetTempPath(), "MayBi", "CaptureDiagnostics");
        }
        string file = Extract(ComponentPaths(root, digest, Path.GetTempPath()), bytes, checksum);
        string folder = Path.GetDirectoryName(file)!;
        var loaded = context.LoadFromAssemblyPath(file);
        // Other builds' extracted copies are obsolete; a copy in use by another running instance stays locked and is skipped.
        try { foreach (string stale in Directory.GetDirectories(Path.GetDirectoryName(folder)!)) if (!string.Equals(Path.GetFileName(stale), digest, StringComparison.OrdinalIgnoreCase)) { try { Directory.Delete(stale, true); } catch { } } }
        catch { }
        return loaded;
    }

    // Puts the component into the first place that takes it. The data folder can refuse new files, for example when
    // another program started MayBi and Windows redirects that program's writes; the temporary folder then serves.
    internal static string Extract(IReadOnlyList<string> files, byte[] bytes, byte[] checksum)
    {
        Exception? refused = null;
        foreach (string file in files)
        {
            try { Publish(file, bytes, checksum); return file; }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { refused ??= error; }
        }
        throw new IOException("The screen recording component could not be saved.", refused);
    }

    private static void Publish(string file, byte[] bytes, byte[] checksum)
    {
        if (MatchesPayload(file, checksum)) return;
        string folder = Path.GetDirectoryName(file)!;
        Directory.CreateDirectory(folder);
        string temporary = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, file, true);
        }
        catch (IOException) when (MatchesPayload(file, checksum))
        {
            // Another MayBi process published this same component first.
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    // Every place the component may live in, the preferred one first.
    internal static string[] ComponentPaths(string root, string digest, string tempRoot)
    {
        string preferred = ComponentPath(root, digest, tempRoot), temporary = Path.Combine(tempRoot, "MayBiCapture", digest, FileName);
        return temporary == preferred || temporary.Length > MaximumLoadPathLength ? [preferred] : [preferred, temporary];
    }

    internal static string ComponentPath(string root, string digest, string tempRoot)
    {
        string existing = Path.Combine(root, "Components", "ScreenRecorderLib", "7.0.1",
            RuntimeInformation.ProcessArchitecture.ToString(), digest, FileName);
        if (existing.Length <= MaximumLoadPathLength) return existing;

        string compact = Path.Combine(root, "Capture", digest, FileName);
        if (compact.Length <= MaximumLoadPathLength) return compact;

        string temporary = Path.Combine(tempRoot, "MayBiCapture", digest, FileName);
        if (temporary.Length <= MaximumLoadPathLength) return temporary;

        throw new PathTooLongException("No short extraction path is available for the screen recording component.");
    }

    private static bool MatchesPayload(string path, byte[] checksum) =>
        File.Exists(path) && CryptographicOperations.FixedTimeEquals(SHA256.HashData(File.ReadAllBytes(path)), checksum);
}
