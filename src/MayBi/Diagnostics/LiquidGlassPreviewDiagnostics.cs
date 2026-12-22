using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Draws the liquid glass lens over a fixed test wallpaper, with fine lines and text that show every seam,
// fold and colour fringe, so the look can be judged in CI without a desktop:
// --diagnostics <dir> --isolated-diagnostics --liquid-glass-preview-only
internal static class LiquidGlassPreviewDiagnostics
{
    private const int Width=1920,Height=1080;
    // Name, place, corner radius, how it meets the screen edge.
    private static readonly (string Name,Rect Area,double Radius,string Kind)[] Panels=
    [
        ("dock",new(640,982,640,78),26,"panel"),
        ("capsule",new(1240,0,300,42),21,"capsule"),
        ("island",new(770,0,380,46),23,"notch"),
        ("card",new(80,300,300,260),30,"panel"),
        ("pill",new(1300,500,420,64),32,"panel"),
        ("small",new(1500,820,180,40),20,"panel"),
    ];

    internal static Task Run(string directory,Action<string,bool> check)
    {
        Directory.CreateDirectory(directory);
        var wallpaper=Wallpaper();
        Save(wallpaper,Path.Combine(directory,"lens-0-wallpaper.png"));
        foreach(int strength in new[]{30,60,100})
        {
            var started=System.Diagnostics.Stopwatch.StartNew();
            var scene=Scene(wallpaper,strength);
            check($"Lens preview at strength {strength} drawn in {started.ElapsedMilliseconds} ms",scene.PixelWidth==Width);
            Save(scene,Path.Combine(directory,$"lens-s{strength:000}.png"));
        }
        Save(Scene(wallpaper,60,live:true),Path.Combine(directory,"lens-live-s060.png"));
        var frame=System.Diagnostics.Stopwatch.StartNew();
        for(int i=0;i<10;i++)LiquidGlass.LiveFrame(wallpaper,"Fill",1,Width,Height);
        check($"Reading a frame of a live wallpaper takes {frame.ElapsedMilliseconds/10.0:0.0} ms",true);
        // How long the dock's lens takes on its own, the panel that is redrawn most.
        var timer=System.Diagnostics.Stopwatch.StartNew();
        for(int i=0;i<3;i++)LiquidGlass.PreviewBend(wallpaper,Panels[0].Area,Panels[0].Radius,.6);
        timer.Restart();
        for(int i=0;i<20;i++)LiquidGlass.PreviewBend(wallpaper,Panels[0].Area,Panels[0].Radius,.6);
        check($"Dock lens takes {timer.ElapsedMilliseconds/20.0:0.0} ms",true);
        return Task.CompletedTask;
    }

    private static BitmapSource Scene(BitmapSource wallpaper,int strength,bool live=false)
    {
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())
        {
            dc.DrawImage(wallpaper,new Rect(0,0,Width,Height));
            var veil=new LinearGradientBrush(Color.FromArgb(178,45,47,49),Color.FromArgb(166,26,28,30),45);veil.Freeze();
            foreach(var (_,area,radius,kind) in Panels)
            {
                var bent=live?LiquidGlass.PreviewLiveBend(wallpaper,area,radius,strength/100.0):LiquidGlass.PreviewBend(wallpaper,area,radius,strength/100.0);
                var contour=new RectangleGeometry(area,radius,radius);contour.Freeze();
                dc.PushClip(contour);dc.DrawImage(bent,area);dc.Pop();
                dc.PushOpacity(.22);dc.DrawGeometry(veil,null,contour);dc.Pop();
                if(kind=="notch")continue;
                if(kind=="capsule")dc.PushClip(new RectangleGeometry(new Rect(area.X,area.Y+2,area.Width,Math.Max(0,area.Height-2))));
                LiquidGlass.DrawRim(dc,contour,area);
                if(kind=="capsule")dc.Pop();
            }
        }
        var image=new RenderTargetBitmap(Width,Height,96,96,PixelFormats.Pbgra32);image.Render(visual);image.Freeze();return image;
    }

    // Sky, sun, two ridges, thin white lines and rows of text: smooth areas show banding and fringes,
    // thin lines and letters show seams and folds.
    private static BitmapSource Wallpaper()
    {
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())
        {
            var sky=new LinearGradientBrush(Color.FromRgb(46,78,128),Color.FromRgb(214,150,120),90);
            dc.DrawRectangle(sky,null,new Rect(0,0,Width,Height));
            dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(255,214,150)),null,new Point(1440,270),90,90);
            dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(40,52,78)),null,Ridge(620,180,260,60,90,40));
            dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(22,28,44)),null,Ridge(780,90,190,30,55,30,1));
            var white=new Pen(new SolidColorBrush(Color.FromRgb(235,235,235)),3);
            for(int x=80;x<Width;x+=160)dc.DrawLine(white,new Point(x,700),new Point(x,Height));
            var wire=new Pen(Brushes.White,2);
            for(int j=0;j<2;j++)dc.DrawLine(wire,new Point(0,720+j*14),new Point(Width,690+j*14));
            var thin=new Pen(Brushes.White,1);
            for(int y=0;y<Height;y+=90)dc.DrawLine(thin,new Point(0,y+.5),new Point(Width,y+.5));
            var face=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
            int k=0;
            for(int y=40;y<Height;y+=120,k++)
            {
                var text=new FormattedText("MayBi  Liquid  Glass  0123456789  Душанбе",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,face,46,Brushes.White,1);
                dc.DrawText(text,new Point(60+k%3*40,y));
            }
        }
        var image=new RenderTargetBitmap(Width,Height,96,96,PixelFormats.Pbgra32);image.Render(visual);image.Freeze();return image;
    }

    private static Geometry Ridge(double baseLine,double high,double wide,double ripple,double fine,int step,double phase=0)
    {
        var figure=new PathFigure{StartPoint=new(0,Height),IsClosed=true,IsFilled=true};
        for(int x=0;x<=Width;x+=step)
        {
            double y=baseLine-high*Math.Pow(Math.Sin(x/wide+phase),2)-ripple*Math.Sin(x/fine);
            figure.Segments.Add(new LineSegment(new Point(x,y),true));
        }
        figure.Segments.Add(new LineSegment(new Point(Width,Height),true));
        var geometry=new PathGeometry([figure]);geometry.Freeze();return geometry;
    }

    private static void Save(BitmapSource image,string path)
    {
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
        using var file=File.Create(path);encoder.Save(file);
    }
}
