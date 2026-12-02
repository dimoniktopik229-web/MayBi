using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace MayBi;

// The window and editor have the same card and meter layout. The window owns
// the data sources and actions. The editor supplies sample values and no actions.
internal sealed class CustomWidgetCard
{
    private readonly CustomWidgetDefinition definition;
    private readonly MayFinderAppearance.Palette palette;
    private readonly Dictionary<string, TextBlock> values = new();
    private readonly Dictionary<string, ProgressBar> fills = new();
    private readonly Dictionary<string, WidgetVectorMeter> rings = new();
    internal StackPanel Body { get; } = new();
    internal StackPanel Details { get; } = new();

    internal CustomWidgetCard(CustomWidgetDefinition definition, MayFinderAppearance.Palette palette,
        Action? close = null, Action? open = null, Action? quick = null, MouseButtonEventHandler? drag = null)
    {
        this.definition = definition;
        this.palette = palette;
        Body.Margin = definition.Compact ? new(8) : new(12);
        var header = new DockPanel { Margin = new(0, 0, 0, 7), LastChildFill = true };
        var hide = Button("Hide custom widget", close);
        hide.Content = "×";
        hide.Width = 25;
        hide.MinHeight = 24;
        hide.Margin = new(3, 0, 0, 0);
        hide.Padding = new(0);
        DockPanel.SetDock(hide, Dock.Right);
        header.Children.Add(hide);
        if (definition.ClickAction.Length > 0)
        {
            var action = Button("Open widget action", open);
            action.Content = Icons.Create("arrow", 12, palette.Ink);
            action.Width = 24;
            action.Padding = new(3);
            DockPanel.SetDock(action, Dock.Right);
            header.Children.Add(action);
        }
        if (definition.HeaderIcon.Length > 0)
        {
            var icon = Icons.Create(definition.HeaderIcon, 15, palette.Ink);
            icon.Margin = new(0, 0, 6, 0);
            DockPanel.SetDock(icon, Dock.Left);
            header.Children.Add(icon);
        }
        var title = UI.Text(string.IsNullOrWhiteSpace(definition.Name) ? Localization.Text("Custom widget") : definition.Name, 12, palette.Ink);
        title.FontWeight = FontWeights.SemiBold;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.TextWrapping = TextWrapping.NoWrap;
        if (drag != null)
        {
            header.Cursor = Cursors.SizeAll;
            title.MouseLeftButtonDown += drag;
        }
        header.Children.Add(title);
        Body.Children.Add(header);
        Body.Children.Add(Details);
        foreach (var id in definition.Blocks) AddBlock(id, quick);
    }

    private Button Button(string caption, Action? invoke)
    {
        var button = UI.CaptionButton(caption, invoke ?? (() => { }));
        if (invoke == null)
        {
            button.IsHitTestVisible = false;
            button.Focusable = false;
            button.IsTabStop = false;
            button.Background = palette.Tile;
            button.BorderBrush = palette.Line;
            button.Foreground = palette.Ink;
        }
        return button;
    }

    private void AddBlock(string id, Action? quick)
    {
        if (id == "quick")
        {
            var link = Button("Quick access", quick);
            link.Margin = new(0, 2, 0, 2);
            Details.Children.Add(link);
            return;
        }
        var block = CustomWidgetCatalog.Blocks.First(item => item.Id == id);
        bool meter = definition.MetricFill && WidgetPresentation.IsMeter(id);
        FrameworkElement icon = Icons.Create(block.Icon, 15, palette.Ink);
        if (meter && definition.Presentation == "Ring")
        {
            var ring = new WidgetVectorMeter(true);
            rings[id] = ring;
            icon = ring;
        }
        icon.Margin = new(0, 0, 7, 0);
        icon.VerticalAlignment = VerticalAlignment.Center;
        var row = new Grid { Margin = definition.Compact ? new(0, 1, 0, 1) : new(0, 3, 0, 3) };
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new());
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.Children.Add(icon);
        var label = UI.Caption(block.Caption, 11, palette.Muted);
        label.VerticalAlignment = VerticalAlignment.Center;
        label.Margin = new(0, 0, 6, 0);
        label.Visibility = definition.ShowLabels ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetColumn(label, 1);
        row.Children.Add(label);
        var value = UI.Text("—", 12, WidgetPresentation.Tint(definition.Tint, palette.Light));
        value.FontWeight = FontWeights.SemiBold;
        value.HorizontalAlignment = HorizontalAlignment.Right;
        value.VerticalAlignment = VerticalAlignment.Center;
        MayFinderAppearance.Preserve(value);
        if (id == "event")
        {
            // Calendar titles can be much longer than a metric. Let the
            // caption and readout use the same column on separate lines.
            row.RowDefinitions.Add(new() { Height = GridLength.Auto });
            row.RowDefinitions.Add(new() { Height = GridLength.Auto });
            Grid.SetRowSpan(icon, 2);
            Grid.SetRow(value, 1);
            Grid.SetColumn(value, 1);
            Grid.SetColumnSpan(label, 2);
            Grid.SetColumnSpan(value, 2);
            value.HorizontalAlignment = HorizontalAlignment.Left;
        }
        else
        {
            Grid.SetColumn(value, 2);
        }
        row.Children.Add(value);
        values[id] = value;
        Details.Children.Add(row);
        if (meter && definition.Presentation == "Fill")
        {
            var fill = new ProgressBar { Minimum = 0, Maximum = 100, Height = 3, Margin = new(0, 0, 0, 3), IsHitTestVisible = false };
            fills[id] = fill;
            Details.Children.Add(fill);
        }
    }

    internal void ShowDetails(bool show) => Details.Visibility = show ? Visibility.Visible : Visibility.Collapsed;

    internal void UpdateValues(Func<string, string> text, Func<string, double?> amount, bool animate)
    {
        var tint = WidgetPresentation.Tint(definition.Tint, palette.Light);
        foreach (var (id, label) in values)
        {
            string nextText = text(id);
            if (label.Text != nextText) label.Text = nextText;
            if (!ReferenceEquals(label.Foreground, tint)) label.Foreground = tint;
            if (rings.TryGetValue(id, out var ring)) ring.Update(amount(id), tint);
            if (!fills.TryGetValue(id, out var bar)) continue;
            bar.Foreground = tint;
            var sample = amount(id);
            bar.Visibility = sample.HasValue ? Visibility.Visible : Visibility.Collapsed;
            if (sample is not double next) continue;
            next = Math.Clamp(next, 0, 100);
            double previous = bar.Value;
            if (Math.Abs(previous - next) <= .01) continue;
            bar.BeginAnimation(ProgressBar.ValueProperty, null);
            bar.Value = next;
            if (animate)
                bar.BeginAnimation(ProgressBar.ValueProperty, new DoubleAnimation(previous, next, TimeSpan.FromMilliseconds(180)) { FillBehavior = FillBehavior.Stop });
        }
    }
}
