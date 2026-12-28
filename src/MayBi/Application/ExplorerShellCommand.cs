using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace MayBi;

internal static class ExplorerShellCommand
{
    internal const string OpenSwitch = "--open-folder";
    internal const string ShellSwitch = "--open-folder-from-shell";
    internal const string RevealSwitch = "--show-item";
    internal const string RestoreSwitch = "--restore-default-explorer";

    internal static bool TryReadShellTarget(string[] args, out string? target)
    {
        target = null;
        if (args.Length is < 1 or > 2 || args[0] != ShellSwitch) return false;
        if (args.Length == 1) return true;

        string path = args[1];
        // The Shell substitutes %1 before Windows parses the arguments. A final
        // directory separator can then escape the command's closing quote.
        if (path.EndsWith('"'))
        {
            string basePath = path[..^1];
            bool driveRoot = basePath is { Length: 2 } && char.IsAsciiLetter(basePath[0]) && basePath[1] == ':';
            if (driveRoot || IsFileSystemPath(basePath)) path = basePath + Path.DirectorySeparatorChar;
        }
        if (!IsFileSystemPath(path) && !IsNamespace(path)) return false;
        target = path;
        return true;
    }

    internal static bool IsThisPc(string target) =>
        target.Equals("shell:MyComputerFolder", StringComparison.OrdinalIgnoreCase) ||
        IsNamespaceClass(target, "{20D04FE0-3AEA-1069-A2D8-08002B30309D}");

    internal static bool IsRecycleBin(string target) =>
        target.Equals("shell:RecycleBinFolder", StringComparison.OrdinalIgnoreCase) ||
        IsNamespaceClass(target, "{645FF040-5081-101B-9F08-00AA002F954E}");

    private static bool IsNamespaceClass(string target, string clsid) =>
        target.Equals("::" + clsid, StringComparison.OrdinalIgnoreCase) ||
        target.Equals("shell:::" + clsid, StringComparison.OrdinalIgnoreCase);

    internal static bool IsFileSystemPath(string path) =>
        SafeArgument(path) && Path.IsPathFullyQualified(path) && !path.StartsWith(@"\\.\", StringComparison.Ordinal) &&
        !path.StartsWith(@"\\??\", StringComparison.Ordinal);

    internal static bool IsNamespace(string path) =>
        SafeArgument(path) && (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) || path.StartsWith("::{", StringComparison.Ordinal));

    private static bool SafeArgument(string path) => path.Length != 0 && path.IndexOfAny(['"', '\0', '\r', '\n']) < 0;

    internal static ProcessStartInfo MayBiProcess(string executable, string commandSwitch, string? target)
    {
        var command = new ProcessStartInfo(executable) { UseShellExecute = false };
        command.ArgumentList.Add(commandSwitch);
        if (target != null) command.ArgumentList.Add(target);
        return command;
    }

    internal static string NormalizeProvider(string? provider) => provider is "MayFiles" or "Files" or "Explorer" ? provider : "MayFiles";

    internal static ProcessStartInfo ProviderProcess(string executable, string? target, bool reveal = false)
    {
        var command = new ProcessStartInfo(executable) { UseShellExecute = false };
        if (target != null)
        {
            command.ArgumentList.Add(reveal ? "-select" : "-directory");
            command.ArgumentList.Add(target);
        }
        return command;
    }

    internal static bool DispatchProvider(string provider, string? executable, string? target, bool reveal,
        Func<ProcessStartInfo, bool> start)
    {
        if (target != null && !IsFileSystemPath(target) && (reveal || !IsNamespace(target))) return false;
        bool providerTarget = target == null || IsFileSystemPath(target) || !reveal && (IsThisPc(target) || IsRecycleBin(target));
        return provider != "Explorer" && executable != null && providerTarget &&
            start(ProviderProcess(executable, target, reveal)) || start(WindowsProcess(target, reveal));
    }

    internal static ProcessStartInfo WindowsProcess(string? target, bool reveal = false)
    {
        var command = new ProcessStartInfo(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")) { UseShellExecute = false };
        // Explorer uses its own comma-separated switch syntax. Quote the
        // target even when it contains no whitespace.
        if (target != null) command.Arguments = (reveal ? "/select," : "") + "\"" + target + "\"";
        return command;
    }

    internal static bool TryStart(ProcessStartInfo command)
    {
        try
        {
            using var launched = Process.Start(command);
            return launched != null;
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException or IOException or ArgumentException)
        {
            return false;
        }
    }

    internal static bool Dispatch(string? executable, string? target, Func<ProcessStartInfo, bool> start) =>
        executable != null && start(MayBiProcess(executable, ShellSwitch, target)) || start(WindowsProcess(target));
}
