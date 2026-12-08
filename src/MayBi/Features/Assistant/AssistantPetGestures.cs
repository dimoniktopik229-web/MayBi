using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MayBi;
internal sealed partial class AssistantOrb
{
    internal int EventReactions {get;private set;}
    internal PetCue? LastCue {get;private set;}
    internal bool TimerFinishSceneActive=>sceneCue==PetCue.TimerFinished&&SceneProgress<1;
    internal void PlayPetCue(PetCue cue)
    {
        if(PetReactionPolicy.SparkOnly(cue)&&Character!="Spark")return;
        bool desktop=cue is PetCue.CpuPeak or PetCue.Download or PetCue.IdlePlay;
        if(desktop?!CanPlayDesktopCue:!CanPlayCountdownScene)return;
        EventReactions++;LastCue=cue;
        if(desktop){StartPetScene(cue,null,null,2600);return;}
        StartPetScene(cue,null,null,cue==PetCue.IslandWalk?8200:cue==PetCue.TimerFinished?2400:cue==PetCue.Jail?4400:cue==PetCue.TimerStart?2600:cue==PetCue.Drag?2400:cue is PetCue.Idle or PetCue.Stretch?2200:cue==PetCue.Music?1800:1400);
    }
}
