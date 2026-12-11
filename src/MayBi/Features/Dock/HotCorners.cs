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
}

internal enum HotCorner {None,TopLeft,TopRight,BottomLeft,BottomRight}

// Pure rules: which corner a pointer rests in, and which actions exist.
internal static class HotCornerPolicy
{
    internal static readonly (string Id,string Caption)[] Actions=
    [
        ("None","Nothing"),("Library","Application library"),("ShowDesktop","Show desktop"),("TaskView","Task view"),
        ("Notifications","Notification center"),("QuickSettings","Quick settings"),("Lock","Lock the computer"),
    ];
    internal static void Normalize(Settings s)
    {
        s.HotCornerTopLeft=Valid(s.HotCornerTopLeft,"TaskView");s.HotCornerTopRight=Valid(s.HotCornerTopRight,"Library");
        s.HotCornerBottomLeft=Valid(s.HotCornerBottomLeft,"None");s.HotCornerBottomRight=Valid(s.HotCornerBottomRight,"ShowDesktop");
        s.HotCornerDelayMs=Math.Clamp(s.HotCornerDelayMs,0,2000);s.HotCornerSize=Math.Clamp(s.HotCornerSize,2,40);
    }
    private static string Valid(string? value,string fallback)=>Actions.Any(a=>a.Id==value)?value!:fallback;
    internal static string Action(Settings s,HotCorner corner)=>corner switch
    {
        HotCorner.TopLeft=>s.HotCornerTopLeft,HotCorner.TopRight=>s.HotCornerTopRight,
        HotCorner.BottomLeft=>s.HotCornerBottomLeft,HotCorner.BottomRight=>s.HotCornerBottomRight,_=>"None"
    };

    // A corner counts only on the outside edge of the whole desktop: where two
    // displays touch, the pointer passes straight through.
    internal static HotCorner Detect(IReadOnlyList<Rectangle> screens,Point p,int size)
    {
        foreach(var r in screens)
        {
            if(!r.Contains(p))continue;
            bool left=p.X-r.Left<size,right=r.Right-1-p.X<size,top=p.Y-r.Top<size,bottom=r.Bottom-1-p.Y<size;
            var corner=left&&top?HotCorner.TopLeft:right&&top?HotCorner.TopRight:left&&bottom?HotCorner.BottomLeft:right&&bottom?HotCorner.BottomRight:HotCorner.None;
            if(corner==HotCorner.None)return corner;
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
    private long enteredAt;
    private bool fired,disposed;

    internal HotCornerController(App app)
    {
        this.app=app;
        timer=new DispatcherTimer(DispatcherPriority.Background,app.Dispatcher){Interval=TimeSpan.FromMilliseconds(120)};
        timer.Tick+=(_,_)=>Tick();
        app.SettingsChanged+=Configure;
        Configure();
    }

    private void Configure()
    {
        if(disposed)return;
        if(app.Settings.HotCornersEnabled){if(!timer.IsEnabled)timer.Start();}
        else{timer.Stop();current=HotCorner.None;}
    }

    private void Tick()
    {
        if(disposed||!app.Settings.HotCornersEnabled||!GetCursorPos(out var cursor))return;
        var corner=HotCornerPolicy.Detect(Forms.Screen.AllScreens.Select(screen=>screen.Bounds).ToArray(),new Point(cursor.X,cursor.Y),Math.Clamp(app.Settings.HotCornerSize,2,40));
        if(corner!=current){current=corner;enteredAt=Environment.TickCount64;fired=false;return;}
        if(corner==HotCorner.None||fired||Environment.TickCount64-enteredAt<app.Settings.HotCornerDelayMs)return;
        // Dragging a window or selecting must never trigger an action.
        if((GetAsyncKeyState(0x01)&0x8000)!=0||(GetAsyncKeyState(0x02)&0x8000)!=0)return;
        if(app.Settings.HotCornersPauseInFullscreen&&Busy())return;
        string action=HotCornerPolicy.Action(app.Settings,corner);
        if(action=="None")return;
        fired=true;
        try{Run(action);}catch(Exception ex){app.Store.Log(ex);}
    }

    // Fullscreen games, video and presentations: leave the corners alone.
    private static bool Busy()
    {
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
            case "ShowDesktop":Chord(0x44);break;
            case "TaskView":Chord(0x09);break;
            case "Notifications":Chord(0x4E);break;
            case "QuickSettings":Chord(0x41);break;
            case "Lock":LockWorkStation();break;
        }
    }

    // Win + key through the keyboard stream, the same as pressing it.
    private static void Chord(byte key)
    {
        keybd_event(0x5B,0,0,UIntPtr.Zero);keybd_event(key,0,0,UIntPtr.Zero);
        keybd_event(key,0,2,UIntPtr.Zero);keybd_event(0x5B,0,2,UIntPtr.Zero);
    }

    public void Dispose()
    {
        if(disposed)return;
        disposed=true;timer.Stop();app.SettingsChanged-=Configure;
    }

    [StructLayout(LayoutKind.Sequential)]private struct NativePoint{public int X,Y;}
    [DllImport("user32.dll")]private static extern bool GetCursorPos(out NativePoint point);
    [DllImport("user32.dll")]private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]private static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
    [DllImport("user32.dll")]private static extern bool LockWorkStation();
    [DllImport("shell32.dll")]private static extern int SHQueryUserNotificationState(out int state);
}
