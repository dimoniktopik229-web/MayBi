using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace MayBi;

// Mockup 34, "Profiles and rules": profile tiles, what the chosen profile changes, and the local rules.
public sealed partial class SettingsWindow
{
    private string profileShown="";
    private string ruleShown="";

    private void ProfilesPage()
    {
        var s=Draft;
        if(!ModeProfile.Ids.Contains(profileShown))profileShown=ModeProfile.Ids.Contains(s.ActiveModeProfile)?s.ActiveModeProfile:"Normal";
        var profile=s.ModeProfiles.First(item=>item.Id==profileShown);var values=profile.Values;
        // With nothing applied by hand or by a rule, "Normal" is on only while the settings still look like it.
        string active=s.ActiveModeProfile.Length>0?s.ActiveModeProfile:
            SameMode(ModeSnapshot.Capture(s),s.ModeProfiles.First(item=>item.Id=="Normal").Values)?"Normal":"";

        var tiles=new System.Windows.Controls.Primitives.UniformGrid{Rows=1};
        foreach(string id in ModeProfile.Ids)tiles.Children.Add(ProfileTile(s.ModeProfiles.First(item=>item.Id==id),id==active,id==profileShown));

        CheckBox Switch(string name,bool value,Action<bool> change)
        {
            var check=GeneralSwitch(value,change);
            UI.LocalizedName(check,name);return check;
        }
        ComboBox Choice(string name,string[] ids,string[] labels,string value,Action<string> change)
        {
            var choice=StartChoice(name,labels,Math.Max(0,Array.IndexOf(ids,value)),index=>change(ids[index]));
            return choice;
        }
        Border Row(string name,string help,FrameworkElement control)=>CardRow(name,help,control,true);

        var changes=PageCard(Localization.Format("What \u201c{0}\u201d changes",Localization.Text(ProfileName(profileShown))),
            Row("Reduce motion¦profile","",Switch("Reduce motion",values.ReduceMotion,on=>values.ReduceMotion=on)),
            Row("Quiet notifications","",Switch("Quiet notifications",values.Quiet,on=>values.Quiet=on)),
            Row("Hide when a window is full screen","",Switch("Hide when a window is full screen",values.HideFullscreen,on=>values.HideFullscreen=on)),
            Row("Clock seconds","",Switch("Clock seconds",values.ClockSeconds,on=>values.ClockSeconds=on)),
            Row("Ambient motion","",Choice("Ambient motion",["Still","Breathe","Drift"],["None¦glow","Breathing¦glow","Smooth¦glow"],values.AmbientMotion,value=>values.AmbientMotion=value)),
            Row("Performance¦profile","",Choice("Performance",["Auto","Hemat","Maksimal"],["Auto","Power saving","Maximum"],values.Performance,value=>values.Performance=value)),
            Row("Take what is set now","Writes the current settings into this profile.",PagePill("Write¦profile",()=>{profile.Values=ModeSnapshot.Capture(Draft);Save();Navigate(current);})),
            Row("Return to how it was before the profile","",ProfileReturnButton()));

        var rules=new System.Collections.Generic.List<UIElement>
        {
            Row("Rules","The first one that fits runs. After you turn a profile on by hand, rules wait 30 minutes.",
                Switch("Enable local rules",s.LocalRulesEnabled,on=>Draft.LocalRulesEnabled=on))
        };
        if(s.LocalRulesPausedUntil>DateTimeOffset.UtcNow)
            rules.Add(Row("Rules are waiting","",PagePill("Resume rules",()=>{Draft.LocalRulesPausedUntil=null;Save();Navigate(current);})));
        if(s.LocalModeRules.Count>0)
        {
            if(!s.LocalModeRules.Any(rule=>rule.Id==ruleShown))ruleShown=s.LocalModeRules[0].Id;
            var list=new StackPanel();
            foreach(var rule in s.LocalModeRules.ToArray())list.Children.Add(rule.Id==ruleShown?RuleEditor(rule):RuleLine(rule));
            rules.Add(CardBlock("My rules","",list));
        }
        var add=PagePill("Add rule",()=>
        {
            var rule=new LocalModeRule{Name=Localization.Text("New rule")};
            Draft.LocalModeRules.Add(rule);ruleShown=rule.Id;Save();Navigate(current);
        });
        add.Content=Localization.Text("Add");add.IsEnabled=s.LocalModeRules.Count<20;
        rules.Add(Row("New rule","It can turn on a profile, a sound or cinema mode.",add));

        page.Children.Add(TabPart("Profiles and local rules",
            PageCard("Profiles",tiles),changes,PageCard("Turn on by itself",rules.ToArray())));
    }

