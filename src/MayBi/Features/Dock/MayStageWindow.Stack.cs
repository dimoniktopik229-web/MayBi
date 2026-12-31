using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MayBi;

// Still pictures of the windows (approved mockup wn-stage). The compositor draws its live pictures as plain rectangles
// over everything WPF draws. So the windows behind the front one of a stack are stills that WPF rounds, dims and gives a
// shadow, and the live picture in front leaves out its four corners, where the rounded still shows through.
internal sealed partial class MayStageWindow
{
    private const int StillAgeMs=10_000,CornerStillAgeMs=60_000;
    private sealed class Still{internal uint Pid;internal long Taken;internal string Title="";internal ImageBrush? Picture;}
    // Under a live preview only the rounded corners of a still show, so it is taken far less often than the
    // ones that stick out behind a card. A new title usually means new contents.
    internal static bool StillDue(long age,bool cornersOnly,bool retitled)=>retitled||age>=(cornersOnly?CornerStillAgeMs:StillAgeMs);
    // Pointing at a card asks for a current picture of its window.
    private void RefreshStill(DockWindow window)
    {
        if(stills.TryGetValue(window.Handle,out var still)&&Environment.TickCount64-still.Taken>=StillAgeMs){still.Taken=0;TakeStill();}
    }
    private readonly Dictionary<IntPtr,Still> stills=[];
    private DispatcherTimer? stillTimer;
    private static int stillRunning;
    internal int DiagnosticStackPictures=>coordinator.Fixture?visual.Values.Sum(card=>card.LayerPictures):0;
    internal bool DiagnosticCornersFilled=>coordinator.Fixture&&thumbnails.Count>0&&thumbnails.Keys.All(h=>stills.TryGetValue(h,out var still)&&still.Picture!=null);

    // The front window of every card and the ones that stick out behind it, unless they must not be pictured.
    private IEnumerable<DockWindow> StillWindows()
    {
        foreach(var (front,card) in visual)
        {
            if(MayStagePolicy.Private(app.Settings,card.Window))continue;
            yield return card.Window;
            if(!collections.TryGetValue(front,out var group))continue;
            for(int depth=1;depth<=card.Dimensions.Layers.Length&&depth<group.Windows.Length;depth++)yield return group.Windows[depth];
        }
    }
    private void UpdateStills()
    {
        var wanted=StillWindows().Where(MayStageLiveSource).ToArray();
        foreach(var stale in stills.Where(pair=>!wanted.Any(w=>w.Handle==pair.Key&&w.Pid==pair.Value.Pid)).Select(pair=>pair.Key).ToArray())stills.Remove(stale);
        foreach(var (front,card) in visual)
        {
            var layers=new Brush?[card.Dimensions.Layers.Length];
            if(collections.TryGetValue(front,out var group)&&!MayStagePolicy.Private(app.Settings,card.Window))
                for(int index=0;index<layers.Length;index++)
                    if(layers.Length-index is var depth&&depth<group.Windows.Length&&stills.TryGetValue(group.Windows[depth].Handle,out var behind))layers[index]=behind.Picture;
            card.Pictures(stills.TryGetValue(front,out var still)?still.Picture:null,layers);
        }
        if(stillTimer==null){stillTimer=new(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(1)};stillTimer.Tick+=(_,_)=>TakeStill();}
        stillTimer.Start();
        if(wanted.Any(w=>!stills.ContainsKey(w.Handle)))TakeStill();
    }
    private void ReleaseStills(){stillTimer?.Stop();stills.Clear();foreach(var card in visual.Values)card.Pictures(null,[]);}

    // One window at a time and never on the interface thread: another app may answer slowly.
    private async void TakeStill()
    {
        if(closed||!IsVisible||stillTimer?.IsEnabled!=true)return;
        long now=Environment.TickCount64;
        var next=StillWindows().Where(MayStageLiveSource).Select(w=>(Window:w,Known:stills.TryGetValue(w.Handle,out var still)&&still.Pid==w.Pid?still:null))
            .Where(item=>item.Known==null||StillDue(now-item.Known.Taken,visual.ContainsKey(item.Window.Handle)&&thumbnails.ContainsKey(item.Window.Handle),item.Known.Title!=item.Window.Title))
            .OrderBy(item=>item.Known?.Taken??long.MinValue).FirstOrDefault().Window;
        if(next==null||Interlocked.CompareExchange(ref stillRunning,1,0)!=0)return;
        try
        {
            double size=SurfaceSettings.MayStagePreviewSize*VisualTreeHelper.GetDpi(this).DpiScaleX;
            var image=await Task.Run(()=>{try{return CaptureStill(next.Handle,size);}catch(Exception){return null;}finally{Interlocked.Exchange(ref stillRunning,0);}});
            if(closed||!IsVisible||stillTimer?.IsEnabled!=true)return;
            var old=stills.TryGetValue(next.Handle,out var known)&&known.Pid==next.Pid?known.Picture:null;
            if(image!=null){old=new ImageBrush(image){Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Top};old.Freeze();}
            stills[next.Handle]=new(){Pid=next.Pid,Taken=Environment.TickCount64,Title=next.Title,Picture=old};
            UpdateStills();
        }
        catch(Exception ex){app.Store.Log(ex);}
    }
    private static BitmapSource? CaptureStill(IntPtr window,double size)
    {
        if(IsHungAppWindow(window)||!Native.GetWindowRect(window,out var outer))return null;
        if(DwmGetWindowAttribute(window,9,out Native.Rect frame,Marshal.SizeOf<Native.Rect>())!=0)frame=outer;
        using var full=ScreenshotImage.PrintWindowBitmap(window);
        return ScreenshotImage.Shrink(full,new(frame.Left-outer.Left,frame.Top-outer.Top,frame.Right-frame.Left,frame.Bottom-frame.Top),size);
    }
    [DllImport("user32.dll")]private static extern bool IsHungAppWindow(IntPtr window);
    [DllImport("dwmapi.dll")]private static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out Native.Rect value,int size);
}
