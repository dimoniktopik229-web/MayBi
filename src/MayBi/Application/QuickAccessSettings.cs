using System.Collections.Generic;
using System.Linq;

namespace MayBi;

internal sealed record QuickAccessEntry(string Id,string Title,string Icon,string Route);

internal static class QuickAccessCatalog
{
    internal const string PageId="quick-access";
    private static readonly string[] TileIds={"tools-record","tools-ocr","tools-workspaces","tools-note","tools-event","tools-phone","tools-ducking","tools"};
    internal static readonly IReadOnlyList<QuickAccessEntry> DefaultEntries=TileIds.Select(id=>
    {
        if(id=="tools")return new QuickAccessEntry(id,"Other tools","settings",id);
        var tool=MayBiTools.Entries.Single(tool=>tool.Id==id);
        return new QuickAccessEntry(id,tool.Title,tool.Icon,id);
    }).ToArray();
    // Preserve the eight established tiles. Newly added tools are available in
    // More and the tile editor, but do not silently enlarge an existing grid.
    internal static readonly IReadOnlyList<QuickAccessEntry> Entries=DefaultEntries.Concat(MayBiTools.Entries.Where(tool=>!TileIds.Contains(tool.Id)).Select(tool=>new QuickAccessEntry(tool.Id,tool.Title,tool.Icon,tool.Id))).ToArray();
    internal static QuickAccessEntry? Find(string id)=>Entries.FirstOrDefault(entry=>entry.Id==id);
    internal static List<WidgetSetting> Defaults()=>Entries.Select(entry=>new WidgetSetting{Id=entry.Id,Enabled=TileIds.Contains(entry.Id)}).ToList();
}

public sealed partial class Settings
{
    public List<WidgetSetting> QuickAccessTiles {get;set;}=QuickAccessCatalog.Defaults();
    private void NormalizeQuickAccess()
    {
        NormalizeFunctionIcons();
        QuickAccessTiles=(QuickAccessTiles??new()).Where(tile=>tile!=null && QuickAccessCatalog.Find(tile.Id)!=null).DistinctBy(tile=>tile.Id).ToList();
        foreach(var entry in QuickAccessCatalog.Entries)
            if(!QuickAccessTiles.Any(tile=>tile.Id==entry.Id))QuickAccessTiles.Add(new(){Id=entry.Id,Enabled=QuickAccessCatalog.DefaultEntries.Any(item=>item.Id==entry.Id)});
    }
}
