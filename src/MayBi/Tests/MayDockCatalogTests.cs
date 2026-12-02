using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MayBi;

internal static class MayDockCatalogTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string message){if(!value)throw new Exception(message);}
        static void Pump(Func<bool> finished,int timeout)
        {
            var frame=new DispatcherFrame();long deadline=Environment.TickCount64+timeout;
            var timer=new DispatcherTimer(DispatcherPriority.Background,Dispatcher.CurrentDispatcher){Interval=TimeSpan.FromMilliseconds(10)};
            timer.Tick+=(_,_)=>{if(finished()||Environment.TickCount64>=deadline){timer.Stop();frame.Continue=false;}};
            timer.Start();try{Dispatcher.PushFrame(frame);}finally{timer.Stop();}
        }
        test("Library artwork cache shares pending decodes bounds memory and releases entries on refresh",()=>
        {
            var cache=new MayDockLibraryArtworkCache();int reads=0;
            var pending=new TaskCompletionSource<BitmapSource?>();
            Task<BitmapSource?> Read(){reads++;return pending.Task;}
            var first=cache.GetAsync("synthetic",Read);
            Assert(ReferenceEquals(first,cache.GetAsync("SYNTHETIC",Read))&&reads==1,"Concurrent requests duplicated artwork decoding.");
            pending.SetResult(null);
            Assert(ReferenceEquals(first,cache.GetAsync("synthetic",Read))&&reads==1,"Page return decoded the same artwork again.");
            for(int i=0;i<MayDockLibraryArtworkCache.Limit;i++)cache.GetAsync("other:"+i,()=>Task.FromResult<BitmapSource?>(null));
            cache.GetAsync("synthetic",Read);Assert(reads==2,"Old entries were retained past the artwork limit.");
            cache.Clear();cache.GetAsync("synthetic",Read);Assert(reads==3,"Refresh or close did not release artwork entries.");
        });
        test("Library artwork keys detect edited URL files referenced icon files and custom artwork",()=>
        {
            string folder=Path.Combine(Path.GetTempPath(),"MayBi-artwork-synthetic-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
            string link=Path.Combine(folder,"Game.url"),icon=Path.Combine(folder,"Game.ico"),custom=Path.Combine(folder,"Custom.png");
            try
            {
                File.WriteAllText(link,"[InternetShortcut]\r\nURL=steam://rungameid/42\r\nIconFile="+icon+"\r\n");File.WriteAllBytes(icon,[1]);File.WriteAllBytes(custom,[1]);
                var item=new Shortcut{Name="Synthetic",Target=link};
                string Key(string? path=null)=>MayDockLibraryIcons.ArtworkKey(item,path,256);
                string initial=Key();File.AppendAllText(link,"IconIndex=0\r\n");string changedLink=Key();
                Assert(initial!=changedLink,"Editing an InternetShortcut reused stale artwork.");
                File.WriteAllBytes(icon,[1,2]);Assert(changedLink!=Key(),"Editing the URL's local icon reused stale artwork.");
                string customKey=Key(custom);File.SetLastWriteTimeUtc(custom,File.GetLastWriteTimeUtc(custom).AddSeconds(2));
                Assert(customKey!=Key(custom),"Replacing a same-sized custom image reused stale artwork.");
                string present=Key(custom);File.Delete(custom);Assert(present!=Key(custom),"Removed custom artwork did not invalidate its fallback.");
                Assert(Key()!=MayDockLibraryIcons.ArtworkKey(item,null,144),"Different requested artwork sizes shared a cache entry.");
            }
            finally{foreach(var file in Directory.GetFiles(folder))File.Delete(file);Directory.Delete(folder);}
        });
        test("Library monitor debounces real synthetic shortcut arrival and stops after disposal",()=>
        {
            string folder=Path.Combine(Path.GetTempPath(),"MayBi-watch-synthetic-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
            int refreshes=0;
            using var monitor=new MayDockLibraryMonitor(Dispatcher.CurrentDispatcher,()=>refreshes++,[(folder,false)],TimeSpan.FromMilliseconds(120),TimeSpan.FromMinutes(1),false);
            try
            {
                File.WriteAllText(Path.Combine(folder,"Installer.exe"),"synthetic");Pump(()=>false,200);
                Assert(refreshes==0,"Arbitrary executable arrival triggered library discovery.");
                string first=Path.Combine(folder,"Arrival.lnk"),renamed=Path.Combine(folder,"Renamed.lnk");
                File.WriteAllText(first,"synthetic");File.AppendAllText(first," changed");File.Move(first,renamed);
                Pump(()=>refreshes>0,3000);Pump(()=>false,250);
                Assert(refreshes==1,"Shortcut creation/change/rename burst did not produce one debounced refresh.");
                monitor.Dispose();File.Move(renamed,Path.Combine(folder,"After-dispose.lnk"));Pump(()=>false,250);
                Assert(refreshes==1,"Disposed monitor continued scheduling discovery.");
            }
            finally{monitor.Dispose();foreach(var file in Directory.GetFiles(folder))File.Delete(file);Directory.Delete(folder);}
        });
        test("Library folds Discord self-launch aliases but retains channels profiles and other arguments",()=>
        {
            const string executable=@"C:\Synthetic\Discord\Discord.exe";
            string? Base(string args)=>MayDockLibraryCatalog.LaunchIdentity(executable,args);
            Assert(Base("")==Base("--processStart Discord.exe")&&Base("")==Base("--processStart \"Discord.exe\""),"Observed Discord aliases were duplicated.");
            Assert(Base("")!=Base("--processStart Discord.exe --profile secondary")&&Base("")!=Base("--processStart DiscordCanary.exe"),"Distinct Discord launcher was folded.");
            Assert(Base("")!=MayDockLibraryCatalog.LaunchIdentity(@"C:\Synthetic\DiscordCanary\Discord.exe",""),"Separate installation was lost.");
            Assert(MayDockLibraryCatalog.LaunchIdentity(@"C:\Synthetic\Other.exe","")!=MayDockLibraryCatalog.LaunchIdentity(@"C:\Synthetic\Other.exe","--processStart Other.exe"),"Unknown application arguments were guessed equivalent.");
            var entries=new[]{new Shortcut{Name="Discord",Target=@"C:\Synthetic\Root.lnk"},new Shortcut{Name="Discord",Target=@"C:\Synthetic\Folder.lnk"},new Shortcut{Name="Discord profile",Target=@"C:\Synthetic\Profile.lnk"}};
            var result=MayDockLibraryCatalog.Deduplicate(entries,item=>Base(item==entries[0]?"":item==entries[1]?"--processStart Discord.exe":"--profile secondary"));
            Assert(result.Count==2,"Duplicate launch cards or a missing profile remain.");
        });
        test("Library recognizes explicit packaged aliases and retains argument launch variants",()=>
        {
            const string appId="Synthetic.App_abc123!Main";
            var id=MayDockLibraryCatalog.ShortcutIdentity(appId,@"C:\Synthetic\Application.exe","");
            Assert(id==MayDockLibraryCatalog.LaunchIdentity("shell:AppsFolder\\"+appId,""),"Packaged shortcut and AppsFolder identities differ.");
            Assert(id==MayDockLibraryCatalog.LaunchIdentity(@"C:\Windows\explorer.exe","shell:AppsFolder\\"+appId),"Explicit shell activation was not recognized.");
            Assert(id!=MayDockLibraryCatalog.ShortcutIdentity(appId,@"C:\Synthetic\Application.exe","--profile work"),"Packaged profile launch became the generic application.");
            Assert(id!=MayDockLibraryCatalog.LaunchIdentity("shell:AppsFolder\\"+appId,"--profile work"),"Explicit package arguments were discarded.");
        });
        test("Library shortcut scanning stays within registered roots and respects desktop depth cancellation",()=>
        {
            string folder=Path.Combine(Path.GetTempPath(),"MayBi-catalog-synthetic-"+Guid.NewGuid().ToString("N"));
            var nested=Path.Combine(folder,"Nested");Directory.CreateDirectory(nested);
            try
            {
                foreach(var name in new[]{"Application.lnk","Game.url","Installer.exe","Notes.txt"})File.WriteAllText(Path.Combine(folder,name),"synthetic");
                File.WriteAllText(Path.Combine(nested,"Nested.lnk"),"synthetic");
                var desktop=new List<InstalledApp>();WindowsAppCatalog.Scan(folder,desktop,CancellationToken.None,false);
                var menu=new List<InstalledApp>();WindowsAppCatalog.Scan(folder,menu,CancellationToken.None,true);
                Assert(desktop.Count==2&&menu.Count==3&&menu.All(a=>Path.GetExtension(a.Target) is ".lnk" or ".url"),"Scan indexed executables or ignored the declared shortcut depth.");
                using var cancellation=new CancellationTokenSource();cancellation.Cancel();bool canceled=false;
                try{WindowsAppCatalog.Scan(folder,menu,cancellation.Token,true);}catch(OperationCanceledException){canceled=true;}
                Assert(canceled,"Canceled scan continued reading shortcut roots.");
                Assert(!MayDockLibraryMonitor.Relevant(Path.Combine(folder,"Installer.exe"))&&MayDockLibraryMonitor.Relevant(Path.Combine(folder,"Application.lnk")),"Download/executable events triggered shortcut discovery.");
            }
            finally
            {
                File.Delete(Path.Combine(nested,"Nested.lnk"));Directory.Delete(nested);
                foreach(var file in Directory.GetFiles(folder))File.Delete(file);Directory.Delete(folder);
            }
        });
        test("Library registered launch discovery accepts only existing local executable paths",()=>
        {
            string folder=Path.Combine(Path.GetTempPath(),"MayBi-registered-synthetic-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
            string file=Path.Combine(folder,"Synthetic.exe");File.WriteAllBytes(file,[0,1,2]);
            try
            {
                Assert(MayDockRegisteredApps.Executable("\""+file+"\"")==file,"Quoted registered application path was rejected.");
                Assert(MayDockRegisteredApps.Executable(file+" --uninstall")==null&&MayDockRegisteredApps.Executable(@"\\server\share\App.exe")==null&&MayDockRegisteredApps.Executable(Path.Combine(folder,"Absent.exe"))==null,"Command, network or missing executable entered the installed catalog.");
            }
            finally{File.Delete(file);Directory.Delete(folder);}
        });
    }
}
