using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// The sounds MayBi can make. A setting can switch each one off; Toggle covers both directions.
internal static class UiSoundEvents
{
    internal const string Click="Click",ToggleOn="ToggleOn",ToggleOff="ToggleOff",Notification="Notification",DockLaunch="DockLaunch",DockSwitch="DockSwitch";
    internal static readonly string[] All=[Click,ToggleOn,ToggleOff,Notification,DockLaunch,DockSwitch];
    // The setting that owns each sound.
    internal static string Setting(string sound)=>sound switch
    {
        ToggleOn or ToggleOff=>nameof(Settings.UiSoundToggle),
        Notification=>nameof(Settings.UiSoundNotification),
        DockLaunch=>nameof(Settings.UiSoundDockLaunch),
        DockSwitch=>nameof(Settings.UiSoundDockSwitch),
        _=>nameof(Settings.UiSoundClick)
    };
    internal static bool Enabled(Settings s,string sound)=>sound switch
    {
        ToggleOn or ToggleOff=>s.UiSoundToggle,
        Notification=>s.UiSoundNotification,
        DockLaunch=>s.UiSoundDockLaunch,
        DockSwitch=>s.UiSoundDockSwitch,
        Click=>s.UiSoundClick,
        _=>false
    };
}

internal sealed record UiSoundPack(string Id,string Title,string Description,string Color,double Gain=1);

internal static class UiSoundPacks
{
    internal static readonly UiSoundPack[] All=
    [
        new("Soft","Soft","Rounded taps and a warm two-note chime.","#8FB8FF"),
        new("Glass","Glass","Bright glass taps and a clear little bell.","#7FE6FF"),
        new("Wood","Wood","Short wooden knocks, like a tiny marimba.","#E0A46B"),
        new("Bubble","Bubbles","Playful pops that float upwards.","#FF8AD8"),
        new("Retro","Retro","Bleeps and arpeggios from an old game console.","#9DFF7A",.8),
        new("Whisper","Whisper","Barely there: very quiet, very short ticks.","#C9C2FF",.55)
    ];
    internal static UiSoundPack For(string? id)=>All.FirstOrDefault(pack=>pack.Id==id)??All[0];
}

// Every sound is drawn here from a few tones, so MayBi ships no audio files and owes no licences.
// The result is mono float PCM at 44.1 kHz, peak-normalised per kind of sound so packs feel equally loud.
internal static class UiSoundSynth
{
    internal const int Rate=44100;
    // Clicks stay quieter than notifications.
    internal static double Loudness(string sound)=>sound switch
    {
        UiSoundEvents.Click=>.34,UiSoundEvents.ToggleOn or UiSoundEvents.ToggleOff=>.38,UiSoundEvents.DockSwitch=>.4,UiSoundEvents.DockLaunch=>.48,_=>.56
    };

    internal enum Wave{Sine,Triangle,Square,Bell,Marimba}

    // At and Seconds in seconds. Glide bends the pitch exponentially to GlideTo Hz over the tone.
    // Decay is the exponential fall per second. Noise adds a soft, filtered breath on the attack.
    internal readonly record struct Tone(double At,double Hz,double Seconds,double Gain=1,Wave Shape=Wave.Sine,double Decay=10,double GlideTo=0,double Attack=.003,double Noise=0);

    private static readonly Dictionary<(string,string),float[]> cache=new();
    private static readonly object gate=new();

    internal static float[] Render(string pack,string sound)
    {
        var known=UiSoundPacks.For(pack);
        lock(gate)
        {
            if(cache.TryGetValue((known.Id,sound),out var hit))return hit;
            var samples=Draw(Tones(known.Id,sound),Loudness(sound)*known.Gain,Seed(known.Id+sound));
            cache[(known.Id,sound)]=samples;
            return samples;
        }
    }

    // A fixed seed per sound, so the soft noise in a sound is the same every run.
    private static int Seed(string text){unchecked{int hash=(int)2166136261;foreach(char c in text)hash=(hash^c)*16777619;return hash==0?1:hash;}}

