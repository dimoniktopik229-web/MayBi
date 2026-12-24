using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;

namespace MayBi;

internal enum LocalMediaRegistrationState { Unavailable, NotRegistered, Incomplete, Registered, Unknown }

// Registers a candidate only. Windows owns the user's choice of default application.
internal static class LocalMediaRegistration
{
    internal static readonly string[] SupportedExtensions = [".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp", .. LocalAudioQueue.Extensions, ".mp4", ".m4v", ".wmv", ".avi", ".mov"];
    private const string DefaultsUri = "ms-settings:defaultapps";
    private const string ForwardingFile = "MAYBI_MEDIA_FORWARDED_FILE";
    private static bool DiagnosticInvocation => Environment.GetCommandLineArgs().Any(a => a.Contains("diagnostic", StringComparison.OrdinalIgnoreCase) || a == "--self-test");
    private static bool? applied;
    internal static void Sync(bool enabled, bool diagnosticMode)
    {
        if (diagnosticMode || DiagnosticInvocation || Environment.ProcessPath is not string executable ||
            !OfficialUpdates.IsAutomaticInstallPath(executable)) return;
        if (applied == enabled) return;

        var association = UserAssociation(executable);
        bool registered = association.HasCandidate();
        if (enabled)
        {
            if (!registered || !association.HasPreviousDefaultsSnapshot())
            {
                using var defaults = WindowsMediaDefaults.TryOpen();
                if (defaults != null) association.RememberPreviousDefaults(defaults.Read, fillMissingOnly: registered);
            }
            association.Register();
        }
        else association.WithdrawCandidate();
        if (registered != enabled) WindowsMediaDefaults.NotifyRegistrationChanged();
        applied = enabled;
    }

    internal static void MaintainAfterInstall(string previousExecutable, string executable) =>
        UserAssociation(executable).Repoint(previousExecutable);

    private static LocalMediaAssociation UserAssociation(string executable) =>
        new(new UserExplorerRoutingRegistry(), executable, SupportedExtensions);

    internal static LocalMediaRegistrationState ReadState(bool diagnosticMode)
    {
        if (diagnosticMode || DiagnosticInvocation) return LocalMediaRegistrationState.Unavailable;
        try
        {
            if (Environment.ProcessPath is not string executable || !OfficialUpdates.IsAutomaticInstallPath(executable))
                return LocalMediaRegistrationState.Unavailable;
            var association = UserAssociation(executable);
            if (association.IsRegistered()) return LocalMediaRegistrationState.Registered;
            return association.HasCandidate() ? LocalMediaRegistrationState.Incomplete : LocalMediaRegistrationState.NotRegistered;
        }
        catch (Exception error) when (IsRegistryFailure(error)) { return LocalMediaRegistrationState.Unknown; }
    }

    internal static bool IsRegistryFailure(Exception error) =>
        error is System.Security.SecurityException or IOException or UnauthorizedAccessException;

    internal static void OpenDefaults()
    {
        if (DiagnosticInvocation) return;
        if (ReadState(false) == LocalMediaRegistrationState.Registered)
        {
            try
            {
                LaunchDefaults(DefaultsUri + "?registeredAppUser=" + Uri.EscapeDataString(LocalMediaAssociation.ApplicationName));
                return;
            }
            catch (System.ComponentModel.Win32Exception) { }
        }
        LaunchDefaults(DefaultsUri);
    }

    internal static void OpenDefaultsAfterApply(bool enabled)
    {
        var state = ReadState(false);
        if (state == LocalMediaRegistrationState.Unavailable) return;
        if (enabled)
        {
            if (state == LocalMediaRegistrationState.Registered) OpenDefaults();
        }
        else LaunchDefaults(DefaultsUri);
    }

    private static void LaunchDefaults(string uri)
    {
        using var process = Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
    }

    internal static void LaunchWorkspace(string? initialPath = null)
    {
        if (DiagnosticInvocation || Environment.ProcessPath is not string executable) return;
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add("--media-library");
        if (initialPath != null && (MediaLibraryCatalog.IsVideo(initialPath) || LocalAudioQueue.IsAudio(initialPath)))
            start.ArgumentList.Add(initialPath);
        using var process = Process.Start(start);
    }

    internal static bool LaunchViewer(string path)
    {
        if (DiagnosticInvocation || Environment.ProcessPath is not string executable || !LocalMiniPlayerWindow.IsLocalFile(path))
            return false;
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add("--view-media");
        start.ArgumentList.Add(Path.GetFullPath(path));
        using var process = Process.Start(start);
        return process!=null;
    }

    internal static void PickViewerFile(Window owner)
    {
        var picker = new Microsoft.Win32.OpenFileDialog
        {
            Title = Localization.Text("Open media in a new window"),
            Filter = Localization.Text("Photos, audio and video")+"|"+string.Join(";",SupportedExtensions.Select(ext=>"*"+ext))+";*.mkv;*.webm",
            CheckFileExists = true
        };
        if (picker.ShowDialog(owner)==true) LaunchViewer(picker.FileName);
    }

    internal static void RecordPlayback(string path)
    {
        if (DiagnosticInvocation) return;
        _ = System.Threading.Tasks.Task.Run(() =>
        {
            try { new MediaLibraryCatalog(MediaDataDirectory()).MarkPlayed(path); }
            catch (Exception error) when (IsRegistryFailure(error) || error is InvalidOperationException or ArgumentException) { }
        });
    }

