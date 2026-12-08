using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// "Reset this category" is the same quiet line at the end of every page: an icon and a caption,
// no frame and no preview of its own. The values are only staged; Apply or Cancel still decide.
public sealed partial class SettingsWindow
{
    private static Button CompactReset(Action reset,string automationId)
    {
        var icon=Icons.Create("reset",13,SettingsTheme.Quiet);
        ((FrameworkElement)icon).Margin=new(0,0,8,0);((FrameworkElement)icon).VerticalAlignment=VerticalAlignment.Center;
        var caption=UI.Text(Localization.Text("Reset this category"),12,SettingsTheme.Quiet);
        caption.VerticalAlignment=VerticalAlignment.Center;
        var button=UI.CaptionButton("Reset this category",reset);
        button.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={icon,caption}};
        button.HorizontalAlignment=HorizontalAlignment.Left;
        button.Background=Brushes.Transparent;button.BorderThickness=new(0);
        button.Padding=new(8,5,10,5);button.Margin=new(0,10,0,8);button.MinHeight=30;button.Tag=new CornerRadius(8);
        button.ToolTip=Localization.Text("Stages the standard values for this page.");
        AutomationProperties.SetAutomationId(button,automationId);
        return button;
    }
}
