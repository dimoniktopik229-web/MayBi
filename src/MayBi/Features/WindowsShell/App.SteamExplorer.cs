using System;
using System.Threading.Tasks;

namespace MayBi;

public sealed partial class App
{
    private Task<SteamExplorerLibraryResult?> pendingSteamExplorerUpdate = Task.FromResult<SteamExplorerLibraryResult?>(null);
    private (bool Enabled, bool Cleanup, SteamExplorerOptions? Options)? lastQueuedSteamExplorer, lastFailedSteamExplorer;

    private void InitializeSteamExplorer()
    {
        if (DiagnosticMode) return;
        SettingsChanged += QueueSteamExplorerIfChanged;
        QueueSteamExplorerIfChanged();
    }

    private async void QueueSteamExplorerIfChanged()
    {
        var current = (Settings.SteamExplorerEnabled, Settings.SteamExplorerCleanupOnDisable,
            Settings.SteamExplorerEnabled ? SteamExplorerOptions.FromSettings(Settings) : null);
        if (lastQueuedSteamExplorer == current) return;
        // A failed state is retried only after the user changes the Steam settings, so an
        // unrelated settings change does not repeat the same error notification.
        if (lastFailedSteamExplorer == current) { lastQueuedSteamExplorer = current; return; }
        lastQueuedSteamExplorer = current;
        try { await RefreshSteamExplorerAsync(); lastFailedSteamExplorer = null; }
        catch (Exception)
        {
            if (lastQueuedSteamExplorer != current) return;
            lastQueuedSteamExplorer = null;
            lastFailedSteamExplorer = current;
            Notify(Localization.Text("Steam games in File Explorer"),
                Localization.Text("Could not apply the Steam integration. Check the log for details."));
        }
    }

    internal Task<SteamExplorerLibraryResult?> RefreshSteamExplorerAsync()
    {
        if (DiagnosticMode) return Task.FromResult<SteamExplorerLibraryResult?>(null);
        var previous = pendingSteamExplorerUpdate;
        var snapshot = Settings.CopyForPreview();
        pendingSteamExplorerUpdate = ReconcileAfter(previous, snapshot);
        return pendingSteamExplorerUpdate;
    }

    private async Task<SteamExplorerLibraryResult?> ReconcileAfter(Task previous, Settings snapshot)
    {
        try { await previous; }
        catch (Exception) { /* Each failed update is observed by its original caller. */ }
        try { return await Task.Run(() => SteamExplorerIntegration.Reconcile(Store.DirectoryPath, snapshot)); }
        catch (Exception error)
        {
            Store.Log(error);
            throw;
        }
    }

    private static bool TryRemoveSteamExplorerRegistration(string[] args)
    {
        if (args is not ["--remove-steam-explorer-registration"]) return false;
        try
        {
            SteamExplorerIntegration.RemoveRegistration();
            Environment.ExitCode = 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error.Message);
            Environment.ExitCode = 1;
        }
        return true;
    }
}
