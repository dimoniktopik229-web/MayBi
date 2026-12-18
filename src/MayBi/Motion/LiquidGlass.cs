using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace MayBi;

// Liquid glass. The picture behind a panel stays sharp; near the rim it bends outward like the edge of a
// thick lens, the colours split a little, and a bright line catches the light. WPF cannot read what other
// windows draw, so the picture behind is the wallpaper, read from its file; when another window sits
// between the panel and the desktop, the panel keeps its usual glass so it never shows the wrong thing.
internal static class LiquidGlass
{
    internal sealed record Backdrop(string Key,byte[] Pixels,int Width,int Height,Rect Image,Rect Monitor,Color Fill,string Placement);

    private static readonly Dictionary<string,Backdrop?> backdrops=new(StringComparer.Ordinal);
    private static readonly HashSet<string> loading=new(StringComparer.Ordinal);
    private static readonly List<WeakReference<UIElement>> surfaces=new();
    private static readonly ConditionalWeakTable<UIElement,Cached> cache=new();
    private static readonly ConditionalWeakTable<Window,List<WeakReference<UIElement>>> movers=new();
    private static DispatcherTimer? watch;
    private static bool hooked;
    private static int generation;

    internal readonly record struct Lens(int Generation,Backdrop Backdrop,Rect Area,double Radius,int Strength);
    internal readonly record struct Request(IntPtr Handle,Lens Lens,bool ProbeOnly);

    // One in flight and one replaceable request per surface. Workers never receive a Visual.
    internal sealed class Work(Dispatcher dispatcher,Func<IntPtr,Rect,bool> covered,Action<Request,bool,BitmapSource?> apply)
    {
        private Request? pending;
        private bool running;
        internal void Submit(Request request)
        {
            pending=request;
            if(!running)Start(request);
        }
        private void Start(Request request)
        {
            running=true;
            _=Task.Run(()=>
            {
                var lens=request.Lens;
                bool blocked=true;BitmapSource? image=null;
                try
                {
                    blocked=covered(request.Handle,lens.Area);
                    if(!blocked&&!request.ProbeOnly)image=Bend(lens.Backdrop,lens.Area,lens.Radius,lens.Strength/100.0);
                }
                catch(Exception){/* A disappearing window or failed bitmap must not stop the next request. */}
                if(dispatcher.HasShutdownStarted)return;
                dispatcher.BeginInvoke(DispatcherPriority.Background,()=>
                {
                    running=false;
                    if(pending is not {} latest)return;
                    if(latest!=request){Start(latest);return;}
                    pending=null;
                    apply(request,blocked,image);
                });
            });
        }
    }

    private sealed class Cached
    {
        internal Lens? Key;
        internal Request? Wanted;
        internal Work? Worker;
        internal BitmapSource? Image;
        internal bool Occluded;
        internal bool Painted;
        internal Rect Local;
        internal bool Untransformed;
        internal long Changed;
        internal DispatcherTimer? Settle;
    }

    internal static bool Wanted(string surface)
    {
        var s=App.Current?.Settings;
        return s!=null&&s.LiquidGlassOn(surface)&&!s.EcoMode&&!Motion.SimplifyEffects&&!Accessibility.HighContrast;
    }

    internal static double Tint=>(App.Current?.Settings?.LiquidGlassTint??22)/100.0;

    // Surfaces that draw liquid glass sign up so they repaint when the wallpaper changes or a window moves over them.
    internal static void Track(UIElement surface)
    {
        Hook();
        surfaces.RemoveAll(r=>!r.TryGetTarget(out _));
        if(!surfaces.Any(r=>r.TryGetTarget(out var known)&&ReferenceEquals(known,surface)))
        {
            surfaces.Add(new(surface));
            // A panel that moves shows a different part of the wallpaper.
            if(Window.GetWindow(surface) is {} window)
            {
                var children=movers.GetOrCreateValue(window);
                if(children.Count==0)window.LocationChanged+=Moved;
                children.Add(new(surface));
            }
        }
        watch??=new DispatcherTimer(TimeSpan.FromMilliseconds(900),DispatcherPriority.Background,(_,_)=>Watch(),Dispatcher.CurrentDispatcher);
        if(!watch.IsEnabled)watch.Start();
    }

