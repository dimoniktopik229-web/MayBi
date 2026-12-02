using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

namespace MayBi;

internal sealed partial class MayFinderPanels
{
    private FrameworkElement PeripheralBatteryEditor(MayFinderBluetooth item)
    {
        var body = new StackPanel();
        body.Children.Add(Text(Localization.Text("Peripheral battery"), 13));
        var rule = peripheralBattery.Rule(item.BatteryReminderId);
        int? reported = item.CurrentBattery;
        body.Children.Add(Text(reported is int percentage
            ? Localization.Format("Reported by Windows · {0}%", percentage)
            : Localization.Text("Windows has no current battery reading for this device."), 11, true));

        var track = new Grid { Margin = new(0, 2, 0, 3), Height = 16 };
        var level = new ProgressBar { Minimum = 0, Maximum = 100, Height = 6, VerticalAlignment = VerticalAlignment.Center, Value = reported.GetValueOrDefault() };
        UI.LocalizedName(level, "Current peripheral battery level");
        track.Children.Add(level);
        var marker = new Border { Background = MayFinderAppearance.Ink, Width = 2, Height = 14, HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false };
        track.Children.Add(marker);
        if (reported.HasValue) body.Children.Add(track);

        const string reminderLabel = "Low battery reminder";
        var enabled = CompactToggle(Localization.Text(reminderLabel), rule != null, _ => { });
        UI.LocalizedName(enabled, reminderLabel);
        enabled.IsEnabled = reported.HasValue || rule != null;
        body.Children.Add(ToggleLine(Localization.Text(reminderLabel), enabled));
        var fields = new StackPanel();
        var thresholdLabel = Text("", 11);
        fields.Children.Add(thresholdLabel);
        var threshold = new Slider
        {
            Minimum = PeripheralBatteryPolicy.MinimumThreshold, Maximum = PeripheralBatteryPolicy.MaximumThreshold,
            Value = rule?.Threshold ?? PeripheralBatteryPolicy.DefaultThreshold, SmallChange = 1, LargeChange = 5,
            TickFrequency = 1, IsSnapToTickEnabled = true, MinHeight = 23
        };
        UI.LocalizedName(threshold, "Battery reminder threshold");
        fields.Children.Add(threshold);
        const string repeatLabel = "Repeat after recharging";
        var repeated = CompactToggle(Localization.Text(repeatLabel), rule?.Repeat ?? true, _ => { });
        UI.LocalizedName(repeated, repeatLabel);
        var repeatLine = ToggleLine(Localization.Text(repeatLabel), repeated);
        repeatLine.Margin = new(1, 5, 1, 3);
        fields.Children.Add(repeatLine);
        var example = Text("", 11, true);
        fields.Children.Add(example);
        body.Children.Add(fields);
        var status = Text("", 10, true);
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        var save = BorderedAction("check", Localization.Text("Save battery reminder"), () =>
        {
            bool selected = enabled.IsChecked == true;
            if (!peripheralBattery.Apply(item.BatteryReminderId, item.Name, reported, selected, (int)threshold.Value, repeated.IsChecked == true))
            {
                status.Text = Localization.Text("Could not save this battery reminder.");
                return;
            }
            status.Text = Localization.Text(selected ? "Battery reminder saved." : "Battery reminder switched off.");
        });
        UI.LocalizedName(save, "Save battery reminder");
        save.IsEnabled = enabled.IsEnabled;
        if (enabled.IsEnabled) body.Children.Add(save);
        body.Children.Add(status);

        void Refresh()
        {
            bool visible = enabled.IsChecked == true;
            int limit = (int)threshold.Value;
            fields.Visibility = marker.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            marker.Margin = new(Math.Max(0, track.ActualWidth - marker.Width) * limit / 100, 0, 0, 0);
            thresholdLabel.Text = Localization.Format("Reminder threshold · {0}%", limit);
            example.Text = repeated.IsChecked == true
                ? Localization.Format("Alerts when charge drops to {0}%. Repeats after charge recovers to {1}%.", limit, limit + PeripheralBatteryPolicy.RechargeMargin)
                : Localization.Format("Alerts once when charge drops to {0}%.", limit);
        }
        enabled.Checked += (_, _) => Refresh();
        enabled.Unchecked += (_, _) => Refresh();
        repeated.Checked += (_, _) => Refresh();
        repeated.Unchecked += (_, _) => Refresh();
        threshold.ValueChanged += (_, _) => Refresh();
        track.SizeChanged += (_, _) => Refresh();
        Refresh();
        return Card(body);
    }
}
