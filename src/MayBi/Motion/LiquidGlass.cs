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
// windows draw, so the picture behind is the wallpaper, read from its file or from MayBi's own live wallpaper; when another window sits
// between the panel and the desktop, the panel keeps its usual glass so it never shows the wrong thing.
internal static partial class LiquidGlass
{
    private sealed record Backdrop(string Key,byte[] Pixels,int Width,int Height,Rect Image,Rect Monitor,Color Fill,string Placement);

    private static readonly Dictionary<string,Backdrop?> backdrops=new(StringComparer.Ordinal);
    private static readonly HashSet<string> loading=new(StringComparer.Ordinal);
    private static readonly List<WeakReference<UIElement>> surfaces=new();
    private static readonly ConditionalWeakTable<UIElement,Cached> cache=new();
    private static readonly ConditionalWeakTable<Window,object> movers=new();
    private static DispatcherTimer? watch;
    private static bool hooked;
    private static int generation;

    private sealed class Cached
    {
        internal string Key="";
        internal BitmapSource? Image;
        internal bool Occluded;
        internal Rect Local;
        internal bool Untransformed;
        internal readonly LensTurns Turns=new();
        internal DispatcherTimer? Settle;
    }

    internal enum LensTurn{Now,Start,Wait}

    // Whose turn it is to bend. The first picture of a panel is made at once, so it never opens without its glass.
    // After that one picture at a time is made beside the interface thread, and not more often than the eye needs.
    internal sealed class LensTurns
    {
        internal const int Pause=33;
        private long started=long.MinValue/2;
        internal bool Working {get;private set;}
        internal LensTurn Next(bool picture,bool still,long now)
        {
            if(!picture||still)return LensTurn.Now;
            if(Working||now-started<Pause)return LensTurn.Wait;
            Working=true;started=now;return LensTurn.Start;
        }
        internal void Done()=>Working=false;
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
            if(Window.GetWindow(surface) is {} window&&!movers.TryGetValue(window,out _))
            {
                movers.Add(window,new object());
                window.LocationChanged+=(_,_)=>{foreach(var reference in surfaces.ToArray())if(reference.TryGetTarget(out var s)&&ReferenceEquals(Window.GetWindow(s),window))s.InvalidateVisual();};
            }
        }
        watch??=new DispatcherTimer(TimeSpan.FromMilliseconds(900),DispatcherPriority.Background,(_,_)=>Watch(),Dispatcher.CurrentDispatcher);
        if(!watch.IsEnabled)watch.Start();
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
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=(_,_)=>System.Windows.Application.Current?.Dispatcher.BeginInvoke(()=>{backdrops.Clear();ForgetLive();generation++;Repaint();});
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
        var open=new Dictionary<string,List<UIElement>>(StringComparer.Ordinal);
        foreach(var reference in surfaces.ToArray())
        {
            if(!reference.TryGetTarget(out var surface)||!surface.IsVisible||surface is not FrameworkElement element)continue;
            if(!cache.TryGetValue(surface,out var known))continue;
            var area=ScreenArea(element,known.Local,known.Untransformed);
            if(area is not {} rect)continue;
            bool covered=pinnedDesktop==null&&Occluded(element,rect);
            if(covered!=known.Occluded)surface.InvalidateVisual();
            if(covered||live.Count==0)continue;
            string monitor=ScreenOf(rect).DeviceName;
            if(!open.TryGetValue(monitor,out var panels))open[monitor]=panels=[];
            panels.Add(surface);
        }
        WatchLive(open);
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

    private static Forms.Screen ScreenOf(Rect area)=>
        Forms.Screen.FromRectangle(new System.Drawing.Rectangle((int)area.X,(int)area.Y,Math.Max(1,(int)area.Width),Math.Max(1,(int)area.Height)));

