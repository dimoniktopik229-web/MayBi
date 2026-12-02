namespace MayBi;

// A Clock update is also the fallback for values that Windows can change
// without sending us a service notification (audio audits and power status).
internal static class OverlayUpdatePolicy
{
    internal static bool Clock(RuntimeChange change)=>(change&(RuntimeChange.Clock|RuntimeChange.Settings))!=0;
    internal static bool Audio(RuntimeChange change)=>(change&(RuntimeChange.Clock|RuntimeChange.Audio|RuntimeChange.Settings))!=0;
    internal static bool Media(RuntimeChange change)=>(change&(RuntimeChange.Media|RuntimeChange.Settings))!=0;
    internal static bool Timeline(RuntimeChange change)=>Clock(change)||Media(change);
    internal static bool Power(RuntimeChange change)=>Clock(change)||(change&RuntimeChange.System)!=0;
    internal static bool Monitor(RuntimeChange change)=>Power(change);
    internal static bool Mixer(RuntimeChange change)=>Audio(change);
    internal static bool Peek(RuntimeChange change,string page)=>change switch
    {
        RuntimeChange.Productivity=>page is "files" or "notes" or "clips" or "tasks",
        RuntimeChange.Calendar=>page=="calendar",
        RuntimeChange.Audio=>page is "media" or "volume",
        _=>true
    };
    // The feedback visuals already animate independently. The 80 ms timer is
    // just a visibility/expiry watcher, not another application refresh clock.
    internal static bool FeedbackAudioChanged(bool available,bool seen,float volume,float lastVolume,bool muted,bool lastMuted,string device,string lastDevice)
        =>available && (!seen || volume!=lastVolume || muted!=lastMuted || device!=lastDevice);
    internal static bool FeedbackTickNeedsUpdate(bool visible,bool audioChanged)=>!visible || audioChanged;
}
