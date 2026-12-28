using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MayBi;

// Asks Windows to keep the height of the strip free above the windows, the way the taskbar does.
// Windows takes the place back by itself when the window of the strip is gone, also after a crash.
internal sealed class MayFinderTopReserve:IDisposable
{
    private IntPtr window;
    private (System.Drawing.Rectangle Screen,int Height)? kept;
    internal bool Active=>window!=IntPtr.Zero;
    internal void Keep(Window host,bool wanted,double height,System.Windows.Forms.Screen? screen)
    {
        if(!wanted||screen==null){Dispose();return;}
        var handle=new WindowInteropHelper(host).Handle;if(handle==IntPtr.Zero)return;
        int pixels=(int)Math.Ceiling(height*Native.Scale(screen));
        if(window==handle&&kept==(screen.Bounds,pixels))return;
        if(window!=handle)
        {
            Dispose();var add=Data(handle);if(SHAppBarMessage(0,ref add)==UIntPtr.Zero)return;window=handle;
        }
        var data=Data(handle);data.Edge=1;
        data.Bounds=new(){Left=screen.Bounds.Left,Top=screen.Bounds.Top,Right=screen.Bounds.Right,Bottom=screen.Bounds.Top+pixels};
        SHAppBarMessage(2,ref data);data.Bounds.Bottom=data.Bounds.Top+pixels;SHAppBarMessage(3,ref data);
        kept=(screen.Bounds,pixels);
    }
    public void Dispose()
    {
        if(window==IntPtr.Zero)return;var data=Data(window);SHAppBarMessage(1,ref data);window=IntPtr.Zero;kept=null;
    }
    // The message number is only a valid address: the strip has nothing to answer.
    private static AppBarData Data(IntPtr handle)=>new(){Size=(uint)Marshal.SizeOf<AppBarData>(),Window=handle,Message=0x8000+0x4D};
    [StructLayout(LayoutKind.Sequential)]private struct AppBarData{internal uint Size;internal IntPtr Window;internal uint Message,Edge;internal Native.Rect Bounds;internal IntPtr Extra;}
    [DllImport("shell32.dll")]private static extern UIntPtr SHAppBarMessage(uint message,ref AppBarData data);
}
