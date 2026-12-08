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
    private static readonly string[] WindowsCommands =
    [
        "calc.exe", "cmd.exe", "control.exe", "explorer.exe", "ms-settings:",
        "notepad.exe", "powershell.exe", "taskmgr.exe", "winver.exe", "%TEMP%"
    ];

    internal static bool ValidText(string? text) => text is { Length: > 0 and <= MaxLength } &&
        !string.IsNullOrWhiteSpace(text) && text.IndexOfAny(LineBreaks) < 0;

    internal static RunDialogCommand? Parse(string text, string workingDirectory,
        Func<string, string>? expand = null, Func<string, bool>? directoryExists = null)
    {
        if (!ValidText(text)) return null;
        text = text.Trim();
        expand ??= Environment.ExpandEnvironmentVariables;
        directoryExists ??= Directory.Exists;

        if (text[0] == '"')
        {
            int closingQuote = text.IndexOf('"', 1);
            if (closingQuote < 2 || closingQuote + 1 < text.Length && !char.IsWhiteSpace(text[closingQuote + 1])) return null;
            return ExpandedTarget(expand(text[1..closingQuote]), expand(text[(closingQuote + 1)..].TrimStart()));
        }

        string full = expand(text);
        if (!ValidText(full)) return null;
        if (IsProtocol(full)) return new(full, "");

        int split = text.IndexOfAny(Separators);
        if (split < 0) return ExpandedTarget(full, "");

        // A whole existing filesystem path can include spaces. Otherwise,
        // split the original text so expansion cannot change the program boundary.
        if (full.IndexOf('"') < 0)
        {
            string path = Path.IsPathRooted(full) ? full : Path.Combine(workingDirectory, full);
            if (directoryExists(path) || File.Exists(path)) return new(path, "");
        }

        string target = expand(text[..split]);
        // A path truncated at its first space must never resolve to a shorter executable.
        if (PathLike(target) && !Path.HasExtension(target)) return null;
        return ExpandedTarget(target, expand(text[(split + 1)..].TrimStart()));
    }

    private static RunDialogCommand? ExpandedTarget(string target, string arguments) =>
        ValidText(target) && target.IndexOf('"') < 0 && arguments.IndexOfAny(LineBreaks) < 0
            ? new(target, arguments) : null;

    private static bool PathLike(string target) => target.IndexOfAny(['\\', '/']) >= 0 || Path.IsPathRooted(target);

    private static bool IsProtocol(string value)
    {
        if (value.StartsWith("::{", StringComparison.Ordinal)) return true;
        int colon = value.IndexOf(':');
        return colon > 1 && Uri.CheckSchemeName(value[..colon]);
    }

    internal static string[] Suggestions(string input, IEnumerable<string> recent)
    {
        string query = input.TrimStart();
        IEnumerable<string> candidates = query.Length == 0 ? recent : recent.Concat(WindowsCommands);
        return candidates.Where(command => command.StartsWith(query, StringComparison.OrdinalIgnoreCase) && command != input)
            .Distinct(StringComparer.Ordinal).Take(5).ToArray();
    }

    internal static string? Launch(string text, Func<string, bool> openFolder)
    {
        string workingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        try
        {
            if (Parse(text, workingDirectory) is not { } command) return "Quote paths containing spaces when supplying arguments.";
            if (command.Arguments.Length == 0 && !IsProtocol(command.Target))
            {
                string target = Path.GetFullPath(command.Target, workingDirectory);
                if (Directory.Exists(target)) return openFolder(target) ? null : "Windows could not open that command.";
            }
            using var process = Process.Start(new ProcessStartInfo(command.Target, command.Arguments)
            {
                UseShellExecute = true,
                WorkingDirectory = workingDirectory
            });
            // A successful shell association can reuse an existing application.
            return null;
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException or ArgumentException or IOException or NotSupportedException)
        {
            return "Windows could not open that command.";
        }
    }
}
