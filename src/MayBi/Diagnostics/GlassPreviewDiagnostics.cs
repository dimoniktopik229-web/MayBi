using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace MayBi;

// Draws the usual glass (no lens) of a dock-sized panel, a widget card, a MayFinder panel and a capsule over a
// dark and a bright test wallpaper, so the material can be judged in CI without a desktop:
// --diagnostics <dir> --isolated-diagnostics --glass-preview-only
// Windows blurs what lies behind real panels itself and WPF cannot capture that, so here the blur is drawn
// under each panel from the same wallpaper; everything above it is the app's own paint.
internal static class GlassPreviewDiagnostics
{
    private const int Width=1600,Height=900;

    internal static Task Run(Settings settings,string directory,Action<string,bool> check)
    {
        Directory.CreateDirectory(directory);
        settings.MayFinderStyle="Glass";
        foreach(var (name,bright) in new[]{("dark",false),("bright",true)})
        {
            var wallpaper=Wallpaper(bright);
            var blurred=Blurred(wallpaper);
            var scene=Scene(wallpaper,blurred);
            check($"Glass preview on the {name} wallpaper drawn",scene.PixelWidth==Width);
            Save(scene,Path.Combine(directory,$"glass-{name}.png"));
        }
        return Task.CompletedTask;
    }

    private static BitmapSource Scene(BitmapSource wallpaper,BitmapSource blurred)
    {
        var canvas=new Canvas{Width=Width,Height=Height};
        canvas.Children.Add(new Image{Source=wallpaper,Width=Width,Height=Height});
        void Panel(Rect area,double radius,bool capsule,Brush fill,UIElement content)
        {
            Geometry shape=capsule?IslandGeometry.Create(area.Width,area.Height,radius,true):new RectangleGeometry(new Rect(0,0,area.Width,area.Height),radius,radius);
            // The system blur behind the panel.
            var behind=new Image{Source=new CroppedBitmap(blurred,new Int32Rect((int)area.X,(int)area.Y,(int)area.Width,(int)area.Height)),Width=area.Width,Height=area.Height,Clip=shape};
            Canvas.SetLeft(behind,area.X);Canvas.SetTop(behind,area.Y);canvas.Children.Add(behind);
            var surface=new SurfaceBorder{Capsule=capsule,GlassOverride=true,Background=fill,CornerRadius=new CornerRadius(radius),Width=area.Width,Height=area.Height,Child=content};
            Canvas.SetLeft(surface,area.X);Canvas.SetTop(surface,area.Y);canvas.Children.Add(surface);
        }
        var glass=GlassTransparency.Apply(SurfaceMaterial.Glass);
        var lens=GlassTransparency.Apply(SurfaceMaterial.GlassLens);
        Panel(new Rect(60,190,300,290),28,false,glass,Stack(HorizontalAlignment.Center,22,("Душанбе",26,FontWeights.SemiBold,1),("Сегодня",14,FontWeights.Normal,.75),("21°",64,FontWeights.SemiBold,1),("Облачно",16,FontWeights.Normal,.85)));
        Panel(new Rect(1180,190,360,230),22,false,glass,Stack(HorizontalAlignment.Left,20,("Память",18,FontWeights.SemiBold,1),("Занято 11,2 из 16 ГБ",14,FontWeights.Normal,.75),("Firefox      2,1 ГБ",14,FontWeights.Normal,.9),("Code         1,4 ГБ",14,FontWeights.Normal,.9),("Telegram     0,6 ГБ",14,FontWeights.Normal,.9)));
        Panel(new Rect(1080,0,320,42),21,true,lens,Stack(HorizontalAlignment.Center,10,("Сейчас играет · Ночной город",13,FontWeights.SemiBold,1)));
        Panel(new Rect(490,800,620,78),24,false,glass,Dock());
        canvas.Measure(new Size(Width,Height));canvas.Arrange(new Rect(0,0,Width,Height));canvas.UpdateLayout();
        var image=new RenderTargetBitmap(Width,Height,96,96,PixelFormats.Pbgra32);image.Render(canvas);image.Freeze();return image;
    }

