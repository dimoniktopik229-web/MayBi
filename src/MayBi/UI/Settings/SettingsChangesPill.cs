using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
namespace MayBi;

public sealed partial class SettingsWindow
{
    private Border? changesPill;
    private TextBlock? changesText;

    // Top-bar counter of pending edits; clicking it applies them, like the footer button.
    private FrameworkElement ChangesPill()
    {
        changesText=UI.Caption("",12,SettingsTheme.Lime);
        changesText.FontWeight=FontWeights.SemiBold;
        var dot=new System.Windows.Shapes.Ellipse{Width=7,Height=7,Fill=SettingsTheme.Lime,Margin=new(0,0,7,0),VerticalAlignment=VerticalAlignment.Center};
        var row=new StackPanel{Orientation=Orientation.Horizontal,Children={dot,changesText}};
        changesPill=new Border{Visibility=Visibility.Collapsed,Margin=new(12,0,0,0),Padding=new(12,5,12,5),CornerRadius=new(13),
            Background=Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.LimeWash,VerticalAlignment=VerticalAlignment.Center,Child=row};
        Grid.SetColumn(changesPill,2);
        MayFinderAppearance.Preserve(changesPill);
        Accessibility.Live(changesText);
        return changesPill;
    }

    private void UpdateChangesPill()
    {
        if(changesPill==null||changesText==null)return;
        int count=draftPending?settingsDraft.ChangeCount:0;
        changesPill.Visibility=count>0?Visibility.Visible:Visibility.Collapsed;
        if(count==0)return;
        changesText.Text=Localization.Format(count==1?"{0} change":"{0} changes",count);
        AutomationProperties.SetName(changesText,changesText.Text);
    }
}