    private static void Moved(object? sender,EventArgs args)
    {
        if(sender is not Window window||!movers.TryGetValue(window,out var children))return;
        children.RemoveAll(r=>!r.TryGetTarget(out var s)||Window.GetWindow(s)!=window);
        if(children.Count==0)window.LocationChanged-=Moved;
        foreach(var reference in children)
            if(reference.TryGetTarget(out var s)&&s.IsVisible&&s.IsArrangeValid)s.InvalidateVisual();
    }

    private static void Hook()
    {
        if(hooked)return;
        hooked=true;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged+=(_,e)=>
        {
            if(e.Category is not (Microsoft.Win32.UserPreferenceCategory.Desktop or Microsoft.Win32.UserPreferenceCategory.General))return;
            System.Windows.Application.Current?.Dispatcher.BeginInvoke(()=>{backdrops.Clear();generation++;Repaint();});
        };
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=(_,_)=>System.Windows.Application.Current?.Dispatcher.BeginInvoke(()=>{backdrops.Clear();generation++;Repaint();});
    }

    // After a settings change: every panel that may draw the lens looks again, including ones not tracked yet.
    internal static void RefreshAll()
    {
        Repaint();
        if(System.Windows.Application.Current is not {} app)return;
        foreach(Window window in app.Windows)
        {
            if(window is SettingsWindow)continue;
            var pending=new Stack<DependencyObject>();pending.Push(window);
            while(pending.Count>0)
            {
                var node=pending.Pop();
                if(node is SurfaceBorder or IslandSurface or LiquidShapeLayer)((UIElement)node).InvalidateVisual();
                if(node is LiquidShapeLayer layer)layer.Refresh();
                int count=node is Visual or System.Windows.Media.Media3D.Visual3D?VisualTreeHelper.GetChildrenCount(node):0;
                for(int i=0;i<count;i++)pending.Push(VisualTreeHelper.GetChild(node,i));
            }
        }
    }

    private static void Repaint()
    {
        foreach(var reference in surfaces.ToArray())
            if(reference.TryGetTarget(out var surface))surface.InvalidateVisual();
    }

    // Windows move over and away from panels without telling them, so the tracked panels look again now and then.
    private static void Watch()
    {
        surfaces.RemoveAll(r=>!r.TryGetTarget(out var s)||!s.IsVisible&&PresentationSource.FromVisual(s)==null);
        if(surfaces.Count==0){watch?.Stop();return;}
        foreach(var reference in surfaces.ToArray())
        {
            if(!reference.TryGetTarget(out var surface)||!surface.IsVisible||surface is not FrameworkElement element)continue;
            if(!cache.TryGetValue(surface,out var known))continue;
            var area=ScreenArea(element,known.Local,known.Untransformed);
            if(area is not {} rect)continue;
            if(known.Wanted is not {} request||request.Lens.Area!=rect||request.Lens.Generation!=generation)
            {if(known.Wanted!=null)surface.InvalidateVisual();continue;}
            known.Worker?.Submit(request with{ProbeOnly=known.Key==request.Lens||request.ProbeOnly});
        }
    }

    // Where a part of the surface sits on screen. A surface that grows in with a scale animation is placed
    // by its layout alone, so the bent picture is made once and the animation only stretches it.
    private static Rect? ScreenArea(Visual surface,Rect local,bool untransformed=false)
    {
        if(local.Width<2||local.Height<2||PresentationSource.FromVisual(surface)==null)return null;
        try
        {
            if(untransformed&&VisualTreeHelper.GetParent(surface) is Visual parent)
            {
                var offset=VisualTreeHelper.GetOffset(surface);
                local.Offset(offset);
                return new Rect(parent.PointToScreen(local.TopLeft),parent.PointToScreen(local.BottomRight));
            }
            var a=surface.PointToScreen(local.TopLeft);var b=surface.PointToScreen(local.BottomRight);
            return new Rect(a,b);
        }
        catch(InvalidOperationException){return null;}
    }

