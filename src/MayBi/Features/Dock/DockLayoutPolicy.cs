using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// Layout is independent of pinning: moving a running app does not turn it
// into a permanent shortcut, and temporarily absent apps keep their slot.
internal static class DockLayoutPolicy
{
    internal const string Start="utility:start",Search="utility:search";
    internal static readonly string[] UtilityIds=[Start,Search,"utility:library","utility:add","utility:recycle","utility:settings"];
    private static StringComparer Match=>StringComparer.OrdinalIgnoreCase;
    internal static string[] Arrange(IEnumerable<string> saved,IEnumerable<string> visible)
    {
        var available=visible.Distinct(Match).ToArray();var present=available.ToHashSet(Match);
        var order=saved.Where(present.Contains).Concat(available).Distinct(Match).ToList();
        // The search keeps to Start until it is moved by hand.
        if(present.Contains(Search)&&present.Contains(Start)&&!saved.Contains(Search,Match)){order.RemoveAll(id=>Match.Equals(id,Search));order.Insert(order.FindIndex(id=>Match.Equals(id,Start))+1,Search);}
        return order.ToArray();
    }
    internal static List<string> Move(IEnumerable<string> saved,IEnumerable<string> visible,string id,int slot)
    {
        var current=Arrange(saved,visible).ToList();int origin=current.FindIndex(x=>Match.Equals(x,id));
        if(origin>=0){current.RemoveAt(origin);if(origin<slot)slot--;}
        current.Insert(Math.Clamp(slot,0,current.Count),id);
        // Replace only visible slots. Hidden utilities and stopped apps stay
        // anchored in the persisted order until they become visible again.
        var active=current.ToHashSet(Match);var result=new List<string>();int next=0;
        foreach(string item in saved.Distinct(Match))
        {
            if(active.Contains(item)){if(next<current.Count)result.Add(current[next++]);}
            else result.Add(item);
        }
        while(next<current.Count)result.Add(current[next++]);
        return result.Distinct(Match).ToList();
    }
}
