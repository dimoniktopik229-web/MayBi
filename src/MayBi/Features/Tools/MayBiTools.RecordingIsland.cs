using System;
using System.Globalization;

namespace MayBi;

// The controls of a running recording on the island.
internal sealed partial class MayBiTools
{
    private RecordingState? recordingSample;
    internal RecordingState? RecordingNow=>recordingSample??(captureRecorder is {IsRecording:true} recorder&&!captureStopping
        ?new(RecordingClock(recorder.Elapsed),recorder.IsPaused,recorder.Quality,recorder.SoundOn,recorder.MicrophoneOn,recorder.IsGif):null);
    // Hours appear only when there are some.
    internal static string RecordingClock(TimeSpan elapsed)=>elapsed.ToString(elapsed.TotalHours>=1?@"h\:mm\:ss":@"mm\:ss",CultureInfo.InvariantCulture);
    // Isolated previews only: a recording that was never started.
    internal void DiagnosticRecording(RecordingState? state)
    {
        if(!App.DiagnosticMode)throw new InvalidOperationException("Recording samples require isolated diagnostics.");
        recordingSample=state;App.Island?.RecordingChanged();
    }
    internal async void ToggleRecordingPause()
    {
        if(captureRecorder is not {} recorder||captureStopping)return;
        try{await recorder.TogglePause();}
        catch(Exception error){captureStatus=CaptureError(error);App.Store.Log(error);}
        if(!IsDisposed)UpdateCaptureState();
    }
    internal void ToggleRecordingSound(bool microphone)
    {
        if(captureRecorder is not {} recorder||captureStopping||(microphone?recorder.MicrophoneOn:recorder.SoundOn) is not {} on)return;
        try{recorder.SetSound(microphone,!on);}
        catch(Exception error){captureStatus=CaptureError(error);App.Store.Log(error);}
        UpdateCaptureState();
    }
    internal async void StopRecordingFromIsland()
    {
        try{await StopRecording(refreshPage:false);}
        catch(Exception error){App.Store.Log(error);}
    }
}