    // The bent backdrop for one surface, or null when it should keep its usual glass.
    internal static BitmapSource? Render(UIElement surface,Rect local,double radius,bool untransformed=false)
    {
        // Settings shows its own pictures of these panels; bending the wallpaper there would be wrong.
        if(Window.GetWindow(surface) is null or SettingsWindow)return null;
        if(ScreenArea(surface,local,untransformed) is not {} area)return null;
        var size=local.Size;
        var known=cache.GetOrCreateValue(surface);
        known.Local=local;known.Untransformed=untransformed;
        if(PresentationSource.FromVisual(surface) is not HwndSource source)return null;
        bool first=!known.Painted;known.Painted=true;
        var screen=Forms.Screen.FromRectangle(new System.Drawing.Rectangle((int)area.X,(int)area.Y,Math.Max(1,(int)area.Width),Math.Max(1,(int)area.Height)));
        var backdrop=For(screen);
        if(backdrop==null){Explain(surface,"the wallpaper picture is not ready or cannot be read");return known.Occluded?null:known.Image;}
        double pixelsPerDip=area.Width/Math.Max(1,size.Width);
        int strength=App.Current?.Settings?.LiquidGlassStrength??60;
        var key=new Lens(generation,backdrop,area,radius*pixelsPerDip,strength);
        if(known.Worker==null)
        {
            var weak=new WeakReference<UIElement>(surface);
            known.Worker=new(surface.Dispatcher,Occluded,(request,blocked,image)=>
            {
                if(request.Lens.Generation!=generation||!weak.TryGetTarget(out var target)||
                    PresentationSource.FromVisual(target) is not HwndSource host||host.Handle!=request.Handle||
                    ScreenArea(target,known.Local,known.Untransformed)!=request.Lens.Area)return;
                bool changed=known.Occluded!=blocked;
                known.Occluded=blocked;
                if(image!=null){known.Key=request.Lens;known.Image=image;changed=true;}
                if(changed)target.InvalidateVisual();
            });
            // A newly created surface can find a warm wallpaper. Preserve its very first paint.
            // The island already exists before hover, including when it started covered.
            if(first)
            {
                known.Occluded=Occluded(source.Handle,area);
                if(!known.Occluded){known.Image=Bend(backdrop,area,key.Radius,strength/100.0);known.Key=key;}
                known.Wanted=new(source.Handle,key,known.Key==key);
            }
        }
        if(known.Wanted?.Lens!=key||known.Wanted?.Handle!=source.Handle)
        {
        // While a panel grows or slides, the last picture is stretched and the new one is made once it rests.
        long now=Environment.TickCount64;
        bool moving=known.Image!=null&&known.Key!=key&&now-known.Changed<160&&known.Key?.Generation==generation;
        known.Changed=now;
        if(moving)
        {
            known.Settle??=SettleTimer(known,surface);
            known.Settle.Stop();known.Settle.Start();
        }
        else known.Settle?.Stop();
        var next=new Request(source.Handle,key,moving||known.Key==key);
        known.Wanted=next;known.Worker.Submit(next);
        }
        Explain(surface,known.Occluded?"another window lies under it":"");
        return known.Occluded?null:known.Image;
    }

    private static DispatcherTimer SettleTimer(Cached known,UIElement surface)
    {
        var weak=new WeakReference<UIElement>(surface);
        return new(TimeSpan.FromMilliseconds(180),DispatcherPriority.Background,(_,_)=>
        {
            known.Settle?.Stop();
            if(known.Wanted is not {} request||!weak.TryGetTarget(out var s)||!s.IsVisible)return;
            var next=request with{ProbeOnly=false};
            known.Wanted=next;known.Worker?.Submit(next);
        },surface.Dispatcher);
    }

    internal static int Generation=>generation;

