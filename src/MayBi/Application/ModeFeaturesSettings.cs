using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace MayBi;

public sealed partial class Settings
{
    public string AdaptiveContrast {get;set;}="Auto";
    public double ManualContrastOpacity {get;set;}=.75;
    public bool ContextSuggestionsEnabled {get;set;}
    public bool ModeQuietNotifications {get;set;}
    public string ActiveModeProfile {get;set;}="";
    public List<ModeProfile> ModeProfiles {get;set;}=ModeProfile.Defaults();
    public ModeSnapshot? PreviousModeSnapshot {get;set;}
    public bool VideoModeEnabled {get;set;}
    public bool VideoHideSurfaces {get;set;}=true;
    public bool VideoQuietNotifications {get;set;}=true;
    public bool LocalRulesEnabled {get;set;}
    public DateTimeOffset? LocalRulesPausedUntil {get;set;}
    public List<LocalModeRule> LocalModeRules {get;set;}=new();
    public List<LocalAudioProfile> LocalAudioProfiles {get;set;}=new();
    public string PetBodyColor {get;set;}="#23262D";
    public bool PetEditorHat {get;set;}
    public string PetEditorMood {get;set;}="Calm";
    public bool PetEditorReduceMotion {get;set;}
    internal void NormalizeModeFeatures()
    {
        if(AdaptiveContrast is not ("Off" or "Auto" or "Strong" or "Manual"))AdaptiveContrast="Off";
        ManualContrastOpacity=double.IsFinite(ManualContrastOpacity)?Math.Clamp(ManualContrastOpacity,.2,1):.75;
        if(!ValidPetBodyColor(PetBodyColor))PetBodyColor="#23262D";
        if(PetEditorMood is not ("Calm" or "Happy")&&!(PetCharacter=="Spark"&&PetEditorMood=="Curious"))PetEditorMood="Calm";
        ModeProfiles=(ModeProfiles??new()).Where(p=>p!=null&&ModeProfile.Ids.Contains(p.Id)).DistinctBy(p=>p.Id).Take(ModeProfile.Ids.Length).ToList();
        foreach(var p in ModeProfile.Defaults())if(!ModeProfiles.Any(x=>x.Id==p.Id))ModeProfiles.Add(p);
        foreach(var p in ModeProfiles){p.Values??=new();p.Values.Normalize();p.Refresh();}
        PreviousModeSnapshot?.Normalize();
        if(!ModeProfile.Ids.Contains(ActiveModeProfile))ActiveModeProfile="";
        LocalModeRules=(LocalModeRules??new()).Where(r=>r!=null).Take(20).ToList();
        foreach(var r in LocalModeRules)r.Normalize();
        // Imported duplicate IDs must never merge independent cooldown histories.
        var ids=new HashSet<string>();foreach(var r in LocalModeRules)if(!ids.Add(r.Id)){r.Id=Guid.NewGuid().ToString("N");ids.Add(r.Id);}
        LocalAudioProfiles=(LocalAudioProfiles??new()).Where(p=>p!=null).Take(12).ToList();
        ids.Clear();foreach(var p in LocalAudioProfiles){p.Normalize();if(!ids.Add(p.Id)){p.Id=Guid.NewGuid().ToString("N");ids.Add(p.Id);}}
        // After a deleted profile or an import a rule may have nothing to turn on: it stays in the list, switched off.
        foreach(var r in LocalModeRules)if(!LocalRulePolicy.HasTarget(this,r))r.Enabled=false;
    }
    internal static bool ValidPetBodyColor(string? color)=>color is {Length:7}&&color[0]=='#'&&uint.TryParse(color.AsSpan(1),NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out _);
}

