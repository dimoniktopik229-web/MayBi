using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class MayFinderPanels
{
    private static Action<int> SegmentedTabs(Panel root,params (string Caption,Panel Content,Action? Selected)[] pages)
    {
        var tabs=new UniformGrid{Columns=pages.Length};
        var buttons=pages.Select(page=>Button(page.Caption,()=>{})).ToArray();
        void Select(int index)
        {
            for(int i=0;i<pages.Length;i++)
            {
                bool active=i==index;pages[i].Content.Visibility=active?Visibility.Visible:Visibility.Collapsed;
                buttons[i].Background=active?(Accessibility.HighContrast?SystemColors.HighlightBrush:MayFinderAppearance.Ink):Brushes.Transparent;
                buttons[i].Foreground=active?(Accessibility.HighContrast?SystemColors.HighlightTextBrush:MayFinderAppearance.Light?Brushes.White:UI.Brush("#243B4B")):MayFinderAppearance.Ink;
                AutomationProperties.SetItemStatus(buttons[i],Localization.Text(active?"Selected":"Not selected"));
            }
            pages[index].Selected?.Invoke();
        }
        for(int i=0;i<buttons.Length;i++)
        {
            int target=i;var button=buttons[i];button.Margin=new(0);button.Padding=new(4,5,4,5);button.MinHeight=27;button.FontSize=11;button.HorizontalContentAlignment=HorizontalAlignment.Center;button.Tag=new CornerRadius(10);
            button.Content=pages[i].Caption;MayFinderAppearance.Preserve(button);button.Click+=(_,_)=>Select(target);tabs.Children.Add(button);
        }
        root.Children.Add(new Border{Background=MayFinderAppearance.Tile,Padding=new(3),CornerRadius=new(12),Margin=new(0,0,0,9),Child=tabs});
        foreach(var page in pages)root.Children.Add(page.Content);Select(0);return Select;
    }
    internal static CheckBox CompactToggle(string caption,bool enabled,Action<bool> changed)
    {
        var toggle=new CheckBox{IsChecked=enabled,Width=34,Height=20,Margin=new(0),VerticalAlignment=VerticalAlignment.Center,Focusable=true};
        UI.Named(toggle,caption);var off=MayFinderAppearance.Light?UI.Brush("#B0B8C2"):null;toggle.Resources["MayFinderSwitchOff"]=Accessibility.HighContrast?SystemColors.ControlBrush:off??MayFinderAppearance.Tile;
        toggle.Resources["MayFinderSwitchOn"]=Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush("#2479EE");
        toggle.Resources["MayFinderSwitchKnobOff"]=Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White;toggle.Resources["MayFinderSwitchKnobOn"]=Accessibility.HighContrast?SystemColors.HighlightTextBrush:Brushes.White;toggle.Resources["MayFinderSwitchLine"]=MayFinderAppearance.Line;toggle.Resources["MayFinderSwitchLineOff"]=Accessibility.HighContrast?MayFinderAppearance.Line:off??MayFinderAppearance.Line;
        toggle.Template=XamlTemplates.Control("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="CheckBox">
          <Border x:Name="Track" Width="34" Height="20" CornerRadius="10" Background="{DynamicResource MayFinderSwitchOff}" BorderBrush="{DynamicResource MayFinderSwitchLineOff}" BorderThickness="0.7">
            <Border x:Name="Knob" Width="14" Height="14" CornerRadius="7" Background="{DynamicResource MayFinderSwitchKnobOff}" HorizontalAlignment="Left" Margin="2,0,0,0"/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property="IsChecked" Value="True"><Setter TargetName="Track" Property="Background" Value="{DynamicResource MayFinderSwitchOn}"/><Setter TargetName="Track" Property="BorderBrush" Value="{DynamicResource MayFinderSwitchLine}"/><Setter TargetName="Knob" Property="Background" Value="{DynamicResource MayFinderSwitchKnobOn}"/><Setter TargetName="Knob" Property="HorizontalAlignment" Value="Right"/><Setter TargetName="Knob" Property="Margin" Value="0,0,2,0"/></Trigger>
            <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.5"/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
        """);
        MayFinderAppearance.Preserve(toggle);toggle.Click+=(_,_)=>changed(toggle.IsChecked==true);return toggle;
    }
    internal static Grid ToggleLine(string caption,CheckBox toggle)
    {
        var row=new Grid{Margin=new(1,7,1,10)};row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var name=Text(caption,12);name.Margin=new(0);row.Children.Add(name);Grid.SetColumn(toggle,1);row.Children.Add(toggle);return row;
    }
    private static Button BorderedAction(string icon,string caption,Action action)
    {
        var button=IconRow(icon,caption,null,action);button.BorderBrush=MayFinderAppearance.Line;button.BorderThickness=new(.8);button.Tag=new CornerRadius(10);button.Padding=new(8,6,8,6);button.MinHeight=32;return button;
    }
    private static Button InlineAction(string icon,string caption,Action action)
    {
        var button=UI.Button(caption,action);button.Background=Brushes.Transparent;button.Margin=new(0);button.Padding=new(3);button.MinHeight=24;button.HorizontalContentAlignment=HorizontalAlignment.Left;
        var row=new StackPanel{Orientation=Orientation.Horizontal};var symbol=Symbol(icon,13);symbol.Margin=new(0,0,6,0);row.Children.Add(symbol);var text=Text(caption,11);text.Margin=new(0);text.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(text);button.Content=row;return button;
    }
}
