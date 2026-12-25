using System;
using System.Threading;

namespace MayBi;

// The window of setup has normal rights, the copy that writes to Program Files has administrator rights. The second tells
// the first where it is through two events that the window made: nothing is written to disk and no text is passed.
internal sealed class InstallSteps:IDisposable
{
    internal const string Argument="--setup-steps";
    private readonly Action<int> changed;
    private readonly EventWaitHandle[] reached;
    private int shown;
    internal string Id {get;}=Guid.NewGuid().ToString("N");

    internal InstallSteps(Action<int> changed)
    {
        this.changed=changed;reached=[new(false,EventResetMode.ManualReset,Name(Id,2)),new(false,EventResetMode.ManualReset,Name(Id,3))];
    }
    internal void Read()
    {
        for(int step=3;step>1;step--)
            if(step>shown&&reached[step-2].WaitOne(0)){shown=step;changed(step);return;}
    }
    public void Dispose(){foreach(var step in reached)step.Dispose();}
    private static string Name(string id,int step)=>"Local\\MayBi.Setup."+id+"."+step;

    // For the copy with administrator rights. Without a window that listens it reports to nobody.
    internal static Action<int>? Reporter(string[] args)
    {
        int index=Array.IndexOf(args,Argument);
        if(index<0||index+1>=args.Length||!Guid.TryParseExact(args[index+1],"N",out var id))return null;
        return step=>{if(step is 2 or 3&&EventWaitHandle.TryOpenExisting(Name(id.ToString("N"),step),out var reached))using(reached)reached.Set();};
    }
}
