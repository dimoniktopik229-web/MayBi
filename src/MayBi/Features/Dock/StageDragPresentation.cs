using System;
using System.Threading.Tasks;

namespace MayBi;

// What follows the pointer while a Stage card is dragged: a simple picture at once, and the live one as soon
// as its own thread has it on the screen. The interface waits for neither, and nothing outlives the gesture.
internal sealed class StageDragPresentation:IDisposable
{
    private readonly Task<bool>? ready;
    private IDisposable? live;
    private Action? endSimple;
    private bool disposed;
    // "post" brings the change back to the thread that owns this object.
    internal StageDragPresentation(IDisposable? live,Task<bool>? ready,Action<Action> post)
    {
        this.live=live;this.ready=ready;
        ready?.ContinueWith(_=>post(Change),TaskScheduler.Default);
    }
    internal bool Live=>live!=null&&ready is {IsCompletedSuccessfully:true,Result:true};
    // "start" returns what takes the picture away again, or null when it could not be shown.
    internal void ShowSimple(Func<Action?> start){if(!disposed&&!Live)endSimple=start();}
    private void Change()
    {
        if(disposed)return;
        // The live picture is already there, on the same spot, so taking the simple one away leaves no gap.
        if(Live){endSimple?.Invoke();endSimple=null;}
        else{live?.Dispose();live=null;}
    }
    public void Dispose()
    {
        if(disposed)return;disposed=true;
        live?.Dispose();live=null;endSimple?.Invoke();endSimple=null;
    }
}