    private static UIElement Stack(HorizontalAlignment align,double pad,params (string Text,double Size,FontWeight Weight,double Opacity)[] lines)
    {
        var stack=new StackPanel{Margin=new Thickness(pad,pad*.6,pad,pad*.6),HorizontalAlignment=align,VerticalAlignment=VerticalAlignment.Center};
        foreach(var (text,size,weight,opacity) in lines)
            stack.Children.Add(new TextBlock{Text=text,FontSize=size,FontWeight=weight,Foreground=Brushes.White,Opacity=opacity,FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI"),HorizontalAlignment=align,Margin=new Thickness(0,1,0,1)});
        return stack;
    }

    private static UIElement Dock()
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        foreach(string color in new[]{"#3D7BFF","#FFC233","#2FA4FF","#3FA2FF","#FF4D6A","#7C5CFF","#8A8F99"})
            row.Children.Add(new Border{Width=52,Height=52,CornerRadius=new CornerRadius(13),Margin=new Thickness(6,0,6,0),Background=UI.Brush(color)});
        return row;
    }

    private static BitmapSource Blurred(BitmapSource wallpaper)
    {
        // Mirrored past the edges so the blur does not darken toward them, as the system blur does not.
        var brush=new ImageBrush(wallpaper){TileMode=TileMode.FlipXY,Viewport=new Rect(0,0,Width,Height),ViewportUnits=BrushMappingMode.Absolute};
        var host=new Border{Width=Width+200,Height=Height+200,Background=brush,Effect=new BlurEffect{Radius=60,KernelType=KernelType.Gaussian,RenderingBias=RenderingBias.Quality},RenderTransform=new TranslateTransform(-100,-100)};
        brush.Transform=new TranslateTransform(100,100);
        host.Measure(new Size(Width+200,Height+200));host.Arrange(new Rect(0,0,Width+200,Height+200));
        var image=new RenderTargetBitmap(Width,Height,96,96,PixelFormats.Pbgra32);image.Render(host);image.Freeze();return image;
    }

    // Dark: an evening sky over ridges with thin lines and text. Bright: a pale sky with clouds and a sunlit field.
    private static BitmapSource Wallpaper(bool bright)
    {
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())
        {
            if(!bright)
            {
                dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(46,78,128),Color.FromRgb(214,150,120),90),null,new Rect(0,0,Width,Height));
                dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(255,214,150)),null,new Point(1200,230),80,80);
                dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(40,52,78)),null,Ridge(520,150,220,50,80));
                dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(22,28,44)),null,Ridge(660,80,160,26,50,1));
            }
            else
            {
                dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(150,196,240),Color.FromRgb(232,240,248),90),null,new Rect(0,0,Width,Height));
                var cloud=new SolidColorBrush(Color.FromArgb(230,255,255,255));
                foreach(var (x,y,r) in new (double X,double Y,double R)[]{(300,180,90),(400,160,110),(520,190,80),(1150,120,100),(1260,140,80),(900,330,70),(980,320,90)})dc.DrawEllipse(cloud,null,new Point(x,y),r*1.4,r*.7);
                dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(132,178,98)),null,Ridge(640,60,260,20,70));
                dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(214,196,120)),null,Ridge(760,30,200,14,45,1));
            }
            var face=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
            var ink=bright?new SolidColorBrush(Color.FromArgb(200,30,40,60)):Brushes.White;
            for(int y=60,k=0;y<Height;y+=140,k++)
                dc.DrawText(new FormattedText("MayBi  Glass  0123456789  Душанбе",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,face,40,ink,1),new Point(40+k%3*40,y));
        }
        var image=new RenderTargetBitmap(Width,Height,96,96,PixelFormats.Pbgra32);image.Render(visual);image.Freeze();return image;
    }

    private static Geometry Ridge(double baseLine,double high,double wide,double ripple,double fine,double phase=0)
    {
        var figure=new PathFigure{StartPoint=new(0,Height),IsClosed=true,IsFilled=true};
        for(int x=0;x<=Width;x+=30)figure.Segments.Add(new LineSegment(new Point(x,baseLine-high*Math.Pow(Math.Sin(x/wide+phase),2)-ripple*Math.Sin(x/fine)),true));
        figure.Segments.Add(new LineSegment(new Point(Width,Height),true));
        var geometry=new PathGeometry([figure]);geometry.Freeze();return geometry;
    }

    private static void Save(BitmapSource image,string path)
    {
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
        using var file=File.Create(path);encoder.Save(file);
    }
}
