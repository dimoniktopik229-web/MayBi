using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace MayBi;

internal sealed partial class MayBiTools
{
    private IRecordingMicrophoneAudio? microphoneProbeAudio;
    private RecordingMicrophoneClip? microphoneProbeClip;
    private CancellationTokenSource? microphoneProbeWork;
    private bool microphoneProbeListening,microphoneProbeErasePending;
    private int microphoneProbeViews;
    private MicrophoneProbeLevel? microphoneProbeLevel;
    private string microphoneProbeStatus="Press Start microphone check and speak normally.";
    private event Action? microphoneProbeChanged;
    private bool MicrophoneProbeBusy=>microphoneProbeWork!=null;

    private FrameworkElement MicrophoneProbePanel()
    {
        var body=new StackPanel{Margin=new(4,6,4,4)};
        var root=new Expander{Header=Localization.Text("Microphone check"),Content=body,Margin=new(0,6,0,4)};
        UI.LocalizedName(root,"Microphone check");
        body.Children.Add(CaptureText("The check uses the recording microphone selected above. The sample stays in MayBi’s memory.",11,true));
        if(App.DiagnosticMode)body.Children.Add(CaptureText("Synthetic microphone check",11,true));
        int[] durations=[3,5,8];
        var duration=CaptureChoice("Microphone sample length",Array.ConvertAll(durations,seconds=>Localization.Format("{0} seconds",seconds)),
            Math.Max(0,Array.IndexOf(durations,App.Settings.CaptureMicrophoneProbeSeconds)),index=>
            {
                App.Settings.CaptureMicrophoneProbeSeconds=durations[index];CaptureSave();
            });
        body.Children.Add(SecondaryField("Microphone sample length",duration));
        var erase=new CheckBox{Content=Localization.Text("Erase microphone sample on close"),IsChecked=App.Settings.CaptureEraseMicrophoneProbeOnClose,Margin=new(0,2,0,7)};
        UI.LocalizedName(erase,"Erase microphone sample on close");
        void ChangeErase(object sender,RoutedEventArgs args){App.Settings.CaptureEraseMicrophoneProbeOnClose=erase.IsChecked==true;CaptureSave();}
        erase.Checked+=ChangeErase;erase.Unchecked+=ChangeErase;body.Children.Add(erase);

        var meter=new ProgressBar{Minimum=0,Maximum=100,Height=9,Margin=new(0,4,0,4)};UI.LocalizedName(meter,"Microphone peak");body.Children.Add(meter);
        var measurement=CaptureText("",11,true);body.Children.Add(measurement);
        var feedback=CaptureText("",12);Accessibility.Live(feedback);body.Children.Add(feedback);
        var start=CaptureButton("Start microphone check",async()=>await StartMicrophoneProbe());
        var listen=CaptureButton("Play microphone sample",async()=>await PlayMicrophoneProbe());
        var eraseNow=CaptureButton("Erase microphone sample",EraseMicrophoneProbe);
        var stop=CaptureButton("Stop microphone check",()=>microphoneProbeWork?.Cancel());
        UI.LocalizedName(start,"Start microphone check");UI.LocalizedName(listen,"Play microphone sample");
        UI.LocalizedName(eraseNow,"Erase microphone sample");UI.LocalizedName(stop,"Stop microphone check");
        body.Children.Add(PrimaryRow(true,start,stop));
        body.Children.Add(PrimaryRow(true,listen,eraseNow));

        bool attached=false;
        void Rebind()
        {
            bool visible=root.IsLoaded&&root.IsExpanded&&root.IsVisible;
            if(visible==attached)return;
            attached=visible;
            if(visible){microphoneProbeViews++;microphoneProbeChanged+=Refresh;captureUiChanged+=Refresh;Refresh();}
            else
            {
                microphoneProbeChanged-=Refresh;captureUiChanged-=Refresh;
                if(--microphoneProbeViews==0)CloseMicrophoneProbe(App.Settings.CaptureEraseMicrophoneProbeOnClose);
            }
        }
        void Refresh()
        {
            bool recording=captureBusy||captureStopping||captureRecorder?.IsRecording==true;
            duration.IsEnabled=!MicrophoneProbeBusy;start.IsEnabled=!MicrophoneProbeBusy&&!recording;
            listen.IsEnabled=!MicrophoneProbeBusy&&!recording&&microphoneProbeClip!=null;
            eraseNow.IsEnabled=!MicrophoneProbeBusy&&microphoneProbeClip!=null;
            stop.IsEnabled=MicrophoneProbeBusy;
            meter.Value=(microphoneProbeLevel?.Peak??0)*100;
            measurement.Text=microphoneProbeLevel is {} level?Localization.Format("Peak: {0:0}%",level.Peak*100)+" · "+
                Localization.Text(level.Clipping?"Clipping detected":level.Quiet?"Silence or very low input":"Signal detected"):"";
            string status=Localization.Text(microphoneProbeStatus);
            if(feedback.Text!=status)Accessibility.Announce(feedback,status);
        }
        root.Loaded+=(_,_)=>Rebind();root.Unloaded+=(_,_)=>Detach();
        root.Expanded+=(_,_)=>Rebind();root.Collapsed+=(_,_)=>Rebind();root.IsVisibleChanged+=(_,_)=>Rebind();
        void Detach()
        {
            if(!attached)return;
            attached=false;microphoneProbeChanged-=Refresh;captureUiChanged-=Refresh;
            if(--microphoneProbeViews==0)CloseMicrophoneProbe(App.Settings.CaptureEraseMicrophoneProbeOnClose);
        }
        Refresh();return root;
    }

