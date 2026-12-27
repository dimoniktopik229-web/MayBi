using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static Border PresetScheduleFrame(string title,UIElement content)
    {
        var body=new StackPanel();var heading=UI.Caption(title,17);heading.FontFamily=SettingsTheme.Display;heading.FontWeight=FontWeights.SemiBold;heading.Margin=new(0,0,0,12);body.Children.Add(heading);body.Children.Add(content);
        return new Border{Tag=title,Child=body,Padding=new(16),Background=SettingsTheme.CardRaised,BorderBrush=SettingsTheme.Line,BorderThickness=new(1),CornerRadius=new(12),Margin=new(0,0,0,12)};
    }

    private Border PresetScheduleCard(SettingsPresetLibrary library)
    {
        var names = library.Presets.Select(preset => preset.Name).ToArray();
        var rows = new StackPanel();
        var feedback = UI.Caption("", 11, SettingsTheme.Quiet);
        Accessibility.Live(feedback);
        Button add = null!;
        FrameworkElement enabled = null!;
        add = UI.CaptionButton("Add rule", AddRule);
        add.HorizontalAlignment = HorizontalAlignment.Left;
        enabled = Check("Enable preset schedule", Draft.PresetScheduleEnabled, value => Draft.PresetScheduleEnabled = value);

        UpdateRows();
        return PresetScheduleFrame("Schedule presets", new StackPanel { Children = { enabled, rows, add, feedback } });

        void UpdateFeedback()
        {
            var rules = Draft.PresetScheduleRules;
            string message = PresetSchedulePolicy.NormalizeRules(rules).Count != rules.Count
                ? "Use a unique HH:mm time for each rule. Invalid rows are dropped on Apply."
                : names.Length == 0 ? "Save a preset before adding a schedule rule." : "";
            feedback.Visibility = message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            Accessibility.Announce(feedback, Localization.Text(message));
        }

        void UpdateRows()
        {
            rows.Children.Clear();
            for (int i = 0; i < Draft.PresetScheduleRules.Count; i++)
                rows.Children.Add(RuleRow(i, Draft.PresetScheduleRules[i]));
            add.IsEnabled = names.Length > 0 && Draft.PresetScheduleRules.Count < PresetSchedulePolicy.Limit;
            UpdateFeedback();
        }

        void AddRule()
        {
            var rules = Draft.PresetScheduleRules;
            var occupied = PresetSchedulePolicy.NormalizeRules(rules).Select(rule => rule.Time).ToHashSet(StringComparer.Ordinal);
            string start = Enumerable.Range(8, PresetSchedulePolicy.Limit)
                .Select(hour => new TimeOnly(hour, 0).ToString(PresetSchedulePolicy.TimeFormat, CultureInfo.InvariantCulture))
                .First(time => !occupied.Contains(time));
            rules.Add(new PresetScheduleRule(start, names[0]));
            Save();
            UpdateRows();
            ((Grid)rows.Children[rows.Children.Count - 1]).Children[0].Focus();
        }

        Grid RuleRow(int index, PresetScheduleRule rule)
        {
            var time = UI.Input("Preset time (HH:mm)", rule.Time, "Preset time (HH:mm)");
            time.Width = 75;
            time.MaxLength = 5;
            time.Margin = new(0, 0, 8, 0);
            AutomationProperties.SetAutomationId(time, $"preset-schedule-time-{index + 1}");

            var preset = new ComboBox { MinWidth = 0, Margin = new(0, 0, 8, 0) };
            UI.LocalizedName(preset, "Preset");
            AutomationProperties.SetAutomationId(preset, $"preset-schedule-preset-{index + 1}");
            foreach (string name in names)
            {
                var option = new ComboBoxItem { Content = name, Tag = name };
                preset.Items.Add(option);
                if (SettingsPresetPolicy.NameComparer.Equals(name, rule.PresetName)) preset.SelectedItem = option;
            }
            if (preset.SelectedItem == null)
            {
                var missing = new ComboBoxItem { Content = Localization.Format("Missing preset: {0}", rule.PresetName), IsEnabled = false };
                preset.Items.Insert(0, missing);
                preset.SelectedItem = missing;
            }

            time.TextChanged += (_, _) =>
            {
                var rules = Draft.PresetScheduleRules;
                rules[index] = rules[index] with { Time = time.Text };
                Save();
                UpdateFeedback();
            };
            preset.SelectionChanged += (_, _) =>
            {
                if (preset.SelectedItem is not ComboBoxItem { Tag: string name }) return;
                var rules = Draft.PresetScheduleRules;
                rules[index] = rules[index] with { PresetName = name };
                Save();
            };

            var remove = UI.CaptionButton("Remove rule", () =>
            {
                Draft.PresetScheduleRules.RemoveAt(index);
                Save();
                UpdateRows();
                if (rows.Children.Count == 0) (add.IsEnabled ? (Control)add : enabled).Focus();
                else ((Grid)rows.Children[Math.Min(index, rows.Children.Count - 1)]).Children[2].Focus();
            });
            remove.Content = Icons.Create("trash", 13, MayFinderAppearance.Ink);
            remove.ToolTip = Localization.Text("Remove rule");
            remove.Width = 30;
            remove.Padding = new(4);
            AutomationProperties.SetAutomationId(remove, $"preset-schedule-remove-{index + 1}");

            var row = new Grid { Margin = new(0, 0, 0, 8) };
            row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new());
            row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            Grid.SetColumn(preset, 1);
            Grid.SetColumn(remove, 2);
            row.Children.Add(time);
            row.Children.Add(preset);
            row.Children.Add(remove);
            return row;
        }
    }
}
