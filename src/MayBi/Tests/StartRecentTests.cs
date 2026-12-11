using System;
using System.Linq;

namespace MayBi;

internal static class StartRecentTests
{
    internal static void Run(Action<string,Action> test)
    {
        var now=new DateTime(2026,12,10,15,0,0);
        test("Start recent items keep the newest case-insensitive path and cap the merged list",()=>
        {
            var items=Enumerable.Range(0,35).Select(i=>new StartRecentItem($"Item {i}",$@"C:\fixtures\{i}.txt","Recently opened",now.AddMinutes(-i)));
            var newest=new StartRecentItem("Latest",@"c:\FIXTURES\0.TXT","Recently installed",now.AddSeconds(1));
            var result=StartRecent.OrderAndLimit(items.Reverse().Append(newest));
            if(result.Length!=StartRecent.MaximumRead||result[0]!=newest||
                !result.Skip(1).Select(item=>item.Name).SequenceEqual(Enumerable.Range(1,29).Select(i=>$"Item {i}")))
                throw new InvalidOperationException("Recent items were not sorted, deduplicated and capped in that order.");
        });
        test("Start recent items format times at the minute hour and day boundaries",()=>
        {
            var midnight=now.Date;
            foreach(var (at,reference,expected) in new[]
            {
                (midnight,midnight,Localization.Text("Today")),
                (now.AddSeconds(-59),now,Localization.Text("Just now")),
                (now.AddMinutes(-1),now,"1 "+Localization.Text("min ago")),
                (now.AddMinutes(-59),now,"59 "+Localization.Text("min ago")),
                (now.AddHours(-1),now,"1 "+Localization.Text("h ago")),
                (midnight.AddSeconds(-15),midnight.AddSeconds(15),Localization.Text("Just now")),
                (now.AddDays(-1),now,Localization.Text("Yesterday")+", "+now.AddDays(-1).ToString("t",Localization.DisplayCulture)),
                (now.AddDays(-2),now,now.AddDays(-2).ToString("d MMM",Localization.DisplayCulture))
            })
            {
                if(StartRecent.When(at,reference)!=expected)throw new InvalidOperationException($"Expected '{expected}' for {at:O}.");
            }
        });
    }
}
