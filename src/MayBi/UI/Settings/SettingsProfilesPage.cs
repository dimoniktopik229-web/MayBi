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
            Row("Reduce motion","",Switch("Reduce motion",values.ReduceMotion,on=>values.ReduceMotion=on)),
            Row("Quiet notifications","",Switch("Quiet notifications",values.Quiet,on=>values.Quiet=on)),
            Row("Hide when a window is full screen","",Switch("Hide when a window is full screen",values.HideFullscreen,on=>values.HideFullscreen=on)),
            Row("Clock seconds","",Switch("Clock seconds",values.ClockSeconds,on=>values.ClockSeconds=on)),
            Row("Ambient motion","",Choice("Ambient motion",["Still","Breathe","Drift"],["None¦glow","Breathing¦glow","Smooth¦glow"],values.AmbientMotion,value=>values.AmbientMotion=value)),
            Row("Performance","",Choice("Performance",["Auto","Hemat","Maksimal"],["Auto","Power saving","Maximum"],values.Performance,value=>values.Performance=value)),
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
        page.Children.Add(CompactReset(()=>ResetPreferences(current),"category-reset"));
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
        var (icon,color)=profile.Id switch{"Work"=>("briefcase","#4A90E2"),"Game"=>("gamepad","#D0484C"),"Rest"=>("moon","#8B4FD6"),_=>("screen","#2A9D8F")};
        string notices=v.Quiet?"Quiet notifications":"Usual notifications";
        string glow=v.AmbientMotion switch{"Still"=>"The glow does not move","Breathe"=>"Breathing glow",_=>"Smooth glow"};
        string speed=v.Performance switch{"Hemat"=>"Power saving","Maksimal"=>"Maximum beauty",_=>"Speed: auto"};
        string[] facts=profile.Id switch
        {
            "Work"=>[notices,v.ClockSeconds?"Seconds on the clock":"Clock without seconds",glow],
            "Game"=>[v.HideFullscreen?"Hides on full screen":"Stays on full screen",v.ReduceMotion?"Fewer animations":"Usual animations",speed],
            _=>[notices,glow,speed]
        };
        var mark=Icons.Create(icon,18,Brushes.White);
        var head=new StackPanel{Orientation=Orientation.Horizontal,Children=
        {
            new Border{Width=36,Height=36,CornerRadius=new(10),Background=UI.Brush(color),Child=mark},
            new TextBlock{Text=Localization.Text(ProfileName(profile.Id)),FontSize=15,FontWeight=FontWeights.Bold,Foreground=SettingsTheme.Bone,VerticalAlignment=VerticalAlignment.Center,Margin=new(10,0,0,0)}
        }};
        var body=new StackPanel{Children={head}};
        foreach(string fact in facts){var line=UI.Caption(fact,12,SettingsTheme.Quiet);line.TextWrapping=TextWrapping.Wrap;line.Margin=new(0,body.Children.Count==1?10:4,0,0);body.Children.Add(line);}

        var foot=new Grid{Height=34,Margin=new(0,12,0,0)};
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
        return CardRow(RowLayout(RowHeading(new Border(),RowTitle(rule.Name),RuleSummary(rule)),controls));
    }

    private CheckBox RuleSwitch(LocalModeRule rule)
    {
        var enabled=GeneralSwitch(rule.Enabled,on=>rule.Enabled=on);
        UI.LocalizedName(enabled,"Rule enabled");enabled.IsEnabled=LocalRulePolicy.Valid(rule);
        return enabled;
    }

    private FrameworkElement RuleEditor(LocalModeRule rule)
    {
        var s=Draft;
        Border Line(string name,FrameworkElement control)=>CardRow(RowLayout(RowHeading(new Border(),UI.Caption(name,13,SettingsTheme.Bone),""),control));

        var name=UI.Input("Rule name",rule.Name);name.MaxLength=60;name.MinWidth=200;
        name.LostKeyboardFocus+=(_,_)=>{if(name.Text==rule.Name)return;rule.Name=name.Text;Save();};
        var delete=PagePill("Delete rule",()=>{Draft.LocalModeRules.Remove(rule);ruleShown="";Save();Navigate(current);});
        delete.Content=Localization.Text("Delete");delete.Margin=new(0,0,10,0);
        var top=CardRow(RowLayout(name,new StackPanel{Orientation=Orientation.Horizontal,Children={delete,RuleSwitch(rule)}}));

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
        UI.LocalizedName(action,"Rule action");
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
            var target=new ComboBox{ItemsSource=labels,SelectedIndex=Array.IndexOf(ids,rule.Target),MinWidth=150,Margin=new(8,0,0,0)};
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
