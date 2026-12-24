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
    private enum FeedbackKind {Brightness,Volume,Device}
    private FeedbackKind feedbackKind;
    private readonly IslandFeedbackMeter feedbackMeter=new();
    // The new output device: its icon and name in the middle, without a line.
    private readonly StackPanel feedbackDevice=new(){Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false,Visibility=Visibility.Collapsed};
    private string lastOutput="";
    private bool outputSwitched;
    internal string FeedbackDeviceShown=>feedbackDevice.IsVisible&&feedbackDevice.Children.Count==2?((TextBlock)feedbackDevice.Children[1]).Text:"";
    internal IslandFeedbackMeter FeedbackMeter=>feedbackMeter;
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
        ShowIslandFeedback("sun",level,FeedbackKind.Brightness);
    }
    private void ShowIslandFeedback(string glyph,double level,FeedbackKind kind)
    {
        feedbackLevel=double.IsFinite(level)?Math.Clamp(level,0,1):0;feedbackGlyph=glyph;feedbackKind=kind;
        feedbackText=Localization.Format("{0:0}%",feedbackLevel*100);
        feedbackUntil=DateTimeOffset.UtcNow.AddSeconds(2);
        // The number and the line change together, not one update apart.
        SetClosedSummary(feedbackText);feedbackTick.Start();RefreshFeedback();
    }
    internal void ShowDeviceFeedback(string icon,string name)
    {
        if(!app.Settings.ReactiveFeedback || !app.Settings.DeviceFeedback || expanded || peeking || noticeShowing || !IsVisible || IsTucked || TuckRequested || userHidden)return;
        name=ShortDeviceName(name);if(name.Length==0)return;
        feedbackDevice.Children.Clear();
        var glyph=Icons.Create(icon,16);glyph.VerticalAlignment=VerticalAlignment.Center;glyph.Margin=new(0,0,9,0);feedbackDevice.Children.Add(glyph);
        var label=UI.Text(name,12);label.FontFamily=IslandMockupStyle.Font;label.FontWeight=FontWeights.SemiBold;label.VerticalAlignment=VerticalAlignment.Center;
        label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;label.MaxWidth=Math.Max(40,ClosedContentWidth-2*24-25);
        TextOptions.SetTextFormattingMode(label,TextFormattingMode.Ideal);feedbackDevice.Children.Add(label);
        feedbackKind=FeedbackKind.Device;feedbackGlyph=icon;feedbackLevel=0;feedbackText="";feedbackUntil=DateTimeOffset.UtcNow.AddSeconds(2);
        SetClosedSummary("");feedbackTick.Start();RefreshFeedback();
    }
    // Windows names an output "Headphones (Realtek Audio)": the part before the brackets is what a person calls it.
    internal static string ShortDeviceName(string? name)
    {
        name=(name??"").Trim();int bracket=name.IndexOf(" (",StringComparison.Ordinal);
        return bracket>0&&name.EndsWith(")",StringComparison.Ordinal)?name[..bracket].TrimEnd():name;
    }
    // True when a volume change should be shown. A switched output shows its own hint as soon as Windows gives its name.
    private bool OutputFeedback(bool volumeChanged,bool deviceChanged)
    {
        var audio=app.Audio;string id=audio.DefaultOutputId;
        bool switched=lastOutput.Length>0 && id.Length>0 && id!=lastOutput;if(id.Length>0)lastOutput=id;
        if(!app.Settings.DeviceFeedback){outputSwitched=false;return volumeChanged||deviceChanged;}
        if(switched)outputSwitched=true;
        if(outputSwitched && audio.Device!=Localization.Text("Output device")){outputSwitched=false;ShowDeviceFeedback(audio.OutputIcon,audio.Device);return false;}
        return volumeChanged && !switched;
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
        if (inIsland) ShowIslandFeedback(muted || level <= 0 ? "muted" : "volume", muted ? 0 : level, FeedbackKind.Volume);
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
        if(!visible){closedSummaryHost.Margin=new(0);feedbackUntil=default;feedbackTick.Stop();RefreshNoticeEdge();}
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
