using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace MayBi;
internal enum MayFinderWindowAction { Left,Right,Maximize,Restore }
internal sealed record MayFinderWindowTarget(IntPtr Handle,uint ProcessId,long ProcessStart,string Title);
internal sealed record MayFinderSnapState(bool Readable,bool Enabled,string Status);
internal sealed class MayFinderWindowActions
{
    internal interface IApi
    {
        MayFinderSnapState Snap();
        bool SetSnap(bool enabled);
        MayFinderWindowTarget? Capture(IntPtr handle);
        bool Apply(MayFinderWindowTarget target,MayFinderWindowAction action);
    }
    private readonly bool diagnostics;
    private readonly IApi api;
    internal int NativeWriteCount {get;private set;}
    internal MayFinderWindowActions(bool diagnostics,IApi? api=null){this.diagnostics=diagnostics;this.api=api??new NativeApi();}
    internal MayFinderSnapState Snap()=>diagnostics?new(true,true,"Привязка окон включена · пример"):api.Snap();
    internal MayFinderWindowTarget? Capture(IntPtr handle)=>diagnostics?new(new IntPtr(42),42,1,"Пример приложения"):api.Capture(handle);
    internal string SetSnap(bool enabled)
    {
        if(diagnostics)return "Диагностика: изменение привязки отключено";
        NativeWriteCount++;if(!api.SetSnap(enabled))return "Windows не изменила привязку окон";
        var actual=api.Snap();return actual.Readable&&actual.Enabled==enabled?actual.Status:"Windows сохранила прежнюю настройку привязки";
    }
    internal string Apply(MayFinderWindowTarget? target,MayFinderWindowAction action)
    {
        if(diagnostics)return "Диагностика: изменение окна отключено";
        if(target==null || !Enum.IsDefined(action))return "Выберите окно приложения, затем снова откройте «Окна».";
        var current=api.Capture(target.Handle);
        if(current==null||current.ProcessId!=target.ProcessId||current.ProcessStart!=target.ProcessStart)return "Окно уже закрыто или изменилось. Откройте панель заново.";
        NativeWriteCount++;return api.Apply(target,action)?"Окно «"+current.Title+"» изменено":"Windows не изменила окно. Возможно, приложение работает с повышенными правами.";
    }
    internal static (int X,int Y,int Width,int Height) Half(int left,int top,int right,int bottom,bool rightHalf)
    {
        int width=Math.Max(0,right-left),height=Math.Max(0,bottom-top),middle=left+width/2;
        return rightHalf?(middle,top,right-middle,height):(left,top,middle-left,height);
    }
    private sealed class NativeApi:IApi
    {
        public MayFinderSnapState Snap()
        {
            bool read=SystemParametersInfoGet(0x82,0,out int enabled,0);
            return new(read,read&&enabled!=0,read?(enabled!=0?"Привязка окон включена":"Привязка окон выключена"):"Windows не сообщила настройку привязки окон");
        }
        // SPI_SETWINARRANGING takes the BOOL value in pvParam, not a BOOL*.
        // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-systemparametersinfow
        public bool SetSnap(bool enabled)=>SystemParametersInfoSet(0x83,0,enabled?new IntPtr(1):IntPtr.Zero,3);
        public MayFinderWindowTarget? Capture(IntPtr handle)
        {
            if(handle==IntPtr.Zero||!IsWindow(handle)||!IsWindowVisible(handle)||GetAncestor(handle,2)!=handle)return null;
            GetWindowThreadProcessId(handle,out uint pid);if(pid==0||pid==(uint)Environment.ProcessId)return null;
            var className=new StringBuilder(256);GetClassName(handle,className,className.Capacity);
            if(className.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "DV2ControlHost")return null;
            var title=new StringBuilder(512);GetWindowText(handle,title,title.Capacity);if(title.Length==0)return null;
            try
            {
                using var process=Process.GetProcessById((int)pid);long start=process.StartTime.ToUniversalTime().Ticks;
                return new(handle,pid,start,title.ToString());
            }
            catch(Exception ex)when(ex is ArgumentException or InvalidOperationException or Win32Exception){return null;}
        }
        public bool Apply(MayFinderWindowTarget target,MayFinderWindowAction action)
        {
            // Recheck immediately before the native operation; never fall back to
            // whichever window happens to be foreground while MayFinder is open.
            var current=Capture(target.Handle);if(current==null||current.ProcessId!=target.ProcessId||current.ProcessStart!=target.ProcessStart)return false;
            uint command=action==MayFinderWindowAction.Maximize?0xF030u:0xF120u;
            if(SendMessageTimeout(target.Handle,0x112,new UIntPtr(command),IntPtr.Zero,3,1000,out _)==IntPtr.Zero&&
                !(action==MayFinderWindowAction.Maximize?AdminWindowAccess.Maximize(target.Handle):AdminWindowAccess.Restore(target.Handle)))return false;
            if(action is MayFinderWindowAction.Maximize or MayFinderWindowAction.Restore)return true;
            var screen=System.Windows.Forms.Screen.FromHandle(target.Handle).WorkingArea;
            var half=Half(screen.Left,screen.Top,screen.Right,screen.Bottom,action==MayFinderWindowAction.Right);
            if(half.Width==0||half.Height==0)return false;
            return SetWindowPos(target.Handle,IntPtr.Zero,half.X,half.Y,half.Width,half.Height,0x14)||AdminWindowAccess.Place(target.Handle,half.X,half.Y,half.Width,half.Height);
        }
    }
    [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",SetLastError=true)][return:MarshalAs(UnmanagedType.Bool)]private static extern bool SystemParametersInfoGet(uint action,uint parameter,out int value,uint flags);
    [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",SetLastError=true)][return:MarshalAs(UnmanagedType.Bool)]private static extern bool SystemParametersInfoSet(uint action,uint parameter,IntPtr value,uint flags);
    [DllImport("user32.dll")][return:MarshalAs(UnmanagedType.Bool)]private static extern bool IsWindow(IntPtr handle);
    [DllImport("user32.dll")][return:MarshalAs(UnmanagedType.Bool)]private static extern bool IsWindowVisible(IntPtr handle);
    [DllImport("user32.dll")]private static extern IntPtr GetAncestor(IntPtr handle,uint flags);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr handle,out uint processId);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetClassName(IntPtr handle,StringBuilder name,int count);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetWindowText(IntPtr handle,StringBuilder name,int count);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]private static extern IntPtr SendMessageTimeout(IntPtr handle,uint message,UIntPtr parameter,IntPtr value,uint flags,uint timeout,out UIntPtr result);
    [DllImport("user32.dll",SetLastError=true)][return:MarshalAs(UnmanagedType.Bool)]private static extern bool SetWindowPos(IntPtr handle,IntPtr insertAfter,int x,int y,int width,int height,uint flags);
}
