using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class OverlayWindow
{
    private VolumeIndicatorDisplays? volumeIndicators;
    internal VolumeIndicatorDisplays? DiagnosticVolumeIndicators => DiagnosticRun ? volumeIndicators : null;
    // Volume and brightness on the closed island: icon on the left, percentage on the right and the same thin
    // line a transfer uses (see UpdateProgressStrip).
    private string feedbackGlyph="volume";
    private double feedbackLevel;
    private bool feedbackVolume;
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
        ShowIslandFeedback("sun",level,false);
    }
    private void ShowIslandFeedback(string glyph,double level,bool volume)
    {
        feedbackLevel=double.IsFinite(level)?Math.Clamp(level,0,1):0;feedbackGlyph=glyph;feedbackVolume=volume;
        feedbackText=Localization.Format("{0:0}%",feedbackLevel*100);
        feedbackUntil=DateTimeOffset.UtcNow.AddSeconds(2);
        // The number and the line change together, not one update apart.
        SetClosedSummary(feedbackText);feedbackTick.Start();RefreshFeedback();
    }
    // The closed island shows the volume itself when it is free and on screen; otherwise the chosen indicator does.
    private bool VolumeFitsIsland=>app.Settings.VolumeInIsland && !expanded && !peeking && !noticeShowing && !assistantPeeking && !dockEditing &&
        IsVisible && IsLoaded && !TuckRequested && !IsTucked && !fullscreenMasked;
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
        bool inIsland = anchor != null && VolumeFitsIsland;
        if (inIsland) ShowIslandFeedback(muted || level <= 0 ? "muted" : "volume", muted ? 0 : level, true);
        volumeIndicators.Show(app.Settings, double.IsFinite(level) ? level : 0, muted, anchor, CurrentVolumePalette(), inIsland);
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
        bool visible=FeedbackVisible;UpdateClosedMediaIcon();
        closedSummaryHost.HorizontalAlignment=visible?HorizontalAlignment.Right:HorizontalAlignment.Stretch;
        // At the minimum notch width, optional widgets would squeeze out the percentage.
        summary.MinWidth=visible?40:0;summary.TextAlignment=visible?TextAlignment.Right:TextAlignment.Left;RefreshCompactOptionalVisibility();
        if(!visible){feedbackUntil=default;feedbackTick.Stop();RefreshNoticeEdge();}
        UpdateProgressStrip();
    }
    private void RefreshCompactOptionalVisibility()
    {
        RefreshAssistantCharacter();bool feedback=FeedbackVisible;
        compactClock.Visibility=!feedback && !RecordingOnIsland && System.Linq.Enumerable.Any(app.Settings.Widgets,w=>w.Id=="clock" && w.Enabled)?Visibility.Visible:Visibility.Collapsed;
        awakeMark.Visibility=!feedback && !RecordingOnIsland && app.Awake?.Active==true?Visibility.Visible:Visibility.Collapsed;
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
