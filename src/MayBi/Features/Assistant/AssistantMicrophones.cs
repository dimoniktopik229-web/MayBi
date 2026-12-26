using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using NAudio.Wave;

namespace MayBi;

internal sealed record AssistantMicrophone(string Id,string Name,int Number)
{
    public override string ToString()=>Id.Length==0?Localization.Text(Name):Name;
}

internal static class AssistantMicrophones
{
    internal static AssistantMicrophone[] List()
    {
        var devices=new List<AssistantMicrophone>{new("",Localization.Text("Windows default microphone"),-1)};
        for(int i=0;i<WaveIn.DeviceCount;i++)
        {
            var caps=WaveIn.GetCapabilities(i);
            devices.Add(new(caps.NameGuid+"|"+caps.ProductName,caps.ProductName,i));
        }
        return devices.ToArray();
    }
    internal static int Resolve(string? id)=>Resolve(id,List());
    internal static int Resolve(string? id,IEnumerable<AssistantMicrophone> devices)
    {
        if(string.IsNullOrEmpty(id))return -1;
        var matches=devices.Where(d=>d.Id==id).ToArray();
        if(matches.Length!=1)throw new IOException("Your selected microphone is unavailable or has a duplicate name. Reconnect it, or choose another input in Voice settings.");
        return matches[0].Number;
    }
}

internal sealed partial class AssistantRuntime
{
    internal Task WaitForMicrophoneRelease()=>Task.WhenAll(wakeClosing,voiceClosing);
    internal void SaveMicrophone(string id)
    {
        if(SpeechCheckBusy || VoiceConnected || Busy)throw new InvalidOperationException("End voice or the audio test before changing your microphone.");
        AssistantMicrophones.Resolve(id);
        string previous=Options.MicrophoneId;Options.MicrophoneId=id;
        try{app.Store.Save("assistant",Options);}catch{Options.MicrophoneId=previous;throw;}
        bool resume=WakeArmed;PauseWake();wakeWanted=resume;wakeFailed=false;Notify();
    }
}

internal sealed partial class AssistantProviderSettings
{
    private FrameworkElement MicrophoneSettings()
    {
        var body=new StackPanel{Margin=new(0,0,0,18)};
        body.Children.Add(UI.Text(Localization.Text("Microphone"),14));
        var input=new ComboBox{MinHeight=38,Margin=new(0,8,0,8)};UI.LocalizedName(input,"Input microphone");body.Children.Add(input);
        var feedback=UI.Text(Localization.Text(""),11,UI.Muted);Accessibility.Live(feedback);
        bool loading=false;
        void Refresh()
        {
            loading=true;
            try
            {
                input.ItemsSource=AssistantMicrophones.List();input.SelectedItem=input.Items.Cast<AssistantMicrophone>().FirstOrDefault(d=>d.Id==ai.Options.MicrophoneId);
                feedback.Text=input.SelectedItem==null?Localization.Text("Saved microphone unavailable. Reconnect it or choose an input."):Localization.Text("Selected: ")+input.SelectedItem+Localization.Text(" · used for voice, wake word and audio tests.");
                // In settings the chosen device is already in the list above: the note stays only for a problem.
                feedback.Visibility=embeddedLook&&input.SelectedItem!=null?Visibility.Collapsed:Visibility.Visible;
            }
            catch(Exception){feedback.Text=Localization.Text("Could not list microphones. Check Windows sound settings, then refresh.");}
            finally{loading=false;}
        }
        input.SelectionChanged+=(_,_)=>
        {
            if(loading || input.SelectedItem is not AssistantMicrophone selected)return;
            try{ai.SaveMicrophone(selected.Id);feedback.Text=Localization.Text("Saved · ")+selected.Name;Feedback(feedback.Text);}
            catch(Exception ex){Refresh();feedback.Text=ex.Message;Feedback(feedback.Text,true);}
        };
        // The cards take the list and the message over; each may stand in one place only.
        if(embeddedLook){body.Children.Clear();return MicrophoneCard(input,feedback,Refresh);}
        var actions=new WrapPanel();actions.Children.Add(AssistantWindow.Pill("Test microphone",()=>{selectVoicePage?.Invoke("Audio");testSelectedMicrophone?.Invoke();}));
        actions.Children.Add(AssistantWindow.Pill("Refresh inputs",Refresh));body.Children.Add(actions);body.Children.Add(feedback);body.Children.Add(BargeInSettings());Refresh();
        body.IsVisibleChanged+=(_,_)=>{if(body.IsVisible)Refresh();};return body;
    }
    private FrameworkElement MicrophoneCard(ComboBox input,TextBlock feedback,Action refresh)
    {
        input.Margin=new(0);input.MinHeight=36;input.Width=260;
        var meter=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        for(int i=0;i<20;i++)meter.Children.Add(new Border{Width=5,Height=18,CornerRadius=new(2),Margin=new(0,0,3,0),Background=SettingsTheme.LineSoft});
        void Level(int percent){for(int i=0;i<meter.Children.Count;i++)((Border)meter.Children[i]).Background=i<Math.Ceiling(Math.Min(100,percent*2)/5d)?Good:SettingsTheme.LineSoft;}
        microphoneLevel=Level;
        var wake=Action("Set up¦assistant",()=>openVoicePage?.Invoke("Wake"));
        feedback.Margin=new(SettingsWindow.RowTextInset+2,0,0,6);feedback.TextWrapping=TextWrapping.Wrap;
        var card=SettingsWindow.PageCard("Microphone",
            Row("Microphone","","shape","mic",input,Action("Refresh list",refresh)),
            Row("Microphone check","Speak: the bars show the sound.","preview","mic",meter,Action("Check",()=>testSelectedMicrophone?.Invoke())),
            Row("Interrupt during a reply","Best with headphones, so May Ai does not hear itself.","indigo","mic-off",BargeInSettings()),
            Row("Wake word","Phrase, language and sensitivity.","size","sparkles",wake),
            feedback);
        refresh();card.IsVisibleChanged+=(_,_)=>{if(card.IsVisible)refresh();};return card;
    }
}

