using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace MayBi;

// Copy, move and delete operations of Windows Explorer run in the shell's progress dialog
// ("OperationStatusWindow"). Each running operation is a tile with stable automation ids
// (eltTile1…, eltSummary, eltRateChart_New, eltItemName, eltTimeRemaining, eltItemsRemaining),
// so the island reads that dialog through UI Automation instead of injecting into Explorer.
internal sealed class ExplorerFileOperations : IDisposable
{
    internal const string DialogClass="OperationStatusWindow";
    private const uint ObjectCreate=0x8000,ObjectDestroy=0x8001,ObjectShow=0x8002,ObjectHide=0x8003,OutOfContext=0;
    private static readonly TimeSpan unreadableGrace=TimeSpan.FromSeconds(4);
    private readonly Dictionary<IntPtr,Dialog> dialogs=new();
    private readonly Dictionary<string,SpeedMeter> meters=new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<IntPtr,byte> known=new();
    private readonly ConcurrentQueue<IntPtr> closed=new();
    private readonly WinEventProc callback;
    private readonly Action? wake;
    private IntPtr hook;
    private int generation;
    private Task<(IntPtr Handle,Dialog Dialog,List<Tile> Tiles)[]>? read;
    private DateTimeOffset readAt;

    private sealed class Dialog(string prefix)
    {
        internal readonly ProgressOperation Placeholder=new(prefix+"window",ProgressSource.Copy,Localization.Text("Files"),null,0,null,0,null,"Copying");
        internal readonly Dictionary<string,Sample> Samples=new(StringComparer.Ordinal);
        internal ProgressOperation[] View=Array.Empty<ProgressOperation>();
        internal DateTimeOffset? UnreadableSince;
        internal string Prefix=>prefix;
    }
    private sealed record Sample(ProgressOperation Operation,double Highest,DateTimeOffset Changed,bool Retired,DateTimeOffset? UnreadableSince=null);

    // Configure constructs and disposes this hook on the dispatcher that pumps its out-of-context events.
    internal ExplorerFileOperations(Action? wake=null)
    {
        this.wake=wake;callback=WindowEvent;
        if(wake!=null)hook=SetWinEventHook(ObjectCreate,ObjectHide,IntPtr.Zero,callback,0,0,OutOfContext);
    }

    internal sealed record Tile(string Id,string Caption,string Start,string Summary,string Rate,string Item,string First,string Second,string TimeRemaining,string ItemsRemaining,bool Paused=false)
    {
        internal double? Fraction=>ProgressText.ParsePercent(Summary)??ProgressText.ParsePercent(Caption);
    }

    internal int Delay(DateTimeOffset now,int interval,int fallback)
        =>dialogs.Count==0?(hook==IntPtr.Zero?fallback:Timeout.Infinite):read!=null?interval:Math.Max(1,interval-(int)(now-readAt).TotalMilliseconds);

    internal ProgressOperation[] Poll(DateTimeOffset now,int interval)
    {
        var windows=Dialogs();
        var result=new List<ProgressOperation>();
        while(closed.TryDequeue(out var hidden))result.AddRange(CloseDialog(hidden));
        foreach(var gone in dialogs.Keys.Where(handle=>!windows.Contains(handle)).ToArray())
        {
            known.TryRemove(gone,out _);result.AddRange(CloseDialog(gone));
        }
        foreach(var handle in windows)
        {
            known.TryAdd(handle,0);
            if(!dialogs.ContainsKey(handle))UpdateDialog(handle,Array.Empty<Tile>(),now);
        }
        var updated=new HashSet<IntPtr>();
        if(read is {IsCompleted:true} ready)
        {
            read=null;
            if(ready.IsCompletedSuccessfully)foreach(var sample in ready.Result)
            {
                if(!dialogs.TryGetValue(sample.Handle,out var dialog)||dialog!=sample.Dialog)continue;
                result.AddRange(UpdateDialog(sample.Handle,sample.Tiles,now));
                updated.Add(sample.Handle);
            }
            else _=ready.Exception;
        }
        foreach(var entry in dialogs)
        {
            if(updated.Contains(entry.Key))continue;
            var dialog=entry.Value;
            bool unreadable=dialog.UnreadableSince is {} since&&now-since>=unreadableGrace||read!=null&&now-readAt>=unreadableGrace;
            if(unreadable&&dialog.Samples.Values.Any(s=>!s.Retired))
                dialog.View=new[]{dialog.Placeholder};
            result.AddRange(dialog.View);
        }
        if(read==null&&dialogs.Count>0&&(now-readAt).TotalMilliseconds>=interval)
        {
            readAt=now;var batch=dialogs.ToArray();
            // UIA can block on a busy shell. Publish the native window snapshot without waiting for it.
            read=Task.Run(()=>batch.Select(p=>(p.Key,p.Value,ReadTiles(p.Key))).ToArray());
            if(wake!=null)_=read.ContinueWith(_=>wake(),TaskScheduler.Default);
        }
        return result.ToArray();
    }

