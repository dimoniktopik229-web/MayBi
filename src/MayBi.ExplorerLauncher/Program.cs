using MayBi;
using System.ComponentModel;
using System.Diagnostics;

if (args is [ExplorerShellCommand.RestoreSwitch])
    return ExplorerRoutingRegistration.TryDisable(out _) ? 0 : 1;

if (!ExplorerShellCommand.TryReadShellTarget(args, out var target)) return 2;

string? app = null;
try
{
    if (Environment.ProcessPath is string launcher)
        app = new ExplorerRoutingTransaction(new UserExplorerRoutingRegistry()).ResolveLauncherTarget(launcher);
}
catch (Exception)
{
    // A missing or unreadable journal must leave the system browser available.
}

// Selection arrives through IShellWindows after the folder verb, not argv.
// Only the trusted installed sibling may receive that delayed request.
if (app != null && target != null && ExplorerShellCommand.IsFileSystemPath(target) && Directory.Exists(target) &&
    TrySelectionBridge(app, target)) return 0;

return ExplorerShellCommand.Dispatch(app, target, ExplorerShellCommand.TryStart) ? 0 : 1;

static bool TrySelectionBridge(string app, string folder)
{
    try
    {
        if (Environment.ProcessPath is not string launcher || !File.Exists(app)) return false;
        string directory = Path.GetDirectoryName(launcher)!;
        string helper = Path.Combine(directory, "MayBi.ExplorerSelection.exe");
        if (!File.Exists(helper) || File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint) ||
            File.GetAttributes(helper).HasFlag(FileAttributes.ReparsePoint)) return false;
        var command = new ProcessStartInfo(helper) { UseShellExecute = false, CreateNoWindow = true };
        command.ArgumentList.Add(app);
        command.ArgumentList.Add(folder);
        using var process = Process.Start(command);
        if (process == null) return false;
        // This standalone broker has no UI. The companion bounds its own STA
        // message pump to retain late selection and reports dispatch success.
        process.WaitForExit();
        return process.ExitCode == 0;
    }
    catch (Exception error) when (error is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException)
    {
        return false;
    }
}

