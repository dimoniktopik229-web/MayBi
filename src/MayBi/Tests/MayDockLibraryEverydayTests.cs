using System;
using System.Linq;

namespace MayBi;

// List view, library shortcut, utility filtering, New labels and themes.
internal static class MayDockLibraryEverydayTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
        test("Library view and shortcut preferences recover from damaged values",()=>
        {
            var s=new Settings{MayDockLibraryView="Table",MayDockLibraryHotkeyModifiers="Win",MayDockLibraryHotkeyKey="F12"};
            MayDockLibraryPreferences.Normalize(s);
            Assert(s.MayDockLibraryView=="Grid"&&s.MayDockLibraryHotkeyModifiers=="Ctrl+Alt"&&s.MayDockLibraryHotkeyKey=="L","Damaged view or shortcut values survived.");
            s.MayDockLibraryView="List";MayDockLibraryPreferences.Normalize(s);Assert(s.MayDockLibraryView=="List","A valid list view was reset.");
        });
        test("Library themes set the shared look and clear page overrides",()=>
        {
            var s=new Settings{MayDockLibraryPages=[new MayDockLibraryPageSettings{Id="a",IconShape="Circle",Blur=70,Shadow=90,LabelMode="Hover"}]};
            Assert(MayDockLibraryThemes.Apply(s,"Neon")&&s.MayDockLibraryIconShape=="Circle"&&s.MayDockLibraryTheme=="Neon","Neon was not applied.");
            var page=s.MayDockLibraryPages[0];
            Assert(page.IconShape=="Inherit"&&page.Blur==null&&page.Shadow==null&&page.LabelMode=="Inherit","A page override survived a theme.");
            Assert(!MayDockLibraryThemes.Apply(s,"Missing"),"An unknown theme was applied.");
            s.MayDockLibraryTheme="Broken";MayDockLibraryPreferences.Normalize(s);Assert(s.MayDockLibraryTheme=="Custom","A damaged theme id was kept.");
        });
        test("Hot corners fire only on the outside edge of the desktop",()=>
        {
            var screens=new[]{new System.Drawing.Rectangle(0,0,1920,1080),new System.Drawing.Rectangle(1920,0,1920,1080)};
            Assert(HotCornerPolicy.Detect(screens,new(0,0),6)==HotCorner.TopLeft,"The outer top-left corner was missed.");
            Assert(HotCornerPolicy.Detect(screens,new(3839,1079),6)==HotCorner.BottomRight,"The outer bottom-right corner was missed.");
            Assert(HotCornerPolicy.Detect(screens,new(1919,0),6)==HotCorner.None&&HotCornerPolicy.Detect(screens,new(1920,1079),6)==HotCorner.None,"A corner between two displays fired.");
            Assert(HotCornerPolicy.Detect(screens,new(500,500),6)==HotCorner.None,"The middle of a screen counted as a corner.");
            var s=new Settings{HotCornerTopLeft="Bogus",HotCornerDelayMs=99999,HotCornerSize=0};HotCornerPolicy.Normalize(s);
            Assert(s.HotCornerTopLeft=="TaskView"&&s.HotCornerDelayMs==2000&&s.HotCornerSize==2,"Damaged corner settings were kept.");
        });
        test("Hot corners look at the pointer less often when it stands still or a game pauses them",()=>
        {
            Assert(HotCornerPolicy.PollInterval(true,0,false)==TimeSpan.FromMilliseconds(120),"A moving pointer was polled slowly.");
            Assert(HotCornerPolicy.PollInterval(false,1500,false)==TimeSpan.FromMilliseconds(120),"A pointer that just stopped was polled slowly.");
            Assert(HotCornerPolicy.PollInterval(false,5000,false)==TimeSpan.FromMilliseconds(400),"A still pointer kept the fast poll.");
            Assert(HotCornerPolicy.PollInterval(true,0,true)==TimeSpan.FromSeconds(1),"A paused corner kept the fast poll.");
        });
        test("The library shortcut takes letters, digits and F-keys, and refuses the rest",()=>
        {
            foreach(string key in WindowsShellHotkeyPolicy.Keys){var s=new Settings{MayDockLibraryHotkeyKey=key};s.Normalize();Assert(s.MayDockLibraryHotkeyKey==key,"The key was refused: "+key);}
            foreach(string? key in new string?[]{"F12","F0","f5","","AB","!",null}){var s=new Settings{MayDockLibraryHotkeyKey=key!};s.Normalize();Assert(s.MayDockLibraryHotkeyKey=="L","A wrong key was kept: "+key);}
            Assert(WindowsShellHotkeyPolicy.KeyCode("L")==0x4C&&WindowsShellHotkeyPolicy.KeyCode("7")==0x37&&WindowsShellHotkeyPolicy.KeyCode("F1")==0x70&&WindowsShellHotkeyPolicy.KeyCode("F11")==0x7A,"A key has a wrong code.");
        });
        test("A silent Win key hook is renewed only when it may be lost",()=>
        {
            Assert(StartKeyHook.NeedsRenewal(false,true,false,1),"A hook Windows dropped stays dead.");
            Assert(!StartKeyHook.NeedsRenewal(true,true,false,1),"A working hook is replaced.");
            Assert(!StartKeyHook.NeedsRenewal(false,false,false,1),"An unused PC is woken.");
            Assert(!StartKeyHook.NeedsRenewal(false,true,true,60),"The hook is replaced while Win is held.");
            Assert(StartKeyHook.NeedsRenewal(true,true,false,60),"The hook is never renewed.");
        });
        test("Settings backup round-trips a section and rejects foreign files",()=>
        {
            var source=new Settings{MayDockLibraryTheme="Neon",MayDockLibraryShadow=77,HotCornersEnabled=true};
            string whole=SettingsBackupFile.Export(source,null),part=SettingsBackupFile.Export(source,"MayDock");
            var target=SettingsBackupFile.ImportCandidate(whole,new Settings(),out int count);
            Assert(count>0&&target.MayDockLibraryTheme=="Neon"&&target.MayDockLibraryShadow==77,"A full backup lost library values.");
            var partial=SettingsBackupFile.ImportCandidate(part,new Settings{WeatherCity="Paris"},out _);
            Assert(partial.MayDockLibraryShadow==77&&partial.WeatherCity=="Paris","A partial backup touched another section or lost its own.");
            bool rejected=false;try{SettingsBackupFile.ImportCandidate("{\"hello\":1}",new Settings(),out _);}catch(System.IO.InvalidDataException){rejected=true;}
            Assert(rejected,"A foreign file was accepted as a backup.");
        });
        test("A settings copy carries pins but no launch history or other records of use",()=>
        {
            const string opened=@"D:\Samples\SyntheticDemo.exe";
            Settings Used(string path,string color)
            {
                var s=new Settings{RecentColors=[color],WallpaperLibrary=[new(){Id="wall",Path=@"D:\Samples\wall.jpg"}],WallpaperRecent=[new(){EntryId="wall",At=new DateTime(2026,12,1,0,0,0,DateTimeKind.Utc)}],
                    PresetScheduleEnabled=true,PresetScheduleRules=[new("08:00","Day")],PresetScheduleLastAppliedRule=new("08:00","Day"),
                    MayDockPreviousLayout=new(){MayDockItemOrder=[path]},MayDockPreviousLibraryLayout=new(){PageBreaks=[path]}};
                s.MayDockLibraryUsage[path]=new(){Count=3,LastOpened=1700000000000};s.MayDockLibraryAddedAt[path]=1700000000000;s.MayDockLibraryIconImportUndo[path]=null;
                return s;
            }
            var source=Used(opened,"#123456");source.MayDockPins=[new(){Name="Pinned",Target=@"D:\Samples\Pinned.exe"}];
            string[] records=["MayDockLibraryUsage","MayDockLibraryAddedAt","WallpaperRecent","RecentColors","PresetScheduleLastAppliedRule","MayDockPreviousLayout","MayDockPreviousLibraryLayout","MayDockLibraryIconImportUndo"];
            foreach(string? scope in PreferenceReset.Categories.Keys.Append(null))
            {
                string json=SettingsBackupFile.Export(source,scope);
                using var document=System.Text.Json.JsonDocument.Parse(json);var values=document.RootElement.GetProperty("values");
                Assert(!json.Contains("SyntheticDemo",StringComparison.Ordinal)&&!records.Any(key=>values.TryGetProperty(key,out _)),"History left the computer: "+(scope??"All"));
            }
            Assert(!SettingsPresetFile.Export("Synthetic",source).Contains("SyntheticDemo",StringComparison.Ordinal)&&!records.Any(CustomizationProfile.Export(source).Contains),"History left in a preset or a layout file.");
            var loaded=SettingsBackupFile.ImportCandidate(SettingsBackupFile.Export(source,"MayDock"),new Settings(),out _);
            Assert(loaded.MayDockPins.Single().Target==@"D:\Samples\Pinned.exe","A pinned shortcut was lost.");
            // An older file still holds the records. It loads, and this computer keeps its own.
            var older=System.Text.Json.Nodes.JsonNode.Parse(SettingsBackupFile.Export(source,null))!;
            foreach(string key in records)older["values"]![key]=System.Text.Json.JsonSerializer.SerializeToNode(typeof(Settings).GetProperty(key)!.GetValue(source));
            var mine=Used(@"D:\Samples\Mine.exe","#654321");mine.PresetScheduleLastAppliedRule=null;
            var kept=SettingsBackupFile.ImportCandidate(older.ToJsonString(),mine,out int count);
            Assert(count>0&&kept.MayDockPins.Count==1&&kept.MayDockLibraryUsage.Single().Key==@"D:\Samples\Mine.exe"&&kept.RecentColors.Single()=="#654321"&&kept.PresetScheduleLastAppliedRule==null,"An older file replaced this computer's own history.");
        });
        test("A loaded settings copy cannot choose the programs MayBi starts",()=>
        {
            var foreign=new Settings{WallpaperEnginePath=@"C:\other\wallpaper64.exe",WallpaperSceneHostPath=@"C:\other\host.exe",StartEverythingPath=@"C:\other\Everything.exe",WeatherCity="Paris"};
            var mine=new Settings{WallpaperEnginePath=@"D:\mine\wallpaper64.exe",WallpaperSceneHostPath=@"D:\mine\host.exe"};
            var loaded=SettingsBackupFile.ImportCandidate(SettingsBackupFile.Export(foreign,null),mine,out _);
            Assert(loaded.WeatherCity=="Paris"&&loaded.WallpaperEnginePath==mine.WallpaperEnginePath&&loaded.WallpaperSceneHostPath==mine.WallpaperSceneHostPath&&loaded.StartEverythingPath!=foreign.StartEverythingPath,"A settings copy replaced a program path.");
        });
        test("A lost Everything path is found again on this PC",()=>
        {
            string folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"MayBi-everything-"+Guid.NewGuid().ToString("N"));System.IO.Directory.CreateDirectory(folder);
            try
            {
                string exe=System.IO.Path.Combine(folder,"Everything.exe"),other=System.IO.Path.Combine(folder,"other.exe");System.IO.File.WriteAllText(exe,"");System.IO.File.WriteAllText(other,"");
                Assert(EverythingLocator.Resolve("",new[]{null,other,exe})==exe,"Everything was not found.");
                Assert(EverythingLocator.Resolve(other,new[]{exe})==other,"A working chosen path was replaced.");
                Assert(EverythingLocator.Resolve("gone",Array.Empty<string>())=="gone","A path was lost when nothing was found.");
            }
            finally{System.IO.Directory.Delete(folder,true);}
        });
        test("Library shortcut takes part in MayBi shortcut conflict checks",()=>
        {
            var s=new Settings();
            Assert(HotkeyPolicy.ConflictTarget(s,"Library")==null,"The default library shortcut collides with another MayBi shortcut.");
            s.MayDockLibraryHotkeyKey=s.HotkeyKey;s.MayDockLibraryHotkeyModifiers=s.HotkeyModifiers;s.HotkeyEnabled=true;
            Assert(HotkeyPolicy.ConflictTarget(s,"Library")=="Panel"&&HotkeyPolicy.ConflictTarget(s,"Panel")=="Library","A shared combination was not reported on both sides.");
            s.MayDockLibraryHotkeyEnabled=false;Assert(HotkeyPolicy.ConflictTarget(s,"Panel")==null,"A turned-off library shortcut still blocks the island.");
            s.MayDockLibraryHotkeyEnabled=true;s.MayDockLibraryHotkeyKey=s.WindowsTaskbarHotkeyKey;s.MayDockLibraryHotkeyModifiers=s.WindowsTaskbarHotkeyModifiers;s.WindowsTaskbarHideEnabled=true;
            Assert(WindowsShellHotkeyPolicy.Conflicts(s),"The taskbar shortcut ignored the library shortcut.");
        });
        test("All hides uninstallers help files and website links until asked while search still finds them",()=>
        {
            static Shortcut Link(string name,string target)=>new(){Name=name,Target=target};
            var editor=Link("Editor",@"C:\Synthetic\Menu\Editor.lnk");var uninstall=Link("Uninstall Synthetic Tool",@"C:\Synthetic\Menu\Other\Uninstall Synthetic Tool.lnk");
            var manual=Link("Synthetic manual",@"C:\Synthetic\Menu\Docs\Synthetic manual.lnk");var site=Link("Synthetic on the Web",@"C:\Synthetic\Menu\Synthetic on the Web.url");
            var readme=Link("Notes",@"C:\Synthetic\Notes.txt");var game=Link("Space Game",@"C:\Synthetic\Games\Space Game.url");
            var store=new Shortcut{Name="Get Help",Target="shell:AppsFolder\\Synthetic.GetHelp!App",AppId="Synthetic.GetHelp!App"};
            var helper=Link("SupportAssist",@"C:\Synthetic\SupportAssist.lnk");var removal=Link("Удалить Synthetic",@"C:\Synthetic\Удалить Synthetic.lnk");
            Assert(new[]{uninstall,manual,site,readme,removal}.All(MayDockLibraryUtilities.IsUtility),"A utility shortcut was not recognised.");
            Assert(!new[]{editor,game,store,helper}.Any(MayDockLibraryUtilities.IsUtility),"A real application was treated as a utility.");
            var s=new Settings{MayDockLibrarySortMode="NameAscending"};s.MayDockLibraryCatalog.AddRange([editor,uninstall,manual,site,game,store]);
            Assert(MayDockLibraryPolicy.AllApps(s).Select(a=>a.Name).SequenceEqual(new[]{"Editor","Get Help","Space Game"}),"All showed utility shortcuts by default.");
            Assert(MayDockLibraryPolicy.AllApps(s,"uninstall").Contains(uninstall),"Search no longer finds a hidden uninstaller.");
            s.MayDockLibraryShowUtilities=true;Assert(MayDockLibraryPolicy.AllApps(s).Count==6,"Turning the setting on did not show utility shortcuts.");
            s.MayDockLibraryShowUtilities=false;MayDockLibraryPolicy.Add(s,manual);
            Assert(MayDockLibraryPolicy.AllApps(s).Contains(manual),"A utility the user added to Mine was hidden from All.");
        });
        test("New label marks apps installed after the first scan until they are opened",()=>
        {
            var s=new Settings();const long day=24*60*60*1000;long first=1_700_000_000_000,now=first+30*day;
            s.MayDockLibraryAddedAt["old"]=first;s.MayDockLibraryAddedAt["older"]=first;s.MayDockLibraryAddedAt["fresh"]=now-2*day;s.MayDockLibraryAddedAt["stale"]=now-9*day;s.MayDockLibraryAddedAt["opened"]=now-day;
            s.MayDockLibraryUsage["opened"]=new(){Count=1,LastOpened=now-day/2};
            Assert(!MayDockLibraryNew.IsNew(s,"old",now)&&!MayDockLibraryNew.IsNew(s,"older",now),"Apps from the first scan were marked as new.");
            Assert(MayDockLibraryNew.IsNew(s,"fresh",now),"An app installed this week was not marked as new.");
            Assert(!MayDockLibraryNew.IsNew(s,"stale",now)&&!MayDockLibraryNew.IsNew(s,"opened",now)&&!MayDockLibraryNew.IsNew(s,"missing",now),"An old, opened or unknown app was marked as new.");
            s.MayDockLibraryNewLabels=false;Assert(!MayDockLibraryNew.IsNew(s,"fresh",now),"Turning the labels off left a new mark.");
            var fresh=new Settings();fresh.MayDockLibraryAddedAt["a"]=now;fresh.MayDockLibraryAddedAt["b"]=now;
            Assert(!MayDockLibraryNew.IsNew(fresh,"a",now),"A fresh install marked every app as new.");
        });
        test("Uninstall finds the app's own uninstaller and refuses to guess between two",()=>
        {
            var editor=new InstalledProgram("Synthetic Editor","Synthetic Ltd","2.1","C:\\Program Files\\Synthetic Editor\\","\"C:\\Program Files\\Synthetic Editor\\editor.exe\",0","\"C:\\Program Files\\Synthetic Editor\\unins000.exe\"",204800,"20261201");
            var runtime=new InstalledProgram("Synthetic Runtime","Synthetic Ltd","1.0","C:\\Program Files\\Synthetic Runtime","","MsiExec.exe /I{12345678-1234-1234-1234-123456789ABC}");
            var hidden=new InstalledProgram("Synthetic Editor","","","C:\\Program Files\\Synthetic Editor","","C:\\Windows\\hidden.exe",SystemComponent:true);
            var list=new[]{editor,runtime,hidden};
            Assert(MayDockLibraryAppInfo.Match(list,"Editor","C:\\Program Files\\Synthetic Editor\\editor.exe")==editor,"The icon path did not identify the program.");
            Assert(MayDockLibraryAppInfo.Match(list,"Synthetic Runtime",null)==runtime,"An exact name did not identify the program.");
            Assert(MayDockLibraryAppInfo.Match(list,"Paint","C:\\Tools\\paint.exe")==null,"An unrelated app matched a program.");
            var twin=new InstalledProgram("Synthetic Runtime","Other","1.0","","","\"C:\\Other\\remove.exe\"");
            Assert(MayDockLibraryAppInfo.Match([runtime,twin],"Synthetic Runtime",null)==null,"Two equally good uninstallers were guessed between.");
            Assert(MayDockLibraryAppInfo.Command(editor.UninstallString) is {File:"C:\\Program Files\\Synthetic Editor\\unins000.exe",Arguments:""},"A quoted uninstaller was not split.");
            Assert(MayDockLibraryAppInfo.Command(runtime.UninstallString) is {File:"msiexec.exe",Arguments:"/X{12345678-1234-1234-1234-123456789ABC}"},"Windows Installer was asked to repair instead of remove.");
            Assert(MayDockLibraryAppInfo.Command("C:\\Tools\\remove.exe /S") is {File:"C:\\Tools\\remove.exe",Arguments:"/S"},"An unquoted uninstaller lost its arguments.");
            Assert(MayDockLibraryAppInfo.Command("cmd /c del C:\\x")==null&&MayDockLibraryAppInfo.Command("\\\\server\\share\\remove.exe")==null&&MayDockLibraryAppInfo.Command("msiexec /quiet")==null,"An unsafe command was accepted.");
            Assert(MayDockLibraryAppInfo.InstallDate("20261201")==new DateTime(2026,12,1)&&MayDockLibraryAppInfo.InstallDate("bad")==null,"The install date was misread.");
        });
        test("A row found for earlier words opens nothing after the words changed",()=>
        {
            int revision=1;string done="";
            var row=new System.Windows.Controls.Button();var open=MayDockLibraryWindow.ForRevision(()=>revision,()=>done+="A");row.Click+=(_,_)=>open();
            void Press()=>row.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Press();Assert(done=="A","The row of the current words did not open.");
            revision++;Press();Assert(done=="A","A row of the words before was opened.");
            MayDockLibraryWindow.ForRevision(()=>revision,()=>done+="B")();Press();Assert(done=="AB","The row of the new words did not open.");
        });
        test("Library search also finds settings and files in the user's folders",()=>
        {
            string root=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"MayBiWideSearch"+Guid.NewGuid().ToString("N"));
            try
            {
                string deep=System.IO.Path.Combine(root,"a","b","c","d","e","f");System.IO.Directory.CreateDirectory(deep);
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(root,"node_modules"));
                foreach(var file in new[]{System.IO.Path.Combine(root,"Budget 2026.xlsx"),System.IO.Path.Combine(root,"a","Holiday budget.docx"),System.IO.Path.Combine(root,"a","notes.txt"),
                    System.IO.Path.Combine(root,"node_modules","budget.js"),System.IO.Path.Combine(deep,"budget deep.txt")})System.IO.File.WriteAllText(file,"x");
                var paths=MayDockLibraryWideSearch.ReadFiles([root],System.Threading.CancellationToken.None);
                Assert(paths.Length==3,"The folder scan ignored its depth limit or skipped folders.");
                var hits=MayDockLibraryWideSearch.MatchFiles(paths,"budget",5);
                Assert(hits.Count==2&&System.IO.Path.GetFileName(hits[0])=="Budget 2026.xlsx","File results were missing or badly ranked.");
                Assert(MayDockLibraryWideSearch.MatchFiles(paths,"игвпуе",5).Count==2,"A query typed in the other keyboard layout found no files.");
                Assert(MayDockLibraryWideSearch.MatchFiles(paths,"b",5).Count==0&&MayDockLibraryWideSearch.MatchFiles(paths,"udge",5).Count==0,"Single letters or mid-word fragments flooded the file results.");
            }
            finally{try{System.IO.Directory.Delete(root,true);}catch(System.IO.IOException){}}
            var index=new[]{new SettingsSearchItem("Library view","MayDock","Application library","Library view","grid list"),new SettingsSearchItem("Notch width","Layout","Closed island","layout-row:width","notch width size")};
            Assert(MayDockLibraryWideSearch.MatchSettings(index,"library",4).Single().Title=="Library view","A settings title did not match.");
            Assert(MayDockLibraryWideSearch.MatchSettings(index,"size",4).Single().Title=="Notch width","Settings keywords were not searched.");
            Assert(MayDockLibraryWideSearch.SettingsIndex().Count>100,"The real settings index is empty.");
        });
    }
}
