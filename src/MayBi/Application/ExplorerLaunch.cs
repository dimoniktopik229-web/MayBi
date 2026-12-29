using System;
using System.IO;

namespace MayBi;

internal static class ExplorerLaunch
{
    internal static bool TryStart(string? directory) =>
        TryStartProvider(Store.LoadSettingsReadOnly().FileManagerProvider, directory);

    internal static bool TryStartProvider(string provider, string? path = null) =>
        Dispatch(provider, path, reveal: false);

    internal static bool TryStartExactProvider(string provider, string directory)
    {
        if (!ExplorerShellCommand.IsFileSystemPath(directory) || !Directory.Exists(directory)) return false;
        if (provider == "Explorer") return ExplorerShellCommand.TryStart(ExplorerShellCommand.WindowsProcess(directory));
        if (provider is not ("MayFiles" or "Files")) return false;

        string? executable = ProviderExecutable(provider);
        return executable != null && ExplorerShellCommand.TryStart(ExplorerShellCommand.ProviderProcess(executable, directory));
    }

    internal static bool TryRevealConfiguredItem(string path) =>
        Dispatch(Store.LoadSettingsReadOnly().FileManagerProvider, path, reveal: true);

    internal static bool TryRevealItem(string path) => TryRevealConfiguredItem(path);

    internal static bool IsProviderAvailable(string provider)
    {
        provider = ExplorerShellCommand.NormalizeProvider(provider);
        return provider == "Explorer" || ProviderExecutable(provider) != null;
    }

    // What really opens: a file manager that is not installed any more hands over to Windows Explorer.
    internal static string Opens(string? provider, Func<string, bool> available)
    {
        provider = ExplorerShellCommand.NormalizeProvider(provider);
        return available(provider) ? provider : "Explorer";
    }

    // What opens folders in Windows with these settings.
    internal static string OpensFolders(Settings settings, Func<string, bool> available) =>
        settings.ExplorerReplacementEnabled ? Opens(settings.FileManagerProvider, available) : "Explorer";

    private static bool Dispatch(string provider, string? target, bool reveal)
    {
        provider = Opens(provider, IsProviderAvailable);
        if (target != null && ExplorerShellCommand.IsFileSystemPath(target) &&
            (reveal ? !File.Exists(target) && !Directory.Exists(target) : !Directory.Exists(target))) return false;
        return ExplorerShellCommand.DispatchProvider(provider, ProviderExecutable(provider), target, reveal, ExplorerShellCommand.TryStart);
    }

    private static string? ProviderExecutable(string provider)
    {
        if (provider == "Explorer") return null;
        string alias = provider == "Files" ? "files-stable.exe" : "mayfiles.exe";
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string appAlias = Path.Combine(local, "Microsoft", "WindowsApps", alias);
        if (File.Exists(appAlias)) return appAlias;
        foreach (string entry in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            try
            {
                string candidate = Path.Combine(entry.Trim().Trim('"'), alias);
                if (Path.IsPathFullyQualified(candidate) && File.Exists(candidate)) return candidate;
            }
            catch (Exception error) when (error is ArgumentException or NotSupportedException) { }
        }
        return null;
    }

    internal static bool TryRun(string[] args)
    {
        if (args.Length == 0) return false;
        if (args[0] == ExplorerShellCommand.RestoreSwitch)
        {
            Environment.ExitCode = args.Length == 1 && ExplorerRoutingRegistration.TryDisable(out _) ? 0 : 1;
            return true;
        }
        bool fromShell = args[0] == ExplorerShellCommand.ShellSwitch;
        bool reveal = args[0] is ExplorerShellCommand.RevealSwitch or "--reveal-file";
        if (!fromShell && !reveal && args[0] != ExplorerShellCommand.OpenSwitch) return false;
        Environment.ExitCode = 2;
        if (args.Length > 2 || reveal && args.Length != 2) return true;
        string? target = args.Length == 2 ? args[1] : null;
        if (fromShell && !ExplorerShellCommand.TryReadShellTarget(args, out target)) return true;
        Environment.ExitCode = Dispatch(Store.LoadSettingsReadOnly().FileManagerProvider, target, reveal) ? 0 : 1;
        return true;
    }
}
