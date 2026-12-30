using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace MayBi;

// Comparing the whole draft is heavy, and a dragged slider reports far more often than the screen is drawn. The first
// report is checked at once, everything that follows within the same frame is checked together at its end.
internal sealed class DraftCheck
{
    private readonly Action check;
    private readonly DispatcherTimer frame=new(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(16)};
    private bool pending;
    internal DraftCheck(Action check){this.check=check;frame.Tick+=(_,_)=>{frame.Stop();if(pending)Request();};}
    // False when the check waits for the end of the frame.
    internal bool Request()
    {
        if(frame.IsEnabled){pending=true;return false;}
        frame.Start();pending=false;check();return true;
    }
    internal void Finish(){if(!pending)return;pending=false;check();}
    internal void Cancel()=>pending=false;
}

public sealed partial class SettingsWindow
{
    private Button? changesPill;
    private TextBlock? changesText;
    private Border? changesCapsule;
    private bool saveMessage,saveFailed,footerStacked;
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

    private static Border ChangesCapsule(UIElement content)
    {
        bool contrast=Accessibility.HighContrast;
        var capsule=new Border
        {
            Child=content,CornerRadius=new(18),Padding=new(8,5,6,5),BorderThickness=new(1),VerticalAlignment=VerticalAlignment.Center,Visibility=Visibility.Collapsed,
            Background=contrast?SystemColors.WindowBrush:SettingsTheme.SelectionSurface,BorderBrush=contrast?SystemColors.WindowTextBrush:SettingsTheme.Line,
            Effect=contrast?null:new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=24,ShadowDepth=6,Direction=270,Opacity=.4,Color=Colors.Black}
        };
        AutomationProperties.SetAutomationId(capsule,"changes-capsule");
        MayFinderAppearance.Preserve(capsule);
        Panel.SetZIndex(capsule,1);
        return capsule;
    }

    // In the middle while there is nothing to read beside it; at the right when a failed save has to be explained.
    private void ArrangeChangesCapsule()
    {
        if(changesCapsule==null)return;
        bool aside=saveFailed&&!footerStacked;
        Grid.SetColumn(changesCapsule,aside?1:0);Grid.SetColumnSpan(changesCapsule,aside?1:2);
        changesCapsule.HorizontalAlignment=aside?HorizontalAlignment.Right:HorizontalAlignment.Center;
        changesCapsule.Margin=new(0,0,aside&&retrySave.Visibility==Visibility.Visible?retrySave.ActualWidth+12:0,0);
    }

    private void UpdateSaveMessage()
    {
        // The counter already says that something is changed, so only a result or a failure is written out.
        status.Visibility=saveIndicator.Visibility=saveFailed||(saveMessage&&!draftPending)?Visibility.Visible:Visibility.Collapsed;
        ArrangeChangesCapsule();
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

    private void UpdateChangesPill(SettingsDraft.Change[]? known=null)
    {
        if(changesPill==null||changesText==null)return;
        var changes=draftPending?known??settingsDraft.Changes().ToArray():[];
        int count=changes.Length;
        changesPill.Visibility=count>0?Visibility.Visible:Visibility.Collapsed;
        if(!draftPending)saveFailed=false;
        if(changesCapsule!=null)changesCapsule.Visibility=draftPending?Visibility.Visible:Visibility.Collapsed;
        UpdateSaveMessage();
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
