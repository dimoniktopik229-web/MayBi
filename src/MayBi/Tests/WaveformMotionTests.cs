using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Media;
namespace MayBi;
internal static class WaveformMotionTests
{
    internal static void Run(Action<string,bool> test)
    {
        MediaSourceIdentityTests.Run(test);
        float[] Signal(double amplitude,double frequency,bool anti=false,bool silence=false)
        {
            var fft=new SpectrumTransform(48000,2);Span<float> frame=stackalloc float[2];
            for(int i=0;i<16000;i++){float v=silence?0:(float)(amplitude*Math.Sin(2*Math.PI*frequency*i/48000));frame[0]=v;frame[1]=anti?-v:v;fft.AddFrame(frame);}
            return fft.Bands;
        }
        var inPhase=Signal(.3,1000);var antiPhase=Signal(.3,1000,true);
        test("Stereo antiphase preserves frequency power",inPhase.Max()>.3 && inPhase.Zip(antiPhase).All(pair=>Math.Abs(pair.First-pair.Second)<.00001));
        var mono=new SpectrumTransform(48000);for(int i=0;i<16000;i++)mono.Add((float)(.3*Math.Sin(2*Math.PI*1000*i/48000)));
        test("Channel power averaging preserves mono and dual channel loudness",mono.Bands.Zip(inPhase).All(pair=>Math.Abs(pair.First-pair.Second)<.00001));
        test("Spectrum amplitude follows measured signal",Signal(.3,1000).Max()>Signal(.03,1000).Max()+.2);
        test("Spectrum silence remains zero",Signal(0,1000,false,true).All(v=>v==0));
        var bass=Signal(.3,120);var treble=Signal(.3,6000);
        test("Spectrum distinguishes low and high frequencies",Array.IndexOf(bass,bass.Max())+10<Array.IndexOf(treble,treble.Max()));
        SilentChannelTransforms(test);
        PublishedSpectrum(test);
        var retry=new System.Collections.Generic.Dictionary<string,(int Failures,long Retry)>{{"A",(1,1000)},{"B",(2,2000)},{"C",(1,1000)},{"D",(1,1000)}};
        test("Spectrum discovery skips waiting endpoints but accepts new or due outputs immediately",
            !OutputSpectrum.HasDueOutput(new[]{"A","B"},retry,999) && OutputSpectrum.HasDueOutput(new[]{"A","B"},retry,1000) &&
            OutputSpectrum.HasDueOutput(new[]{"A","New"},retry,1) && !OutputSpectrum.HasDueOutput(new[]{"A","B","C","D","Fifth"},retry,1) &&
            !OutputSpectrum.HasDueOutput(Array.Empty<string>(),retry,1000));
        Warmup(test);
        var gate=new MediaSampleGate(60);int reads=0;bool testShared=true;
        for(int frame=0;frame<1440;frame++)
        {
            long stamp=(long)(frame*Stopwatch.Frequency/144d);
            if(gate.Accept("synthetic",stamp))reads++;
            testShared&=!gate.Accept("synthetic",stamp);
        }
        test("Spectrum reads share one bounded 60 Hz lease across consumers",reads is >=599 and <=601 && testShared);
        RenderInvalidation(test);
        var wave=new ActivityVisual();
        for(int i=0;i<100;i++)wave.Sample(i%13<4?.85:.015,1/60d,0,false,false,true,i/60d,i%2==0);
        var levels=Enumerable.Range(0,25).Select(wave.WaveLevel).ToArray();
        test("Waveform levels stay bounded with varied audio",levels.All(v=>double.IsFinite(v) && v>=0 && v<=1));
        test("Waveform bars have independent asymmetric responses",Enumerable.Range(0,12).Count(i=>Math.Abs(levels[i]-levels[24-i])>.025)>=6);
        wave.Sample(0,.016,0,false,false,false,2,true,true);
        test("Waveform pause and reduced motion clear every bar",Enumerable.Range(0,25).All(i=>wave.WaveLevel(i)==0) && wave.Envelope==0);
        for(int i=0;i<60;i++)wave.Sample(0,1/60d,0,false,false,true,i/60d,i%2==0,false);
        test("Waveform silence stays quiet without decorative fallback",Enumerable.Range(0,25).All(i=>wave.WaveLevel(i)==0));
        var slow=new ActivityVisual();var fast=new ActivityVisual();
        for(int i=0;i<90;i++)slow.Sample(.5,1/30d,0,false,false,true,i/30d,true);
        for(int i=0;i<360;i++)fast.Sample(.5,1/120d,0,false,false,true,i/120d,i%4==0);
        test("Waveform response converges consistently across render rates",Enumerable.Range(0,25).All(i=>Math.Abs(slow.WaveLevel(i)-fast.WaveLevel(i))<.015));
        var release=new ActivityVisual();
        for(int i=0;i<90;i++)release.Sample(.9,1/30d,0,false,false,true,i/30d);
        double before=release.WaveLevel(0);release.Sample(0,1/60d,0,false,false,true,3);
        bool smooth=release.WaveLevel(0)>0 && release.WaveLevel(0)<before;
        for(int i=0;i<240;i++)release.Sample(0,1/60d,0,false,false,true,3+i/60d,i%2==0);
        test("Waveform releases smoothly and settles after audio stops",smooth && Enumerable.Range(0,25).All(i=>release.WaveLevel(i)<.001));
        var mastered=new ActivityVisual();double low=1,high=0;
        for(int i=0;i<600;i++)
        {mastered.Sample(.455+.028*Math.Sin(i*.19),1/60d,0,false,false,true,i/60d,i%2==0);if(i>300){low=Math.Min(low,mastered.Envelope);high=Math.Max(high,mastered.Envelope);}}
        test("Narrow mastered-music peaks retain visible measured dynamics",high-low>.16);
        mastered.Sample(double.NaN,.016,0,false,false,true,11);
        test("Invalid audio samples never produce invalid bar geometry",double.IsFinite(mastered.Envelope) && Enumerable.Range(0,25).All(i=>double.IsFinite(mastered.WaveLevel(i))));
        var quietReal=new ActivityVisual();var quietFallback=new ActivityVisual();
        for(int i=0;i<360;i++){quietReal.Sample(.02,1/60d,0,false,false,true,i/60d,true,false);quietFallback.Sample(.02,1/60d,0,false,false,true,i/60d,true,true);}
        test("Quiet audible levels remain measured even with decorative fallback enabled",Math.Abs(quietReal.Envelope-quietFallback.Envelope)<.0001);
        var compact=new ActivityVisual{Slender=true,WaveOnly=true};var bands=new float[25];bands[3]=.5f;bands[12]=.76f;bands[19]=1;
        for(int i=0;i<12;i++)compact.Sample(.3,1/60d,0,false,false,true,i/60d,true,false,bands,1.35);
        double quiet=compact.WaveBarHeight(3,22),mid=compact.WaveBarHeight(12,22),loud=compact.WaveBarHeight(19,22);
        test("Closed waveform keeps quiet mid and loud measured dB bands distinct",quiet>10 && mid>quiet+4 && loud>mid+4 && loud<=22);
        test("Closed waveform uses the approved quiet baseline and signal opacity",compact.WaveBarHeight(0,22)==.5 && compact.WaveBarOpacity(0)==.1 && compact.WaveBarOpacity(19)>.99);
        compact.Sample(0,.1,0,false,false,false,1);
        test("Closed waveform pause returns to its baseline without exceeding minimum dock height",Enumerable.Range(0,25).All(i=>compact.WaveBarHeight(i,22)==.5));
        for(int i=0;i<120;i++)compact.Sample(0,1/60d,0,false,false,true,i/60d,true,true);
        test("Closed waveform never invents beats during silent playback",Enumerable.Range(0,25).All(i=>compact.WaveLevel(i)==0));
        var contrast=new ActivityVisual{Slender=true,WaveOnly=true};var contrastBands=new float[25];contrastBands[3]=.35f;contrastBands[12]=.6f;contrastBands[19]=.8f;
        for(int i=0;i<60;i++)contrast.Sample(.4,1/60d,0,false,false,true,i/60d,true,false,contrastBands,3);
        test("Maximum sensitivity preserves quiet mid and loud band contrast",contrast.WaveBarHeight(3,22)>9 && contrast.WaveBarHeight(12,22)>contrast.WaveBarHeight(3,22)+5 && contrast.WaveBarHeight(19,22)>contrast.WaveBarHeight(12,22)+4);
        var normalMusic=new ActivityVisual{Slender=true,WaveOnly=true};var normalBands=new float[25];normalBands[4]=.28f;normalBands[13]=.5f;
        for(int frame=0;frame<600;frame++)normalMusic.Sample(.11,1/60d,0,false,false,true,frame/60d,true,false,normalBands,1.35);
        test("Measured normal playback remains legible after ten seconds without opening the island",normalMusic.WaveBarHeight(4,22)>7 && normalMusic.WaveBarHeight(13,22)>11 && normalMusic.WaveBarOpacity(4)>.65 && normalMusic.WaveLevel(0)==0);
        normalMusic.Sample(.11,1/60d,0,false,false,false,10,true,false,normalBands,1.35);
        test("Hidden or reduced-motion waveform clears measured bars immediately",Enumerable.Range(0,25).All(i=>normalMusic.WaveLevel(i)==0));
        Array.Clear(normalBands);for(int frame=0;frame<60;frame++)normalMusic.Sample(0,1/60d,0,false,false,true,11+frame/60d,true,false,normalBands,1.35);
        test("A silent replacement source cannot retain the preceding song's bars",Enumerable.Range(0,25).All(i=>normalMusic.WaveLevel(i)==0));
        var burstPeaks=new double[2];
        for(int signal=0;signal<2;signal++)
        {
            // The same measured signal at two levels. A brief .3 bass impulse loses
            // energy across the 85 ms FFT window; it should retain contrast rather
            // than be normalized to an arbitrarily large visual peak.
            double signalGain=signal==0?1:1.5;
            var burstTransform=new SpectrumTransform(48000);var burstWave=new ActivityVisual{Slender=true,WaveOnly=true};
            double burstMinimum=22,burstMaximum=0;bool varied=false;long transformsAtTwoSeconds=0;int peakGroups=0;
            var frequencyPeaks=new double[3];
            for(int frame=0;frame<240;frame++)
            {
                for(int sample=0;sample<800;sample++)
                {
                    double t=(frame*800+sample)/48000d;
                    double bassPulse=Math.Exp(-(t%.5)*18);
                    double voice=Math.Pow(Math.Max(0,Math.Sin(t*8)),2);
                    double hiHat=Math.Pow(Math.Max(0,Math.Sin(t*17)),10);
                    float value=t<3?(float)(signalGain*(.3*bassPulse*Math.Sin(2*Math.PI*120*t)+.11*voice*Math.Sin(2*Math.PI*1100*t)+.06*hiHat*Math.Sin(2*Math.PI*6500*t))):0;
                    burstTransform.Add(value);
                }
                burstWave.Sample(.4,1/60d,0,false,false,true,frame/60d,true,false,burstTransform.Bands,3);
                if(frame==119)transformsAtTwoSeconds=burstTransform.Sequence;
                if(frame is >30 and <180)
                {
                    double height=Enumerable.Range(0,9).Max(i=>burstWave.WaveBarHeight(i,22));
                    burstMinimum=Math.Min(burstMinimum,height);burstMaximum=Math.Max(burstMaximum,height);
                    varied|=Enumerable.Range(0,25).Count(i=>burstWave.WaveBarHeight(i,22)>5) is >=2 and <=16;
                    int peak=Array.IndexOf(burstTransform.Bands,burstTransform.Bands.Max());
                    if(burstTransform.Bands[peak]>.2)peakGroups|=1<<(peak<9?0:peak<18?1:2);
                    for(int group=0;group<3;group++)
                        frequencyPeaks[group]=Math.Max(frequencyPeaks[group],Enumerable.Range(group*9,group==2?7:9).Max(i=>burstWave.WaveBarHeight(i,22)));
                }
            }
            burstPeaks[signal]=burstMaximum;
            double settled=Enumerable.Range(0,25).Max(burstWave.WaveLevel);
            string metrics=FormattableString.Invariant($" (gain={signalGain:0.0}, min={burstMinimum:0.000}, max={burstMaximum:0.000}, bass={frequencyPeaks[0]:0.000}, mid={frequencyPeaks[1]:0.000}, treble={frequencyPeaks[2]:0.000}, groups={peakGroups}, varied={varied})");
            test("Synthetic audio FFT stays bounded at 60 transforms per second"+FormattableString.Invariant($" (gain={signalGain:0.0}, actual={burstTransform.Sequence-transformsAtTwoSeconds}/2s)"),burstTransform.Sequence-transformsAtTwoSeconds==120);
            test("Real FFT bass speech and treble bursts remain visibly distinct"+metrics,varied && peakGroups==7 && frequencyPeaks.All(height=>height>5) && burstMaximum-burstMinimum>7 && (signal==0 || burstMaximum>14));
            test("Real FFT and the compact renderer settle after synthetic audio ends"+FormattableString.Invariant($" (gain={signalGain:0.0}, remaining={settled:0.000000})"),burstTransform.Bands.All(v=>v==0) && settled<.015);
        }
        double expectedGain=21.5*20*Math.Log10(1.5)/SpectrumTransform.RangeDb;
        test("Louder synthetic audio preserves its measured dB height difference"+FormattableString.Invariant($" (quiet={burstPeaks[0]:0.000}, loud={burstPeaks[1]:0.000})"),Math.Abs(burstPeaks[1]-burstPeaks[0]-expectedGain)<.15 && burstPeaks[1]<21);
    }
    private static void SilentChannelTransforms(Action<string,bool> test)
    {
        const int rate=48000,channels=8,frames=48000;
        var signal=new float[frames*channels];
        for(int i=0;i<frames;i++)
        {
            signal[i*channels]=(float)(.3*Math.Sin(2*Math.PI*310*i/rate));
            signal[i*channels+1]=(float)(.15*Math.Sin(2*Math.PI*1200*i/rate));
        }
        (SpectrumTransform Transform,double Ms) Process(bool reference)
        {
            var transform=new SpectrumTransform(rate,channels,reference);var sw=Stopwatch.StartNew();
            for(int i=0;i<frames;i++)transform.AddFrame(signal.AsSpan(i*channels,channels));
            return (transform,sw.Elapsed.TotalMilliseconds);
        }
        // Warm the identical arithmetic before comparing work counts and recording timing.
        Process(false);
        var before=Process(true);var after=Process(false);
        test(FormattableString.Invariant($"Eight-channel stereo uses {after.Transform.TransformPasses} FFTs instead of {before.Transform.TransformPasses} (synthetic elapsed {before.Ms:F1} → {after.Ms:F1} ms)"),
             after.Transform.Sequence==before.Transform.Sequence && after.Transform.TransformPasses*4==before.Transform.TransformPasses && after.Transform.Bands.SequenceEqual(before.Transform.Bands));
        // Exercise empty, reactivated and disappearing channels; every published
        // spectrum must match the reference even when the ring wraps.
        var sparse=new SpectrumTransform(rate,channels);var full=new SpectrumTransform(rate,channels,true);
        Span<float> frame=stackalloc float[channels];bool equivalent=true;
        for(int i=0;i<24000;i++)
        {
            frame.Clear();if(i>=4800 && i<12000)frame[(i/2400)%channels]=(float)(.2*Math.Sin(i*.1));
            long last=sparse.Sequence;sparse.AddFrame(frame);full.AddFrame(frame);
            if(sparse.Sequence!=last)equivalent&=sparse.Sequence==full.Sequence&&sparse.Bands.SequenceEqual(full.Bands);
        }
        test("Sparse FFT is bit-identical when channels wake, change and become silent",equivalent&&sparse.Bands.All(v=>v==0)&&sparse.TransformPasses<full.TransformPasses);
    }
    private static void PublishedSpectrum(Action<string,bool> test)
    {
        var transform=new SpectrumTransform(48000);var published=new OutputSpectrum.PublishedBands();
        var target=new float[25];bool unavailable=!published.Merge(target,100);
        for(int i=0;i<8000;i++)transform.Add((float)(.3*Math.Sin(i*.1)));
        published.Publish(transform,200);var expected=(float[])transform.Bands.Clone();
        bool fresh=published.Merge(target,200)&&target.SequenceEqual(expected);
        for(int i=0;i<10000;i++)transform.Add(0);
        Array.Clear(target);bool retained=published.Merge(target,250)&&target.SequenceEqual(expected);
        published.Publish(transform,300);Array.Clear(target);
        bool updated=published.Merge(target,300)&&target.SequenceEqual(transform.Bands)&&published.Sequence==transform.Sequence;
        published.Publish(transform,450);bool expiry=published.Merge(target,650)&&!published.Merge(target,651);
        test("Published spectrum keeps the last complete sample independent of capture work, with unchanged freshness expiry",unavailable&&fresh&&retained&&updated&&expiry);
    }
    private static void RenderInvalidation(Action<string,bool> test)
    {
        var dpi=new DpiScale(1,1);var highDpi=new DpiScale(2,2);
        static void Draw(ActivityVisual wave,double w,double h,DpiScale scale)
        {
            var drawing=new DrawingGroup();using var dc=drawing.Open();wave.DrawFrame(dc,w,h,scale);
        }
        var compact=new ActivityVisual();var bands=new float[25];bands[3]=1;
        Draw(compact,18,18,dpi);
        compact.Sample(.8,.5,0,false,false,true,0,true,false,bands);
        test("Compact waveform computes hidden bands without redrawing an unchanged visible drawing",compact.Envelope>0 && compact.WaveLevel(3)>.99 && !compact.NeedsRender(18,18,dpi));
        var resizable=new ActivityVisual{WaveOnly=true};Draw(resizable,18,18,dpi);
        resizable.Sample(0,.5,0,false,false,true,0,true,false,bands);
        bool narrowUnchanged=!resizable.NeedsRender(18,18,dpi);
        Draw(resizable,112,22,dpi);bands[3]=0;
        resizable.Sample(0,.1,0,false,false,true,1,true,false,bands);
        test("Expanding the waveform makes previously hidden, continuously integrated bands visible",narrowUnchanged && resizable.NeedsRender(112,22,dpi));

        Array.Clear(bands);bands[0]=.05f;bool accumulated=false;
        compact.Sample(0,.001,0,false,false,true,1,true,false,bands);
        bool skipped=!compact.NeedsRender(18,18,dpi);
        for(int i=0;i<40 && !accumulated;i++)
        {compact.Sample(0,.001,0,false,false,true,1,true,false,bands);accumulated=compact.NeedsRender(18,18,dpi);}
        Draw(compact,18,18,dpi);
        test("Small waveform changes accumulate against the last drawing, then reset on redraw",skipped && accumulated && !compact.NeedsRender(18,18,dpi));

        var normal=new ActivityVisual();var retina=new ActivityVisual();
        Draw(normal,18,18,dpi);Draw(retina,18,18,highDpi);bands[0]=.03f;
        normal.Sample(0,.022,0,false,false,true,0,true,false,bands);retina.Sample(0,.022,0,false,false,true,0,true,false,bands);
        test("Waveform redraw threshold follows displacement in physical pixels at each DPI",normal.WaveLevel(0)==retina.WaveLevel(0) && !normal.NeedsRender(18,18,dpi) && retina.NeedsRender(18,18,highDpi));
        test("Waveform redraws when size or DPI changes independently of the sample",normal.NeedsRender(19,18,dpi) && normal.NeedsRender(18,18,highDpi));

        var translucent=new ActivityVisual{Slender=true,WaveOnly=true};
        Draw(translucent,112,22,dpi);bands[0]=.025f;
        translucent.Sample(0,.0022,0,false,false,true,0,true,false,bands);
        test("Subpixel slender waveform redraws when intensity crosses the opacity tolerance",(translucent.WaveBarHeight(0,22)-.5)/2<.25 && translucent.NeedsRender(112,22,dpi));

        var tiny=new ActivityVisual();Draw(tiny,18,18,dpi);bands[0]=.002f;
        tiny.Sample(0,.022,0,false,false,true,0,true,false,bands);Draw(tiny,18,18,dpi);
        tiny.Sample(0,.022,0,false,false,false,1,true,false,bands);
        test("Paused waveform restores the exact baseline even after a subpixel drawing",tiny.WaveLevel(0)==0 && tiny.NeedsRender(18,18,dpi));

        var timer=new ActivityVisual();timer.Sample(0,.022,.2,true,false,true,0);Draw(timer,18,18,dpi);
        timer.Sample(.8,.022,.201,true,false,true,0,true,false,bands);
        bool ignoredAudio=!timer.NeedsRender(18,18,dpi);
        timer.Sample(.8,.022,.206,true,false,true,0,true,false,bands);
        bool arcMoved=timer.NeedsRender(18,18,dpi);Draw(timer,18,18,dpi);
        timer.Sample(0,.022,.206,true,true,true,0);
        bool changedFocus=timer.NeedsRender(18,18,dpi);Draw(timer,18,18,dpi);
        timer.Sample(0,.022,.206,false,true,true,0);
        test("Countdown ignores audio-only changes, accumulates arc movement, and redraws state changes",ignoredAudio && arcMoved && changedFocus && timer.NeedsRender(18,18,dpi));
    }
    private static void Warmup(Action<string,bool> test)
    {
        var legacy=new ActivityVisual{Slender=true,WaveOnly=true};var corrected=new ActivityVisual{Slender=true,WaveOnly=true};
        double legacyPending=0,pending=0,settled=0;bool ready=false;var fft=new SpectrumTransform(48000);var bands=new float[25];
        for(int frame=0;frame<120;frame++)
        {
            for(int sample=0;sample<800;sample++)
            {double time=(frame*800+sample)/48000d;fft.Add((float)(.03*Math.Sin(2*Math.PI*120*time)+.009*Math.Sin(2*Math.PI*1000*time)));}
            ready=fft.Sequence>0;if(ready)Array.Copy(fft.Bands,bands,25);
            legacy.Sample(.3,1/60d,0,false,false,true,frame/60d,true,false,ready?bands:null,3);
            corrected.Sample(.3,1/60d,0,false,false,true,frame/60d,true,false,SpectrumPresentation.Resolve(ready,true,bands),3);
            double maximum=Enumerable.Range(0,25).Max(i=>corrected.WaveBarHeight(i,22));
            if(!ready){pending=Math.Max(pending,maximum);legacyPending=Math.Max(legacyPending,Enumerable.Range(0,25).Max(i=>legacy.WaveBarHeight(i,22)));}
            if(frame>=90)settled=Math.Max(settled,maximum);
        }
        test("FFT warmup never substitutes a clipped peak envelope for pending frequency bands"+FormattableString.Invariant($" (old={legacyPending:0.000}px, pending={pending:0.000}px, ready={settled:0.000}px)"),ready && legacyPending>21 && pending==.5 && settled is >11 and <14);
        corrected.Sample(0,.1,0,false,false,false,3,true,false,bands,3);
        var restart=new SpectrumTransform(48000);Array.Fill(bands,1);
        var pendingRestart=SpectrumPresentation.Resolve(false,true,bands);
        corrected.Sample(.3,1/60d,0,false,false,true,4,true,false,pendingRestart,3);
        test("Hidden capture expiry and fresh loopback startup cannot resurrect the old source's bars",restart.Sequence==0 && pendingRestart!=null && pendingRestart.All(band=>band==0) && Enumerable.Range(0,25).All(i=>corrected.WaveBarHeight(i,22)==.5));
        Array.Fill(bands,.8f);var sourceSwitch=SpectrumPresentation.Resolve(false,true,bands);
        test("Source changes clear stale FFT bands while a replacement stream warms up",sourceSwitch!=null && sourceSwitch.All(band=>band==0));
        test("Only unavailable capture selects the measured-envelope fallback",SpectrumPresentation.Resolve(false,false,bands)==null && ReferenceEquals(SpectrumPresentation.Resolve(true,true,fft.Bands),fft.Bands));
    }
}
