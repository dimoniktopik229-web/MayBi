using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

internal static class Program
{
    private delegate void Event(IntPtr hook,uint kind,IntPtr window,int obj,int child,uint thread,uint time);
    private delegate bool Each(IntPtr window,IntPtr data);
    [DllImport("user32.dll")]private static extern IntPtr SetWinEventHook(uint a,uint b,IntPtr m,Event e,uint p,uint t,uint f);
    [DllImport("user32.dll")]private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")]private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]private static extern bool SetForegroundWindow(IntPtr w);
    [DllImport("user32.dll")]private static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")]private static extern void mouse_event(uint f,int x,int y,int d,IntPtr e);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetClassName(IntPtr w,StringBuilder s,int n);
    [DllImport("user32.dll")]private static extern bool EnumWindows(Each e,IntPtr d);
    [DllImport("user32.dll")]private static extern bool EnumChildWindows(IntPtr w,Each e,IntPtr d);
    [DllImport("user32.dll")]private static extern bool IsWindowVisible(IntPtr w);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]private static extern void SHChangeNotify(int id,uint flags,string item,IntPtr second);
    private static string Class(IntPtr w){var s=new StringBuilder(96);GetClassName(w,s,96);return s.ToString();}
    private static void Pump(int ms){var w=Stopwatch.StartNew();while(w.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(1);}}
    private static IntPtr List()
    {
        IntPtr found=IntPtr.Zero;
        EnumWindows((top,_)=>{if(Class(top) is "Progman" or "WorkerW")EnumChildWindows(top,(c,_)=>{if(Class(c)=="SysListView32")found=c;return true;},IntPtr.Zero);return true;},IntPtr.Zero);
        return found;
    }
    private static bool Editing(IntPtr list){bool edit=false;EnumChildWindows(list,(c,_)=>{if(Class(c)=="Edit"&&IsWindowVisible(c))edit=true;return true;},IntPtr.Zero);return edit;}
    [STAThread]private static void Main()
    {
        Console.WriteLine($"shell={GetShellWindow()} {Class(GetShellWindow())} list={List()} foreground={Class(GetForegroundWindow())} explorers={Process.GetProcessesByName("explorer").Length}");
        // 1. What Windows reports while only the pointer moves.
        var seen=new Dictionary<string,int>();
        Event count=(_,k,w,o,c,_,_)=>{string key=$"{k:X}/obj{o}";seen[key]=seen.GetValueOrDefault(key)+1;};
        SetWinEventHook(0x8000,0x800C,IntPtr.Zero,count,0,0,2);
        Pump(300);seen.Clear();
        for(int i=0;i<400;i++){mouse_event(1,i%2==0?3:-2,1,0,IntPtr.Zero);Pump(2);}
        Pump(200);foreach(var p in seen)Console.WriteLine($"pointer: {p.Key} = {p.Value} for 400 moves");
        GC.KeepAlive(count);
        // 2. A new folder asks for its name.
        try
        {
            string desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),name="New folder "+Environment.TickCount64,path=Path.Combine(desktop,name);
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
            object location=0,root=0;dynamic view=shell.Windows().FindWindowSW(ref location,ref root,8,out int handle,1);
            Console.WriteLine($"desktop object={view!=null} handle={handle}");
            Directory.CreateDirectory(path);var clock=Stopwatch.StartNew();
            SHChangeNotify(8,0x1005,path,IntPtr.Zero);
            SetForegroundWindow(GetShellWindow());
            var list=List();
            for(int i=0;i<20;i++)
            {
                try{dynamic item=shell.NameSpace(desktop).ParseName(name);if(item==null)Console.WriteLine("no item");else view!.Document.SelectItem(item,3|4|8|16);}
                catch(Exception ex){Console.WriteLine($"try {i}: {ex.GetType().Name} {ex.Message}");}
                Pump(60);
                if(Editing(list)){Console.WriteLine($"editing after {clock.ElapsedMilliseconds} ms, try {i}, foreground={Class(GetForegroundWindow())}");break;}
            }
            if(!Editing(list))Console.WriteLine("never went into editing; foreground="+Class(GetForegroundWindow()));
            SendKeys.SendWait("Typed name{ENTER}");Pump(600);
            Console.WriteLine("renamed="+Directory.Exists(Path.Combine(desktop,"Typed name"))+" old="+Directory.Exists(path));
        }
        catch(Exception ex){Console.WriteLine(ex);}
    }
}