    internal static Tone[] Tones(string pack,string sound)
    {
        bool on=sound!=UiSoundEvents.ToggleOff;
        return (pack,sound) switch
        {
            // Soft: sines with a hint of the octave, warm and round.
            ("Soft",UiSoundEvents.Click)=>[new(0,1180,.05,1,Wave.Sine,75,Noise:.06),new(0,2360,.03,.18,Wave.Sine,110)],
            ("Soft",UiSoundEvents.ToggleOn or UiSoundEvents.ToggleOff)=>[new(0,on?640:900,.08,1,Wave.Sine,32,on?900:610),new(0,on?1280:1800,.05,.12,Wave.Sine,60)],
            ("Soft",UiSoundEvents.Notification)=>[new(0,784,.6,1,Wave.Sine,6),new(0,1568,.4,.2,Wave.Sine,9),new(.12,1046.5,.75,1,Wave.Sine,5),new(.12,2093,.45,.16,Wave.Sine,8)],
            ("Soft",UiSoundEvents.DockLaunch)=>[new(0,420,.2,1,Wave.Sine,11,900,.01),new(.07,1175,.28,.5,Wave.Sine,10)],
            ("Soft",UiSoundEvents.DockSwitch)=>[new(0,880,.07,1,Wave.Sine,42),new(.025,1320,.06,.35,Wave.Sine,50)],

            // Glass: inharmonic partials, like a struck glass.
            ("Glass",UiSoundEvents.Click)=>[new(0,2600,.06,1,Wave.Bell,62)],
            ("Glass",UiSoundEvents.ToggleOn or UiSoundEvents.ToggleOff)=>[new(0,on?1760:2349,.08,1,Wave.Bell,38),new(.045,on?2349:1760,.1,.8,Wave.Bell,34)],
            ("Glass",UiSoundEvents.Notification)=>[new(0,1568,1,1,Wave.Bell,3.6),new(.15,2093,1,.85,Wave.Bell,3.8)],
            ("Glass",UiSoundEvents.DockLaunch)=>[new(0,1319,.35,.8,Wave.Bell,9),new(.05,1760,.35,.8,Wave.Bell,9),new(.1,2349,.45,.9,Wave.Bell,7)],
            ("Glass",UiSoundEvents.DockSwitch)=>[new(0,2093,.14,1,Wave.Bell,28)],

            // Wood: a marimba bar with a short knock on the attack.
            ("Wood",UiSoundEvents.Click)=>[new(0,950,.06,1,Wave.Marimba,55,Noise:.22)],
            ("Wood",UiSoundEvents.ToggleOn or UiSoundEvents.ToggleOff)=>[new(0,on?523:698,.1,1,Wave.Marimba,30,Noise:.12),new(.055,on?698:523,.12,.9,Wave.Marimba,26,Noise:.1)],
            ("Wood",UiSoundEvents.Notification)=>[new(0,523,.5,1,Wave.Marimba,8,Noise:.1),new(.09,659,.5,1,Wave.Marimba,8,Noise:.1),new(.18,784,.6,1,Wave.Marimba,7,Noise:.1)],
            ("Wood",UiSoundEvents.DockLaunch)=>[new(0,392,.3,1,Wave.Marimba,13,Noise:.14),new(.075,587,.36,1,Wave.Marimba,11,Noise:.12)],
            ("Wood",UiSoundEvents.DockSwitch)=>[new(0,660,.09,1,Wave.Marimba,38,Noise:.16)],

            // Bubbles: quick upward glides that pop.
            ("Bubble",UiSoundEvents.Click)=>[new(0,520,.05,1,Wave.Sine,40,1150,.002)],
            ("Bubble",UiSoundEvents.ToggleOn or UiSoundEvents.ToggleOff)=>[new(0,on?420:950,.085,1,Wave.Sine,26,on?1050:400,.002)],
            ("Bubble",UiSoundEvents.Notification)=>[new(0,600,.12,1,Wave.Sine,16,1400,.002),new(.13,820,.16,1,Wave.Sine,14,1900,.002),new(.13,1640,.1,.15,Wave.Sine,22,3800)],
            ("Bubble",UiSoundEvents.DockLaunch)=>[new(0,300,.18,1,Wave.Sine,13,1200,.003),new(.13,900,.12,.7,Wave.Sine,20,1700,.002)],
            ("Bubble",UiSoundEvents.DockSwitch)=>[new(0,700,.06,1,Wave.Sine,42,1350,.002)],

            // Retro: soft square waves and arpeggios.
            ("Retro",UiSoundEvents.Click)=>[new(0,1046.5,.04,1,Wave.Square,22,Attack:.001)],
            ("Retro",UiSoundEvents.ToggleOn or UiSoundEvents.ToggleOff)=>[new(0,on?784:1046.5,.045,1,Wave.Square,12,Attack:.001),new(.045,on?1046.5:784,.06,1,Wave.Square,12,Attack:.001)],
            ("Retro",UiSoundEvents.Notification)=>[new(0,523.25,.07,1,Wave.Square,5,Attack:.001),new(.065,659.25,.07,1,Wave.Square,5,Attack:.001),new(.13,784,.07,1,Wave.Square,5,Attack:.001),new(.195,1046.5,.32,1,Wave.Square,6,Attack:.001)],
            ("Retro",UiSoundEvents.DockLaunch)=>[new(0,262,.16,1,Wave.Square,5,1046.5,.001)],
            ("Retro",UiSoundEvents.DockSwitch)=>[new(0,1568,.045,1,Wave.Square,26,Attack:.001)],

            // Whisper: short, airy and soft.
            ("Whisper",UiSoundEvents.Click)=>[new(0,3100,.02,.6,Wave.Sine,190,Noise:.5)],
            ("Whisper",UiSoundEvents.ToggleOn or UiSoundEvents.ToggleOff)=>[new(0,on?1400:1100,.035,1,Wave.Sine,90,Noise:.15)],
            ("Whisper",UiSoundEvents.Notification)=>[new(0,880,.45,1,Wave.Sine,7,Attack:.012),new(.1,1318.5,.5,.8,Wave.Sine,7,Attack:.012)],
            ("Whisper",UiSoundEvents.DockLaunch)=>[new(0,600,.13,1,Wave.Triangle,18,900,.006)],
            ("Whisper",UiSoundEvents.DockSwitch)=>[new(0,1200,.03,1,Wave.Sine,110,Noise:.2)],
            _=>[]
        };
    }

