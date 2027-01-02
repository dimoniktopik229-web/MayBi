using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class PersistenceTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value){if(!value)throw new Exception("Assertion failed");}
        void Fixture(string name,Action<string> run)=>test(name,()=>
        {
            string root=Path.Combine(Path.GetTempPath(),"MayBi-persistence-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
            try{run(root);}finally{foreach(string file in Directory.EnumerateFiles(root,"*",SearchOption.AllDirectories))File.SetAttributes(file,FileAttributes.Normal);Directory.Delete(root,true);}
        });
        Fixture("Migration fresh copy rebases only internal clipboard images and retains legacy",root=>
        {
            string legacy=Path.Combine(root,"LumaIsland"),next=Path.Combine(root,"MayBi");var old=new Store(legacy);
            string images=Path.Combine(legacy,"clipboard-images");Directory.CreateDirectory(images);string image=Path.Combine(images,"test.png");File.WriteAllBytes(image,new byte[]{1,2,3});
            old.Save("settings",new Settings{Width=311,AutoStart=true,ClipboardHistory=true,Shortcuts=new(){new(){Name="External",Target=image}}});
            old.Save("productivity",new ProductivityData{Note="private",Tasks=new(){new(){Text="keep"}},Shelf=new(){new(){Path=image}},Clips=new(){new(){Kind="image",ImagePath=image},new(){Kind="image",ImagePath=Path.Combine(root,"outside.png")}}});
            old.Save("activities",new {Activities=new[]{new {Name="Keep",Steps=new[]{new {Target=new {Name="Keep",Target=image}}}}}});
            var migrated=Store.Migrate(legacy,next);var data=migrated.Load<ProductivityData>("productivity");var settings=migrated.Load<Settings>("settings");
            Assert(migrated.DirectoryPath==next && Directory.Exists(legacy) && File.Exists(image) && settings.Width==311 && settings.AutoStart && settings.ClipboardHistory);
            Assert(data.Clips[0].ImagePath==Path.Combine(next,"clipboard-images","test.png") && data.Clips[1].ImagePath==Path.Combine(root,"outside.png") && data.Shelf[0].Path==image && settings.Shortcuts[0].Target==image && data.Note=="private" && data.Tasks.Count==1);
            Assert(File.ReadAllText(Path.Combine(next,"activities.json"))==File.ReadAllText(Path.Combine(legacy,"activities.json")));
        });
        Fixture("Migration ignores interrupted staging and never merges existing destination",root=>
        {
            string legacy=Path.Combine(root,"legacy"),next=Path.Combine(root,"next");new Store(legacy).Save("settings",new Settings{Width=301});Directory.CreateDirectory(next+".migration-interrupted");File.WriteAllText(Path.Combine(next+".migration-interrupted","settings.json"),"{broken");
            var migrated=Store.Migrate(legacy,next);Assert(migrated.Load<Settings>("settings").Width==301);
            new Store(next).Save("settings",new Settings{Width=322});var existing=Store.Migrate(legacy,next);Assert(existing.Load<Settings>("settings").Width==322 && existing.Warning!.Contains("Both"));
        });
        Fixture("Migration invalid JSON or blocked destination falls back with warning",root=>
        {
            string legacy=Path.Combine(root,"legacy"),next=Path.Combine(root,"next");var old=new Store(legacy);old.Save("settings",new Settings{Width=301});File.WriteAllText(Path.Combine(legacy,"broken.json"),"{broken");
            var failed=Store.Migrate(legacy,next);Assert(failed.DirectoryPath==legacy && failed.Warning!=null && !Directory.Exists(next) && failed.Load<Settings>("settings").Width==301);
            File.Delete(Path.Combine(legacy,"broken.json"));File.WriteAllText(Path.Combine(legacy,"productivity.json"),"{\"Tasks\":\"invalid\"}");failed=Store.Migrate(legacy,next);Assert(failed.DirectoryPath==legacy && failed.Warning!=null && !Directory.Exists(next));File.Delete(Path.Combine(legacy,"productivity.json"));File.SetAttributes(Path.Combine(legacy,"settings.json"),FileAttributes.ReadOnly);failed=Store.Migrate(legacy,next);Assert(failed.DirectoryPath==legacy && failed.Warning!=null && !Directory.Exists(next));File.SetAttributes(Path.Combine(legacy,"settings.json"),FileAttributes.Normal);File.WriteAllText(next,"blocked");File.SetAttributes(next,FileAttributes.ReadOnly);
            failed=Store.Migrate(legacy,next);Assert(failed.DirectoryPath==legacy && failed.Warning!=null && failed.Load<Settings>("settings").Width==301);
        });
        Fixture("Explicit Store path does not migrate sibling legacy data",root=>
        {string legacy=Path.Combine(root,"LumaIsland"),next=Path.Combine(root,"MayBi");new Store(legacy).Save("settings",new Settings{Width=301});var isolated=new Store(next);Assert(isolated.Load<Settings>("settings").Width==400 && !File.Exists(Path.Combine(next,"settings.json")));});
        Fixture("Reset category all and restore preserve capture startup shortcuts and personal files",root=>
        {
            var store=new Store(root);var settings=new Settings{Width=333,Accent="#112233",SettingsMaterial="Native Mica",AutoStart=true,ClipboardHistory=true,Shortcuts=new(){new(){Name="Keep",Target="external"}}};
            store.Save("productivity",new ProductivityData{Note="keep",Tasks=new(){new(){Text="keep"}},Clips=new(){new(){Text="keep"}}});string before=File.ReadAllText(Path.Combine(root,"productivity.json"));
            PreferenceReset.Reset(store,settings,"Appearance");Assert(settings.Width==333 && settings.Accent=="#FFFFFF" && settings.SettingsMaterial=="Native Mica" && settings.AutoStart && settings.ClipboardHistory && settings.Shortcuts[0].Target=="external");
            PreferenceReset.Restore(store,settings);Assert(settings.Accent=="#112233" && settings.Width==333 && settings.SettingsMaterial=="Native Mica");
            PreferenceReset.Reset(store,settings,"SettingsWindowAppearance");Assert(settings.Accent=="#112233" && SettingsBackdrop.Requested(settings)=="Solid");
            PreferenceReset.Restore(store,settings);Assert(settings.SettingsMaterial=="Native Mica");
            PreferenceReset.Reset(store,settings,null);Assert(settings.Width==400 && settings.Accent=="#FFFFFF" && settings.AutoStart && settings.ClipboardHistory && settings.Shortcuts[0].Target=="external" && before==File.ReadAllText(Path.Combine(root,"productivity.json")));
            settings.ClipboardHistory=false;settings.AutoStart=false;PreferenceReset.Restore(store,settings);Assert(settings.Width==333 && !settings.ClipboardHistory && !settings.AutoStart);
        });
        Fixture("Pre-material preference backups restore the original solid Settings surface",root=>
        {
            var store=new Store(root);var old=System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(new Settings{Width=333}))!;
            old.AsObject().Remove("SettingsMaterial");File.WriteAllText(Path.Combine(root,"preference-backup.json"),old.ToJsonString());
            var settings=new Settings{SettingsMaterial="Native Acrylic"};PreferenceReset.Restore(store,settings);
            Assert(settings.Width==333 && SettingsBackdrop.Requested(settings)=="Solid");
        });
        Fixture("Start reset covers its background and old backups keep the new preferences",root=>
        {
            var store=new Store(root);
            var settings=new Settings{StartBackgroundPath="synthetic.png",StartBackgroundDim=12,StartBackgroundSaturation=80,StartBackgroundOpacity=63,StartBackgroundBlur=14,StartBackgroundFit="Contain"};
            PreferenceReset.Reset(store,settings,"StartMenu");
            Assert(settings.StartBackgroundPath=="" && settings.StartBackgroundDim==48 && settings.StartBackgroundSaturation==100 && settings.StartBackgroundOpacity==100 && settings.StartBackgroundBlur==0 && settings.StartBackgroundFit=="Cover");
            PreferenceReset.Restore(store,settings);
            Assert(settings.StartBackgroundPath=="synthetic.png" && settings.StartBackgroundDim==12 && settings.StartBackgroundSaturation==80 && settings.StartBackgroundOpacity==63 && settings.StartBackgroundBlur==14 && settings.StartBackgroundFit=="Contain");
            var older=System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(new Settings{Width=344}))!.AsObject();
            foreach(var key in older.Select(entry=>entry.Key).Where(key=>key.StartsWith("StartBackground",StringComparison.Ordinal)).ToArray())older.Remove(key);
            File.WriteAllText(Path.Combine(root,"preference-backup.json"),older.ToJsonString());
            PreferenceReset.Restore(store,settings);
            Assert(settings.Width==344 && settings.StartBackgroundPath=="synthetic.png" && settings.StartBackgroundOpacity==63 && settings.StartBackgroundBlur==14 && settings.StartBackgroundFit=="Contain");
        });
        Fixture("Start photo effects normalize legacy and invalid values without changing other Start background preferences",root=>
        {
            var older=JsonSerializer.Deserialize<Settings>("{\"StartBackgroundDim\":21,\"StartBackgroundFit\":\"Contain\"}")!;older.Normalize();
            Assert(older.StartBackgroundOpacity==100 && older.StartBackgroundBlur==0 && older.StartBackgroundDim==21 && older.StartBackgroundFit=="Contain");
            var settings=new Settings{StartBackgroundOpacity=double.NaN,StartBackgroundBlur=double.PositiveInfinity};settings.Normalize();
            Assert(settings.StartBackgroundOpacity==100 && settings.StartBackgroundBlur==0);
            settings.StartBackgroundOpacity=-1;settings.StartBackgroundBlur=31;settings.Normalize();
            Assert(settings.StartBackgroundOpacity==0 && settings.StartBackgroundBlur==30);
            settings.StartBackgroundOpacity=101;settings.StartBackgroundBlur=-1;settings.Normalize();
            Assert(settings.StartBackgroundOpacity==100 && settings.StartBackgroundBlur==0);
            settings.StartBackgroundOpacity=63;settings.StartBackgroundBlur=14;var store=new Store(root);store.Save("settings",settings);
            var loaded=store.Load<Settings>("settings");loaded.Normalize();Assert(loaded.StartBackgroundOpacity==63 && loaded.StartBackgroundBlur==14);
        });
        Fixture("Backup save errors abort reset and invalid restore leaves settings intact",root=>
        {
            var store=new Store(root);var settings=new Settings{Width=333};store.Save("settings",settings);string before=File.ReadAllText(Path.Combine(root,"settings.json"));Directory.CreateDirectory(Path.Combine(root,"preference-backup.json"));
            bool failed=false;try{PreferenceReset.Reset(store,settings,null);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){failed=true;}Assert(failed && settings.Width==333 && before==File.ReadAllText(Path.Combine(root,"settings.json")));
            Directory.Delete(Path.Combine(root,"preference-backup.json"));File.WriteAllText(Path.Combine(root,"preference-backup.json"),"{\"Width\":299}");failed=false;try{PreferenceReset.Restore(store,settings);}catch(InvalidDataException){failed=true;}Assert(failed && settings.Width==333 && before==File.ReadAllText(Path.Combine(root,"settings.json")));
        });
        Fixture("Preference reset and restore keep local history collection and retention choices",root=>
        {
            var store=new Store(root);var settings=new Settings{PersistNotificationHistory=true,NotificationHistoryRetentionDays=25,LocalActivityHistory=true,LocalAppUsageHistory=true,LocalActivityRetentionDays=20};
            PreferenceReset.Reset(store,settings,null);
            Assert(settings.PersistNotificationHistory && settings.NotificationHistoryRetentionDays==25 && settings.LocalActivityHistory && settings.LocalAppUsageHistory && settings.LocalActivityRetentionDays==20);
            settings.PersistNotificationHistory=false;settings.NotificationHistoryRetentionDays=15;settings.LocalActivityHistory=false;settings.LocalAppUsageHistory=false;settings.LocalActivityRetentionDays=16;
            PreferenceReset.Restore(store,settings);
            Assert(!settings.PersistNotificationHistory && settings.NotificationHistoryRetentionDays==15 && !settings.LocalActivityHistory && !settings.LocalAppUsageHistory && settings.LocalActivityRetentionDays==16);
        });
        Fixture("A reset of all settings keeps the clipboard history and every clipboard choice",root=>
        {
            var store=new Store(root);
            var settings=new Settings{Width=333,ClipboardHistory=true,ClipboardKeepCount=100,ClipboardKeepImages=false,ClipboardSkipPasswords=false,
                ClipboardExcludedApps=new(){"synthetic-vault.exe"},ClipboardTemporaryMinutes=30,ClipboardTemporaryClearOnLock=false};
            using(var service=new ProductivityService(store,_=>{},false))
            {
                service.ApplyClipboardSettings(settings);service.SetClipboardEnabled(true);
                for(int i=0;i<81;i++)Assert(service.IngestText("synthetic item "+i));
                service.ToggleClipPin(service.Clips[^1].Id);
                PreferenceReset.Reset(store,settings,null);
                service.ApplyClipboardSettings(settings);service.SetClipboardEnabled(settings.ClipboardHistory);
            }
            Assert(settings.Width==400 && settings.ClipboardHistory && settings.ClipboardKeepCount==100 && !settings.ClipboardKeepImages && !settings.ClipboardSkipPasswords &&
                settings.ClipboardExcludedApps.SequenceEqual(new[]{"synthetic-vault.exe"}) && settings.ClipboardTemporaryMinutes==30 && !settings.ClipboardTemporaryClearOnLock);
            using(var reopened=new ProductivityService(new Store(root),_=>{},false))Assert(reopened.Clips.Count==81 && reopened.Clips.Count(clip=>clip.Pinned)==1);
            // A full copy still carries these choices, the last backup still brings them back, and the section can still be reset by itself.
            Assert(SettingsBackupFile.ImportCandidate(SettingsBackupFile.Export(settings,null),new Settings(),out _).ClipboardKeepCount==100);
            PreferenceReset.Reset(store,settings,"Clipboard");Assert(settings.ClipboardKeepCount==50 && settings.ClipboardExcludedApps.Count==0 && settings.ClipboardTemporaryMinutes==10);
            PreferenceReset.Restore(store,settings);Assert(settings.ClipboardKeepCount==100 && settings.ClipboardExcludedApps.Count==1);
            // An older backup deletes nothing from the history and records nothing that is kept out of it now.
            store.Save("preference-backup",new Settings{Width=333,ClipboardKeepCount=50,ClipboardSkipPasswords=false});settings.ClipboardSkipPasswords=true;
            PreferenceReset.Restore(store,settings);
            Assert(settings.Width==333 && settings.ClipboardKeepCount==100 && settings.ClipboardSkipPasswords && settings.ClipboardExcludedApps.SequenceEqual(new[]{"synthetic-vault.exe"}));
            Assert(!PreferenceReset.Summary(null).Contains("Clipboard: ",StringComparison.Ordinal) && PreferenceReset.Summary(null).Contains("clipboard capture/history",StringComparison.Ordinal));
        });
        test("Reset category map covers all resettable preferences exactly once",()=>
        {var excluded=new[]{"AutoStart","StartupMode","ClipboardHistory","CursorOwnFiles","Shortcuts","LocalActivityHistory","LocalAppUsageHistory","LocalActivityRetentionDays","PersistNotificationHistory","NotificationHistoryRetentionDays","MayDockDesignVersion","MayDockLibraryInitialized","MayDockLibraryApps","MayDockLibraryKnownIds","MayDockLibraryPageBreaks","MayDockLibraryCatalog","MayDockLibraryPersonalInitialized","MayDockLibraryLegacyApps","MayDockLibraryLegacyPageBreaks","MayDockLibraryPositions","MayDockCategoryOverrides","MayDockLibraryAllLayoutInitialized","MayDockLibraryClearMigrated","MayFinderLineCleared"};var keys=PreferenceReset.Categories.Values.SelectMany(v=>v).ToArray();Assert(keys.Distinct().Count()==keys.Length && typeof(Settings).GetProperties().Where(p=>p.CanWrite && !excluded.Contains(p.Name)).All(p=>PreferenceReset.ResettableKeys.Contains(p.Name)));});
        Fixture("Feature settings reset in their owning categories and legacy backups keep newer choices",root=>
        {
            var store=new Store(root);var settings=new Settings{AdaptiveContrast="Manual",PetEditorHat=true,ContextSuggestionsEnabled=true,VideoModeEnabled=true,LocalRulesEnabled=true};
            PreferenceReset.Reset(store,settings,"Appearance");
            Assert(settings.AdaptiveContrast=="Auto" && settings.PetEditorHat && settings.ContextSuggestionsEnabled && settings.VideoModeEnabled && settings.LocalRulesEnabled);
            PreferenceReset.Restore(store,settings);
            Assert(settings.AdaptiveContrast=="Manual" && settings.PetEditorHat);
            PreferenceReset.Reset(store,settings,"IslandPet");
            Assert(settings.AdaptiveContrast=="Manual" && !settings.PetEditorHat);
            PreferenceReset.Restore(store,settings);
            Assert(settings.AdaptiveContrast=="Manual" && settings.PetEditorHat);
            var old=System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(new Settings{Width=333}))!.AsObject();
            foreach(var key in new[]{"AdaptiveContrast","PetEditorHat","ContextSuggestionsEnabled","VideoModeEnabled","LocalRulesEnabled"})old.Remove(key);
            File.WriteAllText(Path.Combine(root,"preference-backup.json"),old.ToJsonString());
            PreferenceReset.Restore(store,settings);
            Assert(settings.Width==333 && settings.AdaptiveContrast=="Manual" && settings.PetEditorHat && settings.ContextSuggestionsEnabled && settings.VideoModeEnabled && settings.LocalRulesEnabled);
        });
        // The caller must never wait for the disk, the lock of another MayBi process or an older write.
        static FileStream Hold(string root)=>new(Path.Combine(root,".store-write.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        static double Milliseconds(Action run){var clock=System.Diagnostics.Stopwatch.StartNew();run();return clock.Elapsed.TotalMilliseconds;}
        Fixture("A busy profile holds neither the interface nor the last settings value",root=>
        {
            var store=new Store(root);var settings=new Settings{Width=300};store.Save("settings",settings);
            var answers=new System.Collections.Concurrent.ConcurrentQueue<(double Width,Exception? Error)>();double worst=0;
            using(var held=Hold(root))
            {
                for(int width=301;width<=315;width++)
                {
                    double value=settings.Width=width;
                    worst=Math.Max(worst,Milliseconds(()=>store.SaveLater("settings",settings,error=>answers.Enqueue((value,error)))));
                    System.Threading.Thread.Sleep(100);
                }
                // What changes after the snapshot is not part of it.
                settings.Width=399;
                Assert(File.ReadAllText(Path.Combine(root,"settings.json")).Contains("\"Width\": 300,"));
            }
            Assert(store.Flush(Store.WaitLimit));
            Console.WriteLine("SaveLater under a held lock: worst "+worst.ToString("0.0")+" ms");
            Assert(worst<250);
            // Only the newest snapshot is written, and only it answers.
            Assert(answers.Count==1 && answers.TryPeek(out var answer) && answer==(315,null));
            Assert(new Store(root).Load<Settings>("settings").Width==315);
        });
        Fixture("A direct settings save is never overwritten by an older waiting one",root=>
        {
            var store=new Store(root);var settings=new Settings{Width=300};store.Save("settings",settings);
            Exception? failure=new Exception("no answer");
            var held=Hold(root);
            settings.Width=310;store.SaveLater("settings",settings,error=>failure=error);
            var release=System.Threading.Tasks.Task.Run(async()=>{await System.Threading.Tasks.Task.Delay(300);held.Dispose();});
            settings.Width=320;store.Save("settings",settings);release.Wait();
            Assert(store.Flush(Store.WaitLimit) && failure==null && new Store(root).Load<Settings>("settings").Width==320);
            // Reading waits for the value that was accepted last.
            settings.Width=330;store.SaveLater("settings",settings,_=>{});
            Assert(store.Load<Settings>("settings").Width==330);
        });
        Fixture("A direct save that fails leaves the accepted value waiting for the disk",root=>
        {
            var store=new Store(root);var settings=new Settings{Width=300};store.Save("settings",settings);
            var held=Hold(root);
            store.SaveLater("settings",new Settings{Width=310},_=>{});
            var release=System.Threading.Tasks.Task.Run(async()=>{await System.Threading.Tasks.Task.Delay(300);held.Dispose();});
            // Not a number: JSON refuses it after the profile was already free.
            bool rejected=false;try{store.Save("settings",new Settings{Width=double.NaN});}catch(ArgumentException){rejected=true;}
            release.Wait();
            Assert(rejected && store.Flush(Store.WaitLimit) && new Store(root).Load<Settings>("settings").Width==310);
        });
        Fixture("A background save that fails says so, writes nothing and is made good by the next one",root=>
        {
            var store=new Store(root);var settings=new Settings{Width=300};store.Save("settings",settings);
            Exception? failure=null;int answers=0;
            using(var held=Hold(root))
            {
                settings.Width=310;store.SaveLater("settings",settings,error=>{failure=error;answers++;});
                Assert(store.Flush(Store.WaitLimit));
            }
            Assert(answers==1 && failure is IOException && store.Warning!=null && new Store(root).Load<Settings>("settings").Width==300);
            settings.Width=311;store.SaveLater("settings",settings,error=>{failure=error;answers++;});
            Assert(store.Flush(Store.WaitLimit) && answers==2 && failure==null && new Store(root).Load<Settings>("settings").Width==311);
        });
        Fixture("Background saves keep unknown fields, the last good copy and the block after a failed load",root=>
        {
            string file=Path.Combine(root,"settings.json");
            var store=new Store(root);store.Save("settings",new Settings{Width=300});
            var json=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!;json["FutureField"]="kept";File.WriteAllText(file,json.ToJsonString());
            store.SaveLater("settings",new Settings{Width=310},_=>{});Assert(store.Flush(Store.WaitLimit));
            Assert(File.ReadAllText(file).Contains("\"FutureField\": \"kept\"") && File.ReadAllText(file+".last-good.bak").Contains("\"Width\":300,"));
            File.WriteAllText(file,"{broken");var blocked=new Store(root);var fallback=blocked.Load<Settings>("settings");Exception? failure=null;
            blocked.SaveLater("settings",fallback,error=>failure=error);
            Assert(blocked.Flush(Store.WaitLimit) && failure is StoreDocumentException && File.ReadAllText(file)=="{broken");
        });
        Fixture("Closing waits for the disk no longer than its limit",root=>
        {
            var store=new Store(root);
            using(var held=Hold(root))
            {
                store.SaveLater("settings",new Settings{Width=310},_=>{});bool finished=true;
                Assert(Milliseconds(()=>finished=store.Flush(TimeSpan.FromMilliseconds(200))) is >=150 and <1500 && !finished);
            }
            Assert(store.Flush(Store.WaitLimit) && new Store(root).Load<Settings>("settings").Width==310);
        });
        Fixture("A settings file is saved only when it can be loaded again, and a failed save keeps the last copy",root=>
        {
            string path=Path.Combine(root,"copy"+SettingsBackupFile.Extension);
            // JSON writes a Cyrillic letter as six ASCII characters, so the size is known only from the finished file.
            Settings Sized(int bytes)
            {
                var settings=new Settings{WeatherCity=new string('Ж',1000)};
                int missing=bytes-System.Text.Encoding.UTF8.GetByteCount(SettingsBackupFile.Export(settings,"Weather"));
                settings.WeatherCity+=new string('Ж',missing/6)+new string('x',missing%6);return settings;
            }
            foreach(int size in new[]{SettingsBackupFile.MaxBytes-1,SettingsBackupFile.MaxBytes})
            {
                var fits=Sized(size);SettingsBackupFile.Write(path,fits,"Weather");
                Assert(new FileInfo(path).Length==size);
                Assert(SettingsBackupFile.ImportCandidate(SettingsBackupFile.Read(path),new Settings(),out _).WeatherCity.Length>0);
            }
            var last=File.ReadAllBytes(path);string message="";
            try{SettingsBackupFile.Write(path,Sized(SettingsBackupFile.MaxBytes+1),"Weather");}catch(InvalidDataException error){message=error.Message;}
            Assert(message.Contains(4.1.ToString("0.0",Localization.DisplayCulture)) && File.ReadAllBytes(path).AsSpan().SequenceEqual(last));
            Assert(Directory.GetFiles(root).Length==1);
            // A file made elsewhere may hold the letters themselves: two bytes each.
            string Raw(int bytes){string head="{\"format\":\"maybi.backup.v1\",\"note\":\"",tail="\",\"values\":{\"WeatherCity\":\"Paris\"}}";int rest=bytes-head.Length-tail.Length;return head+new string('Ж',rest/2)+new string('x',rest%2)+tail;}
            bool Loads(string json){try{SettingsBackupFile.ImportCandidate(json,new Settings(),out _);return true;}catch(InvalidDataException){return false;}}
            bool Opens(string json){File.WriteAllText(path,json);try{SettingsBackupFile.Read(path);return true;}catch(InvalidDataException){return false;}}
            foreach(var (size,fits) in new[]{(SettingsBackupFile.MaxBytes-1,true),(SettingsBackupFile.MaxBytes,true),(SettingsBackupFile.MaxBytes+1,false)})
                Assert(Loads(Raw(size))==fits && Opens(Raw(size))==fits);
        });
        Fixture("A settings file cannot put a program on a screen corner",root=>
        {
            var mine=new Settings{HotCornerTopLeft="Open:synthetic-mine.exe"};mine.Normalize();
            var theirs=PreferenceReset.CloneOf(mine);
            theirs.HotCornerTopLeft="Open:synthetic-other.exe -run";theirs.HotCornerTopRight="Open:synthetic-other.exe";theirs.HotCornerBottomLeft="Lock";
            theirs.HotCornerMonitors=new(StringComparer.OrdinalIgnoreCase){["TestScreen"]=new HotCornerSet{TopLeft="Open:synthetic-other.exe",Left="Open:synthetic-other.exe",Right="Lock"}};
            var loaded=SettingsBackupFile.ImportCandidate(SettingsBackupFile.Export(theirs,null),mine,out _);
            Assert(loaded.HotCornerTopLeft==mine.HotCornerTopLeft && loaded.HotCornerTopRight==mine.HotCornerTopRight && loaded.HotCornerBottomLeft=="Lock");
            var screen=loaded.HotCornerMonitors["TestScreen"];
            Assert(screen.TopLeft==mine.HotCornerTopLeft && screen.Left==mine.HotCornerLeft && screen.Right=="Lock");
        });
        Fixture("The restore list names exactly the settings a file would change",root=>
        {
            var mine=new Settings{WeatherCity="Paris"};mine.Normalize();
            List<(string Category,string Key)> Listed(Settings source,string? category)=>
                SettingsBackupFile.Differences(mine,SettingsBackupFile.ImportCandidate(SettingsBackupFile.Export(source,category),mine,out _));
            var other=PreferenceReset.CloneOf(mine);other.MayDockIndependentDisplays=true;
            // This monitor is not connected here.
            other.MayDockDisplayProfiles=[new(){MonitorId="TestScreen",MayDockIconSize=59,MayStagePreviewSize=240}];
            Assert(Listed(other,null).SequenceEqual([(SettingsBackupFile.DisplaysTitle,"MayDockIndependentDisplays"),(SettingsBackupFile.DisplaysTitle,"MayDockDisplayProfiles")]));
            Assert(Localization.Russian.ContainsKey(SettingsBackupFile.DisplaysTitle));
            other.Width=mine.Width+7;other.MayDockIconSize=mine.MayDockIconSize+3;other.WeatherCity="Oslo";
            other.MayDockLibraryUsage[@"D:\Samples\Demo.exe"]=new(){Count=3};
            // Where this PC has Everything, loading a file finds its path anew; the list leaves that key out on purpose.
            var draft=new SettingsDraft(mine);draft.Stage(SettingsBackupFile.ImportCandidate(SettingsBackupFile.Export(other,null),draft.Working,out _));
            Assert(Listed(other,null).Select(item=>item.Key).Order().SequenceEqual(draft.Changes().Where(change=>change.Key!=nameof(Settings.StartEverythingPath)).Select(change=>change.MonitorId==null?change.Key:"MayDockDisplayProfiles").Distinct().Order()));
            Assert(Listed(other,"MayDock").SequenceEqual([("MayDock","MayDockIconSize")]) && Listed(other,"Weather").SequenceEqual([("Weather","WeatherCity")]));
            // An edit that waits in the draft and is still to be tidied up is no difference from the file.
            mine.MayDockIconSize=100000;Assert(Listed(mine,"Weather").Count==0);
        });
        test("Tuck defaults bounds profile and all shortcut conflicts",()=>
        {
            var s=new Settings();Assert(!s.AlwaysTucked && s.TuckEdge==6 && s.HideFullscreen && !s.HideMaximized && s.TuckHotkeyKey=="T");
            s.TuckEdge=1;s.Normalize();Assert(s.TuckEdge==1 && AutoTuckPolicy.Offset(32,s.TuckEdge)==-31);s.TuckEdge=99;s.Normalize();Assert(s.TuckEdge==12 && AutoTuckPolicy.Offset(32,s.TuckEdge)==-20);
            s.AlwaysTucked=true;var other=new Settings();CustomizationProfile.Import(CustomizationProfile.Export(s),other);Assert(other.AlwaysTucked && other.TuckEdge==12);
            s.TuckHotkeyKey="I";Assert(HotkeyPolicy.Conflict(s,"Tuck").Contains("Panel") && HotkeyPolicy.Conflict(s,"Panel").Contains("Tuck"));s.HotkeyEnabled=false;s.TuckHotkeyKey="H";Assert(HotkeyPolicy.Conflict(s,"Tuck").Contains("Visibility"));s.TuckHotkeyEnabled=false;Assert(HotkeyPolicy.Conflict(s,"Visibility")=="");s.HotkeyEnabled=true;s.HotkeyKey="H";Assert(HotkeyPolicy.Conflict(s,"Visibility").Contains("Panel"));
        });
    }
}
