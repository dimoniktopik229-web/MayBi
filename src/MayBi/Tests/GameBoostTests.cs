using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// Game mode runs against a pretend Windows here; the real one is never touched by checks.
internal static class GameBoostTests
{
    private sealed class FakeSystem:IGameBoostSystem
    {
        internal readonly Dictionary<(string,string),int> Values=new(){[(GameBoost.GameBarKey,"AutoGameModeEnabled")]=0,[(GameBoost.ThemeKey,"EnableTransparency")]=1};
        internal string Scheme="balanced";
        internal readonly HashSet<string> Running=new(){"WSearch"};
        internal readonly List<string> Opened=new();
        // Every running copy of a program, and those of them that hold unsaved work.
        internal readonly List<GameBoostApp> Copies=[new("Discord",@"C:\Apps\Discord.exe",1,1)];
        internal readonly HashSet<int> Asking=new();
        internal IEnumerable<string> Apps=>Copies.Select(app=>app.Name);
        internal int GamePriority=32;
        internal long GameStarted=1;
        public int? ReadDword(string key,string name)=>Values.TryGetValue((key,name),out int v)?v:null;
        public void WriteDword(string key,string name,int? value){if(value is {} v)Values[(key,name)]=v;else Values.Remove((key,name));}
        public string? ActivePowerScheme()=>Scheme;
        public bool SetPowerScheme(string scheme){Scheme=scheme;return true;}
        public bool ServiceRunning(string name)=>Running.Contains(name);
        internal bool StopFails,PriorityHidden,StopsLate,StartFails,StartTimesOut,OpenFails;
        internal readonly List<string> Starts=new();
        // Holds a start back until the check lets it go.
        internal System.Threading.ManualResetEventSlim? StartGate;
        public bool StopService(string name){if(StopFails)return false;lock(Running)return Running.Remove(name)&&!StopsLate;}
        public bool StartService(string name)
        {
            StartGate?.Wait(TimeSpan.FromSeconds(10));if(StartFails)throw new InvalidOperationException("Synthetic start failure");if(StartTimesOut)return false;
            lock(Running)if(Running.Add(name))Starts.Add(name);return true;
        }
        public IReadOnlyList<GameBoostApp> RunningApps(IEnumerable<string> names)=>names.SelectMany(n=>Copies.Where(app=>app.Name.Equals(n,StringComparison.OrdinalIgnoreCase))).ToList();
        internal bool Unsaved;
        private int copies=100;
        public bool? CloseApp(GameBoostApp app)=>Copies.Contains(app)?!Unsaved&&!Asking.Contains(app.Id)&&Copies.Remove(app):null;
        public void OpenApp(string path,string arguments=""){if(OpenFails)throw new System.ComponentModel.Win32Exception(5);Opened.Add(path+arguments);Copies.Add(new(System.IO.Path.GetFileNameWithoutExtension(path),path,++copies,copies));}
        public string? OneDrive()=>null;
        public void StopOneDrive(string path){}
        public int? Priority(int process,long started)=>PriorityHidden||started!=GameStarted?null:GamePriority;
        public void SetPriority(int process,long started,int priority){if(started==GameStarted)GamePriority=priority;}
        public long Started(int process)=>GameStarted;
        public bool TrimStandby()=>Elevated;
        public bool? ClientAnimation {get;set;}=true;
        public int? WindowAnimation {get;set;}=1;
        public int[]? Mouse {get;set;}=[6,10,1];
        public void BroadcastTheme(){}
        public bool Elevated {get;set;}=true;
    }