    private static bool SameMode(ModeSnapshot a,ModeSnapshot b)
        =>a.ReduceMotion==b.ReduceMotion&&a.Quiet==b.Quiet&&a.HideFullscreen==b.HideFullscreen&&a.ClockSeconds==b.ClockSeconds&&a.AmbientMotion==b.AmbientMotion&&a.Performance==b.Performance;

    private static string ProfileName(string id)=>id=="Game"?"Game¦profile":id;

    private Button ProfileReturnButton()
    {
        var button=PagePill("Restore previous settings",()=>
        {
            if(Draft.PreviousModeSnapshot is not {} previous)return;
            var now=ModeSnapshot.Capture(Draft);previous.Apply(Draft);Draft.PreviousModeSnapshot=now;Draft.ActiveModeProfile="";
            Draft.LocalRulesPausedUntil=DateTimeOffset.UtcNow.AddMinutes(30);Save();Navigate(current);
        });
        button.Content=Localization.Text("Return¦profile");button.IsEnabled=Draft.PreviousModeSnapshot!=null;
        return button;
    }

    private FrameworkElement ProfileTile(ModeProfile profile,bool on,bool shown)
    {
        var v=profile.Values;
        var (icon,color)=profile.Id switch{"Work"=>("F1 M18 14a3 3 0 0 1-3 3H5a3 3 0 0 1-3-3v-3.36c.73.83 1.8 1.36 3 1.36h4v.5c0 .28.22.5.5.5h1a.5.5 0 0 0 .5-.5V12h4c1.2 0 2.27-.53 3-1.36zM11.25 2c.97 0 1.75.78 1.75 1.75V5h2a3 3 0 1 1 0 6h-4v-.5a.5.5 0 0 0-.5-.5h-1a.5.5 0 0 0-.5.5v.5H5a3 3 0 0 1 0-6h2V3.75C7 2.78 7.78 2 8.75 2zm-2.5 1a.75.75 0 0 0-.75.75V5h4V3.75a.75.75 0 0 0-.75-.75z","#4A90E2"),"Game"=>("F1 M7.5 4a5.5 5.5 0 1 0 0 11h5a5.5 5.5 0 1 0 0-11zM6 7.5a.5.5 0 0 1 1 0V9h1.5a.5.5 0 0 1 0 1H7v1.5a.5.5 0 0 1-1 0V10H4.5a.5.5 0 0 1 0-1H6zm9 .5a1 1 0 1 1-2 0 1 1 0 0 1 2 0m-3 4a1 1 0 1 1 0-2 1 1 0 0 1 0 2","#D0484C"),"Rest"=>("F1 M16.36 14a7.98 7.98 0 0 1-13.48.54.6.6 0 0 1 .29-.9c3-1.08 4.61-2.33 5.55-4.11.98-1.88 1.24-3.94.55-6.76a.6.6 0 0 1 .61-.73A7.98 7.98 0 0 1 16.36 14","#8B4FD6"),_=>("F1 M3.5 2C2.67 2 2 2.67 2 3.5v10c0 .83.67 1.5 1.5 1.5H7v2H5.5a.5.5 0 0 0 0 1h9a.5.5 0 0 0 0-1H13v-2h3.5c.83 0 1.5-.67 1.5-1.5v-10c0-.83-.67-1.5-1.5-1.5zM12 15v2H8v-2z","#2A9D8F")};
        string notices=v.Quiet?"Quiet notifications":"Usual notifications";
        string glow=v.AmbientMotion switch{"Still"=>"The glow does not move","Breathe"=>"Breathing glow",_=>"Smooth glow"};
        string speed=v.Performance switch{"Hemat"=>"Power saving","Maksimal"=>"Maximum beauty",_=>"Speed: auto"};
        string[] facts=profile.Id switch
        {
            "Work"=>[notices,v.ClockSeconds?"Seconds on the clock":"Clock without seconds",glow],
            "Game"=>[v.HideFullscreen?"Hides on full screen":"Stays on full screen",v.ReduceMotion?"Fewer animations":"Usual animations",speed],
            _=>[notices,glow,speed]
        };
        var mark=FilledMark(icon,20,Brushes.White);
        var head=new StackPanel{Orientation=Orientation.Horizontal,Children=
        {
            new Border{Width=36,Height=36,CornerRadius=new(10),Background=UI.Brush(color),Child=mark},
            new TextBlock{Text=Localization.Text(ProfileName(profile.Id)),FontSize=15,FontWeight=FontWeights.Bold,Foreground=SettingsTheme.Bone,VerticalAlignment=VerticalAlignment.Center,Margin=new(10,0,0,0)}
        }};
        var body=new StackPanel{Children={head}};
        foreach(string fact in facts)
        {
            var words=UI.Caption(fact,12,SettingsTheme.Quiet);words.TextWrapping=TextWrapping.Wrap;
            var small=FilledMark(FactMark(fact),13,SettingsTheme.Quiet);small.Margin=new(0,1,7,0);small.VerticalAlignment=VerticalAlignment.Top;
            var line=new DockPanel{Margin=new(0,body.Children.Count==1?10:4,0,0)};DockPanel.SetDock(small,Dock.Left);line.Children.Add(small);line.Children.Add(words);
            body.Children.Add(line);
        }

        var foot=new Grid{MinHeight=34,Margin=new(0,12,0,0)};
        if(on)
        {
            var state=UI.Text("\u25CF "+Localization.Text("On¦profile"),12.5,UI.Brush("#4ADE80"));state.FontWeight=FontWeights.SemiBold;state.VerticalAlignment=VerticalAlignment.Center;
            foot.Children.Add(state);
        }
        else
        {
            var apply=PrimaryPill("Apply profile",()=>
            {
                profile.Values.ApplyWithUndo(Draft);Draft.ActiveModeProfile=profile.Id;profileShown=profile.Id;
                Draft.LocalRulesPausedUntil=DateTimeOffset.UtcNow.AddMinutes(30);Save();Navigate(current);
            });
            apply.Content=Localization.Text("Turn on¦profile");apply.HorizontalAlignment=HorizontalAlignment.Left;
            System.Windows.Automation.AutomationProperties.SetAutomationId(apply,"profile-apply:"+profile.Id);
            foot.Children.Add(apply);
        }
        body.Children.Add(foot);

        var tint=(Color)ColorConverter.ConvertFromString(color);
        var card=new Border
        {
            CornerRadius=new(14),Padding=new(12),BorderThickness=new(shown?2:1),Margin=new(shown?0:1),Child=body,
            Background=new LinearGradientBrush(Color.FromArgb(54,tint.R,tint.G,tint.B),Color.FromArgb(10,tint.R,tint.G,tint.B),90),Cursor=Cursors.Hand
        };
        if(shown)card.SetResourceReference(Border.BorderBrushProperty,"Accent");else card.BorderBrush=SettingsTheme.LineSoft;
        // Pressing the tile shows what the profile changes; only its own button turns it on.
        var tile=new Button{Content=card,Background=Brushes.Transparent,BorderThickness=new(0),Padding=new(0),Margin=new(4,0,4,0),
            HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch,
            Template=BareButtonTemplate()};
        tile.Click+=(_,e)=>{if(!ReferenceEquals(e.OriginalSource,tile))return;profileShown=profile.Id;Navigate(current);};
        UI.LocalizedName(tile,ProfileName(profile.Id));
        System.Windows.Automation.AutomationProperties.SetAutomationId(tile,"profile-tile:"+profile.Id);
        return tile;
    }

