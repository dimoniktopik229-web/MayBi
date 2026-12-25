using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace MayBi;

// The card shown while MayBi starts after the person opened it (approved mockup splash-2: glass with the lens). It has a thread of its own,
// because the main one is busy building MayBi. Clicks go through it and it never becomes the active window.
internal sealed class StartSplash
{
    private readonly ManualResetEventSlim ready=new();
    private Dispatcher? dispatcher;
    private volatile bool leave;

    internal static bool Wanted(string[] arguments)=>!Array.Exists(arguments,a=>a is "--background" or "--diagnostics" or "--performance-benchmark");

    internal static StartSplash? Show(string[] arguments,Action<Exception> failed)
    {
        if(!Wanted(arguments)||Accessibility.HighContrast)return null;
        try
        {
            var look=StartSplashLook.Live();var screen=Forms.Screen.FromPoint(Forms.Control.MousePosition);double scale=Native.Scale(screen);bool motion=Motion.Enabled;
            var splash=new StartSplash();
            var thread=new Thread(()=>{try{splash.Run(look,screen.WorkingArea,scale,motion);}catch(Exception error){failed(error);}}){IsBackground=true,Name="MayBi start"};
            thread.SetApartmentState(ApartmentState.STA);thread.Start();return splash;
        }
        catch(Exception error){failed(error);return null;}
    }
    // MayBi is there: the line runs to its end and the card goes away. When a window of MayBi opens now, it goes at once.
    internal void Ready(bool window=false){leave=window;ready.Set();}

    private void Run(StartSplashLook look,System.Drawing.Rectangle area,double scale,bool motion)
    {
        dispatcher=Dispatcher.CurrentDispatcher;
        int width=(int)Math.Ceiling(StartSplashPicture.Width*scale),height=(int)Math.Ceiling(StartSplashPicture.Height*scale),left=area.Left+(area.Width-width)/2,top=area.Top+(area.Height-height)/2;
        // What lies there now, taken once before the card appears: the glass bends it, be it the wallpaper or a window.
        BitmapSource? still=null;try{still=ScreenshotImage.Capture(new(left,top,width,height));}catch(Exception){/* The card keeps its plain look. */}
        var picture=new StartSplashPicture(look,scale,still);
        const int popup=unchecked((int)0x80000000);
        // Tool window, topmost, no activation, clicks go through.
        using var source=new HwndSource(new HwndSourceParameters("MayBi",width,height){PositionX=left,PositionY=top,WindowStyle=popup,ExtendedWindowStyle=0x80|0x8|0x08000000|0x20,UsesPerPixelOpacity=true});
        picture.Fit(scale/source.CompositionTarget.TransformToDevice.M11);picture.Draw(0,motion);source.RootVisual=picture.Root;ShowWindow(source.Handle,4);
        var clock=new StartSplashClock();TimeSpan last=TimeSpan.Zero;bool first=true;
        CompositionTarget.Rendering+=Step;
        try{Dispatcher.Run();}finally{CompositionTarget.Rendering-=Step;}

        void Step(object? sender,EventArgs e)
        {
            var now=((RenderingEventArgs)e).RenderingTime;if(!first&&now==last)return;
            double passed=first?0:(now-last).TotalSeconds;first=false;last=now;
            picture.Draw(clock.Advance(passed,ready.IsSet,leave),motion);
            if(clock.Done)dispatcher!.BeginInvokeShutdown(DispatcherPriority.Background);
        }
    }
    [DllImport("user32.dll")]private static extern bool ShowWindow(IntPtr window,int command);
}

// The time of the mockup, in seconds. It waits before the second half of the line until MayBi has really started.
internal sealed class StartSplashClock
{
    internal const double Start=.25,Hold=1.5,Leave=2.75,End=3.1,Longest=30;
    private double waited;
    internal double Time {get;private set;}=Start;
    internal bool Done=>Time>=End;
    internal double Advance(double passed,bool ready,bool leave=false)
    {
        // A slow frame must not jump over the whole picture.
        passed=Math.Clamp(passed,0,.05);double next=Time+passed;
        if(!ready&&Time<=Hold&&next>Hold){waited+=passed;if(waited<Longest)next=Hold;}
        if(leave&&ready&&next>1)next=Math.Max(next,Leave);
        return Time=Math.Min(End,next);
    }
}