    internal static void Run(Action<string,bool> check)
    {
        var fake=new FakeSystem();
        GameBoostJournal? stored=null;
        var boost=new GameBoost(fake,()=>stored,j=>stored=j==null?null:System.Text.Json.JsonSerializer.Deserialize<GameBoostJournal>(System.Text.Json.JsonSerializer.Serialize(j)));
        var s=new Settings{GameBoostEnabled=true,GameBoostNoTransparency=true,GameBoostNoPointerPrecision=true,GameBoostPauseIndexing=true,GameBoostCloseApps=true,GameBoostApps=["Discord","explorer"]};
        boost.Begin(s,4242);
        check("Game mode applies each chosen boost",fake.Values[(GameBoost.GameBarKey,"AutoGameModeEnabled")]==1&&fake.Values[(GameBoost.GameConfigKey,"GameDVR_Enabled")]==0
            &&fake.Values[(GameBoost.ThemeKey,"EnableTransparency")]==0&&fake.Scheme==GameBoost.HighPerformance&&!fake.Running.Contains("WSearch")
            &&fake.GamePriority==GameBoost.HighPriority&&fake.Mouse![2]==0&&fake.ClientAnimation==false&&!fake.Apps.Contains("Discord"));
        check("Game mode never closes Windows itself",GameBoostPolicy.MayClose("Discord",null)&&!GameBoostPolicy.MayClose("explorer",null)&&!GameBoostPolicy.MayClose("game","GAME"));
        check("Game mode keeps a restore journal while a game runs",stored is {Empty:false});
        // A crash: a new instance finds the journal and puts everything back.
        var after=new GameBoost(fake,()=>stored,j=>stored=j);
        after.Recover();
        check("Game mode restores every value after a crash",fake.Values[(GameBoost.GameBarKey,"AutoGameModeEnabled")]==0&&!fake.Values.ContainsKey((GameBoost.GameConfigKey,"GameDVR_Enabled"))
            &&fake.Values[(GameBoost.ThemeKey,"EnableTransparency")]==1&&fake.Scheme=="balanced"&&fake.Running.Contains("WSearch")&&fake.GamePriority==32
            &&fake.Mouse!.SequenceEqual(new[]{6,10,1})&&fake.ClientAnimation==true&&fake.WindowAnimation==1&&fake.Opened.Contains(@"C:\Apps\Discord.exe")&&stored==null);
        var limited=new FakeSystem{Elevated=false};
        var plain=new GameBoost(limited,()=>null,_=>{});
        plain.Begin(new Settings{GameBoostEnabled=true,GameBoostPauseIndexing=true,GameBoostTrimStandby=true},0);
        check("Game mode skips administrator items without rights and says so",limited.Running.Contains("WSearch")&&plain.Notes.Count==2);
        plain.Restore();
        var stubborn=new FakeSystem{StopFails=true};
        GameBoostJournal? kept=null;
        var failing=new GameBoost(stubborn,()=>kept,j=>kept=j);
        failing.Begin(new Settings{GameBoostEnabled=true,GameBoostPauseIndexing=true},0);
        check("Game mode says when a service would not stop and does not count it",stubborn.Running.Contains("WSearch")&&failing.Notes.Contains("Could not pause search indexing.")&&kept is {} left&&!left.StoppedServices.Contains("WSearch"));
        failing.Restore();
        var asking=new FakeSystem{Unsaved=true};GameBoostJournal? written=null;
        var polite=new GameBoost(asking,()=>written,j=>written=j);
        polite.Begin(new Settings{GameBoostEnabled=true,GameBoostCloseApps=true,GameBoostApps=["Discord"]},0);
        check("Game mode does not count an app that asks about unsaved work as closed",polite.Notes.Contains(GameBoost.StillOpen)&&written is {} open&&open.ClosedApps.Count==0);
        polite.Restore();
        check("Game mode does not start a second copy of an app that stayed open",asking.Opened.Count==0&&asking.Apps.Contains("Discord"));
        var guarded=new FakeSystem{Elevated=false,PriorityHidden=true};
        var admin=new GameBoost(guarded,()=>null,_=>{});
        admin.Begin(new Settings{GameBoostEnabled=true,GameBoostHighPriority=true},4242);
        check("Game mode says why an administrator game keeps its priority",admin.Notes.Count==1&&admin.Notes[0].Contains("administrator")&&guarded.GamePriority==32);
        admin.Restore();
        Priorities(check);
        Unfinished(check);
        Copies(check);
        check("Game mode explains anti-cheat recognition",GameBoostRuntime.Explain("Anti-cheat")=="Protected by anti-cheat");
        check("Game mode app list accepts names and paths",GameBoostPolicy.Parse("Discord.exe, \"C:\\Steam\\steam.exe\";;spotify").SequenceEqual(new[]{"Discord","steam","spotify"}));
        var rule=new Settings{GameBoostEnabled=true,GameBoostGames=["Witcher3"]};
        check("Listed games start game mode in a window; other fullscreen games follow the chosen scope",GameBoostPolicy.Starts(rule,false,"witcher3")&&GameBoostPolicy.Starts(rule,true,"other")&&!GameBoostPolicy.Starts(rule,false,"other"));
        rule.GameBoostScope="Mine";
        check("Only my games ignores other fullscreen games",!GameBoostPolicy.Starts(rule,true,"other")&&GameBoostPolicy.Starts(rule,true,"Witcher3")&&!GameBoostPolicy.Starts(new Settings{GameBoostGames=["Witcher3"]},true,"Witcher3"));
        var never=new Settings{GameBoostEnabled=true,GameBoostGames=["Witcher3"]};
        check("Browsers and players never start game mode",!GameBoostPolicy.Starts(never,true,"chrome")&&!GameBoostPolicy.Starts(never,true,"vlc")&&GameBoostPolicy.Starts(never,true,"game"));
        never.GameBoostNever=["witcher3"];
        check("The never list wins over my games",!GameBoostPolicy.Starts(never,false,"Witcher3")&&!GameBoostPolicy.Starts(never,true,"Witcher3"));
        var loaded=new Settings{GameBoostNever=["C:\\Apps\\Foo.exe","foo","  "]};loaded.NormalizeGameBoost();
        check("The never list keeps clean process names",loaded.GameBoostNever.SequenceEqual(new[]{"Foo"}));
        var presets=new SettingsPresetLibrary();
        var mine=new Settings{Width=333,EcoMode=true,AutoStart=false,UiLanguage="ru"};
        check("Settings presets save under a name and replace the same name",SettingsPresetPolicy.Save(presets,"Night",mine,DateTime.UtcNow)&&SettingsPresetPolicy.Save(presets,"night ",mine,DateTime.UtcNow)&&presets.Presets.Count==1&&!SettingsPresetPolicy.Save(presets,"  ",mine,DateTime.UtcNow));
        var target=new Settings{Width=200,EcoMode=false,AutoStart=true,UiLanguage="en"};
        check("Settings presets restore every setting but keep startup and language of this PC",SettingsPresetPolicy.Apply(presets.Presets[0].Snapshot,target)&&target.Width==333&&target.EcoMode&&target.AutoStart&&target.UiLanguage=="en");
        check("A broken preset changes nothing",!SettingsPresetPolicy.Apply("{oops",target)&&target.Width==333);
        var saved=SettingsPresetPolicy.Read(presets.Presets[0].Snapshot)!;
        check("A preset names the areas it changes and nothing when it matches",
            SettingsPresetPolicy.Changes(saved,SettingsPresetPolicy.Read(SettingsPresetPolicy.Capture(new Settings{Width=200}))!).SequenceEqual(new[]{"Island","Performance"})&&
            SettingsPresetPolicy.Changes(saved,SettingsPresetPolicy.Read(presets.Presets[0].Snapshot)!).Count==0);
    }

