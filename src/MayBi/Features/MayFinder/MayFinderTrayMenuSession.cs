using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Threading;

namespace MayBi;

internal static class MayFinderTrayMenuPlacement
{
    internal static Point Anchor(Rect panel,double rowTop,Rect work)
    {
        double x=work.Right-panel.Right>=panel.Left-work.Left?panel.Right+6:panel.Left-6;
        return new(Math.Clamp(x,work.Left,work.Right-1),Math.Clamp(rowTop,work.Top,work.Bottom-1));
    }
    internal static Point Position(Rect panel,Size menu,double rowTop,Rect work)
    {
        double right=panel.Right+6,left=panel.Left-menu.Width-6;
        double x=right+menu.Width<=work.Right?right:left>=work.Left?left:right;
        return new(Math.Clamp(x,work.Left,Math.Max(work.Left,work.Right-menu.Width)),
            Math.Clamp(rowTop,work.Top,Math.Max(work.Top,work.Bottom-menu.Height)));
    }
}

internal sealed class MayFinderTrayPopupEvidence(uint pid,uint thread)
{
    private readonly HashSet<IntPtr> menus=new();
    internal bool Contains(IntPtr window)=>menus.Contains(window);
    private bool Candidate(IntPtr window,uint observedPid,uint observedThread,long style)
        =>window!=IntPtr.Zero&&pid!=0&&thread!=0&&observedPid==pid&&observedThread==thread&&(style&0x80000000L)!=0&&(style&0x40000000L)==0;
    internal bool Pending(IntPtr window,uint observedPid,uint observedThread,long style,long age)
        =>age is >=0 and <2000&&!Contains(window)&&Candidate(window,observedPid,observedThread,style);
    internal bool Confirm(IntPtr window,uint observedPid,uint observedThread,long style,long age,bool popupStart)
    {
        if(!popupStart||age<0||age>=32000||menus.Count==0&&age>=2000||!Candidate(window,observedPid,observedThread,style))return false;
        menus.Add(window);return true;
    }
    internal void End(IntPtr window)=>menus.Remove(window);
}

