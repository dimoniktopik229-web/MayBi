using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MayBi;

// Windows does not let other apps draw on its real lock screen (LockApp runs on
// a protected desktop). This is the safe alternative: a full-screen MayBi
// "lock" presentation that shows the live wallpaper with a clock. Any key, click
// or real mouse movement then locks Windows itself, whose lock screen already
// shows a still frame of the same wallpaper. Password entry stays in Windows.
internal static class LiveLockPolicy
{
    internal const int MaximumIdleMinutes=240;
    internal static int NormalizeIdleMinutes(int minutes)=>Math.Clamp(minutes,0,MaximumIdleMinutes);
    // Idle start never fires while a video or game keeps the display awake, while
    // a full-screen app is in front, or while Windows is already locked.
    internal static bool ShouldStart(bool enabled,int idleMinutes,TimeSpan idle,bool active,bool sessionLocked,bool displayRequired,bool fullscreenForeground)=>
        enabled&&idleMinutes>0&&!active&&!sessionLocked&&!displayRequired&&!fullscreenForeground&&idle>=TimeSpan.FromMinutes(idleMinutes);
    // Small pointer jitter (a desk bump, a high-DPI mouse) must not end the screen.
    internal static bool PointerMovedEnough(Point start,Point now)=>Math.Abs(now.X-start.X)+Math.Abs(now.Y-start.Y)>=24;
    // The desktop may show again only when Windows is really locked, or when a person ended the screen
    // and Windows refuses to lock. A display change alone never uncovers it.
    internal static bool MayUncover(bool personLeft,bool? windowsLocked)=>personLeft||windowsLocked==true;
    // MayBi is about to close: asks Windows to lock and waits up to three seconds until it really did.
    internal static bool LockBeforeExit(Func<bool> lockWindows,Func<bool?> windowsLocked,Action<TimeSpan> pause)
    {
        if(windowsLocked()==true)return true;
        if(!lockWindows())return false;
        for(int i=0;i<60;i++){if(windowsLocked()==true)return true;pause(TimeSpan.FromMilliseconds(50));}
        return windowsLocked()==true;
    }
}

internal sealed record LiveLockSurface(WallpaperMonitor Monitor,ImageSource? Live,string Placement,WallpaperEntry? Entry,double PositionSeconds);

internal sealed class LiveLockScreen:IDisposable
{
    private readonly Settings settings;
    private readonly WallpaperController wallpapers;
    private readonly Action<Exception> log;
    private readonly DispatcherTimer idleTimer=new(){Interval=TimeSpan.FromSeconds(5)};
    private readonly DispatcherTimer clockTimer=new(){Interval=TimeSpan.FromSeconds(1)};
    private readonly List<Window> windows=new();
    private readonly List<(TextBlock Time,TextBlock Date)> clocks=new();
    private CancellationTokenSource? frameSync;
    private DispatcherTimer? lockFallback;
    private DateTime shownAt;
    private Point? pointerStart;
    private bool disposed,sessionLocked,leaving,personLeft,spread,systemEvents;
    internal bool Active=>windows.Count>0;
    internal event Action? Changed;

    internal LiveLockScreen(Settings settings,WallpaperController wallpapers,Action<Exception> log)
    {
        this.settings=settings;this.wallpapers=wallpapers;this.log=log;
        idleTimer.Tick+=(_,_)=>IdleTick();clockTimer.Tick+=(_,_)=>ClockTick();
        SettingsChanged();
    }

    internal void SettingsChanged()
    {
        if(disposed)return;
        bool idle=settings.WallpaperLiveLockEnabled&&!settings.WallpaperLockModFeed&&settings.WallpaperLiveLockIdleMinutes>0;
        if(idle&&!idleTimer.IsEnabled)idleTimer.Start();else if(!idle)idleTimer.Stop();
        bool events=settings.WallpaperLiveLockEnabled||Active;
        if(events&&!systemEvents){SystemEvents.SessionSwitch+=SessionChanged;SystemEvents.DisplaySettingsChanged+=DisplaysChanged;systemEvents=true;}
        else if(!events&&systemEvents){SystemEvents.SessionSwitch-=SessionChanged;SystemEvents.DisplaySettingsChanged-=DisplaysChanged;systemEvents=false;}
    }

    private void IdleTick()
    {
        try
        {
            if(!LiveLockPolicy.ShouldStart(settings.WallpaperLiveLockEnabled,settings.WallpaperLiveLockIdleMinutes,Native.IdleTime(),Active||leaving,sessionLocked,Native.DisplayRequired(),Native.FullscreenForeground()))return;
            Show();
        }
        catch(Exception ex){log(ex);}
    }

