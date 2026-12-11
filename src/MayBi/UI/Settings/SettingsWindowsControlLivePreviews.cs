using System;
using System.Windows;
using System.Windows.Automation;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static FrameworkElement StartControlLivePreview(Settings live, bool useMayBi, App? app)
    {
        string title = useMayBi ? "MayBi Start" : "Windows Start";
        var body = WindowsSpecimenBody("home", title);
        var surface = WindowsSpecimen(body);
        if (useMayBi && !live.StartMenuEnabled)
        {
            body.Children.Add(GeneralCaption("Enable MayBi Start and apply the change to open it here.", 11, SettingsTheme.Quiet));
            return surface;
        }
        if (app is not { } activeApp || (!useMayBi && activeApp.DiagnosticMode))
        {
            body.Children.Add(GeneralCaption("Unavailable", 11, SettingsTheme.Quiet));
            return surface;
        }

        var status = GeneralCaption("", 11, SettingsTheme.Quiet);
        status.Margin = new(0, 5, 0, 0);
        status.Visibility = Visibility.Collapsed;
        bool requestingWindowsStart = false;
        var trigger = GeneralAction(title, "Open preview", Open);
        AutomationProperties.SetAutomationId(trigger, useMayBi ? "start-preview-maybi" : "start-preview-windows");
        body.Children.Add(trigger);
        body.Children.Add(status);
        return surface;

        async void Open()
        {
            if (requestingWindowsStart) return;
            status.Visibility = Visibility.Collapsed;
            if (useMayBi)
            {
                // OpenStartMenu would enable and save Start if it was disabled.
                if (!activeApp.Settings.StartMenuEnabled)
                {
                    ShowStatus("Enable MayBi Start and apply the change to open it here.");
                    return;
                }
                activeApp.OpenStartMenu();
                if (activeApp.StartMenu?.IsOpen != true) ShowStatus("Unavailable");
                return;
            }

            requestingWindowsStart = true;
            try
            {
                if (!await WindowsStartShell.Show()) ShowStatus("Could not open Windows Start.");
            }
            catch (Exception error)
            {
                activeApp.Store.Log(error);
                ShowStatus("Could not open Windows Start.");
            }
            finally
            {
                requestingWindowsStart = false;
            }
        }

        void ShowStatus(string message)
        {
            if (!surface.IsLoaded) return;
            status.Visibility = Visibility.Visible;
            Accessibility.Announce(status, Localization.Text(message));
        }
    }

    private static FrameworkElement VolumeControlLivePreview(Settings draft, bool useMayBi)
    {
        string title = useMayBi ? "MayBi volume feedback" : "Windows volume flyout";
        var body = WindowsSpecimenBody("volume", title);
        var surface = WindowsSpecimen(body);
        if (!useMayBi)
        {
            body.Children.Add(GeneralCaption("Windows shows its indicator when it handles a volume key.", 11, SettingsTheme.Quiet));
            return surface;
        }

        const double sampleVolume = .62;
        var sample = GeneralCaption("Sample volume", 11, SettingsTheme.Quiet);
        sample.Text += " · " + Localization.Format("{0:0}%", sampleVolume * 100);
        sample.Margin = new(0, 5, 0, 0);
        VolumeIndicatorDisplays? indicators = null;
        var trigger = GeneralAction(title, "Open preview", () =>
        {
            indicators ??= new VolumeIndicatorDisplays();
            indicators.Show(draft, sampleVolume, false, null, VolumeIndicatorPalette.For(draft));
        });
        AutomationProperties.SetAutomationId(trigger, "volume-preview-maybi");
        body.Children.Add(trigger);
        body.Children.Add(sample);
        surface.Unloaded += (_, _) =>
        {
            indicators?.Dispose();
            indicators = null;
        };
        return surface;
    }
}