    internal static float[] Draw(IReadOnlyList<Tone> tones,double peak,int seed=1)
    {
        if(tones.Count==0)return [];
        double end=tones.Max(tone=>tone.At+tone.Seconds);
        var buffer=new double[(int)Math.Ceiling(end*Rate)+1];
        var random=new Random(seed);
        foreach(var tone in tones)
        {
            int start=(int)(tone.At*Rate),length=(int)(tone.Seconds*Rate);
            double phase=0,noise=0;
            double fade=Math.Min(.008,tone.Seconds/3);
            for(int i=0;i<length&&start+i<buffer.Length;i++)
            {
                double t=i/(double)Rate;
                double hz=tone.GlideTo>0?tone.Hz*Math.Pow(tone.GlideTo/tone.Hz,Math.Min(1,t/tone.Seconds)):tone.Hz;
                phase+=2*Math.PI*hz/Rate;
                double envelope=Math.Min(1,t/Math.Max(.0005,tone.Attack))*Math.Exp(-t*tone.Decay);
                double left=tone.Seconds-t;if(left<fade)envelope*=Math.Max(0,left/fade);
                double value=Shape(tone.Shape,phase,t);
                if(tone.Noise>0)
                {
                    // One-pole low-pass on white noise: a soft breath that dies away within ~20 ms.
                    noise+=(random.NextDouble()*2-1-noise)*.35;
                    value+=noise*tone.Noise*Math.Exp(-t*160)*3;
                }
                buffer[start+i]+=value*envelope*tone.Gain;
            }
        }
        double max=buffer.Max(value=>Math.Abs(value));
        double scale=max>0?peak/max:0;
        return buffer.Select(value=>(float)(value*scale)).ToArray();
    }

    private static double Shape(Wave wave,double phase,double t)=>wave switch
    {
        Wave.Triangle=>2/Math.PI*Math.Asin(Math.Sin(phase)),
        // A few odd harmonics: square in character but without harsh aliasing.
        Wave.Square=>Math.Sin(phase)+Math.Sin(3*phase)/3+Math.Sin(5*phase)/5+Math.Sin(7*phase)/7*.6,
        // Struck glass: the classic inharmonic bell ratios, higher partials fading faster.
        Wave.Bell=>Math.Sin(phase)+.42*Math.Sin(2.76*phase)*Math.Exp(-t*6)+.2*Math.Sin(5.4*phase)*Math.Exp(-t*12)+.08*Math.Sin(8.93*phase)*Math.Exp(-t*20),
        // A marimba bar: the fourth-ish overtone rings only for an instant.
        Wave.Marimba=>Math.Sin(phase)+.32*Math.Sin(3.93*phase)*Math.Exp(-t*45)+.1*Math.Sin(9.8*phase)*Math.Exp(-t*90),
        _=>Math.Sin(phase)
    };

    // Bars for drawing a sound: the loudest sample in each slice, 0–1.
    internal static double[] Outline(float[] samples,int bars)
    {
        var result=new double[Math.Max(1,bars)];
        if(samples.Length==0)return result;
        double max=samples.Max(sample=>Math.Abs(sample));if(max<=0)return result;
        for(int bar=0;bar<result.Length;bar++)
        {
            int from=bar*samples.Length/result.Length,to=Math.Max(from+1,(bar+1)*samples.Length/result.Length);
            double peak=0;for(int i=from;i<to&&i<samples.Length;i++)peak=Math.Max(peak,Math.Abs(samples[i]));
            result[bar]=peak/max;
        }
        return result;
    }
}