    private static void Priorities(Action<string,bool> check)
    {
        var high=new Settings{GameBoostEnabled=true,GameBoostHighPriority=true};
        bool raised=true,left=true;
        foreach(var (own,playing) in new[]{(64,128),(16384,128),(32,128),(32768,128),(128,128),(256,256)})
        {
            var fake=new FakeSystem{GamePriority=own};var boost=new GameBoost(fake,()=>null,_=>{});
            boost.Begin(high,4242);raised&=fake.GamePriority==playing;boost.Restore();left&=fake.GamePriority==own;
        }
        check("Game mode raises every class below High and leaves High and Realtime alone",raised);
        check("Each game gets its own priority class back",left);
        var reused=new FakeSystem{GamePriority=16384};var first=new GameBoost(reused,()=>null,_=>{});
        first.Begin(high,4242);reused.GameStarted=2;reused.GamePriority=32;first.Restore();
        check("A later process with the game's id keeps its own priority",reused.GamePriority==32);
    }

    // Two copies of one program, and two programs that only share a name.
    private static void Copies(Action<string,bool> check)
    {
        const string here=@"C:\Apps\Editor.exe",there=@"D:\Other\Editor.exe";
        var close=new Settings{GameBoostEnabled=true,GameBoostCloseApps=true,GameBoostApps=["Editor"]};
        string? file=null;
        GameBoostJournal? Read()=>file is {} text?System.Text.Json.JsonSerializer.Deserialize<GameBoostJournal>(text):null;
        GameBoost Boost(FakeSystem fake)=>new(fake,Read,j=>file=j==null?null:System.Text.Json.JsonSerializer.Serialize(j));
        FakeSystem Running(params string[] paths){file=null;var fake=new FakeSystem();for(int i=0;i<paths.Length;i++)fake.Copies.Add(new("Editor",paths[i],10+i,1));return fake;}

        foreach(int asks in new[]{10,11})
        {
            var fake=Running(here,here);fake.Asking.Add(asks);var boost=Boost(fake);boost.Begin(close,0);
            bool one=Read()!.ClosedApps.SequenceEqual(new[]{here})&&fake.Copies.Count(app=>app.Name=="Editor")==1&&boost.Notes.Contains(GameBoost.StillOpen);
            string crash=file!;boost.Restore();
            check(asks==10?"The copy that closed comes back while the first one asks about unsaved work":"The copy that closed comes back while the second one asks about unsaved work",
                one&&fake.Opened.SequenceEqual(new[]{here})&&fake.Copies.Any(app=>app.Id==asks)&&file==null);
            // The same after a crash: the file tells the copy that stayed from one that came back.
            file=crash;fake.Opened.Clear();fake.Copies.RemoveAll(app=>app.Id>100);
            Boost(fake).Recover();bool back=fake.Opened.Count==1&&file==null;
            file=crash;Boost(fake).Recover();
            check(asks==10?"After a crash a closed copy comes back once":"After a crash the other closed copy comes back once",back&&fake.Opened.Count==1&&file==null);
        }
        var both=Running(here,here);var two=Boost(both);two.Begin(close,0);bool counted=Read()!.ClosedApps.Count==2&&two.Changes>=2;two.Restore();
        check("Two closed copies of one program both come back",counted&&both.Opened.SequenceEqual(new[]{here,here})&&file==null);
        both=Running(here,here);two=Boost(both);two.Begin(close,0);both.Copies.Add(new("Editor",here,50,1));two.Restore();
        check("A copy opened again during the game is not opened twice",both.Opened.SequenceEqual(new[]{here})&&file==null);
        var apart=Running(here,there);apart.Asking.Add(10);var names=Boost(apart);names.Begin(close,0);bool other=Read()!.ClosedApps.SequenceEqual(new[]{there});names.Restore();
        check("Programs with one name in different folders are kept apart",other&&apart.Opened.SequenceEqual(new[]{there})&&file==null);
        var refused=Running(here,here);refused.OpenFails=true;var opener=Boost(refused);opener.Begin(close,0);opener.Restore();bool owes=Read()!.ClosedApps.Count==2;
        refused.OpenFails=false;Boost(refused).Recover();
        check("Copies that did not open are all opened at the next start",owes&&refused.Opened.Count==2&&file==null);
        file="{\"Registry\":[],\"StoppedServices\":[],\"ClosedApps\":[\"C:\\\\Apps\\\\Editor.exe\"],\"GameProcess\":0,\"GameStarted\":0}";
        var old=new FakeSystem();Boost(old).Recover();
        check("A restore file of an earlier version still opens its app",old.Opened.SequenceEqual(new[]{here})&&file==null);
    }

