using System;
using System.Runtime.InteropServices;

namespace MayBi;
public sealed partial class Settings
{
    public bool PetLiveReactions {get;set;}=true;
    public bool PetRareReactions {get;set;}=true;
    public int PetReactionChance {get;set;}=15;
    public int PetReactionCooldownSeconds {get;set;}=90;
    public string PowerTimerAppearance {get;set;}="Auto";
}
internal enum PetCue { Menu,Search,AppLaunch,Minute,Music,Drag,Idle,Wake,Notification,Stretch,Sneeze,Bubbles,TimerStart,TimerCancel,Jail,CpuPeak,Download,IdlePlay,WindowFocus,WindowMaximized,WindowRestored,TimerPause,TimerResume,TimerFinished,IslandWalk }
internal enum TimerAppearance { Liquid,Spring,Quiet }
internal sealed class PetReactionPolicy
{
    private readonly Func<int,int> random;
    private long nextRare,nextJail,nextWindow;
    internal static bool SparkOnly(PetCue cue)=>cue is PetCue.WindowFocus or PetCue.WindowMaximized or PetCue.WindowRestored or PetCue.TimerPause or PetCue.TimerResume or PetCue.TimerFinished or PetCue.IslandWalk;
    private PetCue? previous;
    internal PetReactionPolicy(Func<int,int>? random=null)=>this.random=random??Random.Shared.Next;
    internal static bool Rare(PetCue cue)=>cue is PetCue.Stretch or PetCue.Sneeze or PetCue.Bubbles or PetCue.Jail or PetCue.CpuPeak or PetCue.Download or PetCue.IdlePlay or PetCue.IslandWalk;
    internal bool Accept(PetCue cue,long now,Settings settings,bool allowed)
    {
        if(!allowed||!settings.PetLiveReactions)return false;
        if(SparkOnly(cue)&&settings.PetCharacter!="Spark")return false;
        if(cue is PetCue.WindowFocus or PetCue.WindowMaximized or PetCue.WindowRestored){if(now<nextWindow)return false;nextWindow=now+12000;}
        if(!Rare(cue))return true;
        if(cue==PetCue.Jail&&now<nextJail)return false;
        if(!settings.PetRareReactions||now<nextRare||previous==cue)return false;
        if(random(100)>=Math.Clamp(settings.PetReactionChance,0,100))return false;
        if(cue==PetCue.Jail)nextJail=now+600000;
        nextRare=now+Math.Clamp(settings.PetReactionCooldownSeconds,10,600)*1000L;previous=cue;return true;
    }
}
internal sealed class PetEventSampler
{
    private bool cpuHigh,idlePlaySeen;
    internal System.Collections.Generic.IReadOnlyList<PetCue> SampleDesktopSignals(double cpuPercent,double idleSeconds)
    {
        var cues=new System.Collections.Generic.List<PetCue>();
        if(double.IsFinite(cpuPercent))
        {if(cpuPercent>=85&&!cpuHigh){cpuHigh=true;cues.Add(PetCue.CpuPeak);}else if(cpuPercent<65)cpuHigh=false;}
        if(idleSeconds>=300&&!idlePlaySeen){idlePlaySeen=true;cues.Add(PetCue.IdlePlay);}
        if(idleSeconds<2)idlePlaySeen=false;
        return cues;
    }
    private int minute=-1;
    private string? track;
    private bool playing,idleSeen,sneezeSeen,bubblesSeen;
    private double longestIdle;
    internal System.Collections.Generic.IReadOnlyList<PetCue> Sample(DateTime now,string title,bool isPlaying,double idleSeconds)
    {
        var cues=new System.Collections.Generic.List<PetCue>();
        if(isPlaying&&(!playing||track!=title))cues.Add(PetCue.Music);playing=isPlaying;track=title;
        int next=now.Hour*60+now.Minute;if(minute>=0&&minute!=next){if(idleSeconds<120)cues.Add(PetCue.Jail);cues.Add(PetCue.Minute);}minute=next;
        longestIdle=Math.Max(longestIdle,idleSeconds);
        if(idleSeconds>=45&&!sneezeSeen){sneezeSeen=true;if(idleSeconds<46)cues.Add(PetCue.Sneeze);}
        if(idleSeconds>=90&&!bubblesSeen){bubblesSeen=true;if(idleSeconds<91)cues.Add(PetCue.Bubbles);}
        if(idleSeconds<2){sneezeSeen=bubblesSeen=false;}
        if(idleSeconds>=120&&!idleSeen){idleSeen=true;cues.Add(PetCue.Idle);}
        else if(idleSeconds<2&&idleSeen){idleSeen=false;cues.Add(longestIdle>=300?PetCue.Stretch:PetCue.Wake);longestIdle=0;}
        return cues;
    }
}
internal static class PetIdleInput
{
    [StructLayout(LayoutKind.Sequential)]private struct LastInput{internal uint Size,Time;}
    [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)]private static extern bool GetLastInputInfo(ref LastInput input);
    internal static double Seconds()
    {
        var input=new LastInput{Size=8};if(!GetLastInputInfo(ref input))return 0;
        uint elapsed=unchecked((uint)Environment.TickCount64-input.Time);return elapsed>86400000?0:elapsed/1000d;
    }
}
public sealed partial class App
{
    internal event Action<PetCue>? PetReaction;
    internal void PetEvent(PetCue cue){try{PetReaction?.Invoke(cue);}catch(Exception ex){Store?.Log(ex);}}
    internal void InterruptPetReaction()=>overlay?.InterruptPetReaction();
}

internal sealed class PetMoveBurst
{
    private long last=-10000;private int count;
    internal bool Complete(long now,bool moved){if(!moved)return false;count=now-last<=5000?count+1:1;last=now;if(count<3)return false;count=0;return true;}
}
