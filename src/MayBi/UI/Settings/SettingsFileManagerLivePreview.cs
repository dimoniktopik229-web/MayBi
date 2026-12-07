using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static string? fileManagerPreviewDirectory;

    private static FrameworkElement FileManagerLivePreview(string id, Settings live, Settings draft, App? runtime)
    {
        var choices = new GeneralPreviewGrid(3, 155);
        var status = GeneralCaption("", 11, SettingsTheme.Quiet);
        Accessibility.Live(status);
        string effectiveProvider = live.ExplorerReplacementEnabled ? live.FileManagerProvider : "Explorer";
        string afterApply = id != "explorerReplacementRestore" && draft.ExplorerReplacementEnabled
            ? draft.FileManagerProvider : "Explorer";

        foreach (var (provider, title) in new[]
        {
            ("MayFiles", "MayFiles"), ("Files", "Files app"), ("Explorer", "Windows File Explorer")
        })
        {
            bool available = ExplorerLaunch.IsProviderAvailable(provider);
            bool current = effectiveProvider == provider;
            bool selected = afterApply == provider;
            string selection = (current, selected) switch
            {
                (true, true) => "Current and after Apply",
                (true, false) => "Current",
                (false, true) => "After Apply",
                _ => "Available"
            };
            var launch = GeneralAction(title, "Open live preview", () => OpenPreview(provider, title));
            launch.IsEnabled = available;
            AutomationProperties.SetAutomationId(launch, "file-manager-live-preview:" + provider);
            var card = WindowsSpecimen(new StackPanel
            {
                Children =
                {
                    WindowsLine("folder", title, 12, true),
                    GeneralCaption(available ? selection : "Not installed", 11, SettingsTheme.Quiet),
                    launch
                }
            });
            card.Margin = new Thickness(0, 0, 7, 7);
            choices.Children.Add(card);
        }

        var surface = new GeneralPreviewSurface
        {
            Child = new StackPanel
            {
                Children = { choices, GeneralCaption("Each preview opens the same sample folder.", 11, SettingsTheme.Quiet), status }
            }
        };
        AutomationProperties.SetName(surface, Localization.Text("File manager"));
        AutomationProperties.SetAutomationId(surface, "general-scene:" + id);
        return surface;

        void OpenPreview(string provider, string title)
        {
            status.Text = "";
            try
            {
                if (ExplorerLaunch.TryStartExactProvider(provider, GetFileManagerPreviewDirectory())) return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                runtime?.Store.Log(error);
            }

            Accessibility.Announce(status, Localization.Format("Could not open the {0} preview.", Localization.Text(title)));
        }
    }

    private static string GetFileManagerPreviewDirectory()
    {
        if (Directory.Exists(fileManagerPreviewDirectory)) return fileManagerPreviewDirectory!;

        string path = Directory.CreateTempSubdirectory("MayBi-preview-").FullName;
        Directory.CreateDirectory(Path.Combine(path, Localization.Text("Documents")));
        Directory.CreateDirectory(Path.Combine(path, Localization.Text("Pictures")));
        Directory.CreateDirectory(Path.Combine(path, Localization.Text("Archive")));
        File.WriteAllText(Path.Combine(path, Localization.Text("Sample data") + ".txt"), Localization.Text("Sample data"));
        fileManagerPreviewDirectory = path;
        return path;
    }
}
