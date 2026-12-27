using System;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

// Half-duplex echo guard for live voice. With open speakers the microphone hears May Ai, and the
// provider treats that echo as the user barging in, chopping the reply. While assistant audio is
// queued or playing, plus the native output latency and a short tail, microphone frames are not
// uploaded. A stalled output stops extending the pause so the session can never go deaf.
internal sealed class VoiceEchoGate
{
    internal const int PlaybackLatencyMs=100,TailMs=300,StallMs=5000;
    private long openAt=long.MinValue,queueChangedAt;
    private int lastQueued,lastPlayed=-1;
    internal VoiceEchoGate(bool halfDuplex)=>HalfDuplex=halfDuplex;
    internal bool HalfDuplex {get;}
    internal bool Muted {get;private set;}
    // Assistant audio was queued or is still audible at `now`.
    internal void Speaking(long now){if(HalfDuplex)openAt=Math.Max(openAt,now+PlaybackLatencyMs+TailMs);}
    // Playback was cleared (interruption or typed input): listen again immediately.
    internal void Cleared(){openAt=long.MinValue;lastQueued=0;lastPlayed=-1;Muted=false;}
    internal bool AllowMicrophone(long now,int queuedMs,int playedMs=-1)
    {
        if(!HalfDuplex)return true;
        queuedMs=Math.Max(0,queuedMs);
        if(queuedMs!=lastQueued || playedMs>=0 && playedMs!=lastPlayed){lastQueued=queuedMs;lastPlayed=playedMs;queueChangedAt=now;}
        if(queuedMs>0 && now-queueChangedAt<StallMs)Speaking(now);
        Muted=now<openAt;return !Muted;
    }
}

internal sealed partial class AssistantRuntime
{
    internal void SaveVoiceBargeIn(bool value)
    {
        bool previous=Options.VoiceBargeIn;Options.VoiceBargeIn=value;
        try{app.Store.Save("assistant",Options);}catch{Options.VoiceBargeIn=previous;throw;}
        Notify();
    }
}

internal sealed partial class AssistantProviderSettings
{
    private FrameworkElement BargeInSettings()
    {
        const string name="Let me interrupt MayBi while it speaks (use headphones)";
        var body=new StackPanel{Margin=new(0,10,0,0)};
        var toggle=new CheckBox{Content=Localization.Text(name),IsChecked=ai.Options.VoiceBargeIn,Margin=new(0,4,0,6)};UI.LocalizedName(toggle,name);
        toggle.Click+=(_,_)=>
        {
            try{ai.SaveVoiceBargeIn(toggle.IsChecked==true);Feedback(Localization.Format("Voice interruption saved · {0}",Localization.Text(ai.Options.VoiceBargeIn?"On":"Off"))+(ai.VoiceConnected?Localization.Text(". It applies to your next voice conversation."):"."));}
            catch(Exception ex){toggle.IsChecked=ai.Options.VoiceBargeIn;Feedback("Not saved · "+ex.Message,true);}
        };
        if(embeddedLook){toggle.Content=null;toggle.Margin=new(0);return toggle;}
        body.Children.Add(toggle);
        body.Children.Add(UI.Caption(Localization.Text("For live voice (OpenAI Realtime, Gemini Live). Off: the microphone pauses while MayBi speaks and for a moment after, so speakers cannot make MayBi interrupt itself. On: talk over MayBi at any time; use headphones so it does not hear its own voice."),11,UI.Muted));
        return body;
    }
}
