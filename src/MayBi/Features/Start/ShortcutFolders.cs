using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// Pins that share a folder name show as one tile, at the place of the first of them.
internal static class ShortcutFolders
{
    internal sealed record Tile(string Folder,List<Shortcut> Items)
    {
        internal bool IsFolder=>Folder.Length>0;
    }
    // The two shortcuts every new profile starts with are named in the person's language until they rename them.
    internal static string Caption(Shortcut shortcut)=>shortcut is {Name:"Explorer",Target:"explorer.exe"} or {Name:"Settings",Target:"ms-settings:"}
        ?Localization.Text(shortcut.Name):shortcut.Name;
    internal static List<Tile> Group(IEnumerable<Shortcut> shortcuts)
    {
        var tiles=new List<Tile>();var folders=new Dictionary<string,Tile>(StringComparer.CurrentCultureIgnoreCase);
        foreach(var shortcut in shortcuts)
        {
            string name=shortcut.Folder?.Trim()??"";
            if(name.Length==0){tiles.Add(new("",[shortcut]));continue;}
            if(!folders.TryGetValue(name,out var tile)){tile=new(name,[]);folders.Add(name,tile);tiles.Add(tile);}
            tile.Items.Add(shortcut);
        }
        return tiles;
    }
    // Dropping one icon onto another: both go into the target's folder, or a new one.
    internal static void Merge(Shortcut dragged,Shortcut target,string newName)
    {
        if(ReferenceEquals(dragged,target))return;
        if(string.IsNullOrWhiteSpace(target.Folder))target.Folder=newName.Trim();
        dragged.Folder=target.Folder;
    }
}
