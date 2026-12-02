using System;

namespace MayBi;

internal enum PowerReactionPack { Legacy, Sleepy, Spring, Ninja }

// Presentation choices belong to the timer session, never to a window or render frame.
internal sealed class PowerReactionSession
{
    private readonly Func<int,int> random;
    internal long Id {get;private set;}
    internal PowerReactionPack Pack {get;private set;}
    internal TimerAppearance Appearance {get;private set;}
    internal DateTimeOffset? SceneAt {get;private set;}
    internal bool SceneConsumed {get;private set;}
    internal PetRareScene RareScene {get;private set;}
    internal PowerReactionSession(Func<int,int>? random=null)=>this.random=random??Random.Shared.Next;
    internal void Begin(TimeSpan duration,DateTimeOffset now,string appearance="Auto",int rareChance=15)
    {
        Id++;Pack=(PowerReactionPack)random(4);SceneConsumed=false;
        SceneAt=duration.TotalSeconds>120&&random(100)<Math.Clamp(rareChance,0,100)?now.AddSeconds(20):null;
        Appearance=Enum.TryParse<TimerAppearance>(appearance,out var selected)?selected:(TimerAppearance)random(3);
        RareScene=(PetRareScene)random(3);
    }
    internal bool TakeScene(DateTimeOffset now,DateTimeOffset? due,bool allowed)
    {
        if(SceneConsumed||SceneAt is not DateTimeOffset at||due is not DateTimeOffset end||!allowed||now<at||(end-now).TotalSeconds<=30)return false;
        SceneConsumed=true;return true;
    }
    internal void Clear(){SceneAt=null;SceneConsumed=true;}
}
