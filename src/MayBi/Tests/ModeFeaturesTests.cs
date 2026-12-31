using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows.Media;

namespace MayBi;

internal static class ModeFeaturesTests
{
    private static void ActiveProfile(Action<string,bool> check)
    {
        var s=new Settings();s.NormalizeModeFeatures();ModeProfile Of(string id)=>s.ModeProfiles.Single(p=>p.Id==id);
        Of("Normal").Values.Apply(s);bool usual=ModeProfile.Active(s)=="Normal";s.ClockSeconds=!s.ClockSeconds;
        check("The usual profile is on only while the settings look like it",usual&&ModeProfile.Active(s)=="");
        var before=ModeSnapshot.Capture(s);
        Of("Work").TurnOn(s);bool on=ModeProfile.Active(s)=="Work";
        Of("Rest").Values.Quiet=!Of("Rest").Values.Quiet;bool other=ModeProfile.Active(s)=="Work";
        Of("Work").Values.Quiet=!Of("Work").Values.Quiet;bool edited=ModeProfile.Active(s)=="";
        check("Editing the profile that is on offers to turn it on again, editing another one does not",on&&other&&edited);
        Of("Work").TurnOn(s);
        check("A profile turned on again after an edit still returns to how things stood before it",ModeProfile.Active(s)=="Work"&&s.ModeQuietNotifications==Of("Work").Values.Quiet&&s.PreviousModeSnapshot!.Same(before));
        s.ReduceMotion=!s.ReduceMotion;var changed=ModeSnapshot.Capture(s);bool off=ModeProfile.Active(s)=="";
        Of("Work").TurnOn(s,manual:false);
        check("Settings changed outside the profile turn it off, and a rule keeps them for the way back",off&&ModeProfile.Active(s)=="Work"&&s.PreviousModeSnapshot!.Same(changed));
        Of("Game").TurnOn(s);check("Another profile returns to the one before it",ModeProfile.Active(s)=="Game"&&s.PreviousModeSnapshot!.Same(Of("Work").Values));
    }
    private static void RuleTargets(Action<string,bool> check)
    {
        LocalModeRule Rule(string action,string target)=>new(){Name=action,Enabled=true,Action=action,Target=target};
        var s=new Settings{LocalModeRules=[Rule("Audio",""),Rule("Audio","elsewhere"),Rule("Profile","Elsewhere"),Rule("Profile","Game"),Rule("VideoOn","")]};s.NormalizeModeFeatures();
        check("An imported rule without an existing target stays in the list, switched off",s.LocalModeRules.Count==5&&s.LocalModeRules.Select(r=>r.Enabled).SequenceEqual(new[]{false,false,false,true,true}));
        check("A rule without a target cannot be switched on and says why",!LocalRulePolicy.Ready(s,s.LocalModeRules[0])&&LocalRulePolicy.MissingTarget(s,s.LocalModeRules[0])=="Save an audio profile first."
            &&LocalRulePolicy.MissingTarget(s,s.LocalModeRules[2])=="The chosen profile is gone. Choose another one."&&LocalRulePolicy.Ready(s,s.LocalModeRules[3])&&LocalRulePolicy.MissingTarget(s,s.LocalModeRules[4])==null);
        s=new Settings{LocalAudioProfiles=[new(){Id="desk",Name="Desk"},new(){Id="game",Name="Game"}],LocalModeRules=[Rule("Audio","desk"),Rule("Audio","game")]};s.NormalizeModeFeatures();
        bool both=s.LocalModeRules.All(r=>r.Enabled);s.LocalAudioProfiles.RemoveAt(0);s.NormalizeModeFeatures();
        check("Deleting an audio profile switches off only its own rules",both&&!s.LocalModeRules[0].Enabled&&s.LocalModeRules[0].Target=="desk"&&s.LocalModeRules[1].Enabled);
        s.LocalModeRules[0].Target="game";check("Another audio profile makes the rule ready again",LocalRulePolicy.Ready(s,s.LocalModeRules[0]));
        var arrived=SettingsPresetPolicy.Read(SettingsPresetPolicy.Capture(new Settings{LocalModeRules=[Rule("Audio","elsewhere")]}))!;
        check("A settings file cannot bring an enabled rule without its audio profile",arrived.LocalModeRules.Count==1&&!arrived.LocalModeRules[0].Enabled);
    }
    internal static void Run(Action<string,bool> check)
    {
        var s=new Settings();s.NormalizeModeFeatures();
        check("Adaptive contrast defaults to Auto while local actions remain opt-in",s.AdaptiveContrast=="Auto"&&!s.ContextSuggestionsEnabled&&!s.LocalRulesEnabled&&!s.VideoModeEnabled&&s.ModeProfiles.Count==4);
        var saved=new Settings{ModeProfiles=new(){new(){Id="Work",Values=new(){AmbientMotion="Still"}},new(){Id="Rest",Values=new(){AmbientMotion="Breathe",Quiet=true,ClockSeconds=true}}}};saved.NormalizeModeFeatures();
        var work=saved.ModeProfiles.Single(p=>p.Id=="Work").Values;var rest=saved.ModeProfiles.Single(p=>p.Id=="Rest").Values;
        check("Untouched Work follows the new starting values and an edited Rest stays",work.Quiet&&work.ClockSeconds&&rest.Quiet&&rest.AmbientMotion=="Breathe"&&rest.Performance=="Auto");
        work.Quiet=false;work.ClockSeconds=false;saved.NormalizeModeFeatures();
        check("A profile set back to the earlier values is not changed again",!saved.ModeProfiles.Single(p=>p.Id=="Work").Values.Quiet);
        var snapshot=ModeSnapshot.Capture(s);double width=s.Width,top=s.Top;string target=s.Shortcuts[0].Target;
        s.ModeProfiles.Single(p=>p.Id=="Game").Values.Apply(s);
        check("Game profile changes the declared behavior without changing geometry or shortcuts",s.ReduceMotion&&s.ModeQuietNotifications&&s.AmbientMotion=="Still"&&s.Performance=="Hemat"&&s.Width==width&&s.Top==top&&s.Shortcuts[0].Target==target);
        snapshot.Apply(s);check("Previous profile snapshot restores prior behavior",!s.ReduceMotion&&!s.ModeQuietNotifications&&s.Performance==snapshot.Performance);
        var game=s.ModeProfiles.Single(p=>p.Id=="Game").Values;
        game.ApplyWithUndo(s);var undo=s.PreviousModeSnapshot;
        game.ApplyWithUndo(s);
        check("Reapplying an unchanged profile keeps the original undo snapshot",undo!=null&&ReferenceEquals(undo,s.PreviousModeSnapshot)&&undo.Performance==snapshot.Performance);
        snapshot.Apply(s);
        var rule=new LocalModeRule{Enabled=true,ForegroundPath=@"C:\Apps\Editor.exe",StartTime="22:00",EndTime="07:00",Power="AC"};
        check("Rule matches exact app ignoring path case and midnight range",LocalRulePolicy.Matches(rule,@"c:\apps\EDITOR.exe",new DateTime(2026,1,1,23,30,0),"AC")&&LocalRulePolicy.Matches(rule,rule.ForegroundPath,new DateTime(2026,1,2,6,59,59),"AC"));
        check("Rule excludes end boundary, different app, power and daytime",!LocalRulePolicy.Matches(rule,rule.ForegroundPath,new DateTime(2026,1,2,7,0,0),"AC")&&!LocalRulePolicy.Matches(rule,@"C:\Other\Editor.exe",new DateTime(2026,1,1,23,0,0),"AC")&&!LocalRulePolicy.Matches(rule,rule.ForegroundPath,new DateTime(2026,1,1,23,0,0),"Battery")&&!LocalRulePolicy.Matches(rule,rule.ForegroundPath,new DateTime(2026,1,1,12,0,0),"AC"));
        check("Rules reject glob matching, executable arguments and non-executables",!LocalRulePolicy.ExactPath(@"C:\Apps\*.exe")&&!LocalRulePolicy.ExactPath(@"C:\Apps\Editor.exe --open")&&!LocalRulePolicy.ExactPath(@"C:\Apps\run.ps1")&&!LocalRulePolicy.ExactPath("Editor.exe"));
        rule.Action="Shell";rule.Normalize();check("Unknown imported actions are disabled and replaced by an allowlisted action",!rule.Enabled&&rule.Action=="Profile");
        rule.StartTime="25:00";rule.Enabled=true;rule.Normalize();check("Invalid imported time disables a rule",!rule.Enabled);
        var allDay=new LocalModeRule{Enabled=true};check("Equal rule times mean an all-day condition",LocalRulePolicy.Matches(allDay,"",new DateTime(2026,1,1,12,0,0),"Unknown"));
        var now=DateTimeOffset.UtcNow;
        check("Rule gate fires once on a rising edge and enforces cooldown",LocalRulePolicy.ShouldFire(true,false,now.AddMinutes(-10),now,300)&&!LocalRulePolicy.ShouldFire(true,true,now.AddMinutes(-10),now,300)&&!LocalRulePolicy.ShouldFire(true,false,now.AddSeconds(-40),now,300)&&!LocalRulePolicy.ShouldFire(false,false,now.AddMinutes(-10),now,300));
        var first=new LocalModeRule{Enabled=true,ForegroundPath=@"C:\Apps\Editor.exe",Action="VideoOn"};
        var later=new LocalModeRule{Enabled=true,ForegroundPath=first.ForegroundPath,Action="VideoOff"};
        var state=new Dictionary<string,(bool Matched,DateTimeOffset Fired)>();var local=new DateTime(2026,1,1,12,0,0);
        var simultaneous=LocalRulePolicy.CollectRisingEdges([first,later],state,first.ForegroundPath,local,"AC",now);
        state[first.Id]=(true,now);
        var sustained=LocalRulePolicy.CollectRisingEdges([first,later],state,first.ForegroundPath,local.AddMinutes(1),"AC",now.AddMinutes(1));
        LocalRulePolicy.CollectRisingEdges([first,later],state,"",local.AddMinutes(2),"AC",now.AddMinutes(2));
        var reentered=LocalRulePolicy.CollectRisingEdges([first,later],state,first.ForegroundPath,local.AddMinutes(10),"AC",now.AddMinutes(10));
        check("A lower-priority simultaneous rule cannot fire later without a new condition edge",simultaneous.SequenceEqual(new[]{first,later})&&sustained.Length==0&&reentered.SequenceEqual(new[]{first,later}));
        ActiveProfile(check);RuleTargets(check);
        s.LocalRulesEnabled=true;s.LocalRulesPausedUntil=now.AddMinutes(30);check("Manual override blocks automatic decisions until expiry",!LocalRulePolicy.CanEvaluate(s,now)&&LocalRulePolicy.CanEvaluate(s,now.AddMinutes(31)));s.LocalRulesEnabled=false;check("Master switch blocks automatic decisions",!LocalRulePolicy.CanEvaluate(s,now.AddDays(1)));
        s.LocalModeRules=Enumerable.Range(0,24).Select(_=>new LocalModeRule{Id="duplicate",CooldownSeconds=-1}).ToList();
        s.LocalAudioProfiles=[new(){Name="Audio",Apps=[new(){Path=@"C:\Apps\Editor.exe",Volume=double.NaN},new(){Path="script.ps1",Volume=1}]}];s.PetBodyColor="invalid";s.ManualContrastOpacity=double.NaN;s.NormalizeModeFeatures();
        check("Imported rules are bounded and have independent cooldown IDs",s.LocalModeRules.Count==20&&s.LocalModeRules.Select(r=>r.Id).Distinct().Count()==20&&s.LocalModeRules.All(r=>r.CooldownSeconds>=30));
        check("Audio profiles reject executable commands and bound invalid volume",s.LocalAudioProfiles[0].Apps.Count==1&&s.LocalAudioProfiles[0].Apps[0].Volume==.5&&s.PetBodyColor=="#23262D"&&s.ManualContrastOpacity==.75);
        check("Pet color validation accepts only six hexadecimal digits",Settings.ValidPetBodyColor("#123aBc")&&!Settings.ValidPetBodyColor("# 12345")&&!Settings.ValidPetBodyColor("#12345 ")&&!Settings.ValidPetBodyColor("#12345G"));
        s.PetBodyColor="#687B83";s.PetEditorHat=true;s.PetEditorMood="Happy";s.ContextSuggestionsEnabled=true;s.VideoModeEnabled=true;s.PreviousModeSnapshot=snapshot;s.LocalRulesPausedUntil=DateTimeOffset.UtcNow.AddMinutes(30);
        var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;restored.NormalizeModeFeatures();
        check("Mode, rule, audio, video and pet preferences persist together",restored.PetBodyColor=="#687B83"&&restored.PetEditorHat&&restored.PetEditorMood=="Happy"&&restored.ContextSuggestionsEnabled&&restored.VideoModeEnabled&&restored.PreviousModeSnapshot!=null&&restored.LocalAudioProfiles.Count==1&&restored.LocalRulesPausedUntil==s.LocalRulesPausedUntil);
        var material=new SolidColorBrush(Color.FromArgb(25,40,45,48));restored.AdaptiveContrast="Strong";var strong=ModeContrastMaterial.Apply(restored,material) as SolidColorBrush;
        check("Contrast only raises own material alpha and preserves its hue",strong!=null&&strong.Color.R==40&&strong.Color.G==45&&strong.Color.B==48&&(Accessibility.HighContrast||strong.Color.A>=224));
        restored.AdaptiveContrast="Off";check("Disabled contrast preserves the original material reference",ReferenceEquals(material,ModeContrastMaterial.Apply(restored,material)));
        restored.AdaptiveContrast="Auto";var lens=ModeContrastMaterial.Apply(restored,SurfaceMaterial.GlassLens);
        check("Auto contrast handles the real gradient glass lens and caches frozen paint",Accessibility.HighContrast||Motion.SimplifyEffects||lens is GradientBrush gradient&&gradient.GradientStops.All(stop=>stop.Color.A>=158)&&ReferenceEquals(lens,ModeContrastMaterial.Apply(restored,SurfaceMaterial.GlassLens)));
        check("Observed bright backdrop increases Auto opacity while missing samples use bounded fallback",ModeContrastMaterial.AutoMinimum(.9)>ModeContrastMaterial.AutoMinimum(.1)&&ModeContrastMaterial.AutoMinimum(null)==.62&&ModeContrastMaterial.AutoMinimum(double.NaN)==.62&&ModeContrastMaterial.AutoMinimum(100)<=.82+1e-9);
        restored.CollapsedSameColor=true;check("Auto contrast preserves explicitly selected custom material",ReferenceEquals(material,ModeContrastMaterial.Apply(restored,material,.9)));restored.CollapsedSameColor=null;restored.EcoMode=true;check("Auto contrast preserves material while power saving is enabled",ReferenceEquals(material,ModeContrastMaterial.Apply(restored,material,.9)));restored.EcoMode=false;
        restored.ModeQuietNotifications=true;restored.VideoModeEnabled=false;check("Profile quiet mode uses the existing notification delivery policy",NotificationPolicy.Quiet(restored,DateTimeOffset.UtcNow));
        restored.ModeQuietNotifications=false;restored.VideoModeEnabled=true;restored.VideoQuietNotifications=true;check("Cinema mode quiet setting uses the same notification delivery policy",NotificationPolicy.Quiet(restored,DateTimeOffset.UtcNow));
    }
}
