using System;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private const string SettingsStylerId = "windows-11-settings-styler";
    private const string SettingsStylerDefaultReference = "Translucent_Seamless";
    private static readonly (string Id, WindhawkCatalogEntry Reference)[] SettingsStylerReferences =
        LoadSettingsStylerReferences();
    private string settingsStylerReference = SettingsStylerDefaultReference;

    private FrameworkElement NativeSettingsStylerAuthorPreview()
    {
        var original = WindhawkCatalog.Find(SettingsStylerId)!;
        if (SettingsStylerReferences.Length == 0)
            return WindhawkAuthorPreview.Create(original, app.DiagnosticMode);

        var preview = new ContentControl();
        var choice = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 4, 0, 8),
            SelectedValuePath = nameof(ComboBoxItem.Tag)
        };
        AutomationProperties.SetAutomationId(choice, "windows-settings-styler-author-theme");
        var label = GeneralCaption("Theme", 11);
        AutomationProperties.SetLabeledBy(choice, label);
        foreach (var (id, reference) in SettingsStylerReferences)
            choice.Items.Add(new ComboBoxItem { Tag = id, Content = reference.Title });

        choice.SelectionChanged += (_, _) =>
        {
            if (choice.SelectedValue is not string selected)
                return;

            settingsStylerReference = selected;
            var reference = SettingsStylerReferences.First(theme => theme.Id == selected).Reference;
            preview.Content = WindhawkAuthorPreview.Create(reference, app.DiagnosticMode);
        };
        choice.SelectedValue = settingsStylerReference;

        var current = LiveWindowsAction("settings", "Windows Settings",
            "Open the actual Windows Settings to compare with the author’s example.",
            "windows-settings-native-preview", "Open Windows settings", !app.DiagnosticMode, () =>
            {
                using var process = Process.Start(new ProcessStartInfo("ms-settings:") { UseShellExecute = true });
            });
        return new StackPanel { Children = { current, label, choice, preview } };
    }

    private static (string Id, WindhawkCatalogEntry Reference)[] LoadSettingsStylerReferences()
    {
        using var stream = typeof(SettingsWindow).Assembly.GetManifestResourceStream(
            "MayBi.NativeSettingsStyler.AuthorPresets");
        if (stream == null)
            return [];

        using var document = JsonDocument.Parse(stream);
        var root = document.RootElement;
        string commit = root.GetProperty("guideCommit").GetString()!;
        const string repository = "ramensoftware/windows-11-settings-styling-guide";
        var original = WindhawkCatalog.Find(SettingsStylerId)!;
        return root.GetProperty("themes").EnumerateArray().Select(theme =>
        {
            string directory = Uri.EscapeDataString(theme.GetProperty("directory").GetString()!);
            string screenshot = Uri.EscapeDataString(theme.GetProperty("preview").GetString()!);
            var reference = original with
            {
                Title = theme.GetProperty("title").GetString()!,
                Author = theme.GetProperty("author").GetString()!,
                PageUrl = $"https://github.com/{repository}/blob/{commit}/Themes/{directory}/README.md",
                PreviewUrl = $"https://raw.githubusercontent.com/{repository}/{commit}/Themes/{directory}/{screenshot}"
            };
            return (theme.GetProperty("id").GetString()!, reference);
        }).ToArray();
    }
}
