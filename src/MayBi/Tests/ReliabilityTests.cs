using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace MayBi;

// Update safety, local crash reports and the wallpaper support file's write rate.
internal static class ReliabilityTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string reason){if(!value)throw new Exception(reason);}
        static string TempFolder(string name){string path=Path.Combine(Path.GetTempPath(),"MayBi-reliability-tests-"+name+"-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(path);return path;}
        static void Remove(string path){if(Path.GetFullPath(path).StartsWith(Path.GetFullPath(Path.GetTempPath())+"MayBi-reliability-tests-",StringComparison.OrdinalIgnoreCase))Directory.Delete(path,true);}

        test("Update setup stays unchanged from its checksum until setup finishes",()=>
        {
            string folder=TempFolder("pin");
            try
            {
                string setup=Path.Combine(folder,"MayBi-Setup.exe");
                File.WriteAllBytes(setup,new byte[]{1,2,3,4,5});
                string hash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(setup)));
                using(var pinned=OfficialUpdates.Pin(setup))
                {
                    OfficialUpdates.VerifyStream(pinned,hash);
                    Assert(File.ReadAllBytes(setup).Length==5,"Setup could not be read while it was held for the install.");
                    bool Blocked(Action change){try{change();return false;}catch(IOException){return true;}catch(UnauthorizedAccessException){return true;}}
                    Assert(Blocked(()=>File.WriteAllBytes(setup,new byte[]{9})),"Setup could be replaced after its checksum passed.");
                    Assert(Blocked(()=>File.Delete(setup)),"Setup could be deleted after its checksum passed.");
                    Assert(Blocked(()=>File.Move(setup,setup+".old")),"Setup could be renamed after its checksum passed.");
                    bool mismatch=false;
                    try{OfficialUpdates.VerifyStream(pinned,new string('0',64));}catch(InvalidDataException){mismatch=true;}
                    Assert(mismatch,"A wrong checksum was accepted.");
                }
                File.Delete(setup);
            }
            finally{Remove(folder);}
        });

        test("Crash reports stay local, leave out messages and the user's profile path",()=>
        {
            string store=TempFolder("crash");
            try
            {
                string profile=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                Exception error;
                try{throw new InvalidOperationException("secret-message "+Path.Combine(profile,"Videos","private-title.mp4"),new IOException("inner-secret"));}
                catch(Exception thrown){error=thrown;}
                string? path=CrashReports.Write(store,CrashKind.Interface,error);
                Assert(path!=null && File.Exists(path) && Path.GetDirectoryName(path)==CrashReports.Folder(store),"The report was not saved in the local crash folder.");
                string text=File.ReadAllText(path!);
                Assert(text.Contains("MayBi crash report") && text.Contains(OfficialUpdates.InstalledVersion.ToString()),"The report has no version header.");
                Assert(text.Contains("System.InvalidOperationException") && text.Contains("System.IO.IOException"),"The report lost the exception chain.");
                Assert(text.Contains(nameof(ReliabilityTests)),"The report lost the failing code path.");
                Assert(!text.Contains("secret-message") && !text.Contains("inner-secret") && !text.Contains("private-title"),"The report exposed an exception message.");
                Assert(profile.Length<4 || !text.Contains(profile,StringComparison.OrdinalIgnoreCase),"The report exposed the profile path.");
                Assert(CrashReports.Scrub("at "+Path.Combine(profile,"x.cs")+":line 4").StartsWith("at %USERPROFILE%",StringComparison.Ordinal) || profile.Length<4,"Profile paths were not replaced.");
                Assert(CrashReports.Write(store,CrashKind.Interface,error)==null,"A repeating interface failure wrote a second report in the same run.");
                Assert(CrashReports.TakeUnseen(store)==null,"A handled interface failure asked for a notice on the next start.");
                string? fatal=CrashReports.Write(store,CrashKind.Fatal,error);
                Assert(fatal!=null && CrashReports.TakeUnseen(store)==fatal && CrashReports.TakeUnseen(store)==null,"A fatal crash was not announced exactly once.");
                Assert(CrashReports.Latest(store)?.FullName==fatal,"The newest report was not found.");
                for(int n=0;n<CrashReports.KeepReports+5;n++)CrashReports.Save(store,CrashKind.Windows,"synthetic "+n,remember:false);
                Assert(Directory.GetFiles(CrashReports.Folder(store),"crash-*.txt").Length==CrashReports.KeepReports,"Old crash reports were not pruned.");
                Assert(CrashReports.Mine("MayBi.LockScreen.dll") && CrashReports.Mine("MAYBI.exe") && !CrashReports.Mine("explorer.exe"),"Windows event filtering picked the wrong processes.");
            }
            finally{Remove(store);}
        });

        test("Wallpaper support file is rewritten only when its contents change",()=>
        {
            using var files=new WallpaperTests.Fixture();
            string status=Path.Combine(files.Directory,"wallpaper-runtime.json");
            var video=WallpaperLibraryService.Import(files.File("loop.mp4"));
            var settings=new Settings{WallpaperLibrary=new(){video}};
            var desktop=new WallpaperTests.FakeDesktop();
            using var manager=new WallpaperController(settings,_=>{},desktop,runtimeStatusPath:status);
            manager.Apply(video,new[]{desktop.Displays[0]},"Fill",0);manager.Tick();manager.RuntimeStatusIdle.GetAwaiter().GetResult();
            string first=File.ReadAllText(status);
            for(int n=0;n<5;n++)manager.Tick();
            manager.RuntimeStatusIdle.GetAwaiter().GetResult();
            Assert(File.ReadAllText(status)==first,"An unchanged wallpaper rewrote its support file on every tick.");
            desktop.CoveredDisplays.Add("left");manager.Tick();manager.RuntimeStatusIdle.GetAwaiter().GetResult();
            using var changed=JsonDocument.Parse(File.ReadAllText(status));
            Assert(changed.RootElement.GetProperty("Videos")[0].GetProperty("PauseReason").GetString()=="CoveredWindow","A real change was held back.");
            manager.Stop();manager.RuntimeStatusIdle.GetAwaiter().GetResult();
        });
    }
}