// SAPI consumes a blocking PCM stream so wake detection uses the same selected
// WaveIn device as conversation and tests. The bounded queue caps idle memory.
internal sealed class AssistantWakeInput : Stream
{
    private readonly BlockingCollection<byte[]> blocks=new(32);
    private readonly WaveInEvent? microphone;
    private byte[]? current;
    private int offset,closed;
    private long consumed;
    internal AssistantWakeInput(string? id)
    {
        if(id==null)return; // In-memory fixture: exercise SAPI without opening hardware.
        microphone=new WaveInEvent{DeviceNumber=AssistantMicrophones.Resolve(id),WaveFormat=new WaveFormat(16000,16,1),BufferMilliseconds=50};
        microphone.DataAvailable+=(_,e)=>
        {
            if(System.Threading.Volatile.Read(ref closed)!=0)return;
            var bytes=new byte[e.BytesRecorded];Buffer.BlockCopy(e.Buffer,0,bytes,0,bytes.Length);
            Feed(bytes);
        };
        microphone.RecordingStopped+=(_,_)=>blocks.CompleteAdding();
        try{microphone.StartRecording();}catch{Dispose();throw;}
    }
    internal void Feed(byte[] bytes)
    {try{if(!blocks.TryAdd(bytes))blocks.CompleteAdding();}catch(InvalidOperationException){}}
    public override int Read(byte[] buffer,int start,int count)
    {
        if(count==0 || System.Threading.Volatile.Read(ref closed)!=0)return 0;
        if(current==null || offset==current.Length)
        {
            if(!blocks.TryTake(out current,System.Threading.Timeout.Infinite))return 0;
            offset=0;
        }
        int length=Math.Min(count,current.Length-offset);Buffer.BlockCopy(current,offset,buffer,start,length);offset+=length;System.Threading.Interlocked.Add(ref consumed,length);return length;
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing && System.Threading.Interlocked.Exchange(ref closed,1)==0)
        {
            blocks.CompleteAdding();try{microphone?.StopRecording();}finally{microphone?.Dispose();}
        }
        base.Dispose(disposing);
    }
    public override bool CanRead=>true;
    public override bool CanSeek=>false;
    public override bool CanWrite=>false;
    // SAPI's SpStreamWrapper reads Length at construction and Position on every
    // read. A live stream has no known end; shutdown signals EOF through Read.
    public override long Length=>long.MaxValue;
    public override long Position{get=>System.Threading.Interlocked.Read(ref consumed);set=>Seek(value,SeekOrigin.Begin);}
    public override void Flush(){}
    public override long Seek(long offset,SeekOrigin origin)
    {
        long target=origin switch{SeekOrigin.Begin=>offset,SeekOrigin.Current=>checked(Position+offset),_=>throw new NotSupportedException()};
        if(target!=Position)throw new NotSupportedException("A live microphone cannot rewind.");return target;
    }
    public override void SetLength(long value)=>throw new NotSupportedException();
    public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
}
