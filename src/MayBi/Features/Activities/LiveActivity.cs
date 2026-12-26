using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// Shared measured frequency bands, with an output-envelope fallback.
internal sealed class ActivityVisual : FrameworkElement
{
    // These coefficients describe the same staggered bars for every frame.
    private static readonly (int Delay,double Decay,double Gain,double TransientGain)[] BarCoefficients=Enumerable.Range(0,25).Select(i=>
    {
        int delay=(i*5+i/7)%9;
        return (delay,Math.Exp(-delay*.12),.62+.38*((i*11+3)%17)/16d,.45+.55*(i%3)/2d);
    }).ToArray();
    // Only these bands contribute to the drawing at each supported width.
    private static readonly int[][] VisibleBands=Enumerable.Range(5,21).Select(count=>
        Enumerable.Range(0,count).Select(i=>(int)Math.Round(i*24d/(count-1))).ToArray()).ToArray();
    private const double EdgeTolerancePixels=.25,OpacityTolerance=.5/255;
    private readonly double[] history=new double[25];
    private readonly double[] levels=new double[25];
    private readonly double[] renderedLevels=new double[25];
    internal double WaveLevel(int index)=>levels[index];
    private double envelope,progress,pulse=1,levelFloor,levelCeiling=.15;
    private bool countdown,focus;
    private bool hasRendered,renderPending,renderedCountdown,renderedFocus;
    private double renderedWidth,renderedHeight,renderedAngle,renderedPulse;
    private DpiScale renderedDpi;
    private static readonly Brush focusColor=UI.Brush("#30D158"),timerColor=UI.Brush("#FF9F0A");
    private static readonly Pen trackPen=new(UI.Brush("#353537"),1.8),focusPen=new(focusColor,1.8){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},timerPen=new(timerColor,1.8){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
    internal bool WaveOnly {get;init;}
    internal bool Slender {get;init;}
    internal double Envelope=>envelope;
    internal double WaveBarHeight(int index,double height)
    {
        double baseline=Math.Min(height,Slender?.5:1.8);
        return baseline+Math.Max(0,height-(Slender?baseline:2))*levels[index];
    }
    private double BarOpacity(double level)=>Slender?.1+.9*Math.Min(1,level*2):1;
    internal double WaveBarOpacity(int index)=>BarOpacity(levels[index]);
    internal ActivityVisual(){Width=18;Height=18;VerticalAlignment=VerticalAlignment.Center;IsHitTestVisible=false;}
    internal void Sample(double peak,double dt,double fraction,bool session,bool focused,bool animate,double seconds,bool advanceHistory=true,bool decorative=false,System.Collections.Generic.IReadOnlyList<float>? spectrum=null,double sensitivity=1)
    {
        peak=double.IsFinite(peak)?Math.Clamp(peak,0,1):0;dt=Math.Clamp(dt,.001,.5);
        sensitivity=double.IsFinite(sensitivity)?Math.Clamp(sensitivity,.5,3):1.35;
        double target=0;
        if(animate && peak>.002)
        {
            // Music is often mastered into a narrow peak range. Expand its measured dynamics
            // locally instead of adding decorative oscillation to an audible signal.
            levelFloor=peak+(levelFloor-peak)*Math.Exp(-dt/(peak<levelFloor?.045:2.4));
            levelCeiling=peak+(levelCeiling-peak)*Math.Exp(-dt/(peak>levelCeiling?.018:1.2));
            double dynamics=Math.Clamp((peak-levelFloor)/Math.Max(.04,levelCeiling-levelFloor),0,1);
            target=.22*Math.Sqrt(peak)+.78*dynamics;
        }
        if(!animate){levelFloor=0;levelCeiling=.15;}
        if(animate && decorative && !Slender && peak<.002)target=Math.Max(target,.055+.035*Math.Sin(seconds*3.1)+.02*Math.Sin(seconds*5.7));
        envelope=animate?target+(envelope-target)*Math.Exp(-dt/(target>envelope?.018:.09)):0;
        if(envelope<.001)envelope=0;
        if(!animate){Array.Clear(history);Array.Clear(levels);}
        else
        {
            if(advanceHistory){Array.Copy(history,0,history,1,history.Length-1);history[0]=envelope;}
            bool bands=spectrum is {Count:25};
            double spectralOffset=bands?20*Math.Log10(sensitivity)/SpectrumTransform.RangeDb:0;
            double attack=Math.Exp(-dt/.022),release=Math.Exp(-dt/.18);
            double envelopeDelta=envelope-history[0];
            for(int i=0;i<levels.Length;i++)
            {
                // Staggered amplitude envelopes, not frequency bands. Avoid mirrored motion.
                double targetBar;
                if(bands)
                {
                    double measured=float.IsFinite(spectrum![i])?Math.Clamp(spectrum[i],0,1):0;
                    // FFT bands are already a logarithmic dB scale.
                    targetBar=measured>0?Math.Clamp(measured+spectralOffset,0,1):0;
                }
                else
                {
                    var coefficient=BarCoefficients[i];
                    double recent=Math.Clamp(history[coefficient.Delay]+envelopeDelta*coefficient.Decay,0,1);
                    double transient=Math.Abs(history[coefficient.Delay]-history[coefficient.Delay+3]);
                    targetBar=Math.Clamp((recent*coefficient.Gain+transient*coefficient.TransientGain)*sensitivity,0,1);
                }
                double old=levels[i];
                levels[i]=targetBar+(old-targetBar)*(targetBar>old?attack:release);
                if(levels[i]<.0001)levels[i]=0;
            }
        }
        progress=fraction;countdown=session;focus=focused;
        pulse=animate && session && focused?.76+.24*Math.Sin(seconds*Math.PI/1.9):1;
        if(!renderPending && NeedsRender(ActualWidth,ActualHeight,VisualTreeHelper.GetDpi(this)))
        {renderPending=true;InvalidateVisual();}
    }
    // A still picture of a playing wave: a few made-up beats, so the bars stand at different heights.
    internal void Pose()
    {
        for(int beat=0;beat<24;beat++)Sample(.35+.45*Math.Abs(Math.Sin(beat*1.7)),1d/30,0,false,false,true,beat/30d,sensitivity:1);
    }
    private int BarCount(double width)=>WaveOnly?Math.Min(25,Math.Max(5,(int)(width/3))):5;
    private double ArcAngle=>Math.Clamp(progress,0,.99999)*Math.PI*2;
    // Compare with the last actual drawing, not the previous sample: even very
    // slow movements must eventually redraw. Geometry remains unquantized.
    internal bool NeedsRender(double w,double h,DpiScale dpi)
    {
        if(w<2 || h<2)return false;
        bool drawCountdown=countdown && !WaveOnly;
        if(!hasRendered || w!=renderedWidth || h!=renderedHeight || dpi.DpiScaleX!=renderedDpi.DpiScaleX || dpi.DpiScaleY!=renderedDpi.DpiScaleY || drawCountdown!=renderedCountdown)return true;
        if(drawCountdown)
        {
            double angle=ArcAngle,r=Math.Min(w,h)/2-1.5;
            bool arc=angle>.001,oldArc=renderedAngle>.001;
            return focus!=renderedFocus || arc!=oldArc || (pulse==1 && renderedPulse!=1) || Math.Abs(pulse-renderedPulse)>=OpacityTolerance ||
                (arc && Math.Abs(angle-renderedAngle)*Math.Abs(r)*Math.Max(dpi.DpiScaleX,dpi.DpiScaleY)>=EdgeTolerancePixels);
        }
        // Bars are vertically centered; half the height difference is the
        // displacement of their top and bottom edges in physical pixels.
        double baseline=Math.Min(h,Slender?.5:1.8),edgeScale=Math.Max(0,h-(Slender?baseline:2))*dpi.DpiScaleY/2;
        foreach(int index in VisibleBands[BarCount(w)-5])
        {
            double level=levels[index],old=renderedLevels[index];
            if((level==0 && old!=0) || Math.Abs(level-old)*edgeScale>=EdgeTolerancePixels ||
                (Slender && Math.Abs(BarOpacity(level)-BarOpacity(old))>=OpacityTolerance))return true;
        }
        return false;
    }
    protected override void OnRender(DrawingContext dc)=>DrawFrame(dc,ActualWidth,ActualHeight,VisualTreeHelper.GetDpi(this));
    internal void DrawFrame(DrawingContext dc,double w,double h,DpiScale dpi)
    {
        renderPending=false;hasRendered=w>=2 && h>=2;
        if(w<2 || h<2)return;
        renderedWidth=w;renderedHeight=h;renderedDpi=dpi;
        renderedCountdown=countdown && !WaveOnly;
        if(countdown && !WaveOnly)
        {
            renderedFocus=focus;renderedPulse=pulse;renderedAngle=ArcAngle;
            var c=new Point(w/2,h/2);double r=Math.Min(w,h)/2-1.5;
            dc.DrawEllipse(null,trackPen,c,r,r);
            var brush=focus?focusColor:timerColor;
            dc.PushOpacity(pulse);dc.DrawEllipse(brush,null,c,2.2,2.2);
            double angle=renderedAngle;
            if(angle>.001)
            {
                var path=new StreamGeometry();using(var s=path.Open()){s.BeginFigure(new Point(c.X,c.Y-r),false,false);s.ArcTo(new Point(c.X+r*Math.Sin(angle),c.Y-r*Math.Cos(angle)),new Size(r,r),0,angle>Math.PI,SweepDirection.Clockwise,true,false);}path.Freeze();
                dc.DrawGeometry(null,focus?focusPen:timerPen,path);
            }
            dc.Pop();return;
        }
        int count=BarCount(w);double gap=WaveOnly?1.5:1.4,bw=Math.Max(.4,(w-gap*(count-1))/count);
        if(Slender){bw=Math.Min(2,Math.Max(.4,(w-(count-1)*2)/count));gap=Math.Min(2,Math.Max(.8,(w-count*bw)/Math.Max(1,count-1)));}
        double start=Slender?(w-(count*bw+(count-1)*gap))/2:0;
        for(int i=0;i<count;i++)
        {
            int index=VisibleBands[count-5][i];
            renderedLevels[index]=levels[index];
            double height=WaveBarHeight(index,h);
            if(Slender)dc.PushOpacity(WaveBarOpacity(index));
            dc.DrawRoundedRectangle(Brushes.White,null,new Rect(start+i*(bw+gap),(h-height)/2,bw,height),bw/2,bw/2);
            if(Slender)dc.Pop();
        }
    }
}

public sealed partial class OverlayWindow
{
    private readonly ActivityVisual activity=new(),musicWave=new(){Width=112,Height=22,WaveOnly=true,HorizontalAlignment=HorizontalAlignment.Center};
    private readonly DispatcherTimer liveTick=new(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(250)};
    private DateTimeOffset lastLive,quietSince,feedbackUntil,timelineAt;
    private long audioSequence;
    private double sampledPeak,reflectionX=.5,reflectionY=.25;
    private bool liveRendering;
    private TimeSpan? renderedAt;
    internal int LiveFrames {get;private set;}
    private double timelineElapsed,timelineDuration;
    private bool audioSeen;
    private float lastVolume;
    private bool lastMuted;
    private string lastDevice="",feedbackText="";
    internal bool LiveRunning=>liveTick.IsEnabled || liveRendering;
    internal bool DisplaySynchronized=>liveRendering;
    internal double LiveInterval=>liveTick.Interval.TotalMilliseconds;
    internal bool WaveAudioDemand=>AudioVisualDemand;
    internal bool WaveHasLiveWork=>HasLiveWork;
    internal bool WaveMediaEnabled=>WidgetOn("media");
    internal bool WaveClosedVisible=>closedTitleWave.IsVisible;
    internal double WaveMaximumHeight=>System.Linq.Enumerable.Range(0,25).Max(i=>closedTitleWave.WaveBarHeight(i,22));
    private bool FeedbackVisible=>app.Settings.ReactiveFeedback && (feedbackKind switch{FeedbackKind.Volume=>app.Settings.VolumeFeedback&&app.Settings.VolumeInIsland,FeedbackKind.Device=>app.Settings.DeviceFeedback,_=>app.Settings.BrightnessFeedback}) && !expanded && !peeking && IsVisible && !TuckRequested && !userHidden && DateTimeOffset.UtcNow<feedbackUntil;
    private void InitializeLiveActivity()
    {
        root.MouseMove+=(_,_)=>{if(app.Settings.GlassStyle && (expanded || peeking))WakeLiveRendering();};
        InitializeFeedback();InitializeClosedLyrics();
        IsVisibleChanged+=(_,_)=>{ConfigureLiveActivity();if(!IsVisible)ClearFeedback();};
    }
    private bool AudioVisualDemand=>IsVisible && !IsTucked && app.Settings.LiveActivity && app.Media.Playing && WidgetOn("media") &&
        ((!expanded && !peeking && !FeedbackVisible && (activity.IsVisible || closedTitleWave.IsVisible)) || (expanded && musicWave.IsVisible) || (peeking && !assistantPeeking && peekId=="media" && peekWave.IsVisible));
    private Point? ReflectionTarget()
    {
        if(!app.Settings.GlassStyle || !(expanded || peeking || motion.Active))return null;
        var point=Mouse.GetPosition(this);
        return new Point(Math.Clamp((point.X-(ActualWidth-surface.SurfaceWidth)/2)/Math.Max(1,surface.SurfaceWidth),0,1),
            Math.Clamp(point.Y/Math.Max(1,surface.SurfaceHeight),0,1));
    }
    private bool ReflectionMoving(Point? target)=>target is Point point && Math.Abs(point.X-reflectionX)+Math.Abs(point.Y-reflectionY)>.001;
    private bool TimelineLiveWork=>app.Media.Playing && timelineDuration>0 && ((peeking && !assistantPeeking && peekId=="media") || (expanded && musicWave.IsVisible));
    private bool CountdownLiveWork(Countdown? session)=>session?.Running==true && ((!expanded && !peeking && activity.IsVisible) || (peeking && !assistantPeeking && peekId is "timer" or "focus"));
    private bool HasLiveWork=>AudioVisualDemand || motion.Active || ReflectionMoving(ReflectionTarget()) ||
        TimelineLiveWork || CountdownLiveWork(ActiveCountdown());
    private bool OutsidePointerNeedsWake=>!liveRendering && app.Settings.GlassStyle && app.Settings.LiveActivity && Motion.Enabled;
    private void ConfigureLiveActivity()
    {
        StopLiveRendering();liveTick.Stop();lastLive=DateTimeOffset.UtcNow;quietSince=lastLive;
        if(!app.GameForegroundPaused && IsVisible && !IsTucked && app.Settings.LiveActivity && Motion.Enabled){if(HasLiveWork)WakeLiveRendering();}
        else{var session=ActiveCountdownAt(lastLive);activity.Sample(0,1,session?.Progress(lastLive)??0,session!=null,session==app.Session.Focus,false,0);closedTitleWave.Sample(0,1,0,false,false,false,0);musicWave.Sample(0,1,0,false,false,false,0);peekWave.Sample(0,1,0,false,false,false,0);}
    }
    private void WakeLiveRendering()
    {
        if(app.GameForegroundPaused || liveRendering || !IsVisible || IsTucked || !app.Settings.LiveActivity || !Motion.Enabled || !HasLiveWork)return;
        lastLive=quietSince=DateTimeOffset.UtcNow;renderedAt=null;livePacer.Reset();liveRendering=true;CompositionTarget.Rendering+=DisplayFrame;
        outside?.SetPointerWakeEnabled(false);
    }
    private void StopLiveRendering()
    {
        if(liveRendering)CompositionTarget.Rendering-=DisplayFrame;
        liveRendering=false;renderedAt=null;
        outside?.SetPointerWakeEnabled(OutsidePointerNeedsWake);
    }
    private void DisplayFrame(object? sender,EventArgs args)
    {
        var stamp=((RenderingEventArgs)args).RenderingTime;if(renderedAt==stamp || !livePacer.Accept(stamp,Motion.FrameLimit))return;renderedAt=stamp;LiveFrames++;FrameTelemetry.Sample(stamp);LiveFrame();
    }
    private Countdown? ActiveCountdown()=>ActiveCountdownAt(DateTimeOffset.UtcNow);
    private Countdown? ActiveCountdownAt(DateTimeOffset now)=>
        IslandCountdownPolicy.Select(app.Session.Focus,IslandClock("focus"),app.Session.Timer,IslandClock("timer"),now);
    // A timer that lives in the capsule, or nowhere, leaves the closed island to the clock.
    private bool IslandClock(string id)=>WidgetOn(id) && ContentPlaces.TimerOnIsland(app.Settings);
    private bool PresentTimeline(System.Windows.Controls.Primitives.RangeBase control,double target)
        =>MediaTimelinePolicy.ShouldPresentProgress(control.Value,target,control.ActualWidth,positionScale);
    private void LiveFrame()
    {
        var now=DateTimeOffset.UtcNow;double dt=Math.Clamp((now-lastLive).TotalSeconds,.001,.5);lastLive=now;
        bool audioWanted=AudioVisualDemand,sample=false;
        if(audioWanted){sampledPeak=app.Audio.MediaPeak(app.Media.Selected?.SourceAppUserModelId);sample=audioSequence!=app.Audio.MediaLevel.Sequence;audioSequence=app.Audio.MediaLevel.Sequence;}
        else sampledPeak=0;
        double peak=app.Media.Playing && !app.Audio.MediaMeterMuted?sampledPeak:0;
        var session=ActiveCountdownAt(now);bool running=session?.Running==true;
        Point? reflectionTarget=ReflectionTarget();
        if(audioWanted || motion.Active || ReflectionMoving(reflectionTarget) || TimelineLiveWork || CountdownLiveWork(session))quietSince=now;
        if((now-quietSince).TotalSeconds>1.2){StopLiveRendering();return;}
        bool decorative=app.Settings.WaveformIdleMotion && app.Media.Playing && !app.Audio.MediaMeterMuted;
        double seconds=now.ToUnixTimeMilliseconds()/1000d;
        if(!expanded && !peeking && activity.IsVisible)activity.Sample(peak,dt,session?.Progress(now)??0,session!=null,session==app.Session.Focus,running || session==null,seconds,sample,decorative,app.Audio.MediaSpectrum,app.Settings.WaveformSensitivity);
        if(!expanded && !peeking && closedTitleWave.IsVisible)closedTitleWave.Sample(peak,dt,0,false,false,app.Media.Playing && !app.Audio.MediaMeterMuted,seconds,sample,decorative,app.Audio.MediaSpectrum,app.Settings.WaveformSensitivity);
        if(expanded && musicWave.IsVisible)musicWave.Sample(peak,dt,0,false,false,app.Media.Playing && !app.Audio.MediaMeterMuted,seconds,sample,decorative,app.Audio.MediaSpectrum,app.Settings.WaveformSensitivity);
        if(peeking && !assistantPeeking && peekId=="media" && peekWave.IsVisible)peekWave.Sample(peak,dt,0,false,false,app.Media.Playing && !app.Audio.MediaMeterMuted,seconds,sample,decorative,app.Audio.MediaSpectrum,app.Settings.WaveformSensitivity);
        if(reflectionTarget is Point target)
        {
            double follow=1-Math.Exp(-dt/ .14);reflectionX+=(target.X-reflectionX)*follow;reflectionY+=(target.Y-reflectionY)*follow;
            surface.Light(reflectionX,reflectionY);peekArtSlide.X=(reflectionX-.5)*2.5;peekArtSlide.Y=(reflectionY-.5)*1.5;
        }
        if(peeking && !assistantPeeking && !peekSeeking && peekProgress.IsVisible)
        {
            double? progress=MediaTimelinePolicy.PeekLiveProgress(app.Media.Available,app.Media.Playing,timelineDuration,timelineElapsed,(now-timelineAt).TotalSeconds,session?.Progress(now));
            if(progress is double fraction && PresentTimeline(peekProgress,fraction))peekProgress.Value=fraction;
        }
        if(expanded && activePage=="media" && timelineDuration>0 && app.Media.Playing && MediaTimelinePolicy.ShouldFollowPosition(seekSlider.IsMouseCaptureWithin,seekDelay.IsEnabled))
        {
            double fraction=Math.Clamp((timelineElapsed+(now-timelineAt).TotalSeconds)/timelineDuration,0,1);
            var presented=readOnlyTimeline.IsVisible?(System.Windows.Controls.Primitives.RangeBase)readOnlyTimeline:seekSlider;
            if(presented.IsVisible && PresentTimeline(presented,fraction))
            {
                updating=true;try{seekSlider.Value=fraction;readOnlyTimeline.Value=seekSlider.Value;}finally{updating=false;}
            }
        }
    }
    internal void UpdateAudioFeedback(bool force=false)
    {
        var audio=app.Audio;
        if(!audio.Available && !force)return;
        bool seen=audioSeen,volumeChanged=audio.Muted!=lastMuted || Math.Abs(audio.Volume-lastVolume)>.005,deviceChanged=audio.Device!=lastDevice;
        audioSeen=true;lastVolume=audio.Volume;lastMuted=audio.Muted;lastDevice=audio.Device;
        bool show=OutputFeedback(seen && volumeChanged,seen && deviceChanged) || force;
        if(show)ShowVolumeFeedback(audio.Volume,audio.Muted);
    }
    internal bool DiagnosticPointerPresent {get;set;}
    private bool PointerInside()
    {
        if(DiagnosticRun)return DiagnosticPointerPresent;
        if(!IsVisible || !Native.CursorPoint(out var point))return false;
        return VisiblePoint(PointFromScreen(new Point(point.X,point.Y)));
    }
}
