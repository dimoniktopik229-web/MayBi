using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void AddNativeFileOperationControls(string id, Dictionary<string, Control> controls,
        Dictionary<string, FrameworkElement> supplements)
    {
        var previewSession = fileOperationLiveSession;
        var updateTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(80) };
        bool available = FileOperationPreviewSession.IsAvailable;
        var previewOptions = new Dictionary<string, string>(StringComparer.Ordinal);
        var status = UI.Caption("", 11, SettingsTheme.Quiet);
        Accessibility.Live(status);
        var preview = GeneralAction("File Operation Styler live preview", "Open live preview", () =>
        {
            try { previewSession.Show(app.Store.DirectoryPath, previewOptions); }
            catch (Exception error) { PreviewError(error); }
        });
        AutomationProperties.SetAutomationId(preview, "file-operation-preview");
        preview.IsEnabled = available;
        controls[id] = preview;

        var mainOptions = Grid();
        var customization = new StackPanel();
        var customOptions = Grid();
        var glassOptions = Grid();
        var blurOptions = Grid();
        var footerOptions = Grid();
        var footerColorOptions = Grid();
        var borderOptions = Grid();
        var segmentedOptions = Grid();
        var rotationOptions = Grid();
        var panel = new StackPanel
        {
            Children =
            {
                UI.Caption(available
                    ? "Preview uses a sample transfer. Windows File Explorer keeps its standard dialog."
                    : "File Operation Styler preview is unavailable in this installation.", 11, SettingsTheme.Quiet),
                status,
                mainOptions,
                customization
            }
        };
        mainOptions.IsEnabled = customization.IsEnabled = available;
        panel.Unloaded += (_, _) =>
        {
            updateTimer.Stop();
            previewSession.Dispose();
        };
        updateTimer.Tick += (_, _) =>
        {
            updateTimer.Stop();
            try { previewSession.Update(previewOptions); }
            catch (Exception error) { PreviewError(error); }
        };

        var mayFiles = GeneralSwitch(Draft.MayFilesOperationStyleEnabled,
            value => Draft.MayFilesOperationStyleEnabled = value);
        AddNativeRunDialogField(panel, "MayFiles operation appearance", "mayfiles-operation-style", mayFiles);
        supplements[id] = panel;

        AddSwitch(mainOptions, "Show current-file progress bar", "showCurrentFileProgressBar", true);
        AddSwitch(mainOptions, "Hide small pause and cancel buttons", "hideSmallControlButtons", false);
        AddSwitch(mainOptions, "Hide title-bar percentage", "hideTitleBarPercentage", false);
        AddSwitch(mainOptions, "Enable appearance customization", "customization.enabled", false);

        customization.Children.Add(customOptions);
        customization.Children.Add(glassOptions);
        customization.Children.Add(blurOptions);
        customization.Children.Add(footerOptions);
        customization.Children.Add(footerColorOptions);
        customization.Children.Add(borderOptions);
        customization.Children.Add(segmentedOptions);
        customization.Children.Add(rotationOptions);

        const string theme = "customization.preset";
        const string effect = "customization.glassEffect";
        const string footer = "customization.footerStyle";
        const string footerPreset = "customization.footerColorPreset";
        const string border = "customization.style.innerCircleBorder.style";
        (string, string)[] colors =
        [
            ("blueDark", "Blue Dark"), ("graphite", "Graphite"), ("midnight", "Midnight"),
            ("warmDark", "Warm Dark"), ("light", "Light"), ("system", "Windows / System")
        ];

        AddChoice(customOptions, "File operation theme", theme, "blueDark", [..colors, ("glass", "Frosted Glass")]);
        AddChoice(glassOptions, "Frosted Glass style", effect, "acrylic", [("acrylic", "Windows Acrylic"), ("blur", "Custom Blur")]);
        AddColor(blurOptions, "Blur tint", "customization.glassTint", "#000000");
        AddNumber(blurOptions, "Glass opacity", "customization.glassTintStrength", 0, 0, 100, "%");
        AddChoice(glassOptions, "Footer appearance", footer, "glass", [("glass", "Frosted Glass"), ("solid", "Solid")]);
        AddChoice(footerOptions, "Solid footer color preset", footerPreset, "theme", [("theme", "Theme default"), ..colors, ("custom", "Custom")]);
        AddColor(footerColorOptions, "Solid footer custom color", "customization.footerColor");

        AddColor(customOptions, "Background", "customization.colors.backgroundOverride");
        AddColor(customOptions, "Accent", "customization.colors.accentOverride");
        AddColor(customOptions, "Main text", "customization.colors.primaryTextOverride");
        AddColor(customOptions, "Secondary text", "customization.colors.secondaryTextOverride");
        AddColor(customOptions, "Track / inactive", "customization.colors.inactiveOverride");
        AddNumber(customOptions, "Circle thickness", "customization.style.circleThickness", 7, 1, 30);
        AddNumber(customOptions, "Progress bar thickness", "customization.style.progressThickness", 8, 2, 20);
        AddChoice(customOptions, "Inner circle border style", border, "off",
            [("off", "Off"), ("solid", "Solid"), ("dashed", "Dashed"), ("animatedDashed", "Animated dashed")]);
        AddNumber(borderOptions, "Inner circle spacing", "customization.style.innerCircleBorder.spacing", 6, 1, 15);
        AddNumber(borderOptions, "Inner circle thickness", "customization.style.innerCircleBorder.thickness", 2, 1, 5);
        AddNumber(borderOptions, "Inner circle opacity", "customization.style.innerCircleBorder.opacity", 70, 10, 100, "%");
        AddNumber(segmentedOptions, "Number of segments", "customization.style.innerCircleBorder.segments", 5, 1, 8);
        AddNumber(segmentedOptions, "Gap between segments", "customization.style.innerCircleBorder.gap", 14, 0, 30);
        AddNumber(rotationOptions, "Rotation period", "customization.style.innerCircleBorder.rotationPeriod", 12, 2, 30, "s");

        AddChoice(customOptions, "File operation font", "customization.text.fontPreset", "default",
            [("default", "Windows default"), ("segoeUI", "Segoe UI"), ("segoeUIVariable", "Segoe UI Variable"),
             ("arial", "Arial"), ("calibri", "Calibri"), ("tahoma", "Tahoma"), ("verdana", "Verdana"),
             ("trebuchetMS", "Trebuchet MS"), ("georgia", "Georgia"), ("timesNewRoman", "Times New Roman"),
             ("consolas", "Consolas")]);
        AddText(customOptions, "Custom font", "customization.text.customFont", "",
            "Enter an installed font name, or leave empty.", 70, _ => true);
        AddNumber(customOptions, "Details text size", "customization.text.bodySize", 11, 8, 24);
        AddNumber(customOptions, "Summary text size", "customization.text.summarySize", 23, 14, 48);
        AddNumber(customOptions, "Circle percentage size", "customization.text.percentSize", 26, 14, 56);
        SetVisibility();

        static GeneralPreviewGrid Grid() => new(3, 145) { MaxWidth = 650 };

        void PreviewError(Exception error)
        {
            previewSession.Dispose();
            app.Store.Log(error);
            Accessibility.Announce(status, Localization.Text("Could not open the File Operation Styler preview."));
        }

        string Read(string key, string defaultValue, Func<string, bool> valid)
        {
            string value = Draft.FileOperationPreviewOptions?.TryGetValue(key, out string? stored) == true &&
                stored != null && valid(stored) ? stored : defaultValue;
            previewOptions[key] = value;
            return value;
        }

        void Stage(string key, string value)
        {
            if (previewOptions[key] == value) return;
            previewOptions[key] = value;
            Draft.FileOperationPreviewOptions ??= new(StringComparer.Ordinal);
            Draft.FileOperationPreviewOptions[key] = value;
            SetVisibility();
            updateTimer.Stop();
            updateTimer.Start();
        }

        void SetVisibility()
        {
            customization.Visibility = VisibilityFor(previewOptions["customization.enabled"] == "1");
            bool isGlass = previewOptions[theme] == "glass";
            bool solidFooter = isGlass && previewOptions[footer] == "solid";
            glassOptions.Visibility = VisibilityFor(isGlass);
            blurOptions.Visibility = VisibilityFor(isGlass && previewOptions[effect] == "blur");
            footerOptions.Visibility = VisibilityFor(solidFooter);
            footerColorOptions.Visibility = VisibilityFor(solidFooter && previewOptions[footerPreset] == "custom");
            string borderStyle = previewOptions[border];
            borderOptions.Visibility = VisibilityFor(borderStyle != "off");
            segmentedOptions.Visibility = VisibilityFor(borderStyle is "dashed" or "animatedDashed");
            rotationOptions.Visibility = VisibilityFor(borderStyle == "animatedDashed");
        }

        static Visibility VisibilityFor(bool show) => show ? Visibility.Visible : Visibility.Collapsed;

        void AddChoice(Panel parent, string caption, string key, string defaultValue, (string Key, string Label)[] choices)
        {
            string selected = Read(key, defaultValue, value => Array.Exists(choices, choice => choice.Key == value));
            var editor = IllustratedChoice(choices, selected, value => Stage(key, value));
            AddNativeRunDialogField(parent, caption, "file-operation-" + key, editor);
        }

        void AddSwitch(Panel parent, string caption, string key, bool defaultValue)
        {
            bool selected = Read(key, defaultValue ? "1" : "0", value => value is "0" or "1") == "1";
            var editor = GeneralSwitch(selected, value => Stage(key, value ? "1" : "0"));
            AddNativeRunDialogField(parent, caption, "file-operation-" + key, editor);
        }

        void AddColor(Panel parent, string caption, string key, string defaultValue = "") =>
            AddText(parent, caption, key, defaultValue, "Enter #RRGGBB, or leave empty to use the theme color.", 7,
                value => (defaultValue.Length == 0 && value.Length == 0) || Settings.ValidColor(value));

        void AddNumber(Panel parent, string caption, string key, int defaultValue, int minimum, int maximum, string unit = "")
        {
            string number = Read(key, defaultValue.ToString(CultureInfo.InvariantCulture), value =>
                int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n >= minimum && n <= maximum);
            var editor = IllustratedSlider(int.Parse(number, CultureInfo.InvariantCulture), minimum, maximum, unit,
                value => Stage(key, value.ToString("0", CultureInfo.InvariantCulture)), adaptive: true);
            UI.LocalizedName(editor, caption);
            AutomationProperties.SetAutomationId(editor, "file-operation-" + key);
            var label = UI.Caption(caption, 11, SettingsTheme.Bone);
            label.Margin = new Thickness(0, 0, 0, 4);
            parent.Children.Add(new StackPanel { Margin = new Thickness(0, 0, 8, 8), Children = { label, editor } });
        }

        void AddText(Panel parent, string caption, string key, string defaultValue,
            string hint, int maxLength, Func<string, bool> valid)
        {
            bool Check(string value) => value.Length <= maxLength && value.IndexOfAny(['\t', '\r', '\n', '\0']) < 0 && valid(value);
            var editor = UI.Input(caption, Read(key, defaultValue, Check), hint);
            editor.Margin = new Thickness(0);
            editor.MaxLength = maxLength;
            AutomationProperties.SetHelpText(editor, Localization.Text(hint));
            editor.TextChanged += (_, _) =>
            {
                string value = editor.Text.Trim();
                if (value == previewOptions[key]) return;
                if (!Check(value))
                {
                    editor.BorderBrush = Accessibility.HighContrast ? SystemColors.HighlightBrush : UI.Brush("#F08C85");
                    return;
                }
                editor.ClearValue(Control.BorderBrushProperty);
                Stage(key, value);
                Save();
            };
            editor.LostKeyboardFocus += (_, _) =>
            {
                editor.Text = previewOptions[key];
                editor.ClearValue(Control.BorderBrushProperty);
            };
            AddNativeRunDialogField(parent, caption, "file-operation-" + key, editor);
        }
    }
}
