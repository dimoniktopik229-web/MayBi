using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;
using Microsoft.Win32;

namespace MayBi;

// "Share your setup by link": a preset file, compressed into a maybi:// link. No server
// is involved; the link itself carries the preset, and the friend's MayBi reads it with
// the same audited reader as a .maybi-preset file, then shows a preview before anything changes.
internal static class SetupShareLink
{
    internal const string Scheme = "maybi";
    internal const string Prefix = "maybi://setup/1/";
    internal const int MaxLinkLength = 16 * 1024;
    private const int MaxJsonBytes = 256 * 1024;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    internal static string Create(string name, Settings settings) => Encode(SettingsPresetFile.Export(name, settings, compact: true));

    internal static string Encode(string json)
    {
        using var packed = new MemoryStream();
        using (var deflate = new DeflateStream(packed, CompressionLevel.SmallestSize, leaveOpen: true))
            deflate.Write(Encoding.UTF8.GetBytes(json));
        return Prefix + Convert.ToBase64String(packed.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    // Finds a setup link anywhere in pasted text, for example a chat message around it.
    internal static bool TryExtract(string? text, out string link)
    {
        link = "";
        if (string.IsNullOrEmpty(text)) return false;
        int at = text.IndexOf("maybi://setup/", StringComparison.OrdinalIgnoreCase);
        if (at < 0) return false;
        int end = at;
        while (end < text.Length && end - at <= MaxLinkLength && !char.IsWhiteSpace(text[end]) && text[end] is not ('"' or '\'' or '<' or '>' or ')' or ']')) end++;
        if (end - at > MaxLinkLength) return false;
        link = text[at..end].TrimEnd('/', '.', ',', ';');
        return true;
    }

    internal static bool TryDecode(string? text, out string json)
    {
        json = "";
        if (!TryExtract(text, out var link) || !link.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) return false;
        string data = link[Prefix.Length..];
        if (data.Length == 0 || data.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))) return false;

        string base64 = data.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '=');
        var packed = new byte[base64.Length * 3 / 4];
        if (!Convert.TryFromBase64String(base64, packed, out int length)) return false;

        try
        {
            using var input = new MemoryStream(packed, 0, length);
            using var inflate = new DeflateStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            var buffer = new byte[16 * 1024];
            int read;
            // A tiny link must not unpack into something huge.
            while ((read = inflate.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (output.Length + read > MaxJsonBytes) return false;
                output.Write(buffer, 0, read);
            }
            json = StrictUtf8.GetString(output.GetBuffer(), 0, (int)output.Length);
            return json.Length > 0;
        }
        catch (Exception error) when (error is InvalidDataException or DecoderFallbackException or IOException)
        {
            json = "";
            return false;
        }
    }
}

// Hands a link that Windows opened to the running MayBi, and registers maybi:// for this user.
internal static class SetupLinkInbox
{
    private static readonly TimeSpan Freshness = TimeSpan.FromMinutes(10);
    private static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MayBi");
    private static string PendingPath => Path.Combine(Folder, "incoming-setup-link.txt");

    internal static string? Find(string[] args) =>
        args.FirstOrDefault(arg => arg.Length <= SetupShareLink.MaxLinkLength && arg.StartsWith(SetupShareLink.Scheme + ":", StringComparison.OrdinalIgnoreCase));

    internal static void Post(string link)
    {
        Directory.CreateDirectory(Folder);
        string temporary = PendingPath + ".tmp";
        File.WriteAllText(temporary, link);
        File.Move(temporary, PendingPath, overwrite: true);
    }

    internal static string? Take()
    {
        try
        {
            var file = new FileInfo(PendingPath);
            if (!file.Exists) return null;
            string? link = DateTime.UtcNow - file.LastWriteTimeUtc <= Freshness && file.Length <= SetupShareLink.MaxLinkLength * 4
                ? File.ReadAllText(file.FullName) : null;
            file.Delete();
            return link;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
    }

    // A link from a browser or chat becomes a launch of MayBi with only that link. Nothing else
    // on that command line is trusted: the link is stored, and MayBi opens Settings without
    // other arguments, where the person sees a preview and decides.
    internal static bool TryHandle(string[] args)
    {
        if (Find(args) is not { } link) return false;
        try { Post(link); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return true; }
        try
        {
            using var signal = System.Threading.EventWaitHandle.OpenExisting("Local\\MayBi.OpenSettings");
            signal.Set();
        }
        catch (System.Threading.WaitHandleCannotBeOpenedException)
        {
            if (Environment.ProcessPath is { } executable)
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(executable, "--settings") { UseShellExecute = false }); }
                catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException) { }
        }
        return true;
    }

    internal static string Command(string executable) => "\"" + executable + "\" \"%1\"";

    // Points maybi:// at this MayBi when nothing handles it yet, the old target is gone,
    // or this is the installed copy. A portable or test copy never takes it from an installed one.
    internal static void Register(string executable, Action<Exception> log)
    {
        try
        {
            using var root = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + SetupShareLink.Scheme);
            string command = Command(executable);
            string? existing;
            using (var current = root.OpenSubKey(@"shell\open\command")) existing = current?.GetValue(null) as string;
            if (existing == command && root.GetValue("URL Protocol") != null) return;
            bool installed = executable.StartsWith(InstallPaths.Default + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            if (existing != null && !installed && File.Exists(Target(existing))) return;
            root.SetValue(null, "URL:MayBi setup link");
            root.SetValue("URL Protocol", "");
            using (var icon = root.CreateSubKey("DefaultIcon")) icon.SetValue(null, "\"" + executable + "\",0");
            using (var open = root.CreateSubKey(@"shell\open\command")) open.SetValue(null, command);
        }
        catch (Exception error) when (error is UnauthorizedAccessException or SecurityException or IOException) { log(error); }
    }

    internal static string Target(string command)
    {
        command = command.Trim();
        if (command.StartsWith('"'))
        {
            int end = command.IndexOf('"', 1);
            return end > 1 ? command[1..end] : "";
        }
        int space = command.IndexOf(' ');
        return space < 0 ? command : command[..space];
    }
}
