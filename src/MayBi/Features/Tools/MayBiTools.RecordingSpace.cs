using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace MayBi;

internal sealed partial class MayBiTools
{
    private RecordingSpaceTracker? recordingSpace;
    private RecordingSpaceStatus recordingSpaceStatus;
    private string recordingSpacePath="";
    private bool recordingSpaceBusy,recordingSpaceWarned;
    private long nextRecordingSpaceProbe;

    private void BeginRecordingSpace(string path)
    {
        recordingSpace=App.DiagnosticMode?null:new();
        recordingSpacePath=path;
        recordingSpaceStatus=default;
        recordingSpaceWarned=false;
        nextRecordingSpaceProbe=0;
    }
    private RecordingFrame? recordingFrame;
    private void ShowRecordingFrame(CaptureSource source)
    {
        HideRecordingFrame();
        if(App.DiagnosticMode||!RecordingFrame.Wanted(source))return;
        try{recordingFrame=new(source.Bounds);recordingFrame.Show();}
        catch(Exception error){App.Store.Log(error);HideRecordingFrame();}
    }
    private void HideRecordingFrame()
    {
        var frame=recordingFrame;recordingFrame=null;
        try{frame?.Close();}catch(InvalidOperationException){ /* Already closing with the app. */ }
    }
    private void EndRecordingSpace()
    {
        HideRecordingFrame();
        recordingSpace=null;
        recordingSpacePath="";
        recordingSpaceStatus=default;
    }

    private async Task SampleRecordingSpace()
    {
        if(recordingSpaceBusy||recordingSpace is not {} tracker||captureStopping||captureRecorder is not {IsRecording:true} recorder)return;
        long now=Stopwatch.GetTimestamp();
        if(now<nextRecordingSpaceProbe)return;
        nextRecordingSpaceProbe=now+Stopwatch.Frequency*2;
        string path=recordingSpacePath;
        recordingSpaceBusy=true;
        try
        {
            var sample=await Task.Run(()=>RecordingSpaceProbe.Read(path,()=>recorder.Elapsed.TotalSeconds));
            if(IsDisposed||captureStopping||!ReferenceEquals(recordingSpace,tracker)||!ReferenceEquals(captureRecorder,recorder)||!recorder.IsRecording)return;
            var status=tracker.Observe(sample,recorder.IsPaused,App.Settings.CaptureRecordingReserveMiB,App.Settings.CaptureRecordingWarningMinutes);
            if(status!=recordingSpaceStatus){recordingSpaceStatus=status;UpdateCaptureState();}
            if(!status.Warn||recordingSpaceWarned)return;
            recordingSpaceWarned=true;
            App.PostNotice(new("smart-warning",Localization.Text("Recording disk space is low"),status.Detail+"\n"+
                Localization.Text("Open recording controls and choose Stop and save.")));
        }
        finally{recordingSpaceBusy=false;}
    }
}
