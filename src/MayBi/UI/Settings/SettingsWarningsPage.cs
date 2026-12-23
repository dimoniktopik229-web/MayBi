using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace MayBi;

// The page "Smart warnings" of mockup v3-29 (mk31-29-warn): where each of the three warnings appears, and when.
public sealed partial class SettingsWindow
{
    private void WarningsPage()
    {
        var s=Draft;noticeStage=null;noticePlacesShown.Clear();
        var grid=new UniformGrid{Columns=3,Children=
        {
            NoticePlaceTile("disk","Low space¦warnings",true),NoticePlaceTile("memory","Memory is low¦warnings",true),NoticePlaceTile("hung","A program hung¦warnings",true)
        }};
        grid.SizeChanged+=(_,_)=>grid.Columns=grid.ActualWidth<600*Accessibility.TextScale?1:3;
        Border Dial(string label,string help,string id,double value,double min,double usualMax,double limit,string unit,Action<double> change)
        {
            var dial=new ArcDial{Minimum=min,Maximum=Math.Max(usualMax,value),Value=value,TickFrequency=1,IsSnapToTickEnabled=true,SmallChange=1,LargeChange=5,
                Unit=Localization.Text(unit),Label=label,Foreground=MayFinderAppearance.Ink};
            UI.LocalizedName(dial,label);AutomationProperties.SetAutomationId(dial,id);AutomationProperties.SetHelpText(dial,Localization.Text(help));
            dial.SetValue(PrecisePreviewAttachedProperty,true);
            // The scale holds the everyday values; one step past its end opens the rest of the allowed ones.
            void Widen(){if(dial.Value>=dial.Maximum&&!dial.Dragging&&dial.Maximum<limit)dial.Maximum=Math.Min(limit,dial.Maximum*2);}
            dial.ValueChanged+=(_,_)=>{change(dial.Value);Save();Widen();};dial.DraggingChanged+=_=>Widen();
            var card=new Border{Child=DialLayout(dial,DialText(RowBadge(label),label,Localization.Text(help)))};
            StyleDialCard(card,dial);
            return card;
        }
        page.Children.Add(TaggedCard("Smart warnings",new Border{Child=new StackPanel{Children=
        {
            PageCard("What to warn about¦warnings",CardBlock("Where to show¦warnings","Each has its place. Nowhere: do not warn.¦warnings",grid)),
            PageCard("When¦warnings",
                new StackPanel{Children=
                {
                    DialPair(Dial("Free on the disk¦warnings","Less than this¦warnings",nameof(Settings.SmartDiskFreeGb),s.SmartDiskFreeGb,1,100,1000,"GB¦warnings",value=>s.SmartDiskFreeGb=value),
                        Dial("Memory in use¦warnings","More than this¦warnings",nameof(Settings.SmartRamPercent),s.SmartRamPercent,30,99,99,"%",value=>s.SmartRamPercent=(int)value)),
                    DialPair(Dial("Does not respond¦warnings","Longer than this¦warnings",nameof(Settings.SmartHungSeconds),s.SmartHungSeconds,5,60,300,"s¦lyrics",value=>s.SmartHungSeconds=(int)value),
                        Dial("Repeat no more often than¦warnings","About one and the same thing¦warnings",nameof(Settings.SmartWarningCooldownMinutes),s.SmartWarningCooldownMinutes,1,60,1440,"min¦warnings",value=>s.SmartWarningCooldownMinutes=(int)value))
                }},
                CardRow("Stay silent in quiet hours¦warnings","The hours are set on the page “Notifications”.¦warnings",GestureSwitch("Stay silent in quiet hours¦warnings",s.SmartWarningsFollowQuiet,on=>s.SmartWarningsFollowQuiet=on)))
        }}}));
        page.Children.Add(CompactReset(()=>ResetPreferences(current),"category-reset"));
        ShowNoticeStage();
    }
}
