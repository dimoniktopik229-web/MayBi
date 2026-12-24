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
                (now.AddHours(-1),now,StartRecent.HoursAgo(1)),
                (midnight.AddSeconds(-15),midnight.AddSeconds(15),Localization.Text("Just now")),
                (now.AddDays(-1),now,Localization.Text("Yesterday")),
                (now.AddDays(-2),now,now.AddDays(-2).ToString("d MMM",Localization.DisplayCulture))
            })
            {
                if(StartRecent.When(at,reference)!=expected)throw new InvalidOperationException($"Expected '{expected}' for {at:O}.");
            }
        });
        test("Start recent hours use the right Russian word",()=>
        {
            try
            {
                Localization.Configure(new Settings{UiLanguage="ru"});
                foreach(var (hours,expected) in new[]{(1,"1 час назад"),(2,"2 часа назад"),(4,"4 часа назад"),(5,"5 часов назад"),(11,"11 часов назад"),(14,"14 часов назад"),(21,"21 час назад"),(23,"23 часа назад")})
                    if(StartRecent.HoursAgo(hours)!=expected)throw new InvalidOperationException(StartRecent.HoursAgo(hours));
                Localization.Configure(new Settings{UiLanguage="en"});
                if(StartRecent.HoursAgo(1)!="1 hour ago"||StartRecent.HoursAgo(3)!="3 hours ago")throw new InvalidOperationException("English hours are wrong.");
            }
            finally{Localization.Configure(new Settings());}
        });
    }
}
