using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace MayBi;

internal readonly record struct DockDragScreen(Rectangle Bounds,double Scale,int Rate);

// A single small, per-pixel-alpha native surface. It owns no input hook and
// never activates. Its short-lived worker is independent of the WPF/OLE drag
// loop: rendering menus, rearranging a page or loading artwork cannot stall the
// cursor image. The initial pixels are supplied by the authored WPF icon only.
internal sealed class NativeDockDragGhost:IDisposable
{
    private readonly byte[] pixels;
    private readonly int pixelWidth,pixelHeight;
    private readonly double width,height;
    private readonly System.Windows.Point grip;
    private readonly DockDragScreen[] screens;
    private readonly Native.Point initial;
    private readonly Func<Native.Point?>? diagnosticPointer;
    private readonly Action<long,Native.Point,IntPtr>? diagnosticFrame;
    private readonly Action? cancelled;
    private readonly ManualResetEvent stop=new(false);
    private readonly TaskCompletionSource<bool> ready=new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Thread worker;
    private int disposed;

    private NativeDockDragGhost(byte[] pixels,int pixelWidth,int pixelHeight,double width,double height,System.Windows.Point grip,DockDragScreen[] screens,Native.Point initial,
        Func<Native.Point?>? diagnosticPointer,Action<long,Native.Point,IntPtr>? diagnosticFrame,Action? cancelled)
    {
        this.pixels=pixels;this.pixelWidth=pixelWidth;this.pixelHeight=pixelHeight;this.width=width;this.height=height;this.grip=grip;this.screens=screens;this.initial=initial;
        this.diagnosticPointer=diagnosticPointer;this.diagnosticFrame=diagnosticFrame;this.cancelled=cancelled;
        worker=new Thread(Run){Name="MayDock drag presentation",IsBackground=true};worker.SetApartmentState(ApartmentState.STA);
    }
    internal static NativeDockDragGhost? Start(byte[] pixels,int pixelWidth,int pixelHeight,double width,double height,System.Windows.Point grip,DockDragScreen[] screens,Native.Point initial,
        Func<Native.Point?>? diagnosticPointer=null,Action<long,Native.Point,IntPtr>? diagnosticFrame=null,Action? cancelled=null)
    {
        if(pixelWidth<1||pixelHeight<1||pixels.Length!=pixelWidth*pixelHeight*4||width<=0||height<=0)return null;
        if((diagnosticPointer!=null||diagnosticFrame!=null)&&!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Synthetic drag input requires isolated diagnostics.");
        var ghost=new NativeDockDragGhost(pixels,pixelWidth,pixelHeight,width,height,grip,screens,initial,diagnosticPointer,diagnosticFrame,cancelled);
        // Never block the UI thread waiting for the presentation thread: the ghost appears when
        // its window is ready, and a slow or failed start disposes it in the background.
        try
        {
            ghost.worker.Start();
            _=Task.Delay(350).ContinueWith(_=>ghost.ready.TrySetResult(false),TaskScheduler.Default);
            _=ghost.ready.Task.ContinueWith(t=>{if(!(t.Status==TaskStatus.RanToCompletion&&t.Result))ghost.Dispose();},TaskScheduler.Default);
            return ghost;
        }
        catch{ghost.Dispose();return null;}
    }
    // The dock shows its own icon again right after a drag, so there the picture has to be gone first.
    public void Dispose()=>Release(200);
    internal void Release()=>Release(0);
    private void Release(int wait)
    {
        if(Interlocked.Exchange(ref disposed,1)!=0)return;
        stop.Set();
        if(worker.ThreadState.HasFlag(System.Threading.ThreadState.Unstarted)||worker.Join(wait)){stop.Dispose();return;}
        // A slow driver may delay a native window call; the stop signal remains
        // alive until the owner thread destroys its own window and GDI objects.
        ThreadPool.QueueUserWorkItem(_=>{worker.Join();stop.Dispose();});
    }
    private Native.Point? ReadPointer()
    {
        if(diagnosticPointer!=null)return diagnosticPointer();
        // CursorPoint is deliberately cached for idle monitoring (50 ms); drag
        // presentation must never use it or inherit that 20 Hz sampling cap.
        return Native.GetCursorPos(out var p)?p:null;
    }
    private void Run()
    {
        IntPtr hwnd=IntPtr.Zero,timer=IntPtr.Zero;Dib? dib=null;
        try
        {
            // TOPMOST | TRANSPARENT | TOOLWINDOW | LAYERED | NOACTIVATE.
            hwnd=CreateWindowEx(0x080800A8,"STATIC","MayDock drag",0x80000000,0,0,1,1,IntPtr.Zero,IntPtr.Zero,Native.GetModuleHandle(null),IntPtr.Zero);
            if(hwnd==IntPtr.Zero)return;
            timer=CreateWaitableTimerEx(IntPtr.Zero,null,2,0x00100002);
            if(timer==IntPtr.Zero)timer=CreateWaitableTimerEx(IntPtr.Zero,null,0,0x00100002);
            var handles=timer!=IntPtr.Zero?new[]{stop.SafeWaitHandle.DangerousGetHandle(),timer}:new[]{stop.SafeWaitHandle.DangerousGetHandle()};
            int currentScreen=-1,rate=60,lastX=int.MinValue,lastY=int.MinValue,lastW=0,lastH=0;
            Native.Point pointer=ReadPointer()??initial;
            bool Present(Native.Point point)
            {
                currentScreen=DockDragGeometry.ScreenAt(screens,currentScreen,point);
                double scale=currentScreen<0?1:screens[currentScreen].Scale;rate=currentScreen<0?60:screens[currentScreen].Rate;
                int w=Math.Clamp((int)Math.Round(width*scale),1,768),h=Math.Clamp((int)Math.Round(height*scale),1,768);
                var pos=DockDragGeometry.Position(point.X,point.Y,w,h,grip);
                if(pos.X==lastX&&pos.Y==lastY&&w==lastW&&h==lastH)return true;
                if(dib==null||w!=lastW||h!=lastH)
                {
                    var next=new Dib(DockDragGeometry.ResizePremultiplied(pixels,pixelWidth,pixelHeight,w,h),w,h);
                    var size=new Native.Point{X=w,Y=h};var origin=new Native.Point();var blend=new Blend{Operation=0,Alpha=246,Format=1};
                    bool success=UpdateLayeredWindow(hwnd,IntPtr.Zero,ref pos,ref size,next.Dc,ref origin,0,ref blend,2);
                    if(!success){next.Dispose();return false;}dib?.Dispose();dib=next;
                }
                else if(!Native.SetWindowPos(hwnd,IntPtr.Zero,pos.X,pos.Y,0,0,0x0010|0x0004|0x0001|0x0200))return false;
                lastX=pos.X;lastY=pos.Y;lastW=w;lastH=h;
                diagnosticFrame?.Invoke(Stopwatch.GetTimestamp(),pos,hwnd);return true;
            }
            if(stop.WaitOne(0)||!Present(pointer))return;
            ShowWindow(hwnd,4);ready.TrySetResult(true);
            long nextFrame=Stopwatch.GetTimestamp();long releasedAt=0;
            while(!stop.WaitOne(0))
            {
                // Handle native messages without waiting on the WPF dispatcher's
                // render priority or GiveFeedback events from the nested OLE loop.
                while(PeekMessage(out var msg,IntPtr.Zero,0,0,1)){if(msg.Id==0x12)return;TranslateMessage(ref msg);DispatchMessage(ref msg);}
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
                if(ReadPointer() is {} sample&&!Present(sample))break;
                long now=Stopwatch.GetTimestamp();long step=Math.Max(1,Stopwatch.Frequency/Math.Clamp(rate,30,360));
                nextFrame=Math.Max(nextFrame+step,now+step/4);double ms=1000d*(nextFrame-now)/Stopwatch.Frequency;
                long due=-Math.Max(1,(long)Math.Ceiling(ms*10000));
                if(timer!=IntPtr.Zero&&SetWaitableTimer(timer,ref due,0,IntPtr.Zero,IntPtr.Zero,false))
                {
                    // A message may arrive ahead of the timer: pump it next
                    // iteration, but do not resample or advance the deadline.
                    while(true){uint result=MsgWaitForMultipleObjectsEx(2,handles,uint.MaxValue,0x04FF,0x0004);if(result==0)return;if(result==1)break;if(result!=2)return;
                        while(PeekMessage(out var pending,IntPtr.Zero,0,0,1)){if(pending.Id==0x12)return;TranslateMessage(ref pending);DispatchMessage(ref pending);}}
                }
                else if(stop.WaitOne(Math.Max(1,(int)Math.Ceiling(ms))))return;
            }
        }
        catch{}
        finally
        {
            ready.TrySetResult(false);if(hwnd!=IntPtr.Zero)DestroyWindow(hwnd);dib?.Dispose();if(timer!=IntPtr.Zero)CloseHandle(timer);
        }
    }

    private sealed class Dib:IDisposable
    {
        internal IntPtr Dc {get;private set;}
        private IntPtr bitmap,previous;
        internal Dib(byte[] bgra,int width,int height)
        {
            try
            {
                Dc=CreateCompatibleDC(IntPtr.Zero);if(Dc==IntPtr.Zero)throw new InvalidOperationException("Cannot create drag memory DC.");
                var info=new BitmapInfo{Size=40,Width=width,Height=-height,Planes=1,BitCount=32};
                bitmap=CreateDIBSection(Dc,ref info,0,out var bits,IntPtr.Zero,0);if(bitmap==IntPtr.Zero||bits==IntPtr.Zero)throw new InvalidOperationException("Cannot allocate drag pixels.");
                Marshal.Copy(bgra,0,bits,bgra.Length);previous=SelectObject(Dc,bitmap);
                if(previous==IntPtr.Zero||previous==new IntPtr(-1))throw new InvalidOperationException("Cannot select drag bitmap.");
            }
            catch{Dispose();throw;}
        }
        public void Dispose(){if(Dc!=IntPtr.Zero&&previous!=IntPtr.Zero&&previous!=new IntPtr(-1))SelectObject(Dc,previous);if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);if(Dc!=IntPtr.Zero)DeleteDC(Dc);bitmap=previous=Dc=IntPtr.Zero;}
    }
    [StructLayout(LayoutKind.Sequential)]private struct BitmapInfo{public uint Size;public int Width,Height;public ushort Planes,BitCount;public uint Compression,SizeImage;public int XPerMeter,YPerMeter;public uint Used,Important;}
    [StructLayout(LayoutKind.Sequential)]private struct Blend{public byte Operation,Flags,Alpha,Format;}
    [StructLayout(LayoutKind.Sequential)]private struct NativeMessage{public IntPtr Hwnd;public uint Id;public IntPtr WParam,LParam;public uint Time;public Native.Point Point;public uint Private;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]private static extern IntPtr CreateWindowEx(uint exStyle,string className,string title,uint style,int x,int y,int width,int height,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr parameter);
    [DllImport("user32.dll")]private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]private static extern bool DestroyWindow(IntPtr hwnd);
    [DllImport("user32.dll")]private static extern bool ShowWindow(IntPtr hwnd,int command);
    [DllImport("user32.dll",SetLastError=true)]private static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dst,ref Native.Point position,ref Native.Point size,IntPtr src,ref Native.Point origin,uint key,ref Blend blend,uint flags);
    [DllImport("user32.dll")]private static extern bool PeekMessage(out NativeMessage message,IntPtr hwnd,uint min,uint max,uint remove);
    [DllImport("user32.dll")]private static extern bool TranslateMessage(ref NativeMessage message);
    [DllImport("user32.dll")]private static extern IntPtr DispatchMessage(ref NativeMessage message);
    [DllImport("user32.dll")]private static extern uint MsgWaitForMultipleObjectsEx(uint count,IntPtr[] handles,uint millis,uint mask,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]private static extern IntPtr CreateWaitableTimerEx(IntPtr attributes,string? name,uint flags,uint desiredAccess);
    [DllImport("kernel32.dll")]private static extern bool SetWaitableTimer(IntPtr timer,ref long due,int period,IntPtr callback,IntPtr arg,bool resume);
    [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
    [DllImport("gdi32.dll")]private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")]private static extern IntPtr CreateDIBSection(IntPtr dc,ref BitmapInfo info,uint usage,out IntPtr bits,IntPtr section,uint offset);
    [DllImport("gdi32.dll")]private static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")]private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")]private static extern bool DeleteDC(IntPtr dc);
}
