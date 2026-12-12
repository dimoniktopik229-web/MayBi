using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace MayBi;

// Parallax wallpapers: an image on a softly deformed 3D sheet. The camera follows the
// pointer, so near parts of the picture slide further than far ones, like looking
// through a window. The math below is pure so it can be checked without a display.
internal sealed record ParallaxOptions(string Style,double Strength,double Smoothness,bool Invert)
{
    internal static readonly string[] Styles={"Depth","Flat","Tilt"};
    internal static ParallaxOptions Default=>new("Depth",.45,.6,false);
    internal static ParallaxOptions From(Settings settings)=>new(
        Styles.Contains(settings.WallpaperParallaxStyle)?settings.WallpaperParallaxStyle:"Depth",
        Math.Clamp(settings.WallpaperParallaxStrength,5,100)/100d,
        Math.Clamp(settings.WallpaperParallaxSmoothness,0,100)/100d,
        settings.WallpaperParallaxInvert);
    // How far the camera may travel, in screen heights. Tilt turns the sheet instead.
    internal double MaxShift=>.008+.05*Math.Clamp(Strength,0,1);
    internal double MaxTiltDegrees=>1.5+6.5*Math.Clamp(Strength,0,1);
    // Seconds the picture takes to cover about two thirds of the way to the pointer.
    internal double TimeConstant=>.05+.55*Math.Clamp(Smoothness,0,1);
}

// Normalized 0 (far) to 1 (near) depth over the whole picture.
internal sealed class ParallaxDepthMap
{
    internal int Width {get;}
    internal int Height {get;}
    internal float[] Values {get;}
    internal ParallaxDepthMap(int width,int height,float[] values)
    {
        if(width<1||height<1||values.Length!=width*height)throw new ArgumentException("Invalid depth map.");
        Width=width;Height=height;Values=values;
    }
    internal static ParallaxDepthMap Flat {get;}=new(1,1,[0f]);
    internal double Sample(double u,double v)
    {
        double x=Math.Clamp(u,0,1)*(Width-1),y=Math.Clamp(v,0,1)*(Height-1);
        int x0=(int)Math.Floor(x),y0=(int)Math.Floor(y),x1=Math.Min(Width-1,x0+1),y1=Math.Min(Height-1,y0+1);
        double fx=x-x0,fy=y-y0;
        double top=Values[y0*Width+x0]*(1-fx)+Values[y0*Width+x1]*fx;
        double bottom=Values[y1*Width+x0]*(1-fx)+Values[y1*Width+x1]*fx;
        return top*(1-fy)+bottom*fy;
    }
}

