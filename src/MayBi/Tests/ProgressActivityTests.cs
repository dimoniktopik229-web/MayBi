using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace MayBi;

internal static class ProgressActivityTests
{
    internal static void Run(Action<string,Action> test)
    {
        void Assert(bool pass,string reason="Progress fixture failed."){if(!pass)throw new Exception(reason);}
        test("Island volume looks and the short name of an output device",()=>
        {
            var settings=new Settings{IslandVolumeLook="Unknown"};settings.Normalize();Assert(settings.IslandVolumeLook=="Line"&&settings.DeviceFeedback);
            Assert(IslandFeedbackMeter.Ticks(300)==24,"The approved picture has 24 steps, now "+IslandFeedbackMeter.Ticks(300)+".");
            Assert(IslandFeedbackMeter.LitTicks(.62,24)==15&&IslandFeedbackMeter.LitTicks(0,24)==0&&IslandFeedbackMeter.LitTicks(.01,24)==1&&IslandFeedbackMeter.LitTicks(1,24)==24);
            Assert(OverlayWindow.ShortDeviceName("Наушники (Realtek(R) Audio)")=="Наушники"&&OverlayWindow.ShortDeviceName(" WH-1000XM4 ")=="WH-1000XM4"&&OverlayWindow.ShortDeviceName(null)=="");
        });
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
            Assert((manifest with{Flags=1026|512}).Active,"Paused downloads remain visible.");
            Assert((manifest with{BytesDownloaded=68_000_000_000,Flags=2097152}).Done==40_000_000_000,"Staging follows the staged bytes once the download is complete.");
            Assert((manifest with{Flags=2097152|1048576}).Fraction==manifest.Fraction,"Overlapping staging still shows download progress.");
            var commit=manifest with{Flags=4194304,BytesDownloaded=manifest.BytesToDownload,BytesStaged=manifest.BytesToStage};
            Assert(commit.Active&&!commit.Receiving&&commit.Fraction==1,"A commit stays visible at 100% until Steam exits the installing phase.");
            Assert((commit with{Flags=4}).Complete&&!(commit with{Flags=6}).Complete,"A queued update does not confirm completion.");
            Assert(SteamManifest.Parse("\"AppState\"{ \"name\" \"x\" }")==null);
            var libraries=SteamKeyValues.LibraryPaths("\"libraryfolders\"{ \"0\"{ \"path\" \"C:\\\\Program Files (x86)\\\\Steam\" \"apps\"{ \"10\" \"1\" } } \"1\"{ \"path\" \"D:\\\\SteamLibrary\" } }");
            Assert(libraries.SequenceEqual(new[]{@"C:\Program Files (x86)\Steam",@"D:\SteamLibrary"}),string.Join("|",libraries));
        });
        test("Steam estimates a single download between manifest updates and resyncs without reversing",()=>
        {
            var estimator=new SteamTransferProgress();
            var game=new SteamManifest("1","Game",1026,1000,100,0,0);
            long Sample(SteamManifest manifest,long? received,bool single=true)=>estimator.Update(manifest,received,single);
            Assert(Sample(game,100)==100,"A new download establishes a network baseline.");
            Assert(Sample(game,300)==400&&Sample(game,200)==600);
            game=game with{BytesDownloaded=550};
            Assert(Sample(game,110)==600&&Sample(game,100)==650,"A rewrite resets the estimate at the manifest counter.");
            Assert(Sample(game,1000)==990&&Sample(game,50,false)==990,"Estimation caps at 99% and stops for concurrent downloads.");
            game=game with{BytesDownloaded=995};
            Assert(Sample(game,50,false)==995,"Authoritative counters can exceed the estimate cap.");
        });
        test("Explorer copy dialog is read through UI Automation with the values of each tile",()=>
        {
            // A window of our own that looks like the shell's dialog to UI Automation.
            var tile=new CopyTile();
            System.Windows.Automation.AutomationProperties.SetAutomationId(tile,"eltTile1");System.Windows.Automation.AutomationProperties.SetName(tile,"42% complete");
            foreach(var (id,text) in new[]{("eltSummary","42% complete"),("eltItemName","copy.bin")})
            {
                var block=new System.Windows.Controls.TextBlock{Text=text};System.Windows.Automation.AutomationProperties.SetAutomationId(block,id);tile.Children.Add(block);
            }
            var resume=new System.Windows.Controls.Button{Content="Resume"};System.Windows.Automation.AutomationProperties.SetAutomationId(resume,"eltResume");tile.Children.Add(resume);
            var window=new System.Windows.Window{Content=tile,Width=240,Height=160,Left=-4000,Top=-4000,ShowActivated=false,ShowInTaskbar=false,WindowStyle=System.Windows.WindowStyle.None};
            try
            {
                window.Show();window.UpdateLayout();var handle=new System.Windows.Interop.WindowInteropHelper(window).Handle;
                var reading=System.Threading.Tasks.Task.Run(()=>ExplorerFileOperations.ReadTiles(handle));
                var frame=new System.Windows.Threading.DispatcherFrame();long deadline=Environment.TickCount64+15000;
                var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(10)};
                timer.Tick+=(_,_)=>{if(reading.IsCompleted||Environment.TickCount64>=deadline)frame.Continue=false;};
                timer.Start();try{System.Windows.Threading.Dispatcher.PushFrame(frame);}finally{timer.Stop();}
                Assert(reading.IsCompletedSuccessfully);
                var read=reading.Result.Single();
                Assert(read is {Id:"eltTile1",Caption:"42% complete",Summary:"42% complete",Item:"copy.bin",Paused:true});
            }
            finally{window.Close();}
        });
        test("Explorer shows a placeholder, bounds unreadable samples and retires a stalled 98% tile",()=>
        {
            var reader=new ExplorerFileOperations();var now=DateTimeOffset.UtcNow;var window=new IntPtr(1);
            var placeholder=reader.UpdateDialog(window,Array.Empty<ExplorerFileOperations.Tile>(),now).Single();
            Assert(placeholder.Name==Localization.Text("Files")&&placeholder.Fraction==null);
            var tile=new ExplorerFileOperations.Tile("a","98% complete","","","","copy.bin","","","","");
            var first=reader.UpdateDialog(window,new[]{tile},now);
            Assert(first.Single().Fraction==.98);
            Assert(reader.UpdateDialog(window,Array.Empty<ExplorerFileOperations.Tile>(),now.AddSeconds(2)).SequenceEqual(first));
            Assert(reader.UpdateDialog(window,new[]{tile with{Caption="",Item=""}},now.AddSeconds(4)).SequenceEqual(first));
            Assert(reader.UpdateDialog(window,Array.Empty<ExplorerFileOperations.Tile>(),now.AddSeconds(6)).Single()==placeholder);
            Assert(reader.UpdateDialog(window,new[]{tile},now.AddSeconds(7.9)).Length==1);
            Assert(reader.UpdateDialog(window,new[]{tile},now.AddSeconds(8)).Single().State==ProgressOperationState.Completed);
            Assert(reader.UpdateDialog(window,new[]{tile},now.AddSeconds(9)).Length==0,"A finished tile must stay removed while the same dialog is visible.");
            Assert(reader.UpdateDialog(window,new[]{tile with{Caption="10% complete"}},now.AddSeconds(10)).Single().Fraction==.1);
        });
        test("Explorer reports paused tiles and finishes only windows that reached 90%",()=>
        {
            var reader=new ExplorerFileOperations();var now=DateTimeOffset.UtcNow;var window=new IntPtr(1);
            var tile=new ExplorerFileOperations.Tile("a","90% complete","","","","copy.bin","","","","");
            var paused=reader.UpdateDialog(window,new[]{tile with{Paused=true}},now).Single();
            Assert(paused.Paused&&paused.State==ProgressOperationState.Paused);
            Assert((paused with{Paused=false}).State==ProgressOperationState.Running);
            reader.UpdateDialog(window,new[]{tile with{Caption="30% complete"}},now.AddSeconds(1));
            Assert(reader.CloseDialog(window).Single().State==ProgressOperationState.Completed);
            reader.UpdateDialog(window,new[]{tile with{Caption="89% complete"}},now);
            Assert(reader.CloseDialog(window).Single().State==ProgressOperationState.Cancelled);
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
        test("Browser reads matching synthetic History WAL rows and tracks live partial bytes",()=>
        {
            var folder=Directory.CreateTempSubdirectory("maybi-progress-test-");
            try
            {
                string history=Path.Combine(folder.FullName,"History"),final=Path.Combine(folder.FullName,"a'b-данные.zip");
                string partial=final+".crdownload",failed=Path.Combine(folder.FullName,"failed.zip.crdownload");
                string cancelled=Path.Combine(folder.FullName,"cancelled.zip.crdownload"),unknown=Path.Combine(folder.FullName,"unknown.zip.crdownload");
                string Q(string path)=>"'"+path.Replace("'","''")+"'";
                int open=OpenTestDatabase(history,out var db);
                try
                {
                    Assert(open==0&&ExecuteTestSql(db,$"""
                        PRAGMA journal_mode=WAL;
                        CREATE TABLE downloads(current_path TEXT,target_path TEXT,received_bytes INTEGER,total_bytes INTEGER,state INTEGER);
                        INSERT INTO downloads VALUES({Q(partial)},{Q(final)},40,100,0);
                        INSERT INTO downloads VALUES('elsewhere.crdownload','elsewhere',990,1000,0);
                        INSERT INTO downloads VALUES({Q(failed)},'failed.zip',3,100,4);
                        INSERT INTO downloads VALUES({Q(cancelled)},'cancelled.zip',3,100,2);
                        INSERT INTO downloads VALUES('',{Q(Path.ChangeExtension(unknown,null))},80,-1,0);
                        """,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)==0,"The synthetic WAL fixture must be writable.");
                    File.WriteAllBytes(partial,new byte[55]);File.WriteAllBytes(failed,new byte[15]);File.WriteAllBytes(cancelled,new byte[12]);File.WriteAllBytes(unknown,new byte[12]);
                    int reads=0;
                    var arrived=new System.Collections.Generic.List<string>();
                    using var source=new BrowserDownloads(folder.FullName,()=>{},()=>{reads++;return new[]{history};},arrived:arrived.Add);
                    var now=DateTimeOffset.UtcNow;var first=source.Poll(now);
                    Assert(first.Single(o=>o.Path==partial) is {Done:55,Total:100,Fraction:.55});
                    Assert(first.Single(o=>o.Path==failed).State==ProgressOperationState.Failed);
                    Assert(first.Single(o=>o.Path==cancelled).State==ProgressOperationState.Cancelled);
                    Assert(first.Single(o=>o.Path==unknown) is {Done:80,Total:null,Fraction:null});
                    File.WriteAllBytes(partial,new byte[110]);
                    Assert(source.Poll(now.AddMilliseconds(500)).Single(o=>o.Path==partial) is {Done:100,Fraction:1}&&reads==1,"History stays throttled and the file length is capped at the total.");
                    File.Move(partial,final);File.Delete(unknown);
                    Assert(source.Poll(now.AddSeconds(2)).Single() is {State:ProgressOperationState.Cancelled,Path:var dropped}&&dropped==unknown&&!source.Active&&reads==1);
                    Assert(arrived.Count==1&&arrived[0]==final);
                }
                finally{CloseTestDatabase(db);}
            }
            finally{folder.Delete(true);}
        });
        test("An unchanged History file is not copied again while a download runs",()=>
        {
            var folder=Directory.CreateTempSubdirectory("maybi-progress-test-");
            try
            {
                string history=Path.Combine(folder.FullName,"History"),partial=Path.Combine(folder.FullName,"big.zip.crdownload");
                string Q(string path)=>"'"+path.Replace("'","''")+"'";
                int open=OpenTestDatabase(history,out var db);
                try
                {
                    Assert(open==0&&ExecuteTestSql(db,$"""
                        PRAGMA journal_mode=WAL;
                        CREATE TABLE downloads(current_path TEXT,target_path TEXT,received_bytes INTEGER,total_bytes INTEGER,state INTEGER);
                        INSERT INTO downloads VALUES({Q(partial)},'big.zip',10,100,0);
                        """,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)==0);
                    File.WriteAllBytes(partial,new byte[20]);
                    using var source=new BrowserDownloads(folder.FullName,()=>{},()=>new[]{history},()=>Array.Empty<string>());
                    var now=DateTimeOffset.UtcNow;
                    Assert(source.Poll(now).Single() is {Total:100}&&source.HistoryCopies==1);
                    Assert(source.Poll(now.AddSeconds(2)).Single() is {Total:100}&&source.HistoryCopies==1,"Nothing changed, so nothing is copied.");
                    // The writer keeps the database open, as a browser does.
                    Assert(ExecuteTestSql(db,"UPDATE downloads SET total_bytes=200;",IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)==0);
                    Assert(source.Poll(now.AddSeconds(4)).Single() is {Total:200}&&source.HistoryCopies==2,"A change is read at the next poll.");
                }
                finally{CloseTestDatabase(db);}
            }
            finally{folder.Delete(true);}
        });
        test("Firefox downloads.json supplies the real name, size and pause of a partial file",()=>
        {
            var folder=Directory.CreateTempSubdirectory("maybi-progress-test-");
            try
            {
                string final=Path.Combine(folder.FullName,"movie.zip"),partial=Path.Combine(folder.FullName,"movie.x1Y2.zip.part"),store=Path.Combine(folder.FullName,"downloads.json");
                File.WriteAllBytes(partial,new byte[250]);var now=DateTimeOffset.UtcNow;
                void Write(bool paused)=>File.WriteAllText(store,System.Text.Json.JsonSerializer.Serialize(new{list=new object[]{new{target=new{path=final,partFilePath=partial},totalBytes=1000,canceled=paused,hasPartialData=true}}}));
                Write(false);
                using var source=new BrowserDownloads(folder.FullName,()=>{},()=>Array.Empty<string>(),()=>new[]{store});
                Assert(source.Poll(now).Single() is {Name:"movie.zip",Done:250,Total:1000,Fraction:.25,State:ProgressOperationState.Running});
                Write(true);
                Assert(source.Poll(now.AddSeconds(2)).Single() is {State:ProgressOperationState.Paused,Total:1000});
            }
            finally{folder.Delete(true);}
        });
        test("Steam pause and resume are read from the content log",()=>
        {
            var log=new SteamSuspensions();
            log.Apply("[t] AppID 10 update canceled : Disabled (Suspended)\n[t] AppID 10 App update changed : Running Update,Downloading,Stopping,\n[t] AppID 10 App update changed : None\n");
            Assert(log.Contains("10"));
            log.Apply("[t] AppID 10 App update changed : Running Update,Downloading,Staging,\n");
            Assert(!log.Contains("10"));
        });
        test("Browser reports a deleted Firefox partial as cancelled and skips History",()=>
        {
            var folder=Directory.CreateTempSubdirectory("maybi-progress-test-");
            try
            {
                string final=Path.Combine(folder.FullName,"archive.zip"),partial=final+".part";var now=DateTimeOffset.UtcNow;
                File.WriteAllBytes(final,Array.Empty<byte>());File.WriteAllBytes(partial,new byte[70]);
                using var source=new BrowserDownloads(folder.FullName,()=>{},()=>throw new Exception("Firefox must never open History."),()=>Array.Empty<string>());
                Assert(source.Poll(now).Single() is {Fraction:null,Done:70,Total:null});
                File.Delete(partial);
                Assert(source.Poll(now.AddSeconds(1)).Single() is {State:ProgressOperationState.Cancelled,NotifyWhenDone:false}&&!source.Active);
            }
            finally{folder.Delete(true);}
        });
        test("The idle worker wakes for a synthetic browser partial and expires its cancellation",()=>
        {
            var folder=Directory.CreateTempSubdirectory("maybi-progress-test-");
            try
            {
                var dispatcher=Dispatcher.CurrentDispatcher;
                using var progress=new ProgressActivities(dispatcher);
                int completed=0;progress.Completed+=_=>completed++;
                string file=Path.Combine(folder.FullName,"transfer.zip.part");
                File.WriteAllBytes(file,new byte[20]);
                progress.Configure(false,true,false,folder.FullName,false);
                Assert(WaitFor(()=>progress.Operations.SingleOrDefault() is {State:ProgressOperationState.Running,Done:20},2));
                File.Delete(file);
                Assert(WaitFor(()=>progress.Operations.SingleOrDefault()?.State==ProgressOperationState.Cancelled,2),"A vanished partial must transition promptly.");
                Assert(WaitFor(()=>!progress.Any,6)&&completed==0,"Expiry must wake without a new file event or notification.");
                File.WriteAllBytes(file,new byte[30]);
                Assert(WaitFor(()=>progress.Operations.SingleOrDefault() is {State:ProgressOperationState.Running,Done:30},2),"The watcher must wake an idle monitor.");
            }
            finally{folder.Delete(true);}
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
            progress.Publish(ProgressSource.Steam,new[]{Op("game",ProgressSource.Steam,.97),Op("other",ProgressSource.Steam,.96)},true);
            progress.Publish(ProgressSource.Steam,new[]{Op("game",ProgressSource.Steam,.97),Op("other",ProgressSource.Steam,.96)},true);
            Assert(changes==1&&progress.Operations.Count==2,"An unchanged list is not republished.");
            var now=DateTimeOffset.UtcNow;
            progress.Publish(ProgressSource.Steam,Array.Empty<ProgressOperation>(),true,now);
            Assert(completed.SequenceEqual(new[]{"game"})&&progress.Operations.Any(o=>o.Id=="other"&&o.State==ProgressOperationState.Cancelled),"Only a transfer at or above 97% can finish.");
            Assert(progress.Operations.Any(o=>o.Id=="game"&&o.State==ProgressOperationState.Completed&&o.Fraction==1));
            progress.Publish(ProgressSource.Steam,Array.Empty<ProgressOperation>(),true,now.AddSeconds(2));
            Assert(progress.Any&&progress.Operations.Single().Id=="other","The completed tile expires after two seconds.");
            progress.Publish(ProgressSource.Steam,Array.Empty<ProgressOperation>(),true,now.AddSeconds(4));
            Assert(!progress.Any&&completed.Count==1,"An early disappearance expires without a notification.");
            progress.Publish(ProgressSource.Steam,new[]{Op("estimate",ProgressSource.Steam,.99)},true,now.AddSeconds(5));
            progress.Publish(ProgressSource.Steam,Array.Empty<ProgressOperation>(),true,now.AddSeconds(6),new HashSet<string>());
            Assert(progress.Operations.Single().State==ProgressOperationState.Cancelled&&completed.Count==1,"A network estimate cannot confirm completion.");
            progress.Publish(ProgressSource.Steam,Array.Empty<ProgressOperation>(),false);
            progress.Publish(ProgressSource.Browser,new[]{Op("b",ProgressSource.Browser,null,notify:false)},true);progress.Publish(ProgressSource.Browser,Array.Empty<ProgressOperation>(),true);
            Assert(completed.Count==1,"Browser partial-file progress does not synthesize a completion alert.");
            progress.Publish(ProgressSource.Browser,Array.Empty<ProgressOperation>(),false);
            progress.UpdateMayBi(new UrlDownloadSnapshot("downloading","file.zip",50,100,25,2));
            Assert(progress.Operations.Single().Fraction==.5&&progress.Operations[0].Source==ProgressSource.MayBi);
            progress.UpdateMayBi(new UrlDownloadSnapshot("completed","file.zip",100,100,25,0));
            Assert(!progress.Any&&completed.Count==1);
            progress.Dispose();
        });
        test("Transfers that reappear get a fresh grace period and a confirmed Steam install can finish between polls",()=>
        {
            using var progress=new ProgressActivities(Dispatcher.CurrentDispatcher);
            var now=DateTimeOffset.UtcNow;var operation=new ProgressOperation("steam:1",ProgressSource.Steam,"Game",.5,50,100,0,null,"Installing");
            var completed=new List<ProgressOperation>();progress.Completed+=completed.Add;
            void Sample(int seconds,params ProgressOperation[] items)=>progress.Publish(ProgressSource.Steam,items,true,now.AddSeconds(seconds));
            Sample(0,operation);Sample(1);Sample(3,operation);Sample(5);
            Assert(progress.Any&&completed.Count==0,"Reappearing transfers reset the grace timer.");
            progress.Publish(ProgressSource.Steam,Array.Empty<ProgressOperation>(),true,now.AddSeconds(6),new HashSet<string>{operation.Id});
            Assert(progress.Operations.Single().State==ProgressOperationState.Completed&&completed.Single().Fraction==1&&completed[0].Verb=="Installing");
            Sample(7);Assert(completed.Count==1,"A confirmed operation is announced only once.");
        });
        test("Closed island and hover card texts summarize transfers",()=>
        {
            var game=new ProgressOperation("s",ProgressSource.Steam,"Game",.634,43_000_000_000,68_000_000_000,18_900_000,1380,"Downloading");
            string closed=ProgressText.Closed(new[]{game});
            Assert(closed=="63% · Game",closed);
            string detail=ProgressText.Detail(game);
            Assert(detail.Contains(" of ")&&detail.Contains("GB")&&detail.Contains("min"),detail);
            var browser=new ProgressOperation("b",ProgressSource.Browser,"setup.exe",null,212_000_000,null,0,null);
            Assert(ProgressText.Closed(new[]{game,browser})=="2 downloads");
            Localization.Configure(new Settings{UiLanguage="ru"});
            try
            {
                string Count(int n)=>ProgressText.Closed(Enumerable.Range(0,n).Select(i=>game with{Id="g"+i}).ToArray()).Split(' ')[1];
                Assert(Count(2)=="загрузки"&&Count(5)=="загрузок"&&Count(21)=="загрузка"&&Count(11)=="загрузок","Russian plural forms");
            }
            finally{Localization.Configure(new Settings{UiLanguage="en"});}
            string row=ProgressText.RowDetail(game);Assert(row.Contains(" of ")&&row.EndsWith("23 minutes")&&!row.Contains("/s"),row);
            Assert(ProgressText.TimeWords(20)=="20 seconds"&&ProgressText.TimeWords(1)=="1 second"&&ProgressText.TimeWords(3700)=="1 h 1 min");
            Assert(TransferBadge.For(browser with{Name="Photo.ZIP"}).Icon=="archive"&&TransferBadge.For(game).Icon=="gamepad"&&TransferBadge.For(browser with{Name="no extension"}).Icon==browser.Icon);
            var plain=new Settings();Assert(ReferenceEquals(ThemePalette.ProgressBrush(plain),ThemePalette.ProgressBlue),"The default progress line is not blue.");
            ThemePalette.SetOwn(ThemeSurface.Island,plain,"#FF8800");Assert(ThemePalette.ProgressBrush(plain).Color.ToString()=="#FFFF8800","The progress line ignored the island accent.");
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
    private static bool WaitFor(Func<bool> condition,double seconds)
    {
        var frame=new DispatcherFrame();var elapsed=Stopwatch.StartNew();
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(25)};
        timer.Tick+=(_,_)=>{if(condition()||elapsed.Elapsed.TotalSeconds>=seconds)frame.Continue=false;};
        timer.Start();
        try{Dispatcher.PushFrame(frame);return condition();}
        finally{timer.Stop();}
    }
    [DllImport("winsqlite3.dll",EntryPoint="sqlite3_open",CallingConvention=CallingConvention.Cdecl)]
    private static extern int OpenTestDatabase([MarshalAs(UnmanagedType.LPUTF8Str)]string path,out IntPtr db);
    [DllImport("winsqlite3.dll",EntryPoint="sqlite3_exec",CallingConvention=CallingConvention.Cdecl)]
    private static extern int ExecuteTestSql(IntPtr db,[MarshalAs(UnmanagedType.LPUTF8Str)]string sql,IntPtr callback,IntPtr context,IntPtr error);
    [DllImport("winsqlite3.dll",EntryPoint="sqlite3_close",CallingConvention=CallingConvention.Cdecl)]
    private static extern int CloseTestDatabase(IntPtr db);
}

internal sealed class CopyTile:System.Windows.Controls.StackPanel
{
    protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer()=>new Peer(this);
    private sealed class Peer(CopyTile owner):System.Windows.Automation.Peers.FrameworkElementAutomationPeer(owner)
    {
        protected override string GetClassNameCore()=>"OperationTileDialog";
    }
}
