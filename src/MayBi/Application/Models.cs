using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MayBi;

public sealed class WidgetSetting
{
    public string Id { get; set; } = "";
    public bool Enabled { get; set; } = true;
}
public sealed class Shortcut
{
    public string Name { get; set; } = "";
    public string Target { get; set; } = "";
    public string? AppId { get; set; }
    // Name of the folder this pin sits in on Start; empty means it stands on its own.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Folder { get; set; }
}
public sealed partial class Settings
{
    public string NotificationDelivery {get;set;}="Notch";
    public bool NotifyTimer {get;set;}=true;
    public bool NotifyFocus {get;set;}=true;
    public bool NotifyDownloads {get;set;}=true;
    public bool NotifyUpdates {get;set;}=true;
    public bool NotifyFailures {get;set;}=true;
    public bool NotifyEvents {get;set;}=true;
    // How an arriving alert looks (Glow, Calm, Line) and where each kind appears (Island, Card, Nowhere).
    public string NoticeLook {get;set;}="Glow";
    public Dictionary<string,string> NoticePlaces {get;set;}=new(StringComparer.Ordinal);
    // Programs with a place of their own: Island, Card or List.
    public Dictionary<string,string> ExternalNotificationPlaces {get;set;}=new(StringComparer.Ordinal);
    // Several alerts at once: "Stack" shows that others wait, "Queue" brings them one after another.
    public string NoticeQueue {get;set;}="Stack";
    // Alerts other apps show in Windows (Claude, Telegram, ...). Off until the person turns it on.
    public bool ExternalNotifications {get;set;}
    public bool ExternalNotificationPopup {get;set;}=true;
    public bool ExternalNotificationText {get;set;}=true;
    public bool ExternalNotificationQuietHours {get;set;}
    public List<string> ExternalNotificationMuted {get;set;}=new();
    public string Preset { get; set; } = "Mac";
    public double Width { get; set; } = 228;
    public double Height { get; set; } = 32;
    public double Radius { get; set; } = 16;
    public bool CompactLayout { get; set; } = true;
    // Independent of Clock/Battery widgets and their closed/hover presentations.
    public bool StatusTabEnabled { get; set; } = true;
    public bool HoverPeek { get; set; } = true;
    public bool DropReveal { get; set; } = true;
    public bool DetachablePreviews { get; set; } = true;
    public bool CoverGestures { get; set; } = true;
    public bool GlassStyle { get; set; } = true;
    public string SettingsMaterial { get; set; } = "";
    internal const double MinSettingsContentScale=.65, MaxSettingsContentScale=1.50;
    public double SettingsContentScale { get; set; } = 1.0;
    public int SettingsWindowTransparency { get; set; }
    public bool SettingsWheelZoom { get; set; } = true;
    public string SettingsRowDensity { get; set; } = "Normal";
    // Settings opens in essentials mode; this reveals every section and detailed help.
    public bool SettingsShowAll { get; set; }
    public bool LiveActivity { get; set; } = true;
    public string ClosedMediaIcon { get; set; }="Waveform";
    public string ClosedMediaContent { get; set; }="Title";
    public bool ReactiveFeedback { get; set; } = true;
    public bool SmartActivities { get; set; } = true;
    public bool AlbumAccent { get; set; } = false;
    // The blurred cover itself behind the opened player; it wins over AlbumAccent.
    public bool AlbumCoverBackdrop { get; set; } = false;
    public bool TwoStageHover { get; set; } = false;
    public double PanelWidth { get; set; }=384;
    public double PanelMaxHeight { get; set; }=408;
    public double PanelPadding { get; set; }=32;
    public double PanelScale { get; set; }=1;
    public double SectionGap { get; set; }=18;
    public double HoverWidth { get; set; }=350;
    public double HoverHeight { get; set; }=192;
    public int HoverDelayMs { get; set; }=180;
    public int HoverDetailDelayMs { get; set; }=550;
    public double SwipeDistance { get; set; }=48;
    public double GlassStrength { get; set; }=1;
    public bool Clock24Hour { get; set; }=true;
    public bool ClockSeconds { get; set; }
    public bool ShowDate { get; set; }=true;
    public bool MonitorNetwork { get; set; }=true;
    public bool MonitorStorage { get; set; }=true;
    public bool MonitorProcesses { get; set; }=true;
    public List<WidgetSetting> HoverViews { get; set; }=new[]{"media","timer","focus","calendar","notes","files","system"}.Select(id=>new WidgetSetting{Id=id,Enabled=id!="system"}).ToList();
    public bool ClipboardHistory { get; set; }
    public List<WidgetSetting> Tools {get;set;}=ToolNames.Keys.Select(id=>new WidgetSetting{Id=id}).ToList();
    public static readonly Dictionary<string,string> ToolNames=new(){["files"]="File shelf",["notes"]="Notes",["tasks"]="Tasks",["clips"]="Clipboard",["calendar"]="Calendar",["awake"]="Keep awake",["links"]="Clean links",["power"]="Power plan",["weather"]="Weather"};
    public bool ToolEnabled(string id)=>Widgets.FirstOrDefault(t=>t.Id==id)?.Enabled ?? (Widgets.Any(w=>w.Id=="tools" && w.Enabled) && Tools.Any(t=>t.Id==id && t.Enabled));
    public string Performance { get; set; } = "Auto";
    public string WheelAction { get; set; } = "volume";
    public string MiddleAction { get; set; } = "toggle";
    public int VolumeStep { get; set; } = 2;
    public bool HotkeyEnabled { get; set; } = true;
    public string HotkeyKey { get; set; } = "I";
    public string HotkeyModifiers { get; set; } = "Ctrl+Alt";
    public double Horizontal { get; set; } = 50;
    public double Top { get; set; } = 0;
    public string Monitor { get; set; } = "";
    public string DisplayMode {get;set;}="";
    public string Background { get; set; } = "#000000";
    public string Accent { get; set; } = "#FFFFFF";
    public string ControlFill { get; set; } = "#16171B";
    public string ControlBorder { get; set; } = "#303238";
    public string SelectionFill { get; set; } = "#34373E";
    public bool PanelSwipe { get; set; } = true;
    public double Opacity { get; set; } = 1;
    public double AnimationMs { get; set; } = 420;
    public bool ReduceMotion { get; set; }
    public bool HideFullscreen { get; set; } = true;
    public bool HideMaximized { get; set; }
    public bool AlwaysTucked {get;set;}
    public double TuckEdge {get;set;}=6;
    public bool TuckHotkeyEnabled {get;set;}=true;
    public string TuckHotkeyKey {get;set;}="T";
    public string TuckHotkeyModifiers {get;set;}="Ctrl+Alt";
    public bool VisibilityHotkeyEnabled { get; set; }=true;
    public string VisibilityHotkeyKey { get; set; }="H";
    public string VisibilityHotkeyModifiers { get; set; }="Ctrl+Alt";
    public string CategoryStyle { get; set; }="Dots";
    // Separate key preserves migration of the removed legacy category preference.
    public string PanelNavigationStyle { get; set; }="Dots";
    // One-time switch of saved profiles to page icons with the island redesign.
    public bool NavigationIconsOffered { get; set; }
    // One-time move to the redesigned island: the hover card opens as the full mini player and cover colours start off.
    public bool IslandRedesignApplied { get; set; }
    public string LaunchStyle { get; set; }="IconsLabels";
    public bool BoldMediaTitle { get; set; }=true;
    public bool BoldHeadings { get; set; }=true;
    public bool WaveformIdleMotion { get; set; }=true;
    public bool VolumeFeedback { get; set; }=true;
    // Volume appears in the closed island itself; the styles below are for when the island is busy or off.
    public bool VolumeInIsland { get; set; }=true;
    public string VolumeIndicatorStyle { get; set; }="Seam";
    public bool ReplaceSystemVolumeKeys { get; set; }
    public bool BrightnessFeedback { get; set; }=true;
    // The name of the new output device on the closed island, for example after connecting headphones.
    public bool DeviceFeedback { get; set; }=true;
    // Volume and brightness on the closed island: Line, Middle, Fill or Ticks.
    public string IslandVolumeLook { get; set; }="Line";
    public List<string> RecentColors { get; set; }=new();
    public bool AutoCheckUpdates { get; set; }
    public bool AutoStart { get; set; }
    public string StartupMode { get; set; } = "StartupFolder";
    public int FocusMinutes { get; set; } = 25;
    public int BreakMinutes { get; set; } = 5;
    public List<WidgetSetting> Widgets { get; set; } = Defaults();
    public List<Shortcut> Shortcuts { get; set; } = new()
    {
        new() { Name = "Explorer", Target = "explorer.exe" },
        new() { Name = "Settings", Target = "ms-settings:" }
    };
    public static readonly Dictionary<string,string> Names = new()
    {
        ["voice"]="May Ai voice", ["media"]="Media", ["volume"]="Volume", ["timer"]="Timer", ["stopwatch"]="Stopwatch", ["focus"]="Focus mode",
        ["clock"]="Clock & date", ["system"]="System monitor", ["battery"]="Battery", ["shortcuts"]="Shortcuts",["tools"]="Everyday tools",
        ["files"]="File shelf",["notes"]="Notes",["tasks"]="Tasks",["clips"]="Clipboard",["calendar"]="Calendar",["awake"]="Keep awake",["links"]="Clean links",["power"]="Power plan",["weather"]="Weather",["quick-access"]="Quick access"
    };
    public static List<WidgetSetting> Defaults() => Names.Keys.Where(id=>id!="tools").Select(id => new WidgetSetting { Id=id,Enabled=id is not ("stopwatch" or "voice" or "power") }).ToList();
    public void Normalize()
    {
        HomePinnedSettings=HomePinRegistry.Normalize(HomePinnedSettings);
        NormalizePresetSchedule();
        NormalizeTrackColors();
        NormalizeIslandStyle();
        NormalizeLocalMedia();
        NormalizeNativeRunDialog();
        NormalizeNativeSettingsStyler();
        NormalizeSteamExplorerSettings();
        StartupMode=StartupTransition.Normalize(StartupMode);
        // Imported preferences cannot enable the upstream updater in this fork.
        AutoCheckUpdates=false;AutoDownloadUpdates=false;
        MayBi.MayFinderLayout.Normalize(this);if(MayFinderStyle is not ("Glass" or "Dark" or "Light" or "System"))MayFinderStyle="Glass";
        NormalizeActivityTools();NormalizeDesktopTools();NormalizePetCharacter();CaptureRecordingFps=MayBi.CapturePresets.Rate(CaptureRecordingFps);CaptureRecordingCountdown=CountdownSeconds(CaptureRecordingCountdown);CaptureRecordingFolder??="";CaptureOcrLanguage=string.IsNullOrWhiteSpace(CaptureOcrLanguage)?"auto":CaptureOcrLanguage;NormalizeLanguageAccessibility();NormalizeStartMenu();NormalizeMonitoringPerformance();NormalizeGameBoost();NormalizeMonitoringPlacement();NormalizeWallpapers();NormalizeWallpaperRotation();NormalizeDesktopEffects();NormalizeCursors();NormalizeCursorTrail();NormalizeWindowMotion();NormalizeDockAttention();NormalizePrivacyDot();NormalizeMonitorSensors();NormalizeWindowPin();WindowZonePolicy.Normalize(this);NormalizeFocusDim();NormalizeFrameGlow();NormalizeClipboard();NormalizeLiquidGlass();NormalizeUiSounds();PetReactionChance=Math.Clamp(PetReactionChance,0,100);PetReactionCooldownSeconds=Math.Clamp(PetReactionCooldownSeconds,10,600);if(PowerTimerAppearance is not ("Auto" or "Liquid" or "Spring" or "Quiet"))PowerTimerAppearance="Auto";
        if(Array.IndexOf(SettingsBackdrop.Choices,SettingsMaterial)<0)SettingsMaterial="";
        SettingsContentScale=Clamp(SettingsContentScale,MinSettingsContentScale,MaxSettingsContentScale,1);
        SettingsWindowTransparency=Math.Clamp(SettingsWindowTransparency,0,40);
        SettingsRowDensity=SettingsRowDensity is "Spacious" or "Compact"?SettingsRowDensity:"Normal";
        if(NotificationDelivery is not ("Notch" or "Windows" or "Both" or "Off"))NotificationDelivery="Notch";
        NoticeLook=MayBi.NoticeLook.Normalize(NoticeLook);NoticePlaces=MayBi.NoticeLook.Places(NoticePlaces);ExternalNotificationPlaces=MayBi.NoticeLook.AppPlaces(ExternalNotificationPlaces);
        if(NoticeQueue!="Queue")NoticeQueue="Stack";
        ExternalNotificationMuted=(ExternalNotificationMuted??new()).Where(n=>!string.IsNullOrWhiteSpace(n)).Select(n=>n.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).TakeLast(1000).ToList();
        static double Clamp(double value,double min,double max,double fallback) => double.IsFinite(value) ? Math.Clamp(value,min,max) : fallback;
        TuckEdge=Clamp(TuckEdge,0,12,6);
        if(TuckHotkeyKey==null || TuckHotkeyKey.Length!=1 || TuckHotkeyKey[0]<'A' || TuckHotkeyKey[0]>'Z')TuckHotkeyKey="T";
        if(TuckHotkeyModifiers is not ("Ctrl+Alt" or "Ctrl+Shift" or "Alt+Shift"))TuckHotkeyModifiers="Ctrl+Alt";
        Width=ClampClosedWidth(Width);NormalizeDockClock();NormalizeAppearanceTheme(); Height=Clamp(Height,28,72,32); Radius=Clamp(Radius,0,40,16);
        Horizontal=Clamp(Horizontal,0,100,50); Top=Clamp(Top,0,3000,0); Opacity=Clamp(Opacity,.65,1,1);
        AnimationMs=Clamp(AnimationMs,0,600,420);
        PanelWidth=Clamp(PanelWidth,300,960,384);PanelMaxHeight=Clamp(PanelMaxHeight,240,1100,408);PanelPadding=Clamp(PanelPadding,16,40,32);PanelScale=Clamp(PanelScale,.85,1.25,1);SectionGap=Clamp(SectionGap,8,28,18);
        HoverWidth=Clamp(HoverWidth,300,760,350);HoverHeight=Clamp(HoverHeight,184,440,192);HoverDelayMs=Math.Clamp(HoverDelayMs,80,900);HoverDetailDelayMs=Math.Clamp(HoverDetailDelayMs,200,1200);SwipeDistance=Clamp(SwipeDistance,24,100,48);GlassStrength=Clamp(GlassStrength,0,1,1);GlassOpacity=GlassTransparency.Level(this);GlassTransparency.NormalizePalette(this);
        var hoverIds=HoverPagePolicy.Ids;HoverViews=(HoverViews??new()).Where(v=>v!=null && hoverIds.Contains(v.Id)).DistinctBy(v=>v.Id).ToList();foreach(var id in hoverIds)if(!HoverViews.Any(v=>v.Id==id))HoverViews.Add(new(){Id=id,Enabled=id is not ("system" or "clips" or "tasks" or "stopwatch")});
        Tools=(Tools??new()).Where(t=>t!=null && ToolNames.ContainsKey(t.Id)).DistinctBy(t=>t.Id).ToList();foreach(var id in ToolNames.Keys)if(!Tools.Any(t=>t.Id==id))Tools.Add(new(){Id=id});
        if(Performance is not ("Auto" or "Hemat" or "Maksimal"))Performance="Auto";
        if(WheelAction is not ("volume" or "pages" or "none"))WheelAction="volume";
        if(MiddleAction is not ("toggle" or "microphone" or "none"))MiddleAction="toggle";
        VolumeStep=Math.Clamp(VolumeStep,1,10);
        IslandVolumeLook=IslandFeedbackLook.Normalize(IslandVolumeLook);
        VolumeIndicatorStyle=VolumeIndicatorVisual.NormalizeStyle(VolumeIndicatorStyle);
        if(HotkeyKey==null || HotkeyKey.Length!=1 || HotkeyKey[0]<'A' || HotkeyKey[0]>'Z')HotkeyKey="I";
        if(HotkeyModifiers is not ("Ctrl+Alt" or "Ctrl+Shift" or "Alt+Shift"))HotkeyModifiers="Ctrl+Alt";
        if(VisibilityHotkeyKey==null || VisibilityHotkeyKey.Length!=1 || VisibilityHotkeyKey[0]<'A' || VisibilityHotkeyKey[0]>'Z')VisibilityHotkeyKey="H";
        if(VisibilityHotkeyModifiers is not ("Ctrl+Alt" or "Ctrl+Shift" or "Alt+Shift"))VisibilityHotkeyModifiers="Ctrl+Alt";
        if(ClosedMediaContent is not ("Title" or "Waveform" or "Lyrics" or "None"))ClosedMediaContent="Title";
        if(ClosedMediaIcon is not ("Waveform" or "Artwork" or "None"))ClosedMediaIcon="Waveform";
        CategoryStyle="Dots";
        PanelNavigationStyle=PanelNavigationPresentation.Normalize(PanelNavigationStyle);
        if(LaunchStyle is not ("IconsLabels" or "Icons" or "Text"))LaunchStyle="IconsLabels";
        RecentColors=(RecentColors??new()).Where(ValidColor).Distinct(StringComparer.OrdinalIgnoreCase).Take(8).ToList();
        FocusMinutes=Math.Clamp(FocusMinutes,1,240); BreakMinutes=Math.Clamp(BreakMinutes,1,120);
        if(Preset!="Mac" && Preset!="iPhone") Preset="iPhone";
        if(!ValidColor(Background)) Background="#000000";
        if(!ValidColor(Accent)) Accent="#FFFFFF";
        SurfaceAccents=ThemePalette.NormalizeOverrides(SurfaceAccents);
        if(!ValidColor(ControlFill))ControlFill="#16171B";
        if(!ValidColor(ControlBorder))ControlBorder="#303238";
        if(!ValidColor(SelectionFill))SelectionFill="#34373E";
        Widgets=(Widgets ?? new()).Where(w=>w!=null && Names.ContainsKey(w.Id)).DistinctBy(w=>w.Id).ToList();
        int legacy=Widgets.FindIndex(w=>w.Id=="tools");
        if(legacy>=0)
        {
            bool enabled=Widgets[legacy].Enabled;Widgets.RemoveAt(legacy);
            foreach(var tool in Tools)if(!Widgets.Any(w=>w.Id==tool.Id))Widgets.Insert(legacy++,new(){Id=tool.Id,Enabled=enabled && tool.Enabled});
        }
        foreach(var id in Names.Keys.Where(id=>id!="tools")) if(!Widgets.Any(w=>w.Id==id)) Widgets.Add(new(){Id=id,Enabled=id=="weather" || id is not ("stopwatch" or "voice" or "power") && !ToolNames.ContainsKey(id)});
        // Legacy availability also gates hover pages. Hiding a main-panel widget
        // must not remove an independently enabled hover page.
        foreach(var tool in Tools)tool.Enabled|=Widgets.Any(w=>w.Id==tool.Id && w.Enabled);
        ClipboardTemporaryMinutes=ProductivityService.TemporaryMinutes(ClipboardTemporaryMinutes);
        NormalizeQuickAccess();NormalizeMediaUx();NormalizePremium();NormalizeFlexible();NormalizeModeFeatures();NormalizePageBehaviors();NormalizeCaptureExpansion();NormalizeOrganizationFeatures();NormalizeCustomWidgets();NormalizeMayDock();NormalizeDockGenie();NormalizeDockCategories();NormalizeWindowsShell();AppearancePackPolicy.Normalize(this);
        Shortcuts=(Shortcuts ?? new()).Where(s=>s!=null && !string.IsNullOrWhiteSpace(s.Name) && !string.IsNullOrWhiteSpace(s.Target)).Take(40).ToList();
        Monitor ??= "";
        if(DisplayMode is not ("Primary" or "Selected" or "Follow"))DisplayMode=Monitor.Length>0?"Selected":"Primary";
    }
    public static bool ValidColor(string? value) => value!=null && System.Text.RegularExpressions.Regex.IsMatch(value,"^#[0-9a-fA-F]{6}$");
}