internal static class ParallaxDepth
{
    internal const int SampleWidth=96;
    // A cheap monocular guess, no model download: lower parts of a picture are usually
    // closer, detailed areas are usually the subject, and bright washed-out areas are
    // usually sky or haze. Heavily smoothed so the sheet bends gently, never tears.
    internal static ParallaxDepthMap Estimate(byte[] bgra,int width,int height,int stride)
    {
        if(width<2||height<2||stride<width*4||bgra.Length<stride*(height-1)+width*4)throw new ArgumentException("Invalid picture sample.");
        int count=width*height;
        var light=new double[count];var haze=new double[count];
        for(int y=0;y<height;y++)for(int x=0;x<width;x++)
        {
            int at=y*stride+x*4;double b=bgra[at]/255d,g=bgra[at+1]/255d,r=bgra[at+2]/255d;
            double max=Math.Max(r,Math.Max(g,b)),min=Math.Min(r,Math.Min(g,b));
            double l=.2126*r+.7152*g+.0722*b,saturation=max<=0?0:(max-min)/max;
            light[y*width+x]=l;
            // Distant air turns bright, pale and a little blue.
            haze[y*width+x]=l*(1-saturation)*(.85+.15*Math.Clamp(b-r+.5,0,1));
        }
        var detail=new double[count];
        for(int y=0;y<height;y++)for(int x=0;x<width;x++)
        {
            double dx=light[y*width+Math.Min(width-1,x+1)]-light[y*width+Math.Max(0,x-1)];
            double dy=light[Math.Min(height-1,y+1)*width+x]-light[Math.Max(0,y-1)*width+x];
            detail[y*width+x]=Math.Abs(dx)+Math.Abs(dy);
        }
        int near=Math.Max(1,width/32);
        detail=Normalize(Blur(detail,width,height,near*2,2));
        haze=Normalize(Blur(haze,width,height,near*2,2));
        var depth=new double[count];
        double cueRange=0;
        for(int y=0;y<height;y++)
        {
            double ground=SmoothStep(.3,1,y/(double)(height-1));
            for(int x=0;x<width;x++)
            {
                int i=y*width+x;
                depth[i]=.5*ground+.3*detail[i]+.2*(1-haze[i]);
                cueRange=Math.Max(cueRange,Math.Abs(detail[i]-.5)+Math.Abs(haze[i]-.5));
            }
        }
        depth=Blur(depth,width,height,Math.Max(2,width/12),3);
        var normalized=Normalize(depth);
        // A plain picture gives no cues: fall back to a gentle floor that rises toward the viewer.
        if(cueRange<.05||normalized.All(v=>v==normalized[0]))
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)normalized[y*width+x]=SmoothStep(.3,1,y/(double)(height-1));
        return new(width,height,normalized.Select(v=>(float)Math.Clamp(v,0,1)).ToArray());
    }
    internal static double SmoothStep(double edge0,double edge1,double value)
    {
        double t=Math.Clamp((value-edge0)/(edge1-edge0),0,1);return t*t*(3-2*t);
    }
    private static double[] Blur(double[] source,int width,int height,int radius,int passes)
    {
        var current=(double[])source.Clone();var next=new double[current.Length];
        for(int pass=0;pass<passes;pass++)
        {
            for(int y=0;y<height;y++)
            {
                double sum=0;int row=y*width;
                for(int x=-radius;x<=radius;x++)sum+=current[row+Math.Clamp(x,0,width-1)];
                for(int x=0;x<width;x++)
                {
                    next[row+x]=sum/(radius*2+1);
                    sum+=current[row+Math.Min(width-1,x+radius+1)]-current[row+Math.Max(0,x-radius)];
                }
            }
            for(int x=0;x<width;x++)
            {
                double sum=0;
                for(int y=-radius;y<=radius;y++)sum+=next[Math.Clamp(y,0,height-1)*width+x];
                for(int y=0;y<height;y++)
                {
                    current[y*width+x]=sum/(radius*2+1);
                    sum+=next[Math.Min(height-1,y+radius+1)*width+x]-next[Math.Max(0,y-radius)*width+x];
                }
            }
        }
        return current;
    }
    // Stretch the middle of the range to 0–1 so one bright pixel cannot flatten the rest.
    private static double[] Normalize(double[] values)
    {
        var sorted=(double[])values.Clone();Array.Sort(sorted);
        double low=sorted[(int)(sorted.Length*.03)],high=sorted[Math.Min(sorted.Length-1,(int)(sorted.Length*.97))];
        if(high-low<1e-6)return values.Select(_=>.5).ToArray();
        return values.Select(v=>Math.Clamp((v-low)/(high-low),0,1)).ToArray();
    }
}

internal sealed record ParallaxMesh(Point3D[] Positions,Point[] TextureCoordinates,int[] Indices,double Overscan,int Columns,int Rows);
internal readonly record struct ParallaxCamera(Point3D Position,Vector3D Look);

