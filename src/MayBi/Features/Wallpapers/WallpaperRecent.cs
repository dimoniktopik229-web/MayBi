using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// One tile of the "Recent" strip. Current means it is on a screen right now.
internal sealed record RecentWallpaper(WallpaperEntry Entry,DateTime? At,bool Current)
{
    internal string Label=>WallpaperRecentPolicy.Label(At,Current,DateTime.Now);
}

internal static class WallpaperRecentPolicy
{
    internal const int Maximum=24;

    // Each wallpaper stands in the list once, with the moment it was last on a screen.
    internal static void Touch(List<WallpaperRecent> list,string entryId,DateTime now)
    {
        list.RemoveAll(item=>item.EntryId==entryId);
        list.Insert(0,new(){EntryId=entryId,At=now});
        if(list.Count>Maximum)list.RemoveRange(Maximum,list.Count-Maximum);
    }

    // What is on the screens comes first, then the rest from the newest.
    internal static IReadOnlyList<RecentWallpaper> List(Settings settings)
    {
        var current=settings.WallpaperAssignments.Select(assignment=>assignment.EntryId).Distinct().ToArray();
        var seen=settings.WallpaperRecent.ToDictionary(item=>item.EntryId,item=>item.At);
        return current.Concat(settings.WallpaperRecent.OrderByDescending(item=>item.At).Select(item=>item.EntryId)).Distinct()
            .Select(id=>settings.WallpaperLibrary.FirstOrDefault(entry=>entry.Id==id)).OfType<WallpaperEntry>()
            // A stopped video or site is no longer on the screen; a picture stays, because Windows keeps it.
            .Select(entry=>new RecentWallpaper(entry,seen.TryGetValue(entry.Id,out var at)?at:null,current.Contains(entry.Id)&&(settings.WallpaperEnabled||entry.Kind=="Image")))
            .OrderByDescending(item=>item.Current).ToArray();
    }

    // Now, Today, Yesterday, a day of this week, or a date.
    internal static string Label(DateTime? at,bool current,DateTime now)
    {
        if(current)return Localization.Text("Now");
        if(at is not {} moment)return "";
        var day=(moment.Kind==DateTimeKind.Utc?moment.ToLocalTime():moment).Date;var today=now.Date;
        if(day>=today)return Localization.Text("Today");
        if(day==today.AddDays(-1))return Localization.Text("Yesterday");
        var culture=Localization.DisplayCulture;
        if(day>=today.AddDays(-(((int)today.DayOfWeek+6)%7)))
        {
            string name=culture.DateTimeFormat.GetDayName(day.DayOfWeek);
            return char.ToUpper(name[0],culture)+name[1..];
        }
        return day.ToString(day.Year==today.Year?culture.DateTimeFormat.MonthDayPattern:"d MMMM yyyy",culture);
    }
}
