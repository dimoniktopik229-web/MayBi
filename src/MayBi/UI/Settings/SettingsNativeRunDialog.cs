using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static readonly (string Key, string Label)[] RunDialogLayoutChoices =
    [
        ("classic", "Classic"),
        ("pill", "Pill"),
        ("fluent", "Fluent")
    ];

    private static readonly (string Key, string Label)[] RunDialogThemeChoices =
    [
        ("windows_blur", "Windows 11 Blur"),
        ("liquid_glass", "Liquid Glass"),
        ("mica_alt", "Windows 11 Mica"),
        ("fluent_solid", "Fluent Solid"),
        ("classic_win11", "Classic Win11"),
        ("midnight_oled", "Midnight OLED"),
        ("nord_frost", "Nord Frost"),
        ("catppuccin_mocha", "Catppuccin Mocha"),
        ("dracula_velvet", "Dracula Velvet"),
        ("rose_pine", "Rosé Pine"),
        ("emerald_slate", "Emerald Slate"),
        ("warm_paper", "Warm Paper"),
        ("custom", "Custom")
    ];

    private static readonly (string Key, string Label)[] RunDialogWidthChoices =
    [
        ("default", "Layout default"),
        ("narrow", "Narrow window"),
        ("wide", "Wide window")
    ];

    private void AddNativeRunDialogControls(string id, Dictionary<string, Control> controls,
        Dictionary<string, FrameworkElement> supplements)
    {
        bool available = app.NativeRunDialogAvailable;
        var enable = GeneralSwitch(Draft.NativeRunDialogEnabled, value =>
        {
            Draft.NativeRunDialogEnabled = value;
            app.UpdateNativeRunDialogPreview(Draft);
        });
        enable.IsEnabled = available || Draft.NativeRunDialogEnabled;
        if (!available)
            enable.Unchecked += (_, _) => enable.IsEnabled = false;
        controls[id] = enable;

        var customOptions = CreateNativeRunDialogCustomOptions();
        var options = new GeneralPreviewGrid(3, 142) { MaxWidth = 650 };
        var layout = IllustratedChoice(RunDialogLayoutChoices, Draft.NativeRunDialogLayout, value =>
        {
            Draft.NativeRunDialogLayout = value;
            app.UpdateNativeRunDialogPreview(Draft);
        });
        AddNativeRunDialogField(options, "Run dialog layout", "native-run-dialog-layout", layout);
        var theme = IllustratedChoice(RunDialogThemeChoices, Draft.NativeRunDialogTheme, value =>
        {
            Draft.NativeRunDialogTheme = value;
            customOptions.Visibility = value == "custom" ? Visibility.Visible : Visibility.Collapsed;
            app.UpdateNativeRunDialogPreview(Draft);
        });
        AddNativeRunDialogField(options, "Run dialog theme", "native-run-dialog-theme", theme);
        var width = IllustratedChoice(RunDialogWidthChoices, Draft.NativeRunDialogWidth, value =>
        {
            Draft.NativeRunDialogWidth = value;
            app.UpdateNativeRunDialogPreview(Draft);
        });
        AddNativeRunDialogField(options, "Run dialog width", "native-run-dialog-width", width);

        var preview = GeneralAction("Open live preview of Windows Run", "Open live preview",
            () => app.PreviewNativeRunDialog(Draft));
        AutomationProperties.SetAutomationId(preview, "native-run-dialog-preview");
        var note = UI.Caption(available
            ? "Preview opens the Windows Run dialog with your draft. Use Apply to save the changes for Win+R."
            : "Run dialog styling is unavailable in this installation.", 11, SettingsTheme.Quiet);
        note.Margin = new Thickness(0, 6, 0, 0);
        options.IsEnabled = customOptions.IsEnabled = preview.IsEnabled = available;
        supplements[id] = new StackPanel { Children = { options, customOptions, preview, note } };
    }

    private FrameworkElement CreateNativeRunDialogCustomOptions()
    {
        var options = new GeneralPreviewGrid(2, 175)
        {
            MaxWidth = 650,
            Visibility = Draft.NativeRunDialogTheme == "custom" ? Visibility.Visible : Visibility.Collapsed
        };
        var background = NativeRunDialogDraftInput("Run dialog background color",
            "Enter #RRGGBB, or leave empty to use the theme color.", 7,
            () => Draft.NativeRunDialogCustomBackground, value =>
            {
                if (value.Length != 0 && !Settings.ValidColor(value)) return false;
                Draft.NativeRunDialogCustomBackground = value.ToUpperInvariant();
                return true;
            });
        AddNativeRunDialogField(options, "Run dialog background color", "native-run-dialog-background", background);

        var radius = NativeRunDialogDraftInput("Corner radius", "Enter 0 to 28, or -1 to use the theme radius.", 2,
            () => Draft.NativeRunDialogCustomCornerRadius.ToString(CultureInfo.InvariantCulture), value =>
            {
                if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedRadius) ||
                    parsedRadius is < -1 or > 28)
                    return false;
                Draft.NativeRunDialogCustomCornerRadius = parsedRadius;
                return true;
            });
        AddNativeRunDialogField(options, "Corner radius", "native-run-dialog-corner-radius", radius);
        return options;
    }

    private TextBox NativeRunDialogDraftInput(string title, string hint, int maxLength,
        Func<string> draftValue, Func<string, bool> stage)
    {
        var input = UI.Input(title, draftValue(), hint);
        input.MaxLength = maxLength;
        input.Margin = new Thickness(0);
        AutomationProperties.SetHelpText(input, Localization.Text(hint));
        input.TextChanged += (_, _) =>
        {
            string previousValue = draftValue();
            if (!stage(input.Text.Trim()))
            {
                input.BorderBrush = Accessibility.HighContrast ? SystemColors.HighlightBrush : UI.Brush("#F08C85");
                return;
            }
            input.ClearValue(Control.BorderBrushProperty);
            if (draftValue() == previousValue) return;
            app.UpdateNativeRunDialogPreview(Draft);
            Save();
        };
        input.LostKeyboardFocus += (_, _) => input.Text = draftValue();
        return input;
    }

    private static void AddNativeRunDialogField(Panel parent, string label, string id, Control editor)
    {
        UI.LocalizedName(editor, label);
        AutomationProperties.SetAutomationId(editor, id);
        var caption = UI.Caption(label, 11, SettingsTheme.Bone);
        caption.Margin = new Thickness(0, 0, 0, 4);
        parent.Children.Add(new StackPanel
        {
            Margin = new Thickness(0, 0, 8, 8),
            Children = { caption, editor }
        });
    }
}
