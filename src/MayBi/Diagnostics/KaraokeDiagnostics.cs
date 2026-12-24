using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Draws the karaoke line with word times, wrapped to two rows, and without word times. Original sample text only.
internal static class KaraokeDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        app.Settings.LyricsAnimation="Karaoke";app.Settings.LyricsOffset=0;app.Settings.ReduceMotion=false;Motion.Configure(app.Settings);
        // A server session reports animations as off, and the line is then shown filled at once.
        if(!Motion.Enabled){check("Karaoke previews need Windows animations",false);return;}
        var view=new LyricsView(app,sources:false);
        var window=new Window{Content=view,Width=360,Height=220,Background=UI.Brush("#151618"),WindowStyle=WindowStyle.None,ShowInTaskbar=false,ShowActivated=false,Left=0,Top=0};
        window.Show();
        var sweep=(RectangleGeometry)typeof(LyricsView).GetField("sweep",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(view)!;
        async Task<Rect> At(LyricResult lyrics,double seconds,string name)
        {
            view.SetFixture(lyrics,seconds,12);await Task.Delay(180);view.SetFixture(lyrics,seconds,12);await Task.Delay(180);window.UpdateLayout();
            var image=new RenderTargetBitmap(720,440,192,192,PixelFormats.Pbgra32);image.Render(window);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using var file=File.Create(Path.Combine(directory,"karaoke-"+name+".png"));png.Save(file);
            return sweep.Rect;
        }
        var words=new LyricResult(LyricTiming.Parse("[00:00]Город засыпает\n[00:01]<00:01>Огни<00:01.400> <00:03>города<00:03.500>\n[00:06]Светят до утра"),"Synced lyrics · sample");
        var pause=await At(words,1.6,"pause");var later=await At(words,2.8,"pause-later");
        // Only the invisible gap between the two words (about 5 px) may be crossed while nobody sings.
        check($"The fill waits on the first word during a pause ({pause.Width:0.0}, {later.Width:0.0})",pause.Width>10 && later.Width>=pause.Width && later.Width-pause.Width<6);
        var second=await At(words,3.4,"second-word");check("The fill goes on with the second word",second.Width>later.Width+15);
        var wrapped=new LyricResult(LyricTiming.Parse("[00:00]<00:00>Огни большого города <00:02>горят над тихой рекой <00:04>до самого утра<00:06>\n[00:08]Светят"),"Synced lyrics · sample");
        var first=await At(wrapped,1,"wrapped-first-row");var next=await At(wrapped,4.6,"wrapped-second-row");
        check("A wrapped line fills its first row before the second",first.Y<1 && next.Y>10);
        var plain=new LyricResult(LyricTiming.Parse("[00:00]Город засыпает\n[00:04]Огни города\n[00:08]Светят до утра"),"Synced lyrics · sample");
        var even=await At(plain,6,"line-only");check("A line without word times still fills evenly",Math.Abs(even.Width-view.ActualWidth/2)<view.ActualWidth*.1);
        window.Close();
    }
}
