using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

internal static class SettingsDialogChrome
{
    internal static void Configure(Window window)
    {
        window.UseLayoutRounding=true;
        window.Background=SettingsTheme.Void;
        window.Foreground=SettingsTheme.Bone;
        window.FontFamily=SettingsTheme.Body;
        window.Resources.MergedDictionaries.Add(SettingsTheme.ChromeResources());
    }

    // The title can also be a user-supplied preset name. Localize captions at the call site.
    internal static TextBlock Title(string text)
    {
        var title=UI.Text(text,20,SettingsTheme.Bone);
        title.FontFamily=SettingsTheme.Display;
        title.FontWeight=FontWeights.Bold;
        AutomationProperties.SetHeadingLevel(title,AutomationHeadingLevel.Level1);
        return title;
    }

    internal static Button ActionButton(string caption,Action click,bool primary=false)
    {
        var button=UI.CaptionButton(caption,click,primary);
        button.Tag=new CornerRadius(10);
        button.MinHeight=36;
        button.Padding=new(14,7,14,8);
        button.Margin=new(4,2,4,2);
        button.HorizontalContentAlignment=HorizontalAlignment.Center;
        if(primary)
        {
            button.SetResourceReference(Control.ForegroundProperty,"AccentText");
            button.MinWidth=100;
        }
        else
        {
            button.Background=SettingsTheme.CardRaised;
            button.BorderBrush=SettingsTheme.Line;
            button.BorderThickness=new(1);
            button.Foreground=SettingsTheme.Bone;
        }
        return button;
    }

    // Theme.xaml fixes the input corners in the templates. Adjust just these instances
    // so the shared focus, popup and keyboard behavior stays intact.
    internal static void RoundInputs(params Control[] inputs)
    {
        foreach(var input in inputs)input.Loaded+=RoundInput;
    }

    private static void RoundInput(object sender,RoutedEventArgs args)
    {
        if(sender is not Control input||input.Template is not { } template)return;
        if(template.FindName("InputFrame",input) is Border frame)frame.CornerRadius=new(10);
        if(input is not ComboBox)return;
        if(template.FindName("PopupSurface",input) is Border popup)popup.CornerRadius=new(14);
        if(VisualTreeHelper.GetChildrenCount(input)==0||VisualTreeHelper.GetChild(input,0) is not Grid root)return;
        foreach(var child in root.Children)
            if(child is ToggleButton toggle&&VisualTreeHelper.GetChildrenCount(toggle)>0&&
                VisualTreeHelper.GetChild(toggle,0) is Border face)face.CornerRadius=new(10);
    }

    internal static Border Footer(UIElement content)=>new()
    {
        BorderBrush=SettingsTheme.Line,BorderThickness=new(0,1,0,0),
        Padding=new(14,8,14,11),Child=content
    };
}
