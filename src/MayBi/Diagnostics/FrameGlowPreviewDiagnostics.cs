using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Draws the frame glow of several styles along the top of a 1920 px wide screen, around the island and both
// capsules, over a dark and a bright test wallpaper, so the look can be judged in CI without a desktop:
// --diagnostics <dir> --isolated-diagnostics --frame-glow-preview-only
// The glow is the app's own scene; the island and capsules are their outlines filled like the real ones.
internal static class FrameGlowPreviewDiagnostics
{
    private const int Width=1920,Height=230;

    internal static Task Run(Settings settings,string directory,Action<string,bool> check)
    {
        Directory.CreateDirectory(directory);
        var accent=Color.FromRgb(0xC7,0xFF,0x91);
        foreach(var preset in new[]{"Aurora","Neon","Sunset","Rainbow","Comet","Soft"})
        foreach(var (name,bright) in new[]{("dark",false),("bright",true)})
        {
            if(bright&&preset is not ("Aurora" or "Neon"))continue;
            var s=new Settings{FrameGlowEnabled=true,FrameGlowPreset=preset,FrameGlowLeftCapsule=true,FrameGlowRightCapsule=true};
            s.Normalize();
            var look=FrameGlowLook.From(s,accent);
            var image=Scene(look,bright,3.2);
            check($"Frame glow preview {preset} on the {name} wallpaper drawn",image.PixelWidth==Width);
            Save(image,Path.Combine(directory,$"frameglow-{preset.ToLowerInvariant()}-{name}.png"));
            if(!bright)Save(Zoom(image),Path.Combine(directory,$"frameglow-{preset.ToLowerInvariant()}-zoom.png"));
        }
        return Task.CompletedTask;
    }

    private static readonly Rect Island=new(810,0,300,38),Left=new(560,0,190,34),Right=new(1170,0,190,34);

    private static BitmapSource Scene(FrameGlowLook look,bool bright,double time)
    {
        var monitor=new Rect(0,0,Width,1080);
        var island=IslandGeometry.Create(Island.Width,Island.Height,18,true,Island.Left);
        var left=new RectangleGeometry(Left,17,17);var right=new RectangleGeometry(Right,17,17);
        var parts=new List<Geometry>{island,left,right};
        var region=FrameGlowShape.Build(monitor,true,1,Island.Left+Island.Width/2,1,parts);
        var band=FrameGlowShape.Band(monitor,1,Island.Left+Island.Width/2,1,Island,parts);
        var scene=new FrameGlowScene();
        double height=Math.Max(Height,FrameGlowScene.RibbonHeight(look,1));
        scene.Build(region,new Rect(0,0,Width,height),1,look,Island.Bottom*.55,band);
        scene.Animate(0,null,false);scene.Animate(time,null,false);
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())
        {
            var sky=bright?new LinearGradientBrush(Color.FromRgb(150,196,240),Color.FromRgb(222,234,246),90):new LinearGradientBrush(Color.FromRgb(18,24,40),Color.FromRgb(46,58,92),90);
            dc.DrawRectangle(sky,null,new Rect(0,0,Width,Height));
            var hill=new SolidColorBrush(bright?Color.FromRgb(132,178,98):Color.FromRgb(28,34,54));
            dc.DrawEllipse(hill,null,new Point(420,330),520,150);dc.DrawEllipse(hill,null,new Point(1500,350),620,170);
            dc.DrawDrawing(scene.Drawing);
            dc.DrawGeometry(Brushes.Black,null,island);
            var glass=new SolidColorBrush(Color.FromArgb(230,0x15,0x19,0x1D));
            dc.DrawGeometry(glass,new Pen(new SolidColorBrush(Color.FromArgb(60,255,255,255)),1),left);
            dc.DrawGeometry(glass,new Pen(new SolidColorBrush(Color.FromArgb(60,255,255,255)),1),right);
        }
        var image=new RenderTargetBitmap(Width,Height,96,96,PixelFormats.Pbgra32);image.Render(visual);image.Freeze();return image;
    }

    // The middle 960 px at twice the size, to see the edges of the light around the island.
    private static BitmapSource Zoom(BitmapSource image)
    {
        var crop=new CroppedBitmap(image,new Int32Rect(480,0,960,Height));
        var scaled=new TransformedBitmap(crop,new ScaleTransform(2,2));scaled.Freeze();return scaled;
    }

    private static void Save(BitmapSource image,string path)
    {
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
        using var file=File.Create(path);encoder.Save(file);
    }
}
