using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace MayBi;

public sealed partial class Settings
{
    public bool HotCornersEnabled {get;set;}
    public string HotCornerTopLeft {get;set;}="TaskView";
    public string HotCornerTopRight {get;set;}="Library";
    public string HotCornerBottomLeft {get;set;}="None";
    public string HotCornerBottomRight {get;set;}="ShowDesktop";
    public int HotCornerDelayMs {get;set;}=400;
    public int HotCornerSize {get;set;}=6;
    public bool HotCornersPauseInFullscreen {get;set;}=true;
    public string HotCornerTrigger {get;set;}="Hover";
    public string HotCornerEffect {get;set;}="Drop";
    // The middle of the left and of the right edge.
    public string HotCornerLeft {get;set;}="None";
    public string HotCornerRight {get;set;}="None";
    public bool HotCornersPerMonitor {get;set;}
    public Dictionary<string,HotCornerSet> HotCornerMonitors {get;set;}=new(StringComparer.OrdinalIgnoreCase);
}

// The four corners and the two edge middles of one display.
public sealed class HotCornerSet
{
    public string TopLeft {get;set;}="TaskView";
    public string TopRight {get;set;}="Library";
    public string BottomLeft {get;set;}="None";
    public string BottomRight {get;set;}="ShowDesktop";
    public string Left {get;set;}="None";
    public string Right {get;set;}="None";
}

internal enum HotCorner {None,TopLeft,TopRight,BottomLeft,BottomRight,LeftMiddle,RightMiddle}

// Pure rules: which corner a pointer rests in, and which actions exist.
internal static class HotCornerPolicy
{
    // In the groups and the order of the approved mockup. "Open" and "Keys" carry their value after a colon: "Open:C:\\App.exe", "Keys:Ctrl+Alt+K".
    internal static readonly (string Caption,(string Id,string Caption)[] Actions)[] Groups=
    [
        ("MayBi",[("Library","Application library"),("Start","MayBi Start"),("Assistant","May Ai"),("HideAll","Hide everything from MayBi"),("Note","New note")]),
        ("Windows and screen",[("ShowDesktop","Show desktop"),("TaskView","All windows"),("Screenshot","Area screenshot"),("Record","Start screen recording"),("ScreenOff","Turn off the screen"),("Lock","Lock the PC")]),
        ("Sound and modes",[("Media","Pause and music"),("Microphone","Mute the microphone"),("Quiet","Quiet hours"),("GameMode","Game mode")]),
        ("Your own",[("Open","Open a program"),("Keys","Press a shortcut"),("Notifications","Notification center"),("QuickSettings","Quick settings"),("None","Switched off")]),
    ];
    internal static readonly (string Id,string Caption)[] Actions=Groups.SelectMany(group=>group.Actions).ToArray();
    internal static (string Id,string Value) Split(string action){int at=action.IndexOf(':');return at<0?(action,""):(action[..at],action[(at+1)..]);}
    // Shift, Ctrl, Alt, left and right Win.
    internal static readonly int[] HeldKeys=[0x10,0x11,0x12,0x5B,0x5C];
    internal static void Normalize(Settings s)
    {
        s.HotCornerTopLeft=Valid(s.HotCornerTopLeft,"TaskView");s.HotCornerTopRight=Valid(s.HotCornerTopRight,"Library");
        s.HotCornerBottomLeft=Valid(s.HotCornerBottomLeft,"None");s.HotCornerBottomRight=Valid(s.HotCornerBottomRight,"ShowDesktop");
        s.HotCornerLeft=Valid(s.HotCornerLeft,"None");s.HotCornerRight=Valid(s.HotCornerRight,"None");
        s.HotCornerDelayMs=Math.Clamp(s.HotCornerDelayMs,0,2000);s.HotCornerSize=Math.Clamp(s.HotCornerSize,2,40);
        if(s.HotCornerTrigger is not ("Hover" or "Ctrl" or "Click"))s.HotCornerTrigger="Hover";
        if(s.HotCornerEffect is not ("Drop" or "Glow" or "Wave" or "None"))s.HotCornerEffect="Drop";
        s.HotCornerMonitors=(s.HotCornerMonitors??new()).Where(p=>p.Key.Length is >0 and <=64&&p.Value!=null).Take(16).ToDictionary(p=>p.Key,p=>new HotCornerSet
        {
            TopLeft=Valid(p.Value.TopLeft,"TaskView"),TopRight=Valid(p.Value.TopRight,"Library"),BottomLeft=Valid(p.Value.BottomLeft,"None"),BottomRight=Valid(p.Value.BottomRight,"ShowDesktop"),
            Left=Valid(p.Value.Left,"None"),Right=Valid(p.Value.Right,"None")
        },StringComparer.OrdinalIgnoreCase);
    }
    private static string Valid(string? value,string fallback)
    {
        var (id,detail)=Split(value??"");if(!Actions.Any(a=>a.Id==id))return fallback;
        // A chosen kind without its app or keys is kept: the person is about to fill it in.
        return id switch{"Open"=>detail.Trim() is {Length:>0 and <=1024} app&&!app.Any(char.IsControl)?"Open:"+app:"Open","Keys"=>KeyChord.Clean(detail) is {} keys?"Keys:"+keys:"Keys",_=>id};
    }
    // With own corners per display a display that has none yet acts like the common ones.
    internal static string Action(Settings s,HotCorner corner,string monitor)=>
        s.HotCornersPerMonitor&&s.HotCornerMonitors.TryGetValue(monitor,out var own)?corner switch
        {HotCorner.TopLeft=>own.TopLeft,HotCorner.TopRight=>own.TopRight,HotCorner.BottomLeft=>own.BottomLeft,HotCorner.BottomRight=>own.BottomRight,HotCorner.LeftMiddle=>own.Left,HotCorner.RightMiddle=>own.Right,_=>"None"}:Action(s,corner);
    internal static bool Side(HotCorner corner)=>corner is HotCorner.LeftMiddle or HotCorner.RightMiddle;
    // How much of a side edge counts as its middle.
    internal const int MiddleLength=160;
    internal static string Action(Settings s,HotCorner corner)=>corner switch
    {
        HotCorner.TopLeft=>s.HotCornerTopLeft,HotCorner.TopRight=>s.HotCornerTopRight,
        HotCorner.BottomLeft=>s.HotCornerBottomLeft,HotCorner.BottomRight=>s.HotCornerBottomRight,
        HotCorner.LeftMiddle=>s.HotCornerLeft,HotCorner.RightMiddle=>s.HotCornerRight,_=>"None"
    };