    internal ProgressOperation[] CloseDialog(IntPtr handle)
    {
        if(!dialogs.Remove(handle,out var dialog))return Array.Empty<ProgressOperation>();
        foreach(string id in dialog.Samples.Keys)meters.Remove(id);
        var live=dialog.Samples.Values.Where(s=>!s.Retired).ToArray();
        if(live.Length==0)return dialog.Samples.Count==0?new[]{End(dialog.Placeholder,false)}:Array.Empty<ProgressOperation>();
        return live.Select(s=>End(s.Operation,s.Highest>=.90)).ToArray();
    }
    private static ProgressOperation End(ProgressOperation operation,bool complete)
        =>operation with{State=complete?ProgressOperationState.Completed:ProgressOperationState.Cancelled};
    private static bool Readable(Tile tile)=>tile.Fraction!=null||tile.Paused||
        !string.IsNullOrWhiteSpace(tile.Item+tile.First+tile.Second+tile.Rate+tile.ItemsRemaining);

    internal ProgressOperation[] UpdateDialog(IntPtr handle,IReadOnlyList<Tile> tiles,DateTimeOffset now)
    {
        if(!dialogs.TryGetValue(handle,out var dialog))
            dialogs[handle]=dialog=new("copy:"+handle+":"+ ++generation+":");
        if(!tiles.Any(Readable))
        {
            dialog.UnreadableSince??=now;
            if(dialog.Samples.Count==0||now-dialog.UnreadableSince>=unreadableGrace&&dialog.Samples.Values.Any(s=>!s.Retired))
                dialog.View=new[]{dialog.Placeholder};
            return dialog.View;
        }
        dialog.UnreadableSince=null;
        var result=new List<ProgressOperation>();
        var ended=new List<ProgressOperation>();
        var ids=tiles.Select(t=>dialog.Prefix+t.Id).ToHashSet(StringComparer.Ordinal);
        foreach(var id in dialog.Samples.Keys.Where(id=>!ids.Contains(id)).ToArray())
        {
            var gone=dialog.Samples[id];dialog.Samples.Remove(id);
            meters.Remove(id);
            if(!gone.Retired)ended.Add(End(gone.Operation,gone.Highest>=ProgressActivities.FinishFraction));
        }
        foreach(var tile in tiles)
        {
            string id=dialog.Prefix+tile.Id;
            dialog.Samples.TryGetValue(id,out var previous);
            if(!Readable(tile)&&previous!=null)
            {
                if(previous.Retired)continue;
                var since=previous.UnreadableSince??now;dialog.Samples[id]=previous with{UnreadableSince=since};
                result.Add(now-since<unreadableGrace?previous.Operation:dialog.Placeholder with{Id=id});
                continue;
            }
            var operation=FromTile(id,tile,now);
            bool unchanged=previous!=null&&previous.Operation.Fraction==operation.Fraction&&previous.Operation.Paused==operation.Paused;
            if(unchanged&&previous!.Retired)continue;
            var changed=unchanged?previous!.Changed:now;
            bool retired=!operation.Paused&&operation.Fraction is >=ProgressActivities.FinishFraction&&now-changed>=TimeSpan.FromSeconds(8);
            dialog.Samples[id]=new(operation,Math.Max(previous?.Highest??0,operation.Fraction??0),changed,retired);
            if(retired){meters.Remove(id);ended.Add(End(operation,true));}else result.Add(operation);
        }
        dialog.View=result.ToArray();return ended.Count==0?dialog.View:result.Concat(ended).ToArray();
    }

    internal static string Verb(string start)
    {
        string text=start.ToLowerInvariant();
        if(text.Contains("перемещ")||text.Contains("moving"))return "Moving";
        if(text.Contains("удал")||text.Contains("delet")||text.Contains("recycl"))return "Deleting";
        return "Copying";
    }
    internal ProgressOperation FromTile(string id,Tile tile,DateTimeOffset now)
    {
        double? fraction=tile.Fraction;
        // "1 (8,67 ГБ)": the bytes still to transfer give the total together with the percentage.
        long? remaining=ProgressText.ParseBytes(tile.ItemsRemaining) is double bytes?(long)bytes:null;
        long? total=null;long done=0;
        if(remaining is long left&&fraction is double f&&f<.995){total=(long)(left/(1-f));done=Math.Max(0,total.Value-left);}
        double rate=ProgressText.ParseRate(tile.Rate)??0;
        if(rate<=0&&total.HasValue){if(!meters.TryGetValue(id,out var meter))meters[id]=meter=new();meter.Push(done,now);rate=meter.Current(now);}
        string name=tile.Item.Length>0?tile.Item:tile.First.Length>0&&tile.Second.Length>0?tile.First+" → "+tile.Second:Localization.Text("Files");
        // Explorer's own estimate is already localized; it is "estimating…" until it has a value.
        string? eta=tile.TimeRemaining.Length>0&&!tile.TimeRemaining.Contains("...")&&!tile.TimeRemaining.Contains("…")?tile.TimeRemaining:null;
        return new(id,ProgressSource.Copy,name,fraction,done,total,rate,rate>1&&remaining is long r?r/rate:null,Verb(tile.Start),eta,Paused:tile.Paused);
    }

