using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;

namespace MayBi;

internal static class ProgressActivityTests
{
    internal static void Run(Action<string,Action> test)
    {
        void Assert(bool pass,string reason="Progress fixture failed."){if(!pass)throw new Exception(reason);}
        test("Steam app manifest parser reads state, name and byte counters",()=>
        {
            const string acf="""
            "AppState"
            {
            	"appid"		"1091500"
            	"name"		"Cyberpunk \"2077\""
            	"StateFlags"		"1026"
            	"BytesToDownload"		"68000000000"
            	"BytesDownloaded"		"42800000000"
            	"BytesToStage"		"70000000000"
            	"BytesStaged"		"40000000000"
            	"UserConfig"
            	{
            		"language"		"russian"
            		"BytesDownloaded"		"1"
            	}
            }
            """;
            var manifest=SteamManifest.Parse(acf)!;
            Assert(manifest.AppId=="1091500"&&manifest.Name=="Cyberpunk \"2077\""&&manifest.BytesDownloaded==42_800_000_000,"Nested blocks must not override top-level values.");
            Assert(manifest.Active&&manifest.Downloads&&Math.Abs(manifest.Fraction!.Value-.6294)<.001);
            Assert(!(manifest with{Flags=4}).Active,"Fully installed is not a transfer.");
            Assert(!(manifest with{Flags=1026|512}).Active,"Paused downloads stay off the island.");
            Assert((manifest with{BytesDownloaded=68_000_000_000,Flags=2097152}).Done==40_000_000_000,"Staging follows the staged bytes once the download is complete.");
            Assert(SteamManifest.Parse("\"AppState\"{ \"name\" \"x\" }")==null);
            var libraries=SteamKeyValues.LibraryPaths("\"libraryfolders\"{ \"0\"{ \"path\" \"C:\\\\Program Files (x86)\\\\Steam\" \"apps\"{ \"10\" \"1\" } } \"1\"{ \"path\" \"D:\\\\SteamLibrary\" } }");
            Assert(libraries.SequenceEqual(new[]{@"C:\Program Files (x86)\Steam",@"D:\SteamLibrary"}),string.Join("|",libraries));
        });
        test("Transfer speed is smoothed, decays when stalled and is not inflated by slow rewrites",()=>
        {
            var start=DateTimeOffset.UtcNow;var meter=new SpeedMeter();
            meter.Push(0,start);meter.Push(10_000_000,start.AddSeconds(1));meter.Push(20_000_000,start.AddSeconds(2));
            Assert(Math.Abs(meter.Current(start.AddSeconds(2))-10_000_000)<1,"Steady growth gives its rate.");
            Assert(meter.Current(start.AddSeconds(20))==0,"A stalled counter reads as zero.");
            // A manifest rewritten every 10 s, polled every 2 s: 100 MB per 10 s is 10 MB/s, not 50.
            var slow=new SpeedMeter(45);slow.Push(0,start);
            for(int i=1;i<=10;i++)slow.Push(i<5?0:100_000_000,start.AddSeconds(i*2));
            Assert(Math.Abs(slow.Current(start.AddSeconds(20))-10_000_000)<1,"Slow counters must use the time since their last change.");
            Assert(ProgressText.Eta(1000,400,100)==6&&ProgressText.Eta(null,400,100)==null&&ProgressText.Eta(1000,400,0)==null);
        });
        test("Explorer copy dialog captions give percent, remaining bytes and speed in any culture",()=>
        {
            Assert(ProgressText.ParsePercent("Выполнено 22%")==.22&&ProgressText.ParsePercent("63% complete")==.63&&ProgressText.ParsePercent("no value")==null);
            Assert(Math.Abs(ProgressText.ParseBytes("1 (8,67 ГБ)")!.Value-8.67*1024*1024*1024)<1);
            Assert(Math.Abs(ProgressText.ParseBytes("3 450 KB")!.Value-3450*1024d)<1&&ProgressText.ParseBytes("12 B")==12);
            Assert(Math.Abs(ProgressText.ParseRate("Выполнено: 9%; скорость: 3,89 ГБ/с")!.Value-3.89*1024*1024*1024)<1);
            Assert(Math.Abs(ProgressText.ParseRate("Speed: 18.2 MB/s")!.Value-18.2*1024*1024)<1&&ProgressText.ParseRate("Выполнено 9%")==null);
            var reader=new ExplorerFileOperations();
            var tile=new ExplorerFileOperations.Tile("eltTile1","Копирование 1 элемента из src в dst – Выполнено 22%","Копирование 1 элемента из ","Выполнено 22%","Выполнено: 22%; скорость: 120 МБ/с","big.bin","src","dst","Оценивается...","1 (7,8 ГБ)");
            var operation=reader.FromTile("copy:1:eltTile1",tile,DateTimeOffset.UtcNow);
            Assert(operation.Fraction==.22&&operation.Name=="big.bin"&&operation.Verb=="Copying"&&operation.EtaText==null,"Explorer's estimating text is not shown as a time.");
            Assert(operation.Total is long total&&Math.Abs(total-7.8*1024*1024*1024/.78)<1024&&Math.Abs(operation.BytesPerSecond-120*1024*1024)<1&&operation.SecondsRemaining>60);
            Assert(ExplorerFileOperations.Verb("Перемещение 3 элементов из ")=="Moving"&&ExplorerFileOperations.Verb("Deleting 2 items")=="Deleting");
            var moved=reader.FromTile("copy:1:eltTile2",tile with{Item="",Start="Moving 2 items from "},DateTimeOffset.UtcNow);
            Assert(moved.Name=="src → dst"&&moved.Icon=="folder");
        });
        test("Browser partial files are recognized without MayBi's own temporary file",()=>
        {
            Assert(BrowserDownloads.Candidate("setup.exe.crdownload")&&BrowserDownloads.Candidate("movie.mkv.part")&&BrowserDownloads.Candidate("a.zip.opdownload"));
            Assert(!BrowserDownloads.Candidate(".maybi-download-0123.part")&&!BrowserDownloads.Candidate("photo.jpg")&&!BrowserDownloads.Candidate("~$report.docx.part"));
            Assert(BrowserDownloads.DisplayName("setup.exe.crdownload")=="setup.exe"&&BrowserDownloads.DisplayName("Unconfirmed 812.crdownload")=="Browser download");
        });
        test("Transfer list merges sources in a stable order and turns finished ones into notifications",()=>
        {
            ProgressOperation Op(string id,ProgressSource source,double? fraction,string name="x",bool notify=true)=>new(id,source,name,fraction,0,null,0,null,NotifyWhenDone:notify);
            var merged=ProgressActivities.Merge(new Dictionary<ProgressSource,ProgressOperation[]>
            {
                [ProgressSource.Copy]=new[]{Op("c",ProgressSource.Copy,.5)},
                [ProgressSource.Steam]=new[]{Op("s2",ProgressSource.Steam,.1,"Zeta"),Op("s1",ProgressSource.Steam,.2,"Alpha")}
            });
            Assert(merged.Select(o=>o.Id).SequenceEqual(new[]{"s1","s2","c"}));
            var progress=new ProgressActivities(Dispatcher.CurrentDispatcher);var completed=new List<string>();int changes=0;
            progress.Completed+=o=>completed.Add(o.Id);progress.Changed+=()=>changes++;
            progress.Publish(ProgressSource.Steam,new[]{Op("game",ProgressSource.Steam,.97),Op("other",ProgressSource.Steam,.3)},true);
            progress.Publish(ProgressSource.Steam,new[]{Op("game",ProgressSource.Steam,.97),Op("other",ProgressSource.Steam,.3)},true);
            Assert(changes==1&&progress.Operations.Count==2,"An unchanged list is not republished.");
            progress.Publish(ProgressSource.Steam,Array.Empty<ProgressOperation>(),true);
            Assert(completed.SequenceEqual(new[]{"game"})&&!progress.Any,"Only an operation that left near its end is finished.");
            progress.Publish(ProgressSource.Browser,new[]{Op("b",ProgressSource.Browser,null,notify:false)},true);progress.Publish(ProgressSource.Browser,Array.Empty<ProgressOperation>(),true);
            Assert(completed.Count==1,"Browser arrivals already notify through the downloads folder.");
            progress.UpdateMayBi(new UrlDownloadSnapshot("downloading","file.zip",50,100,25,2));
            Assert(progress.Operations.Single().Fraction==.5&&progress.Operations[0].Source==ProgressSource.MayBi);
            progress.UpdateMayBi(new UrlDownloadSnapshot("completed","file.zip",100,100,25,0));
            Assert(!progress.Any&&completed.Count==1);
            progress.Dispose();
        });
        test("Closed island and hover card texts summarize transfers",()=>
        {
            var game=new ProgressOperation("s",ProgressSource.Steam,"Game",.634,43_000_000_000,68_000_000_000,18_900_000,1380,"Downloading");
            string closed=ProgressText.Closed(new[]{game});
            Assert(closed.StartsWith("63%")&&closed.Contains("/s"),closed);
            string detail=ProgressText.Detail(game);
            Assert(detail.Contains(" of ")&&detail.Contains("GB")&&detail.Contains("min"),detail);
            var browser=new ProgressOperation("b",ProgressSource.Browser,"setup.exe",null,212_000_000,null,0,null);
            Assert(ProgressText.Closed(new[]{game,browser}).StartsWith("2 transfers"),ProgressText.Closed(new[]{game,browser}));
            Assert(ProgressText.Combined(new[]{game,browser}).Fraction==null);
            Assert(ProgressText.Combined(new[]{game,game with{Id="t",Done=0,Total=32_000_000_000}}).Fraction is double both&&Math.Abs(both-.43)<.001);
            Assert(ProgressText.Closed(Array.Empty<ProgressOperation>())=="");
        });
        test("Notification center kind filter splits downloads and app alerts",()=>
        {
            var now=DateTimeOffset.UtcNow;
            var entries=new[]{new NoticeEntry(new("downloads","Download ready","x"),now),new NoticeEntry(new("external","Message","x",null,"Telegram"),now),new NoticeEntry(new("timer","Timer","x"),now)};
            Assert(NotificationKindFilter.Apply(entries,NotificationKindFilter.All).Count()==3);
            Assert(NotificationKindFilter.Apply(entries,NotificationKindFilter.Downloads).Single().Notice.Kind=="downloads");
            Assert(NotificationKindFilter.Count(entries,NotificationKindFilter.Apps)==1);
            var s=new Settings();Assert(s.ProgressSteam&&s.ProgressBrowser&&s.ProgressCopy,"Progress sources are on by default.");
        });
    }
}
