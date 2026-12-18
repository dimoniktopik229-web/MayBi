using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace MayBi;

public sealed partial class SettingsWindow
{
    private Button? changesPill;
    private TextBlock? changesText;
    // The name each edited setting had on screen, so the list can say what changed.
    private readonly Dictionary<string,string> changeNames=new(StringComparer.Ordinal);

    // Footer counter of pending edits; it opens the list, where each one can be put back.
    private FrameworkElement ChangesPill()
    {
        changesText=UI.Caption("",12,SettingsTheme.Bone);
        changesText.FontWeight=FontWeights.SemiBold;
        var accent=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.NeutralAccent;
        var dot=new System.Windows.Shapes.Ellipse{Width=7,Height=7,Fill=accent,Margin=new(0,0,8,0),VerticalAlignment=VerticalAlignment.Center};
        var chevron=new TextBlock{Text="\u2304",FontSize=11,Margin=new(7,-5,0,0),Foreground=SettingsTheme.Quiet,VerticalAlignment=VerticalAlignment.Center};
        changesPill=UI.CaptionButton("Changes",()=>{});
        changesPill.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={dot,changesText,chevron}};
        changesPill.Visibility=Visibility.Collapsed;changesPill.Padding=new(8,4,8,4);changesPill.Background=Brushes.Transparent;changesPill.BorderThickness=new(0);
        changesPill.Click+=(_,_)=>OpenGlassMenu(changesPill,ChangeMenuItems);
        AutomationProperties.SetAutomationId(changesPill,"changes-menu");
        MayFinderAppearance.Preserve(changesPill);
        Accessibility.Live(changesText);
        return changesPill;
    }

    private IEnumerable<UIElement> ChangeMenuItems(Action close)
    {
        yield return GlassHeading("Unapplied changes");
        foreach(string key in settingsDraft.ChangedKeys().Take(12))
        {
            string changed=key;
            yield return GlassRow("rotate-right",changeNames.GetValueOrDefault(key)??key,"Put back",()=>
            {
                settingsDraft.Revert(changed);changeNames.Remove(changed);
                Save();Navigate(current);
            },close);
        }
    }

    // Called on every edit, with the label of the setting being worked on.
    private void NameChanges()
    {
        string name=Keyboard.FocusedElement is DependencyObject focused&&AutomationProperties.GetName(focused) is {Length:>0} label?label:CategoryTitle(current);
        foreach(string key in settingsDraft.ChangedKeys())changeNames.TryAdd(key,name);
    }

    private void UpdateChangesPill()
    {
        if(changesPill==null||changesText==null)return;
        int count=draftPending?settingsDraft.ChangeCount:0;
        changesPill.Visibility=count>0?Visibility.Visible:Visibility.Collapsed;
        status.Visibility=saveIndicator.Visibility=count>0?Visibility.Collapsed:Visibility.Visible;
        if(count==0){changeNames.Clear();return;}
        NameChanges();
        changesText.Text=Localization.Format(count==1?"{0} change":"{0} changes",count);
        AutomationProperties.SetName(changesPill,changesText.Text);
    }
}
