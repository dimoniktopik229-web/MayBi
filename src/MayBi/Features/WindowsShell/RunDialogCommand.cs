using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace MayBi;

internal readonly record struct RunDialogCommand(string Target, string Arguments)
{
    internal const int MaxLength = 8192;
    private static readonly char[] LineBreaks = ['\0', '\r', '\n'];
    private static readonly char[] Separators = [' ', '\t'];
    internal static bool ValidText(string? text) => text is { Length: > 0 and <= MaxLength } &&
        !string.IsNullOrWhiteSpace(text) && text.IndexOfAny(LineBreaks) < 0;

    internal static RunDialogCommand? Parse(string text, string workingDirectory,
        Func<string, string>? expand = null, Func<string, bool>? directoryExists = null, Func<string, bool>? fileExists = null)
    {
        if (!ValidText(text)) return null;
        text = text.Trim();
        expand ??= Environment.ExpandEnvironmentVariables;
        directoryExists ??= Directory.Exists;
        fileExists ??= File.Exists;

        if (text[0] == '"')
        {
            int closingQuote = text.IndexOf('"', 1);
            if (closingQuote < 2 || closingQuote + 1 < text.Length && !char.IsWhiteSpace(text[closingQuote + 1])) return null;
            return ExpandedTarget(expand(text[1..closingQuote]), expand(text[(closingQuote + 1)..].TrimStart()));
        }

        string full = expand(text);
        if (!ValidText(full)) return null;
        if (IsProtocol(full)) return new(full, "");

        // «D:» is the disk itself, not the folder a program last used on it.
        if (full.Length == 2 && full[1] == ':') full += @"\";

        int split = text.IndexOfAny(Separators);
        if (split < 0) return ExpandedTarget(full, "");

        // A whole existing filesystem path can include spaces. Otherwise,
        // split the original text so expansion cannot change the program boundary.
        if (full.IndexOf('"') < 0)
        {
            string path = Path.IsPathRooted(full) ? full : Path.Combine(workingDirectory, full);
            if (directoryExists(path) || fileExists(path)) return new(path, "");
        }
        // C:\Program Files\Editor\editor.exe /open, without quotes: the longest beginning that is a file is the program,
        // so a file named C:\Program.exe never starts in its place.
        if (Path.IsPathFullyQualified(full))
            for (int end = text.LastIndexOfAny(Separators); end > 0; end = text.LastIndexOfAny(Separators, end - 1))
            {
                string program = expand(text[..end].TrimEnd());
                if (program.IndexOf('"') >= 0) continue;
                if (!fileExists(program)) { program += ".exe"; if (!fileExists(program)) continue; }
                return ExpandedTarget(program, expand(text[end..].TrimStart()));
            }

        string target = expand(text[..split]);
        // A path truncated at its first space must never resolve to a shorter executable.
        if (PathLike(target) && !Path.HasExtension(target)) return null;
        return ExpandedTarget(target, expand(text[(split + 1)..].TrimStart()));
    }

    private static RunDialogCommand? ExpandedTarget(string target, string arguments) =>
        ValidText(target) && target.IndexOf('"') < 0 && arguments.IndexOfAny(LineBreaks) < 0
            ? new(target, arguments) : null;

    internal static bool PathLike(string target) => target.IndexOfAny(['\\', '/']) >= 0 || Path.IsPathRooted(target);

    internal static bool IsProtocol(string value)
    {
        if (value.StartsWith("::{", StringComparison.Ordinal)) return true;
        int colon = value.IndexOf(':');
        return colon > 1 && Uri.CheckSchemeName(value[..colon]);
    }

    internal static string? Launch(string text, bool administrator, Func<string, bool> openFolder)
    {
        string workingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        try
        {
            WindowsEnvironment.Refresh();
            if (Parse(text, workingDirectory) is not { } command) return "Quote paths containing spaces when supplying arguments.";
            if (command.Arguments.Length == 0 && !IsProtocol(command.Target))
            {
                string target = Path.GetFullPath(command.Target, workingDirectory);
                if (Directory.Exists(target)) return openFolder(target) ? null : "Windows could not open that command.";
            }
            string address = command.Target.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? "https://" + command.Target : command.Target;
            using var process = Process.Start(new ProcessStartInfo(address, command.Arguments)
            {
                UseShellExecute = true,
                WorkingDirectory = workingDirectory,
                Verb = administrator && !IsProtocol(address) ? "runas" : ""
            });
            // A successful shell association can reuse an existing application.
            return null;
        }
        catch (Win32Exception error)
        {
            string name = text.Trim();
            return error.NativeErrorCode switch
            {
                // The person answered «No» to the Windows permission question.
                1223 => "Windows did not get your permission. Nothing was started.",
                2 or 3 => Localization.Format("Windows cannot find “{0}”. Check the name and try again.", name.Length > 60 ? name[..60] + "…" : name),
                1155 when administrator => "This cannot be opened as administrator.",
                _ => "Windows could not open that command."
            };
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException or IOException or NotSupportedException)
        {
            return "Windows could not open that command.";
        }
    }
}
