using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

internal sealed partial class MediaTimelineWindow
{
    private static FrameworkElement TimelineToolIcon(string name, Brush foreground)
    {
        string data = name switch
        {
            "start" => "M5,4 V20 M19,5 L8,12 19,19 Z",
            "play" => "M7,4 L20,12 7,20 Z",
            "pause" => "M8,4 V20 M16,4 V20",
            "undo" => "M9,5 L3,10 9,15 M3,10 H14 C22,10 22,21 14,21",
            "redo" => "M15,5 L21,10 15,15 M21,10 H10 C2,10 2,21 10,21",
            "split" => "M12,2 V22 M4,5 H8 V19 H4 Z M16,5 H20 V19 H16 Z",
            "trim" => "M7,3 H3 V21 H7 M17,3 H21 V21 H17 M7,12 H17",
            "remove" => "M3,6 H21 M9,6 V3 H15 V6 M6,6 L7,21 H17 L18,6 M10,10 V17 M14,10 V17",
            "earlier" => "M15,5 L8,12 15,19",
            "later" => "M9,5 L16,12 9,19",
            "text" => "M4,5 H20 M12,5 V21 M8,21 H16",
            "save" => "M4,3 H17 L21,7 V21 H3 V4 Z M7,3 V9 H16 V3 M7,21 V14 H17 V21",
            "import" => "M12,2 V15 M7,10 L12,15 17,10 M3,15 V22 H21 V15",
            "add-track" => "M3 5 H21 V19 H3 Z M12 8 V16 M8 12 H16",
            "crop" => "M7 3 V17 H21 M3 7 H17 V21 M16 3 L21 8",
            "effects" => "M10 3 L12 9 L18 11 L12 13 L10 19 L8 13 L2 11 L8 9 Z M19 4 V10 M16 7 H22",
            "transition" => "M3 6 H11 V18 H3 Z M13 6 H21 V18 H13 Z M8 15 L16 9",
            "back" => "M11 6 L5 12 L11 18 M5 12 H19",
            "minimize" => "M6 12 H18",
            "maximize" => "M6 6 H18 V18 H6 Z",
            "close" => "M7 7 L17 17 M17 7 L7 17",
            "check" => "M5 12 L10 17 L20 7",
            _ => "M3,7 H10 L12,9 H21 V20 H3 Z M3,7 V4 H10 L12,6 H21 V9"
        };
        return new Viewbox { Width = 17, Height = 17, IsHitTestVisible = false,
            Child = new Path { Data = Geometry.Parse(data), Stroke = foreground, StrokeThickness = 1.65,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                Width = 24, Height = 24 } };
    }

    private static Button TimelineIconButton(string caption, string icon, Action action)
    {
        var button = ActionButton(caption, action);
        button.Content = TimelineToolIcon(icon, Ink);
        button.Width = 38; button.Height = 36; button.Padding = new Thickness(9);
        button.ToolTip = Localization.Text(caption);
        System.Windows.Automation.AutomationProperties.SetHelpText(button, Localization.Text(caption));
        return button;
    }

    private void SetTransportIcon(bool playing)
    {
        string caption = playing ? "Pause timeline" : "Play timeline";
        playButton.Content = TimelineToolIcon(playing ? "pause" : "play", Ink);
        playButton.ToolTip = Localization.Text(caption); UI.LocalizedName(playButton, caption);
    }

    private static Border TimelineGlassFrame(UIElement child, Thickness? padding = null)
    {
        var frame = Frame(child, padding);
        if (!Accessibility.HighContrast)
        {
            frame.Background = new LinearGradientBrush(Color.FromArgb(226, 39, 55, 64), Color.FromArgb(242, 22, 32, 40), 90);
            frame.BorderBrush = UI.Brush("#657A8991");
        }
        frame.CornerRadius = new CornerRadius(12);
        return frame;
    }
}