    // Shows the live presentation now. Safe to call from the tray or Settings.
    internal void Show()
    {
        if(disposed||Active||leaving)return;
        // With MayBi's lock screen host the real Windows lock screen is animated,
        // so there is no separate curtain: lock right away.
        if(settings.WallpaperLockModFeed){try{Native.LockWorkStation();}catch(Exception ex){log(ex);}return;}
        IReadOnlyList<LiveLockSurface> surfaces;
        try{surfaces=wallpapers.LiveLockSurfaces();}catch(Exception ex){log(ex);return;}
        if(surfaces.Count==0)return;
        wallpapers.PresentationHold=true;
        shownAt=DateTime.UtcNow;pointerStart=null;
        foreach(var surface in surfaces)
        {
            try{windows.Add(CreateWindow(surface));}
            catch(Exception ex){log(ex);}
        }
        if(windows.Count==0){wallpapers.PresentationHold=false;return;}
        windows[0].Activate();windows[0].Focus();Keyboard.Focus(windows[0]);
        ClockTick();clockTimer.Start();SettingsChanged();
        if(settings.WallpaperLiveLockSyncFrame)
        {
            var primary=surfaces.FirstOrDefault(s=>s.Monitor.Primary)??surfaces[0];
            // Windows keeps the last picture, so it is written again only when the wallpaper itself changed.
            string key=LockFrameKey(primary);
            if(key!=syncedFrame){syncedFrame=key;SyncLockScreenFrame(primary);}
        }
        Changed?.Invoke();
    }

