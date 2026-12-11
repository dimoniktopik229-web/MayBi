using System;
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

    [ModuleInitializer]
    internal static void Initialize() => AssemblyLoadContext.Default.Resolving += Resolve;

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
        string file = ComponentPath(root, digest, Path.GetTempPath());
        string folder = Path.GetDirectoryName(file)!;
        Directory.CreateDirectory(folder);
        if (!MatchesPayload(file, checksum))
        {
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
        var loaded = context.LoadFromAssemblyPath(file);
        // Other builds' extracted copies are obsolete; a copy in use by another running instance stays locked and is skipped.
        try { foreach (string stale in Directory.GetDirectories(Path.GetDirectoryName(folder)!)) if (!string.Equals(Path.GetFileName(stale), digest, StringComparison.OrdinalIgnoreCase)) { try { Directory.Delete(stale, true); } catch { } } }
        catch { }
        return loaded;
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