internal static class ParallaxGeometry
{
    // Horizontal field of view. Narrow, so the picture looks flat until it moves.
    internal const double FieldOfView=30;
    // The nearest point of the picture sits this far toward the camera.
    internal const double DepthRange=.42;
    internal const double MaxOverscan=1.6;
    internal static double Distance(double aspect)=>aspect/2/Math.Tan(FieldOfView*Math.PI/360);
    // offsetX/offsetY run from -1 to 1: where the pointer is, across the display.
    internal static ParallaxCamera Camera(ParallaxOptions options,double aspect,double offsetX,double offsetY)
    {
        double d=Distance(aspect);
        offsetX=Math.Clamp(double.IsFinite(offsetX)?offsetX:0,-1,1);offsetY=Math.Clamp(double.IsFinite(offsetY)?offsetY:0,-1,1);
        if(options.Invert){offsetX=-offsetX;offsetY=-offsetY;}
        if(options.Style=="Tilt")
        {
            // Orbit the middle of the picture, so it turns like a card held in the hand.
            double reach=Math.Tan(options.MaxTiltDegrees*Math.PI/180)*d;
            var position=new Point3D(offsetX*reach,-offsetY*reach,d);
            return new(position,new Vector3D(-position.X,-position.Y,-position.Z));
        }
        double shift=options.MaxShift;
        return new(new Point3D(offsetX*shift,-offsetY*shift,d),new Vector3D(0,0,-1));
    }
    // Screen position of a point, in screen heights from the middle (y up).
    internal static Point Project(ParallaxCamera camera,Point3D point,double aspect)
    {
        var forward=camera.Look;forward.Normalize();
        var right=Vector3D.CrossProduct(forward,new Vector3D(0,1,0));right.Normalize();
        var up=Vector3D.CrossProduct(right,forward);
        var offset=point-camera.Position;
        double depth=Vector3D.DotProduct(offset,forward);
        if(depth<=1e-6)return new(double.NaN,double.NaN);
        double scale=Distance(aspect)/depth;
        return new(Vector3D.DotProduct(offset,right)*scale,Vector3D.DotProduct(offset,up)*scale);
    }
    internal static (int Columns,int Rows) Grid(double aspect)
    {
        aspect=Math.Clamp(aspect,.2,6);
        return(Math.Clamp((int)Math.Round(36*Math.Sqrt(aspect)),8,80),Math.Clamp((int)Math.Round(36/Math.Sqrt(aspect)),8,80));
    }
    // Part of the picture that fills the display: crop like Fill, or the whole picture for Stretch.
    internal static Rect Crop(double aspect,double imageAspect,bool stretch)
    {
        if(stretch||!double.IsFinite(imageAspect)||imageAspect<=0)return new(0,0,1,1);
        if(imageAspect>aspect){double w=aspect/imageAspect;return new((1-w)/2,0,w,1);}
        double h=imageAspect/aspect;return new(0,(1-h)/2,1,h);
    }
    private static Point3D Vertex(double sx,double sy,double aspect,double overscan,Rect crop,ParallaxDepthMap depth,bool deep)
    {
        double d=Distance(aspect);
        double z=deep?depth.Sample(crop.X+sx*crop.Width,crop.Y+sy*crop.Height)*DepthRange*d:0;
        // Pull near points in so that, at rest, every point lands exactly where the flat picture would.
        double pull=(d-z)/d;
        return new((sx-.5)*aspect*overscan*pull,(.5-sy)*overscan*pull,z);
    }
    internal static ParallaxMesh Build(double aspect,double imageAspect,bool stretch,ParallaxDepthMap? depth,ParallaxOptions options)
    {
        aspect=double.IsFinite(aspect)&&aspect>0?Math.Clamp(aspect,.2,6):16d/9;
        depth??=ParallaxDepthMap.Flat;
        bool deep=options.Style=="Depth";
        var crop=Crop(aspect,imageAspect,stretch);
        var (columns,rows)=Grid(aspect);
        double overscan=Overscan(aspect,crop,depth,deep,options,columns,rows);
        var positions=new Point3D[(columns+1)*(rows+1)];var texture=new Point[positions.Length];
        for(int j=0;j<=rows;j++)for(int i=0;i<=columns;i++)
        {
            double sx=i/(double)columns,sy=j/(double)rows;int at=j*(columns+1)+i;
            positions[at]=Vertex(sx,sy,aspect,overscan,crop,depth,deep);
            texture[at]=new(crop.X+sx*crop.Width,crop.Y+sy*crop.Height);
        }
        var indices=new int[columns*rows*6];int k=0;
        for(int j=0;j<rows;j++)for(int i=0;i<columns;i++)
        {
            int a=j*(columns+1)+i,b=a+1,c=a+columns+1,e=c+1;
            indices[k++]=a;indices[k++]=c;indices[k++]=b;
            indices[k++]=b;indices[k++]=c;indices[k++]=e;
        }
        return new(positions,texture,indices,overscan,columns,rows);
    }
    internal static readonly (double X,double Y)[] Extremes={(-1,0),(1,0),(0,-1),(0,1),(-1,-1),(1,-1),(-1,1),(1,1)};
    // The smallest zoom that keeps every edge of the picture off the display for any pointer position.
    internal static double Overscan(double aspect,Rect crop,ParallaxDepthMap depth,bool deep,ParallaxOptions options,int columns,int rows)
    {
        double low=1,high=MaxOverscan;
        if(!Covers(high))return high;
        for(int step=0;step<22;step++){double middle=(low+high)/2;if(Covers(middle))high=middle;else low=middle;}
        return Math.Min(MaxOverscan,high*1.01);
        bool Covers(double overscan)
        {
            foreach(var (x,y) in Extremes)
            {
                var camera=Camera(options with {Invert=false},aspect,x,y);
                for(int i=0;i<=columns;i++)
                {
                    double sx=i/(double)columns;
                    if(Project(camera,Vertex(sx,0,aspect,overscan,crop,depth,deep),aspect).Y<.5)return false;
                    if(Project(camera,Vertex(sx,1,aspect,overscan,crop,depth,deep),aspect).Y>-.5)return false;
                }
                for(int j=0;j<=rows;j++)
                {
                    double sy=j/(double)rows;
                    if(Project(camera,Vertex(0,sy,aspect,overscan,crop,depth,deep),aspect).X>-aspect/2)return false;
                    if(Project(camera,Vertex(1,sy,aspect,overscan,crop,depth,deep),aspect).X<aspect/2)return false;
                }
            }
            return true;
        }
    }
}

