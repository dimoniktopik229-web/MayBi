using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Draws MayBi's lock screen clocks to transparent PNG files the size of the approved mockup and runs the entrance:
// --diagnostics <dir> --isolated-diagnostics --live-lock-preview-only. Windows itself is never locked.
internal static class LiveLockPreviewDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        Directory.CreateDirectory(directory);
        // The mockup is in Russian.
        app.Settings.UiLanguage="ru";Localization.Configure(app.Settings);
        var art=new DrawingImage(new GeometryDrawing(new LinearGradientBrush(Colors.SteelBlue,Colors.Coral,90),null,new RectangleGeometry(new Rect(0,0,66,66))));art.Freeze();
        var song=new LiveLockMusic("Северный ветер","Тихий океан",art,true,.38);
        var now=new LiveLockReadings(new DateTime(2026,12,24,12,30,0),"snow","\u22121°, к вечеру снег","18:00 Созвон с командой",song);
        void Save(string name,Visual visual,int width,int height)
        {
            var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);image.Render(visual);
            using var file=File.Create(Path.Combine(directory,"lock-"+name+".png"));
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));encoder.Save(file);
        }
        LiveLockFace Face(Settings settings,LiveLockReadings readings,double width=1200,double height=675)
        {
            var face=new LiveLockFace(settings,true);var size=new Size(width,height);
            face.Update(readings);face.Measure(size);face.Arrange(new Rect(size));face.UpdateLayout();return face;
        }
        foreach(string look in Settings.LiveLockClocks)
        {
            var settings=new Settings{WallpaperLiveLockClock=look,WallpaperLiveLockEvent=look=="Side",Clock24Hour=true};
            // The classic look keeps its own sizes, so it is drawn on the full display the mockup shrinks.
            bool classic=look=="Classic";int width=classic?1920:1200,height=classic?1080:675;
            var face=Face(settings,now,width,height);Save(look.ToLowerInvariant(),face,width,height);
            check(look+" clock drawn",face.Clock.ActualWidth>0&&face.PlayerShown==(look=="Capsule"));
        }
        var quiet=Face(new Settings{WallpaperLiveLockClock="Capsule",Clock24Hour=true},now with {Music=null});Save("capsule-no-music",quiet,1200,675);
        check("Without music the capsule look is the centered clock",!quiet.PlayerShown);
        Save("center-music",Face(new Settings{WallpaperLiveLockMusic=true,WallpaperLiveLockEvent=true,Clock24Hour=true},now),1200,675);
        check("The hint can be left out",Face(new Settings{WallpaperLiveLockHint="Hide"},now).Hint==null);

        // The entrance on a real window, in its own time.
        foreach(var (name,settings) in new[]{("motion",new Settings{Clock24Hour=true}),("always",new Settings{WallpaperLiveLockHint="Always"}),("reduced",new Settings{ReduceMotion=true})})
        {
            var face=new LiveLockFace(settings,true);
            var window=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowActivated=false,ShowInTaskbar=false,Width=1200,Height=675,Left=0,Top=0,Background=Brushes.Black,Content=face};
            try
            {
                window.Show();face.Update(now);await Task.Delay(300);
                var clock=System.Diagnostics.Stopwatch.StartNew();face.Appear();
                async Task<(double Clock,double Rise,double Hint)> At(double seconds)
                {
                    double wait=seconds-clock.Elapsed.TotalSeconds;if(wait>0)await Task.Delay(TimeSpan.FromSeconds(wait));
                    if(name=="motion")Save(FormattableString.Invariant($"motion-{seconds}"),face,1200,675);
                    return(face.Clock.Opacity,(face.Clock.RenderTransform as TranslateTransform)?.Y??0,face.Hint!.Opacity);
                }
                var start=await At(.1);var middle=await At(.4);var settled=await At(3);var late=await At(6);
                check($"{name}: the clock is not there at once ({start.Clock:0.00})",start.Clock<.05&&start.Hint<.05);
                check($"{name}: then it comes ({middle.Clock:0.00}, {middle.Rise:0.0} units below)",middle.Clock is >.1 and <1&&(name=="reduced"?middle.Rise==0:middle.Rise is >0 and <18));
                check($"{name}: and stands with the hint",settled.Clock==1&&settled.Rise==0&&settled.Hint==1);
                check($"{name}: the hint {(name=="always"?"stays":"leaves")}",late.Hint==(name=="always"?1:0)&&late.Clock==1);
            }
            finally{window.Close();}
        }

        // The screen itself: it opens over the displays, tells the time and closes.
        var live=new Settings{WallpaperLiveLockSyncFrame=false,WallpaperLiveLockClock="Capsule"};int asked=0;
        using var wallpapers=new WallpaperController(live,app.Store.Log,new WallpaperTests.FakeDesktop());
        using var screen=new LiveLockScreen(live,wallpapers,app.Store.Log,()=>{asked++;return now;});
        screen.Show();await Task.Delay(1500);
        check("The lock screen opens with the chosen clock",screen.Active&&asked>0&&screen.Faces.Any(face=>face.PlayerShown));
        screen.Close();check("and closes",!screen.Active);
    }
}
