using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MayBi;

// One thing the person has to do (update the service, install an update, ...).
// Id is stable per situation (for example "update:2.26.8"), so hiding it hides only that situation.
internal sealed record ActionHint(string Id,string Icon,string Title,string Detail,string Button,Action Run,int Priority=50,bool KeepOpen=false,
    string Working="",string WorkingDetail="",string Failed="");
// KeepOpen: the card stays after the button is pressed and shows Working until Finish is called (for slow actions such as
// an administrator prompt). Failed is the title when that action did not work.

// The shared "action needed" queue behind Spark's "!" badge and the card that slides out of the island.
// Features call Update(id, hint) when a situation starts and Update(id, null) when it is solved.
// UI thread only. A hint can be snoozed for a while or hidden for good (remembered between runs).
internal sealed class ActionHints
{
    private readonly Dictionary<string,ActionHint> active=new(StringComparer.Ordinal);
    private readonly Dictionary<string,DateTimeOffset> snoozed=new(StringComparer.Ordinal);
    private readonly Dictionary<string,DateTimeOffset> busy=new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> failed=new(StringComparer.Ordinal);
    private readonly HashSet<string> hidden=new(StringComparer.Ordinal);
    private readonly string? hiddenPath;
    private IReadOnlyList<ActionHint> visible=Array.Empty<ActionHint>();
    internal static readonly TimeSpan BusyTime=TimeSpan.FromMinutes(4);
    internal event Action? Changed;
    internal ActionHints(string? hiddenPath=null)
    {
        this.hiddenPath=hiddenPath;
        try{if(hiddenPath!=null&&File.Exists(hiddenPath))foreach(var line in File.ReadAllLines(hiddenPath).Take(500))if(line.Length is >0 and <200)hidden.Add(line);}
        catch(Exception error)when(error is IOException or UnauthorizedAccessException){hidden.Clear();}
    }
    // Hints that should be shown right now: not hidden, not snoozed, most important first.
    internal IReadOnlyList<ActionHint> Visible=>visible;
    internal int Count=>visible.Count;
    internal bool IsBusy(string id)=>busy.ContainsKey(id);
    // Why the last try did not work, or null.
    internal string? Failure(string id)=>failed.GetValueOrDefault(id);
    internal void Update(string id,ActionHint? hint)
    {
        if(hint==null){if(active.Remove(id)){snoozed.Remove(id);busy.Remove(id);failed.Remove(id);Rebuild();}return;}
        if(hint.Id!=id)throw new ArgumentException("The hint id must match.",nameof(id));
        if(active.TryGetValue(id,out var old)&&old.Icon==hint.Icon&&old.Title==hint.Title&&old.Detail==hint.Detail&&old.Button==hint.Button&&old.Priority==hint.Priority&&old.KeepOpen==hint.KeepOpen&&old.Working==hint.Working&&old.WorkingDetail==hint.WorkingDetail&&old.Failed==hint.Failed){active[id]=hint;return;}
        active[id]=hint;Rebuild();
    }
    internal void Snooze(string id,TimeSpan time){snoozed[id]=DateTimeOffset.UtcNow+time;Rebuild();}
    internal void Hide(string id)
    {
        if(hidden.Add(id))SaveHidden();
        Rebuild();
    }
    // Runs the hint's action. A KeepOpen hint is "busy" until Finish, so a second click does nothing.
    internal void Run(string id)
    {
        if(!active.TryGetValue(id,out var hint)||busy.ContainsKey(id))return;
        failed.Remove(id);if(hint.KeepOpen){busy[id]=DateTimeOffset.UtcNow+BusyTime;Raise();}
        try{hint.Run();}catch(Exception){if(busy.Remove(id))Raise();throw;}
    }
    // The slow action ended; error says why it did not work.
    internal void Finish(string id,string? error=null)
    {
        bool changed=busy.Remove(id);
        if(error!=null&&active.ContainsKey(id)){failed[id]=error;changed=true;}
        if(changed)Raise();
    }
    internal void ForgetFailure(string id){if(failed.Remove(id))Raise();}
    // Called about once a second: wakes snoozed hints and ends a busy state that was never finished.
    internal void Tick(DateTimeOffset now)
    {
        if(snoozed.Count==0&&busy.Count==0)return;
        bool changed=false;
        foreach(var id in snoozed.Where(p=>p.Value<=now).Select(p=>p.Key).ToArray()){snoozed.Remove(id);changed=true;}
        foreach(var id in busy.Where(p=>p.Value<=now).Select(p=>p.Key).ToArray()){busy.Remove(id);changed=true;}
        if(changed)Rebuild();
    }
    private void Rebuild()
    {
        var now=DateTimeOffset.UtcNow;
        visible=active.Values.Where(h=>!hidden.Contains(h.Id)&&!(snoozed.TryGetValue(h.Id,out var until)&&until>now)).OrderBy(h=>h.Priority).ThenBy(h=>h.Id,StringComparer.Ordinal).ToArray();
        Raise();
    }
    private void Raise(){try{Changed?.Invoke();}catch(Exception){/* A broken listener must not break the queue. */}}
    private void SaveHidden()
    {
        if(hiddenPath==null)return;
        try{File.WriteAllLines(hiddenPath,hidden.OrderBy(i=>i,StringComparer.Ordinal).TakeLast(500));}
        catch(Exception error)when(error is IOException or UnauthorizedAccessException){/* Not remembering is harmless. */}
    }
}