    // The restore journal keeps every step until Windows has confirmed it.
    private static void Unfinished(Action<string,bool> check)
    {
        const string discord=@"C:\Apps\Discord.exe";
        var pause=new Settings{GameBoostEnabled=true,GameBoostPauseIndexing=true};
        var both=new Settings{GameBoostEnabled=true,GameBoostPauseIndexing=true,GameBoostCloseApps=true,GameBoostApps=["Discord"]};
        string? file=null;
        GameBoostJournal? Read()=>file is {} text?System.Text.Json.JsonSerializer.Deserialize<GameBoostJournal>(text):null;
        GameBoost Boost(FakeSystem fake,bool background=false)=>new(fake,Read,j=>file=j==null?null:System.Text.Json.JsonSerializer.Serialize(j),background);
        bool Holds(string service)=>Read() is {} left&&left.StoppedServices.Contains(service);

        // Quitting while the start is still on its way.
        file=null;var held=new FakeSystem{StartGate=new(false)};var closing=Boost(held,true);
        closing.Begin(pause,0);bool settled=closing.Settle(TimeSpan.FromSeconds(5));
        closing.Restore();bool waiting=!closing.Settle(TimeSpan.FromMilliseconds(200)),noted=Holds("WSearch")&&!closing.Active;
        held.StartGate.Set();closing.Settle(TimeSpan.FromSeconds(5));
        check("Game mode forgets a stopped service only after it runs again",settled&&waiting&&noted&&held.Running.Contains("WSearch")&&file==null);

        // The start fails or times out; the next MayBi repeats that step alone.
        foreach(bool timeout in new[]{false,true})
        {
            file=null;var failing=new FakeSystem{StartFails=!timeout,StartTimesOut=timeout};var first=Boost(failing);
            first.Begin(both,0);first.Restore();
            bool kept=Holds("WSearch")&&Read() is {ClosedApps.Count:0,Registry.Count:0,PowerScheme:null}&&failing.Opened.SequenceEqual(new[]{discord});
            failing.StartFails=failing.StartTimesOut=false;failing.Values[(GameBoost.GameBarKey,"AutoGameModeEnabled")]=7;
            Boost(failing).Recover();
            check(timeout?"Game mode repeats only a service start that ran out of time":"Game mode repeats only a service start that failed",
                kept&&failing.Running.Contains("WSearch")&&failing.Starts.Count==1&&failing.Opened.Count==1&&failing.Values[(GameBoost.GameBarKey,"AutoGameModeEnabled")]==7&&file==null);
        }

        // Windows took the stop, but it outlasted the wait.
        file=null;var late=new FakeSystem{StopsLate=true};var slow=Boost(late);
        slow.Begin(pause,0);bool owned=Holds("WSearch")&&slow.Notes.Count==0;slow.Restore();
        check("Game mode starts a service again whose stop outlasted the wait",owned&&late.Running.Contains("WSearch")&&file==null);

        // A new game begins while the last one is still being put back, and MayBi is gone before either ends.
        file=null;var busy=new FakeSystem{StartGate=new(false)};var next=Boost(busy,true);
        next.Begin(pause,0);next.Settle(TimeSpan.FromSeconds(5));next.Restore();
        next.Begin(new Settings{GameBoostEnabled=true},0);
        bool merged=Holds("WSearch")&&next.Active&&Read()!.PowerScheme=="balanced";
        string crash=file!;busy.StartGate.Set();next.Settle(TimeSpan.FromSeconds(5));
        bool onlyNew=Read() is {StoppedServices.Count:0,PowerScheme:"balanced"};
        next.Restore();next.Settle(TimeSpan.FromSeconds(5));
        check("A new game keeps what the last one still has to put back",merged&&onlyNew&&busy.Running.Contains("WSearch")&&busy.Scheme=="balanced"&&file==null);
        file=crash;var gone=new FakeSystem{Scheme=GameBoost.HighPerformance};gone.Running.Clear();
        Boost(gone).Recover();
        check("After a crash both games are put back",gone.Running.Contains("WSearch")&&gone.Scheme=="balanced"&&file==null);

        // Files of earlier versions name steps that may be done already.
        file=System.Text.Json.JsonSerializer.Serialize(new GameBoostJournal{StoppedServices=["WSearch"],ClosedApps=[discord]});
        var done=new FakeSystem();Boost(done).Recover();
        check("Game mode opens no second copy of an app that is already back",done.Opened.Count==0&&done.Starts.Count==0&&file==null);
        file=null;var refused=new FakeSystem{OpenFails=true};var opener=Boost(refused);
        opener.Begin(both,0);opener.Restore();bool owes=Read() is {ClosedApps.Count:1,StoppedServices.Count:0};
        refused.OpenFails=false;Boost(refused).Recover();Boost(refused).Recover();
        check("An app that did not open is opened once at the next start",owes&&refused.Opened.SequenceEqual(new[]{discord})&&file==null);
    }
}
