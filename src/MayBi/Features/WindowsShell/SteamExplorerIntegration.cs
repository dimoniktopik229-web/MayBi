using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;

namespace MayBi;

internal static class SteamExplorerIntegration
{
    internal static SteamExplorerLibraryResult? Reconcile(string storeRoot, Settings settings)
    {
        if (!settings.SteamExplorerEnabled)
        {
            WithRegistration(registration =>
            {
                if (registration.Disable())
                    NotifyExplorer();
                if (settings.SteamExplorerCleanupOnDisable)
                    SteamExplorerLibrary.RemoveIntegrationShortcuts(storeRoot);
                return false;
            });
            return null;
        }

        var options = SteamExplorerOptions.FromSettings(settings);
        return WithRegistration(registration =>
        {
            string[] roots = WallpaperLibraryService.InstalledSteamRoots().Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var library = SteamExplorerLibrary.RefreshIntegration(storeRoot, roots, options, DateTimeOffset.UtcNow);
            string? icon = SteamExplorerArtwork.NavigationIcon(options.NavigationIcon, roots);
            if (registration.Enable(SteamExplorerRegistration.BuildPlan(library.FolderPath,
                SteamExplorerLibrary.NodeDisplayName(options), options.Position, icon)))
                NotifyExplorer();
            return library;
        });
    }

    internal static bool RemoveRegistration() => WithRegistration(registration =>
    {
        bool removed = registration.Disable();
        if (removed)
            NotifyExplorer();
        return removed;
    });

    internal static bool TryOpenRegisteredFolder(string storeRoot) => WithRegistration(registration =>
        registration.RegisteredTargetFolder() is { } target && SteamExplorerLibrary.IsIntegrationFolder(storeRoot, target) &&
        ExplorerShellCommand.TryStart(ExplorerShellCommand.WindowsProcess("shell:::" + SteamExplorerRegistration.FolderClass)));

    private static T WithRegistration<T>(Func<SteamExplorerRegistration, T> action)
    {
        using var identity = WindowsIdentity.GetCurrent();
        string sid = identity.User?.Value ?? throw new InvalidOperationException("The current user has no SID.");
        using var mutex = new Mutex(false, @"Local\MayBi.SteamExplorer." + sid);
        bool acquired;
        try { acquired = mutex.WaitOne(TimeSpan.FromSeconds(30)); }
        catch (AbandonedMutexException) { acquired = true; }
        if (!acquired)
            throw new TimeoutException("The Steam library is already being updated.");
        try { return action(new(new UserExplorerRoutingRegistry())); }
        finally { mutex.ReleaseMutex(); }
    }

    private static void NotifyExplorer()
    {
        const int associationChanged = 0x08000000;
        SHChangeNotify(associationChanged, 0, IntPtr.Zero, IntPtr.Zero);
    }

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr first, IntPtr second);
}