// Exponential easing toward the pointer, independent of the frame rate.
internal sealed class ParallaxMotion
{
    internal double X {get;private set;}
    internal double Y {get;private set;}
    internal double TargetX {get;private set;}
    internal double TargetY {get;private set;}
    internal void Target(double x,double y)
    {
        TargetX=Math.Clamp(double.IsFinite(x)?x:0,-1,1);TargetY=Math.Clamp(double.IsFinite(y)?y:0,-1,1);
    }
    internal void Snap(){X=TargetX;Y=TargetY;}
    // Returns true while the picture is still travelling.
    internal bool Step(double seconds,double timeConstant)
    {
        seconds=Math.Clamp(double.IsFinite(seconds)?seconds:0,0,.1);
        double amount=timeConstant<=0?1:1-Math.Exp(-seconds/timeConstant);
        X+=(TargetX-X)*amount;Y+=(TargetY-Y)*amount;
        if(Math.Abs(TargetX-X)<.0008&&Math.Abs(TargetY-Y)<.0008){X=TargetX;Y=TargetY;return false;}
        return true;
    }
    // Where the pointer is relative to a display, -1 to 1 on each axis, clamped at the edges.
    internal static (double X,double Y) Offset(System.Drawing.Rectangle bounds,int pointerX,int pointerY)
    {
        if(bounds.Width<=0||bounds.Height<=0)return(0,0);
        double x=(pointerX-(bounds.Left+bounds.Width/2d))/(bounds.Width/2d);
        double y=(pointerY-(bounds.Top+bounds.Height/2d))/(bounds.Height/2d);
        return(Math.Clamp(x,-1,1),Math.Clamp(y,-1,1));
    }
}

