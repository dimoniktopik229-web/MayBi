using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// The card of the start at four moments of the approved mockup splash-2, its lens over a drawn evening, and once over a page.
// profile: --diagnostics <dir> --isolated-diagnostics --start-splash-only
internal static class StartSplashDiagnostics
{
    private const int Wide=(int)StartSplashPicture.Width*2,High=(int)StartSplashPicture.Height*2;

    internal static void Run(App app,string directory,Action<string,bool> check)
    {
        string style=app.Settings.MayFinderStyle;
        foreach(string theme in new[]{"Glass","Dark","Light"})
        {
            app.Settings.MayFinderStyle=theme;app.ChangeSettings();string end="-"+theme.ToLowerInvariant()+".png";
            var sky=Evening();var picture=new StartSplashPicture(StartSplashLook.Live(),2,sky);
            foreach(var (name,time) in new[]{("appears",.42),("waits",1.5),("full",2.7),("leaves",2.92)})
            {
                if(theme!="Glass"&&name!="waits")continue;
                picture.Draw(time,true);Save(picture,sky,"start-splash-"+name+end);
            }
            // The hardest page for each: white below dark glass, black below light glass.
            var page=Page(theme=="Light"?Color.FromRgb(0x14,0x14,0x16):Colors.White);
            var over=new StartSplashPicture(StartSplashLook.Live(),2,page);over.Draw(1.5,true);Save(over,page,"start-splash-page"+end);
        }
        check("The start card is drawn",File.Exists(Path.Combine(directory,"start-splash-waits-glass.png")));
        app.Settings.MayFinderStyle=style;app.ChangeSettings();

        void Save(StartSplashPicture card,BitmapSource behind,string file)
        {
            var under=new DrawingVisual();using(var drawing=under.RenderOpen())drawing.DrawImage(behind,new Rect(0,0,StartSplashPicture.Width,StartSplashPicture.Height));
            var image=new RenderTargetBitmap(Wide,High,192,192,PixelFormats.Pbgra32);image.Render(under);image.Render(card.Root);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using var stream=File.Create(Path.Combine(directory,file));png.Save(stream);
        }
    }

    // Ridges, a sun and light on water: enough lines to see where the lens bends them.
    private static BitmapSource Evening()=>Draw(drawing=>
    {
        drawing.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x6E,0x7F,0xA8),Color.FromRgb(0xF0,0xA9,0x87),90),null,new Rect(0,0,Wide,High*.6));
        drawing.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0xD9,0x8F,0x78),Color.FromRgb(0x2F,0x3A,0x58),90),null,new Rect(0,High*.6,Wide,High*.4));
        drawing.DrawEllipse(UI.Brush("#FFE2B8"),null,new(Wide*.7,High*.36),46,46);
        for(int hill=0;hill<3;hill++)
        {
            var shape=new StreamGeometry();
            using(var line=shape.Open())
            {
                line.BeginFigure(new(0,High*.6),true,true);
                for(int x=0;x<=Wide;x+=16)line.LineTo(new(x,High*(.42+hill*.06)+40*Math.Sin(x*.007+hill*2)+14*Math.Sin(x*.03+hill)),true,false);
                line.LineTo(new(Wide,High*.6),true,false);
            }
            drawing.DrawGeometry(UI.Brush(new[]{"#7C6682","#4A4258","#28293A"}[hill]),null,shape);
        }
        var random=new Random(7);
        for(int i=0;i<160;i++){double y=High*(.62+random.NextDouble()*.38),x=random.NextDouble()*Wide;drawing.DrawLine(new Pen(UI.Brush(i%3==0?"#66FFD9B0":"#33FFFFFF"),2),new(x,y),new(x+30+random.NextDouble()*100,y));}
    });
    private static BitmapSource Page(Color paper)=>Draw(drawing=>
    {
        drawing.DrawRectangle(new SolidColorBrush(paper),null,new Rect(0,0,Wide,High));
        for(int y=40;y<High-40;y+=34)drawing.DrawRectangle(UI.Brush("#707070"),null,new Rect(50,y,Wide-100-y*37%260,9));
    });
    private static BitmapSource Draw(Action<DrawingContext> paint)
    {
        var visual=new DrawingVisual();using(var drawing=visual.RenderOpen())paint(drawing);
        var image=new RenderTargetBitmap(Wide,High,96,96,PixelFormats.Pbgra32);image.Render(visual);image.Freeze();return image;
    }
}
