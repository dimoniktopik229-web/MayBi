using System;
using System.Text.Json;

namespace MayBi;

internal static class PageBehaviorTests
{
    internal static void Run(Action<string,bool> check)
    {
        var fresh=new Settings();fresh.Normalize();
        check("New page behaviour is off until chosen",fresh.ForcedHideMode=="Off"&&fresh.HideOverApps.Count==0&&!fresh.PetSleepEnabled&&!PetSleepPolicy.Asleep(fresh,new DateTime(2026,1,1,23,30,0)));
        var bad=new Settings{ForcedHideMode="x",ForcedHideKinds="Games,nope,Games",HideOverApps=new(){" steam.exe ","STEAM.EXE",""},PetSleepStart="99:00",PetSleepEnd="x"};bad.Normalize();
        check("Imported page behaviour values are cleaned",bad.ForcedHideMode=="Off"&&bad.ForcedHideKinds=="Games"&&bad.HideOverApps.Count==1&&bad.HideOverApps[0]=="steam.exe"&&bad.PetSleepStart=="23:00"&&bad.PetSleepEnd=="07:00");

        var night=new Settings{PetSleepEnabled=true};
        bool At(int hour,int minute)=>PetSleepPolicy.Asleep(night,new DateTime(2026,1,1,hour,minute,0));
        check("The pet sleeps across midnight and wakes in the morning",At(23,0)&&At(3,0)&&At(6,59)&&!At(7,0)&&!At(22,59));
        night.PetSleepStart="13:00";night.PetSleepEnd="14:00";check("Daytime sleeping hours work",At(13,30)&&!At(14,0)&&!At(3,0));
        night.PetSleepEnd="13:00";check("Equal hours never sleep",!At(13,0)&&!At(3,0));

        var shape=new Settings();
        check("A fresh island is the drop from the edge",shape.GetIslandShape()=="Drop");
        shape.SetIslandShape("Drop");check("Choosing the current shape changes nothing",JsonSerializer.Serialize(shape)==JsonSerializer.Serialize(new Settings()));
        shape.SetIslandShape("Pill");check("The pill hangs apart from the edge",shape.GetIslandShape()=="Pill"&&shape.Preset=="iPhone"&&shape.Top>=8&&!shape.AlwaysTucked);
        shape.SetIslandShape("Strip");check("The thin strip tucks the island",shape.GetIslandShape()=="Strip"&&shape.AlwaysTucked&&shape.TuckEdge>=3);
        shape.DockEdge="Floating";shape.SetIslandShape("Drop");check("The drop returns to the screen edge",shape.GetIslandShape()=="Drop"&&shape.DockEdge=="Top"&&!shape.AlwaysTucked);

        ForcedHideEvidence Seen(string exe,bool full=false,bool game=false,bool playing=false,string source="")=>new(exe,full,game,playing,source);
        const string All="FullscreenVideo,WindowPlayer,TabVideo,Games",Default="FullscreenVideo,Games";
        check("Forced hiding off ignores everything",!ForcedHidePolicy.Applies("Off",All,Seen(@"C:\v\vlc.exe",true,true,true,"vlc")));
        check("Any fullscreen needs a fullscreen window",ForcedHidePolicy.Applies("Fullscreen","",Seen("a.exe",true))&&!ForcedHidePolicy.Applies("Fullscreen",All,Seen("a.exe",false,true)));
        check("Fullscreen video covers players and playing browsers only",
            ForcedHidePolicy.Applies("Media",Default,Seen(@"C:\v\vlc.exe",true))&&ForcedHidePolicy.Applies("Media",Default,Seen(@"C:\chrome.exe",true,false,true,"Chrome"))&&
            !ForcedHidePolicy.Applies("Media",Default,Seen(@"C:\chrome.exe",true))&&!ForcedHidePolicy.Applies("Media",Default,Seen(@"C:\chrome.exe",true,false,true,"Spotify.exe"))&&
            !ForcedHidePolicy.Applies("Media",Default,Seen(@"C:\word.exe",true,false,true,"Chrome")));
        check("A windowed player or a video tab counts only when chosen",
            !ForcedHidePolicy.Applies("Media",Default,Seen("mpv.exe",false,false,true))&&ForcedHidePolicy.Applies("Media","WindowPlayer",Seen("mpv.exe",false,false,true))&&
            ForcedHidePolicy.Applies("Media","TabVideo",Seen("msedge.exe",false,false,true,"MSEdge"))&&!ForcedHidePolicy.Applies("Media","TabVideo",Seen("msedge.exe")));
        check("Games count when chosen",ForcedHidePolicy.Applies("Media",Default,Seen("g.exe",false,true))&&!ForcedHidePolicy.Applies("Media","WindowPlayer",Seen("g.exe",true,true)));

        string[] list=["steam.exe",@"C:\Apps\Studio\obs64.exe"];
        check("Listed programs match by file name or full path",ForcedHidePolicy.ListedApp(list,@"D:\Games\Steam.exe")&&ForcedHidePolicy.ListedApp(list,"c:/apps/studio/OBS64.exe")&&
            !ForcedHidePolicy.ListedApp(list,@"C:\Other\obs64.exe")&&!ForcedHidePolicy.ListedApp(list,""));

        var pass=new Settings{ImportantPeople=new(){"Аня"}};pass.Normalize();
        bool Through(string kind,string title,string detail="",string? app=null)=>ForcedHidePolicy.Passes(pass,new InternalNotice(kind,title,detail,null,app,app));
        check("Calls, alarms and important people arrive while hidden",Through("external","Мама","Входящий звонок","WhatsApp")&&
            Through("timer","Пора вставать")&&Through("external","Будильник","","Microsoft.WindowsAlarms_8wekyb3d8bbwe!App")&&Through("external","Аня","Ты где?","Telegram"));
        check("Other alerts wait, downloads too",!Through("external","Олег","Call me later","Telegram")&&!Through("external","Sale","Входящий звонок","Shop")&&
            !Through("downloads","Download ready")&&!Through("updates","Update ready"));
        pass.ForcedHidePass="Downloads";check("Only the chosen groups pass",Through("downloads","Download ready")&&!Through("timer","x"));

        var queue=new InternalNotifications();var on=new Settings{ExternalNotifications=true};
        queue.Post(on,new("external","one","",null,"A"),false,_=>{},DateTimeOffset.UtcNow);
        queue.Post(on,new("external","two","",null,"B"),false,_=>{},DateTimeOffset.UtcNow);
        queue.Promote(notice=>notice.Title=="two");
        check("A passing alert moves ahead of waiting ones",queue.Count==2&&queue.Current?.Title=="two");

        var random=new Random(7);var spark=new Settings();bool changed=true;
        for(int i=0;i<20;i++){string before=spark.PetSparkAccessoryMode+spark.PetSparkAccessory;spark.RandomizePetLook(random);changed&=before!=spark.PetSparkAccessoryMode+spark.PetSparkAccessory;}
        check("A random look always changes Spark's accessory",changed&&spark.PetSparkAccessoryMode=="Manual");
        var cat=new Settings{PetCharacter="Cat"};cat.RandomizePetLook(random);
        check("A random look changes other pets too",cat.PetEditorHat&&cat.PetCharacter=="Cat");
    }
}