internal sealed record ParallaxPicture(BitmapSource Image,ParallaxDepthMap Depth)
{
    // Runs off the UI thread. The picture is decoded once at about display size and frozen.
    internal static ParallaxPicture Load(string path,int longSide)
    {
        longSide=Math.Clamp(longSide,64,4096);
        BitmapSource image;
        using(var stream=File.OpenRead(path))
        {
            var frame=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0];
            int width=frame.PixelWidth,height=frame.PixelHeight;
            if(width<1||height<1)throw new InvalidDataException(Localization.Text("This wallpaper format is not supported."));
            stream.Position=0;
            var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
            if(Math.Max(width,height)>longSide)
            {
                if(width>=height)bitmap.DecodePixelWidth=longSide;else bitmap.DecodePixelHeight=longSide;
            }
            bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();image=bitmap;
        }
        return new(image,DepthOf(image));
    }
    internal static ParallaxDepthMap DepthOf(BitmapSource image)
    {
        double scale=ParallaxDepth.SampleWidth/(double)Math.Max(1,image.PixelWidth);
        int width=Math.Max(2,(int)Math.Round(image.PixelWidth*scale)),height=Math.Max(2,(int)Math.Round(image.PixelHeight*scale));
        BitmapSource small=new TransformedBitmap(image,new ScaleTransform(width/(double)image.PixelWidth,height/(double)image.PixelHeight));
        small=new FormatConvertedBitmap(small,PixelFormats.Bgra32,null,0);
        width=small.PixelWidth;height=small.PixelHeight;
        if(width<2||height<2)return ParallaxDepthMap.Flat;
        int stride=width*4;var pixels=new byte[stride*height];small.CopyPixels(pixels,stride,0);
        return ParallaxDepth.Estimate(pixels,width,height,stride);
    }
    // A built-in landscape for previews when no picture is chosen yet.
    internal static ParallaxPicture Sample()
    {
        const int width=640,height=360;
        var visual=new DrawingVisual();
        using(var context=visual.RenderOpen())
        {
            var sky=new LinearGradientBrush(Color.FromRgb(0x1B,0x22,0x4A),Color.FromRgb(0xF2,0x9E,0x8E),90);
            context.DrawRectangle(sky,null,new Rect(0,0,width,height));
            context.DrawEllipse(new SolidColorBrush(Color.FromRgb(0xFF,0xE3,0xB0)),null,new Point(width*.68,height*.42),34,34);
            void Ridge(Color color,double baseline,double amplitude,double phase)
            {
                var figure=new PathFigure{StartPoint=new Point(0,height),IsClosed=true};
                for(int x=0;x<=width;x+=16)figure.Segments.Add(new LineSegment(new Point(x,baseline-amplitude*(.6+.4*Math.Sin(x/57d+phase))*Math.Abs(Math.Sin(x/131d+phase*2))),true));
                figure.Segments.Add(new LineSegment(new Point(width,height),true));
                context.DrawGeometry(new SolidColorBrush(color),null,new PathGeometry([figure]));
            }
            Ridge(Color.FromRgb(0x8F,0x7C,0xA8),height*.62,70,.3);
            Ridge(Color.FromRgb(0x5A,0x4C,0x7A),height*.74,60,1.7);
            Ridge(Color.FromRgb(0x2D,0x26,0x45),height*.88,46,2.9);
            Ridge(Color.FromRgb(0x14,0x11,0x22),height*1.02,40,4.1);
        }
        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);bitmap.Freeze();
        return new(bitmap,DepthOf(bitmap));
    }
}

