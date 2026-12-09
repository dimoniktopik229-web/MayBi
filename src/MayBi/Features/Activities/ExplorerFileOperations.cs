using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;

namespace MayBi;

// Copy, move and delete operations of Windows Explorer run in the shell's progress dialog
// ("OperationStatusWindow"). Each running operation is a tile with stable automation ids
// (eltTile1…, eltSummary, eltRateChart_New, eltItemName, eltTimeRemaining, eltItemsRemaining),
// so the island reads that dialog through UI Automation instead of injecting into Explorer.
// The window title alone ("63% complete") still gives a percentage when automation is unavailable.
internal sealed class ExplorerFileOperations
{
    internal const string DialogClass="OperationStatusWindow";
    private readonly Dictionary<string,SpeedMeter> meters=new(StringComparer.Ordinal);
    internal bool Active {get;private set;}

    internal sealed record Tile(string Id,string Caption,string Start,string Summary,string Rate,string Item,string First,string Second,string TimeRemaining,string ItemsRemaining);

    internal ProgressOperation[] Poll(DateTimeOffset now)
    {
        var windows=Dialogs();
        if(windows.Count==0){meters.Clear();Active=false;return Array.Empty<ProgressOperation>();}
        var result=new List<ProgressOperation>();
        foreach(var (handle,title) in windows)
        {
            var tiles=ReadTiles(handle);
            if(tiles.Count==0){if(ProgressText.ParsePercent(title) is double whole)result.Add(new("copy:"+handle,ProgressSource.Copy,Localization.Text("Files"),whole,0,null,0,null,"Copying"));continue;}
            foreach(var tile in tiles)result.Add(FromTile("copy:"+handle+":"+tile.Id,tile,now));
        }
        foreach(var id in meters.Keys.Where(id=>result.All(r=>r.Id!=id)).ToArray())meters.Remove(id);
        Active=result.Count>0;return result.ToArray();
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
        double? fraction=ProgressText.ParsePercent(tile.Summary)??ProgressText.ParsePercent(tile.Caption);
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

    private static List<(IntPtr Handle,string Title)> Dialogs()
    {
        var found=new List<(IntPtr,string)>();IntPtr child=IntPtr.Zero;
        for(int i=0;i<8;i++)
        {
            child=FindWindowEx(IntPtr.Zero,child,DialogClass,null);if(child==IntPtr.Zero)break;
            var text=new StringBuilder(256);GetWindowText(child,text,text.Capacity);found.Add((child,text.ToString()));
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
        catch(Exception ex)when(ex is ElementNotAvailableException or InvalidOperationException or COMException or ArgumentException or TimeoutException){}
        return tiles;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string className,string? title);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern int GetWindowText(IntPtr window,StringBuilder text,int count);
}
