using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

public sealed partial class OverlayWindow
{
    private readonly ActivityVisual closedTitleWave=new(){Width=double.NaN,MaxWidth=104,Height=22,WaveOnly=true,Slender=true,HorizontalAlignment=HorizontalAlignment.Stretch,Visibility=Visibility.Collapsed};
    internal double ClosedTitleWaveWidth=>closedTitleWave.ActualWidth;
    internal double ClosedTitleWaveLevel=>closedTitleWave.Envelope;
    private bool? closedWaveTarget;
    private int closedWaveTransition;
    internal int ClosedWavePresentationChanges=>closedWaveTransition;
    internal bool ClosedTitleWaveVisible=>closedWaveTarget==true;
    private readonly Image closedCoverImage=new(){Width=26,Height=26,Stretch=Stretch.UniformToFill};
    private readonly Border closedCover=new(){Width=26,Height=26,CornerRadius=new(6),Clip=new RectangleGeometry(new Rect(0,0,26,26),6,6),Margin=new(0,0,9,0),VerticalAlignment=VerticalAlignment.Center,Visibility=Visibility.Collapsed,IsHitTestVisible=true};
    internal bool ClosedCoverVisible=>closedCover.Visibility==Visibility.Visible && closedCoverImage.Source!=null;
    private bool UpdateClosedMediaWaveform()
    {
        bool waveform=!ClosedProgressActive && app.Notifications.Current==null && !expanded && !peeking && !FeedbackVisible && ActiveCountdown()==null && !ClosedVoiceActivity && ClosedMediaActive &&
            (app.Settings.ClosedMediaContent=="Waveform" || app.Settings.ClosedMediaContent=="Lyrics" && ClosedLyricIndex<0);
        bool changed=closedWaveTarget!=waveform;
        bool crossfade=!ClosedProgressActive && app.Settings.ClosedMediaContent=="Lyrics" && ClosedMediaActive && !expanded && !peeking && !FeedbackVisible && ActiveCountdown()==null && !ClosedVoiceActivity && app.Notifications.Current==null && Motion.Enabled && !app.Settings.ReduceMotion;
        // Do not cancel or restart already settled opacity clocks on each
        // heartbeat. A transition interrupted by a setting or other activity
        // still snaps to the proper endpoint as before.
        bool settle=!crossfade && (closedTitleWave.HasAnimatedProperties || closedSummaryHost.HasAnimatedProperties ||
            closedTitleWave.Opacity!=(waveform?1:0) || closedSummaryHost.Opacity!=(waveform?0:1));
        if(changed || settle)
        {
            bool initialized=closedWaveTarget.HasValue;closedWaveTarget=waveform;int revision=++closedWaveTransition;
            double waveOpacity=closedTitleWave.Opacity,textOpacity=closedSummaryHost.Opacity;
            closedTitleWave.BeginAnimation(OpacityProperty,null);closedSummaryHost.BeginAnimation(OpacityProperty,null);
            closedTitleWave.Opacity=waveOpacity;closedSummaryHost.Opacity=textOpacity;
            if(crossfade && initialized)
            {
                closedTitleWave.Visibility=Visibility.Visible;summary.Visibility=Visibility.Visible;
                void Fade(FrameworkElement element,double target)
                {
                    var animation=new System.Windows.Media.Animation.DoubleAnimation(element.Opacity,target,TimeSpan.FromMilliseconds(300)){EasingFunction=new System.Windows.Media.Animation.SineEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseInOut}};
                    System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(animation,Motion.FrameLimit);
                    animation.Completed+=(_,_)=>{if(revision!=closedWaveTransition)return;element.BeginAnimation(OpacityProperty,null);element.Opacity=target;if(ReferenceEquals(element,closedTitleWave) && !waveform)closedTitleWave.Visibility=Visibility.Collapsed;};
                    element.BeginAnimation(OpacityProperty,animation);
                }
                Fade(closedTitleWave,waveform?1:0);Fade(closedSummaryHost,waveform?0:1);
            }
            else
            {
                closedTitleWave.Opacity=waveform?1:0;closedSummaryHost.Opacity=waveform?0:1;
                if(crossfade){closedTitleWave.Visibility=waveform?Visibility.Visible:Visibility.Collapsed;summary.Visibility=waveform?Visibility.Collapsed:Visibility.Visible;}
            }
        }
        if(!crossfade)
        {
            closedTitleWave.Visibility=waveform?Visibility.Visible:Visibility.Collapsed;
            // RefreshIdleDock would immediately collapse the summary again in
            // an idle dock. Leave it collapsed instead of issuing both changes.
            summary.Visibility=waveform || (IdleContent && !TuckRequested && !dockEditing)?Visibility.Collapsed:Visibility.Visible;
        }
        closedSummaryHost.Visibility=waveform?Visibility.Collapsed:Visibility.Visible;
        compact.ToolTip=waveform?app.Media.Title+Localization.Text(" · click to open · Esc to close"):Localization.Text("Click to open · Esc to close");
        if(changed)ConfigureLiveActivity();
        return waveform;
    }
    private void UpdateClosedMediaIcon()
    {
        // Keep a little breathing room even at the minimum dock height. Reuse
        // the existing artwork and its crossfade layer without decoding again.
        double coverSize=Math.Clamp(app.Settings.Height-8,20,26);
        if(closedCover.Width!=coverSize)
        {
            closedCover.Width=closedCover.Height=closedCoverImage.Width=closedCoverImage.Height=coverSize;
            if(previousArtwork.TryGetValue(closedCoverImage,out var outgoing))outgoing.Width=outgoing.Height=coverSize;
            double radius=Math.Min(6,coverSize/4);closedCover.CornerRadius=new(radius);closedCover.Clip=new RectangleGeometry(new Rect(0,0,coverSize,coverSize),radius,radius);
        }
        compact.Visibility=expanded?Visibility.Collapsed:Visibility.Visible;
        var now=DateTimeOffset.Now;
        bool countdown=(WidgetOn("focus") && app.Session.Focus.Remaining(now)>0 || WidgetOn("timer") && app.Session.Timer.Remaining(now)>0);
        bool cover=!ClosedProgressActive && !FeedbackVisible && !countdown && !ClosedVoiceActivity && app.Settings.ClosedMediaIcon=="Artwork" && ClosedMediaActive && app.Media.Artwork!=null;
        bool waveform=UpdateClosedMediaWaveform();
        if(!app.Media.Playing || app.Audio.MediaMeterMuted || app.Settings.ReduceMotion || !app.Settings.LiveActivity)closedTitleWave.Sample(0,1,0,false,false,false,0);
        closedCover.Visibility=cover?Visibility.Visible:Visibility.Collapsed;
        activity.Visibility=ClosedProgressActive || FeedbackVisible || cover || waveform || ClosedVoiceActivity || ((app.Settings.ClosedMediaContent is "Lyrics" or "None" || app.Settings.ClosedMediaIcon=="None") && !countdown) || !(countdown || ClosedMediaActive)?Visibility.Collapsed:Visibility.Visible;
        if(cover)SwapArtwork(closedCoverImage,app.Media.Artwork);
        RefreshIdleDock();UpdateClosedLyricsDemand();
    }
}
