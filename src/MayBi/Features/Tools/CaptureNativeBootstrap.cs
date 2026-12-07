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
    [ModuleInitializer]
    internal static void Initialize() => AssemblyLoadContext.Default.Resolving += Resolve;

    private static Assembly? Resolve(AssemblyLoadContext context, AssemblyName name)
    {
        if (name.Name != "ScreenRecorderLib") return null;
        using var payload = typeof(CaptureNativeBootstrap).Assembly.GetManifestResourceStream("MayBi.ScreenRecorderLib.dll")
            ?? throw new FileNotFoundException("The screen recording component is missing. Reinstall MayBi.");
        using var buffer = new MemoryStream(); payload.CopyTo(buffer); var bytes = buffer.ToArray();
        string digest = Convert.ToHexString(SHA256.HashData(bytes));
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MayBi");
        var arguments = Environment.GetCommandLineArgs();
        if (Array.IndexOf(arguments, "--isolated-diagnostics") >= 0)
        {
            int at = Array.IndexOf(arguments, "--diagnostics");
            root = at >= 0 && at + 1 < arguments.Length ? Path.GetFullPath(arguments[at + 1]) : Path.Combine(Path.GetTempPath(), "MayBi", "CaptureDiagnostics");
        }
        string folder = Path.Combine(root, "Components", "ScreenRecorderLib", "7.0.1", RuntimeInformation.ProcessArchitecture.ToString(), digest);
        Directory.CreateDirectory(folder); string file = Path.Combine(folder, "ScreenRecorderLib.dll");
        if (!File.Exists(file) || !CryptographicOperations.FixedTimeEquals(SHA256.HashData(File.ReadAllBytes(file)), SHA256.HashData(bytes)))
        {
            string temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try { File.WriteAllBytes(temporary, bytes); File.Move(temporary, file, true); }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        var loaded = context.LoadFromAssemblyPath(file);
        // Other builds' extracted copies are obsolete; a copy in use by another running instance stays locked and is skipped.
        try { foreach (string stale in Directory.GetDirectories(Path.GetDirectoryName(folder)!)) if (!string.Equals(Path.GetFileName(stale), digest, StringComparison.OrdinalIgnoreCase)) { try { Directory.Delete(stale, true); } catch { } } }
        catch { }
        return loaded;
    }
}