    private IRecordingMicrophoneAudio MicrophoneAudio()=>microphoneProbeAudio??=App.DiagnosticMode?
        new SyntheticRecordingMicrophoneAudio():new WasapiRecordingMicrophoneAudio();

    private async Task StartMicrophoneProbe()
    {
        if(IsDisposed||MicrophoneProbeBusy||microphoneProbeViews==0||captureBusy||captureStopping||captureRecorder?.IsRecording==true)return;
        microphoneProbeClip?.Dispose();microphoneProbeClip=null;microphoneProbeLevel=null;
        using var operation=new CancellationTokenSource();microphoneProbeWork=operation;microphoneProbeListening=true;
        microphoneProbeStatus="Listening. Speak normally.";PublishMicrophoneProbe(true);
        long lastPublished=0;
        try
        {
            string endpoint=App.Settings.CaptureMicrophoneEndpoint;
            int seconds=App.Settings.CaptureMicrophoneProbeSeconds;
            var clip=await MicrophoneAudio().Capture(endpoint,seconds,level=>
            {
                long now=Environment.TickCount64;
                if(!level.Clipping&&now-lastPublished<100)return;
                lastPublished=now;
                if(App.Dispatcher.HasShutdownStarted)return;
                App.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>
                {
                    if(IsDisposed||!ReferenceEquals(microphoneProbeWork,operation)||operation.IsCancellationRequested||!microphoneProbeListening)return;
                    microphoneProbeLevel=level;PublishMicrophoneProbe(false);
                }));
            },operation.Token);
            if(operation.IsCancellationRequested||IsDisposed){clip.Dispose();return;}
            microphoneProbeClip=clip;microphoneProbeLevel=clip.Peak;microphoneProbeStatus="Microphone sample ready";
        }
        catch(OperationCanceledException){microphoneProbeStatus="Microphone check stopped";}
        catch(Exception error){App.Store.Log(error);microphoneProbeStatus="Microphone check unavailable. Check the selected device and Windows microphone permissions.";}
        finally{CompleteMicrophoneProbe();}
    }

    private async Task PlayMicrophoneProbe()
    {
        if(IsDisposed||MicrophoneProbeBusy||microphoneProbeViews==0||microphoneProbeClip is not {} clip||captureBusy||captureStopping||captureRecorder?.IsRecording==true)return;
        using var operation=new CancellationTokenSource();microphoneProbeWork=operation;
        microphoneProbeStatus="Playing microphone sample";PublishMicrophoneProbe(true);
        try{await MicrophoneAudio().Play(clip,operation.Token);microphoneProbeStatus="Microphone sample ready";}
        catch(OperationCanceledException){microphoneProbeStatus="Microphone sample ready";}
        catch(Exception error){App.Store.Log(error);microphoneProbeStatus="Could not play the microphone sample.";}
        finally{CompleteMicrophoneProbe();}
    }

    private void EraseMicrophoneProbe()
    {
        if(MicrophoneProbeBusy||microphoneProbeClip==null&&microphoneProbeLevel==null)return;
        microphoneProbeClip?.Dispose();microphoneProbeClip=null;microphoneProbeLevel=null;
        microphoneProbeStatus="Microphone sample erased";PublishMicrophoneProbe(false);
    }
    private void CloseMicrophoneProbe(bool erase)
    {
        microphoneProbeErasePending|=erase;
        if(MicrophoneProbeBusy){microphoneProbeWork?.Cancel();return;}
        if(microphoneProbeErasePending){microphoneProbeErasePending=false;EraseMicrophoneProbe();}
    }
    private void CompleteMicrophoneProbe()
    {
        microphoneProbeWork=null;microphoneProbeListening=false;
        if(microphoneProbeErasePending || IsDisposed)
        {microphoneProbeErasePending=false;EraseMicrophoneProbe();}
        PublishMicrophoneProbe(true);
    }
    private void PublishMicrophoneProbe(bool refreshRecording)
    {
        if(IsDisposed)return;
        if(refreshRecording)captureUiChanged?.Invoke();else microphoneProbeChanged?.Invoke();
    }
}