    // The bent backdrop for one surface, or null when it should keep its usual glass.
    internal static BitmapSource? Render(UIElement surface,Rect local,double radius,bool untransformed=false)
    {
        // Settings shows its own pictures of these panels; bending the wallpaper there would be wrong.
        if(Window.GetWindow(surface) is null or SettingsWindow)return null;
        if(ScreenArea(surface,local,untransformed) is not {} area)return null;
        var size=local.Size;
        var known=cache.GetOrCreateValue(surface);
        known.Local=local;known.Untransformed=untransformed;
        bool covered=pinnedDesktop==null&&Occluded(surface,area);
        known.Occluded=covered;
        if(covered){Explain(surface,"another window lies under it ("+cover+")");return null;}
        var screen=ScreenOf(area);
        var backdrop=For(screen);
        if(backdrop==null){Explain(surface,"the wallpaper picture is not ready or cannot be read");return null;}
        Explain(surface,"");
        double pixelsPerDip=area.Width/Math.Max(1,size.Width);
        int strength=App.Current?.Settings?.LiquidGlassStrength??60;
        string key=$"{generation}|{backdrop.Key}|{area.X:0}|{area.Y:0}|{area.Width:0}|{area.Height:0}|{radius:0.#}|{strength}";
        if(known.Key==key&&known.Image!=null)return known.Image;
        double corner=radius*pixelsPerDip,bend=strength/100.0;
        switch(known.Turns.Next(known.Image!=null,pinnedDesktop!=null,Environment.TickCount64))
        {
            case LensTurn.Now:
                known.Image=Bend(backdrop,area,corner,bend);known.Key=key;
                break;
            case LensTurn.Start:
                // The last picture stays until the new one is ready; the repaint then asks for the place the panel is at by that time.
                Follow(surface,known,backdrop,area,corner,bend,key);
                break;
            case LensTurn.Wait when !known.Turns.Working:
                known.Settle??=new DispatcherTimer(TimeSpan.FromMilliseconds(LensTurns.Pause),DispatcherPriority.Render,(_,_)=>{known.Settle?.Stop();surface.InvalidateVisual();},surface.Dispatcher);
                known.Settle.Stop();known.Settle.Start();
                break;
        }
        return known.Image;
    }

    private static async void Follow(UIElement surface,Cached known,Backdrop backdrop,Rect area,double corner,double bend,string key)
    {
        try
        {
            var made=await Task.Run(()=>Bend(backdrop,area,corner,bend));
            known.Image=made;known.Key=key;
        }
        catch(Exception ex){known.Key=key;App.Current?.Store?.Log(ex);}
        finally{known.Turns.Done();}
        surface.InvalidateVisual();
    }

    internal static int Generation=>generation;