internal sealed record StartSplashLook(Color Top,Color Bottom,Color Line,Color Ink,Color Track,Brush Accent,FontFamily Font,bool Light=false,double Strength=.6,double Tint=.22)
{
    // The mockup's peach until the owner of the PC picks an accent of their own.
    internal static Brush Bar(Brush accent)
    {
        var bar=accent is SolidColorBrush solid&&solid.Color==((SolidColorBrush)UI.Brush(SettingsTheme.DefaultAccent)).Color?UI.Brush("#F2A07C").Clone():accent.CloneCurrentValue();
        bar.Freeze();return bar;
    }

    internal static StartSplashLook Live()
    {
        var settings=App.Current?.Settings;double strength=(settings?.LiquidGlassStrength??60)/100d;
        var palette=MayFinderAppearance.Live;var accent=Bar(ThemePalette.LiveAccentBrush(ThemeSurface.Start,null));
        Color Of(string value)=>((SolidColorBrush)UI.Brush(value)).Color;
        // The mockup blurs what lies behind; without a blur the card is a little more solid.
        return palette.Light?new(Of("#F5FBFCFA"),Of("#FAEFF1EE"),Of("#1C000000"),Of("#1B1D1A"),Of("#1F000000"),accent,MayDockMenuLook.CardFont,true,strength,LiquidGlass.Tint)
            :new(Tone(Of("#F02B2623")),Tone(Of("#F7171413")),Of("#26FFFFFF"),Colors.White,Of("#26FFFFFF"),accent,MayDockMenuLook.CardFont,false,strength,LiquidGlass.Tint);
        static Color Tone(Color color)=>MayFinderAppearance.EffectiveStyle=="Glass"?GlassTransparency.Tone(color):color;
    }
}

// Plain drawings without controls: a control on a second thread would ask for the styles of the main one.
internal sealed class StartSplashPicture
{
    internal const double CardWidth=340,CardHeight=330,Room=70,Width=CardWidth+Room*2,Height=CardHeight+Room*2;
    private const double BarWidth=170,BarHeight=4,MarkRoom=40;
    private readonly DrawingVisual card=new(),mark=new(),name=new(),track=new(),line=new();
    private readonly ContainerVisual all=new();
    private readonly ScaleTransform size=new(1,1,Width/2,Height/2);
    private readonly TranslateTransform rise=new();
    private readonly StartSplashLook look;
    private readonly double barLeft=(Width-BarWidth)/2,barTop;
    internal ContainerVisual Root {get;}=new();

    internal StartSplashPicture(StartSplashLook look,double scale,BitmapSource? still=null)
    {
        this.look=look;double left=(Width-124)/2,top=Room+52;
        using(var drawing=card.RenderOpen())drawing.DrawImage(Card(look,scale,still),new Rect(0,0,Width,Height));
        using(var drawing=mark.RenderOpen())drawing.DrawImage(Mark(scale),new Rect(left-MarkRoom,top-MarkRoom,124+MarkRoom*2,119+MarkRoom*2));
        mark.Transform=rise;
        var words=new FormattedText("MayBi",System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface(look.Font,FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),30,Frozen(look.Ink),scale);
        double wordsTop=top+119+22;using(var drawing=name.RenderOpen())drawing.DrawText(words,new((Width-words.Width)/2,wordsTop));
        barTop=wordsTop+words.Height+26;
        using(var drawing=track.RenderOpen())drawing.DrawRoundedRectangle(Frozen(look.Track),null,new Rect(barLeft,barTop,BarWidth,BarHeight),2,2);
        track.Children.Add(line);foreach(var part in new[]{card,mark,name,track})all.Children.Add(part);
        all.Transform=size;Root.Children.Add(all);
    }
    // The display's own scale is already in the window; this only corrects a window that was made with another one.
    internal void Fit(double scale)=>Root.Transform=Math.Abs(scale-1)<.001?Transform.Identity:new ScaleTransform(scale,scale);

    // The function of the mockup, second by second. Without motion only the clarity and the line change.
    internal void Draw(double time,bool motion)
    {
        double shown=Out((time-.25)/.5),gone=Even((time-2.75)/.35);
        all.Opacity=shown*(1-gone);size.ScaleX=size.ScaleY=motion?.94+.06*shown+.03*gone:1;
        double arrived=Out((time-.4)/.6);mark.Opacity=arrived;rise.Y=motion?(1-arrived)*12:0;
        name.Opacity=Out((time-.55)/.5);track.Opacity=Out((time-.7)/.4);
        double part=Part(time);using var drawing=line.RenderOpen();
        if(part>0){drawing.PushClip(new RectangleGeometry(new Rect(barLeft,barTop,BarWidth,BarHeight),2,2));drawing.DrawRoundedRectangle(look.Accent,null,new Rect(barLeft,barTop,BarWidth*part,BarHeight),2,2);}
    }
    internal static double Part(double time)=>Even((time-.8)/.7)*.45+Even(time-1.5)*.55;
    private static double Out(double value)=>1-Math.Pow(1-Math.Clamp(value,0,1),4);
    private static double Even(double value){value=Math.Clamp(value,0,1);return value*value*(3-2*value);}

