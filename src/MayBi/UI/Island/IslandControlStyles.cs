using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace MayBi;

// The mockup's soft controls for everything inside the island panel. Colours stay those of the theme.
internal static class IslandControlStyles
{
    internal static void Apply(FrameworkElement root)
    {
        var resources=root.Resources;
        var button=Based(typeof(Button),typeof(Button));
        // The app button template reads its corner radius from Tag.
        button.Setters.Add(new Setter(FrameworkElement.TagProperty,new CornerRadius(14)));
        button.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(0)));
        resources[typeof(Button)]=button;
        resources[typeof(CheckBox)]=Based(typeof(CheckBox),"SettingsSwitch");
        var box=Based(typeof(TextBox),typeof(TextBox));
        box.Setters.Add(new Setter(Control.TemplateProperty,(ControlTemplate)XamlReader.Parse(
            """
            <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="TextBox">
              <Border x:Name="Face" CornerRadius="14" Background="{TemplateBinding Background}" BorderBrush="Transparent" BorderThickness="1">
                <ScrollViewer x:Name="PART_ContentHost" Focusable="False"/>
              </Border>
              <ControlTemplate.Triggers>
                <Trigger Property="IsKeyboardFocusWithin" Value="True"><Setter TargetName="Face" Property="BorderBrush" Value="{DynamicResource Accent}"/></Trigger>
                <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.45"/></Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate>
            """)));
        resources[typeof(TextBox)]=box;
    }

    private static Style Based(System.Type type,object key)=>new(type,(Style)Application.Current.FindResource(key));
}