    private static string islandReason="";
    private static int islandNotes;
    private static void Explain(UIElement surface,string reason)
    {
        if(surface is not IslandSurface||reason==islandReason||islandNotes>=30)return;
        islandReason=reason;if(reason.Length==0)return;
        islandNotes++;App.Current?.Store?.Note("Island glass is off: "+reason+".");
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

    // For the design check in CI: the lens over a picture given as the whole monitor's wallpaper.
    private static readonly ConditionalWeakTable<BitmapSource,Backdrop> previews=new();
    internal static BitmapSource PreviewBend(BitmapSource wallpaper,Rect area,double radius,double strength)
    {
        var backdrop=previews.GetValue(wallpaper,image=>
        {
            var bgra=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
            int w=bgra.PixelWidth,h=bgra.PixelHeight;var pixels=new byte[w*h*4];bgra.CopyPixels(pixels,w*4,0);
            var monitor=new Rect(0,0,w,h);
            return new Backdrop("preview",pixels,w,h,monitor,monitor,Colors.Black,"Fill");
        });
        return Bend(backdrop,area,radius,strength);
    }

    private static Backdrop? For(Forms.Screen screen)
    {
        if(pinnedDesktop!=null)return pinnedLive??pinnedDesktop;
        if(Live(screen,out var frame))return frame;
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

    // One colour channel of the wallpaper at a point (0 blue, 1 green, 2 red), read like Sample.
    private static double Channel(Backdrop b,double x,double y,int channel)
    {
        if(b.Width==0||b.Image.IsEmpty)return channel==0?b.Fill.B:channel==1?b.Fill.G:b.Fill.R;
        x=OnMonitor(x,b.Monitor.Left,b.Monitor.Width);y=OnMonitor(y,b.Monitor.Top,b.Monitor.Height);
        double u=(x-b.Monitor.X-b.Image.X)*b.Width/b.Image.Width-.5,v=(y-b.Monitor.Y-b.Image.Y)*b.Height/b.Image.Height-.5;
        if(b.Placement=="Tile"){u=((u%b.Width)+b.Width)%b.Width;v=((v%b.Height)+b.Height)%b.Height;}
        else if(u<-1||v<-1||u>b.Width||v>b.Height)return channel==0?b.Fill.B:channel==1?b.Fill.G:b.Fill.R;
        int x0=(int)Math.Floor(u),y0=(int)Math.Floor(v);double fx=u-x0,fy=v-y0;
        int xa=Math.Clamp(x0,0,b.Width-1),xb=Math.Clamp(x0+1,0,b.Width-1),ya=Math.Clamp(y0,0,b.Height-1),yb=Math.Clamp(y0+1,0,b.Height-1);
        var p=b.Pixels;
        return p[(ya*b.Width+xa)*4+channel]*(1-fx)*(1-fy)+p[(ya*b.Width+xb)*4+channel]*fx*(1-fy)
              +p[(yb*b.Width+xa)*4+channel]*(1-fx)*fy+p[(yb*b.Width+xb)*4+channel]*fx*fy;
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

    private static BitmapSource Bend(Backdrop b,Rect area,double radius,double strength)
    {
        // Work at up to 1400 × 420 pixels; WPF stretches the result smoothly over larger panels.
        double scale=Math.Min(1,Math.Min(1400/area.Width,420/area.Height));
        int w=Math.Max(2,(int)Math.Round(area.Width*scale)),h=Math.Max(2,(int)Math.Round(area.Height*scale));
        var pixels=new byte[w*h*4];
        var lens=LensShape.For(b.Monitor,area,radius,strength);
        Parallel.For(0,h,row=>
        {
            for(int col=0;col<w;col++)
            {
                double x=area.X+(col+.5)/scale,y=area.Y+(row+.5)/scale;
                double r,g,bl;
                if(!lens.At(x,y,scale,out var bend))Sample(b,x,y,out r,out g,out bl);
                else
                {
                    // A rim pixel covers more of the picture than one sample reads; a few samples across the rim
                    // average it, so lines and letters squeezed there stay smooth instead of breaking into steps.
                    r=0;g=0;bl=0;
                    // Thick glass also softens what it bends: the samples alternate a little to each side along
                    // the rim, more toward the edge, so the bevel reads as frosted without extra samples.
                    int count=Math.Max(bend.Taps,bend.Soft>.3?2:1);
                    for(int tap=0;tap<count;tap++)
                    {
                        double along=bend.Shift+((tap+.5)/count-.5)*bend.Footprint;
                        double side=count>1?(tap%2==0?-.7:.7)*bend.Soft:0;
                        double ox=-bend.Ny*side,oy=bend.Nx*side;
                        // Red bends a hair more than blue: a thin colour fringe, not a rainbow.
                        r+=Channel(b,x+bend.Nx*along*(1+LensShape.Fringe)+ox,y+bend.Ny*along*(1+LensShape.Fringe)+oy,2);
                        g+=Channel(b,x+bend.Nx*along+ox,y+bend.Ny*along+oy,1);
                        bl+=Channel(b,x+bend.Nx*along*(1-LensShape.Fringe)+ox,y+bend.Ny*along*(1-LensShape.Fringe)+oy,0);
                    }
                    double shade=bend.Lift/count;
                    r*=shade;g*=shade;bl*=shade;
                    // Light caught inside the bevel: a soft glow on the side facing the light, a fainter one opposite.
                    r+=(255-r)*bend.Glow;g+=(255-g)*bend.Glow;bl+=(255-bl)*bend.Glow;
                }
                // Glass deepens colour a little, as a slab of it does.
                double lum=.2126*r+.7152*g+.0722*bl;
                r=lum+(r-lum)*Vibrance;g=lum+(g-lum)*Vibrance;bl=lum+(bl-lum)*Vibrance;
                int i=(row*w+col)*4;
                pixels[i]=(byte)Math.Clamp(bl,0,255);pixels[i+1]=(byte)Math.Clamp(g,0,255);pixels[i+2]=(byte)Math.Clamp(r,0,255);pixels[i+3]=255;
            }
        });
        // A touch of frost over the whole panel, so it reads as glass and not as a hole in the screen,
        // while letters and lines behind stay readable.
        Soften(pixels,w,h,(.3+.6*Math.Clamp(strength,0,1))*scale);
        var bitmap=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,w*4);
        bitmap.Freeze();
        return bitmap;
    }

    private const double Vibrance=1.12;

    // A small Gaussian blur (five taps each way) of the colour channels, in place.
    private static void Soften(byte[] pixels,int w,int h,double sigma)
    {
        if(sigma<.15)return;
        Span<double> k=stackalloc double[5];double sum=0;
        for(int i=0;i<5;i++){k[i]=Math.Exp(-(i-2)*(i-2)/(2*sigma*sigma));sum+=k[i];}
        for(int i=0;i<5;i++)k[i]/=sum;
        double k0=k[0],k1=k[1],k2=k[2];
        var line=new byte[pixels.Length];
        Parallel.For(0,h,row=>
        {
            int start=row*w*4;
            for(int col=0;col<w;col++)
                for(int c=0;c<3;c++)
                {
                    int a=Math.Max(0,col-2),b=Math.Max(0,col-1),d=Math.Min(w-1,col+1),e=Math.Min(w-1,col+2);
                    double v=k0*(pixels[start+a*4+c]+pixels[start+e*4+c])+k1*(pixels[start+b*4+c]+pixels[start+d*4+c])+k2*pixels[start+col*4+c];
                    line[start+col*4+c]=(byte)(v+.5);
                }
        });
        Parallel.For(0,h,row=>
        {
            int a=Math.Max(0,row-2)*w*4,b=Math.Max(0,row-1)*w*4,m=row*w*4,d=Math.Min(h-1,row+1)*w*4,e=Math.Min(h-1,row+2)*w*4;
            for(int col=0;col<w;col++)
                for(int c=0;c<3;c++)
                {
                    int o=col*4+c;
                    double v=k0*(line[a+o]+line[e+o])+k1*(line[b+o]+line[d+o])+k2*line[m+o];
                    pixels[m+o]=(byte)(v+.5);
                }
        });
    }

    // The shape of the lens for one panel, in device pixels. Only a bevel along the rim bends the picture;
    // the middle shows it as it is, so there is no seam where the bevel ends. The bend grows smoothly from
    // nothing at the bevel's inner edge to its full reach at the rim. Corners bend at least as round as the
    // bevel is wide, so the bend turns smoothly around them instead of folding along the diagonal. A side
    // that touches the screen edge (a capsule or an island hanging from the top) is not a glass edge: the
    // shape carries on past it, so nothing is pulled in from beyond the screen there.
    internal readonly record struct LensShape(double Cx,double Cy,double HalfWidth,double HalfHeight,double Corner,double Band,double Reach,double Frost)
    {
        internal const double Fringe=.045;

        internal readonly record struct Rim(double Nx,double Ny,double Shift,double Footprint,int Taps,double Lift,double Soft,double Glow);

        internal static LensShape For(Rect monitor,Rect area,double radius,double strength)
        {
            double hw=area.Width/2,hh=area.Height/2;
            radius=Math.Clamp(radius,0,Math.Max(0,Math.Min(hw,hh)));
            // A slim capsule and a tall card both get a rim in proportion to their thickness, but a large card
            // does not turn into a fishbowl: the bevel stays near the corner rounding.
            double band=Math.Min(Math.Min(hw,hh)*.75,Math.Min(Math.Max(8,Math.Min(area.Width,area.Height)*.30),Math.Max(14,radius*1.2)));
            band=Math.Max(1,band);
            double reach=band*(.30+.75*Math.Clamp(strength,0,1));
            double extra=band+radius+2;
            double left=area.Left-(area.Left<=monitor.Left+1?extra:0),right=area.Right+(area.Right>=monitor.Right-1?extra:0);
            double top=area.Top-(area.Top<=monitor.Top+1?extra:0),bottom=area.Bottom+(area.Bottom>=monitor.Bottom-1?extra:0);
            double halfWidth=(right-left)/2,halfHeight=(bottom-top)/2;
            double corner=Math.Min(Math.Max(radius,band),Math.Min(halfWidth,halfHeight));
            return new(left+halfWidth,top+halfHeight,halfWidth,halfHeight,corner,band,reach,.6+1.6*Math.Clamp(strength,0,1));
        }

        // False in the flat middle. Otherwise the outward direction, how far to read outward, how much of the
        // picture across the rim one output pixel covers, how many samples that needs, and the rim's light.
        internal bool At(double x,double y,double scale,out Rim point)
        {
            double inside=-Distance(x-Cx,y-Cy,HalfWidth,HalfHeight,Corner,out double nx,out double ny);
            if(inside>=Band){point=default;return false;}
            double t=1-Math.Max(0,inside)/Band;
            double squeeze=1+Reach*2*t/Band;
            double footprint=squeeze/Math.Max(.01,scale);
            int taps=Math.Clamp((int)Math.Ceiling(footprint),1,4);
            double f=t*t;
            // Thickness: the side of the bevel facing the light is lighter, the far side a little darker.
            double lift=1+f*(.03+.07*Math.Max(0,-ny)-.05*Math.Max(0,ny));
            // The light comes from the top left; its echo shows on the bottom right.
            double facing=nx*-.55+ny*-.83;
            double near=Math.Max(0,1-Math.Max(0,inside)/(Band*.55));
            double glow=near*near*(.12*Math.Max(0,facing)+.05*Math.Max(0,-facing));
            point=new(nx,ny,Reach*f,footprint,taps,lift,Frost*f,glow);
            return true;
        }
    }

    // The bright edge that sells the effect: a crisp line of light, strong at the top left, an echo at the
    // bottom right and almost nothing on the sides, a soft glow just inside it, and a faint dark line outside
    // so the panel keeps its outline on bright wallpaper. No flat sheen: it greyed the top of every panel.
    internal static void DrawRim(DrawingContext dc,Geometry contour,Rect bounds)
    {
        dc.PushClip(contour);
        dc.DrawGeometry(null,RimLine,contour);
        dc.DrawGeometry(null,RimGlow,contour);
        dc.Pop();
        dc.DrawGeometry(null,RimShade,contour);
    }
    private static Pen Frozen(Pen pen){pen.Freeze();return pen;}
    private static LinearGradientBrush Diagonal(params (byte Alpha,double At)[] stops)
    {
        var brush=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=new(1,1)};
        foreach(var (alpha,at) in stops)brush.GradientStops.Add(new(Color.FromArgb(alpha,255,255,255),at));
        brush.Freeze();return brush;
    }
    // Pens are drawn on the contour and clipped to it, so half of each width shows inside.
    private static readonly Pen RimLine=Frozen(new(Diagonal((210,0),(40,.28),(14,.5),(40,.72),(130,1)),2));
    private static readonly Pen RimGlow=Frozen(new(Diagonal((34,0),(0,.35),(0,.65),(18,1)),7));
    private static readonly Pen RimShade=Frozen(new(new SolidColorBrush(Color.FromArgb(50,0,0,0)),.6));

    // True when another program's window lies between this panel and the desktop.
    // The window that last kept the glass off, named in the log so a black island can be traced.
    private static string cover="";
    private static readonly Dictionary<uint,string> processNames=new();
    private static string ProcessName(uint id)
    {
        if(processNames.TryGetValue(id,out var known))return known;
        string name="";
        try{using var process=System.Diagnostics.Process.GetProcessById((int)id);name=process.ProcessName;}catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        if(processNames.Count>256)processNames.Clear();
        processNames[id]=name;return name;
    }
    // Windows that sit over the desktop without hiding it: click-through or invisible layers, tool and
    // no-activate overlays (game, chat and capture overlays, desktop widgets), the taskbars, and MayBi's own
    // helper processes such as the web wallpaper and scene renderer.
    internal static bool SeeThrough(string kind,long extended,string process,byte? layeredAlpha)
    {
        const long Transparent=0x20,Tool=0x80,Layered=0x80000,NoActivate=0x08000000;
        if((extended&Transparent)!=0)return true;
        if((extended&Layered)!=0&&layeredAlpha is <16)return true;
        if((extended&(Tool|NoActivate))!=0)return true;
        if(kind is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "NotifyIconOverflowWindow" or "TopLevelWindowForOverflowXamlIsland" or "Windows.UI.Core.CoreWindow")return true;
        if(process.StartsWith("MayBi",StringComparison.OrdinalIgnoreCase))return true;
        return false;
    }
    private static bool Occluded(Visual surface,Rect area)
    {
        if(PresentationSource.FromVisual(surface) is not HwndSource source)return true;
        var own=source.Handle;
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
            long style=GetWindowLongPtr(next,-20).ToInt64();
            byte? alpha=null;
            if((style&0x80000)!=0&&GetLayeredWindowAttributes(next,out _,out byte value,out uint flags)&&(flags&2)!=0)alpha=value;
            string owner=ProcessName(process);
            if(SeeThrough(kind,style,owner,alpha))continue;
            cover=kind+" from "+(owner.Length>0?owner:"another app");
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
    [DllImport("user32.dll")]private static extern bool GetLayeredWindowAttributes(IntPtr hwnd,out uint key,out byte alpha,out uint flags);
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