    // The pane with its soft shadow is drawn once: a live blur would cost every frame.
    private static ImageSource Card(StartSplashLook look,double scale,BitmapSource? still)
    {
        var pane=new Rect(Room,Room,CardWidth,CardHeight);var shape=new RectangleGeometry(pane,36,36);
        var shadow=new DrawingVisual{Effect=new DropShadowEffect{BlurRadius=60,ShadowDepth=24,Direction=270,Opacity=.55}};
        using(var drawing=shadow.RenderOpen()){drawing.DrawGeometry(Brushes.Black,null,shape);}
        var outside=new ContainerVisual{Clip=new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(new Rect(0,0,Width,Height)),shape)};outside.Children.Add(shadow);
        var face=new DrawingVisual();
        using(var drawing=face.RenderOpen())
        {
            if(still!=null)
            {
                var lens=LiquidGlass.PreviewBend(still,new Rect(Room*scale,Room*scale,CardWidth*scale,CardHeight*scale),36*scale,look.Strength);
                drawing.PushClip(shape);drawing.DrawImage(lens,pane);
                var veil=look.Light?Color.FromRgb(0xF5,0xFB,0xFC):Color.FromRgb(0x17,0x14,0x13);veil.A=(byte)Math.Round(255*Veil(look.Tint,Brightness(lens),look.Light));
                drawing.DrawRectangle(Frozen(veil),null,pane);drawing.Pop();LiquidGlass.DrawRim(drawing,shape,pane);
            }
            else drawing.DrawGeometry(new LinearGradientBrush(look.Top,look.Bottom,75),null,shape);
            if(still==null)
            {
                var edge=new Pen(new LinearGradientBrush(Color.FromArgb((byte)Math.Min(255,look.Line.A*2),look.Line.R,look.Line.G,look.Line.B),look.Line,90),1);
                drawing.DrawRoundedRectangle(null,edge,new Rect(pane.X+.5,pane.Y+.5,pane.Width-1,pane.Height-1),35.5,35.5);
            }
        }
        var whole=new ContainerVisual();whole.Children.Add(outside);whole.Children.Add(face);
        var image=new RenderTargetBitmap((int)Math.Ceiling(Width*scale),(int)Math.Ceiling(Height*scale),96*scale,96*scale,PixelFormats.Pbgra32);image.Render(whole);image.Freeze();return image;
    }
    // The name has to stay readable: dark glass thickens over a white page, light glass over a dark one.
    internal static double Veil(double tint,double light,bool lightGlass)=>Math.Min(.8,tint+.45*Even(((lightGlass?1-light:light)-.55)/.35));
    private static double Brightness(BitmapSource picture)
    {
        var small=new FormatConvertedBitmap(new TransformedBitmap(picture,new ScaleTransform(16d/picture.PixelWidth,16d/picture.PixelHeight)),PixelFormats.Gray8,null,0);
        int width=small.PixelWidth,height=small.PixelHeight;var grey=new byte[width*height];small.CopyPixels(grey,width,0);double sum=0;foreach(byte value in grey)sum+=value;return sum/grey.Length/255;
    }
    // The sign with its own shadow, also drawn once.
    private static ImageSource Mark(double scale)
    {
        var image=new BitmapImage();image.BeginInit();image.UriSource=new Uri("pack://application:,,,/MayBi;component/Assets/SettingsHome/maybi-mark.png");image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=372;image.EndInit();image.Freeze();
        var place=new Rect(MarkRoom,MarkRoom,124,119);var picture=new DrawingVisual{Effect=new DropShadowEffect{BlurRadius=30,ShadowDepth=12,Direction=270,Opacity=.6}};RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.HighQuality);
        using(var drawing=picture.RenderOpen()){drawing.PushClip(new RectangleGeometry(place,32,32));drawing.DrawImage(image,place);}
        double width=124+MarkRoom*2,height=119+MarkRoom*2;var drawn=new RenderTargetBitmap((int)Math.Ceiling(width*scale),(int)Math.Ceiling(height*scale),96*scale,96*scale,PixelFormats.Pbgra32);drawn.Render(picture);drawn.Freeze();return drawn;
    }
    private static Brush Frozen(Color color){var brush=new SolidColorBrush(color);brush.Freeze();return brush;}
}