    private static string islandReason="";
    private static int islandNotes;
    private static void Explain(UIElement surface,string reason)
    {
        if(surface is not IslandSurface||reason==islandReason||islandNotes>=30)return;
        islandReason=reason;if(reason.Length==0)return;
        islandNotes++;if(App.Current?.Store is {} store)_=Task.Run(()=>store.Note("Island glass is off: "+reason+"."));
    }

    // Applied settings repaint every panel when a lens switch, the strength or the tint changed.
    private static bool attached;
    private static string applied="";
    internal static void Attach(App app)
    {
        if(attached)return;
        attached=true;
        applied=Signature(app.Settings);
        app.SettingsChanged+=()=>
        {
            string next=Signature(app.Settings);
            if(next==applied)return;
            applied=next;
            app.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(RefreshAll));
        };
    }
    private static string Signature(Settings s)=>$"{s.LiquidGlass}|{s.LiquidGlassDock}|{s.LiquidGlassIsland}|{s.LiquidGlassCapsules}|{s.LiquidGlassFinder}|{s.LiquidGlassStrength}|{s.LiquidGlassTint}|{s.EcoMode}";

    // Pieces for the side-by-side example in Settings: the wallpaper itself, and the same spot bent by the lens.
    internal static bool DemoReady(Forms.Screen screen)=>For(screen)!=null;
    internal static BitmapSource? DemoPicture(Forms.Screen screen,Rect device,int width,int height)
    {
        if(For(screen) is not {} b||width<1||height<1)return null;
        var pixels=new byte[width*height*4];
        for(int row=0;row<height;row++)
            for(int col=0;col<width;col++)
            {
                Sample(b,device.X+(col+.5)*device.Width/width,device.Y+(row+.5)*device.Height/height,out double r,out double g,out double bl);
                int i=(row*width+col)*4;pixels[i]=(byte)bl;pixels[i+1]=(byte)g;pixels[i+2]=(byte)r;pixels[i+3]=255;
            }
        var bitmap=BitmapSource.Create(width,height,96,96,PixelFormats.Bgra32,null,pixels,width*4);bitmap.Freeze();return bitmap;
    }
    internal static BitmapSource? DemoBend(Forms.Screen screen,Rect device,double radius,double strength)
        =>For(screen) is {} b?Bend(b,device,radius,strength):null;

    private static Backdrop? For(Forms.Screen screen)
    {
        string name=screen.DeviceName;
        if(backdrops.TryGetValue(name,out var ready))return ready;
        if(loading.Add(name))
        {
            int started=generation;
            var dispatcher=Dispatcher.CurrentDispatcher;
            Task.Run(async()=>
            {
                var result=await MayDockLibraryWallpaper.LoadAsync(new LibraryWallpaperRequest(screen,""));
                Backdrop? made=null;
                if(result.Source is {} source)
                {
                    if(result.Image is {} image)
                    {
                        var bgra=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
                        int w=bgra.PixelWidth,h=bgra.PixelHeight;var pixels=new byte[w*h*4];bgra.CopyPixels(pixels,w*4,0);
                        var placed=MayDockLibraryWallpaper.ImageBounds(source.Placement,result.Natural,source.Monitor,source.Desktop);
                        made=new(result.Key,pixels,w,h,placed,source.Monitor,source.Background,source.Placement);
                    }
                    // A wallpaper file that could not be read (it is being rewritten) is not a black desktop:
                    // panels keep their usual glass until the next change.
                    else if(source.Path.Length==0)made=new(result.Key,[],0,0,Rect.Empty,source.Monitor,source.Background,source.Placement);
                }
                await dispatcher.InvokeAsync(()=>
                {
                    loading.Remove(name);
                    if(started!=generation)return;
                    backdrops[name]=made;
                    Repaint();
                });
            });
        }
        return null;
    }

    // Wallpaper colour at a point on the monitor, in device pixels, read with bilinear filtering.
    private static void Sample(Backdrop b,double x,double y,out double r,out double g,out double bl)
    {
        if(b.Width==0||b.Image.IsEmpty){r=b.Fill.R;g=b.Fill.G;bl=b.Fill.B;return;}
        // A panel on the screen edge bends outward past the screen, where there is no picture: the edge pixel is
        // repeated there. Without this the rim of the island and the capsules turned black.
        x=OnMonitor(x,b.Monitor.Left,b.Monitor.Width);y=OnMonitor(y,b.Monitor.Top,b.Monitor.Height);
        double u=(x-b.Monitor.X-b.Image.X)*b.Width/b.Image.Width-.5,v=(y-b.Monitor.Y-b.Image.Y)*b.Height/b.Image.Height-.5;
        if(b.Placement=="Tile"){u=((u%b.Width)+b.Width)%b.Width;v=((v%b.Height)+b.Height)%b.Height;}
        else if(u<-1||v<-1||u>b.Width||v>b.Height){r=b.Fill.R;g=b.Fill.G;bl=b.Fill.B;return;}
        int x0=(int)Math.Floor(u),y0=(int)Math.Floor(v);double fx=u-x0,fy=v-y0;
        int xa=Math.Clamp(x0,0,b.Width-1),xb=Math.Clamp(x0+1,0,b.Width-1),ya=Math.Clamp(y0,0,b.Height-1),yb=Math.Clamp(y0+1,0,b.Height-1);
        int i00=(ya*b.Width+xa)*4,i10=(ya*b.Width+xb)*4,i01=(yb*b.Width+xa)*4,i11=(yb*b.Width+xb)*4;
        var p=b.Pixels;
        double w00=(1-fx)*(1-fy),w10=fx*(1-fy),w01=(1-fx)*fy,w11=fx*fy;
        bl=p[i00]*w00+p[i10]*w10+p[i01]*w01+p[i11]*w11;
        g=p[i00+1]*w00+p[i10+1]*w10+p[i01+1]*w01+p[i11+1]*w11;
        r=p[i00+2]*w00+p[i10+2]*w10+p[i01+2]*w01+p[i11+2]*w11;
    }

    internal static double OnMonitor(double value,double start,double length)=>Math.Clamp(value,start+.5,start+Math.Max(.5,length-.5));

    // Signed distance to a rounded rectangle centred at the origin (negative inside) and its outward direction.
    internal static double Distance(double x,double y,double halfWidth,double halfHeight,double radius,out double nx,out double ny)
    {
        double qx=Math.Abs(x)-(halfWidth-radius),qy=Math.Abs(y)-(halfHeight-radius);
        double sx=x<0?-1:1,sy=y<0?-1:1;
        if(qx>0&&qy>0)
        {
            double length=Math.Sqrt(qx*qx+qy*qy);
            nx=sx*qx/length;ny=sy*qy/length;
            return length-radius;
        }
        if(qx>qy){nx=sx;ny=0;}else{nx=0;ny=sy;}
        return Math.Max(qx,qy)-radius;
    }

    internal static BitmapSource Bend(Backdrop b,Rect area,double radius,double strength)
    {
        // Work at up to 1400 × 420 pixels; WPF stretches the result smoothly over larger panels.
        double scale=Math.Min(1,Math.Min(1400/area.Width,420/area.Height));
        int w=Math.Max(2,(int)Math.Round(area.Width*scale)),h=Math.Max(2,(int)Math.Round(area.Height*scale));
        var pixels=new byte[w*h*4];
        double hw=area.Width/2,hh=area.Height/2,cx=area.X+hw,cy=area.Y+hh;
        radius=Math.Clamp(radius,0,Math.Min(hw,hh));
        // The bending band follows the panel's thickness, so slim capsules and a tall dock both look like lenses.
        double band=Math.Min(Math.Min(hw,hh)*.92,Math.Max(10,Math.Min(area.Width,area.Height)*.42));
        double depth=band*(.55+1.1*strength);
        Parallel.For(0,h,row=>
        {
            for(int col=0;col<w;col++)
            {
                double x=area.X+(col+.5)/scale,y=area.Y+(row+.5)/scale;
                double d=Distance(x-cx,y-cy,hw,hh,radius,out double nx,out double ny);
                double inside=-d;
                double r,g,bl;
                if(inside<band)
                {
                    double t=1-Math.Max(0,inside)/band;
                    double bend=t*t*t*depth;
                    // Red bends a little more than blue, which gives the thin colour fringe at the rim.
                    Sample(b,x+nx*bend*1.10,y+ny*bend*1.10,out r,out _,out _);
                    Sample(b,x+nx*bend,y+ny*bend,out _,out g,out _);
                    Sample(b,x+nx*bend*.90,y+ny*bend*.90,out _,out _,out bl);
                    // The rim itself is brighter where the light is caught.
                    double lift=1+.10*t*t;
                    r*=lift;g*=lift;bl*=lift;
                }
                else
                {
                    // The middle magnifies a touch, as a real slab of glass does.
                    Sample(b,cx+(x-cx)*.975,cy+(y-cy)*.975,out r,out g,out bl);
                }
                int i=(row*w+col)*4;
                pixels[i]=(byte)Math.Clamp(bl,0,255);pixels[i+1]=(byte)Math.Clamp(g,0,255);pixels[i+2]=(byte)Math.Clamp(r,0,255);pixels[i+3]=255;
            }
        });
        var bitmap=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,w*4);
        bitmap.Freeze();
        return bitmap;
    }

    // The bright edge that sells the effect: strong at the top left, faint at the bottom right.
    internal static void DrawRim(DrawingContext dc,Geometry contour,Rect bounds)
    {
        var light=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=new(1,1)};
        light.GradientStops.Add(new(Color.FromArgb(220,255,255,255),0));
        light.GradientStops.Add(new(Color.FromArgb(40,255,255,255),.35));
        light.GradientStops.Add(new(Color.FromArgb(18,255,255,255),.65));
        light.GradientStops.Add(new(Color.FromArgb(150,255,255,255),1));
        light.Freeze();
        var sheen=new LinearGradientBrush{StartPoint=new(.5,0),EndPoint=new(.5,1)};
        sheen.GradientStops.Add(new(Color.FromArgb(46,255,255,255),0));
        sheen.GradientStops.Add(new(Color.FromArgb(0,255,255,255),.45));
        sheen.Freeze();
        dc.PushClip(contour);
        dc.DrawRectangle(sheen,null,bounds);
        dc.DrawGeometry(null,new Pen(light,2.4),contour);
        dc.Pop();
        var shade=new Pen(new SolidColorBrush(Color.FromArgb(60,0,0,0)),.6);shade.Freeze();
        dc.DrawGeometry(null,shade,contour);
    }

    // True when another program's window lies between this panel and the desktop.
    private static bool Occluded(IntPtr own,Rect area)
    {
        var r=new RECT{Left=(int)area.Left,Top=(int)area.Top,Right=(int)area.Right,Bottom=(int)area.Bottom};
        uint self=(uint)Environment.ProcessId;
        var name=new StringBuilder(64);
        for(IntPtr next=GetWindow(own,2),n=0;next!=IntPtr.Zero&&n<512;next=GetWindow(next,2),n++)
        {
            if(!IsWindowVisible(next)||IsIconic(next))continue;
            if(!GetWindowRect(next,out var w)||w.Right<=r.Left||w.Left>=r.Right||w.Bottom<=r.Top||w.Top>=r.Bottom)continue;
            if(DwmGetWindowAttribute(next,14,out int cloaked,4)==0&&cloaked!=0)continue;
            GetWindowThreadProcessId(next,out uint process);
            if(process==self)continue;
            name.Clear();GetClassName(next,name,64);
            string kind=name.ToString();
            if(kind is "Progman" or "WorkerW")return false;
            // Click-through overlays draw nothing solid.
            long style=GetWindowLongPtr(next,-20).ToInt64();
            if((style&0x20)!=0)continue;
            return true;
        }
        return false;
    }

    [StructLayout(LayoutKind.Sequential)]private struct RECT{public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")]private static extern IntPtr GetWindow(IntPtr hwnd,uint command);
    [DllImport("user32.dll")]private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")]private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")]private static extern bool GetWindowRect(IntPtr hwnd,out RECT rect);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint process);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetClassName(IntPtr hwnd,StringBuilder name,int count);
    [DllImport("user32.dll")]private static extern IntPtr GetWindowLongPtr(IntPtr hwnd,int index);
    [DllImport("dwmapi.dll")]private static extern int DwmGetWindowAttribute(IntPtr hwnd,int attribute,out int value,int size);
}