    // A corner counts only on the outside edge of the whole desktop: where two
    // displays touch, the pointer passes straight through.
    // How often to look at the pointer: quickly while it moves or rests in a corner, slower once it has
    // stood still for a while, and rarely while a fullscreen game or video pauses the corners anyway.
    internal static TimeSpan PollInterval(bool movedOrInCorner,long stillMs,bool paused)=>
        paused?TimeSpan.FromSeconds(1):movedOrInCorner||stillMs<2000?TimeSpan.FromMilliseconds(120):TimeSpan.FromMilliseconds(400);

    // "inner" also counts corners where displays touch: they are asked for when every display has its own corners.
    internal static HotCorner Detect(IReadOnlyList<Rectangle> screens,Point p,int size,bool inner=false,int middle=MiddleLength)
    {
        foreach(var r in screens)
        {
            if(!r.Contains(p))continue;
            bool left=p.X-r.Left<size,right=r.Right-1-p.X<size,top=p.Y-r.Top<size,bottom=r.Bottom-1-p.Y<size;
            var corner=left&&top?HotCorner.TopLeft:right&&top?HotCorner.TopRight:left&&bottom?HotCorner.BottomLeft:right&&bottom?HotCorner.BottomRight:
                Math.Abs(p.Y-(r.Top+r.Height/2))<=middle/2?left?HotCorner.LeftMiddle:right?HotCorner.RightMiddle:HotCorner.None:HotCorner.None;
            if(corner==HotCorner.None||inner)return corner;
            if(Side(corner))return screens.Any(o=>o!=r&&o.Contains(new Point(left?r.Left-1:r.Right,p.Y)))?HotCorner.None:corner;
            var probe=new Point(left?r.Left-1:r.Right,top?r.Top-1:r.Bottom);
            bool openX=!screens.Any(o=>o!=r&&o.Contains(new Point(probe.X,p.Y))),openY=!screens.Any(o=>o!=r&&o.Contains(new Point(p.X,probe.Y)));
            return openX&&openY?corner:HotCorner.None;
        }
        return HotCorner.None;
    }
}

// Runs the chosen action when the pointer rests in a screen corner. One light
// timer, only while the feature is on; it never runs during fullscreen games.
internal sealed class HotCornerController:IDisposable
{
    private readonly App app;
    private readonly DispatcherTimer timer;
    private HotCorner current=HotCorner.None;
    private long enteredAt,stillSince;
    private bool fired,disposed;
    private Point lastCursor=new(int.MinValue,int.MinValue);
    // Display bounds are read once and again only when Windows reports a display change.
    private (Rectangle Bounds,string Name,double Scale)[]? screens;
    private Rectangle[] bounds=[];
    private System.Windows.Window? markWindow,pad;
    private HotCornerAnswer? mark;

