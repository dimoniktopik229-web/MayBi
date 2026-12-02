using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class OverlayWindow
{
    private VolumeIndicatorDisplays? volumeIndicators;
    internal VolumeIndicatorDisplays? DiagnosticVolumeIndicators => DiagnosticRun ? volumeIndicators : null;
    private readonly TextBlock feedbackIcon=new(){FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=15,Foreground=Brushes.White,Width=27,VerticalAlignment=VerticalAlignment.Center,Visibility=Visibility.Collapsed};
    private readonly ProgressBar feedbackLevel=new(){Width=34,Height=3,Minimum=0,Maximum=1,Margin=new(7,0,0,0),VerticalAlignment=VerticalAlignment.Center,Visibility=Visibility.Collapsed,IsHitTestVisible=false};
    private readonly DispatcherTimer feedbackTick=new(){Interval=TimeSpan.FromMilliseconds(80)};
    private bool FeedbackAudioChanged()
    {
        var audio=app.Audio;
        return OverlayUpdatePolicy.FeedbackAudioChanged(audio.Available,audioSeen,audio.Volume,lastVolume,audio.Muted,lastMuted,audio.Device,lastDevice);
    }
    private void InitializeFeedback()
    {
        app.Brightness.Changed+=BrightnessChanged;
        app.SettingsChanged+=ConfigureVolumeFeedback;
        feedbackTick.Tick+=(_,_)=>{bool visible=FeedbackVisible;if(!OverlayUpdatePolicy.FeedbackTickNeedsUpdate(visible,FeedbackAudioChanged()))return;if(!visible)feedbackTick.Stop();Update();};
    }
    private void BrightnessChanged(int percent)
    {
        if(Dispatcher.HasShutdownStarted)return;
        Dispatcher.BeginInvoke(()=>{ShowBrightnessFeedback(percent/100d);Update();});
    }
    private void ShowBrightnessFeedback(double level)
    {
        if(!app.Settings.ReactiveFeedback || !app.Settings.BrightnessFeedback || expanded || peeking || !IsVisible || TuckRequested || userHidden)return;
        feedbackText=Localization.Format("{0:0}%",Math.Clamp(level,0,1)*100);
        feedbackIcon.Text=Localization.Text("\uE706");
        feedbackIcon.ToolTip=Localization.Text("Brightness");
        feedbackUntil=DateTimeOffset.UtcNow.AddSeconds(2);
        double previous=feedbackLevel.Value;feedbackLevel.BeginAnimation(ProgressBar.ValueProperty,null);feedbackLevel.Value=level;
        if(Motion.Enabled)feedbackLevel.BeginAnimation(ProgressBar.ValueProperty,new DoubleAnimation(previous,feedbackLevel.Value,TimeSpan.FromMilliseconds(170)){FillBehavior=FillBehavior.Stop});
        feedbackTick.Start();RefreshFeedback();
    }
    internal void ShowVolumeFeedback(double level, bool muted)
    {
        if (userHidden || !app.Settings.ReactiveFeedback || !app.Settings.VolumeFeedback) return;
        Rect? anchor = null;
        if (IsVisible && !IsTucked && surface.IsLoaded && PresentationSource.FromVisual(surface) != null)
        {
            var contour = surface.Contour.Bounds;
            if (!contour.IsEmpty && contour.Width > 0 && contour.Height > 0)
                anchor = new Rect(surface.PointToScreen(contour.TopLeft), surface.PointToScreen(contour.BottomRight));
        }
        volumeIndicators ??= new VolumeIndicatorDisplays();
        volumeIndicators.Show(app.Settings, double.IsFinite(level) ? level : 0, muted, anchor, CurrentVolumePalette());
    }
    private void HideVolumeFeedback() => volumeIndicators?.Hide();
    private VolumeIndicatorPalette CurrentVolumePalette() => VolumeIndicatorPalette.For(app.Settings, surface.Fill);
    private void RefreshVolumeFeedbackPalette()
    {
        if (volumeIndicators?.VisibleCount > 0) volumeIndicators.SetPalette(CurrentVolumePalette());
    }
    private void ConfigureVolumeFeedback()
    {
        if (volumeIndicators == null) return;
        if (!app.Settings.ReactiveFeedback || !app.Settings.VolumeFeedback ||
            VolumeIndicatorVisual.NormalizeStyle(app.Settings.VolumeIndicatorStyle) != volumeIndicators.Style)
            HideVolumeFeedback();
        else
            RefreshVolumeFeedbackPalette();
    }
    private void RefreshFeedback()
    {
        bool visible=FeedbackVisible;feedbackIcon.Visibility=feedbackLevel.Visibility=visible?Visibility.Visible:Visibility.Collapsed;UpdateClosedMediaIcon();
        // At the minimum notch width, optional widgets would squeeze out the percentage.
        summary.MinWidth=visible?40:0;RefreshCompactOptionalVisibility();
        if(!visible){feedbackUntil=default;feedbackTick.Stop();}
    }
    private void RefreshCompactOptionalVisibility()
    {
        RefreshAssistantCharacter();bool feedback=FeedbackVisible;
        compactClock.Visibility=!feedback && System.Linq.Enumerable.Any(app.Settings.Widgets,w=>w.Id=="clock" && w.Enabled)?Visibility.Visible:Visibility.Collapsed;
        awakeMark.Visibility=!feedback && app.Awake?.Active==true?Visibility.Visible:Visibility.Collapsed;
        RefreshIdleDock();
    }
    private void ClearFeedback(){feedbackUntil=default;feedbackTick.Stop();RefreshFeedback();}
    private void StopFeedback()
    {
        feedbackTick.Stop();
        app.Brightness.Changed-=BrightnessChanged;
        app.SettingsChanged-=ConfigureVolumeFeedback;
        volumeIndicators?.Dispose();
        volumeIndicators=null;
    }
    internal void DiagnosticFeedFeedback(bool brightness,int percent,bool muted=false)
    {
        if(!DiagnosticRun)throw new InvalidOperationException("Feedback injection is only available in diagnostics.");
        double level=Math.Clamp(percent,0,100)/100d;
        if(brightness){ShowBrightnessFeedback(level);Update();}
        else ShowVolumeFeedback(level,muted);
    }
}
