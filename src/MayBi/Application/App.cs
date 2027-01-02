using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using System.Media;
using Forms=System.Windows.Forms;

namespace MayBi;

public sealed partial class App : Application
{
    private Mutex? mutex;
    private EventWaitHandle? openEvent,exitEvent;
    private RegisteredWaitHandle? openWait,exitWait;
    private Forms.NotifyIcon? tray;
    private System.Drawing.Icon? trayIcon;
    private DispatcherTimer? tick;
    private DispatcherTimer? presetScheduleTimer;
    private SettingsWindow? settingsWindow;
    internal SettingsWindow? ActiveSettingsWindow=>settingsWindow;
    private OverlayWindow? overlay;
    internal OverlayWindow? Island=>overlay;
    private CornerStartWindow? startMenu;
    internal WallpaperController? Wallpapers {get;private set;}
    internal DesktopEffectsController? DesktopEffects {get;private set;}
    internal CursorController? Cursors {get;private set;}
    internal CursorTrailController? CursorTrail {get;private set;}
    internal WindowMotionController? WindowMotion {get;private set;}
    internal FocusDimController? FocusDim {get;private set;}
    internal UiSounds? Sounds {get;private set;}
    internal FrameGlowController? FrameGlow {get;private set;}
    internal WallpaperRotation? WallpaperRotation {get;private set;}
    internal LiveLockScreen? LiveLock {get;private set;}
    internal MayFinderWindow? MayFinder {get;private set;}
    internal MayDockCoordinator? DesktopDock {get;private set;}
    internal WindowsShellController? WindowsShell {get;private set;}
    internal MayDockLibraryHotkey? LibraryHotkey {get;private set;}
    internal SettingsHotkey? OpenSettingsHotkey {get;private set;}
    internal RecordingHotkey? RecordingKeys {get;private set;}
    internal HotCornerController? HotCorners {get;private set;}
    internal SelectedTextService? SelectedText {get;private set;}
    private SelectedTextBar? selectedTextBar;
    internal ExplorerStyleController? ExplorerStyle { get; private set; }
    private nint explorerStyleFixtureWindow;
    internal bool CanUseExplorerStyle => !diagnosticMode || explorerStyleFixtureWindow != 0;
    internal MayBiTools Tools {get;private set;}=null!;
    internal bool DiagnosticMode=>diagnosticMode;
    // Game mode boosts; never created for diagnostics or self-test, so checks never change Windows.
    internal GameBoostRuntime? GameBoost {get;private set;}
    internal MayFinderWidgets? FinderWidgets=>MayFinder?.Widgets;
    internal CornerStartWindow? StartMenu=>startMenu;
    internal StartPowerTimer PowerTimer {get;private set;}=null!;
    internal void OpenPowerTimer(){OpenStartMenu();startMenu?.OpenPowerTimer();}
    internal void OpenStartMenu(){ShowInterface();if(!Settings.StartMenuEnabled){Settings.StartMenuEnabled=true;ChangeSettings();}if(startMenu==null){startMenu=new CornerStartWindow(this,diagnosticMode);startMenu.Show();}startMenu.Open();}
    // The Start icon of the dock closes the Start that stands over it.
    internal void ToggleStartFromDock(){if(startMenu?.OpenFromDock==true)startMenu.Collapse();else OpenStartMenu();}
    internal bool StartHoldsDock(string monitor)=>startMenu?.HoldsDock(monitor)==true||Find?.HoldsDock(monitor)==true;
    internal QuickFindWindow? Find {get;private set;}
    internal void ToggleFind(StartDockAnchor? anchor){if(Find==null){Find=new(this,diagnosticMode);Find.OpenChanged+=()=>{MayFinder?.MarkFind(Find.IsOpen);DesktopDock?.MarkFind(Find.IsOpen);};}Find.Toggle(anchor);}
    internal void OpenStartFeature(string id){if(id=="tools"||id.StartsWith("tools-",StringComparison.Ordinal))Tools?.OpenPage(id);else overlay?.OpenFeaturePage(id);}
    private bool quitting;
    internal InternalNotifications Notifications {get;}=new();
    internal ExternalNotificationWatcher? ExternalNotifications {get;private set;}
    internal LyricsService Lyrics {get;}=new();
    internal WeatherService Weather {get;private set;}=null!;
    internal CountdownAudio CountdownAudio {get;}=new();
    private bool diagnosticMode;
    internal void OpenNotifications()=>MayFinder?.ShowPanel("notifications");
    internal void OpenStartNotifications()=>OpenNotifications();
    // Shows exactly how an alert appears on the dock and in the notification center.
    internal void SendTestNotification()
    {
        Notifications.Post(Settings,new("test",Localization.Text("Test notification"),Localization.Text("This is how alerts appear on your dock. Click it, or let it fold away on its own."),null,"MayBi"),overlay?.ManuallyHidden==true,n=>tray?.ShowBalloonTip(4500,n.Title,n.Detail,Forms.ToolTipIcon.Info),DateTimeOffset.UtcNow);
    }
    internal void PostNotice(InternalNotice notice)
    {
        if(diagnosticMode && !Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--stage4-only" || a=="--stage3-only" && notice.Kind=="updates"))return;
        var previousNotice=System.Linq.Enumerable.FirstOrDefault(Notifications.History);
        Notifications.Post(Settings,notice,overlay?.ManuallyHidden==true,n=>tray?.ShowBalloonTip(4500,n.Title,n.Detail,Forms.ToolTipIcon.Info),DateTimeOffset.UtcNow);
        if(Settings.NotificationDelivery!="Off"&&!NotificationPolicy.Quiet(Settings,DateTimeOffset.UtcNow)&&!ReferenceEquals(previousNotice,System.Linq.Enumerable.FirstOrDefault(Notifications.History)))PetEvent(PetCue.Notification);
        // Windows already rings for mirrored alerts, and timers have their own completion sound.
        if(notice.Kind is not ("external" or "preview" or "timer" or "focus")&&Settings.NotificationDelivery!="Off"&&!ReferenceEquals(previousNotice,System.Linq.Enumerable.FirstOrDefault(Notifications.History)))Sounds?.Play(UiSoundEvents.Notification);
    }
    public Store Store { get; private set; }=null!;
    internal OfficialUpdates Updates {get;private set;}=null!;
    internal MayBiReleaseFeed ReleaseFeed {get;private set;}=null!;
    public Settings Settings { get; private set; }=null!;
    public SessionState Session { get; private set; }=null!;
    public MediaService Media { get; private set; }=null!;
    public BrightnessService Brightness { get; private set; }=null!;
    public string BrightnessStatus=>Brightness?.Status??"Brightness feedback unavailable";
    public AudioService Audio { get; private set; }=null!;
    internal AmbientAudioDriver AmbientAudio {get;private set;}=null!;
    internal TrackColorDriver? TrackColors {get;private set;}
    public ProductivityService Productivity {get;private set;}=null!;
    internal DetachedPreviewManager Previews {get;private set;}=null!;
    public CalendarService Calendar {get;private set;}=null!;
    public KeepAwakeService Awake {get;private set;}=null!;
    public string HotkeyStatus=>!Settings.HotkeyEnabled?"Hotkey off":overlay?.HotkeyError.Length>0?overlay.HotkeyError:$"Active · {Settings.HotkeyModifiers}+{Settings.HotkeyKey}";
    public string VisibilityHotkeyStatus=>!Settings.VisibilityHotkeyEnabled?"Visibility shortcut off":overlay?.VisibilityHotkeyError.Length>0?overlay.VisibilityHotkeyError:$"Hide / show · {Settings.VisibilityHotkeyModifiers}+{Settings.VisibilityHotkeyKey}";
    public string TuckHotkeyStatus=>!Settings.TuckHotkeyEnabled?"Tuck shortcut off":overlay?.TuckHotkeyError.Length>0?overlay.TuckHotkeyError:$"Tuck / return to automatic · {Settings.TuckHotkeyModifiers}+{Settings.TuckHotkeyKey}";
    internal void FlushPreferenceEditors()=>overlay?.FlushPreferenceEditors();
    // Countdown completions route through the shared notification manager.
    internal void OpenVoice()=>overlay?.OpenFeaturePage("voice");
    internal WindowPins? PinnedWindows { get; private set; }
    internal WindowZoneController? Zones { get; private set; }
    internal WindowBorderController? WindowBorders { get; private set; }
    public event Action? SettingsChanged;
    public event Action? Updated;
    internal RuntimeChange CurrentUpdate {get;private set;}=RuntimeChange.All;
    internal void PublishUpdate(RuntimeChange change){var previous=CurrentUpdate;CurrentUpdate=change;try{Updated?.Invoke();}finally{CurrentUpdate=previous;}}
    public (double cpu,double used,double total) Usage { get; private set; }
    public static new App Current=>(Application.Current as App)!;
    [STAThread] public static void Main(string[] args)
    {
        // A maybi:// setup link is handled before every other argument and never mixed with them.
        if(SetupLinkInbox.TryHandle(args))return;
        if(CaptureExitTests.TryRunProbe(args))return;
        if(LocalMediaRegistration.TryHandle(args))return;
        if(TaskbarGuard.TryRun(args))return;
        if(TryRemoveSteamExplorerRegistration(args))return;
        if(args.Length>0&&args[0]=="--wallpaper-web-host")
        {
            Environment.ExitCode=args.Length==5&&args[1]=="--pipe"&&args[3]=="--parent"&&int.TryParse(args[4],out int parent)
                ?DesktopWebWallpaper.RunChild(args[2],parent).GetAwaiter().GetResult():2;
            return;
        }
        if(TrayCaptureBroker.TryHandle(args,out int trayRoleExit)){Environment.ExitCode=trayRoleExit;return;}
        if(NetworkCounterServiceClient.TryHandle(args,out int serviceClientExit)){Environment.ExitCode=serviceClientExit;return;}
        if(NetworkCounterSetup.TryHandle(args,out int networkSetupExit)){Environment.ExitCode=networkSetupExit;return;}
        if(NetworkCounterWorker.TryHandle(args,out int networkWorkerExit)){Environment.ExitCode=networkWorkerExit;return;}
        if(MayFinderCompositionDiagnostics.RefuseUnauthorizedEntry(args))return;
        if(args.Length>0&&args[0]=="--start-uia-probe"){Environment.ExitCode=StartAccessibilityStress.Probe(args);return;}
        if(args.Length==2 && args[0]=="--speech-worker"){AssistantSpeechWorker.Run(args[1]).GetAwaiter().GetResult();return;}
        if(Array.Exists(args,a=>a=="--widget-mcp")){AssistantWidgetBridge.RunStdio().GetAwaiter().GetResult();return;}
        var culture=System.Globalization.CultureInfo.GetCultureInfo("en-US");
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture=culture;
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture=culture;
        if(Array.Exists(args,a=>a=="--update-handoff")){Environment.ExitCode=UpdateHandoff.Run();return;}
        if(WindowFixture.TryRun(args))return;
        if(ExplorerLaunch.TryRun(args))return;
        if(Array.Exists(args,a=>a=="--exit")) {try {using var signal=EventWaitHandle.OpenExisting("Local\\MayBi.Exit");signal.Set();}catch(WaitHandleCannotBeOpenedException){}return;}
        if(Array.Exists(args,a=>a=="--self-test")) { SelfTests.Run(args);return; }
        if(Array.Exists(args,a=>a=="--install") || Path.GetFileNameWithoutExtension(Environment.ProcessPath!).EndsWith("-Setup",StringComparison.OrdinalIgnoreCase)) { Installer.Run(args);return; }
        new App().Run();
    }
    protected override async void OnStartup(StartupEventArgs e)
    {
        // async void cannot report failures: a startup exception used to leave
        // a windowless process holding the single-instance mutex.
        AppDomain.CurrentDomain.UnhandledException+=OnFatalException;
        OrdinaryPriority.Restore();
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException+=(_,args)=>{try{Store?.Log(args.Exception);}catch{}CrashReports.Write(Store?.DirectoryPath,CrashKind.Background,args.Exception);args.SetObserved();};
        try{await StartupCore(e);}
        catch(Exception error)
        {
            try{Store?.Log(error);}catch{}
            CrashReports.Write(Store?.DirectoryPath,CrashKind.Startup,error);
            try{WindowsShell?.EmergencyRestore();}catch{}
            // Isolated test runs must never put a dialog on the user's screen.
            if(!diagnosticMode)try{Forms.MessageBox.Show(Localization.Text("MayBi could not start. Details were saved to errors.log."),"MayBi",Forms.MessageBoxButtons.OK,Forms.MessageBoxIcon.Error);}catch{}
            Shutdown(1);
        }
    }
    private void OnFatalException(object? sender,UnhandledExceptionEventArgs args)
    {
        // Runs on the failing thread right before the process dies: give the
        // user back their Windows taskbars, never an open desktop, and keep a record, nothing else.
        try{LiveLock?.LockForExit(crashed:true);}catch{}
        try{WindowsShell?.EmergencyRestore();}catch{}
        try{if(args.ExceptionObject is Exception error)Store?.Log(error);}catch{}
        // Write the report before anything else can fail: the next start tells the user it exists.
        if(args.ExceptionObject is Exception fatal)CrashReports.Write(Store?.DirectoryPath,CrashKind.Fatal,fatal);
        try{if(tray!=null)tray.Visible=false;}catch{}
        // Isolated test runs must never put a Windows error dialog on the user's screen.
        if(diagnosticMode)Environment.Exit(1);
    }
    // After startup settles: tell the user once about a crash report from an earlier run, and copy any
    // MayBi failures Windows recorded (services, lock screen) into a local report. Nothing leaves the PC.
    private async System.Threading.Tasks.Task ReportEarlierCrashes()
    {
        try
        {
            await System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(20));
            string folder=Store.DirectoryPath;
            await System.Threading.Tasks.Task.Run(()=>CrashReports.CollectWindowsEvents(folder,DateTimeOffset.Now));
            string? unseen=CrashReports.TakeUnseen(folder);
            if(unseen==null)return;
            bool windows=Path.GetFileNameWithoutExtension(unseen).Contains("-windows",StringComparison.Ordinal);
            Notify(Localization.Text(windows?"Windows recorded a MayBi failure":"MayBi closed unexpectedly last time"),
                Localization.Text("A crash report was saved on this PC. Open or copy it in Settings › General › Private diagnostics. Nothing was sent."));
        }
        catch(Exception error){try{Store.Log(error);}catch{}}
    }
    private readonly System.Collections.Generic.Dictionary<string,DateTime> recentFailureNotices=new();
    private void OnDispatcherException(object sender,DispatcherUnhandledExceptionEventArgs args)
    {
        args.Handled=true;
        try
        {
            Store.Log(args.Exception);
            CrashReports.Write(Store.DirectoryPath,CrashKind.Interface,args.Exception);
            // A fault that repeats on every timer tick must not show a notice every second.
            string key=args.Exception.GetType().FullName+"|"+args.Exception.Message;
            var now=DateTime.UtcNow;
            if(recentFailureNotices.TryGetValue(key,out var last) && now-last<TimeSpan.FromMinutes(10))return;
            if(recentFailureNotices.Count>64)recentFailureNotices.Clear();
            recentFailureNotices[key]=now;
            Notify(Localization.Text("Something went wrong"), Localization.Text("The operation failed. Details were saved to errors.log."));
        }
        catch{}
    }
    private async System.Threading.Tasks.Task StartupCore(StartupEventArgs e)
    {
        var startupClock=System.Diagnostics.Stopwatch.StartNew();
        PrivateDiagnostics.SetServiceState(DiagnosticService.Application,DiagnosticServiceState.Starting);
        base.OnStartup(e);
        if(e.Args.Contains("--dock-offscreen-preview"))
        {
            // This explicit diagnostic role never creates the island, tray,
            // shell hooks, or any visible window; it does not load user data.
            int at=Array.IndexOf(e.Args,"--diagnostics");
            if(!e.Args.Contains("--isolated-diagnostics")||at<0||at+1>=e.Args.Length){Shutdown(2);return;}
            try
            {
                diagnosticMode=true;ShutdownMode=ShutdownMode.OnExplicitShutdown;
                Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("/MayBi;component/Theme.xaml",UriKind.Relative)});
                Settings=new Settings{UiLanguage="ru",MayFinderStyle="Glass",ReduceMotion=false};Settings.Normalize();
                Store=new Store(Path.Combine(e.Args[at+1],"test-profile"));Localization.Configure(Settings);Motion.Configure(Settings);
                DockOffscreenDiagnostics.Run(this,e.Args[at+1]);Shutdown(Environment.ExitCode);
            }
            catch(Exception error){Directory.CreateDirectory(e.Args[at+1]);File.WriteAllText(Path.Combine(e.Args[at+1],"integration-report.txt"),"FAIL  "+error);Shutdown(1);}
            return;
        }
        if(SetupProbe.Live&&!await SetupProbe.Step()){Shutdown();return;}
        bool assistantFixture=Array.Exists(e.Args,a=>a=="--assistant-only") && Array.Exists(e.Args,a=>a=="--diagnostics");
        bool showcaseFixture=Array.Exists(e.Args,a=>a=="--showcase") && Array.Exists(e.Args,a=>a=="--diagnostics");
        bool isolatedFixture=Array.Exists(e.Args,a=>a=="--isolated-diagnostics") && Array.IndexOf(e.Args,"--diagnostics") is int diagnosticAt && diagnosticAt>=0 && diagnosticAt+1<e.Args.Length;
        string instance=isolatedFixture?"Local\\MayBi.IsolatedDiagnostics"+(Array.Exists(e.Args,a=>a=="--settings-shots")?"."+Environment.ProcessId:""):showcaseFixture?"Local\\MayBi.Showcase":assistantFixture?"Local\\MayBi.AssistantDiagnostics":"Local\\MayBi";
        mutex=new Mutex(true,instance+".Desktop",out var created);
        if(!created) {if(!Array.Exists(e.Args,a=>a=="--background")){try {using var signal=EventWaitHandle.OpenExisting(instance+".OpenSettings");signal.Set();}catch(WaitHandleCannotBeOpenedException){}}Shutdown();return; }
        openEvent=new EventWaitHandle(false,EventResetMode.AutoReset,instance+".OpenSettings");
        exitEvent=new EventWaitHandle(false,EventResetMode.AutoReset,instance+".Exit");
        openWait=ThreadPool.RegisterWaitForSingleObject(openEvent,(_,_)=>Dispatcher.BeginInvoke(ShowSettings),null,Timeout.Infinite,false);
        exitWait=ThreadPool.RegisterWaitForSingleObject(exitEvent,(_,_)=>Dispatcher.BeginInvoke(Quit),null,Timeout.Infinite,false);
        ShutdownMode=ShutdownMode.OnExplicitShutdown;
        Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("/MayBi;component/Theme.xaml",UriKind.Relative)});
        var diagnosticIndex=Array.IndexOf(e.Args,"--diagnostics");
        var diagnosticPath=diagnosticIndex>=0 && diagnosticIndex+1<e.Args.Length ? e.Args[diagnosticIndex+1] : null;
        diagnosticMode=diagnosticPath!=null;
        // The independent observer can be attaching while normal app
        // settings and services load; do not delay it until UI construction.
        var trayReady=TrayCaptureHost.StartReady(diagnosticMode);
        Store=new(SetupProbe.Live?SetupProbe.Profile:diagnosticPath==null ? null : Path.Combine(diagnosticPath,"test-profile"));bool existingProfile=File.Exists(Path.Combine(Store.DirectoryPath,"settings.json"));Settings=diagnosticPath==null?Store.Load<Settings>("settings"):new Settings();Settings.Normalize();if(diagnosticPath==null)SetupReturn.Recover(Store,Settings);if(diagnosticPath==null)Settings.StartEverythingPath=EverythingLocator.Resolve(Settings.StartEverythingPath);int languageAt=Array.IndexOf(e.Args,"--language");if(languageAt>=0 && languageAt+1<e.Args.Length && new[]{"ru","en","es","id"}.Contains(e.Args[languageAt+1])){Settings.UiLanguage=e.Args[languageAt+1];Store.Save("settings",Settings);}Localization.Configure(Settings);if(!diagnosticMode)StartupService.Reconcile(Settings);
        if (CanEnableExplorerReplacement && Environment.ProcessPath is string currentExecutable)
            Settings.ExplorerReplacementEnabled = ExplorerRoutingRegistration.ResolveSavedPreference(
                currentExecutable, Settings.ExplorerReplacementEnabled);
        if(assistantFixture || isolatedFixture){Settings.HotkeyEnabled=Settings.VisibilityHotkeyEnabled=Settings.TuckHotkeyEnabled=false;Settings.HideFullscreen=Settings.HideMaximized=false;}
        Updates=new(Store,Array.Exists(e.Args,a=>a=="--stage3-only")?new Stage3Diagnostics.Network():null,stagingDirectory:diagnosticPath!=null?Path.Combine(Store.DirectoryPath,"updates"):null);
        UI.ResourceBrush("Accent",ThemePalette.LiveAccentBrush(ThemeSurface.Island, Settings));ApplyAppearance();
        if(!diagnosticMode)MonitoringPolicy.ApplyStartup(Settings);
        Motion.Configure(Settings);
        var splash=StartSplash.Show(e.Args,Store.Log);
        if (!diagnosticMode && WindowBorderController.IsSupported) WindowBorders = new(this);
        if(!diagnosticMode){PinnedWindows=new(this);AdminWindowAccess.Configure(Settings.AdminWindowsEnabled);SettingsChanged+=()=>AdminWindowAccess.Configure(Settings.AdminWindowsEnabled);}
        InitializeNativeRunDialog();
        ConfigureRunKeys();SettingsChanged+=ConfigureRunKeys;
        InitializeNativeSettingsStyler();
        InitializeSteamExplorer();
        Session=diagnosticPath==null?Store.Load<SessionState>("session"):new SessionState();Session.Timer??=new();Session.Focus??=new();Session.Stopwatch??=new();Session.Stopwatch.Recover();NamedTimerSchedule.Normalize(Session);TimerUnlockReminders.Normalize(Session);
        DispatcherUnhandledException+=OnDispatcherException;
        PowerTimer=new(StartPower.Execute,ex=>{Store.Log(ex);Notify(Localization.Text("Power"),ex.Message);},appearanceChoice:()=>Settings.PowerTimerAppearance,rareChance:()=>Settings.PetRareReactions&&Settings.PetLiveReactions?Settings.PetReactionChance:0);
        if(!diagnosticMode)
        {
            PowerTimer.Resume(Session.PowerTimer,DateTimeOffset.UtcNow,SessionLockState.LogonTime());RememberPowerTimer();
            PowerTimer.Changed+=RememberPowerTimer;
        }
        Audio=new(Store.Log){SpectrumEnabled=Settings.WaveformSource=="Spectrum"};Media=new(Store.Log);Productivity=new(Store,Store.Log,diagnosticPath==null){SettingsKnown=!Store.FellBack("settings")};Productivity.ApplyClipboardSettings(Settings);Productivity.SetClipboardEnabled(Settings.ClipboardHistory);
        AmbientAudio=new(this);
        Weather=new(Store,isolatedFixture&&(e.Args.Contains("--island-weather-only")||e.Args.Contains("--caption-preview-only"))?IslandWeatherDiagnostics.Fetch:null);
        Brightness=new();Brightness.Start(diagnosticPath==null && Settings.ReactiveFeedback && Settings.BrightnessFeedback);
        Calendar=new(Store);Awake=new();
        Assistant=new(this,diagnosticPath!=null?new AssistantMemoryKeys():null);
        await trayReady;
        var traySize=Forms.SystemInformation.SmallIconSize;
        using(var stream=GetResourceStream(new Uri("pack://application:,,,/Assets/island.ico")).Stream)
            trayIcon=new System.Drawing.Icon(stream,traySize.Width,traySize.Height);
        tray=new Forms.NotifyIcon{Text="MayBi",Icon=trayIcon,Visible=diagnosticPath==null};
        WireTrayMenu(tray);tray.DoubleClick+=(_,_)=>Dispatcher.Invoke(ShowSettings);
        overlay=new OverlayWindow(this);MainWindow=overlay;StartupTrace.Attach(overlay,e.Args,Store.Log);overlay.Show();Previews=new(this,overlay.OpenFeaturePage);
        ConfigureVolumeKeys();
        ConfigureDesktopContextMenu();
        ConfigureTaskbarAlign();
        ConfigureLocalMediaRegistration();
        SyncMayFilesOperationStyle();
        MayFinder=new MayFinderWindow(this,overlay,diagnosticMode);
        Tools=new MayBiTools(this);MayFinder.AttachTools(Tools);
        if(!diagnosticMode)WindowsShell=new WindowsShellController(this);
        if (!diagnosticMode) ExplorerStyle = new ExplorerStyleController(this);
        else if ((explorerStyleFixtureWindow = ExplorerStyleFixture.FindTarget(e.Args)) != 0)
            ExplorerStyle = new ExplorerStyleController(this, explorerStyleFixtureWindow);
        if(!diagnosticMode){startMenu=new CornerStartWindow(this);if(Settings.StartMenuEnabled)startMenu.Show();DesktopDock=new MayDockCoordinator(this);PinnedWindows?.Restore();GameBoost=new GameBoostRuntime(this);}
        if(!diagnosticMode){LibraryHotkey=new MayDockLibraryHotkey(this);RecordingKeys=new RecordingHotkey(this);}
        if(!diagnosticMode)Zones=new WindowZoneController(this);
        if(!diagnosticMode){OpenSettingsHotkey=new SettingsHotkey(this);HotCorners=new HotCornerController(this);SelectedText=new SelectedTextService(this);selectedTextBar=new SelectedTextBar(this,SelectedText);}
        if(diagnosticPath==null){Wallpapers=new WallpaperController(Settings,Store.Log,runtimeStatusPath:Path.Combine(Store.DirectoryPath,"wallpaper-runtime.json"),persistSceneSettings:()=>Store.Save("settings",Settings));Wallpapers.Start();SettingsChanged+=Wallpapers.SettingsChanged;
            LiveLock=new LiveLockScreen(Settings,Wallpapers,Store.Log,LockReadings,command=>_=Media.Command(command));SettingsChanged+=LiveLock.SettingsChanged;
            DesktopEffects=new DesktopEffectsController(this);SettingsChanged+=DesktopEffects.SettingsChanged;
            Cursors=new CursorController(this);SettingsChanged+=Cursors.SettingsChanged;
            CursorTrail=new CursorTrailController(this);SettingsChanged+=CursorTrail.SettingsChanged;
            WindowMotion=new WindowMotionController(this);SettingsChanged+=WindowMotion.SettingsChanged;
            FocusDim=new FocusDimController(this);SettingsChanged+=FocusDim.SettingsChanged;
            Sounds=new UiSounds(this);
            FrameGlow=new FrameGlowController(this,overlay!,MayFinder);SettingsChanged+=FrameGlow.SettingsChanged;
            Wallpapers.GameScreen=WallpaperGameScreen;SceneSound.Report=Store.Log;
            WallpaperRotation=new WallpaperRotation(this,Wallpapers);SettingsChanged+=WallpaperRotation.SettingsChanged;}
        Assistant.Changed+=RefreshAssistantTray;if(diagnosticPath==null)Assistant.StartBackgroundFeatures();
        Notifications.Changed+=()=>overlay.RefreshNotice();
        var releaseRepository=System.Reflection.CustomAttributeExtensions.GetCustomAttributes<System.Reflection.AssemblyMetadataAttribute>(typeof(App).Assembly).FirstOrDefault(a=>a.Key=="MayBiReleaseRepository")?.Value;
        var releaseIdentity=MayBiReleaseIdentity.TryCreate(string.IsNullOrWhiteSpace(releaseRepository)?MayBiReleaseIdentity.DefaultRepository:releaseRepository);
        ReleaseFeed=new(releaseIdentity,OfficialUpdates.InstalledVersion,Path.Combine(Store.DirectoryPath,"maybi-release-check.txt"),
            diagnosticMode && releaseIdentity!=null && Array.Exists(e.Args,a=>a=="--stage3-only")?new Stage3Diagnostics.ReleaseNetwork(releaseIdentity):null);
        ReleaseFeed.UpdateAvailable+=release=>Dispatcher.BeginInvoke(()=>PostNotice(new("updates",Localization.Text("A new MayBi is out"),Localization.Format("Version {0}, installs in a minute",release.Version.ToString(3)),Reason:"update:available")));
        ReleaseFeed.BackgroundReleaseChecked+=()=>{_=MayBiAutoUpdate.Background(this);};
        ReleaseFeed.Trial=()=>Settings.MayBiUpdateChannel=="Beta";
        string updateChannel=Settings.MayBiUpdateChannel;
        SettingsChanged+=()=>
        {
            if(updateChannel==Settings.MayBiUpdateChannel)return;
            updateChannel=Settings.MayBiUpdateChannel;
            if(!diagnosticMode && !isolatedFixture && !assistantFixture && !SetupProbe.Live)_=ReleaseFeed.Check(true);
        };
        if(!diagnosticMode && !isolatedFixture && !assistantFixture && !SetupProbe.Live)_=ReleaseFeed.Check();
        if(!diagnosticMode && !isolatedFixture && !assistantFixture && !SetupProbe.Live)MayBiAutoUpdate.AfterStart(this);
        if(!diagnosticMode && !isolatedFixture && !assistantFixture && !SetupProbe.Live)_=ReportEarlierCrashes();
        Updates.UpdateAvailable+=release=>Dispatcher.BeginInvoke(()=>PostNotice(new("updates",Localization.Text("Update available"),release.Version+" · "+Localization.Text("Open Settings > Application to review."))));
        Updates.DownloadReady+=()=>Dispatcher.BeginInvoke(()=>PostNotice(new("updates",Localization.Text("Update ready to install"),Localization.Text("Open Settings > Application to install and restart when ready."))));
        InitializeActionHints();
        Tools.InitializeExpandedFeatures();
        ExternalNotifications=new(ex=>Store.Log(ex));
        ExternalNotifications.CenterChanged+=items=>DesktopDock?.CenterChanged(items);
        ExternalNotifications.Arrived+=toast=>{if(ExternalNotificationPolicy.Allowed(Settings,toast.App))PostNotice(new("external",toast.Title,toast.Body,null,toast.App,toast.AppId,toast.Identity));};
        void ConfigureExternal()=>ExternalNotifications?.Configure(Settings.ExternalNotifications && !diagnosticMode);
        SettingsChanged+=ConfigureExternal;ConfigureExternal();
        InitializeProgress();
        Media.Changed+=()=>{PublishUpdate(RuntimeChange.Media);Wallpapers?.SetSong(Media.Song);if(Settings.ForcedHideMode=="Media")VisibilityCoordinator.For(this).Request();};
        TrackColors=new TrackColorDriver(this);
        Audio.Changed+=()=>{PrivateDiagnostics.SetServiceState(DiagnosticService.Audio,Audio.Available?DiagnosticServiceState.Ready:DiagnosticServiceState.Degraded);PublishUpdate(RuntimeChange.Audio);};
        Productivity.Changed+=()=>PublishUpdate(RuntimeChange.Productivity);Calendar.Changed+=()=>PublishUpdate(RuntimeChange.Calendar);
        Media.Configure(Settings);
        bool mediaFixture=assistantFixture || isolatedFixture || Array.Exists(e.Args,a=>a is "--performance-benchmark" or "--performance-checks-only" or "--stage1-only" or "--stage2-only" or "--stage3-only" or "--stage4-only" or "--stage5-only" or "--stage6-only" or "--integration-settings-only" or "--interaction-hotfix-only" or "--interaction-tuck-hide-only" or "--interaction-classic-mixer-only") || diagnosticPath!=null && Array.Exists(e.Args,a=>a=="--showcase");
        if(mediaFixture)Media.DiagnosticFixture=true;else Media.SetEnabled(MediaFeaturesWanted);
        Audio.Read();Usage=Native.SystemUsage();
        int counter=0;
        Func<bool> notificationBusy=()=>overlay.NotificationBusy;
        tick=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        tick.Tick+=(_,_)=>
        {
            if(counter%60==0 && !diagnosticMode && !isolatedFixture && !assistantFixture && !SetupProbe.Live)_=ReleaseFeed.Check();
            ActionHintsTick(counter);
            CheckCountdowns();Tools?.RefreshContent(DateTimeOffset.UtcNow);Notifications.Heartbeat(Settings,DateTimeOffset.UtcNow,notificationBusy);
            try{Awake.Tick(DateTimeOffset.UtcNow);}catch(Exception ex){Store.Log(ex);Notify(Localization.Text("Could not update keep awake"),ex.Message);}
            var changed=RuntimeChange.Clock;
            if(Session.Timer.Running || Session.Focus.Running || Session.Stopwatch.Running || Session.NamedTimers.Exists(timer=>timer.Clock.Running))changed|=RuntimeChange.Countdown;
            if(++counter%2==0)
            {
                if(!GameForegroundPaused)Audio.Poll();Audio.TrimIdleMedia();bool system=!GameForegroundPaused&&(overlay.SystemSummaryVisible || Previews.AnyVisible("system") || settingsWindow?.NeedsSystemSample==true||Tools?.WantsUsage==true);
                if(system || !GameForegroundPaused&&overlay.NeedsAdaptiveCpuSample)Usage=Native.SystemUsage();
                if(system)changed|=RuntimeChange.System;
                overlay.CheckEnvironment();
                overlay.RefreshPetSleep();
            }
            if(counter%10==0){Productivity.DisplayThumbnails.TrimIdle();AssistantPreviewCache.TrimIdle(Assistant);}
            if(counter%30==0)AssistantOrb.RefreshSparkAccessories();
            WeatherTick();PublishUpdate(changed);
        };
        tick.Start();CheckCountdowns();WaveMeterReport.Start(this,overlay,diagnosticMode,e.Args);
        if(Store.Warning!=null) Notify(Localization.Text("Settings recovered"),Store.Warning);
        if(!Array.Exists(e.Args,a=>a=="--background")) Inform(Localization.Text("MayBi is ready"), Localization.Text("Click the island for your widgets. Right-click the tray icon for settings."));
        InitializeRuntimeRecovery();
        if(diagnosticIndex<0 && !mediaFixture && !e.Args.Contains("--isolated-diagnostics")) StartPresetSchedule();
        PrivateDiagnostics.SetServiceState(DiagnosticService.Application,DiagnosticServiceState.Ready);
        PrivateDiagnostics.Record(DiagnosticStage.Application,DiagnosticCode.Completed,startupClock.Elapsed);
        if(diagnosticPath==null)UpdateHandoff.SignalStarted(e.Args);
        if(diagnosticPath==null && !SetupProbe.Live && instance=="Local\\MayBi" && Environment.ProcessPath is {} setupLinkHandler)SetupLinkInbox.Register(setupLinkHandler,ex=>Store.Log(ex));

        if(diagnosticPath!=null) _=Diagnostics.Run(this,overlay,diagnosticPath);
        else
        {
            bool offerWelcome=false;
            try{offerWelcome=SetupProbe.Live||WelcomeSetup.ShouldOffer(Store,existingProfile);}catch(Exception ex){Store.Log(ex);}
            splash?.Ready(offerWelcome||Array.Exists(e.Args,a=>a=="--settings"));
            if(offerWelcome){ShowWelcome();SetupProbe.Drive(this);}
            else if(Array.Exists(e.Args,a=>a=="--settings"))ShowSettings();
        }
    }
    private void RefreshAssistantTray(){PrivateDiagnostics.SetServiceState(DiagnosticService.Assistant,!Assistant.Options.Enabled?DiagnosticServiceState.Disabled:Assistant.State==AssistantState.Error?DiagnosticServiceState.Failed:Assistant.Busy?DiagnosticServiceState.Busy:DiagnosticServiceState.Ready);if(tray!=null)tray.Text=Assistant.VoiceConnected?Localization.Text("MayBi · Voice microphone on"):Assistant.WakeListening?Localization.Text("MayBi · Wake microphone on"):Assistant.WakeArmed?Localization.Text("MayBi · Wake word preparing"):Localization.Text("MayBi");}
    internal EventReminders EventReminders {get;}=new();
    internal void StartFocusAgain()
    {Session.Focus.Start(Settings.FocusMinutes*60,DateTimeOffset.UtcNow,"work");SaveSession();PublishUpdate(RuntimeChange.Countdown);}
    public void CheckCountdowns()
    {
        var now=DateTimeOffset.UtcNow;Productivity?.TickTemporaryClipboard(now);bool changed=CompleteTimers(now);RetryTimerReminders(now);
        double worked=Session.Focus.DurationSeconds;
        if(EventReminders.Due(Calendar.Events,now) is {} soon)
            PostNotice(new("event",Localization.Format("{0} in {1}",soon.Title,ProgressText.TimeWords((soon.Start-now).TotalSeconds)),soon.Start.ToLocalTime().ToString(Settings.Clock24Hour?"HH:mm":"h:mm tt",Localization.DisplayCulture),null,"MayBi",Reason:"event:"+soon.Id));
        var focusDeadline=Session.Focus.Deadline;
        if(Session.Focus.Complete(now))
        {
            changed=true;Tools?.RecordLocalActivity("focus-finished");

            if(Session.Focus.Phase=="work")
            {
                // The break starts at the actual work deadline, even across sleep, so a long sleep never starts a fresh break.
                var end=focusDeadline!.Value.AddMinutes(Settings.BreakMinutes);
                if(end>now) { Session.Focus.Start((end-now).TotalSeconds,now,"break",preserveRunId:true);Session.Focus.DurationSeconds=Settings.BreakMinutes*60; PostNotice(new("focus",Localization.Text("You can rest"),Localization.Format("Focus {0}, now a break of {1}",ProgressText.TimeWords(worked),ProgressText.TimeWords((end-now).TotalSeconds)),Reason:"focus:break")); }
                else { Session.Focus.Reset();PostNotice(new("focus",Localization.Text("Focus session complete"),Localization.Text("Your focus session and break have finished."))); }
            }
            else { Session.Focus.Reset();PostNotice(new("focus",Localization.Text("Break finished"),Localization.Text("Ready for your next focus session."))); }
            if(Settings.NotifyFocus && !NotificationPolicy.Quiet(Settings,now))CountdownAudio.Play(Settings);
        }
        if(changed) SaveSession();
        else Tools?.RefreshNamedTimerActivities(now);
    }
    internal void OpenMixer()=>overlay?.OpenMixer();
    // The timer reports every second; only a new or a cancelled one is written.
    private void RememberPowerTimer()
    {
        if(quitting||PowerTimer.Due==Session.PowerTimer?.Due)return;
        Session.PowerTimer=PowerTimer.Saved(SessionLockState.LogonTime());
        if(!PersistSessionData())RetryPowerTimerSave();
    }
    // A cancelled timer that stays in the file would come back after a crash.
    private bool powerSaveRetrying;
    private async void RetryPowerTimerSave()
    {
        if(powerSaveRetrying)return;powerSaveRetrying=true;
        do await System.Threading.Tasks.Task.Delay(5000);while(!quitting&&!PersistSessionData(true));
        powerSaveRetrying=false;
    }
    private bool PersistSessionData(bool again=false)
    {
        try{Session.Stopwatch.Checkpoint();Store.Save("session",Session);return true;}
        catch(Exception error)
        {
            Store.Log(error);if(!again)Notify(Localization.Text("Not saved yet"),Localization.Text("Could not save the timer state."));
            return false;
        }
    }
    public void SaveSession(){PersistSessionData();Tools?.RefreshNamedTimerActivities(DateTimeOffset.UtcNow);PublishUpdate(RuntimeChange.Countdown);}
    private void StartPresetSchedule()
    {
        presetScheduleTimer=new DispatcherTimer(DispatcherPriority.Background,Dispatcher){Interval=TimeSpan.FromMinutes(1)};
        presetScheduleTimer.Tick+=(_,_)=>CheckPresetSchedule();
        CheckPresetSchedule();
        presetScheduleTimer.Start();
    }
    private void CheckPresetSchedule()
    {
        if(diagnosticMode || !Settings.PresetScheduleEnabled || Settings.PresetScheduleRules.Count==0)return;
        try
        {
            var library=SettingsPresetPolicy.Normalize(Store.Load<SettingsPresetLibrary>(SettingsPresetPolicy.Document));
            var rule=PresetSchedulePolicy.ActiveRule(Settings.PresetScheduleRules,TimeOnly.FromDateTime(DateTime.Now),library.Presets.Select(p=>p.Name));
            if(rule==null || PresetSchedulePolicy.SameRule(rule,Settings.PresetScheduleLastAppliedRule))return;

            var preset=library.Presets.First(p=>SettingsPresetPolicy.NameComparer.Equals(p.Name,rule.PresetName));
            var draft=new SettingsDraft(Settings);
            if(!SettingsPresetPolicy.Apply(SettingsPresetPolicy.Snapshot(preset,Settings),draft.Working))return;
            draft.Working.PresetScheduleLastAppliedRule=rule;
            // Windows registrations need the interactive settings flow.
            draft.Working.ExplorerReplacementEnabled=Settings.ExplorerReplacementEnabled;
            draft.Working.MayFilesOperationStyleEnabled=Settings.MayFilesOperationStyleEnabled;
            draft.Working.LocalMediaRegistrationEnabled=Settings.LocalMediaRegistrationEnabled;
            draft.ReturnPoint=new(SettingsPresetPolicy.Capture(Settings));
            ApplySettingsDraft(draft);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){Store.Log(ex);}
    }
    internal bool SettingsSaveSucceeded {get;private set;}
    private DispatcherTimer? settingsSoon;
    // A dragged slider changes a setting dozens of times a second, and every change applies and saves everything.
    public void ChangeSettingsSoon()
    {
        if(settingsSoon==null){settingsSoon=new(){Interval=TimeSpan.FromMilliseconds(200)};settingsSoon.Tick+=(_,_)=>ChangeSettings();}
        if(!settingsSoon.IsEnabled)settingsSoon.Start();
    }
    public void ChangeSettings()=>ChangeSettings(false);
    // SettingsSaveSucceeded holds the answer as soon as this returns.
    internal void ChangeSettingsNow()=>ChangeSettings(true);
    private void ChangeSettings(bool now)
    {
        settingsSoon?.Stop();
        Settings.Normalize();ConfigureSettingsRuntime();
        if(now)SaveSettingsNow();else SaveSettings();
        PublishSettingsUpdate();
    }
    private int settingsSave;
    private bool settingsUnsaved,settingsNotice;
    // The disk, or another MayBi process that holds the profile, must not hold the interface: the snapshot is taken here
    // and written in the background. Quiet is for what MayBi records itself; its failure is only logged.
    internal void SaveSettings(bool quiet=false)
    {
        int save=++settingsSave;settingsNotice|=!quiet;SettingsSaveSucceeded=false;
        try
        {
            Store.SaveLater("settings",Settings,error=>
            {
                if(error!=null)Store.Log(error);
                Dispatcher.BeginInvoke(()=>SettingsSaved(save,error));
            });
        }
        catch(Exception ex){Store.Log(ex);SettingsSaved(save,ex);}
    }
    // For the few places that go on only after they know the settings are on disk.
    private void SaveSettingsNow()
    {
        int save=++settingsSave;settingsNotice=true;SettingsSaveSucceeded=false;
        Exception? error=null;
        try{Store.Save("settings",Settings);}catch(Exception ex){Store.Log(ex);error=ex;}
        SettingsSaved(save,error);
    }
    private void SettingsSaved(int save,Exception? error)
    {
        // A newer save answers for itself.
        if(save!=settingsSave)return;
        SettingsSaveSucceeded=error==null;settingsUnsaved=error!=null;
        bool notice=settingsNotice;settingsNotice=false;
        if(error!=null&&notice)Notify(Localization.Text("Not saved yet"),Localization.Text("These settings will apply until you close the app."));
    }
    internal string SettingsApplyError {get;private set;}="Could not apply changes. Your draft is still available.";
    // "Show on my screen" on the Position and size page; nothing is saved.
    internal void ShowIslandOnScreen(Settings draft)=>IslandScreenPreview.Stand(draft,overlay);
    // Keep: also write them to the disk. The quick setup tries many desks in a row and writes the last one.
    internal bool ApplySettingsDraft(SettingsDraft draft,bool keep=true)
    {
        SettingsSaveSucceeded=false;
        SettingsApplyError="Could not apply changes. Your draft is still available.";
        bool changed;
        bool previousMediaRegistration=Settings.LocalMediaRegistrationEnabled;
        try
        {
            changed=draft.ApplyTo(Settings,candidate=>
            {
                if(draft.BackupOnApply)Store.Save("preference-backup",Settings);
                SettingsPresetPolicy.CommitReturnPoint(Store,draft.ReturnPoint,()=>PersistExplorerRouting(candidate, () =>
                {
                    void PersistSettings()
                    {
                        if(!diagnosticMode && (candidate.AutoStart!=Settings.AutoStart || candidate.StartupMode!=Settings.StartupMode))
                            StartupService.ApplyWithRollback(candidate.AutoStart,candidate.StartupMode,()=>Store.Save("settings",candidate));
                        else if(keep)Store.Save("settings",candidate);
                    }

                    if(!diagnosticMode && candidate.MayFilesOperationStyleEnabled!=Settings.MayFilesOperationStyleEnabled)
                        FileOperationStyleRegistration.Persist(candidate.MayFilesOperationStyleEnabled,PersistSettings);
                    else PersistSettings();
                }));
            });
            SettingsSaveSucceeded=true;if(changed){settingsUnsaved=settingsNotice=false;settingsSave++;}
        }
        catch(Exception ex)
        {
            Store.Log(ex);
            if(ex is StartupServiceUnavailableException service)SettingsApplyError=StartupServiceAvailability.Message(service.State);
            return false;
        }
        if(!changed)return true;
        try
        {
            ConfigureSettingsRuntime();
            PublishSettingsUpdate();
            if(!diagnosticMode && previousMediaRegistration!=Settings.LocalMediaRegistrationEnabled && !LocalMediaRegistrationFailed)
            {
                try { LocalMediaRegistration.OpenDefaultsAfterApply(Settings.LocalMediaRegistrationEnabled); }
                catch(System.ComponentModel.Win32Exception error)
                {
                    Store.Log(error);
                    Notify(Localization.Text("Default apps for media"),Localization.Text("Could not open Windows settings."));
                }
            }
        }
        catch(Exception ex)
        {
            Store.Log(ex);
            Notify(Localization.Text("Settings saved"),Localization.Text("Restart MayBi to apply all saved preferences."));
        }
        return true;
    }
    private void ConfigureSettingsRuntime()
    {
        ConfigureVolumeKeys();
        ConfigureDesktopContextMenu();
        ConfigureTaskbarAlign();
        ConfigureLocalMediaRegistration();
        Media.Configure(Settings);Media.SetEnabled(MediaFeaturesWanted);Brightness.Start(!diagnosticMode && Settings.ReactiveFeedback && Settings.BrightnessFeedback);Audio.SpectrumEnabled=!GameForegroundPaused&&Settings.WaveformSource=="Spectrum";UI.ResourceBrush("Accent",ThemePalette.LiveAccentBrush(ThemeSurface.Island, Settings));ApplyAppearance();Motion.Configure(Settings);
        Productivity?.ApplyClipboardSettings(Settings);Productivity?.SetClipboardEnabled(Settings.ClipboardHistory);
        Lyrics.UseSavedSource(Settings.LyricsSource);Lyrics.SetTextMode(Settings.LyricsTextMode);Lyrics.PreferWordTiming(Settings.LyricsAnimation=="Karaoke");
    }
    internal bool LocalMediaRegistrationFailed { get; private set; }
    private void SyncMayFilesOperationStyle()
    {
        if(diagnosticMode||SetupProbe.Live)return;
        try{FileOperationStyleRegistration.Sync(Settings.MayFilesOperationStyleEnabled);}
        catch(Exception error) when(LocalMediaRegistration.IsRegistryFailure(error))
        {
            Store.Log(error);
            Notify(Localization.Text("MayFiles operation progress"),Localization.Text("Could not connect the file operation style to MayFiles."));
        }
    }

    private void ConfigureLocalMediaRegistration()
    {
        if(SetupProbe.Live)return;
        try
        {
            LocalMediaRegistration.Sync(Settings.LocalMediaRegistrationEnabled,diagnosticMode);
            LocalMediaRegistrationFailed=false;
        }
        catch(Exception error) when(LocalMediaRegistration.IsRegistryFailure(error))
        {
            if(!LocalMediaRegistrationFailed)
            {
                Store.Log(error);
                Notify(Localization.Text("Default apps for media"),Localization.Text("Could not update MayBi media registration in Windows."));
            }
            LocalMediaRegistrationFailed=true;
        }
    }
    private void PublishSettingsUpdate()
    {
        if(Settings.NotificationDelivery is "Off" or "Windows" || NotificationPolicy.Quiet(Settings,DateTimeOffset.UtcNow))Notifications.Clear();
        // This update reaches every window at once, so a theme change still under way is not needed.
        appearanceUpdate?.Cancel();
        Previews?.ApplySettings();AssistantOrb.ApplyLivePetSettings(Settings);if(SetupProbe.Live)SetupProbe.Timed(SettingsChanged);else SettingsChanged?.Invoke();WeatherTick(true);Tools?.RefreshContent(DateTimeOffset.UtcNow);PublishUpdate(RuntimeChange.Settings);
    }
    internal bool OpenExplorer(string? path = null) => ExplorerLaunch.TryStart(path);
    internal bool CanEnableExplorerReplacement => !diagnosticMode && !SetupProbe.Live &&
        Environment.ProcessPath is string path && OfficialUpdates.IsAutomaticInstallPath(path);
    internal bool ExplorerReplacementActive => !diagnosticMode &&
        Environment.ProcessPath is string path && ExplorerRoutingRegistration.IsEnabled(path);
    internal bool ConfirmExplorerReplacement(Window owner, bool requested) =>
        diagnosticMode || !requested || Settings.ExplorerReplacementEnabled ||
        MessageBox.Show(owner,
            Localization.Text("Windows will use the selected file manager for folders, drives and Win+E. You can restore the original Windows routing at any time in this section."),
            Localization.Text("Use selected file manager in Windows"), MessageBoxButton.OKCancel,
            MessageBoxImage.Warning, MessageBoxResult.Cancel) == MessageBoxResult.OK;

    internal void PersistExplorerRouting(Settings candidate, Action save)
    {
        bool previous = Settings.ExplorerReplacementEnabled;
        if (diagnosticMode || candidate.ExplorerReplacementEnabled == previous)
        {
            save();
            return;
        }
        if (candidate.ExplorerReplacementEnabled && !CanEnableExplorerReplacement)
            throw new IOException("Install MayBi before enabling File Explorer integration.");
        string path = Environment.ProcessPath ?? "";
        bool applied = candidate.ExplorerReplacementEnabled
            ? ExplorerRoutingRegistration.TryEnable(path, out string error)
            : ExplorerRoutingRegistration.TryDisable(out error);
        if (!applied) throw new IOException(error);
        try
        {
            save();
        }
        catch
        {
            bool restored = previous
                ? ExplorerRoutingRegistration.TryEnable(path, out error)
                : ExplorerRoutingRegistration.TryDisable(out error);
            if (!restored) Store.Log(new IOException(error));
            throw;
        }
    }

    internal bool RestoreWindowsExplorer()
    {
        if (diagnosticMode) return false;
        var draft = new SettingsDraft(Settings);
        draft.Working.ExplorerReplacementEnabled = false;
        draft.Working.ExplorerStyleEnabled = false;
        if (!Settings.ExplorerReplacementEnabled && !ExplorerRoutingRegistration.TryDisable(out string error))
        {
            Store.Log(new IOException(error));
            return false;
        }
        if (!ApplySettingsDraft(draft)) return false;
        if (ExplorerStyle != null) _ = ExplorerStyle.RestoreAsync();
        return true;
    }

    internal bool RestoreExplorerStyle()
    {
        if (!CanUseExplorerStyle || ExplorerStyle == null) return false;
        var restore = new SettingsDraft(Settings);
        restore.Working.ExplorerStyleEnabled = false;
        bool saved = ApplySettingsDraft(restore);
        _ = ExplorerStyle.RestoreAsync();
        return saved;
    }
    internal void ShowSettingsSearch(){ShowSettings();settingsWindow?.FocusSearch();}
    internal void ShowSettings(string category){ShowSettings();settingsWindow?.OpenCategory(category);}
    internal void OpenSetupLink(string link){ShowSettings();settingsWindow?.OpenIncomingSetup(link);}
    public void ShowSettings()
    {
        overlay?.Collapse();
        if(settingsWindow==null) { settingsWindow=new SettingsWindow(this);settingsWindow.Closed+=(_,_)=>settingsWindow=null; }
        if(diagnosticMode)settingsWindow.ShowActivated=false;
        settingsWindow.Show();if(!diagnosticMode)settingsWindow.Activate();
        // A setup link someone opened: show what it holds; nothing changes until the person chooses.
        if(!diagnosticMode && SetupLinkInbox.Take() is {} setupLink)settingsWindow.OpenIncomingSetup(setupLink);
    }
    // Notify tells about something that did not work and follows the switch for failures.
    // Inform is for everything else MayBi has to say; it looks the same and that switch leaves it alone.
    internal void Inform(string title,string text)=>PostNotice(new("failure",title,text,Reason:InternalNotifications.PlainMessage));
    public void Notify(string title,string text)
    { PostNotice(new("failure",title,text)); }
    // What the lock screen may show beside its clock; nothing is read that is switched off.
    private LiveLockReadings LockReadings()
    {
        var now=DateTimeOffset.Now;var s=Settings;
        var (icon,weather)=s.WallpaperLiveLockWeather?LiveLockText.Weather(Weather?.Saved(s),now):("","");
        string next=s.WallpaperLiveLockEvent?LiveLockText.Event(Calendar.Events,now,s.Clock24Hour):"";
        LiveLockMusic? music=null;
        if((s.WallpaperLiveLockMusic||s.WallpaperLiveLockClock=="Capsule")&&Media.Available)
        {
            var (elapsed,duration)=Media.Timeline();
            music=new(Media.Title,Media.Artist,Media.Artwork,Media.Playing,duration>0?elapsed/duration:0);
        }
        return new(now.LocalDateTime,icon,weather,next,music);
    }
    // An open timeline project is offered for saving first; Cancel keeps MayBi running.
    public async void Quit()
    {if(await MediaTimelineWindow.ConfirmLeaveAllAsync())QuitInterface();}
    // What the caller gives up on the way out goes only once the quit is certain.
    internal async void QuitAfter(Action leaving)
    {if(await MediaTimelineWindow.ConfirmLeaveAllAsync()){leaving();QuitInterface();}}
    private bool savingBeforeQuit;
    private async void QuitInterface()
    {
        quitting=true;
        if(savingBeforeQuit)return;
        // A quick setup left open gives the desk back while there are still windows to change.
        try{setup?.GiveBack();if(SetupProbe.Live)TaskbarAlign.Sync(Store,"Keep");}catch(Exception ex){Store?.Log(ex);}
        // A running recording is saved first, while the windows still answer.
        try{if(Tools?.FinishRecordingForExit() is {} saving){savingBeforeQuit=true;await saving;}}
        catch(Exception ex){Store?.Log(ex);}
        // Shutdown closes every window before OnExit, so the live lock screen hands over to Windows here.
        try{LiveLock?.LockForExit();}catch(Exception ex){Store?.Log(ex);}
        Shutdown();
    }
    protected override void OnExit(ExitEventArgs e)
    {
        // Each step is isolated: one failing Dispose must not skip the tray
        // icon removal, taskbar restore or the single-instance mutex release.
        void Safe(Action step){try{step();}catch(Exception ex){try{Store?.Log(ex);}catch{}}}
        Safe(UpdateHandoff.Withdraw);
        Safe(()=>presetScheduleTimer?.Stop());
        // Windows may end the process before the last step below: what waits for the disk is written first.
        void WriteSettings()
        {
            if(settingsSoon?.IsEnabled==true||settingsUnsaved){settingsSoon?.Stop();settingsUnsaved=false;SaveSettings(quiet:true);}
            if(Store?.Flush(Store.WaitLimit)==false)Store.Log(new IOException("Settings were still waiting for the disk when MayBi closed."));
        }
        Safe(WriteSettings);
        Safe(()=>{volumeKeys?.Dispose();volumeKeys=null;});
        Safe(()=>{desktopContextMenu?.Dispose();desktopContextMenu=null;});
        Safe(()=>WindowsShell?.Dispose());
        Safe(()=>LibraryHotkey?.Dispose());Safe(()=>RecordingKeys?.Dispose());
        Safe(()=>OpenSettingsHotkey?.Dispose());Safe(()=>HotCorners?.Dispose());Safe(()=>selectedTextBar?.Dispose());Safe(()=>SelectedText?.Dispose());
        Safe(()=>ExplorerStyle?.Dispose());
        Safe(()=>Zones?.Dispose());
        Safe(()=>PinnedWindows?.Dispose());Safe(()=>AdminWindowAccess.Configure(false));
        Safe(()=>WindowBorders?.Dispose());
        Safe(()=>nativeRunDialog?.Dispose());
        Safe(()=>{SettingsChanged-=ConfigureRunKeys;runKeys?.Dispose();runKeys=null;});
        Safe(()=>nativeSettingsStyler?.Dispose());
        Safe(()=>{if(LiveLock!=null){SettingsChanged-=LiveLock.SettingsChanged;LiveLock.Dispose();LiveLock=null;}});
        Safe(()=>{if(DesktopEffects!=null){SettingsChanged-=DesktopEffects.SettingsChanged;DesktopEffects.Dispose();DesktopEffects=null;}});
        Safe(()=>{if(CursorTrail!=null){SettingsChanged-=CursorTrail.SettingsChanged;CursorTrail.Dispose();CursorTrail=null;}});
        Safe(()=>{if(WindowMotion!=null){SettingsChanged-=WindowMotion.SettingsChanged;WindowMotion.Dispose();WindowMotion=null;}});
        Safe(()=>{if(FocusDim!=null){SettingsChanged-=FocusDim.SettingsChanged;FocusDim.Dispose();FocusDim=null;}});
        Safe(()=>{Sounds?.Dispose();Sounds=null;});
        Safe(()=>{if(FrameGlow!=null){SettingsChanged-=FrameGlow.SettingsChanged;FrameGlow.Dispose();FrameGlow=null;}});
        Safe(()=>{if(WallpaperRotation!=null){SettingsChanged-=WallpaperRotation.SettingsChanged;WallpaperRotation.Dispose();WallpaperRotation=null;}});
        Safe(()=>{if(Wallpapers!=null)SettingsChanged-=Wallpapers.SettingsChanged;Wallpapers?.Dispose();});
        Safe(TrayCaptureHost.Stop);
        Safe(()=>DesktopDock?.Dispose());Safe(()=>Tools?.Dispose());Safe(()=>MayFinder?.Dispose());Safe(()=>startMenu?.DisposeMenu());Safe(()=>Find?.DisposeWindow());
        Safe(()=>PowerTimer?.Dispose());
        Safe(DisposeRuntimeRecovery);
        Safe(()=>{if(Assistant!=null)Assistant.Changed-=RefreshAssistantTray;Assistant?.Dispose();});Safe(()=>assistantWindow?.Close());
        Safe(()=>welcomeWindow?.Close());Safe(()=>tick?.Stop());Safe(()=>Weather?.Dispose());Safe(()=>AmbientAudio?.Dispose());Safe(()=>TrackColors?.Dispose());Safe(Lyrics.Dispose);Safe(CountdownAudio.Dispose);Safe(()=>Progress?.Dispose());Safe(()=>ExternalNotifications?.Dispose());Safe(()=>Updates?.Dispose());Safe(()=>ReleaseFeed?.Dispose());
        Safe(()=>{if(Session!=null) SaveSession();});
        Safe(()=>Previews?.Dispose());Safe(()=>overlay?.Cleanup());Safe(()=>Awake?.Dispose());Safe(()=>Productivity?.Dispose());Safe(()=>Media?.Dispose());Safe(()=>Audio?.Dispose());Safe(()=>Brightness?.Dispose());
        // Closing the dock may have added its last records.
        Safe(WriteSettings);
        Safe(()=>
        {
            if(tray==null)return;
            tray.Visible=false;
            tray.Dispose();
        });
        Safe(()=>{trayIcon?.Dispose();trayIcon=null;});
        Safe(()=>{openWait?.Unregister(null);exitWait?.Unregister(null);});Safe(()=>{openEvent?.Dispose();exitEvent?.Dispose();});Safe(()=>mutex?.Dispose());
        Safe(SetupProbe.Leave);
        base.OnExit(e);
    }
    public bool Quitting=>quitting;
}
