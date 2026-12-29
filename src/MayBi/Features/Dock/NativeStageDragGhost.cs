using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace MayBi;

// A gesture-scoped compositor destination on its own STA. The source HWND is
// never moved or captured: DWM supplies the live image while only this popup
// follows the physical pointer. No worker, hook or polling survives disposal.
internal sealed class NativeStageDragGhost:IDisposable
{
    private readonly DockWindow source;
    private readonly double width,height;
    private readonly Point grip;
    private readonly DockDragScreen[] screens;
    private readonly Native.Point initial;
    private readonly Action? cancelled;
    private readonly Func<Native.Point?>? diagnosticPointer;
    private readonly Action<long,Native.Point,IntPtr>? diagnosticFrame;
    private readonly ManualResetEvent stop=new(false);
    private readonly TaskCompletionSource<bool> ready=new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Thread worker;
    private int disposed;
    private long handle;
    internal IntPtr Handle=>new(Interlocked.Read(ref handle));
    // True once the live picture is on the screen, false when it could not be made.
    internal Task<bool> Ready=>ready.Task;
    private NativeStageDragGhost(DockWindow source,double width,double height,Point grip,DockDragScreen[] screens,Native.Point initial,
        Action? cancelled,Func<Native.Point?>? diagnosticPointer,Action<long,Native.Point,IntPtr>? diagnosticFrame)
    {
        this.source=source;this.width=width;this.height=height;this.grip=grip;this.screens=screens;this.initial=initial;
        this.cancelled=cancelled;this.diagnosticPointer=diagnosticPointer;this.diagnosticFrame=diagnosticFrame;
        worker=new Thread(Run){Name="MayStage drag presentation",IsBackground=true};worker.SetApartmentState(ApartmentState.STA);
    }
    internal static NativeStageDragGhost? Start(DockWindow source,double width,double height,Point grip,DockDragScreen[] screens,Native.Point initial,
        Action? cancelled=null,Func<Native.Point?>? diagnosticPointer=null,Action<long,Native.Point,IntPtr>? diagnosticFrame=null)
    {
        if(width<1||height<1||!DockWindowCatalog.Valid(source))return null;
        if((diagnosticPointer!=null||diagnosticFrame!=null)&&!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Synthetic Stage drag requires isolated diagnostics.");
        var ghost=new NativeStageDragGhost(source,width,height,grip,screens,initial,cancelled,diagnosticPointer,diagnosticFrame);
        // The caller is the interface thread in the middle of a gesture: it shows a simple picture until Ready.
        try{ghost.worker.Start();return ghost;}catch{ghost.Dispose();return null;}
    }
    public void Dispose()
    {
        if(Interlocked.Exchange(ref disposed,1)!=0)return;stop.Set();
        if(worker.ThreadState.HasFlag(System.Threading.ThreadState.Unstarted)||worker.Join(0)){stop.Dispose();return;}
        ThreadPool.QueueUserWorkItem(_=>{worker.Join();stop.Dispose();});
    }
    private Native.Point? Pointer()=>diagnosticPointer!=null?diagnosticPointer():Native.GetCursorPos(out var p)?p:null;
    private void Run()
    {
        IntPtr hwnd=IntPtr.Zero,timer=IntPtr.Zero,previousDpi=IntPtr.Zero;
        NativeDockThumbnail? thumbnail=null;string className="MayBi.StageDrag."+Guid.NewGuid().ToString("N");
        WindowProc procedure=Procedure;ushort registered=0;
        try
        {
            previousDpi=SetThreadDpiAwarenessContext(new IntPtr(-4));
            var cls=new WindowClass{Size=(uint)Marshal.SizeOf<WindowClass>(),Instance=Native.GetModuleHandle(null),Procedure=Marshal.GetFunctionPointerForDelegate(procedure),Name=className};
            registered=RegisterClassEx(ref cls);if(registered==0)return;
            // TOPMOST | TRANSPARENT | TOOLWINDOW | NOACTIVATE, deliberately
            // non-layered: this is a native DWM destination, not a bitmap.
            hwnd=CreateWindowEx(0x080000A8,className,"MayStage drag",0x80000000,0,0,1,1,IntPtr.Zero,IntPtr.Zero,cls.Instance,IntPtr.Zero);
            if(hwnd==IntPtr.Zero)return;
            thumbnail=new(hwnd,source.Handle);if(!thumbnail.Active)return;
            timer=CreateWaitableTimerEx(IntPtr.Zero,null,2,0x00100002);
            if(timer==IntPtr.Zero)timer=CreateWaitableTimerEx(IntPtr.Zero,null,0,0x00100002);
            var handles=timer!=IntPtr.Zero?new[]{stop.SafeWaitHandle.DangerousGetHandle(),timer}:new[]{stop.SafeWaitHandle.DangerousGetHandle()};
            int screen=-1,rate=60,lastX=int.MinValue,lastY=int.MinValue,lastW=0,lastH=0;
            bool Present(Native.Point pointer)
            {
                screen=DockDragGeometry.ScreenAt(screens,screen,pointer);double scale=screen<0?1:screens[screen].Scale;rate=screen<0?60:screens[screen].Rate;
                int w=Math.Clamp((int)Math.Round(width*scale),1,768),h=Math.Clamp((int)Math.Round(height*scale),1,768);
                var pos=DockDragGeometry.Position(pointer.X,pointer.Y,w,h,grip);
                if(pos.X==lastX&&pos.Y==lastY&&w==lastW&&h==lastH)return true;
                bool resize=w!=lastW||h!=lastH;
                if(!Native.SetWindowPos(hwnd,IntPtr.Zero,pos.X,pos.Y,w,h,0x0010|0x0004|0x0200))return false;
                if(resize)
                {
                    var region=CreateRoundRectRgn(0,0,w+1,h+1,(int)Math.Round(10*scale),(int)Math.Round(10*scale));
                    if(region!=IntPtr.Zero&&SetWindowRgn(hwnd,region,true)==0)DeleteObject(region);
                    if(!thumbnail.Update(new Rect(0,0,w,h)))return false;
                }
                lastX=pos.X;lastY=pos.Y;lastW=w;lastH=h;diagnosticFrame?.Invoke(Stopwatch.GetTimestamp(),pos,hwnd);return true;
            }
            if(stop.WaitOne(0)||!Present(Pointer()??initial)||stop.WaitOne(0))return;
            Interlocked.Exchange(ref handle,hwnd.ToInt64());ShowWindow(hwnd,4);ready.TrySetResult(true);
            long next=Stopwatch.GetTimestamp();long releasedAt=0;
            while(!stop.WaitOne(0))
            {
                while(PeekMessage(out var message,IntPtr.Zero,0,0,1)){if(message.Id==0x12)return;TranslateMessage(ref message);DispatchMessage(ref message);}
                if(cancelled!=null)
                {
                    if((GetAsyncKeyState(0x1b)&0x8000)!=0){cancelled();return;}
                    // Give the captured native WM_LBUTTONUP time to commit a
                    // drop. If Windows denied capture and release happened
                    // elsewhere, do not leave a detached gesture running.
                    if((GetAsyncKeyState(1)&0x8000)!=0)releasedAt=0;
                    else if(releasedAt==0)releasedAt=Environment.TickCount64;
                    else if(Environment.TickCount64-releasedAt>=120){cancelled();return;}
                }
                if(!DockWindowCatalog.Valid(source)){cancelled?.Invoke();return;}
                if(Pointer() is {} sample&&!Present(sample)){cancelled?.Invoke();return;}
                long now=Stopwatch.GetTimestamp(),step=Math.Max(1,Stopwatch.Frequency/Math.Clamp(rate,30,360));next=Math.Max(next+step,now+step/4);
                double ms=1000d*(next-now)/Stopwatch.Frequency;long due=-Math.Max(1,(long)Math.Ceiling(ms*10000));
                if(timer!=IntPtr.Zero&&SetWaitableTimer(timer,ref due,0,IntPtr.Zero,IntPtr.Zero,false))
                {
                    while(true)
                    {
                        uint result=MsgWaitForMultipleObjectsEx(2,handles,uint.MaxValue,0x04FF,0x0004);if(result==0)return;if(result==1)break;if(result!=2)return;
                        while(PeekMessage(out var message,IntPtr.Zero,0,0,1)){if(message.Id==0x12)return;TranslateMessage(ref message);DispatchMessage(ref message);}
                    }
                }
                else if(stop.WaitOne(Math.Max(1,(int)Math.Ceiling(ms))))return;
            }
        }
        catch{}
        finally
        {
            ready.TrySetResult(false);Interlocked.Exchange(ref handle,0);thumbnail?.Dispose();if(hwnd!=IntPtr.Zero)DestroyWindow(hwnd);
            if(registered!=0)UnregisterClass(className,Native.GetModuleHandle(null));if(timer!=IntPtr.Zero)CloseHandle(timer);
            if(previousDpi!=IntPtr.Zero)SetThreadDpiAwarenessContext(previousDpi);GC.KeepAlive(procedure);
        }
    }
    private static IntPtr Procedure(IntPtr hwnd,uint message,IntPtr wparam,IntPtr lparam)=>message switch
    {0x84=>new(-1),0x21=>new(3),0x14=>new(1),_=>DefWindowProc(hwnd,message,wparam,lparam)};
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]private delegate IntPtr WindowProc(IntPtr hwnd,uint message,IntPtr wparam,IntPtr lparam);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]private struct WindowClass
    {public uint Size,Style;public IntPtr Procedure;public int ClassExtra,WindowExtra;public IntPtr Instance,Icon,Cursor,Background;public string? Menu,Name;public IntPtr SmallIcon;}
    [StructLayout(LayoutKind.Sequential)]private struct Message{public IntPtr Hwnd;public uint Id;public IntPtr WParam,LParam;public uint Time;public Native.Point Point;public uint Private;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern ushort RegisterClassEx(ref WindowClass value);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern bool UnregisterClass(string name,IntPtr instance);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern IntPtr CreateWindowEx(uint exStyle,string className,string title,uint style,int x,int y,int width,int height,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr parameter);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern IntPtr DefWindowProc(IntPtr window,uint message,IntPtr wparam,IntPtr lparam);
    [DllImport("user32.dll")]private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")]private static extern bool DestroyWindow(IntPtr window);
    [DllImport("user32.dll")]private static extern bool ShowWindow(IntPtr window,int command);
    [DllImport("user32.dll")]private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]private static extern bool PeekMessage(out Message message,IntPtr window,uint min,uint max,uint remove);
    [DllImport("user32.dll")]private static extern bool TranslateMessage(ref Message message);
    [DllImport("user32.dll")]private static extern IntPtr DispatchMessage(ref Message message);
    [DllImport("user32.dll")]private static extern uint MsgWaitForMultipleObjectsEx(uint count,IntPtr[] handles,uint millis,uint mask,uint flags);
    [DllImport("user32.dll")]private static extern int SetWindowRgn(IntPtr window,IntPtr region,bool redraw);
    [DllImport("gdi32.dll")]private static extern IntPtr CreateRoundRectRgn(int left,int top,int right,int bottom,int width,int height);
    [DllImport("gdi32.dll")]private static extern bool DeleteObject(IntPtr value);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]private static extern IntPtr CreateWaitableTimerEx(IntPtr attributes,string? name,uint flags,uint access);
    [DllImport("kernel32.dll")]private static extern bool SetWaitableTimer(IntPtr timer,ref long due,int period,IntPtr callback,IntPtr arg,bool resume);
    [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
}