public sealed class Countdown
{
    [JsonIgnore] public Guid RunId { get; private set; }
    public DateTimeOffset? Deadline { get; set; }
    public double RemainingSeconds { get; set; }
    public double DurationSeconds { get; set; }
    public string Phase { get; set; } = "";
    [JsonIgnore] public bool Running => Deadline.HasValue;
    public double Remaining(DateTimeOffset now) => Math.Max(0,Deadline.HasValue ? (Deadline.Value-now).TotalSeconds : RemainingSeconds);
    public void Start(double seconds,DateTimeOffset now,string phase="",bool preserveRunId=false)
    { if(!preserveRunId)RunId=Guid.NewGuid();DurationSeconds=RemainingSeconds=Math.Max(1,seconds); Deadline=now.AddSeconds(RemainingSeconds); Phase=phase; }
    public double Progress(DateTimeOffset now) => Math.Clamp(1-Remaining(now)/Math.Max(1,DurationSeconds>0?DurationSeconds:RemainingSeconds),0,1);
    // Keep an elapsed deadline until Complete consumes it. A click arriving just
    // before the heartbeat must not hide the completion notification.
    public void Pause(DateTimeOffset now) { if(!Deadline.HasValue || now>=Deadline.Value)return; RemainingSeconds=Remaining(now); Deadline=null; }
    public void Resume(DateTimeOffset now) { if(!Deadline.HasValue && RemainingSeconds>0) Deadline=now.AddSeconds(RemainingSeconds); }
    public void Reset() { RunId=Guid.NewGuid();Deadline=null; RemainingSeconds=DurationSeconds=0; Phase=""; }
    public bool Complete(DateTimeOffset now)
    { if(!Deadline.HasValue || now<Deadline.Value) return false; Deadline=null; RemainingSeconds=0; return true; }
    public string Display(DateTimeOffset now)
    =>FormatSeconds(Remaining(now));
    internal static string FormatSeconds(double seconds)
    { var span=TimeSpan.FromSeconds(Math.Ceiling(seconds)); return span.TotalHours>=1 ? $"{(long)span.TotalHours}:{span.Minutes:00}:{span.Seconds:00}" : span.ToString(@"mm\:ss"); }
}
public sealed partial class SessionState
{
    public StopwatchState Stopwatch {get;set;}=new();
    public Countdown Timer { get; set; } = new();
    public Countdown Focus { get; set; } = new();
}
public sealed partial class Store
{
    public string DirectoryPath { get; }
    public string? Warning { get; private set; }
    private static readonly JsonSerializerOptions Options=new(){WriteIndented=true};
    public Store(string? path=null) : this(path,Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)) { }
    internal Store(string? path,string root)
    {
        // Never migrate another application's data into MayBi automatically.
        DirectoryPath=Path.GetFullPath(path??Path.Combine(root,"MayBi"));
        Directory.CreateDirectory(DirectoryPath);
        // A data folder that is a junction is used by its real path: creating a new file through
        // the link can fail with "already exists" on some setups, which stops MayBi at startup.
        DirectoryPath=new DirectoryInfo(DirectoryPath).ResolveLinkTarget(true)?.FullName??DirectoryPath;
    }
    // Explicit migration entry for isolated roots; Store(path) only opens that path.
    internal static Store Migrate(string legacyRoot,string newRoot)
    {
        string path=ResolveMigration(legacyRoot,newRoot,out var warning);
        return new Store(path){Warning=warning};
    }
    private static T Fresh<T>() where T:new()=>typeof(T)==typeof(Settings)?(T)(object)FactoryDefaults.Create():new T();
    public T Load<T>(string name) where T:new()
        =>LoadDocument<T>(name);
    public void Save<T>(string name,T value)
        =>SaveDocument(name,value);
    private static readonly object logGate=new();
    // A short diagnostic line in the same local log; not an error.
    public void Note(string message)
    {
        try{lock(logGate)File.AppendAllText(Path.Combine(DirectoryPath,"errors.log"),DateTimeOffset.Now+" NOTE "+message+Environment.NewLine);}
        catch{}
    }
    public void Log(Exception ex)
    {
        PrivateDiagnostics.Record(DiagnosticStage.Application,PrivateDiagnostics.Classify(ex));
        // This existing local log can contain private details. It is NEVER part of a diagnostics report.
        try
        {
            lock(logGate)
            {
                string path=Path.Combine(DirectoryPath,"errors.log");
                // Keep the log bounded: one previous generation, about 1 MB each.
                var info=new FileInfo(path);
                if(info.Exists && info.Length>1_000_000)File.Move(path,Path.Combine(DirectoryPath,"errors.old.log"),true);
                File.AppendAllText(path,DateTimeOffset.Now+" "+ex+Environment.NewLine);
            }
        }
        catch { }
    }
}