    private static List<IntPtr> Dialogs()
    {
        var found=new List<IntPtr>();IntPtr child=IntPtr.Zero;
        while(found.Count<8)
        {
            child=FindWindowEx(IntPtr.Zero,child,DialogClass,null);if(child==IntPtr.Zero)break;
            if(Native.IsWindowVisible(child))found.Add(child);
        }
        return found;
    }
    internal static List<Tile> ReadTiles(IntPtr handle)
    {
        var tiles=new List<Tile>();
        try
        {
            var root=AutomationElement.FromHandle(handle);
            var condition=new PropertyCondition(AutomationElement.ClassNameProperty,"OperationTileDialog");
            // Everything that is read travels with the search that finds it, instead of one trip to
            // Explorer for each property of each element.
            var cache=new CacheRequest();
            foreach(var property in new[]{AutomationElement.AutomationIdProperty,AutomationElement.NameProperty,AutomationElement.ControlTypeProperty,AutomationElement.IsOffscreenProperty})
                cache.Add(property);
            using var cached=cache.Activate();
            foreach(AutomationElement tile in root.FindAll(TreeScope.Descendants,condition))
            {
                var parts=new Dictionary<string,string>(StringComparer.Ordinal);
                bool paused=false;
                foreach(AutomationElement element in tile.FindAll(TreeScope.Descendants,Condition.TrueCondition))
                {
                    var current=element.Cached;string id=current.AutomationId,name=current.Name??"";
                    if(id.Length>0)parts.TryAdd(id,name);
                    if(!paused&&current.ControlType==ControlType.Button&&!current.IsOffscreen)
                        paused=id is "eltResume" or "eltResumeButton"||name is "Resume" or "Продолжить" or "Возобновить" or "Продолжить копирование"||
                            name.StartsWith("Resume ",StringComparison.OrdinalIgnoreCase);
                }
                string Part(string key)=>parts.GetValueOrDefault(key)??"";
                var info=tile.Cached;
                string caption=info.Name??"",summary=Part("eltSummary"),start=Part("eltStartText"),remaining=Part("eltTimeRemaining");
                paused|=IsPaused(caption)||IsPaused(summary)||IsPaused(start)||IsPaused(remaining);
                tiles.Add(new(info.AutomationId.Length>0?info.AutomationId:"tile"+tiles.Count,caption,start,summary,parts.FirstOrDefault(p=>p.Key.StartsWith("eltRateChart",StringComparison.Ordinal)).Value??"",
                    Part("eltItemName"),Part("eltFirstLocation"),Part("eltSecondLocation"),remaining,Part("eltItemsRemaining"),paused));
            }
        }
        catch(Exception ex)when(ex is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException or TimeoutException){tiles.Clear();}
        return tiles;
    }
    private static bool IsPaused(string text)=>text.Contains("paused",StringComparison.OrdinalIgnoreCase)||text.Contains("приостановлен",StringComparison.OrdinalIgnoreCase);
    private unsafe void WindowEvent(IntPtr source,uint kind,IntPtr hwnd,int objectId,int childId,uint thread,uint time)
    {
        if(hwnd==IntPtr.Zero||objectId!=0||childId!=0)return;
        if(kind is ObjectDestroy or ObjectHide)
        {
            if(!known.TryRemove(hwnd,out _))return;
            closed.Enqueue(hwnd);wake?.Invoke();return;
        }
        if(!known.ContainsKey(hwnd))
        {
            const int capacity=32;
            char* name=stackalloc char[capacity];
            int length=GetClassName(hwnd,name,capacity);
            if(length!=DialogClass.Length||!new ReadOnlySpan<char>(name,length).SequenceEqual(DialogClass.AsSpan()))return;
            known.TryAdd(hwnd,0);
        }
        wake?.Invoke();
    }
    public void Dispose(){if(hook!=IntPtr.Zero){UnhookWinEvent(hook);hook=IntPtr.Zero;}}
    private delegate void WinEventProc(IntPtr source,uint kind,IntPtr hwnd,int objectId,int childId,uint thread,uint time);
    [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,WinEventProc callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll",EntryPoint="GetClassNameW",ExactSpelling=true)] private static extern unsafe int GetClassName(IntPtr hwnd,char* name,int capacity);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string className,string? title);
}
