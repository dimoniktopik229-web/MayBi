using System;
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
            Assert(!PreferenceReset.Summary(null).Contains("Clipboard: ",StringComparison.Ordinal) && PreferenceReset.Summary(null).Contains("clipboard capture/history",StringComparison.Ordinal));
        });
        test("Reset category map covers all resettable preferences exactly once",()=>
        {var excluded=new[]{"AutoStart","StartupMode","ClipboardHistory","CursorOwnFiles","Shortcuts","LocalActivityHistory","LocalAppUsageHistory","LocalActivityRetentionDays","PersistNotificationHistory","NotificationHistoryRetentionDays","MayDockDesignVersion","MayDockLibraryInitialized","MayDockLibraryApps","MayDockLibraryKnownIds","MayDockLibraryPageBreaks","MayDockLibraryCatalog","MayDockLibraryPersonalInitialized","MayDockLibraryLegacyApps","MayDockLibraryLegacyPageBreaks","MayDockLibraryPositions","MayDockCategoryOverrides","MayDockLibraryAllLayoutInitialized","MayDockLibraryClearMigrated"};var keys=PreferenceReset.Categories.Values.SelectMany(v=>v).ToArray();Assert(keys.Distinct().Count()==keys.Length && typeof(Settings).GetProperties().Where(p=>p.CanWrite && !excluded.Contains(p.Name)).All(p=>PreferenceReset.ResettableKeys.Contains(p.Name)));});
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
        test("Tuck defaults bounds profile and all shortcut conflicts",()=>
        {
            var s=new Settings();Assert(!s.AlwaysTucked && s.TuckEdge==6 && s.HideFullscreen && !s.HideMaximized && s.TuckHotkeyKey=="T");
            s.TuckEdge=1;s.Normalize();Assert(s.TuckEdge==1 && AutoTuckPolicy.Offset(32,s.TuckEdge)==-31);s.TuckEdge=99;s.Normalize();Assert(s.TuckEdge==12 && AutoTuckPolicy.Offset(32,s.TuckEdge)==-20);
            s.AlwaysTucked=true;var other=new Settings();CustomizationProfile.Import(CustomizationProfile.Export(s),other);Assert(other.AlwaysTucked && other.TuckEdge==12);
            s.TuckHotkeyKey="I";Assert(HotkeyPolicy.Conflict(s,"Tuck").Contains("Panel") && HotkeyPolicy.Conflict(s,"Panel").Contains("Tuck"));s.HotkeyEnabled=false;s.TuckHotkeyKey="H";Assert(HotkeyPolicy.Conflict(s,"Tuck").Contains("Visibility"));s.TuckHotkeyEnabled=false;Assert(HotkeyPolicy.Conflict(s,"Visibility")=="");s.HotkeyEnabled=true;s.HotkeyKey="H";Assert(HotkeyPolicy.Conflict(s,"Visibility").Contains("Panel"));
        });
    }
}
