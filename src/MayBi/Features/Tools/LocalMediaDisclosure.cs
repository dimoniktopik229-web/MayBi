using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

internal sealed class LocalMediaDisclosure
{
    private readonly FrameworkElement tools;
    private readonly Button toggle;
    private readonly Path arrow;
    internal bool Expanded { get; private set; }

    internal LocalMediaDisclosure(DockPanel window, FrameworkElement tools, bool expanded)
    {
        this.tools = tools;
        arrow = new Path
        {
            Data = Geometry.Parse("M 1,1 L 6,5 L 11,1"),
            Stroke = UI.Brush("#dedbd4"),
            StrokeThickness = 1.45,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            RenderTransformOrigin = new Point(.5, .5)
        };
        toggle = UI.CaptionButton("Show media tools", () => SetExpanded(!Expanded));
        toggle.Content = arrow;
        toggle.Width = 68;
        toggle.Height = 22;
        toggle.Padding = new Thickness(0);
        toggle.Margin = new Thickness(0);
        toggle.HorizontalAlignment = HorizontalAlignment.Center;
        toggle.Background = UI.Brush("#292927");
        toggle.BorderBrush = UI.Brush("#555550");
        var top = new Border
        {
            Child = toggle,
            Background = UI.Brush("#141413"),
            BorderBrush = UI.Brush("#333330"),
            BorderThickness = new Thickness(0, 0, 0, 1)
        };
        DockPanel.SetDock(top, Dock.Top);
        window.Children.Insert(0, top);
        SetExpanded(expanded);
    }

    internal void SetExpanded(bool expanded)
    {
        Expanded = expanded;
        SetToolsVisible(expanded);
        arrow.RenderTransform = expanded ? new RotateTransform(180) : Transform.Identity;
        string caption = expanded ? "Hide media tools" : "Show media tools";
        UI.LocalizedName(toggle, caption);
        toggle.ToolTip = Localization.Text(caption);
    }

    internal void SetToolsVisible(bool visible) => tools.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
}