    private Window CreateWindow(LiveLockSurface surface)
    {
        var root=new Grid{Background=Brushes.Black,Opacity=0,ClipToBounds=true};
        var source=surface.Live??StillImage(surface.Entry);
        if(source!=null)root.Children.Add(new Image{Source=source,Stretch=surface.Placement switch{"Fit"=>Stretch.Uniform,"Stretch"=>Stretch.Fill,"Center"=>Stretch.None,_=>Stretch.UniformToFill},IsHitTestVisible=false});
        // A soft top shade keeps white text readable on bright wallpapers.
        root.Children.Add(new Border{IsHitTestVisible=false,Background=new LinearGradientBrush(Color.FromArgb(110,0,0,0),Color.FromArgb(0,0,0,0),90)});
        var shadow=new DropShadowEffect{BlurRadius=18,ShadowDepth=0,Opacity=.45,Color=Colors.Black};
        var time=new TextBlock{FontSize=128,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,Effect=shadow};
        time.FontFamily=new FontFamily("Segoe UI Variable Display, Segoe UI");
        var date=new TextBlock{FontSize=24,FontWeight=FontWeights.Medium,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,0,0,0),Effect=shadow};
        date.FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI");
        var clock=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,Margin=new(0,surface.Monitor.Primary?96:120,0,0),IsHitTestVisible=false};
        clock.Children.Add(date);clock.Children.Add(time);
        var hint=new TextBlock{Text=Localization.Text("Press any key or click to unlock"),FontSize=14,Foreground=new SolidColorBrush(Color.FromArgb(200,255,255,255)),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(0,0,0,56),Effect=shadow,IsHitTestVisible=false};
        root.Children.Add(clock);if(surface.Monitor.Primary)root.Children.Add(hint);
        clocks.Add((time,date));

        var window=new Window
        {
            Title=Localization.Text("MayBi live lock screen"),WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,Topmost=true,
            ShowActivated=true,Background=Brushes.Black,Content=root,Cursor=Cursors.None,WindowStartupLocation=WindowStartupLocation.Manual,
            Left=0,Top=0,Width=400,Height=300
        };
        var bounds=surface.Monitor.Bounds;
        window.SourceInitialized+=(_,_)=>Native.Cover(new WindowInteropHelper(window).Handle,bounds);
        window.PreviewKeyDown+=(_,e)=>{e.Handled=true;Leave();};
        window.PreviewMouseDown+=(_,e)=>{e.Handled=true;Leave();};
        window.PreviewTouchDown+=(_,e)=>{e.Handled=true;Leave();};
        window.PreviewMouseWheel+=(_,e)=>{e.Handled=true;Leave();};
        window.PreviewMouseMove+=(_,e)=>
        {
            // WPF reports a move when the window appears under the pointer; ignore the
            // first half second and small jitter, then treat a real move as "wake up".
            var point=window.PointToScreen(e.GetPosition(window));
            if(DateTime.UtcNow-shownAt<TimeSpan.FromMilliseconds(600)){pointerStart=point;return;}
            pointerStart??=point;
            if(LiveLockPolicy.PointerMovedEnough(pointerStart.Value,point))Leave();
        };
        window.Closed+=(_,_)=>windows.Remove(window);
        window.Show();
        var fade=new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(settings.ReduceMotion?1:450)){EasingFunction=new QuadraticEase()};
        root.BeginAnimation(UIElement.OpacityProperty,fade);
        return window;
    }

    private static ImageSource? StillImage(WallpaperEntry? entry)
    {
        // For Wallpaper Engine or web wallpapers MayBi does not own the frames, so
        // the project's image or cover is shown instead of a black screen.
        if(entry==null)return null;
        string? path=entry.Kind=="Image"&&System.IO.File.Exists(entry.Path)?entry.Path:
            WallpaperLibraryService.HasCover(entry)&&!WallpaperLibraryService.IsAnimatedCover(entry.PreviewPath)?entry.PreviewPath:null;
        if(path==null)return null;
        try
        {
            var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
            image.DecodePixelWidth=2560;image.UriSource=new Uri(System.IO.Path.GetFullPath(path));image.EndInit();image.Freeze();return image;
        }
        catch(Exception ex) when(ex is System.IO.IOException or NotSupportedException or UriFormatException or UnauthorizedAccessException or InvalidOperationException){return null;}
    }

    private void ClockTick()
    {
        if(!Active){clockTimer.Stop();return;}
        var now=DateTime.Now;var culture=Localization.DisplayCulture;
        string time=now.ToString(settings.Clock24Hour?"HH:mm":"h:mm",culture);
        string date=culture.TextInfo.ToTitleCase(now.ToString("dddd, d MMMM",culture));
        foreach(var clock in clocks){clock.Time.Text=time;clock.Date.Text=date;}
        // MayBi's own topmost island can be raised later; keep the lock surface above it.
        foreach(var window in windows)Native.KeepOnTop(new WindowInteropHelper(window).Handle);
        if(spread)Spread();
    }

    private string syncedFrame="";
    internal static string LockFrameKey(LiveLockSurface surface)=>surface.Entry is {} entry?entry.Id+"|"+entry.Path+"|"+surface.Placement+"|"+surface.Monitor.Id:"";

    private void SyncLockScreenFrame(LiveLockSurface surface)
    {
        frameSync?.Cancel();var cancellation=frameSync=new CancellationTokenSource(TimeSpan.FromSeconds(30));
        BitmapSource? sceneFrame=surface.Live is WriteableBitmap bitmap?bitmap.Clone():null;sceneFrame?.Freeze();
        var entry=surface.Entry;double position=surface.PositionSeconds;
        _=Task.Run(async()=>
        {
            try
            {
                byte[]? png=null;
                if(sceneFrame!=null)
                {
                    using var output=new System.IO.MemoryStream();
                    var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(sceneFrame));encoder.Save(output);png=output.ToArray();
                }
                else if(WallpaperLockScreen.Source(entry) is {Kind:not WallpaperLockScreenSourceKind.SceneFrame} source)
                    png=await WallpaperLockScreen.PrepareAsync(source,position,cancellation.Token);
                if(png!=null)await WallpaperLockScreen.ApplyAsync(png,cancellation.Token);
            }
            catch(OperationCanceledException){}
            catch(Exception ex){log(ex);}
        });
    }

    // Locks Windows first, so the desktop never flashes between the two screens,
    // then removes the presentation once Windows reports the lock.
    private void Leave()
    {
        if(leaving&&personLeft||!Active)return;
        // The click or key that opened this screen must not immediately close it.
        if(DateTime.UtcNow-shownAt<TimeSpan.FromMilliseconds(400))return;
        Lock(byPerson:true);
    }
    private void Lock(bool byPerson)
    {
        leaving=true;personLeft=byPerson;
        bool locked=false;
        try{locked=Native.LockWorkStation();}catch(Exception ex){log(ex);}
        lockFallback?.Stop();lockFallback=null;
        if(!locked){LockFailed();return;}
        lockFallback=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
        lockFallback.Tick+=(_,_)=>LockFailed();lockFallback.Start();
    }
    // Quit, an update or a crash takes this screen away with MayBi, so Windows has to be locked first.
    // The curtain stays up while this waits; a crashing process has no time to wait.
    internal void LockForExit(bool crashed=false)
    {
        if(!Active)return;
        if(crashed){Native.LockWorkStation();return;}
        if(!LiveLockPolicy.LockBeforeExit(Native.LockWorkStation,SessionLockState.Read,Thread.Sleep))
            log(new InvalidOperationException("Windows did not lock before MayBi closed its live lock screen."));
    }
    // Windows refused to lock or did not report it in time.
    private void LockFailed()
    {
        if(LiveLockPolicy.MayUncover(personLeft,SessionLockState.Read())){Close();return;}
        lockFallback?.Stop();lockFallback=null;leaving=false;
        log(new InvalidOperationException("Windows did not lock after a display change. The live lock screen stays up."));
    }
    // One window over all displays: they can be moved, resized or new since the screen opened.
    private void Spread()=>Native.Spread(new WindowInteropHelper(windows[0]).Handle);

    internal void Close()
    {
        lockFallback?.Stop();lockFallback=null;
        clockTimer.Stop();
        foreach(var window in windows.ToArray())try{window.Close();}catch(Exception ex){log(ex);}
        windows.Clear();clocks.Clear();leaving=personLeft=spread=false;
        if(!disposed)wallpapers.PresentationHold=false;
        SettingsChanged();Changed?.Invoke();
    }

    private void SessionChanged(object sender,SessionSwitchEventArgs args)=>idleTimer.Dispatcher.BeginInvoke(()=>
    {
        if(args.Reason==SessionSwitchReason.SessionLock){sessionLocked=true;if(Active)Close();}
        else if(args.Reason==SessionSwitchReason.SessionUnlock)sessionLocked=false;
    });
    private void DisplaysChanged(object? sender,EventArgs args)=>idleTimer.Dispatcher.BeginInvoke(()=>
    {
        if(!Active)return;
        // Windows moves the pointer itself when displays change; that is not a person waking the PC.
        shownAt=DateTime.UtcNow;pointerStart=null;
        spread=true;Spread();
        if(!leaving)Lock(byPerson:false);
    });

    public void Dispose()
    {
        if(disposed)return;
        idleTimer.Stop();frameSync?.Cancel();
        Close();disposed=true;
        if(systemEvents){SystemEvents.SessionSwitch-=SessionChanged;SystemEvents.DisplaySettingsChanged-=DisplaysChanged;systemEvents=false;}
    }

    private static class Native
    {
        [StructLayout(LayoutKind.Sequential)]private struct LASTINPUTINFO{public uint cbSize;public uint dwTime;}
        [StructLayout(LayoutKind.Sequential)]private struct RECT{public int Left,Top,Right,Bottom;}
        [DllImport("user32.dll")]private static extern bool GetLastInputInfo(ref LASTINPUTINFO info);
        [DllImport("user32.dll",SetLastError=true)][return:MarshalAs(UnmanagedType.Bool)]internal static extern bool LockWorkStation();
        [DllImport("user32.dll")]private static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("user32.dll")]private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]private static extern bool GetWindowRect(IntPtr window,out RECT rect);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetClassName(IntPtr window,System.Text.StringBuilder name,int length);
        [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
        [DllImport("powrprof.dll")]private static extern uint CallNtPowerInformation(int level,IntPtr input,uint inputLength,out uint output,uint outputLength);
        private static readonly IntPtr Topmost=new(-1);
        private const uint NoMove=0x2,NoSize=0x1,NoActivate=0x10,ShowWindow=0x40;

        internal static TimeSpan IdleTime()
        {
            var info=new LASTINPUTINFO{cbSize=(uint)Marshal.SizeOf<LASTINPUTINFO>()};
            if(!GetLastInputInfo(ref info))return TimeSpan.Zero;
            return TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount-info.dwTime));
        }
        // SystemExecutionState (16): ES_DISPLAY_REQUIRED is set while a player or
        // game asks Windows to keep the screen on.
        internal static bool DisplayRequired()
        {
            try{return CallNtPowerInformation(16,IntPtr.Zero,0,out uint state,sizeof(uint))==0&&(state&0x2)!=0;}
            catch(Exception ex) when(ex is DllNotFoundException or EntryPointNotFoundException){return false;}
        }
        internal static bool FullscreenForeground()
        {
            IntPtr window=GetForegroundWindow();if(window==IntPtr.Zero)return false;
            GetWindowThreadProcessId(window,out uint pid);if(pid==(uint)Environment.ProcessId)return false;
            var name=new System.Text.StringBuilder(64);GetClassName(window,name,name.Capacity);
            if(name.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")return false;
            if(!GetWindowRect(window,out var rect))return false;
            var screen=System.Windows.Forms.Screen.FromHandle(window).Bounds;
            return rect.Left<=screen.Left&&rect.Top<=screen.Top&&rect.Right>=screen.Right&&rect.Bottom>=screen.Bottom;
        }
        internal static void Cover(IntPtr window,System.Drawing.Rectangle bounds)=>SetWindowPos(window,Topmost,bounds.Left,bounds.Top,bounds.Width,bounds.Height,ShowWindow);
        internal static void Spread(IntPtr window)
        {
            var all=System.Windows.Forms.SystemInformation.VirtualScreen;
            if(window!=IntPtr.Zero)SetWindowPos(window,Topmost,all.Left,all.Top,all.Width,all.Height,ShowWindow|NoActivate);
        }
        internal static void KeepOnTop(IntPtr window){if(window!=IntPtr.Zero)SetWindowPos(window,Topmost,0,0,0,0,NoMove|NoSize|NoActivate);}
    }
}