    private static string MediaDataDirectory() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MayBi");

    // Every media window holds this name while it is open, so an update knows about it without touching the window.
    private static string WindowName(string executable) => "Local\\MayBi.MediaWindow." +
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(executable).ToUpperInvariant())))[..32];
    internal static IDisposable HoldWindow(string executable) => new System.Threading.Mutex(false, WindowName(executable));
    internal static bool WindowOpen(string executable)
    {
        if (!System.Threading.Mutex.TryOpenExisting(WindowName(executable), out var mark)) return false;
        mark.Dispose();
        return true;
    }

    internal static bool TryHandle(string[] args)
    {
        if (args is ["--remove-media-registration"])
        {
            Environment.ExitCode = 2;
            if (Environment.ProcessPath is not string executable || !OfficialUpdates.IsAutomaticInstallPath(executable)) return true;
            try
            {
                UserAssociation(executable).Remove();
                WindowsMediaDefaults.NotifyRegistrationChanged();
                Environment.ExitCode = 0;
            }
            catch (Exception error) when (IsRegistryFailure(error))
            { Environment.ExitCode = 1; }
            return true;
        }
        if (args.Length == 0 || args[0] is not ("--open-media" or "--view-media" or "--media-library")) return false;
        bool workspace = args[0] == "--media-library";
        bool explicitViewer = args[0] == "--view-media";
        Environment.ExitCode = 2;
        bool isolated = args[^1] == "--isolated-diagnostics";
        int length = isolated ? args.Length - 1 : args.Length;
        if (length > 2 || !workspace && length != 2) return true;
        string? path = length == 2 ? args[1] : null;
        if (path != null && (!LocalMiniPlayerWindow.IsLocalFile(path) ||
            (workspace || explicitViewer ? !MediaLibraryCatalog.IsVideo(path) && !LocalAudioQueue.IsAudio(path) &&
                                            !(explicitViewer && LocalPhotoViewerWindow.IsSupportedImage(path)) :
                !SupportedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)))) return true;
        try
        {
            var settings = isolated ? new Settings() : Store.LoadSettingsReadOnly();
            if (!workspace && !explicitViewer && path != null && !isolated && !settings.LocalMediaRegistrationEnabled && Environment.ProcessPath is string executable &&
                OfficialUpdates.IsAutomaticInstallPath(executable))
            {
                Environment.ExitCode = ForwardDisabledMedia(path, executable) ? 0 : 1;
                return true;
            }
            using var mark = isolated || Environment.ProcessPath is not string owner ? null : HoldWindow(owner);
            settings.Normalize(); Localization.Configure(settings); Accessibility.Configure(settings);
            var application = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            application.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/MayBi;component/Theme.xaml", UriKind.Relative) });
            SettingsChoiceMenu.Install(application.Resources);
            UI.ResourceBrush("Accent", ThemePalette.AccentBrush(ThemeSurface.Island, settings));
            UI.ResourceBrush("MenuAccent", Accessibility.HighContrast ? SystemColors.HighlightBrush : ThemePalette.AccentBrush(ThemeSurface.Menus, settings));
            // These media windows use their own dark surfaces; respect saved control colors
            // without depending on App.Current (this role deliberately has a plain Application).
            UI.ResourceBrush("ControlFill", UI.Brush(settings.ControlFill));
            UI.ResourceBrush("ControlBorder", UI.Brush(settings.ControlBorder));
            UI.ResourceBrush("ControlText", UI.ContrastText(settings.ControlFill));
            Motion.Configure(settings);
            string dataDirectory = isolated ? Path.Combine(Path.GetTempPath(), "MayBi-media-" + Guid.NewGuid().ToString("N")) : MediaDataDirectory();
            Window window = workspace ? new MediaWorkspaceWindow(settings, dataDirectory, path) :
                LocalPhotoViewerWindow.IsSupportedImage(path!)
                    ? new LocalPhotoViewerWindow(path!, settings) : new LocalMiniPlayerWindow(path!, settings);
            Environment.ExitCode = application.Run(window);
        }
        catch (Exception error)
        {
            Environment.ExitCode = 1;
            // This role has no App instance; write to the default profile's errors.log unless diagnostics are isolated.
            if (!isolated) { try { new Store().Log(error); } catch { } }
        }
        return true;
    }

    private static bool ForwardDisabledMedia(string path, string executable)
    {
        string? forwarding = Environment.GetEnvironmentVariable(ForwardingFile);
        if (string.Equals(forwarding, path, StringComparison.OrdinalIgnoreCase)) return false;

        // A user may have changed their Windows default after MayBi registered.
        // Prefer that current choice, then the previous handler saved for this extension.
        Environment.SetEnvironmentVariable(ForwardingFile, path);
        try
        {
            try
            {
                using var defaults = WindowsMediaDefaults.TryOpen();
                string extension = Path.GetExtension(path);
                string? current = defaults?.Read(extension);
                if (WindowsMediaDefaults.TryLaunch(path, current)) return true;
                string? previous = UserAssociation(executable).PreviousDefault(extension);
                if (!string.Equals(previous, current, StringComparison.OrdinalIgnoreCase) &&
                    WindowsMediaDefaults.TryLaunch(path, previous)) return true;
            }
            catch (Exception error) when (IsRegistryFailure(error)) { }
            return WindowsMediaDefaults.ShowOpenWith(path);
        }
        finally { Environment.SetEnvironmentVariable(ForwardingFile, forwarding); }
    }
}
