using System;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

// A running recording takes the whole closed island when its place is the island (approved mockup 23).
public sealed partial class OverlayWindow
{
    private RecordingBar? recordingBar;
    private bool recordingShown;
    private double recordingNeed;
    // Only what lasts a moment, such as a notice or the volume, comes before it: the stop button must stay at hand.
    internal bool RecordingOnIsland=>app.Tools?.RecordingNow!=null&&ContentPlaces.Of(app.Settings,"record")==ContentPlaces.Island&&
        app.Notifications.Current==null&&!FeedbackVisible&&!ClosedVoiceActivity;
    internal RecordingBar? RecordingControls=>recordingBar;
    // The closed island is at least as wide as the controls need.
    private double ClosedRecordingWidth
    {
        get
        {
            double width=ClosedLyricsWidth;if(!RecordingOnIsland||recordingNeed<=0)return width;
            double sides=width-ClosedClockLayout.ContentWidth(width,expandedWidth,surface.Notch);
            return Math.Max(width,Math.Min(expandedWidth,recordingNeed+RecordingStart+RecordingReserve+sides));
        }
    }
    private double RecordingStart=>surface.Notch?15:20;
    private double RecordingReserve=>Math.Max(surface.Notch?14:12,assistantCharacterHost.Visibility==Visibility.Visible&&assistantCharacterButton!=null?assistantCharacterButton.Width+assistantCharacterButton.Margin.Right+8:0);

    internal void RecordingChanged()
    {
        if(!IsLoaded||!IsVisible)return;
        if(RecordingOnIsland!=recordingShown)app.PublishUpdate(RuntimeChange.Clock);else UpdateRecordingBar();
    }
    private void UpdateRecordingBar()
    {
        bool wanted=RecordingOnIsland;
        if(wanted!=recordingShown)
        {
            recordingShown=wanted;
            if(wanted&&recordingBar==null)
            {
                recordingBar=new(app.Tools!.ToggleRecordingSound,app.Tools.ToggleRecordingPause,app.Tools.StopRecordingFromIsland){HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,Visibility=Visibility.Collapsed};
                // Over the buttons the island waits: opening it would take them from under the pointer.
                foreach(UIElement part in recordingBar.Children)if(part is Button button)
                {
                    button.MouseEnter+=(_,_)=>hoverDelay.Stop();
                    button.MouseLeave+=(_,_)=>{if(!DiagnosticRun&&app.Settings.HoverPeek&&app.Settings.CompactLayout&&!expanded&&!peeking&&!userHidden&&!TuckRequested&&PointerInside())hoverDelay.Start();};
                }
                visuals.Children.Add(recordingBar);
            }
            if(!wanted&&recordingBar!=null)recordingBar.Visibility=Visibility.Collapsed;
        }
        if(recordingBar==null)return;
        var state=app.Tools?.RecordingNow;
        bool visible=wanted&&state!=null&&!expanded&&!peeking&&!noticeShowing&&!IsTucked&&!userHidden;
        if(visible)
        {
            recordingBar.Show(state!,summary.Foreground);
            double need=recordingBar.Need();if(Math.Abs(need-recordingNeed)>.5)recordingNeed=need;
        }
        var visibility=visible?Visibility.Visible:Visibility.Collapsed;
        bool changed=recordingBar.Visibility!=visibility;recordingBar.Visibility=visibility;
        // The clock and the keep-awake mark leave the row to the recording.
        if(changed)RefreshCompactOptionalVisibility();else if(visible)RefreshIdleDock();
        if(!visible)return;
        double start=RecordingStart,reserve=RecordingReserve;
        recordingBar.Height=app.Settings.Height;recordingBar.Width=Math.Max(40,ClosedContentWidth-start-reserve);
        recordingBar.Margin=new(0,0,reserve-start,0);
    }
}
