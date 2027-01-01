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
    private static bool Above(IntPtr a,IntPtr b){int at=0,ia=-1,ib=-1;EnumWindows((w,_)=>{if(w==a)ia=at;if(w==b)ib=at;at++;return true;},IntPtr.Zero);return ia>=0&&ib>=0&&ia<ib;}
    [DllImport("user32.dll")]private static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int cx,int cy,uint f);
    [DllImport("user32.dll")]private static extern int GetWindowLong(IntPtr w,int i);
    [DllImport("user32.dll")]private static extern bool ShowWindowAsync(IntPtr w,int c);
    [DllImport("user32.dll")]private static extern bool IsIconic(IntPtr w);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern IntPtr FindWindowEx(IntPtr p,IntPtr a,string t,string? n);
    private static int AskName(string path,IntPtr desktop)
    {
        SHChangeNotify(Directory.Exists(path)?0x8:0x2,0x3005,path,IntPtr.Zero);
        object shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application",throwOnError:true)!)!;
        object location=0,root=0;
        object? window=((dynamic)shell).Windows().FindWindowSW(ref location,ref root,8,out int _,1);
        dynamic folder=((dynamic)shell).NameSpace(Path.GetDirectoryName(path));
        foreach(string inner in new[]{"SHELLDLL_DefView","SysListView32"})if(FindWindowEx(desktop,IntPtr.Zero,inner,null) is var found&&found!=IntPtr.Zero)desktop=found;
        SetForegroundWindow(GetShellWindow());
        for(int i=0;window!=null&&i<12;i++)
        {
            dynamic item=folder.ParseName(Path.GetFileName(path));
            if(item!=null)((dynamic)window).Document.SelectItem(item,3|4|8|16);
            Thread.Sleep(60);
            if(FindWindowEx(desktop,IntPtr.Zero,"Edit",null) is var field&&field!=IntPtr.Zero&&IsWindowVisible(field))return i+1;
        }
        return -1;
    }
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
        // 2. Exactly the steps of DesktopContextMenuCommands.AskName.
        string desktopPath=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        foreach(bool folder in new[]{true,false})
        {
            string name=(folder?"New folder ":"New text ")+Environment.TickCount64+(folder?"":".txt"),path=Path.Combine(desktopPath,name);
            if(folder)Directory.CreateDirectory(path);else File.WriteAllText(path,"");
            var clock=Stopwatch.StartNew();int tries=0;
            var thread=new Thread(()=>{try{tries=AskName(path,List());}catch(Exception ex){Console.WriteLine(ex);}});thread.SetApartmentState(ApartmentState.STA);thread.Start();
            while(thread.IsAlive)Pump(5);
            Console.WriteLine($"ask name folder={folder}: {clock.ElapsedMilliseconds} ms, tries {tries}, editing={Editing(List())}, foreground={Class(GetForegroundWindow())}");
            string typed="Typed "+(folder?"folder":"text");SendKeys.SendWait(typed+"{ENTER}");Pump(900);
            string wanted=Path.Combine(desktopPath,folder?typed:typed+".txt");
            Console.WriteLine($"renamed={Directory.Exists(wanted)||File.Exists(wanted)}");
        }
        // 3. A window of another program comes forward without the focus.
        var first=Process.Start(new ProcessStartInfo("notepad.exe"){UseShellExecute=true})!;Pump(2500);
        var second=Process.Start(new ProcessStartInfo("mspaint.exe"){UseShellExecute=true})!;Pump(4000);
        first.Refresh();second.Refresh();
        IntPtr low=first.MainWindowHandle,high=second.MainWindowHandle;
        Console.WriteLine($"windows {low} {high} foreground={GetForegroundWindow()} ({Class(GetForegroundWindow())})");
        if(low!=IntPtr.Zero&&high!=IntPtr.Zero)
        {
            SetForegroundWindow(high);Pump(300);Console.WriteLine("before: notepad above paint="+Above(low,high)+" foreground is paint="+(GetForegroundWindow()==high));
            foreach(int layer in new[]{-1,-2})SetWindowPos(low,new(layer),0,0,0,0,0x4013);
            Pump(300);Console.WriteLine("after: notepad above paint="+Above(low,high)+" foreground is paint="+(GetForegroundWindow()==high)+" topmost="+((GetWindowLong(low,-20)&8)!=0));
            ShowWindowAsync(low,6);Pump(600);ShowWindowAsync(low,4);foreach(int layer in new[]{-1,-2})SetWindowPos(low,new(layer),0,0,0,0,0x4013);
            Pump(600);Console.WriteLine("from minimized: notepad above paint="+Above(low,high)+" iconic="+IsIconic(low)+" foreground is paint="+(GetForegroundWindow()==high));
        }
        try{first.Kill();second.Kill();}catch{}
    }
}
