using System;
using System.Collections.Generic;

namespace MayBi;

// Says once that a calendar event is near; "remind me later" says it again closer to the start.
internal sealed class EventReminders
{
    internal static readonly TimeSpan Ahead=TimeSpan.FromMinutes(15),Again=TimeSpan.FromMinutes(5);
    private readonly Dictionary<string,TimeSpan> told=new(StringComparer.Ordinal);
    private readonly HashSet<string> again=new(StringComparer.Ordinal);

    internal CalendarEvent? Due(IReadOnlyList<CalendarEvent> events,DateTimeOffset now)
    {
        foreach(var item in events)
        {
            var left=item.Start-now;
            if(left<=TimeSpan.Zero||left>Ahead)continue;
            if(!told.TryGetValue(item.Id,out var before)){told[item.Id]=left;return item;}
            // Within the last minutes a repeat waits until half of the remaining time has passed.
            if(again.Contains(item.Id)&&left<=(before>Again?Again:before/2)){again.Remove(item.Id);told[item.Id]=left;return item;}
        }
        return null;
    }
    internal void Later(string id){if(told.ContainsKey(id))again.Add(id);}
}
