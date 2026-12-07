using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void AddMayDockGenieControls(string id, Dictionary<string, Control> controls,
        Dictionary<string, FrameworkElement> supplements)
    {
        controls[id] = GeneralSwitch(Draft.MayDockGenieAnimationEnabled, enabled =>
        {
            Draft.MayDockGenieAnimationEnabled = enabled;
            ShowIllustratedPreview(id);
        });

        var options = new GeneralPreviewGrid(2, 152) { MaxWidth = 520 };
        var style = IllustratedChoice(
            new[] { ("classic", "Classic"), ("modern", "Modern") },
            DockGenieOptions.From(Draft).Modern ? "modern" : "classic", selected =>
            {
                Draft.MayDockGenieAnimationStyle = selected;
                ShowIllustratedPreview(id);
            });
        AddNativeRunDialogField(options, "Genie animation style", "maydock-genie-style", style);

        var duration = new Slider
        {
            Minimum = DockGenieOptions.MinimumMs,
            Maximum = DockGenieOptions.MaximumMs,
            TickFrequency = 1,
            SmallChange = 10,
            LargeChange = 100,
            IsSnapToTickEnabled = true,
            Value = DockGenieOptions.From(Draft).DurationMs
        };
        var durationValue = UI.Caption(Localization.Format("{0} ms", duration.Value), 11, SettingsTheme.Quiet);
        DockPanel.SetDock(durationValue, Dock.Right);
        durationValue.Margin = new Thickness(7, 0, 0, 0);
        durationValue.VerticalAlignment = VerticalAlignment.Center;
        var durationEditor = new DockPanel { Children = { durationValue, duration } };
        UI.LocalizedName(duration, "Genie animation duration");
        AutomationProperties.SetAutomationId(duration, "maydock-genie-duration");
        var durationGroup = new StackPanel
        {
            Margin = new Thickness(0, 0, 8, 8),
            Children = { UI.Caption("Genie animation duration", 11, SettingsTheme.Bone), durationEditor }
        };
        options.Children.Add(durationGroup);
        duration.ValueChanged += (_, _) =>
        {
            int value = (int)duration.Value;
            Draft.MayDockGenieAnimationDurationMs = value;
            durationValue.Text = Localization.Format("{0} ms", value);
            ShowIllustratedPreview(id);
            Save();
        };

        var restore = GeneralSwitch(Draft.MayDockGenieAnimateRestore, enabled =>
        {
            Draft.MayDockGenieAnimateRestore = enabled;
            ShowIllustratedPreview(id);
        });
        AddNativeRunDialogField(options, "Animate window restore", "maydock-genie-animate-restore", restore);
        supplements[id] = options;
    }
}
