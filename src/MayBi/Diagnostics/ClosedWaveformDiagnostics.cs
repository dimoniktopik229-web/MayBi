using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class ClosedWaveformDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        T Field<T>(string name)=>(T)typeof(OverlayWindow).GetField(name,flags)!.GetValue(island)!;
        BitmapSource Snapshot(double dpi=1)
        {
            island.UpdateLayout();var full=new RenderTargetBitmap((int)Math.Ceiling(island.ActualWidth*dpi),(int)Math.Ceiling(island.ActualHeight*dpi),96*dpi,96*dpi,PixelFormats.Pbgra32);full.Render(island);
            int width=(int)Math.Ceiling(island.PaintedWidth*dpi),height=(int)Math.Ceiling(island.PaintedHeight*dpi);
            return new CroppedBitmap(full,new Int32Rect(Math.Max(0,(full.PixelWidth-width)/2),0,width,height));
        }
        void Capture(string name,double dpi=1)
        {var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(Snapshot(dpi)));using var file=File.Create(Path.Combine(directory,name+".png"));png.Save(file);}
        app.Media.Dispose();app.Media.DiagnosticFixture=true;app.Media.DiagnosticPlayback(true);app.Audio.DiagnosticPeak=()=>0;
        var art=new DrawingGroup();using(var dc=art.Open()){dc.DrawRectangle(UI.Brush("#94B7CF"),null,new Rect(0,0,20,20));dc.DrawEllipse(UI.Brush("#E5D9B8"),null,new Point(10,10),7,7);}art.Freeze();typeof(MediaService).GetProperty("Artwork")!.SetValue(app.Media,new DrawingImage(art));
        var s=app.Settings;s.ClosedMediaIcon="Artwork";s.ClosedMediaContent="Waveform";s.HideMaximized=s.HideFullscreen=s.AlwaysTucked=false;s.SmartActivities=false;s.Preset="Mac";s.Top=0;s.Width=327;s.Height=36;s.ReduceMotion=true;s.LiveActivity=true;s.Clock24Hour=true;app.Assistant.Options.IslandCharacter=true;
        app.ChangeSettings();island.Collapse();await Task.Delay(160);island.UpdateLayout();
        var wave=Field<ActivityVisual>("closedTitleWave");var clock=Field<TextBlock>("compactClock");var cover=Field<Border>("closedCover");var coverImage=Field<Image>("closedCoverImage");
        var bands=new float[25];for(int i=0;i<25;i++)bands[i]=(float)(.08+.8*Math.Exp(-Math.Pow((i-6)/4d,2))+.55*Math.Exp(-Math.Pow((i-17)/2d,2)));
        void Feed(){for(int i=0;i<15;i++)wave.Sample(.4,1/60d,0,false,false,true,i/60d,true,false,bands,s.WaveformSensitivity);}
        Feed();check("Closed waveform uses 104 by 22 DIP at the user's 327 by 36 dock size",island.ClosedTitleWaveVisible && island.ClosedCoverVisible && Math.Abs(wave.ActualWidth-104)<1 && wave.ActualHeight==22);
        var bounds=wave.TransformToAncestor(island).TransformBounds(new Rect(wave.RenderSize));var clockBounds=clock.TransformToAncestor(island).TransformBounds(new Rect(clock.RenderSize));
        var coverBounds=cover.TransformToAncestor(island).TransformBounds(new Rect(cover.RenderSize));
        check("Larger rounded artwork fits the 36 DIP dock without displacing the spectrum",cover.ActualWidth==26 && cover.ActualHeight==26 && cover.Clip is RectangleGeometry clip && clip.RadiusX==6 && coverBounds.Top>=0 && coverBounds.Bottom<=island.PaintedHeight && coverBounds.Right<=bounds.Left);
        check("Closed artwork reuses the decoded media image",ReferenceEquals(coverImage.Source,app.Media.Artwork));
        check("Enlarged closed waveform leaves the clock and companion their own space",bounds.Right<clockBounds.Left && wave.WaveBarHeight(6,22)>17 && wave.WaveBarHeight(0,22)<10);
        check("Text and spectrum never share a visible header slot",Field<Border>("closedSummaryHost").Visibility==Visibility.Collapsed);
        Capture("closed-waveform-327");Capture("closed-waveform-327-150",1.5);Capture("closed-waveform-327-200",2);
        var gif=new GifBitmapEncoder();var transform=new SpectrumTransform(48000);
        for(int frame=0;frame<180;frame++)
        {
            for(int sample=0;sample<800;sample++)
            {
                double t=(frame*800+sample)/48000d;
                double bass=Math.Exp(-(t%.5)*18),mids=Math.Pow(Math.Max(0,Math.Sin(t*8)),2),treble=Math.Pow(Math.Max(0,Math.Sin(t*17)),10);
                transform.Add(t is >.25 and <2.1?(float)(.3*bass*Math.Sin(2*Math.PI*120*t)+.11*mids*Math.Sin(2*Math.PI*1100*t)+.06*treble*Math.Sin(2*Math.PI*6500*t)):0);
            }
            wave.Sample(.4,1/60d,0,false,false,true,frame/60d,true,false,transform.Bands,s.WaveformSensitivity);
            if(frame%2==0)
            {
                await Task.Delay(1);
                var metadata=new BitmapMetadata("gif");metadata.SetQuery("/grctlext/Delay",(ushort)(frame%6==0?4:3));gif.Frames.Add(BitmapFrame.Create(Snapshot(2),null,metadata,null));
                if(frame is 36 or 76 or 116)Capture("closed-waveform-fft-"+frame,2);
            }
        }
        using(var file=File.Create(Path.Combine(directory,"closed-waveform.gif")))gif.Save(file);
        foreach(var size in new[]{(Width:180d,Height:28d),(Width:400d,Height:72d)})
        {
            s.Width=size.Width;s.Height=size.Height;app.ChangeSettings();await Task.Delay(80);island.UpdateLayout();Feed();
            check("Closed waveform fits dock bounds at "+size.Width+" by "+size.Height,wave.ActualWidth>5 && wave.ActualWidth<=104 && wave.ActualHeight<=s.Height && wave.WaveBarHeight(6,wave.ActualHeight)<=wave.ActualHeight);
            var smallCover=cover.TransformToAncestor(island).TransformBounds(new Rect(cover.RenderSize));var smallWave=wave.TransformToAncestor(island).TransformBounds(new Rect(wave.RenderSize));var smallClock=clock.TransformToAncestor(island).TransformBounds(new Rect(clock.RenderSize));
            check("Artwork keeps its inset and separate spectrum and clock slots at "+size.Width+" by "+size.Height,cover.ActualWidth==Math.Clamp(size.Height-8,20,26) && smallCover.Top>=0 && smallCover.Bottom<=island.PaintedHeight && smallCover.Right<=smallWave.Left && smallWave.Right<=smallClock.Left);
            Capture("closed-waveform-"+size.Width);
        }
        wave.Sample(0,.1,0,false,false,false,0);check("Paused compact waveform settles to a quiet baseline",Enumerable.Range(0,25).All(i=>wave.WaveBarHeight(i,22)==.5 && wave.WaveBarOpacity(i)==.1));
        check("Compact waveform checks never connect voice, share a screen or capture audio",!app.Assistant.VoiceConnected && !app.Assistant.Desktop.Sharing && app.Audio.SpectrumCaptureCount==0);
        File.WriteAllText(Path.Combine(directory,"capture-notes.txt"),"Static synthetic frequency-band fixtures and a synthetic in-memory 48 kHz bass/speech/treble signal through the production FFT, not a recording of music. FFT and smoothing advance at 60 Hz; the GIF stores every second frame at approximately 30 Hz. Full dock WPF renderings at 100/150/200% raster scale, not physical monitor movement or GPU-presented-frame measurement. No keys, microphone, screen capture, media transport command or audio recording used.");
    }
}
