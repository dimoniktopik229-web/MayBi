using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

public sealed partial class Settings
{
    // How MayFinder stands: "Capsules" beside the island, or a strip: "Line", "Wings", "Plates".
    public string MayFinderLayout {get;set;}=MayBi.MayFinderLayout.Capsules;
    public int MayFinderCapsuleTransparency {get;set;}
    // Every strip style keeps its own look, so switching between them loses nothing.
    public Dictionary<string,MayFinderStripLook> MayFinderStrips {get;set;}=new(StringComparer.Ordinal);
    // The line became clear by itself: a 0 saved before that was the old default, not a choice.
    public bool MayFinderLineCleared {get;set;}
    // What the strip shows and in which order, left and right of the island; the three strip styles share it.
    public string MayFinderStripItems {get;set;}=MayBi.MayFinderLayout.DefaultItems;
    public string MayFinderStripOrder {get;set;}=MayBi.MayFinderLayout.DefaultOrder;
    public bool MayFinderWingsGrow {get;set;}=true;
    public bool MayFinderPlatesJoin {get;set;}=true;
    // A clear MayFinder turns to glass while a maximized window is on its screen.
    public bool MayFinderSmartClear {get;set;}=true;
    // Beside the name of a maximized program: minimize, restore, close. Its own title bar keeps the same three, so this is off.
    public bool MayFinderWindowButtons {get;set;}
    // On the strip: a double click on an empty place shows the desktop, the wheel turns the virtual desktops.
    public bool MayFinderGestures {get;set;}=true;
    // A strip also on every other monitor, there without the island.
    public bool MayFinderAllScreens {get;set;}
}

public sealed class MayFinderStripLook
{
    public int Transparency {get;set;}
    public int Height {get;set;}=MayFinderLayout.UsualHeight;
    public bool Hide {get;set;}
    // Windows start under the strip, as they do over the taskbar.
    public bool Reserve {get;set;}=true;
}

internal static class MayFinderLayout
{
    internal const string Capsules="Capsules",Line="Line",Wings="Wings",Plates="Plates";
    internal static readonly string[] Layouts=[Capsules,Line,Wings,Plates];
    internal const int LowestHeight=26,UsualHeight=30,TallestHeight=36;
    internal const string Start="Start",Find="Find",App="App";
    internal const string DefaultItems="App,Network,Language,Tray,Control,Notifications";
    internal const string DefaultOrder="Start,Find,App,Network|Language,Tray,Control,Notifications";
    internal static readonly string[] Items=DefaultItems.Split(',');

    internal static bool Strip(Settings settings)=>settings.MayFinderLayout!=Capsules;
    // Wings are as tall as the island, so windows never start under them.
    internal static bool Reserves(Settings settings)=>settings.MayFinderLayout is Line or Plates&&Look(settings) is {Reserve:true,Hide:false};
    // The line is clear from the start: only icons and words over the wallpaper. Wings and plates keep their glass.
    internal static MayFinderStripLook Usual(string layout)=>new(){Transparency=layout==Line?100:0};
    // A line at full transparency is not to be noticed at all: no edge, no shade, only what stands on it.
    internal static bool Unseen(Settings settings)=>settings.MayFinderLayout==Line&&Look(settings).Transparency>=100;
    internal static MayFinderStripLook Look(Settings settings)=>settings.MayFinderStrips.TryGetValue(settings.MayFinderLayout,out var look)?look:Usual(settings.MayFinderLayout);
    internal static MayFinderStripLook Edit(Settings settings)
    {
        if(!settings.MayFinderStrips.TryGetValue(settings.MayFinderLayout,out var look))settings.MayFinderStrips[settings.MayFinderLayout]=look=Usual(settings.MayFinderLayout);
        return look;
    }
    internal static bool Shows(Settings settings,string item)=>item==Start?StartHere(settings):item==Find?StartHere(settings)&&settings.StartSearchBeside:settings.MayFinderStripItems.Split(',').Contains(item);
    internal static bool StartHere(Settings settings)=>Strip(settings)&&settings.StartPlace=="Finder"&&settings.StartMenuEnabled;
    internal static string[] Side(Settings settings,bool left)=>SideOf(settings.MayFinderStripOrder,left).Where(id=>Shows(settings,id)).ToArray();
    internal static string[] SideOf(string order,bool left)=>order.Split('|')[left?0:1].Split(',',StringSplitOptions.RemoveEmptyEntries);

    internal static string NormalizeItems(string? value)=>string.Join(",",Items.Where((value??"").Split(',',StringSplitOptions.TrimEntries).Contains));
    // Every item stands once; whatever an older or edited list misses returns to its usual side.
    internal static string NormalizeOrder(string? value)
    {
        var sides=(value??"").Split('|');var seen=new HashSet<string>();string[] known=[Start,Find,..Items];
        List<string> Read(int side)=>side>=sides.Length?[]:sides[side].Split(',',StringSplitOptions.TrimEntries).Where(id=>known.Contains(id)&&seen.Add(id)).ToList();
        var left=Read(0);var right=Read(1);
        foreach(string id in SideOf(DefaultOrder,true))if(seen.Add(id)){if(id==Start)left.Insert(0,id);else if(id==Find){var home=right.Contains(Start)?right:left;home.Insert(home.IndexOf(Start)+1,id);}else left.Add(id);}
        foreach(string id in SideOf(DefaultOrder,false))if(seen.Add(id))right.Add(id);
        return string.Join(",",left)+"|"+string.Join(",",right);
    }
    // Puts an item before the given place of a side; the places count the shown items only.
    internal static string Move(Settings settings,string item,bool left,int place)
    {
        var shown=Side(settings,left).Where(id=>id!=item).ToArray();
        var lists=new[]{SideOf(settings.MayFinderStripOrder,true).Where(id=>id!=item).ToList(),SideOf(settings.MayFinderStripOrder,false).Where(id=>id!=item).ToList()};
        var target=lists[left?0:1];
        int at=place>=shown.Length?target.Count:target.IndexOf(shown[Math.Max(0,place)]);
        target.Insert(at,item);
        return string.Join(",",lists[0])+"|"+string.Join(",",lists[1]);
    }
    internal static void Normalize(Settings settings)
    {
        if(!Layouts.Contains(settings.MayFinderLayout))settings.MayFinderLayout=Capsules;
        settings.MayFinderCapsuleTransparency=Math.Clamp(settings.MayFinderCapsuleTransparency,0,100);
        settings.MayFinderStripItems=NormalizeItems(settings.MayFinderStripItems);
        settings.MayFinderStripOrder=NormalizeOrder(settings.MayFinderStripOrder);
        settings.MayFinderStrips=(settings.MayFinderStrips??new()).Where(p=>p.Key!=Capsules&&Layouts.Contains(p.Key)&&p.Value!=null).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);
        if(!settings.MayFinderLineCleared)
        {
            if(settings.MayFinderStrips.TryGetValue(Line,out var line)&&line.Transparency==0)line.Transparency=100;
            settings.MayFinderLineCleared=true;
        }
        foreach(var look in settings.MayFinderStrips.Values)
        {
            look.Transparency=Math.Clamp(look.Transparency,0,100);look.Height=Math.Clamp(look.Height,LowestHeight,TallestHeight);
        }
    }
}
