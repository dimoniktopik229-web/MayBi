using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;

namespace MayBi;

internal sealed partial class MayBiTools
{
    private bool recordingKeyBusy;

    // For the level bars on the settings page: the loudness from 0 to 1 after the chosen volume, on the UI thread.
    // The microphone stays open until the returned object is disposed. Null while a recording or the microphone check uses it.
    internal IDisposable? ListenMicrophone(Action<double> level)
    {
        if(App.DiagnosticMode||IsDisposed||MicrophoneProbeBusy||captureBusy||captureStopping||captureRecorder?.IsRecording==true)return null;
        var gain=new MicrophoneGain();
        return new MicrophoneListener(App.Settings.CaptureMicrophoneEndpoint,peak=>
        {
            double shown=Math.Clamp(peak*(App.Settings.CaptureMicrophoneMode=="Auto"?gain.Next(peak):App.Settings.CaptureMicrophoneVolume/100f),0,1);
            if(!App.Dispatcher.HasShutdownStarted)App.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,()=>level(shown));
        },App.Store.Log);
    }

    // One shortcut starts the recording and stops it. The source comes from the chosen set.
    internal async Task ToggleRecording()
    {
        if(IsDisposed||App.DiagnosticMode||recordingKeyBusy)return;
        if(captureBusy||captureRecorder?.IsRecording==true){await StopRecording(refreshPage:false);return;}
        if(captureStopping)return;
        recordingKeyBusy=true;
        try
        {
            var source=App.Settings.CaptureSourceKind switch{"Window"=>await ActiveWindow(),"Area"=>await PickedArea(),_=>PointerDisplay()};
            if(source==null)return;
            captureSource=source;microphoneProbeWork?.Cancel();
            recordingKeyBusy=false;
            await StartRecording(toFolder:true);
            // No page is open to show why nothing is being recorded.
            if(captureRecorder?.IsRecording!=true&&captureStatus!="Recording cancelled.")App.Notify(Localization.Text("Screen recording"),Localization.Text(captureStatus));
        }
        catch(Exception error){App.Store.Log(error);App.Notify(Localization.Text("Screen recording"),CaptureError(error));}
        finally{recordingKeyBusy=false;}
    }
    private static CaptureSource? PointerDisplay()
    {
        string name=Forms.Screen.FromPoint(Forms.Control.MousePosition).DeviceName;
        var displays=ScreenRecordingService.Displays();
        return displays.FirstOrDefault(d=>d.Display==name)??displays.FirstOrDefault();
    }
    private static async Task<CaptureSource?> ActiveWindow()
    {
        var window=GetForegroundWindow();
        // The desktop and the taskbar are not windows to record: take the display instead.
        return await Task.Run(()=>ScreenRecordingService.Windows().FirstOrDefault(w=>w.Window==window))??PointerDisplay();
    }
    private async Task<CaptureSource?> PickedArea()
    {
        var area=await CaptureRegionPicker.Pick(RecordingArea);
        return area is {} a?new(Localization.Text("Area")+$" · {a.Width} × {a.Height}",null,IntPtr.Zero,a):null;
    }
    [DllImport("user32.dll")]private static extern IntPtr GetForegroundWindow();
}