    internal HotCornerController(App app)
    {
        this.app=app;
        timer=new DispatcherTimer(DispatcherPriority.Background,app.Dispatcher){Interval=TimeSpan.FromMilliseconds(120)};
        timer.Tick+=(_,_)=>Tick();
        app.SettingsChanged+=Configure;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplaysChanged;
        Configure();
    }

    private void DisplaysChanged(object? sender,EventArgs e)=>screens=null;

    private void Pace(TimeSpan interval){if(timer.Interval!=interval)timer.Interval=interval;}

    private void Configure()
    {
        if(disposed)return;
        if(app.Settings.HotCornersEnabled){if(!timer.IsEnabled)timer.Start();}
        else{timer.Stop();current=HotCorner.None;Leave();}
    }

    private void Tick()
    {
        if(disposed||!app.Settings.HotCornersEnabled||!GetCursorPos(out var cursor))return;
        long now=Environment.TickCount64;
        bool paused=app.SetupHoldsCorners||app.Settings.HotCornersPauseInFullscreen&&app.GameForegroundPaused&&!app.InterfaceHidden;
        var point=new Point(cursor.X,cursor.Y);
        bool moved=point!=lastCursor;
        if(moved){lastCursor=point;stillSince=now;}
        Pace(HotCornerPolicy.PollInterval(moved||current!=HotCorner.None,now-stillSince,paused));
        if(paused){current=HotCorner.None;Leave();return;}
        // A pointer standing still outside a corner cannot reach one: nothing more to work out.
        if(!moved&&current==HotCorner.None)return;
        if(screens==null){screens=Forms.Screen.AllScreens.Select(screen=>(screen.Bounds,screen.DeviceName,Native.Scale(screen))).ToArray();bounds=screens.Select(screen=>screen.Bounds).ToArray();}
        var corner=HotCornerPolicy.Detect(bounds,point,Math.Clamp(app.Settings.HotCornerSize,2,40),app.Settings.HotCornersPerMonitor,MiddleAt(point));
        if(corner!=current){current=corner;enteredAt=now;fired=false;Leave();return;}
        if(corner==HotCorner.None||fired)return;
        // Dragging a window or selecting must never trigger an action.
        if(Down(0x01)||Down(0x02)){enteredAt=now;return;}
        var place=screens.FirstOrDefault(screen=>screen.Bounds.Contains(point));
        string action=HotCornerPolicy.Action(app.Settings,corner,place.Name??"");
        if(action is "None" or "Open" or "Keys")return;
        bool ctrl=app.Settings.HotCornerTrigger=="Ctrl",click=app.Settings.HotCornerTrigger=="Click";
        // A held Win, Ctrl, Alt or Shift would join the corner's own keys. The corner acts once they are let go;
        // with "Ctrl held" it waits for Ctrl alone.
        if(HotCornerPolicy.HeldKeys.Any(key=>Down(key)&&!(ctrl&&key==0x11))||ctrl&&!Down(0x11)){enteredAt=now;Leave();return;}
        if(app.Settings.HotCornersPauseInFullscreen&&!app.InterfaceHidden&&Busy())return;
        if(markWindow==null&&pad==null)Answer(corner,place.Bounds,place.Scale,click,action);
        if(click||now-enteredAt<app.Settings.HotCornerDelayMs)return;
        Fire(action);
    }
    private int MiddleAt(Point point){foreach(var screen in screens!)if(screen.Bounds.Contains(point))return (int)(HotCornerPolicy.MiddleLength*screen.Scale);return HotCornerPolicy.MiddleLength;}
    private static bool Down(int key)=>(GetAsyncKeyState(key)&0x8000)!=0;

    private void Fire(string action)
    {
        if(fired||disposed)return;
        fired=true;ClosePad();
        if(mark is {} shown&&markWindow is {} window){mark=null;markWindow=null;shown.Fire(window.Close);}
        try{Run(action);}catch(Exception ex){app.Store.Log(ex);}
    }