// This interaction owns no foreign UI. Only a fresh, actual Win32 menu popup
// may be positioned; custom app windows are never moved or activated.
internal sealed class MayFinderTrayMenuSession:IDisposable
{
    private readonly TrayContextTarget target;
    private readonly uint ownerThread;
    private readonly string ownerClass;
    private readonly Rect panel,work;
    private readonly double rowTop;
    private readonly MenuEvent callback;
    private readonly IntPtr process;
    private readonly MayFinderTrayPopupEvidence customMenus;
    private readonly MayFinderTraySteamChildren steamChildren;
    private readonly Dictionary<IntPtr,(uint Pid,uint Thread,string Class)> shownMenus=new();
    private readonly List<IntPtr> showHooks=new();
    private readonly DispatcherTimer expiry=new(){Interval=TimeSpan.FromSeconds(2)};
    private IntPtr hook,menu;
    private bool disposed,positioned;
    private readonly long started=Environment.TickCount64;
    private MayFinderTrayMenuSession(TrayContextTarget target,uint thread,string cls,IntPtr process,Rect panel,Point anchor,Rect work)
    {
        this.target=target;ownerThread=thread;ownerClass=cls;this.process=process;this.panel=panel;this.work=work;rowTop=anchor.Y;
        customMenus=new(target.Process.Pid,thread);
        steamChildren=new(target.Process.Pid,target.Process.Created,process,cls);
        callback=OnEvent;
        hook=SetWinEventHook(6,7,IntPtr.Zero,callback,target.Process.Pid,thread,0);
        showHooks.Add(SetWinEventHook(0x8002,0x8003,IntPtr.Zero,callback,target.Process.Pid,0,0));
        foreach(uint child in steamChildren.Pids)showHooks.Add(SetWinEventHook(0x8002,0x8003,IntPtr.Zero,callback,child,0,0));
        expiry.Tick+=(_,_)=>Dispose();
        expiry.Start();
    }
    internal static MayFinderTrayMenuSession? Start(TrayContextTarget target,Rect panel,Point anchor,Rect work)
    {
        uint thread=GetWindowThreadProcessId(target.Owner,out uint pid);
        if(thread==0||pid!=target.Process.Pid||target.Process.Created==0||panel.IsEmpty||work.IsEmpty)return null;
        var process=OpenProcess(0x101000,false,pid);if(process==IntPtr.Zero)return null;
        if(!GetProcessTimes(process,out long created,out _,out _,out _)||created!=target.Process.Created||WaitForSingleObject(process,0)!=258)
        {CloseHandle(process);return null;}
        string cls=Class(target.Owner);
        if(cls.Length==0||GetWindowThreadProcessId(target.Owner,out uint verified)!=thread||verified!=pid)
        {CloseHandle(process);return null;}
        return new(target,thread,cls,process,panel,anchor,work);
    }
    private bool Current()
    {
        if(disposed||Environment.TickCount64-started>=32000||WaitForSingleObject(process,0)!=258)return false;
        return GetWindowThreadProcessId(target.Owner,out uint pid)==ownerThread&&pid==target.Process.Pid&&Class(target.Owner)==ownerClass;
    }
    private bool Related(IntPtr window)
    {
        if(window==IntPtr.Zero||!Current())return false;
        uint thread=GetWindowThreadProcessId(window,out uint pid);
        if(shownMenus.TryGetValue(window,out var shown))return shown.Pid==pid&&shown.Thread==thread&&shown.Class==Class(window)&&IsWindowVisible(window)&&(pid==target.Process.Pid||steamChildren.Current(pid));
        if(thread!=ownerThread||pid!=target.Process.Pid)return false;
        return window==target.Owner||window==menu||customMenus.Contains(window)||Class(window)=="#32768";
    }
    internal bool OwnsForeground(IntPtr window)=>Related(window);
    internal bool PendingForeground(IntPtr window)
    {
        if(!Current()||window==target.Owner)return false;
        uint thread=GetWindowThreadProcessId(window,out uint pid);
        return customMenus.Pending(window,pid,thread,GetWindowLongPtr(window,-16).ToInt64(),Environment.TickCount64-started)||MayFinderTrayShownPopupPolicy.Fresh(Environment.TickCount64-started,false)&&KnownShownPopup(window,pid,thread);
    }
    internal bool Contains(Point point)
    {
        var window=WindowFromPoint(new((int)point.X,(int)point.Y));
        var root=GetAncestor(window,2);window=root==IntPtr.Zero?window:root;
        return Related(window)||PendingForeground(window);
    }
    private void OnEvent(IntPtr _,uint kind,IntPtr window,int obj,int child,uint thread,uint tick)
    {
        if(disposed||window==IntPtr.Zero||unchecked((int)(tick-(uint)started))<0||!Current())return;
        if(kind is 0x8002 or 0x8003)
        {
            if(obj!=0||child!=0)return;
            if(kind==0x8003){shownMenus.Remove(window);if(window==menu){menu=IntPtr.Zero;Dispose();}return;}
            uint observedThread=GetWindowThreadProcessId(window,out uint observedPid);
            if(observedThread==thread&&MayFinderTrayShownPopupPolicy.Fresh(Environment.TickCount64-started,menu!=IntPtr.Zero)&&KnownShownPopup(window,observedPid,observedThread))
            {shownMenus[window]=(observedPid,observedThread,Class(window));if(menu==IntPtr.Zero)menu=window;ArmMenuLifetime();}
            return;
        }
        if(thread!=ownerThread)return;
        if(kind==7){customMenus.End(window);if(window==menu){menu=IntPtr.Zero;Dispose();}return;}
        if(kind!=6||GetWindowThreadProcessId(window,out uint pid)!=ownerThread||pid!=target.Process.Pid)return;
        // Custom app menus may participate in dismissal, but are never moved.
        if(Class(window)!="#32768")
        {
            if(customMenus.Confirm(window,pid,thread,GetWindowLongPtr(window,-16).ToInt64(),Environment.TickCount64-started,true))
            {if(menu==IntPtr.Zero)menu=window;ArmMenuLifetime();}
            return;
        }
        // The first popup is the root menu. Later popup-start events are submenus.
        if(positioned)return;
        positioned=true;
        var info=new MenuBarInfo{Size=(uint)Marshal.SizeOf<MenuBarInfo>()};
        if(!GetMenuBarInfo(window,-4,0,ref info)||info.Menu==IntPtr.Zero)return;
        menu=window;ArmMenuLifetime();
        if(!GetWindowRect(window,out var bounds)||bounds.Right<=bounds.Left||bounds.Bottom<=bounds.Top)return;
        var point=MayFinderTrayMenuPlacement.Position(panel,new(bounds.Right-bounds.Left,bounds.Bottom-bounds.Top),rowTop,work);
        if(Current()&&GetWindowThreadProcessId(window,out uint verified)==ownerThread&&verified==target.Process.Pid&&Class(window)=="#32768")SetWindowPos(window,IntPtr.Zero,(int)Math.Round(point.X),(int)Math.Round(point.Y),0,0,0x4015);
    }
    private bool KnownShownPopup(IntPtr window,uint pid,uint thread)
    {
        string cls=Class(window);long style=GetWindowLongPtr(window,-16).ToInt64();
        if(MayFinderTrayShownPopupPolicy.Qt(ownerClass,cls,pid==target.Process.Pid&&thread==ownerThread,style))return true;
        if(!steamChildren.Current(pid))return false;
        var owner=GetWindow(window,4);uint hostThread=GetWindowThreadProcessId(owner,out uint hostPid);
        return owner!=IntPtr.Zero&&MayFinderTrayShownPopupPolicy.Steam(ownerClass,cls,true,hostPid==pid&&hostThread==thread,Class(owner),GetWindowLongPtr(owner,-16).ToInt64(),style);
    }
    private void ArmMenuLifetime(){expiry.Stop();expiry.Interval=TimeSpan.FromSeconds(30);expiry.Start();}
    public void Dispose()
    {if(disposed)return;disposed=true;expiry.Stop();if(hook!=IntPtr.Zero){UnhookWinEvent(hook);hook=IntPtr.Zero;}foreach(var showHook in showHooks)if(showHook!=IntPtr.Zero)UnhookWinEvent(showHook);showHooks.Clear();shownMenus.Clear();steamChildren.Dispose();CloseHandle(process);GC.KeepAlive(callback);}
    private static string Class(IntPtr window){var text=new StringBuilder(256);GetClassName(window,text,text.Capacity);return text.ToString();}
    private delegate void MenuEvent(IntPtr hook,uint kind,IntPtr window,int obj,int child,uint thread,uint time);
    [StructLayout(LayoutKind.Sequential)]private readonly record struct NativePoint(int X,int Y);
    [StructLayout(LayoutKind.Sequential)]private struct NativeRect{internal int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)]private struct MenuBarInfo{internal uint Size;internal NativeRect Bounds;internal IntPtr Menu,MenuWindow;internal uint Flags;}
    [DllImport("user32.dll")]private static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,MenuEvent callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll")]private static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetClassName(IntPtr window,StringBuilder name,int count);
    [DllImport("user32.dll")]private static extern IntPtr GetWindow(IntPtr window,uint relation);
    [DllImport("user32.dll")]private static extern IntPtr GetAncestor(IntPtr window,uint relation);
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]private static extern IntPtr GetWindowLongPtr(IntPtr window,int index);
    [DllImport("user32.dll")]private static extern IntPtr WindowFromPoint(NativePoint point);
    [DllImport("user32.dll")]private static extern bool GetWindowRect(IntPtr window,out NativeRect rect);
    [DllImport("user32.dll")]private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")]private static extern bool GetMenuBarInfo(IntPtr window,int objectId,int itemId,ref MenuBarInfo info);
    [DllImport("user32.dll")]private static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int cx,int cy,uint flags);
    [DllImport("kernel32.dll")]private static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll")]private static extern bool GetProcessTimes(IntPtr process,out long created,out long exited,out long kernel,out long user);
    [DllImport("kernel32.dll")]private static extern uint WaitForSingleObject(IntPtr handle,uint milliseconds);
    [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
}
