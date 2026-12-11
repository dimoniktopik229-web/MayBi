using System;
using System.Collections.Generic;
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
    // Keeps the theme picker and the author gallery on the same draft choice.
    private Action<string>? settingsStylerThemeChosen;

    private void AddNativeSettingsStylerControls(string id, Dictionary<string, Control> controls,
        Dictionary<string, FrameworkElement> supplements)
    {
        bool available = app.NativeSettingsStylerAvailable;
        var enable = GeneralSwitch(Draft.SettingsStylerEnabled, value => Draft.SettingsStylerEnabled = value);
        enable.IsEnabled = available || Draft.SettingsStylerEnabled;
        if (!available)
            enable.Unchecked += (_, _) => enable.IsEnabled = false;
        controls[id] = enable;

        settingsStylerReference = NativeSettingsStylerThemes.IdOf(Draft.SettingsStylerTheme);
        var options = new GeneralPreviewGrid(1, 220) { MaxWidth = 320, HorizontalAlignment = HorizontalAlignment.Left };
        var picker = IllustratedChoice<string>(
            NativeSettingsStylerThemes.All.Select(theme => (Key: theme.Id, Label: theme.Title)),
            settingsStylerReference, StageSettingsStylerTheme);
        Action<string> follow = chosen =>
        {
            if (!Equals(picker.SelectedValue, chosen))
                picker.SelectedValue = chosen;
        };
        picker.Loaded += (_, _) =>
        {
            settingsStylerThemeChosen -= follow;
            settingsStylerThemeChosen += follow;
        };
        picker.Unloaded += (_, _) => settingsStylerThemeChosen -= follow;
        AddNativeRunDialogField(options, "Windows Settings theme", "windows-settings-styler-theme", picker);
        options.IsEnabled = available;

        var note = UI.Caption(available
            ? "While MayBi runs, the selected theme is applied to Windows Settings within a few seconds of opening it. Turning this off or quitting MayBi restores the standard appearance. Use Apply to save the changes."
            : "Windows Settings styling is unavailable in this installation.", 11, SettingsTheme.Quiet);
        note.Margin = new Thickness(0, 6, 0, 0);
        var caution = UI.Caption(
            "Experimental: themes were made for the author’s Windows build, so some pages may look different. Nothing is downloaded or sent.",
            11, SettingsTheme.Quiet);
        caution.Margin = new Thickness(0, 4, 0, 0);
        supplements[id] = new StackPanel { Children = { options, note, caution } };
    }

    private void StageSettingsStylerTheme(string id)
    {
        string title = NativeSettingsStylerThemes.Normalize(
            NativeSettingsStylerThemes.All.FirstOrDefault(theme => theme.Id == id).Title);
        settingsStylerReference = id;
        if (Draft.SettingsStylerTheme == title)
            return;
        Draft.SettingsStylerTheme = title;
        settingsStylerThemeChosen?.Invoke(id);
    }

    private FrameworkElement NativeSettingsStylerAuthorPreview()
    {
        var original = WindhawkCatalog.Find(SettingsStylerId)!;
        settingsStylerReference = NativeSettingsStylerThemes.IdOf(Draft.SettingsStylerTheme);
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

            var reference = SettingsStylerReferences.First(theme => theme.Id == selected).Reference;
            preview.Content = WindhawkAuthorPreview.Create(reference, app.DiagnosticMode);
            // Choosing a theme in the gallery also stages it for Apply; the initial selection matches the draft.
            if (selected != NativeSettingsStylerThemes.IdOf(Draft.SettingsStylerTheme))
            {
                StageSettingsStylerTheme(selected);
                Save();
            }
        };
        Action<string> follow = chosen =>
        {
            if (!Equals(choice.SelectedValue, chosen))
                choice.SelectedValue = chosen;
        };
        choice.Loaded += (_, _) =>
        {
            settingsStylerThemeChosen -= follow;
            settingsStylerThemeChosen += follow;
        };
        choice.Unloaded += (_, _) => settingsStylerThemeChosen -= follow;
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
