using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using Microsoft.Win32;

namespace MayBi;

// Registers a candidate only. Windows owns the user's choice of default application.
internal static class LocalMediaRegistration
{
    internal const string ApplicationName = "MayBi Media";
    internal const string ProgId = "MayBi.Media";
    internal const string CapabilitiesPath = @"Software\MayBi\Media\Capabilities";
    internal static readonly string[] SupportedExtensions = [".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".mp3", ".wav", ".wma", ".m4a", ".aac", ".mp4", ".m4v", ".wmv", ".avi", ".mov"];
    internal static string DefaultsUri => "ms-settings:defaultapps?registeredAppUser=" + Uri.EscapeDataString(ApplicationName);
    private static bool DiagnosticInvocation => Environment.GetCommandLineArgs().Any(a => a.Contains("diagnostic", StringComparison.OrdinalIgnoreCase) || a == "--self-test");
    private static bool? applied;
    internal static void Sync(bool enabled, bool diagnosticMode)
    {
        if (diagnosticMode || DiagnosticInvocation || Environment.ProcessPath is not string executable ||
            !OfficialUpdates.IsAutomaticInstallPath(executable)) return;
        if(applied==enabled)return;
        if (!enabled) { Unregister(); applied=false; return; }
        using (var capabilities = Registry.CurrentUser.CreateSubKey(CapabilitiesPath))
        {
            capabilities.SetValue("ApplicationName", ApplicationName);
            capabilities.SetValue("ApplicationDescription", "MayBi local photos, audio and video");
            capabilities.SetValue("ApplicationIcon", "\"" + executable + "\",0");
            using var associations = capabilities.CreateSubKey("FileAssociations");
            foreach (string extension in SupportedExtensions) associations.SetValue(extension, ProgId);
        }
        using (var type = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + ProgId))
        {
            type.SetValue("", ApplicationName);
            using (var icon = type.CreateSubKey("DefaultIcon")) icon.SetValue("", "\"" + executable + "\",0");
            using var command = type.CreateSubKey(@"shell\open\command");
            command.SetValue("", "\"" + executable + "\" --open-media \"%1\"");
        }
        using var registered = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications");
        registered.SetValue(ApplicationName, CapabilitiesPath);
        applied=true;
    }
    private static void Unregister()
    {
        using var registered = Registry.CurrentUser.OpenSubKey(@"Software\RegisteredApplications", true);
        if (string.Equals(registered?.GetValue(ApplicationName) as string, CapabilitiesPath, StringComparison.OrdinalIgnoreCase)) registered!.DeleteValue(ApplicationName, false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\MayBi\Media", false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\" + ProgId, false);
    }
    internal static void OpenDefaults()
    {
        if (DiagnosticInvocation) return;
        Process.Start(new ProcessStartInfo(DefaultsUri) { UseShellExecute = true });
    }
    internal static bool TryHandle(string[] args)
    {
        if (args.Length == 0 || args[0] != "--open-media") return false;
        Environment.ExitCode = 2;
        bool isolated = args.Length == 3 && args[2] == "--isolated-diagnostics";
        if ((!isolated && args.Length != 2) || !LocalMiniPlayerWindow.IsLocalFile(args[1]) ||
            !SupportedExtensions.Contains(Path.GetExtension(args[1]), StringComparer.OrdinalIgnoreCase)) return true;
        try
        {
            var settings = isolated ? new Settings() : Store.LoadSettingsReadOnly();
            settings.Normalize(); Localization.Configure(settings); Accessibility.Configure(settings);
            var application = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            application.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/MayBi;component/Theme.xaml", UriKind.Relative) });
            UI.ResourceBrush("Accent", UI.Brush(settings.Accent));
            // These media windows use their own dark surfaces; respect saved control colors
            // without depending on App.Current (this role deliberately has a plain Application).
            UI.ResourceBrush("ControlFill", UI.Brush(settings.ControlFill));
            UI.ResourceBrush("ControlBorder", UI.Brush(settings.ControlBorder));
            UI.ResourceBrush("ControlText", UI.ContrastText(settings.ControlFill));
            Motion.Configure(settings);
            Window window = LocalPhotoViewerWindow.IsSupportedImage(args[1])
                ? new LocalPhotoViewerWindow(args[1], settings) : new LocalMiniPlayerWindow(args[1], settings);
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
}
