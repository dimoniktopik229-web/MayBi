using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

// Store fractions of the available travel, so a saved position survives DPI and monitor changes.
internal sealed class CapsuleDrag(App app,Window window,string key,Action move,Func<double>? grip=null)
{
    private Rect work;
    private Point start,pointer;
    private bool active;
    internal bool Active=>active;
    internal bool Placed=>app.Settings.CapsulePositions.ContainsKey(key);
    private double Width=>Math.Max(0,work.Width-window.ActualWidth);
    private double Height=>Math.Max(0,work.Height-window.ActualHeight);
    internal Point Place(Point fallback,Rect area)
    {
        work=area;
        if(active)return new(window.Left,window.Top);
        return Resolve(app.Settings,key,fallback,work,Width,Height);
    }
    internal static Point Resolve(Settings settings,string id,Point fallback,Rect area,double width,double height)
        =>settings.CapsulePositions.TryGetValue(id,out var p)
            ?new(area.Left+p[0]*width,area.Top+p[1]*height):fallback;

    private Point Screen(MouseEventArgs e)=>window.PointToScreen(e.GetPosition(window));
    private bool Grip(MouseEventArgs e)
    {
        var point=e.GetPosition(window);
        return Math.Abs(point.X-(grip?.Invoke()??SurfaceBorder.CapsuleGripX))<=5 && Math.Abs(point.Y-window.ActualHeight/2)<=9;
    }
    internal void Attach()
    {
        window.QueryCursor+=(_,e)=>{if(active||Grip(e)){e.Cursor=Cursors.SizeAll;e.Handled=true;}};
        window.PreviewMouseLeftButtonDown+=(_,e)=>
        {
            if(!Grip(e)||work.IsEmpty||work.Width<=0||!window.CaptureMouse())return;
            active=true;start=new(window.Left,window.Top);pointer=Screen(e);e.Handled=true;
        };
        window.PreviewMouseMove+=(_,e)=>
        {
            if(!active)return;
            var delta=VisualTreeHelper.GetDpi(window);
            var vector=Screen(e)-pointer;
            window.Left=Math.Clamp(start.X+vector.X/delta.DpiScaleX,work.Left,work.Left+Width);
            window.Top=Math.Clamp(start.Y+vector.Y/delta.DpiScaleY,work.Top,work.Top+Height);
            move();e.Handled=true;
        };
        window.PreviewMouseLeftButtonUp+=(_,e)=>
        {
            if(!active)return;
            active=false;window.ReleaseMouseCapture();e.Handled=true;
            if(window.Left==start.X&&window.Top==start.Y)return;
            app.Settings.CapsulePositions[key]=[Math.Clamp((window.Left-work.Left)/Math.Max(1,Width),0,1),
                Math.Clamp((window.Top-work.Top)/Math.Max(1,Height),0,1)];
            if(!app.DiagnosticMode)app.ChangeSettings();
            move();
        };
        window.LostMouseCapture+=(_,_)=>{
            if(!active)return;
            active=false;window.Left=start.X;window.Top=start.Y;move();
        };
        window.PreviewKeyDown+=(_,e)=>{if(active&&e.Key==Key.Escape){window.ReleaseMouseCapture();e.Handled=true;}};
    }
}
