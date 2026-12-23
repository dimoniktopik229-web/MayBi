using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// Changing wallpapers on their own: every few minutes from a playlist, or one wallpaper per part of the day.
public sealed partial class Settings
{
    public bool WallpaperRotate {get;set;}
    // Interval: the next one every WallpaperRotateMinutes. DayParts: the one chosen for morning, day, evening or night.
    public string WallpaperRotateMode {get;set;}="Interval";
    // Minutes between changes: one of WallpaperRotateChoices.
    public int WallpaperRotateMinutes {get;set;}=30;
    // Only favourites take part when at least one is marked; otherwise the whole library.
    // A chosen playlist replaces both.
    public bool WallpaperRotateFavorites {get;set;}=true;
    public bool WallpaperRotateShuffle {get;set;}
    // Holds the current wallpaper while a game is in front or the Gaming mode is on.
    public bool WallpaperRotatePauseGames {get;set;}=true;
    public List<WallpaperPlaylist> WallpaperPlaylists {get;set;}=new();
    // Id of the playlist that plays; empty means the library (or its favourites).
    public string WallpaperPlaylist {get;set;}="";
    // Library entries for the parts of the day; empty keeps whatever is on the screen.
    public string WallpaperMorning {get;set;}="";
    public string WallpaperDay {get;set;}="";
    public string WallpaperEvening {get;set;}="";
    public string WallpaperNight {get;set;}="";
    // The hour each part starts, 0 to 23.
    public int WallpaperMorningHour {get;set;}=6;
    public int WallpaperDayHour {get;set;}=11;
    public int WallpaperEveningHour {get;set;}=18;
    public int WallpaperNightHour {get;set;}=23;

    internal static readonly int[] WallpaperRotateChoices=[5,10,15,30,60,180,720,1440];
    internal static readonly string[] WallpaperRotateModes=["Interval","DayParts"];
    internal const int WallpaperPlaylistMaximum=50;

    internal void NormalizeWallpaperRotation()
    {
        if(Array.IndexOf(WallpaperRotateChoices,WallpaperRotateMinutes)<0)WallpaperRotateMinutes=30;
        if(Array.IndexOf(WallpaperRotateModes,WallpaperRotateMode)<0)WallpaperRotateMode="Interval";
        var known=(WallpaperLibrary??new()).Select(entry=>entry.Id).ToHashSet(StringComparer.Ordinal);
        WallpaperPlaylists=(WallpaperPlaylists??new()).Where(list=>list!=null&&!string.IsNullOrWhiteSpace(list.Id)).DistinctBy(list=>list.Id).Take(WallpaperPlaylistMaximum).ToList();
        foreach(var list in WallpaperPlaylists)
        {
            list.Name=(list.Name??"").Trim();if(list.Name.Length>60)list.Name=list.Name[..60].TrimEnd();
            list.EntryIds=(list.EntryIds??new()).Where(id=>id!=null&&known.Contains(id)).Distinct().ToList();
        }
        if(!WallpaperPlaylists.Any(list=>list.Id==WallpaperPlaylist))WallpaperPlaylist="";
        string Known(string? id)=>id!=null&&known.Contains(id)?id:"";
        WallpaperMorning=Known(WallpaperMorning);WallpaperDay=Known(WallpaperDay);WallpaperEvening=Known(WallpaperEvening);WallpaperNight=Known(WallpaperNight);
        WallpaperMorningHour=Math.Clamp(WallpaperMorningHour,0,23);WallpaperDayHour=Math.Clamp(WallpaperDayHour,0,23);
        WallpaperEveningHour=Math.Clamp(WallpaperEveningHour,0,23);WallpaperNightHour=Math.Clamp(WallpaperNightHour,0,23);
    }
}

public sealed class WallpaperPlaylist
{
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string Name {get;set;}="";
    // Library entries in playing order.
    public List<string> EntryIds {get;set;}=new();
}
