using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

namespace MayBi;

internal sealed partial class MayBiTools
{
    private readonly Dictionary<string,(bool Matched,DateTimeOffset Fired)> modeRuleState=new();
    private long modeMinute=-1;
    private IntPtr modeForeground;
    private string modeForegroundPath="",modeStatus="";
    private bool modeEvaluating;
    private bool modeRulesWereEnabled;
    private string modeProfileEditor="";
    internal static readonly (string Id,string Title,string Icon)[] ModeFeatureEntries=[("tools-contrast","Adaptive contrast","settings"),("tools-profiles","MayBi profiles","settings"),("tools-context","Context suggestions","settings"),("tools-audio-profiles","Audio profiles","volume"),("tools-video","Cinema mode","screen"),("tools-rules","Local automation rules","settings"),("tools-pet-editor","Pet editor","settings")];
    internal void InitializeModeFeatures()
    {
        App.Settings.NormalizeModeFeatures();
        App.Updated+=ModeClock;App.SettingsChanged+=ModeSettingsChanged;
        VisibilityCoordinator.For(App).Changed+=ModeForegroundChanged;
        if(!App.DiagnosticMode)SystemEvents.PowerModeChanged+=ModePowerChanged;
    }
    internal void DisposeModeFeatures()
    {
        App.Updated-=ModeClock;App.SettingsChanged-=ModeSettingsChanged;
        VisibilityCoordinator.For(App).Changed-=ModeForegroundChanged;
        if(!App.DiagnosticMode)SystemEvents.PowerModeChanged-=ModePowerChanged;
        modeRuleState.Clear();
    }
    private void ModeSettingsChanged()
    {
        bool enabled=App.Settings.LocalRulesEnabled;
        if(!enabled)modeRuleState.Clear();
        if(enabled&&!modeRulesWereEnabled){modeRulesWereEnabled=true;EvaluateModeRules();}
        modeRulesWereEnabled=enabled;
    }
    private void ModeClock()
    {
        if(!App.Settings.LocalRulesEnabled||App.DiagnosticMode)return;
        long minute=DateTimeOffset.Now.ToUnixTimeSeconds()/60;if(modeMinute==minute)return;modeMinute=minute;EvaluateModeRules();
    }
    private void ModePowerChanged(object sender,PowerModeChangedEventArgs e)
    {if(!App.Dispatcher.HasShutdownStarted)App.Dispatcher.BeginInvoke(()=>{if(!IsDisposed)EvaluateModeRules();});}
    private void ModeForegroundChanged(VisibilitySnapshot snapshot)
    {
        if(App.DiagnosticMode||!App.Settings.LocalRulesEnabled)return;
        if(modeForeground!=snapshot.RuleWindow)
        {
            modeForeground=snapshot.RuleWindow;modeForegroundPath="";
            if(modeForeground!=IntPtr.Zero){GetWindowThreadProcessId(modeForeground,out uint pid);modeForegroundPath=AudioMixer.LocalProcessImage(pid)??"";}
        }
        EvaluateModeRules();
    }
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
    private void ManualModeOverride()=>PauseRules(App.Settings);
    private static void PauseRules(Settings settings)=>settings.LocalRulesPausedUntil=DateTimeOffset.UtcNow.AddMinutes(30);
    private void EvaluateModeRules()
    {
        var s=App.Settings;var utc=DateTimeOffset.UtcNow;
        if(IsDisposed||modeEvaluating||App.DiagnosticMode||!LocalRulePolicy.CanEvaluate(s,utc))return;
        modeEvaluating=true;
        try
        {
            // The shared foreground coordinator supplies the HWND. Process paths
            // are queried only on a foreground transition, never on every tick.
            var current=VisibilityCoordinator.For(App).Current;
            if(modeForeground!=current.RuleWindow){modeForeground=current.RuleWindow;modeForegroundPath="";if(modeForeground!=IntPtr.Zero){GetWindowThreadProcessId(modeForeground,out uint pid);modeForegroundPath=AudioMixer.LocalProcessImage(pid)??"";}}
            string power=Forms.SystemInformation.PowerStatus.PowerLineStatus switch{Forms.PowerLineStatus.Online=>"AC",Forms.PowerLineStatus.Offline=>"Battery",_=>"Unknown"};
            foreach(var rule in LocalRulePolicy.CollectRisingEdges(s.LocalModeRules,modeRuleState,modeForegroundPath,DateTime.Now,power,utc))
            {
                bool applied=rule.Action switch{"Profile"=>ApplyModeProfile(rule.Target,false),"Audio"=>ApplyAudioProfile(rule.Target,false),"VideoOn"=>s.VideoModeEnabled||SetVideoMode(true,false),"VideoOff"=>!s.VideoModeEnabled||SetVideoMode(false,false),_=>false};
                modeRuleState[rule.Id]=(true,utc);
                modeStatus=Localization.Text(applied?"Rule applied":"Rule could not be applied")+": "+rule.Name;
                // One rule wins a decision turn; rule list order is explicit.
                if(applied){RecordLocalActivity("rule-applied");break;}
            }
        }
        finally{modeEvaluating=false;}
    }
    internal bool ApplyModeProfile(string id,bool manual=true)
    {
        var s=App.Settings;var profile=s.ModeProfiles.FirstOrDefault(p=>p.Id==id);if(profile==null)return false;
        profile.Values.ApplyWithUndo(s);s.ActiveModeProfile=id;
        if(manual)ManualModeOverride();App.ChangeSettings();modeStatus=Localization.Text("Profile applied")+": "+Localization.Text(id);RecordLocalActivity("profile-applied");RaiseChanged();return true;
    }
    internal bool SetVideoMode(bool enabled,bool manual=true)
    {
        var s=App.Settings;if(s.VideoModeEnabled==enabled)return false;
        s.VideoModeEnabled=enabled;if(manual)ManualModeOverride();App.ChangeSettings();RecordLocalActivity("video-mode-changed");RaiseChanged();return true;
    }
    private bool ApplyAudioProfile(string id,bool manual=true)=>
        App.Settings.LocalAudioProfiles.FirstOrDefault(p=>p.Id==id) is {} saved && ApplyAudioProfile(saved,manual);
    // The editor passes its own profile: in Settings it may be a draft that is not applied yet.
    private bool ApplyAudioProfile(LocalAudioProfile p,bool manual=true)
    {
        if(App.DiagnosticMode){modeStatus=Localization.Text("Audio changes are disabled in isolated diagnostics.");return false;}
        if(manual){ManualModeOverride();App.ChangeSettings();}
        int changed=0,failed=0,missing=0;var errors=new List<string>();
        if(p.OutputId.Length>0)
        {
            if(!App.Audio.Outputs().Any(o=>o.Id==p.OutputId)){failed++;errors.Add(Localization.Text("Preferred output is disconnected."));}
            else if(App.Audio.SetOutput(p.OutputId))changed++;else{failed++;errors.Add(App.Audio.LastError??Localization.Text("Output could not be changed."));}
        }
        var mixer=new AudioMixer();var live=mixer.Snapshot();
        foreach(var saved in p.Apps)
        {
            var sessions=live.Apps.Where(a=>string.Equals(a.ProcessPath,saved.Path,StringComparison.OrdinalIgnoreCase)).ToArray();
            if(sessions.Length==0){missing++;continue;}
            foreach(var app in sessions){var error=mixer.Set(app.Target,saved.Volume,saved.Muted);if(error==null)changed++;else{failed++;errors.Add(error);}}
        }
        modeStatus=Localization.Format("Audio: {0} changed · {1} failed · {2} inactive apps",changed,failed,missing);
        if(errors.Count>0)modeStatus+=" · "+string.Join("; ",errors.Take(3));if(changed>0)RecordLocalActivity("audio-profile-applied");RaiseChanged();return changed>0;
    }
    internal (string Route,string Title,string Reason)[] ContextSuggestions()
    {
        if(!App.Settings.ContextSuggestionsEnabled)return [];
        var result=new List<(string,string,string)>();
        if(captureRecorder?.IsRecording==true)result.Add(("tools-record","Recording controls","Recording is in progress"));
        var now=DateTimeOffset.UtcNow;
        if(App.Session.Timer.Remaining(now)>0||App.Session.Focus.Remaining(now)>0)result.Add(("tools-context-timers","Open timers","A timer is active"));
        if(App.Productivity.Shelf.Count>0)result.Add(("tools-phone","Send to phone","There are files on your shelf"));
        if(App.Media.Available&&App.Media.Playing)result.Add(("tools-video","Cinema mode","Media is playing"));
        return result.Take(3).ToArray();
    }
    internal FrameworkElement? ModeFeaturesPage(string id,ToolPageNavigation? navigation=null,bool settingsPresentation=false,Settings? draft=null,Action? stage=null)=>id switch
    {
        "tools-profiles"=>ModeProfilesPage(navigation,!settingsPresentation,draft,stage),"tools-contrast"=>ModeContrastPage(navigation,!settingsPresentation,draft,stage),"tools-context"=>ModeContextPage(draft,stage),"tools-video"=>ModeVideoPage(navigation,settingsPresentation,draft,stage),
        "tools-rules"=>ModeRulesPage(navigation,!settingsPresentation,draft,stage),"tools-audio-profiles"=>ModeAudioPage(navigation,!settingsPresentation,draft,stage),"tools-pet-editor"=>ModePetPage(navigation,settingsPresentation,draft,stage),"tools-context-timers"=>ModeTimersPage(),_=>null
    };
    private void ModeSave(Settings settings,Action? stage,bool dragged=false){settings.NormalizeModeFeatures();if(stage!=null){stage();return;}if(dragged)App.ChangeSettingsSoon();else App.ChangeSettings();RaiseChanged();}
    private static TextBlock ModeLabel(string text,bool muted=false)=>ToolText(Localization.Text(text),12,muted);
    private static CheckBox ModeCheck(string label,bool value,Action<bool> change)=>DesktopCheck(label,value,change);
    private static ComboBox ModeChoice(string name,string[] ids,string[] labels,string value,Action<string> change,bool authoredLabels=true)
    {var box=new ComboBox{ItemsSource=authoredLabels?labels.Select(Localization.Text).ToArray():labels,SelectedIndex=Array.IndexOf(ids,value),MinHeight=32,Margin=new(0,3,0,7)};UI.LocalizedName(box,name);box.SelectionChanged+=(_,_)=>{if(box.SelectedIndex>=0)change(ids[box.SelectedIndex]);};return box;}
    private static void ModeSlider(StackPanel panel,string caption,double value,double min,double max,Action<double> change,bool percentage=false,bool compact=false)
    {
        var label=ToolText(Localization.Text(caption)+" · "+Math.Round(percentage?value*100:value)+(percentage?" %":""));label.VerticalAlignment=VerticalAlignment.Center;
        var slider=new Slider{Minimum=min,Maximum=max,Value=value,TickFrequency=percentage ? .01 : 1,IsSnapToTickEnabled=true,Margin=new(0,3,0,9)};UI.LocalizedName(slider,caption);
        slider.ValueChanged+=(_,_)=>{label.Text=Localization.Text(caption)+" · "+Math.Round(percentage?slider.Value*100:slider.Value)+(percentage?" %":"");change(slider.Value);};panel.Children.Add(SecondaryRow(compact,2,150,label,slider));
    }
    private void ModeStatus(StackPanel p){if(modeStatus.Length>0)p.Children.Add(UI.Text(modeStatus,11,MayFinderAppearance.Muted));}
    private FrameworkElement ModeProfilesPage(ToolPageNavigation? navigation,bool compact,Settings? draft,Action? stage)
    {
        var s=draft??App.Settings;
        var p=new StackPanel();p.Children.Add(ModeLabel("Profiles only change effects, quiet notifications, clock seconds, fullscreen hiding and performance.",true));
        if(!ModeProfile.Ids.Contains(modeProfileEditor))modeProfileEditor=ModeProfile.Ids.Contains(s.ActiveModeProfile)?s.ActiveModeProfile:"Work";
        p.Children.Add(ModeLabel("Choose a profile to edit"));
        p.Children.Add(ModeChoice("Choose a profile to edit",ModeProfile.Ids,ModeProfile.Ids,modeProfileEditor,value=>{modeProfileEditor=value;Navigate(navigation,"tools-profiles");}));
        var profile=s.ModeProfiles.First(item=>item.Id==modeProfileEditor);var v=profile.Values;
        var group=new StackPanel{Margin=compact?new(0,3,0,4):new(0,5,0,7)};
        group.Children.Add(SecondaryRow(compact,
            ModeCheck("Reduce motion",v.ReduceMotion,x=>{v.ReduceMotion=x;ModeSave(s,stage);}),
            ModeCheck("Quiet notifications",v.Quiet,x=>{v.Quiet=x;ModeSave(s,stage);}),
            ModeCheck("Hide in fullscreen",v.HideFullscreen,x=>{v.HideFullscreen=x;ModeSave(s,stage);}),
            ModeCheck("Clock seconds",v.ClockSeconds,x=>{v.ClockSeconds=x;ModeSave(s,stage);})));
        group.Children.Add(SecondaryRow(compact,2,150,
            SecondaryField("Ambient motion",ModeChoice("Ambient motion",["Still","Breathe","Drift"],["No light movement","Breathing light","Drifting light"],v.AmbientMotion,x=>{v.AmbientMotion=x;ModeSave(s,stage);})),
            SecondaryField("Performance",ModeChoice("Performance",["Auto","Hemat","Maksimal"],["Auto","Power saving","Maximum"],v.Performance,x=>{v.Performance=x;ModeSave(s,stage);}))));
        group.Children.Add(SecondaryRow(compact,ToolButton("Apply profile",()=>{if(draft==null)ApplyModeProfile(profile.Id);else{profile.Values.ApplyWithUndo(s);s.ActiveModeProfile=profile.Id;PauseRules(s);ModeSave(s,stage);}Navigate(navigation,"tools-profiles");}),
            ToolButton("Save current settings to this profile",()=>{profile.Values=ModeSnapshot.Capture(s);ModeSave(s,stage);Navigate(navigation,"tools-profiles");})));p.Children.Add(group);
        if(s.PreviousModeSnapshot is {} previous)p.Children.Add(ToolButton("Restore previous settings",()=>{var current=ModeSnapshot.Capture(s);previous.Apply(s);s.PreviousModeSnapshot=current;s.ActiveModeProfile="";PauseRules(s);ModeSave(s,stage);Navigate(navigation,"tools-profiles");}));
        p.Children.Add(ModeLabel("Manual changes pause local rules for 30 minutes.",true));ModeStatus(p);return p;
    }
    private FrameworkElement ModeContrastPage(ToolPageNavigation? navigation,bool compact,Settings? draft,Action? stage)
    {
        var s=draft??App.Settings;
        var p=new StackPanel();p.Children.Add(ModeLabel("Auto checks a few pixels beside the island after foreground or reveal changes. No images are stored. Custom colors and power saving keep their material.",true));
        p.Children.Add(ModeLabel("Nearby pixels are an estimate. If sampling is unavailable, Auto uses a neutral material contrast fallback.",true));
        p.Children.Add(ModeChoice("Contrast",["Off","Auto","Strong","Manual"],["Off","Auto","More contrast","Manual"],s.AdaptiveContrast,v=>{s.AdaptiveContrast=v;ModeSave(s,stage);}));
        ModeSlider(p,"Minimum material opacity",s.ManualContrastOpacity,.2,1,v=>{s.ManualContrastOpacity=v;ModeSave(s,stage,true);},true,compact);return p;
    }
    private FrameworkElement ModeContextPage(Settings? draft,Action? stage)
    {
        var s=draft??App.Settings;
        var p=new StackPanel();var suggestions=new StackPanel();
        void Refresh(){suggestions.Children.Clear();foreach(var suggestion in ContextSuggestions())suggestions.Children.Add(ModeLabel(suggestion.Title));}
        p.Children.Add(ModeCheck("Show context suggestions",s.ContextSuggestionsEnabled,v=>{s.ContextSuggestionsEnabled=v;ModeSave(s,stage);Refresh();}));
        p.Children.Add(ModeLabel("Suggestions use MayBi's recording, timer, shelf and media state. Pinned tiles keep their order.",true));
        p.Children.Add(suggestions);Refresh();return p;
    }
    private FrameworkElement ModeVideoPage(ToolPageNavigation? navigation,bool settingsPresentation,Settings? draft,Action? stage)
    {
        var s=draft??App.Settings;
        var p=new StackPanel();p.Children.Add(ModeCheck("Cinema mode",s.VideoModeEnabled,v=>{if(draft==null)SetVideoMode(v);else{s.VideoModeEnabled=v;PauseRules(s);ModeSave(s,stage);}Navigate(navigation,"tools-video");}));
        p.Children.Add(ModeCheck("Hide MayBi surfaces during cinema mode",s.VideoHideSurfaces,v=>{s.VideoHideSurfaces=v;ModeSave(s,stage);}));
        p.Children.Add(ModeCheck("Quiet notifications during cinema mode",s.VideoQuietNotifications,v=>{s.VideoQuietNotifications=v;ModeSave(s,stage);}));
        p.Children.Add(ModeLabel("Move the pointer to the dock edge to reveal MayBi, then turn cinema mode off. Settings and dialogs remain available.",true));
        if(!settingsPresentation)p.Children.Add(ModeCheck("Hide MayBi in fullscreen applications",s.HideFullscreen,v=>{s.HideFullscreen=v;ModeSave(s,stage);}));
        p.Children.Add(ModeLabel("Fullscreen detection identifies a window, not whether it contains a video.",true));return p;
    }
    private FrameworkElement ModeRulesPage(ToolPageNavigation? navigation,bool compact,Settings? draft,Action? stage)
    {
        var s=draft??App.Settings;
        var p=new StackPanel();
        p.Children.Add(ModeCheck("Enable local rules",s.LocalRulesEnabled,v=>{s.LocalRulesEnabled=v;ModeSave(s,stage);}));
        p.Children.Add(ModeLabel("Rules run on a matching condition's rising edge. First matching rule wins. No scripts, commands, capture or network actions.",true));
        if(s.LocalRulesPausedUntil>DateTimeOffset.UtcNow){p.Children.Add(ModeLabel("Local rules are paused after a manual action.",true));p.Children.Add(ToolButton("Resume rules",()=>{s.LocalRulesPausedUntil=null;if(draft==null)modeRuleState.Clear();ModeSave(s,stage);if(draft==null)EvaluateModeRules();Navigate(navigation,"tools-rules");}));}
        foreach(var rule in s.LocalModeRules.ToArray())
        {
            var group=new StackPanel{Margin=compact?new(0,4,0,6):new(0,10,0,10)};
            var name=UI.Input("Rule name",rule.Name);name.MaxLength=60;name.LostKeyboardFocus+=(_,_)=>{rule.Name=name.Text;ModeSave(s,stage);};group.Children.Add(name);
            var enabled=ModeCheck("Rule enabled",rule.Enabled,v=>{if(rule.Enabled!=v){rule.Enabled=v;ModeSave(s,stage);}});
            var invalid=ModeLabel("Invalid application path or time. This rule is disabled.",true);
            void RefreshValidation(){bool valid=LocalRulePolicy.Valid(rule);enabled.IsEnabled=valid;enabled.IsChecked=rule.Enabled;invalid.Visibility=valid?Visibility.Collapsed:Visibility.Visible;}
            group.Children.Add(enabled);
            group.Children.Add(ModeLabel("Exact foreground application; empty means any app",true));
            var path=UI.Input("Application path",rule.ForegroundPath);path.LostKeyboardFocus+=(_,_)=>{rule.ForegroundPath=path.Text.Trim();ModeSave(s,stage);RefreshValidation();};group.Children.Add(path);
            group.Children.Add(ToolButton("Choose application…",()=>{using var lease=navigation?.SuspendForPicker();var picker=new OpenFileDialog{Filter=Localization.Text("Applications")+"|*.exe",Title=Localization.Text("Choose application"),CheckFileExists=true};if(picker.ShowDialog()==true&&navigation?.IsCurrent!=false){rule.ForegroundPath=picker.FileName;ModeSave(s,stage);Navigate(navigation,"tools-rules");}}));
            group.Children.Add(ModeLabel("Time range HH:mm; equal times mean all day",true));
            var start=UI.Input("From time",rule.StartTime);var end=UI.Input("Until time",rule.EndTime);start.MaxLength=end.MaxLength=5;
            void Times(){rule.StartTime=start.Text;rule.EndTime=end.Text;ModeSave(s,stage);RefreshValidation();}start.LostKeyboardFocus+=(_,_)=>Times();end.LostKeyboardFocus+=(_,_)=>Times();group.Children.Add(SecondaryRow(compact,2,88,start,end));
            var powerChoice=ModeChoice("Power condition",["Any","AC","Battery"],["Any power source","Connected to power","On battery"],rule.Power,v=>{rule.Power=v;ModeSave(s,stage);});
            var actionChoice=ModeChoice("Rule action",["Profile","Audio","VideoOn","VideoOff"],["Apply MayBi profile","Apply audio profile","Cinema mode on","Cinema mode off"],rule.Action,v=>{rule.Action=v;rule.Target=v=="Audio"?s.LocalAudioProfiles.FirstOrDefault()?.Id??"":"Work";ModeSave(s,stage);Navigate(navigation,"tools-rules");});
            group.Children.Add(compact?SecondaryRow(true,2,154,SecondaryField("Power condition",powerChoice),SecondaryField("Rule action",actionChoice)):SecondaryRow(false,powerChoice,actionChoice));
            if(rule.Action=="Profile")group.Children.Add(ModeChoice("Profile",ModeProfile.Ids,ModeProfile.Ids,rule.Target,v=>{rule.Target=v;ModeSave(s,stage);}));
            if(rule.Action=="Audio")
            {
                var profiles=s.LocalAudioProfiles.ToArray();
                if(profiles.Length>0)
                {
                    group.Children.Add(ModeLabel("Audio profile"));
                    var choice=ModeChoice("Audio profile",profiles.Select(x=>x.Id).ToArray(),profiles.Select(x=>x.Name).ToArray(),rule.Target,v=>{rule.Target=v;ModeSave(s,stage);},authoredLabels:false);
                    var unavailable=ModeLabel("Unavailable",true);
                    unavailable.Visibility=choice.SelectedIndex<0?Visibility.Visible:Visibility.Collapsed;
                    choice.SelectionChanged+=(_,_)=>unavailable.Visibility=choice.SelectedIndex<0?Visibility.Visible:Visibility.Collapsed;
                    group.Children.Add(unavailable);
                    group.Children.Add(choice);
                }
                else group.Children.Add(ModeLabel("Save an audio profile first.",true));
            }
            ModeSlider(group,"Cooldown seconds",rule.CooldownSeconds,30,Math.Max(3600,rule.CooldownSeconds),v=>{rule.CooldownSeconds=(int)v;ModeSave(s,stage,true);},compact:compact);
            group.Children.Add(invalid);RefreshValidation();
            group.Children.Add(ToolButton("Delete rule",()=>{s.LocalModeRules.Remove(rule);if(draft==null)modeRuleState.Remove(rule.Id);ModeSave(s,stage);Navigate(navigation,"tools-rules");}));p.Children.Add(group);
        }
        var add=ToolButton("Add rule",()=>{s.LocalModeRules.Add(new(){Name=Localization.Text("New rule")});ModeSave(s,stage);Navigate(navigation,"tools-rules");});add.IsEnabled=s.LocalModeRules.Count<20;p.Children.Add(add);ModeStatus(p);return p;
    }
    private FrameworkElement ModeAudioPage(ToolPageNavigation? navigation,bool compact,Settings? draft,Action? stage)
    {
        var s=draft??App.Settings;
        var p=new StackPanel();p.Children.Add(ModeLabel("Profiles apply volume and mute to active app sessions. The optional output changes the Windows default for all apps, not per-app routing.",true));
        var name=UI.Input("Audio profile name","");name.MaxLength=60;
        var outputs=App.DiagnosticMode?Array.Empty<AudioOutput>():App.Audio.Outputs().ToArray();
        var output=new ComboBox{ItemsSource=new[]{Localization.Text("Keep current default output")}.Concat(outputs.Select(o=>o.Name)).ToArray(),SelectedIndex=0,Margin=new(0,4,0,7),MinHeight=32};UI.LocalizedName(output,"Preferred global output");
        p.Children.Add(compact?SecondaryRow(true,2,154,SecondaryField("Audio profile name",name),SecondaryField("Preferred global output",output)):SecondaryRow(false,name,output));
        var save=ToolButton("Save current app volumes",()=>
        {
            if(string.IsNullOrWhiteSpace(name.Text))return;
            var profile=new LocalAudioProfile{Name=name.Text.Trim()};if(output.SelectedIndex>0){profile.OutputId=outputs[output.SelectedIndex-1].Id;profile.OutputName=outputs[output.SelectedIndex-1].Name;}
            if(!App.DiagnosticMode)profile.Apps=new AudioMixer().Snapshot().Apps.Where(a=>LocalRulePolicy.ExactPath(a.ProcessPath)).DistinctBy(a=>a.ProcessPath,StringComparer.OrdinalIgnoreCase).Select(a=>new LocalAudioApp{Path=a.ProcessPath!,Volume=a.Volume,Muted=a.Muted}).ToList();
            s.LocalAudioProfiles.Add(profile);ModeSave(s,stage);Navigate(navigation,"tools-audio-profiles");
        });save.IsEnabled=s.LocalAudioProfiles.Count<12&&!App.DiagnosticMode;p.Children.Add(save);
        foreach(var profile in s.LocalAudioProfiles.ToArray())
        {
            var group=new StackPanel{Margin=compact?new(0,5,0,4):new(0,12,0,7)};group.Children.Add(UI.Text(profile.Name,14,MayFinderAppearance.Ink));
            group.Children.Add(UI.Text(profile.OutputId.Length==0?Localization.Text("Keep current default output"):profile.OutputName,11,MayFinderAppearance.Muted));
            foreach(var app in profile.Apps.ToArray())
            {
                group.Children.Add(UI.Text(Path.GetFileNameWithoutExtension(app.Path),12,MayFinderAppearance.Ink));
                ModeSlider(group,"App volume",app.Volume,0,1,v=>{app.Volume=v;ModeSave(s,stage,true);},true,compact);
                group.Children.Add(SecondaryRow(compact,ModeCheck("Muted",app.Muted,v=>{app.Muted=v;ModeSave(s,stage);}),ToolButton("Remove app from profile",()=>{profile.Apps.Remove(app);ModeSave(s,stage);Navigate(navigation,"tools-audio-profiles");})));
            }
            group.Children.Add(SecondaryRow(compact,ToolButton("Apply audio profile",()=>{ApplyAudioProfile(profile);Navigate(navigation,"tools-audio-profiles");}),ToolButton("Delete audio profile",()=>{s.LocalAudioProfiles.Remove(profile);ModeSave(s,stage);Navigate(navigation,"tools-audio-profiles");})));p.Children.Add(group);
        }
        p.Children.Add(ModeLabel("Inactive apps are skipped. Refresh the saved profile after starting their audio. Disconnected outputs are reported without choosing a substitute.",true));ModeStatus(p);return p;
    }
    private FrameworkElement ModePetPage(ToolPageNavigation? navigation,bool settingsPresentation,Settings? draft,Action? stage)
    {
        var s=draft??App.Settings;
        var p=new StackPanel();
        var preview=new AssistantOrb{PreviewSettings=draft,Character=s.PetCharacter,Width=100,Height=100,PreviewMode=true,ReduceMotion=true,HorizontalAlignment=HorizontalAlignment.Left};p.Children.Add(preview);
        if(!settingsPresentation)p.Children.Add(ModeChoice("Pet character",PetCharacters.Ids,PetCharacters.Ids.Select(PetCharacters.Caption).ToArray(),s.PetCharacter,v=>{s.SelectPetCharacter(v);ModeSave(s,stage);Navigate(navigation,"tools-pet-editor");}));
        if(settingsPresentation)
        {
            void SyncPreview(){preview.Character=s.PetCharacter;preview.InvalidateVisual();}
            p.Loaded+=(_,_)=>{App.SettingsChanged-=SyncPreview;App.SettingsChanged+=SyncPreview;SyncPreview();};
            p.Unloaded+=(_,_)=>App.SettingsChanged-=SyncPreview;
        }
        bool spark=s.PetCharacter=="Spark";
        if(spark)
        {
            p.Children.Add(ModeCheck("Follow the cursor",s.PetSparkFollowPointer,v=>{s.PetSparkFollowPointer=v;ModeSave(s,stage);}));
            p.Children.Add(ModeCheck("Idle animation",s.PetSparkIdleMotion,v=>{s.PetSparkIdleMotion=v;ModeSave(s,stage);}));
        }
        else
        {
            var color=UI.Input("Pet body color",s.PetBodyColor);color.MaxLength=7;var validation=ModeLabel("",true);color.LostKeyboardFocus+=(_,_)=>{if(Settings.ValidPetBodyColor(color.Text)){s.PetBodyColor=color.Text;validation.Text="";ModeSave(s,stage);preview.InvalidateVisual();}else validation.Text=Localization.Text("Enter a color as #RRGGBB.");};p.Children.Add(color);p.Children.Add(validation);
            p.Children.Add(ModeCheck("Small hat",s.PetEditorHat,v=>{s.PetEditorHat=v;ModeSave(s,stage);preview.InvalidateVisual();}));
        }
        string[] moods=spark?["Calm","Happy","Curious"]:["Calm","Happy"];
        p.Children.Add(ModeChoice("Pet mood",moods,moods,s.PetEditorMood,v=>{s.PetEditorMood=v;ModeSave(s,stage);preview.InvalidateVisual();}));
        p.Children.Add(ModeCheck("Reduce pet motion",s.PetEditorReduceMotion,v=>{s.PetEditorReduceMotion=v;ModeSave(s,stage);}));
        p.Children.Add(ToolButton("Reset this pet",()=>{s.ResetCurrentPetPreferences();ModeSave(s,stage);Navigate(navigation,"tools-pet-editor");}));return p;
    }
    private FrameworkElement ModeTimersPage()
    {
        var p=new StackPanel();var timer=ModeLabel("");var focus=ModeLabel("");timer.VerticalAlignment=focus.VerticalAlignment=VerticalAlignment.Center;
        var buttons=new List<(Button Button,Countdown Countdown,string Title)>();
        void Refresh()
        {
            var now=DateTimeOffset.UtcNow;
            timer.Text=Localization.Text("Timer")+" · "+App.Session.Timer.Display(now);focus.Text=Localization.Text("Focus mode")+" · "+App.Session.Focus.Display(now);
            foreach(var entry in buttons)
            {
                string caption=Localization.Text(entry.Title)+" · "+Localization.Text(entry.Countdown.Running?"Pause":"Resume");
                if(!Equals(entry.Button.Content,caption)){entry.Button.Content=caption;UI.Named(entry.Button,caption);}
                entry.Button.IsEnabled=entry.Countdown.Remaining(now)>0;
            }
        }
        p.Loaded+=(_,_)=>{App.Updated+=Refresh;Refresh();};p.Unloaded+=(_,_)=>App.Updated-=Refresh;
        foreach(var entry in new[]{(Countdown:App.Session.Timer,Title:"Timer",Label:timer),(Countdown:App.Session.Focus,Title:"Focus mode",Label:focus)})
        {
            var countdown=entry.Countdown;
            var button=ToolButton("",()=>{var now=DateTimeOffset.UtcNow;if(countdown.Remaining(now)<=0)return;if(countdown.Running)countdown.Pause(now);else countdown.Resume(now);App.SaveSession();Refresh();},authored:false);
            buttons.Add((button,countdown,entry.Title));p.Children.Add(SecondaryRow(true,entry.Label,button));
        }
        Refresh();return p;
    }
}
