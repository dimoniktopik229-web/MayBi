using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal static class RecordingBarTests
{
    internal static void Run(Action<string,bool> test)
    {
        test("The recording clock shows hours only when there are some",MayBiTools.RecordingClock(TimeSpan.FromSeconds(42))=="00:42"&&MayBiTools.RecordingClock(new TimeSpan(1,4,42))=="1:04:42");
        var bar=new RecordingBar(_=>{},()=>{},()=>{});
        bar.Show(new("00:42",false,"1080p · 30",true,null),Brushes.White);
        Button Find(string id)=>bar.Children.OfType<Button>().Single(button=>AutomationProperties.GetAutomationId(button)==id);
        test("A track the video does not have cannot be switched on",Find("RecordingSound").IsEnabled&&!Find("RecordingMicrophone").IsEnabled);
        string pause=AutomationProperties.GetName(Find("RecordingPause")),sound=AutomationProperties.GetName(Find("RecordingSound"));
        bar.Show(new("00:43",true,"1080p · 30",false,null),Brushes.White);
        test("The buttons say what a press will do",AutomationProperties.GetName(Find("RecordingPause"))!=pause&&AutomationProperties.GetName(Find("RecordingSound"))!=sound);
        double need=bar.Need();bar.Width=need;bar.Height=32;bar.Measure(new Size(need,32));bar.Arrange(new Rect(0,0,need,32));bar.UpdateLayout();
        var stop=Find("RecordingStop");
        test("The island makes room for every recording control",need>200&&stop.TranslatePoint(new Point(stop.ActualWidth,0),bar).X<=need+.5&&Math.Abs(bar.Need()-need)<.5);
        bar.Show(new("00:08",false,MayBiTools.GifQuality(15),null,null,true),Brushes.White);
        test("A GIF shows no buttons for sound",Find("RecordingSound").Visibility==Visibility.Collapsed&&Find("RecordingMicrophone").Visibility==Visibility.Collapsed&&bar.Need()<need);
        AreaBar(test);Gif(test);
        test("A picture of the recording cannot be pressed",!RecordingBar.Preview(new("00:42",false,"1080p · 30",true,true)).IsHitTestVisible);
    }
    private static void AreaBar(Action<string,bool> test)
    {
        var settings=new Settings();int saved=0;var bar=new RecordingAreaBar(settings,()=>saved++,()=>{},()=>{});
        Button Find(string id)=>Descendants(bar).OfType<Button>().Single(button=>AutomationProperties.GetAutomationId(button)==id);
        void Press(string id)=>Find(id).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        bool sound=settings.CaptureRecordingSystemAudio;Press("RecordingAreaSound");
        test("The bar under the area switches the sound of the recording",settings.CaptureRecordingSystemAudio!=sound&&saved==1);
        Press("RecordingAreaGif");test("GIF is chosen under the area and turns the sound buttons off",MayBiTools.Gif(settings)&&saved==2&&!Find("RecordingAreaSound").IsEnabled&&!Find("RecordingAreaMicrophone").IsEnabled);
        Press("RecordingAreaMp4");test("Back to video keeps the sound choice",!MayBiTools.Gif(settings)&&settings.CaptureRecordingSystemAudio!=sound&&Find("RecordingAreaSound").IsEnabled);
        var size=new Size(500,50);var screen=new Size(1920,1080);
        test("The bar stands below the area, above it at the lower edge and inside a full screen",
            RecordingAreaBar.Place(new(400,200,700,300),size,screen)==new Point(500,517)&&
            RecordingAreaBar.Place(new(400,700,700,370),size,screen)==new Point(500,633)&&
            RecordingAreaBar.Place(new(0,0,1920,1080),size,screen)==new Point(710,1013)&&
            RecordingAreaBar.Place(new(0,200,100,300),size,screen).X==8);
        var options=new CaptureRecordingOptions(false,60,true,true,Codec:"H265",GifRate:15).Ready();
        test("A GIF is recorded in 720 lines without sound",options is {Limit720p:true,Fps:30,SystemAudio:false,Microphone:false,Codec:"H264"}&&new CaptureRecordingOptions(false,60,true,true).Ready() is {Fps:60,SystemAudio:true});
        test("GIF settings can be applied, cancelled, saved, shared, reset and restored",Works(()=>SettingPathTests.Follow(("CaptureFormat","Gif"),("CaptureGifFps",24))));
    }
    private static bool Works(Action action){action();return true;}
    private static System.Collections.Generic.IEnumerable<DependencyObject> Descendants(DependencyObject item)
    {
        foreach(var child in LogicalTreeHelper.GetChildren(item).OfType<DependencyObject>()){yield return child;foreach(var deeper in Descendants(child))yield return deeper;}
    }
    // Frames go in as the recorder gives them, and Windows' own decoder reads the file.
    private static void Gif(Action<string,bool> test)
    {
        string path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"maybi-test-"+Guid.NewGuid().ToString("N")+".gif");const int width=40,height=24,stride=width*4+16;
        var memory=System.Runtime.InteropServices.Marshal.AllocHGlobal(stride*height);
        try
        {
            using(var gif=new GifRecording(path,10))
            {
                for(int frame=0;frame<3;frame++)
                {
                    var pixels=new byte[stride*height];
                    for(int y=0;y<height;y++)for(int x=0;x<width;x++){int at=y*stride+x*4;bool dot=x/8==frame;pixels[at]=(byte)(dot?0:200);pixels[at+2]=(byte)(dot?255:0);pixels[at+3]=255;}
                    System.Runtime.InteropServices.Marshal.Copy(pixels,0,memory,pixels.Length);
                    gif.Add(memory,stride,width,height,TimeSpan.FromMilliseconds(frame*200));
                    gif.Add(memory,stride,width,height,TimeSpan.FromMilliseconds(frame*200+20));
                    System.Threading.Thread.Sleep(30);
                }
                bool whole=System.Threading.Tasks.Task.Run(()=>gif.Finish(TimeSpan.FromMilliseconds(700))).GetAwaiter().GetResult();
                test("A GIF recording keeps the chosen rate",whole&&gif.Written==3);
            }
            using var file=System.IO.File.OpenRead(path);
            var decoder=new System.Windows.Media.Imaging.GifBitmapDecoder(file,System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            int Delay(int frame)=>(ushort)((System.Windows.Media.Imaging.BitmapMetadata)decoder.Frames[frame].Metadata).GetQuery("/grctlext/Delay");
            test("The GIF opens in Windows and lasts as long as the recording",decoder.Frames.Count==3&&decoder.Frames[0].PixelWidth==width&&Delay(0)==20&&Delay(1)==20&&Delay(2)==30);
        }
        finally{System.Runtime.InteropServices.Marshal.FreeHGlobal(memory);System.IO.File.Delete(path);}
    }
}