    private void Answer(HotCorner corner,Rectangle screen,double scale,bool click,string action)
    {
        if(app.Settings.HotCornerEffect!="None")
        {
            var color=ThemePalette.LiveAccent(ThemeSurface.Dock);
            // The drop is glass; with high contrast colours the plain glow says the same.
            if(app.Settings.HotCornerEffect=="Drop"&&!Accessibility.HighContrast)
            {
                System.Windows.Media.Imaging.BitmapSource? still=null;
                try{still=ScreenshotImage.Capture(HotCornerMark.Place(corner,screen,HotCornerDrop.Extent(corner),scale));}catch(Exception ex){app.Store.Log(ex);}
                mark=new HotCornerDrop(corner,action,color,scale,still);
            }
            else mark=new HotCornerMark(corner,app.Settings.HotCornerEffect=="Wave",color);
            markWindow=HotCornerMark.Window(corner,screen,mark,new(mark.Width,mark.Height),false);markWindow.Show();mark.Hold(click?160:app.Settings.HotCornerDelayMs);
        }
        if(!click)return;
        // The click belongs to the corner, not to the window under it: at the top right that would be its close button.
        pad=HotCornerMark.Window(corner,screen,new System.Windows.Controls.Border{Background=System.Windows.Media.Brushes.Transparent},PadSize(corner,scale),true);
        pad.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;Fire(action);};pad.Show();
    }
    private System.Windows.Size PadSize(HotCorner corner,double scale){double size=Math.Clamp(app.Settings.HotCornerSize,2,40);return new(size,HotCornerPolicy.Side(corner)?HotCornerPolicy.MiddleLength*scale:size);}
    private void ClosePad(){var old=pad;pad=null;old?.Close();}
    private void Leave()
    {
        ClosePad();
        if(mark is {} shown&&markWindow is {} window){mark=null;markWindow=null;shown.Leave(window.Close);}
    }

    // Fullscreen games, video and presentations: leave the corners alone.
    private static bool Busy()
    {
        if(FullscreenForeground.Now())return true;
        try{return SHQueryUserNotificationState(out int state)==0&&state is 2 or 3 or 4;}
        catch(Exception){return false;}
    }

    private void Run(string action)
    {
        switch(action)
        {
            case "Library":
                if(!app.Settings.MayDockLibraryEnabled||app.DesktopDock==null)return;
                app.DesktopDock.OpenLibrary();break;
            case "Start":app.OpenStartMenu();break;
            case "Assistant":app.ShowAssistant();break;
            case "HideAll":app.ToggleInterface();break;
            case "Note":app.NewNote();break;
            case "ShowDesktop":KeyChord.Press(0x5B,0x44);break;
            case "TaskView":KeyChord.Press(0x5B,0x09);break;
            case "Notifications":KeyChord.Press(0x5B,0x4E);break;
            case "QuickSettings":KeyChord.Press(0x5B,0x41);break;
            case "Screenshot":_=app.Tools.ScreenshotArea();break;
            case "Record":_=app.Tools.ToggleRecording();break;
            case "ScreenOff":app.TurnOffScreen();break;
            case "Lock":LockWorkStation();break;
            case "Media":app.TogglePlayback();break;
            case "Microphone":app.ToggleMicrophone();break;
            case "Quiet":app.ToggleQuiet();break;
            case "GameMode":app.ToggleGameMode();break;
            default:
                var (kind,value)=HotCornerPolicy.Split(action);
                if(kind=="Keys"&&KeyChord.Parse(value) is {} keys)KeyChord.Press(keys);
                else if(kind=="Open"&&value.Length>0)Open(value);
                break;
        }
    }
    private async void Open(string target)
    {
        string provider=app.Settings.FileManagerProvider;
        try
        {
            string? error=await System.Threading.Tasks.Task.Run(()=>RunDialogCommand.Launch(target.Contains(' ')&&!target.StartsWith('"')&&System.IO.File.Exists(target)?"\""+target+"\"":target,false,path=>ExplorerLaunch.TryStartProvider(provider,path)));
            if(error!=null&&!disposed)app.Notify(Localization.Text("Hot corners"),Localization.Text(error));
        }
        catch(Exception ex){app.Store.Log(ex);}
    }

    public void Dispose()
    {
        if(disposed)return;
        disposed=true;timer.Stop();ClosePad();markWindow?.Close();mark=null;markWindow=null;app.SettingsChanged-=Configure;Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplaysChanged;
    }

    [StructLayout(LayoutKind.Sequential)]private struct NativePoint{public int X,Y;}
    [DllImport("user32.dll")]private static extern bool GetCursorPos(out NativePoint point);
    [DllImport("user32.dll")]private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]private static extern bool LockWorkStation();
    [DllImport("shell32.dll")]private static extern int SHQueryUserNotificationState(out int state);
}
