using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class PerformanceTests
{
    internal static void Run(Action<string,Action> test)
    {
        void Assert(bool value){if(!value)throw new InvalidOperationException("Performance invariant failed");}
        test("Overlay refresh: media, audio, timers and Windows polling keep separate work",()=>
        {
            var media=RuntimeChange.Media;var audio=RuntimeChange.Audio;var clock=RuntimeChange.Clock;var all=RuntimeChange.All;
            Assert(OverlayUpdatePolicy.Media(media)&&OverlayUpdatePolicy.Timeline(media));
            Assert(!OverlayUpdatePolicy.Clock(media)&&!OverlayUpdatePolicy.Audio(media)&&!OverlayUpdatePolicy.Power(media)&&!OverlayUpdatePolicy.Mixer(media)&&!OverlayUpdatePolicy.Monitor(media));
            Assert(OverlayUpdatePolicy.Audio(audio)&&OverlayUpdatePolicy.Mixer(audio)&&!OverlayUpdatePolicy.Timeline(audio)&&!OverlayUpdatePolicy.Power(audio)&&!OverlayUpdatePolicy.Monitor(audio));
            Assert(OverlayUpdatePolicy.Clock(clock)&&OverlayUpdatePolicy.Timeline(clock)&&OverlayUpdatePolicy.Audio(clock)&&OverlayUpdatePolicy.Power(clock)&&OverlayUpdatePolicy.Mixer(clock)&&OverlayUpdatePolicy.Monitor(clock));
            Assert(OverlayUpdatePolicy.Clock(all)&&OverlayUpdatePolicy.Media(all)&&OverlayUpdatePolicy.Audio(all)&&OverlayUpdatePolicy.Power(all)&&OverlayUpdatePolicy.Timeline(all)&&OverlayUpdatePolicy.Mixer(all)&&OverlayUpdatePolicy.Monitor(all));
            Assert(!OverlayUpdatePolicy.Media(RuntimeChange.Countdown)&&!OverlayUpdatePolicy.Timeline(RuntimeChange.Countdown));
            Assert(OverlayUpdatePolicy.Monitor(clock|RuntimeChange.Countdown|RuntimeChange.System)&&OverlayUpdatePolicy.Timeline(clock|RuntimeChange.Countdown));
        });
        test("MayFinder capsule refresh follows the active producer without repeating shell polling",()=>
        {
            var audio=RuntimeChange.Audio;var media=RuntimeChange.Media;var clock=RuntimeChange.Clock;
            Assert(MayFinderRuntimeRefreshPolicy.Shell(clock)&&MayFinderRuntimeRefreshPolicy.Shell(RuntimeChange.Settings));
            foreach(var change in new[]{audio,media,RuntimeChange.Countdown,RuntimeChange.System,RuntimeChange.Calendar,RuntimeChange.Productivity})Assert(!MayFinderRuntimeRefreshPolicy.Shell(change));
            Assert(MayFinderRuntimeRefreshPolicy.Slot("Volume",audio|media)&&MayFinderRuntimeRefreshPolicy.Slot("Volume",clock)&&!MayFinderRuntimeRefreshPolicy.Slot("Volume",media));
            Assert(MayFinderRuntimeRefreshPolicy.Slot("Media",media)&&!MayFinderRuntimeRefreshPolicy.Slot("Media",clock));
            Assert(MayFinderRuntimeRefreshPolicy.Slot("Timer",RuntimeChange.Countdown)&&MayFinderRuntimeRefreshPolicy.Slot("Focus",clock));
            Assert(MayFinderRuntimeRefreshPolicy.Slot("Clipboard",RuntimeChange.Productivity)&&!MayFinderRuntimeRefreshPolicy.Slot("Clipboard",clock));
            Assert(MayFinderRuntimeRefreshPolicy.Slot("Reminder",RuntimeChange.Calendar)&&MayFinderRuntimeRefreshPolicy.Slot("Reminder",clock));
            foreach(string source in new[]{"Battery","Quiet","Weather"})Assert(MayFinderRuntimeRefreshPolicy.Slot(source,clock));
            Assert(!MayFinderRuntimeRefreshPolicy.Slot("Downloads",clock));
            Assert(!MayFinderRuntimeRefreshPolicy.Slot("QuickActions",RuntimeChange.Clock)&&!MayFinderRuntimeRefreshPolicy.Slot("Network",RuntimeChange.Clock));
            Assert(MayFinderRuntimeRefreshPolicy.Monitoring("Network")&&!MayFinderRuntimeRefreshPolicy.Monitoring("Volume"));
            foreach(string source in MayFinderSlotSettings.Sources)Assert(MayFinderRuntimeRefreshPolicy.Slot(source,RuntimeChange.All)==(source!="Hidden"));
        });
        test("Overlay refresh: unrelated event bursts do not refresh dormant previews",()=>
        {
            foreach(string page in new[]{"timer","media","system","weather","clock"})
            {Assert(!OverlayUpdatePolicy.Peek(RuntimeChange.Productivity,page)&&!OverlayUpdatePolicy.Peek(RuntimeChange.Calendar,page));Assert(OverlayUpdatePolicy.Peek(RuntimeChange.Clock,page)&&OverlayUpdatePolicy.Peek(RuntimeChange.All,page));}
            foreach(string page in new[]{"notes","tasks","clips","files"})Assert(OverlayUpdatePolicy.Peek(RuntimeChange.Productivity,page));
            Assert(OverlayUpdatePolicy.Peek(RuntimeChange.Calendar,"calendar")&&OverlayUpdatePolicy.Peek(RuntimeChange.Audio,"media")&&OverlayUpdatePolicy.Peek(RuntimeChange.Audio,"volume"));
            Assert(!OverlayUpdatePolicy.Peek(RuntimeChange.Audio,"timer")&&!OverlayUpdatePolicy.Peek(RuntimeChange.Audio,"calendar"));
            Assert(OverlayUpdatePolicy.Peek(RuntimeChange.Clock|RuntimeChange.Audio,"timer")&&OverlayUpdatePolicy.Peek(RuntimeChange.Media,"timer"));
        });
        test("Overlay feedback: steady 80 ms ticks do not refresh; expiry and silent audio changes do",()=>
        {
            bool Changed(float volume=0.5f,bool muted=false,string device="Speakers",bool available=true,bool seen=true)=>OverlayUpdatePolicy.FeedbackAudioChanged(available,seen,volume,0.5f,muted,false,device,"Speakers");
            int refreshes=0;
            for(int elapsed=80;elapsed<=2000;elapsed+=80)if(OverlayUpdatePolicy.FeedbackTickNeedsUpdate(elapsed<2000,Changed()))refreshes++;
            Assert(refreshes==1);
            Assert(OverlayUpdatePolicy.FeedbackTickNeedsUpdate(true,Changed(volume:0.501f)));
            Assert(OverlayUpdatePolicy.FeedbackTickNeedsUpdate(true,Changed(muted:true)));
            Assert(OverlayUpdatePolicy.FeedbackTickNeedsUpdate(true,Changed(device:"Headphones")));
            Assert(OverlayUpdatePolicy.FeedbackTickNeedsUpdate(true,Changed(seen:false)));
            Assert(!OverlayUpdatePolicy.FeedbackTickNeedsUpdate(true,Changed(available:false)));
        });
        test("Frame status retains its calculated text until interval data or frame cap changes",()=>
        {
            int cap=Motion.FrameLimit;
            try
            {
                FrameTelemetry.Sample(TimeSpan.FromSeconds(1000));FrameTelemetry.Sample(TimeSpan.FromSeconds(1000.01));FrameTelemetry.Sample(TimeSpan.FromSeconds(1000.02));
                string first=FrameTelemetry.Status;for(int i=0;i<60;i++)Assert(ReferenceEquals(first,FrameTelemetry.Status));
                Motion.FrameLimit=cap==60?120:60;string next=FrameTelemetry.Status;Assert(!ReferenceEquals(first,next) && next.Contains("cap "+Motion.FrameLimit+" FPS"));
                FrameTelemetry.Sample(TimeSpan.FromSeconds(1000.037));Assert(!ReferenceEquals(next,FrameTelemetry.Status));
            }
            finally{Motion.FrameLimit=cap;}
        });
        test("Audio consumers share one monotonic 30 Hz lease",()=>
        {
            var gate=new MediaSampleGate();long interval=(long)Math.Ceiling(Stopwatch.Frequency/30d);
            Assert(gate.Accept("spotify",0));for(int i=0;i<12;i++)Assert(!gate.Accept("spotify",interval-1));Assert(gate.Sequence==1);Assert(gate.Accept("spotify",interval));Assert(!gate.Accept("spotify",interval));Assert(gate.Sequence==2);
        });
        test("Media source changes bypass the old source lease",()=>
        {var gate=new MediaSampleGate();gate.Accept("spotify",100);Assert(gate.Accept("browser",100) && gate.Sequence==2);gate.Reset();Assert(gate.Accept("browser",100));});
        test("Audio cadence stays at 30 Hz through render timestamp jitter",()=>
        {
            var gate=new MediaSampleGate();int count=0;for(int frame=0;frame<600;frame++){long stamp=(long)(frame*Stopwatch.Frequency/60d)+(frame%2==0?-1000:1000);if(gate.Accept("spotify",stamp))count++;Assert(!gate.Accept("spotify",stamp));}Assert(count is >=299 and <=301);
        });
        test("Theme and behavior changes preserve content and geometry signatures",()=>
        {var settings=new Settings();var before=OverlaySettingsState.Capture(settings);settings.Background="#182028";settings.BoldMediaTitle=false;settings.VolumeStep=8;settings.AnimationMs=240;Assert(before==OverlaySettingsState.Capture(settings));});
        test("Closed dimensions do not require rebuilding panel controls",()=>
        {var settings=new Settings();var before=OverlaySettingsState.Capture(settings);settings.Width=310;settings.Radius=14;var next=OverlaySettingsState.Capture(settings);Assert(before.Content==next.Content && before.Reflow==next.Reflow && before.Geometry!=next.Geometry);});
        test("Panel dimensions reflow controls without changing content identity",()=>
        {var settings=new Settings();var before=OverlaySettingsState.Capture(settings);settings.PanelWidth=520;settings.PanelScale=1.1;var next=OverlaySettingsState.Capture(settings);Assert(before.Content==next.Content && before.Reflow!=next.Reflow);});
        test("Widget and tool changes invalidate only the content signature",()=>
        {var settings=new Settings();var before=OverlaySettingsState.Capture(settings);settings.Tools[0].Enabled=false;var next=OverlaySettingsState.Capture(settings);Assert(before.Content!=next.Content && before.Reflow==next.Reflow && before.Geometry==next.Geometry);});
        test("Surface dimension updates publish one final contour",()=>
        {
            var surface=new IslandSurface();surface.Refresh();int calls=0;surface.ContourChanged+=()=>calls++;
            surface.BeginUpdate();surface.SurfaceWidth=420;surface.SurfaceHeight=180;Assert(calls==0);surface.EndUpdate();Assert(calls==1);var contour=surface.Contour;surface.Refresh();Assert(calls==1 && ReferenceEquals(contour,surface.Contour));
        });
        test("Settled surface destinations allocate no new channels or render callbacks",()=>
        {
            using var motion=new SurfaceMotion();var slide=new TranslateTransform(0,15);
            for(int i=0;i<32;i++)motion.Go(slide,TranslateTransform.YProperty,15,420);
            long before=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<1000;i++)motion.Go(slide,TranslateTransform.YProperty,15,420);
            Assert(!motion.Active && slide.Y==15 && GC.GetAllocatedBytesForCurrentThread()-before<1024);
        });
        test("Shared spring decay preserves the original trajectory through rapid reversals",()=>
        {
            double value=0,velocity=0,reference=0,referenceVelocity=0;
            for(int i=0;i<500;i++)
            {
                double destination=i<12||i>=24?100:0,omega=7/.42,dt=1d/(i%2==0?144:120);
                double delta=reference-destination,temp=(referenceVelocity+omega*delta)*dt,decay=Math.Exp(-omega*dt);
                reference=destination+(delta+temp)*decay;referenceVelocity=(referenceVelocity-omega*temp)*decay;
                if(Math.Abs(reference-destination)<.05 && Math.Abs(referenceVelocity)<.5){reference=destination;referenceVelocity=0;}
                SurfaceMotion.Step(ref value,ref velocity,destination,omega,dt,decay);
                Assert(value==reference && velocity==referenceVelocity);
            }
            Assert(value==100 && velocity==0);
        });
        test("Frame pacing respects high refresh, rejects duplicate ticks and recovers from clock restart",()=>
        {
            var pacer=new FramePacer();int accepted=0;
            for(int frame=0;frame<720;frame++)
            {
                var stamp=TimeSpan.FromSeconds(10+frame/240d);
                if(pacer.Accept(stamp,144))accepted++;
                Assert(!pacer.Accept(stamp,144));
            }
            Assert(accepted is >=431 and <=433);
            var restart=TimeSpan.FromSeconds(1);Assert(pacer.Accept(restart,144)&&!pacer.Accept(restart,60));
            Assert(pacer.Accept(restart+TimeSpan.FromSeconds(1d/240),60));
            pacer.Reset();Assert(pacer.Accept(TimeSpan.Zero,180));
        });
        test("Repeated brushes and icon geometry share frozen resources",()=>
        {
            Assert(ReferenceEquals(UI.Brush("#101114"),UI.Brush("#101114")) && UI.Brush("#101114").IsFrozen);
            var first=(System.Windows.Shapes.Path)((Canvas)((Viewbox)Icons.Create("nav-media")).Child).Children[0];var second=(System.Windows.Shapes.Path)((Canvas)((Viewbox)Icons.Create("nav-media")).Child).Children[0];Assert(ReferenceEquals(first.Data,second.Data) && first.Data.IsFrozen);
        });
        test("Thumbnail memory and entry count remain bounded",()=>
        {
            var cache=new ThumbnailCache(1024);var pixels=new byte[8*8*4];var bitmap=BitmapSource.Create(8,8,96,96,PixelFormats.Bgra32,null,pixels,32);bitmap.Freeze();
            for(int i=0;i<100;i++)cache.Add(i.ToString(),bitmap);Assert(cache.Count==4 && cache.Bytes==1024 && cache.Get("0")==null && cache.Get("99")!=null);cache.Clear();Assert(cache.Count==0 && cache.Bytes==0);
        });
        test("Thumbnail LRU keeps recent entries and expires only unused cache references",()=>
        {
            long now=0;var cache=new ThumbnailCache(512,()=>now);var pixels=new byte[256];var bitmap=BitmapSource.Create(8,8,96,96,PixelFormats.Bgra32,null,pixels,32);bitmap.Freeze();
            cache.Add("clip",bitmap);cache.Add("shelf",bitmap);now=10;Assert(ReferenceEquals(cache.Get("clip"),bitmap));cache.Add("new",bitmap);
            Assert(cache.Get("shelf")==null && cache.Get("clip")!=null);now=30005;cache.TrimIdle();Assert(cache.Count==2);
            now=30010;cache.TrimIdle();Assert(cache.Count==0 && cache.Bytes==0 && bitmap.PixelWidth==8);
        });
        test("Portrait and landscape previews bound the long edge without modifying originals",()=>
        {
            foreach(var size in new[]{(16,2048),(2048,16),(128,128)})
            {
                var source=BitmapSource.Create(size.Item1,size.Item2,96,96,PixelFormats.Bgra32,null,new byte[size.Item1*size.Item2*4],size.Item1*4);
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(source));using var stream=new System.IO.MemoryStream();encoder.Save(stream);byte[] original=stream.ToArray();
                stream.Position=0;var preview=DisplayThumbnail.Decode(stream,64);Assert(preview.IsFrozen && preview.PixelWidth<=64 && preview.PixelHeight<=64 && Math.Max(preview.PixelWidth,preview.PixelHeight)==64);
                Assert(System.Linq.Enumerable.SequenceEqual(original,stream.ToArray()));stream.Position=0;var full=new PngBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames[0];Assert(full.PixelWidth==size.Item1 && full.PixelHeight==size.Item2);
            }
        });
        test("Retained display bitmaps contain the same pixels without the encoded source stream",()=>
        {
            // Synthetic PNG exercises the same OnLoad/StreamSource path used by
            // covers, notification logos, phone snapshots and screen snapshots.
            var input=new byte[7*5*4];for(int i=0;i<input.Length;i++)input[i]=(byte)(i*19+37);
            var original=BitmapSource.Create(7,5,120,144,PixelFormats.Bgra32,null,input,7*4);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(original));
            BitmapSource detached;byte[] expected;int stride;double dpiX,dpiY;
            using(var stream=new System.IO.MemoryStream())
            {
                encoder.Save(stream);stream.Position=0;var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=stream;image.EndInit();
                stride=(image.PixelWidth*image.Format.BitsPerPixel+7)/8;expected=new byte[stride*image.PixelHeight];image.CopyPixels(expected,stride,0);dpiX=image.DpiX;dpiY=image.DpiY;
                detached=DisplayThumbnail.Detach(image);Assert(detached.Format==image.Format && detached.PixelWidth==image.PixelWidth && detached.PixelHeight==image.PixelHeight);
            }
            Assert(detached is not BitmapImage && detached.IsFrozen && detached.DpiX==dpiX && detached.DpiY==dpiY);
            var actual=new byte[expected.Length];detached.CopyPixels(actual,stride,0);Assert(System.Linq.Enumerable.SequenceEqual(expected,actual));
        });
        test("Single-clock mascot pose matches the original four sine channels",()=>
        {
            var ease=new System.Windows.Media.Animation.SineEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseInOut};
            double Wave(double seconds,double period){double phase=seconds%(period*2)/period;return ease.Ease(phase>1?2-phase:phase);}
            foreach(bool music in new[]{false,true})for(int i=0;i<500;i++)
            {
                double t=i*.137,scale=1+.035*Wave(t,music?.7:2.4),angle=(music?-5:-3)*Wave(t,music?1.1:3.4),y=-3.5*Wave(t,music?.65:2.1);
                var original=new TransformGroup{Children={new ScaleTransform(scale,scale,50,50),new RotateTransform(angle,50,50),new TranslateTransform(0,y)}};
                var pose=AssistantIdleMotion.Pose(t,music);foreach(var point in new[]{new Point(0,0),new Point(50,50),new Point(83,83)})Assert((pose.Transform(point)-original.Transform(point)).Length<1e-9);
            }
        });
        test("CPU overview queries GPU counters without sensor or process metadata",()=>
        {
            var queries=new List<string>();var reader=new HardwareMonitor.Reader((scope,query)=>{queries.Add(scope+"|"+query);return new();},()=>0);reader.Read(0,HardwareReadDetail.Usage);
            Assert(queries.Count==1 && queries[0].Contains("GPUPerformanceCounters_GPUEngine"));
        });
        test("Absent sensor providers back off and explicit reopen retries immediately",()=>
        {
            int reads=0;long now=0;var reader=new HardwareMonitor.Reader((scope,query)=>{if(query.Contains("FROM Sensor"))reads++;return new();},()=>now);
            reader.Read(0);Assert(reads==2);now=1000;reader.Read(0);Assert(reads==2);now=5000;reader.Read(0);Assert(reads==4);reader.RequestRetry();reader.Read(1);Assert(reads==6);
        });
    }
}