// Liquid glass under a shape drawn by a Path, such as the dock's rail. It sits right behind the path,
// follows its transform and opacity, and paints nothing while the effect is off or the desktop is covered.
internal sealed class LiquidShapeLayer:FrameworkElement
{
    private readonly System.Windows.Shapes.Path shape;
    private readonly string kind;
    private readonly Func<double> radius;
    internal event Action<bool>? ActiveChanged;
    private bool active;
    internal bool Active=>active;

    internal LiquidShapeLayer(System.Windows.Shapes.Path shape,string kind,Func<double> radius)
    {
        this.shape=shape;this.kind=kind;this.radius=radius;
        IsHitTestVisible=false;
        SetBinding(OpacityProperty,new System.Windows.Data.Binding(nameof(Opacity)){Source=shape});
        SetBinding(RenderTransformProperty,new System.Windows.Data.Binding(nameof(RenderTransform)){Source=shape});
        SetBinding(RenderTransformOriginProperty,new System.Windows.Data.Binding(nameof(RenderTransformOrigin)){Source=shape});
        SetBinding(HorizontalAlignmentProperty,new System.Windows.Data.Binding(nameof(HorizontalAlignment)){Source=shape});
        SetBinding(VerticalAlignmentProperty,new System.Windows.Data.Binding(nameof(VerticalAlignment)){Source=shape});
        SetBinding(MarginProperty,new System.Windows.Data.Binding(nameof(Margin)){Source=shape});
        // LayoutUpdated fires for every layout pass in the window, so only a new size or outline repaints.
        shape.LayoutUpdated+=(_,_)=>
        {
            bool changed=false;
            if(Width!=shape.ActualWidth||Height!=shape.ActualHeight){Width=shape.ActualWidth;Height=shape.ActualHeight;changed=true;}
            if(!ReferenceEquals(drawn,shape.Data)){drawn=shape.Data;changed=true;}
            if(changed)InvalidateVisual();
        };
    }
    private Geometry? drawn;