// The WPF view: a textured sheet in a Viewport3D. UI thread only.
internal sealed class ParallaxScene
{
    private readonly Viewport3D viewport=new(){ClipToBounds=true,IsHitTestVisible=false};
    private readonly PerspectiveCamera camera=new(){FieldOfView=ParallaxGeometry.FieldOfView,UpDirection=new Vector3D(0,1,0),NearPlaneDistance=.05,FarPlaneDistance=100};
    private readonly GeometryModel3D model=new();
    private ParallaxPicture? picture;
    private ParallaxOptions options=ParallaxOptions.Default;
    private bool stretch;
    private double aspect=16d/9;
    internal FrameworkElement View=>viewport;
    internal ParallaxOptions Options=>options;
    internal ImageSource? Image=>picture?.Image;
    internal double Overscan {get;private set;}=1;
    internal ParallaxScene()
    {
        viewport.Camera=camera;
        var group=new Model3DGroup();group.Children.Add(new AmbientLight(Colors.White));group.Children.Add(model);
        viewport.Children.Add(new ModelVisual3D{Content=group});
        viewport.SizeChanged+=(_,args)=>{if(args.NewSize.Width>0&&args.NewSize.Height>0)Resize(args.NewSize.Width/args.NewSize.Height);};
        Move(0,0);
    }
    internal void SetPicture(ParallaxPicture value)
    {
        picture=value;
        // Absolute brush units make texture coordinates mean the whole picture, not their own bounding box.
        var brush=new ImageBrush(value.Image){ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1),Stretch=Stretch.Fill,TileMode=TileMode.None};
        RenderOptions.SetBitmapScalingMode(brush,BitmapScalingMode.HighQuality);
        brush.Freeze();
        var material=new DiffuseMaterial(brush);material.Freeze();
        model.Material=material;
        Rebuild();
    }
    internal void Configure(ParallaxOptions value,string placement)
    {
        bool nextStretch=placement=="Stretch";
        if(value==options&&nextStretch==stretch)return;
        options=value;stretch=nextStretch;Rebuild();
    }
    internal void Resize(double value)
    {
        if(!double.IsFinite(value)||value<=0||Math.Abs(value-aspect)<1e-4)return;
        aspect=value;Rebuild();
    }
    private double lastX,lastY;
    internal void Move(double offsetX,double offsetY)
    {
        lastX=offsetX;lastY=offsetY;
        var view=ParallaxGeometry.Camera(options,aspect,offsetX,offsetY);
        camera.Position=view.Position;camera.LookDirection=view.Look;
    }
    private void Rebuild()
    {
        if(picture==null)return;
        var mesh=ParallaxGeometry.Build(aspect,picture.Image.PixelWidth/(double)Math.Max(1,picture.Image.PixelHeight),stretch,picture.Depth,options);
        var geometry=new MeshGeometry3D
        {
            Positions=new Point3DCollection(mesh.Positions),
            TextureCoordinates=new PointCollection(mesh.TextureCoordinates),
            TriangleIndices=new Int32Collection(mesh.Indices)
        };
        geometry.Freeze();model.Geometry=geometry;Overscan=mesh.Overscan;
        Move(lastX,lastY);
    }
}

// Drives a scene toward a target with vsync-paced frames only while it moves.
internal sealed class ParallaxDriver:IDisposable
{
    private readonly ParallaxScene scene;
    private readonly ParallaxMotion motion=new();
    private bool running,disposed;
    private TimeSpan last;
    private DateTime demoUntil;
    private DateTime demoStarted;
    internal Func<(double X,double Y)?>? Pointer {get;set;}
    internal event Action? Settled;
    internal bool Running=>running;
    internal ParallaxDriver(ParallaxScene scene)=>this.scene=scene;
    internal void Target(double x,double y){motion.Target(x,y);Start();}
    // A short sweep that shows what a change does, for previews.
    internal void Demo(double seconds=1.8){demoStarted=DateTime.UtcNow;demoUntil=demoStarted.AddSeconds(seconds);Start();}
    internal void Center(bool instant=false)
    {
        motion.Target(0,0);
        if(instant){motion.Snap();scene.Move(0,0);return;}
        Start();
    }
    internal void Stop()
    {
        if(!running)return;running=false;CompositionTarget.Rendering-=Frame;
    }
    private void Start()
    {
        if(running||disposed)return;running=true;last=TimeSpan.Zero;CompositionTarget.Rendering+=Frame;
    }
    private void Frame(object? sender,EventArgs args)
    {
        if(disposed){Stop();return;}
        var time=args is RenderingEventArgs rendering?rendering.RenderingTime:TimeSpan.Zero;
        if(time==last)return;
        double seconds=last==TimeSpan.Zero?1/60d:(time-last).TotalSeconds;last=time;
        var now=DateTime.UtcNow;
        if(now<demoUntil)
        {
            double t=(now-demoStarted).TotalSeconds,length=(demoUntil-demoStarted).TotalSeconds;
            double fade=Math.Sin(Math.PI*Math.Clamp(t/length,0,1));
            motion.Target(Math.Sin(t*Math.PI*2/length)*.85*fade,Math.Sin(t*Math.PI*4/length)*.45*fade);
        }
        else if(Pointer?.Invoke() is {} pointer)motion.Target(pointer.X,pointer.Y);
        bool moving=motion.Step(seconds,scene.Options.TimeConstant);
        scene.Move(motion.X,motion.Y);
        if(!moving&&now>=demoUntil){Stop();Settled?.Invoke();}
    }
    public void Dispose(){disposed=true;Stop();}
}