    private static string FactMark(string fact)=>fact switch
    {
        "Quiet notifications"=>"F1 M4 7.57q.06-1.24.58-2.28L2.15 2.85a.5.5 0 1 1 .7-.7l15 15a.5.5 0 0 1-.7.7L14.3 15H3.75a.75.75 0 0 1-.74-.76v-.12l.04-.12L4 11.4V7.57m13 6.68q0 .27-.16.46L5.79 3.66A6 6 0 0 1 9.99 2a5.9 5.9 0 0 1 6 5.36v.22l.01.22v3.6l.95 2.6.03.08.01.09zM12.45 16a2.5 2.5 0 0 1-4.9 0z",
        "Usual notifications"=>"F1 M12.45 16a2.5 2.5 0 0 1-4.9 0zM10 2a5.9 5.9 0 0 1 5.98 5.36l.02.22v3.82l.95 2.6.03.08.01.09v.08c0 .32-.19.6-.51.71l-.12.03-.11.01H3.75a.75.75 0 0 1-.74-.76v-.12l.04-.12L4 11.4V7.57A5.9 5.9 0 0 1 10 2",
        "Seconds on the clock" or "Clock without seconds"=>"F1 M10 2a8 8 0 1 1 0 16 8 8 0 0 1 0-16m-.5 3a.5.5 0 0 0-.5.5v5.09a.5.5 0 0 0 .5.41h3.09a.5.5 0 0 0-.09-1H10V5.41A.5.5 0 0 0 9.5 5",
        "Hides on full screen" or "Stays on full screen"=>"F1 M3 5.25C3 4.01 4 3 5.25 3h1.87a.75.75 0 1 1 0 1.5H5.25a.75.75 0 0 0-.75.75v1.87a.75.75 0 1 1-1.5 0zm9.13-1.5c0-.41.34-.75.75-.75h1.87C15.99 3 17 4 17 5.25v1.87a.75.75 0 0 1-1.5 0V5.25a.75.75 0 0 0-.75-.75h-1.87a.75.75 0 0 1-.75-.75m-8.38 8.38c.41 0 .75.34.75.75v1.87c0 .41.34.75.75.75h1.87a.75.75 0 0 1 0 1.5H5.25C4.01 17 3 16 3 14.75v-1.87c0-.41.34-.75.75-.75m12.5 0c.41 0 .75.34.75.75v1.87c0 1.24-1 2.25-2.25 2.25h-1.87a.75.75 0 0 1 0-1.5h1.87c.41 0 .75-.34.75-.75v-1.87c0-.41.34-.75.75-.75",
        "Fewer animations" or "Usual animations"=>"F1 M2 10a8 8 0 1 1 16 0 8 8 0 0 1-16 0m6-2.17v4.34c0 .57.63.94 1.13.65l4.12-2.39a.5.5 0 0 0 0-.86L9.13 7.18A.75.75 0 0 0 8 7.83",
        "Power saving" or "Maximum beauty" or "Speed: auto"=>"F1 M10 2a8 8 0 0 1 5.52 13.8.75.75 0 0 1-1.04-1.1 6.5 6.5 0 0 0 1.94-3.7h-1.17a.75.75 0 0 1 0-1.5h1.23a6.5 6.5 0 0 0-5.73-5.96v1.27c0 .4-.36.69-.75.69-.4 0-.75-.3-.75-.69V3.54A6.5 6.5 0 0 0 5.97 4.9l.8.82a.75.75 0 0 1-1.05 1.06l-.81-.82A6.5 6.5 0 0 0 3.52 9.5h1.3a.75.75 0 0 1 0 1.5H3.58c.2 1.34.82 2.54 1.71 3.48l.23.23.05.05a.75.75 0 0 1-1.09 1.03A8 8 0 0 1 10 2m3.2 4.1a.5.5 0 0 1 .74.64l-.01.01-.02.04-.08.14a195 195 0 0 1-2.1 3.64l-.37.6q-.15.24-.3.39a1.5 1.5 0 0 1-2.12-2.12c.12-.12.46-.4.86-.72a153 153 0 0 1 3.23-2.5q.08-.05.12-.09l.04-.02",
        _=>"F1 M7.4 12.8a1.04 1.04 0 0 0 1.59-.51l.45-1.37a2.3 2.3 0 0 1 1.47-1.48l1.4-.45A1.04 1.04 0 0 0 12.25 7l-1.37-.45A2.3 2.3 0 0 1 9.4 5.08L8.95 3.7a1 1 0 0 0-.82-.68 1.04 1.04 0 0 0-1.15.7l-.46 1.4a2.3 2.3 0 0 1-1.44 1.45L3.7 7a1.04 1.04 0 0 0 .02 1.97l1.37.45a2.3 2.3 0 0 1 1.48 1.48l.46 1.4q.1.3.38.5m6.14 4.05a.8.8 0 0 0 1.22-.4l.25-.76a1.1 1.1 0 0 1 .68-.68l.77-.25a.8.8 0 0 0-.02-1.52l-.77-.25a1.1 1.1 0 0 1-.68-.68l-.25-.77a.8.8 0 0 0-1.52.01l-.24.76a1.1 1.1 0 0 1-.67.68l-.77.25a.8.8 0 0 0 0 1.52l.77.25a1.1 1.1 0 0 1 .68.68l.25.77q.09.25.3.4"
    };