    // Settings changes reach the layer through this, since nothing in its layout changes.
    internal void Refresh()=>InvalidateVisual();

    private void SetActive(bool value)
    {
        if(active==value)return;
        active=value;
        Dispatcher.BeginInvoke(()=>ActiveChanged?.Invoke(value));
    }

    protected override void OnRender(DrawingContext dc)
    {
        if(!LiquidGlass.Wanted(kind)||shape.Data is not {} data||data.Bounds.IsEmpty){SetActive(false);return;}
        LiquidGlass.Track(this);
        var bounds=data.Bounds;
        if(LiquidGlass.Render(this,bounds,radius(),true) is not {} bent){SetActive(false);return;}
        SetActive(true);
        dc.PushClip(data);dc.DrawImage(bent,bounds);dc.Pop();
        LiquidGlass.DrawRim(dc,data,bounds);
    }
}

// The example in Settings: a strip of the real wallpaper with the usual glass on the left and the lens on the right,
// so the difference shows before the effect is switched on.
internal sealed class LensDemo:FrameworkElement
{
    private readonly Func<int> strength;
    private readonly Func<double> tint;
    private string key="";
    private BitmapSource? back,plain,bent;

    internal LensDemo(Func<int> strength,Func<double> tint)
    {
        this.strength=strength;this.tint=tint;
        Height=156;Margin=new(0,6,0,10);IsHitTestVisible=false;
        Loaded+=(_,_)=>LiquidGlass.Track(this);
    }

