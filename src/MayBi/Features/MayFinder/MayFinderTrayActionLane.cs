using System;
using System.Threading.Tasks;

namespace MayBi;

// A provider timeout ends the gesture, but cannot cancel an in-process UIA call.
// Keep at most one worker per lane until it really returns. Independent lanes
// prevent a stalled optional provider from disabling genuine captured contexts.
internal sealed class MayFinderTrayActionLane
{
    private readonly object gate=new();
    private Task<bool>? active;

    internal async Task<bool> Run(long deadline,Func<Task<bool>> action)
    {
        Task<bool> operation;
        lock(gate)
        {
            if(Environment.TickCount64>=deadline || active is {IsCompleted:false})return false;
            active=operation=Task.Run(async()=>
            {
                if(Environment.TickCount64>=deadline)return false;
                try{return await action().ConfigureAwait(false);}
                catch{return false;}
            });
        }
        try
        {
            long remaining=deadline-Environment.TickCount64;
            return remaining>0&&await operation.WaitAsync(TimeSpan.FromMilliseconds(remaining)).ConfigureAwait(false);
        }
        catch(TimeoutException){return false;}
        finally{lock(gate){if(ReferenceEquals(active,operation)&&operation.IsCompleted)active=null;}}
    }
}
