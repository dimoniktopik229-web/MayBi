using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace MayBi;

// Plays the interface sounds. Buttons and switches in every MayBi window are heard through one class
// handler, so new windows need nothing. Notifications and MayDock call Play themselves.
// Only real clicks and key presses make a sound: code that changes a switch stays silent.
internal sealed class UiSounds:IDisposable
{
    // Set on an element (and inherited by its children) that makes its own sound or must stay silent.
    internal static readonly DependencyProperty SilentProperty=DependencyProperty.RegisterAttached("Silent",typeof(bool),typeof(UiSounds),
        new FrameworkPropertyMetadata(false,FrameworkPropertyMetadataOptions.Inherits));
    internal static void SetSilent(DependencyObject element,bool value)=>element.SetValue(SilentProperty,value);
    internal static bool GetSilent(DependencyObject element)=>(bool)element.GetValue(SilentProperty);

    internal static UiSounds? Current {get;private set;}
    private static bool registered;
    private readonly App app;
    private long lastInput=long.MinValue/2;

    internal UiSounds(App app)
    {
        this.app=app;Current=this;
        if(!registered)
        {
            registered=true;
            EventManager.RegisterClassHandler(typeof(ButtonBase),ButtonBase.ClickEvent,new RoutedEventHandler(Clicked),true);
            EventManager.RegisterClassHandler(typeof(MenuItem),MenuItem.ClickEvent,new RoutedEventHandler(Clicked),true);
        }
        InputManager.Current.PostProcessInput+=Input;
    }

    // Why a sound is held back right now, or "" when it may play.
    internal static string Hold(Settings s,string sound,DateTimeOffset now,bool gaming)
    {
        if(!s.UiSoundsEnabled)return "Off";
        if(s.UiSoundVolume<=0)return "Volume";
        if(!UiSoundEvents.Enabled(s,sound))return "Sound";
        if(s.UiSoundFollowQuiet&&NotificationPolicy.Quiet(s,now))return "Quiet";
        if(s.UiSoundPauseGames&&gaming)return "Game";
        return "";
    }

    // A click counts only when it follows a real press within a moment.
    internal static bool FromPerson(long now,long lastInput)=>now-lastInput is >=0 and <=600;

    // The sound a clicked control makes, or null.
    internal static string? SoundFor(object control)=>control switch
    {
        RadioButton=>UiSoundEvents.Click,
        ToggleButton toggle=>toggle.IsChecked==true?UiSoundEvents.ToggleOn:UiSoundEvents.ToggleOff,
        ButtonBase or MenuItem=>UiSoundEvents.Click,
        _=>null
    };

    private bool Gaming=>app.GameForegroundPaused||app.Settings.GameBoostEnabled||app.GameBoost?.Boost.Active==true;

    internal void Play(string sound)
    {
        try
        {
            var s=app.Settings;
            if(Hold(s,sound,DateTimeOffset.Now,Gaming).Length>0)return;
            UiSoundPlayer.Shared.Play(s.UiSoundPack,sound,s.UiSoundVolume);
        }
        catch{/* A sound is never worth an error. */}
    }

    private void Input(object sender,ProcessInputEventArgs e)
    {
        if(e.StagingItem.Input is MouseButtonEventArgs or KeyEventArgs or TouchEventArgs or StylusDownEventArgs)lastInput=Environment.TickCount64;
    }

    private static void Clicked(object sender,RoutedEventArgs e)
    {
        // Click bubbles through parent buttons too; only the button that was pressed speaks.
        if(!ReferenceEquals(sender,e.OriginalSource)||Current is not {} sounds||sender is not DependencyObject control)return;
        if(!sounds.app.Settings.UiSoundsEnabled||GetSilent(control)||!FromPerson(Environment.TickCount64,sounds.lastInput))return;
        if(SoundFor(control) is {} sound)sounds.Play(sound);
    }

    public void Dispose()
    {
        InputManager.Current.PostProcessInput-=Input;
        if(ReferenceEquals(Current,this))Current=null;
        UiSoundPlayer.Shared.Close();
    }
}

// One quiet mixer on the default output. It opens with the first sound and closes after a few seconds
// of silence, so MayBi does not hold the audio device or show up in the volume mixer while idle.
internal sealed class UiSoundPlayer
{
    internal static readonly UiSoundPlayer Shared=new();
    private const int MaxVoices=6;
    private readonly MixingSampleProvider mixer=new(WaveFormat.CreateIeeeFloatWaveFormat(UiSoundSynth.Rate,1)){ReadFully=true};
    private WaveOutEvent? output;
    private DispatcherTimer? idle;
    private string lastSound="";
    private long lastAt;
    internal string? LastError {get;private set;}

    // Volume 0–100. A curve, so the lower half of the slider stays useful.
    internal static float Gain(int volume)=>(float)Math.Pow(Math.Clamp(volume,0,100)/100d,1.6);

    internal float[]? Play(string pack,string sound,int volume)
    {
        float gain=Gain(volume);
        if(gain<=0)return null;
        long now=Environment.TickCount64;
        // The same sound twice within 35 ms is one sound (a double-fired click, a held key).
        if(sound==lastSound&&now-lastAt<35)return null;
        lastSound=sound;lastAt=now;
        var samples=UiSoundSynth.Render(pack,sound);
        if(samples.Length==0||mixer.MixerInputs.Count()>=MaxVoices)return samples;
        try
        {
            mixer.AddMixerInput(new Clip(samples,gain,mixer.WaveFormat));
            if(output==null)
            {
                var opened=new WaveOutEvent{DesiredLatency=80,NumberOfBuffers=3};
                try{opened.Init(new SampleToWaveProvider16(mixer));opened.Play();}
                catch{opened.Dispose();throw;}
                output=opened;LastError=null;
            }
            idle??=new DispatcherTimer(TimeSpan.FromSeconds(6),DispatcherPriority.Background,(_,_)=>Close(),Dispatcher.CurrentDispatcher);
            idle.Stop();idle.Start();
        }
        catch(Exception ex)
        {
            LastError=ex.Message;
            Close();
        }
        return samples;
    }

    internal void Close()
    {
        idle?.Stop();
        var old=output;output=null;
        try{old?.Stop();}catch{}
        try{old?.Dispose();}catch{}
        mixer.RemoveAllMixerInputs();
    }

    // A finished clip reads short, and the mixer then lets it go.
    private sealed class Clip(float[] samples,float gain,WaveFormat format):ISampleProvider
    {
        private int position;
        public WaveFormat WaveFormat=>format;
        public int Read(float[] buffer,int offset,int count)
        {
            int n=Math.Min(count,samples.Length-position);
            for(int i=0;i<n;i++)buffer[offset+i]=samples[position+i]*gain;
            position+=n;
            return n;
        }
    }
}