    internal void Refresh()=>InvalidateVisual();

    protected override void OnRender(DrawingContext dc)
    {
        double w=ActualWidth,h=ActualHeight;
        if(w<80||h<60)return;
        var frame=new RectangleGeometry(new Rect(0,0,w,h),14,14);
        var screen=Forms.Screen.PrimaryScreen;
        double cw=Math.Min(w*.38,260),ch=Math.Min(h*.4,cw*.38);
        var left=new Rect(w*.25-cw/2,h*.46-ch/2,cw,ch);var right=new Rect(w*.75-cw/2,h*.46-ch/2,cw,ch);
        dc.PushClip(frame);
        if(screen==null||Accessibility.HighContrast||!LiquidGlass.DemoReady(screen))
        {
            var placeholder=new LinearGradientBrush(Color.FromRgb(58,92,140),Color.FromRgb(196,120,90),20);placeholder.Freeze();
            dc.DrawRectangle(placeholder,null,new Rect(0,0,w,h));
            dc.Pop();
            return;
        }
        // The strip shows the middle of the main monitor's wallpaper at its real scale, so the lens looks as it will.
        var monitor=screen.Bounds;
        double perDip=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        double regionWidth=Math.Min(monitor.Width,w*perDip*1.15),regionHeight=regionWidth*h/w;
        var region=new Rect(monitor.X+(monitor.Width-regionWidth)/2,monitor.Y+(monitor.Height-regionHeight)*.55,regionWidth,regionHeight);
        double scale=regionWidth/w;
        Rect Device(Rect r)=>new(region.X+r.X*scale,region.Y+r.Y*scale,r.Width*scale,r.Height*scale);
        int power=strength();
        string next=$"{LiquidGlass.Generation}|{w:0}|{h:0}|{perDip:0.##}|{power}";
        if(next!=key||back==null)
        {
            key=next;
            back=LiquidGlass.DemoPicture(screen,region,(int)Math.Min(1400,w*perDip),(int)Math.Min(600,h*perDip));
            // A tiny copy stretched back up reads as the blur of the usual glass.
            plain=LiquidGlass.DemoPicture(screen,Device(left),Math.Max(4,(int)(cw/9)),Math.Max(2,(int)(ch/9)));
            bent=LiquidGlass.DemoBend(screen,Device(right),ch/2*scale,power/100.0);
        }
        if(back!=null)dc.DrawImage(back,new Rect(0,0,w,h));
        var usual=new LinearGradientBrush(Color.FromArgb(178,45,47,49),Color.FromArgb(166,26,28,30),45);usual.Freeze();
        var leftShape=new RectangleGeometry(left,ch/2,ch/2);var rightShape=new RectangleGeometry(right,ch/2,ch/2);
        dc.PushClip(leftShape);
        if(plain!=null)dc.DrawImage(plain,left);
        dc.DrawGeometry(usual,null,leftShape);
        dc.Pop();
        SurfaceMaterial.Edge(dc,leftShape,.75);
        dc.PushClip(rightShape);
        if(bent!=null)dc.DrawImage(bent,right);
        dc.PushOpacity(tint());dc.DrawGeometry(usual,null,rightShape);dc.Pop();
        dc.Pop();
        LiquidGlass.DrawRim(dc,rightShape,right);
        Label(dc,Localization.Text("Usual glass"),left,perDip);
        Label(dc,Localization.Text("Lens effect"),right,perDip);
        dc.Pop();
    }

    private static void Label(DrawingContext dc,string text,Rect under,double perDip)
    {
        var face=new Typeface(new FontFamily("Segoe UI Variable Text, Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
        var shadow=new FormattedText(text,System.Globalization.CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,face,12,new SolidColorBrush(Color.FromArgb(150,0,0,0)),perDip);
        var label=new FormattedText(text,System.Globalization.CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,face,12,Brushes.White,perDip);
        var at=new Point(under.X+(under.Width-label.Width)/2,under.Bottom+12);
        dc.DrawText(shadow,new Point(at.X,at.Y+1));dc.DrawText(label,at);
    }
}