    private static ControlTemplate BareButtonTemplate()
    {
        var template=new ControlTemplate(typeof(Button));
        template.VisualTree=new FrameworkElementFactory(typeof(ContentPresenter));
        return template;
    }

    private string RuleSummary(LocalModeRule rule)
    {
        string what=rule.Action switch
        {
            "Audio"=>Localization.Text("Apply audio profile"),"VideoOn"=>Localization.Text("Cinema mode on"),"VideoOff"=>Localization.Text("Cinema mode off"),
            _=>Localization.Format("Profile \u201c{0}\u201d",Localization.Text(ProfileName(ModeProfile.Ids.Contains(rule.Target)?rule.Target:"Normal")))
        };
        string when=rule.StartTime==rule.EndTime?Localization.Text("All day"):rule.StartTime+"\u2013"+rule.EndTime;
        return when+" \u00B7 "+what;
    }

    private FrameworkElement RuleLine(LocalModeRule rule)
    {
        var enabled=RuleSwitch(rule);
        var edit=PagePill("Edit rule",()=>{ruleShown=rule.Id;Navigate(current);});edit.Content=Localization.Text("Change¦rule");edit.Margin=new(0,0,10,0);
        var controls=new StackPanel{Orientation=Orientation.Horizontal,Children={edit,enabled}};
        // Mockup mk35-34-bit: a small picture tells a day rule from an evening one; each closed rule is a card of its own.
        var line=CardRow(RowLayout(RowHeading(RuleBadge(rule),RowTitle(rule.Name),RuleSummary(rule)),controls));
        return new Border{CornerRadius=new(12),Padding=new(14,0,14,0),Margin=new(0,0,0,6),Background=SettingsTheme.CardRaised,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1),Child=line};
    }

    private static FrameworkElement RuleBadge(LocalModeRule rule)
        =>RowBadge(TimeSpan.TryParse(rule.StartTime,CultureInfo.InvariantCulture,out var start)&&start.Hours>=17?"Evening rule¦profiles":"Day rule¦profiles");

    private CheckBox RuleSwitch(LocalModeRule rule)
    {
        var enabled=GeneralSwitch(rule.Enabled,on=>rule.Enabled=on);
        UI.LocalizedName(enabled,"Rule enabled");enabled.IsEnabled=LocalRulePolicy.Valid(rule);
        return enabled;
    }

    private FrameworkElement RuleEditor(LocalModeRule rule)
    {
        var s=Draft;
        Border Line(string name,FrameworkElement control)
        {
            var label=UI.Caption(name,13,SettingsTheme.Bone);label.VerticalAlignment=VerticalAlignment.Center;
            var row=CardRow(RowLayout(label,control,inset:0));row.Padding=new(2,5,0,5);return row;
        }

        var name=UI.Input("Rule name",rule.Name);name.MaxLength=60;name.MinWidth=200;
        name.LostKeyboardFocus+=(_,_)=>{if(name.Text==rule.Name)return;rule.Name=name.Text;Save();};
        var delete=PagePill("Delete rule",()=>{Draft.LocalModeRules.Remove(rule);ruleShown="";Save();Navigate(current);});
        delete.Content=Localization.Text("Delete");delete.Margin=new(0,0,10,0);
        var head=new DockPanel();var badge=RuleBadge(rule);badge.Margin=new(0,0,12,0);DockPanel.SetDock(badge,Dock.Left);head.Children.Add(badge);head.Children.Add(name);
        var top=CardRow(RowLayout(head,new StackPanel{Orientation=Orientation.Horizontal,Children={delete,RuleSwitch(rule)}}));

        // Program in front: any, the chosen one, or another file from the disk.
        bool chosen=rule.ForegroundPath.Length>0;
        var programs=chosen?new[]{"Any¦program",Path.GetFileNameWithoutExtension(rule.ForegroundPath),"Choose application\u2026"}:new[]{"Any¦program","Choose application\u2026"};
        var program=new ComboBox{ItemsSource=programs.Select(Localization.Text).ToArray(),SelectedIndex=chosen?1:0,MinWidth=200};
        UI.LocalizedName(program,"Application path");
        program.SelectionChanged+=(_,_)=>
        {
            if(program.SelectedIndex==0)rule.ForegroundPath="";
            else if(program.SelectedIndex==programs.Length-1)
            {
                var picker=new OpenFileDialog{Filter=Localization.Text("Applications")+"|*.exe",Title=Localization.Text("Choose application"),CheckFileExists=true};
                if(picker.ShowDialog(this)==true)rule.ForegroundPath=picker.FileName;
            }
            else return;
            Save();Navigate(current);
        };

        TextBox Time(string label,string value,Action<string> change)
        {
            var box=UI.Input(label,value);box.MaxLength=5;box.Width=72;box.TextAlignment=TextAlignment.Center;
            box.LostKeyboardFocus+=(_,_)=>{if(box.Text==value)return;change(box.Text);if(!LocalRulePolicy.Valid(rule))rule.Enabled=false;Save();Navigate(current);};
            return box;
        }
        var times=new StackPanel{Orientation=Orientation.Horizontal,Children=
        {
            Time("From time",rule.StartTime,value=>rule.StartTime=value),
            new TextBlock{Text="\u2013",Foreground=SettingsTheme.Quiet,Margin=new(8,0,8,0),VerticalAlignment=VerticalAlignment.Center},
            Time("Until time",rule.EndTime,value=>rule.EndTime=value)
        }};

        var power=StartChoice("Power condition",["Any¦power","Plugged in¦power","On battery¦power"],Math.Max(0,Array.IndexOf(new[]{"Any","AC","Battery"},rule.Power)),index=>rule.Power=new[]{"Any","AC","Battery"}[index]);

        string[] actions=["Profile","Audio","VideoOn","VideoOff"];
        var action=new ComboBox{ItemsSource=new[]{"Turn on a profile","Apply audio profile","Cinema mode on","Cinema mode off"}.Select(Localization.Text).ToArray(),SelectedIndex=Array.IndexOf(actions,rule.Action),MinWidth=170};
        UI.LocalizedName(action,"Rule action");action.Margin=new(0);action.Height=34;
        action.SelectionChanged+=(_,_)=>
        {
            if(action.SelectedIndex<0)return;
            rule.Action=actions[action.SelectedIndex];rule.Target=rule.Action=="Audio"?s.LocalAudioProfiles.FirstOrDefault()?.Id??"":"Work";
            Save();Navigate(current);
        };
        var doing=new StackPanel{Orientation=Orientation.Horizontal,Children={action}};
        if(rule.Action is "Profile" or "Audio")
        {
            bool sound=rule.Action=="Audio";
            var ids=sound?s.LocalAudioProfiles.Select(item=>item.Id).ToArray():ModeProfile.Ids;
            var labels=sound?s.LocalAudioProfiles.Select(item=>item.Name).ToArray():ModeProfile.Ids.Select(id=>Localization.Text(ProfileName(id))).ToArray();
            var target=new ComboBox{ItemsSource=labels,SelectedIndex=Array.IndexOf(ids,rule.Target),MinWidth=150,Height=34,Margin=new(8,0,0,0)};
            UI.LocalizedName(target,sound?"Audio profile":"Profile");
            target.SelectionChanged+=(_,_)=>{if(target.SelectedIndex<0)return;rule.Target=ids[target.SelectedIndex];Save();};
            doing.Children.Add(target);
        }

        var minutes=UI.Input("Cooldown seconds",(rule.CooldownSeconds/60.0).ToString("0.##",CultureInfo.CurrentCulture));
        minutes.Width=64;minutes.MaxLength=6;minutes.TextAlignment=TextAlignment.Center;
        minutes.LostKeyboardFocus+=(_,_)=>
        {
            if(!double.TryParse(minutes.Text,NumberStyles.Float,CultureInfo.CurrentCulture,out double value)||!double.IsFinite(value))return;
            int seconds=(int)Math.Clamp(Math.Round(value*60),30,86400);
            if(seconds==rule.CooldownSeconds)return;
            rule.CooldownSeconds=seconds;Save();
        };
        var every=new StackPanel{Orientation=Orientation.Horizontal,Children=
        {
            minutes,new TextBlock{Text=Localization.Text("minutes¦rule"),Foreground=SettingsTheme.Quiet,Margin=new(8,0,0,0),VerticalAlignment=VerticalAlignment.Center}
        }};

        var body=new StackPanel{Children={top,Line("Program in front",program),Line("Time¦rule",times),Line("Power¦rule",power),Line("What to do",doing),Line("Repeat no more often than",every)}};
        if(!LocalRulePolicy.Valid(rule))body.Children.Add(CardNote("Invalid application path or time. This rule is disabled."));
        return new Border{CornerRadius=new(12),Padding=new(14,4,14,4),Margin=new(0,0,0,6),Background=SettingsTheme.CardRaised,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1),Child=body};
    }
}
