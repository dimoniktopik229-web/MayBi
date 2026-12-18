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
    private readonly Dictionary<SettingsDraft.Change,string> changeNames=new();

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
        changesPill.Click+=(_,_)=>OpenGlassMenu(changesPill,close=>
            ChangeMenuItems(settingsDraft,changeNames,close,()=>{Save();Navigate(current);}));
        AutomationProperties.SetAutomationId(changesPill,"changes-menu");
        MayFinderAppearance.Preserve(changesPill);
        Accessibility.Live(changesText);
        return changesPill;
    }

    internal static IEnumerable<UIElement> ChangeMenuItems(SettingsDraft draft,Dictionary<SettingsDraft.Change,string> names,Action close,Action refresh)
    {
        yield return GlassHeading("Unapplied changes");
        foreach(var change in draft.Changes())
        {
            string title=names.GetValueOrDefault(change)??Localization.Text(SettingsChangeFeedback.Label(change.Key));
            if(change.MonitorId is {} id)
            {
                string? display=draft.Working.MayDockDisplayProfiles.FirstOrDefault(p=>p.MonitorId.Equals(id,StringComparison.OrdinalIgnoreCase))?.DisplayName;
                title=(string.IsNullOrEmpty(display)?id:display)+" \u00b7 "+title;
            }
            yield return GlassRow("rotate-right",title,"Put back",()=>
            {
                draft.Revert(change);names.Remove(change);
                refresh();
            },close);
        }
    }

    private void UpdateChangesPill()
    {
        if(changesPill==null||changesText==null)return;
        var changes=draftPending?settingsDraft.Changes().ToArray():[];
        int count=changes.Length;
        changesPill.Visibility=count>0?Visibility.Visible:Visibility.Collapsed;
        status.Visibility=saveIndicator.Visibility=count>0?Visibility.Collapsed:Visibility.Visible;
        if(count==0){changeNames.Clear();return;}
        foreach(var stale in changeNames.Keys.Except(changes).ToArray())changeNames.Remove(stale);
        var added=changes.Where(change=>!changeNames.ContainsKey(change)).ToArray();
        foreach(var change in added)
            changeNames[change]=added.Length==1&&change.MonitorId==null&&Keyboard.FocusedElement is DependencyObject focused&&
                AutomationProperties.GetName(focused) is {Length:>0} label?label:Localization.Text(SettingsChangeFeedback.Label(change.Key));
        changesText.Text=Localization.Format(count==1?"{0} change":"{0} changes",count);
        AutomationProperties.SetName(changesPill,changesText.Text);
    }
}
