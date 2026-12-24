using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// The card of the start at four moments of the approved mockup mk42-splash, over a sunset like the one in it.
// profile: --diagnostics <dir> --isolated-diagnostics --start-splash-only
internal static class StartSplashDiagnostics
{
    internal static void Run(App app,string directory,Action<string,bool> check)
    {
        string style=app.Settings.MayFinderStyle;
        foreach(string theme in new[]{"Glass","Dark","Light"})
        {
            app.Settings.MayFinderStyle=theme;app.ChangeSettings();
            var picture=new StartSplashPicture(StartSplashLook.Live(),2);
            foreach(var (name,time) in new[]{("appears",.42),("waits",1.5),("full",2.7),("leaves",2.92)})
            {
                if(theme!="Glass"&&name!="waits")continue;
                picture.Draw(time,true);
                var sky=new DrawingVisual();using(var drawing=sky.RenderOpen())drawing.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0xB9,0x97,0x87),Color.FromRgb(0x5A,0x3A,0x2C),90),null,new Rect(0,0,StartSplashPicture.Width,StartSplashPicture.Height));
                var image=new RenderTargetBitmap((int)StartSplashPicture.Width*2,(int)StartSplashPicture.Height*2,192,192,PixelFormats.Pbgra32);image.Render(sky);image.Render(picture.Root);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using var file=File.Create(Path.Combine(directory,"start-splash-"+name+"-"+theme.ToLowerInvariant()+".png"));png.Save(file);
            }
        }
        check("The start card is drawn",File.Exists(Path.Combine(directory,"start-splash-waits-glass.png")));
        app.Settings.MayFinderStyle=style;app.ChangeSettings();
    }
}
