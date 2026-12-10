using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace MayBi;

// Copy, move and delete operations of Windows Explorer run in the shell's progress dialog
// ("OperationStatusWindow"). Each running operation is a tile with stable automation ids
// (eltTile1…, eltSummary, eltRateChart_New, eltItemName, eltTimeRemaining, eltItemsRemaining),
// so the island reads that dialog through UI Automation instead of injecting into Explorer.
internal sealed class ExplorerFileOperations
{
    internal const string DialogClass="OperationStatusWindow";
    private readonly Dictionary<string,SpeedMeter> meters=new(StringComparer.Ordinal);
    private readonly Dictionary<IntPtr,ProgressOperation[]> dialogs=new();
    private readonly Dictionary<string,(double? Fraction,DateTimeOffset Changed)> samples=new(StringComparer.Ordinal);
    internal bool Active {get;private set;}

    internal sealed record Tile(string Id,string Caption,string Start,string Summary,string Rate,string Item,string First,string Second,string TimeRemaining,string ItemsRemaining)
    {
        internal double? Fraction=>ProgressText.ParsePercent(Summary)??ProgressText.ParsePercent(Caption);
    }

    internal ProgressOperation[] Poll(DateTimeOffset now)
    {
        var windows=Dialogs();
        foreach(var gone in dialogs.Keys.Where(handle=>!windows.Contains(handle)).ToArray())
        {
            dialogs.Remove(gone);
            foreach(var id in samples.Keys.Where(id=>id.StartsWith("copy:"+gone+":",StringComparison.Ordinal)).ToArray())samples.Remove(id);
        }
        var result=new List<ProgressOperation>();
        foreach(var handle in windows)result.AddRange(UpdateDialog(handle,ReadTiles(handle),now));
        foreach(var id in meters.Keys.Where(id=>result.All(r=>r.Id!=id)).ToArray())meters.Remove(id);
        Active=result.Count>0;return result.ToArray();
    }

    internal ProgressOperation[] UpdateDialog(IntPtr handle,IReadOnlyList<Tile> tiles,DateTimeOffset now)
    {
        if(tiles.Count==0||tiles.Any(t=>t.Fraction==null&&
            string.IsNullOrWhiteSpace(t.Item+t.First+t.Second+t.Rate+t.ItemsRemaining)))
            return dialogs.GetValueOrDefault(handle)??Array.Empty<ProgressOperation>();
        string prefix="copy:"+handle+":";
        var ids=tiles.Select(t=>prefix+t.Id).ToHashSet(StringComparer.Ordinal);
        foreach(var id in samples.Keys.Where(id=>id.StartsWith(prefix,StringComparison.Ordinal)&&!ids.Contains(id)).ToArray())samples.Remove(id);
        var result=new List<ProgressOperation>();
        foreach(var tile in tiles)
        {
            string id=prefix+tile.Id;
            double? fraction=tile.Fraction;
            if(!samples.TryGetValue(id,out var sample)||sample.Fraction!=fraction)samples[id]=sample=(fraction,now);
            if(fraction is >=ProgressActivities.FinishFraction&&now-sample.Changed>=TimeSpan.FromSeconds(8))continue;
            result.Add(FromTile(id,tile,now));
        }
        return dialogs[handle]=result.ToArray();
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
        return new(id,ProgressSource.Copy,name,fraction,done,total,rate,rate>1&&remaining is long r?r/rate:null,Verb(tile.Start),eta);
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
    private static List<Tile> ReadTiles(IntPtr handle)
    {
        var tiles=new List<Tile>();
        try
        {
            var root=AutomationElement.FromHandle(handle);
            var condition=new PropertyCondition(AutomationElement.ClassNameProperty,"OperationTileDialog");
            foreach(AutomationElement tile in root.FindAll(TreeScope.Descendants,condition))
            {
                var parts=new Dictionary<string,string>(StringComparer.Ordinal);
                foreach(AutomationElement element in tile.FindAll(TreeScope.Descendants,Condition.TrueCondition))
                {
                    var current=element.Current;if(current.AutomationId.Length>0&&!parts.ContainsKey(current.AutomationId))parts[current.AutomationId]=current.Name??"";
                }
                string Part(string key)=>parts.GetValueOrDefault(key)??"";
                var info=tile.Current;
                tiles.Add(new(info.AutomationId.Length>0?info.AutomationId:"tile"+tiles.Count,info.Name??"",Part("eltStartText"),Part("eltSummary"),parts.FirstOrDefault(p=>p.Key.StartsWith("eltRateChart",StringComparison.Ordinal)).Value??"",
                    Part("eltItemName"),Part("eltFirstLocation"),Part("eltSecondLocation"),Part("eltTimeRemaining"),Part("eltItemsRemaining")));
            }
        }
        catch(Exception ex)when(ex is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException or TimeoutException){tiles.Clear();}
        return tiles;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string className,string? title);
}
