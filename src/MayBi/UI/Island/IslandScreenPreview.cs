using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// "Show on my screen": the draft island stands on the real screen for three seconds.
// It is a separate, click-through picture, so nothing is saved or applied.
internal sealed class IslandScreenPreview : Window
{
    private readonly Settings draft;
    private IslandScreenPreview(Settings draft)
    {
        this.draft=draft;
        WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=true;IsHitTestVisible=false;Focusable=false;
        Width=draft.Width;Height=draft.Height;
        var surface=new IslandSurface{Width=draft.Width,Height=draft.Height,SurfaceWidth=draft.Width,SurfaceHeight=draft.Height,Radius=draft.Radius,
            Notch=draft.Preset=="Mac"&&draft.DockEdge=="Top",Fill=IslandSurface.Material(draft.Background),GlassStyle=draft.GlassStyle,GlassStrength=draft.GlassStrength};
        var clock=new TextBlock{Text=DateTime.Now.ToString(draft.Clock24Hour?"HH:mm":"h:mm tt"),Foreground=Brushes.White,FontSize=13,FontWeight=FontWeights.SemiBold,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        var root=new Grid();root.Children.Add(surface);root.Children.Add(clock);Content=root;
        SourceInitialized+=(_,_)=>Place();
    }
    private void Place()
    {
        var handle=new WindowInteropHelper(this).Handle;
        // Transparent to the pointer, hidden from Alt+Tab and never activated.
        Native.SetWindowLong(handle,-20,Native.GetWindowLong(handle,-20)|0x20|0x80|0x08000000);
        var screen=Native.ChooseScreen(draft);double scale=Native.Scale(screen);
        var bounds=draft.DockEdge=="Top"?screen.Bounds:screen.WorkingArea;
        int width=(int)Math.Ceiling(draft.Width*scale),height=(int)Math.Ceiling(draft.Height*scale);
        var point=MonitorFollowPolicy.Place(draft,bounds,scale,width,height,false);
        SetWindowPos(handle,new IntPtr(-1),point.X,point.Y,width,height,0x0010);
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")]private static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);

    private static IslandScreenPreview? current;
    private static DispatcherTimer? timer;
    internal static void Stand(Settings draft,Window? island)
    {
        Dismiss(island);
        current=new(draft);if(island!=null)island.Opacity=0;
        timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
        timer.Tick+=(_,_)=>Dismiss(island);
        current.Show();timer.Start();
    }
    private static void Dismiss(Window? island)
    {
        timer?.Stop();timer=null;
        if(current==null)return;
        current.Close();current=null;
        if(island!=null)island.Opacity=Accessibility.HighContrast?1:(Application.Current as App)?.Settings.Opacity??1;
    }
}