public sealed class ModeSnapshot
{
    public bool ReduceMotion {get;set;}
    public bool Quiet {get;set;}
    public bool HideFullscreen {get;set;}=true;
    public bool ClockSeconds {get;set;}
    public string AmbientMotion {get;set;}="Drift";
    public string Performance {get;set;}="Auto";
    public static ModeSnapshot Capture(Settings s)=>new(){ReduceMotion=s.ReduceMotion,Quiet=s.ModeQuietNotifications,HideFullscreen=s.HideFullscreen,ClockSeconds=s.ClockSeconds,AmbientMotion=s.AmbientMotion,Performance=s.Performance};
    public void Apply(Settings s){s.ReduceMotion=ReduceMotion;s.ModeQuietNotifications=Quiet;s.HideFullscreen=HideFullscreen;s.ClockSeconds=ClockSeconds;s.AmbientMotion=AmbientMotion;s.Performance=Performance;}
    internal void ApplyWithUndo(Settings s)
    {
        if(ReduceMotion==s.ReduceMotion&&Quiet==s.ModeQuietNotifications&&HideFullscreen==s.HideFullscreen&&ClockSeconds==s.ClockSeconds&&AmbientMotion==s.AmbientMotion&&Performance==s.Performance)return;
        s.PreviousModeSnapshot=Capture(s);Apply(s);
    }
    internal bool Same(ModeSnapshot other)=>ReduceMotion==other.ReduceMotion&&Quiet==other.Quiet&&HideFullscreen==other.HideFullscreen&&ClockSeconds==other.ClockSeconds&&AmbientMotion==other.AmbientMotion&&Performance==other.Performance;
    internal void Normalize(){if(AmbientMotion is not ("Still" or "Breathe" or "Drift"))AmbientMotion="Drift";if(Performance is not ("Auto" or "Hemat" or "Maksimal"))Performance="Auto";}
}
public sealed class ModeProfile
{
    public string Id {get;set;}="Work";
    public ModeSnapshot Values {get;set;}=new();
    // Which set of starting values this profile was saved with; 0 is the first one.
    public int Revision {get;set;}
    internal static readonly string[] Ids=["Normal","Work","Game","Rest"];
    // The profile that is on: the one turned on last, or "Normal" when there was none, and only while the settings really look like it.
    internal static string Active(Settings s)
    {
        string id=s.ActiveModeProfile.Length>0?s.ActiveModeProfile:"Normal";
        return s.ModeProfiles.FirstOrDefault(profile=>profile.Id==id)?.Values.Same(ModeSnapshot.Capture(s))==true?id:"";
    }
    // Turned on by hand once more (after an edit), the same profile keeps the way back to how things stood before it.
    // A rule runs unasked, so what it replaces can always be returned.
    internal void TurnOn(Settings s,bool manual=true)
    {
        var before=manual&&s.ActiveModeProfile==Id?s.PreviousModeSnapshot:null;
        Values.ApplyWithUndo(s);s.PreviousModeSnapshot=before??s.PreviousModeSnapshot;s.ActiveModeProfile=Id;
    }
    internal static List<ModeProfile> Defaults()=>new(){new(){Id="Normal",Revision=1},new(){Id="Work",Revision=1,Values=new(){AmbientMotion="Still",Quiet=true,ClockSeconds=true}},new(){Id="Game",Revision=1,Values=new(){AmbientMotion="Still",Quiet=true,ReduceMotion=true,Performance="Hemat"}},new(){Id="Rest",Revision=1,Values=new(){Performance="Maksimal"}}};
    // «Работа» and «Отдых» got new starting values (mockup mk35-34-bit). A profile still holding the old ones follows; an edited one stays.
    internal void Refresh()
    {
        if(Revision>=1)return;
        Revision=1;
        ModeSnapshot? old=Id switch{"Work"=>new(){AmbientMotion="Still"},"Rest"=>new(){AmbientMotion="Breathe",Quiet=true},_=>null};
        if(old!=null&&Values.Same(old))Values=Defaults().Single(profile=>profile.Id==Id).Values;
    }
}
public sealed class LocalAudioApp
{
    public string Path {get;set;}="";
    public double Volume {get;set;}=.5;
    public bool Muted {get;set;}
}
public sealed class LocalAudioProfile
{
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string Name {get;set;}="";
    public string OutputId {get;set;}="";
    public string OutputName {get;set;}="";
    public List<LocalAudioApp> Apps {get;set;}=new();
    internal void Normalize()
    {
        if(string.IsNullOrWhiteSpace(Id)||Id.Length>64)Id=Guid.NewGuid().ToString("N");Name=(Name??"").Trim();if(Name.Length>60)Name=Name[..60];
        OutputId=OutputId is {Length:<=1024}?OutputId:"";OutputName=OutputName is {Length:<=256}?OutputName:"";
        Apps=(Apps??new()).Where(a=>a!=null&&LocalRulePolicy.ExactPath(a.Path)).DistinctBy(a=>a.Path,StringComparer.OrdinalIgnoreCase).Take(40).ToList();
        foreach(var a in Apps)a.Volume=double.IsFinite(a.Volume)?Math.Clamp(a.Volume,0,1):.5;
    }
}
public sealed class LocalModeRule
{
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string Name {get;set;}="";
    public bool Enabled {get;set;}
    public string ForegroundPath {get;set;}="";
    public string StartTime {get;set;}="00:00";
    public string EndTime {get;set;}="00:00";
    public string Power {get;set;}="Any";
    public string Action {get;set;}="Profile";
    public string Target {get;set;}="Work";
    public int CooldownSeconds {get;set;}=300;
    internal void Normalize()
    {
        if(string.IsNullOrWhiteSpace(Id)||Id.Length>64)Id=Guid.NewGuid().ToString("N");Name=(Name??"").Trim();if(Name.Length>60)Name=Name[..60];
        ForegroundPath=(ForegroundPath??"").Trim();StartTime??="";EndTime??="";
        if(Power is not ("Any" or "AC" or "Battery"))Power="Any";
        if(Action is not ("Profile" or "Audio" or "VideoOn" or "VideoOff")){Action="Profile";Enabled=false;}
        Target=Target is {Length:<=64}?Target:"";CooldownSeconds=Math.Clamp(CooldownSeconds,30,86400);
        if(!LocalRulePolicy.Valid(this))Enabled=false;
    }
}
internal static class LocalRulePolicy
{
    internal static bool CanEvaluate(Settings s,DateTimeOffset now)=>s.LocalRulesEnabled&&!(s.LocalRulesPausedUntil>now);
    internal static bool ShouldFire(bool matched,bool previous,DateTimeOffset last,DateTimeOffset now,int cooldown)=>matched&&!previous&&(now-last).TotalSeconds>=Math.Max(30,cooldown);
    internal static LocalModeRule[] CollectRisingEdges(IEnumerable<LocalModeRule> rules,Dictionary<string,(bool Matched,DateTimeOffset Fired)> state,string foreground,DateTime localTime,string power,DateTimeOffset utc)
    {
        // Observe every condition before executing any action, even when an
        // earlier winner prevents lower-priority actions during this turn.
        var edges=new List<LocalModeRule>();
        foreach(var rule in rules)
        {
            var previous=state.GetValueOrDefault(rule.Id);
            bool match=Matches(rule,foreground,localTime,power);
            state[rule.Id]=(match,previous.Fired);
            if(ShouldFire(match,previous.Matched,previous.Fired,utc,rule.CooldownSeconds))edges.Add(rule);
        }
        return edges.ToArray();
    }
    internal static bool ExactPath(string? path)=>!string.IsNullOrWhiteSpace(path)&&path.Length<=32767&&System.IO.Path.IsPathFullyQualified(path)&&path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&path.IndexOfAny(['*','?','\0'])<0;
    internal static bool Time(string? value,out TimeSpan result)=>TimeSpan.TryParseExact(value,"hh\\:mm",CultureInfo.InvariantCulture,out result)&&result.TotalHours<24;
    internal static bool Valid(LocalModeRule r)=> (r.ForegroundPath.Length==0||ExactPath(r.ForegroundPath))&&Time(r.StartTime,out _)&&Time(r.EndTime,out _)&&r.Action is "Profile" or "Audio" or "VideoOn" or "VideoOff";
    internal static bool HasTarget(Settings s,LocalModeRule r)=>r.Action switch{"Profile"=>ModeProfile.Ids.Contains(r.Target),"Audio"=>s.LocalAudioProfiles.Any(p=>p.Id==r.Target),_=>true};
    // Only a ready rule can be switched on.
    internal static bool Ready(Settings s,LocalModeRule r)=>Valid(r)&&HasTarget(s,r);
    // Why a rule has nothing to turn on, or null when it has.
    internal static string? MissingTarget(Settings s,LocalModeRule r)=>HasTarget(s,r)?null:
        r.Action=="Audio"&&s.LocalAudioProfiles.Count==0?"Save an audio profile first.":"The chosen profile is gone. Choose another one.";
    internal static bool Matches(LocalModeRule r,string foreground,DateTime now,string power)
    {
        if(!r.Enabled||!Valid(r))return false;
        if(r.ForegroundPath.Length>0&&!string.Equals(r.ForegroundPath,foreground,StringComparison.OrdinalIgnoreCase))return false;
        if(r.Power!="Any"&&r.Power!=power)return false;
        Time(r.StartTime,out var start);Time(r.EndTime,out var end);var time=now.TimeOfDay;
        return start==end||start<end&&time>=start&&time<end||start>end&&(time>=start||time<end);
    }
}
