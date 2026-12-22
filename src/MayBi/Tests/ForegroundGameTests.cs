using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace MayBi;

internal static class ForegroundGameTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool condition,string message){if(!condition)throw new Exception(message);}
        static ForegroundGameEvidence Evidence(string path,string cls="",params string[] modules)=>new(path,"","",cls,modules);
        test("Foreground game detects installed Assassin executable and Steam Ubisoft engine games in windowed mode",()=>
        {
            Assert(ForegroundGamePolicy.IsGame(Evidence(@"D:\Games\Steam\steamapps\common\Assassin's Creed Black Flag Resynced\ACBlackFlag.exe")),"Installed game was missed without fullscreen geometry");
            Assert(ForegroundGamePolicy.IsGame(Evidence(@"D:\Games\A\game.exe","","steam_api64.dll")),"Steam game SDK was missed");
            Assert(ForegroundGamePolicy.IsGame(Evidence(@"D:\Games\A\game.exe","","uplay_r1_loader64.dll")),"Ubisoft game SDK was missed");
            Assert(ForegroundGamePolicy.IsGame(Evidence(@"D:\Games\A\player.exe","UnityWndClass","UnityPlayer.dll")),"Unity player was missed");
            Assert(ForegroundGamePolicy.IsGame(Evidence(@"D:\Games\A\Game-Win64-Shipping.exe","UnrealWindow")),"Unreal game was missed");
        });
        test("Foreground game leaves browsers creative editors launchers and ordinary Direct3D windows alone",()=>
        {
            foreach(string app in new[]{@"C:\Apps\chrome.exe",@"C:\Apps\Code.exe",@"D:\Steam\steamapps\common\Blender\blender.exe",@"D:\Unreal\UnrealEditor.exe",@"C:\Unity\Unity.exe",@"D:\Steam\steam.exe",@"C:\Ubisoft\UbisoftConnect.exe",@"D:\Steam\steamapps\common\wallpaper_engine\wallpaper64.exe"})
                Assert(!ForegroundGamePolicy.IsGame(Evidence(app,"","d3d11.dll","dxgi.dll")),"Ordinary application was classified as a game: "+app);
            Assert(!ForegroundGamePolicy.IsGame(Evidence(@"D:\Games\Launcher.exe","UnrealWindow","steam_api64.dll")),"A game launcher was suppressed");
            Assert(!ForegroundGamePolicy.IsGame(Evidence(@"D:\Steam\steamapps\common\Utility\Utility.exe")),"A Steam folder alone was treated as a game");
        });
        test("Foreground game says why it is a game and ignores fullscreen video",()=>
        {
            Assert(ForegroundGamePolicy.Reason(Evidence(@"D:\Games\Steam\steamapps\common\Mirage\ACMirage.exe"))=="Steam library","Library reason was lost");
            Assert(ForegroundGamePolicy.Reason(Evidence(@"C:\Program Files (x86)\GOG Galaxy\Games\Witcher\game.exe") with{CoversScreen=true})=="GOG library","A fullscreen GOG game was missed");
            Assert(ForegroundGamePolicy.Reason(Evidence(@"E:\XboxGames\Forza\Content\forza.exe") with{CoversScreen=true})=="Xbox library","A fullscreen Xbox game was missed");
            Assert(!ForegroundGamePolicy.IsGame(Evidence(@"E:\XboxGames\Forza\Content\forza.exe"),()=>[]),"A windowed library file without evidence became a game");
            Assert(ForegroundGamePolicy.Reason(Evidence(@"D:\Indie\Game.exe") with{KnownToWindows=true},()=>[])=="Xbox Game Bar list","A Game Bar game was missed");
            Assert(ForegroundGamePolicy.Reason(Evidence(@"D:\Indie\Game.exe") with{ExclusiveFullscreen=true},()=>[])=="Fullscreen Direct3D","An exclusive fullscreen game was missed");
            Assert(ForegroundGamePolicy.Reason(Evidence(@"C:\Java\bin\javaw.exe","GLFW30"),()=>[])=="Minecraft","Minecraft Java was missed");
            foreach(string player in new[]{@"C:\Apps\chrome.exe",@"C:\Apps\msedge.exe",@"C:\VLC\vlc.exe",@"C:\Daum\PotPlayerMini64.exe",@"C:\Apps\Telegram.exe"})
                Assert(!ForegroundGamePolicy.IsGame(Evidence(player) with{CoversScreen=true,ExclusiveFullscreen=true,KnownToWindows=true},()=>[]),"Fullscreen video started game mode: "+player);
            Assert(!ForegroundGamePolicy.IsGame(Evidence(@"C:\Java\bin\javaw.exe","SunAwtFrame"),()=>[]),"An ordinary Java window became a game");
        });
        test("Games with anti-cheat or administrator rights are recognised, browsers and players never",()=>
        {
            // The modules of such games cannot be read, so the folder beside the executable is the evidence.
            Assert(ForegroundGamePolicy.Reason(Evidence(@"D:\Games\Arena\Arena.exe") with{AntiCheat=true},()=>[])=="Anti-cheat","An anti-cheat game was missed");
            Assert(ForegroundGamePolicy.Reason(Evidence(@"D:\Steam\steamapps\common\Arena\Arena.exe") with{AntiCheat=true},()=>[])=="Steam library","An anti-cheat Steam game lost its library");
            Assert(ForegroundGamePolicy.Reason(Evidence(@"D:\Games\Arena\Arena.exe"),()=>["UnityPlayer.dll","EOSSDK-Win64-Shipping.dll"])!=null,"Shipped engine libraries were ignored");
            Assert(!ForegroundGamePolicy.IsGame(Evidence(@"D:\Games\Arena\CrashReporter.exe") with{AntiCheat=true},()=>[]),"A crash reporter became a game");
            Assert(!ForegroundGamePolicy.IsGame(Evidence(@"D:\Games\Arena\ArenaLauncher.exe") with{AntiCheat=true},()=>[]),"A launcher became a game");
            foreach(string player in new[]{@"C:\Apps\chrome.exe",@"C:\Apps\msedge.exe",@"C:\Apps\firefox.exe",@"C:\VLC\vlc.exe",@"C:\mpv\mpv.exe"})
                Assert(!ForegroundGamePolicy.IsGame(Evidence(player) with{AntiCheat=true,CoversScreen=true,ExclusiveFullscreen=true},
                    ()=>["UnityPlayer.dll","steam_api64.dll","EOSSDK-Win64-Shipping.dll","d3d11.dll"]),"A fullscreen browser or player became a game: "+player);
        });
        test("Standalone World of Tanks is recognised without Steam modules or fullscreen geometry",()=>
        {
            int reads=0;
            var tanks=new ForegroundGameEvidence(@"D:\Games\World_of_Tanks_EU\win64\WorldOfTanks.exe","WorldOfTanks","World of Tanks","",[]);
            Assert(ForegroundGamePolicy.IsGame(tanks,()=>{reads++;return [];}),"Standalone Wargaming client was missed.");
            Assert(reads==0,"World of Tanks unnecessarily enumerated game modules.");
            Assert(!ForegroundGamePolicy.IsGame(Evidence(@"D:\Games\World_of_Tanks_EU\WorldOfTanksLauncher.exe")),"Wargaming launcher was classified as a game.");
        });
        test("Foreground game reads modules only for inconclusive executable and window evidence",()=>
        {
            int reads=0;string[] ReadModules(){reads++;return ["steam_api64.dll"];}
            Assert(!ForegroundGamePolicy.IsGame(Evidence(@"D:\Games\Launcher.exe","UnrealWindow"),ReadModules),"Launcher exclusion changed");
            Assert(ForegroundGamePolicy.IsGame(Evidence(@"D:\Games\ACBlackFlag.exe"),ReadModules),"Known game executable changed");
            Assert(ForegroundGamePolicy.IsGame(Evidence(@"D:\Games\Game.exe","UnrealWindow"),ReadModules),"Known engine window changed");
            Assert(ForegroundGamePolicy.IsGame(Evidence(@"D:\Steam\steamapps\common\Game\Game-Win64-Shipping.exe"),ReadModules),"Known library game changed");
            Assert(reads==0,"Decisive evidence caused redundant module enumeration");
            Assert(ForegroundGamePolicy.IsGame(Evidence(@"D:\Games\Game.exe"),ReadModules)&&reads==1,"Module-detected game was missed or redundantly enumerated");
            Assert(!ForegroundGamePolicy.IsGame(Evidence(@"D:\Games\Crash.exe","UnrealWindow"),()=>{reads++;return [];} )&&reads==2,"Inconclusive crash window skipped module evidence");
        });
        test("Foreground game monitor decision is independent of geometry hover and automatic tuck preferences",()=>
        {
            var windowed=new VisibilitySnapshot(1,1,new(42),new(42),new(42),new(-1800,100,800,600),new(-1800,100,800,600),"left",false,true,true);
            Assert(windowed.GameOn("left")&&!windowed.GameOn("right"),"Game suppression crossed monitors");
            Assert(!windowed.Covers("left",new(-1920,0,1920,1080),new(-1920,0,1920,1040),true,true),"Windowed fixture accidentally relied on fullscreen coverage");
            Assert(!(windowed with{Eligible=false}).GameOn("left")&&!(windowed with{Game=false}).GameOn("left"),"A minimized or normal window retained game suppression");
        });
        test("Foreground game worker coalesces superseded requests and rejects exited process identity",()=>
        {
            var queued=new ConcurrentQueue<Action>();var reads=new List<(IntPtr Window,TaskCompletionSource<ForegroundGameProbeResult> Completion)>();bool alive=true;int changed=0,released=0;
            using var detector=new ForegroundGameDetector(queued.Enqueue,()=>changed++,(window,_)=>{var completion=new TaskCompletionSource<ForegroundGameProbeResult>();reads.Add((window,completion));return completion.Task;},window=>(uint)window.ToInt64(),(_,_)=>{});
            void Flush(){Assert(SpinWait.SpinUntil(()=>!queued.IsEmpty,2000),"Probe did not dispatch its result");while(queued.TryDequeue(out var action))action();}
            detector.IsGame(new(1));detector.IsGame(new(2));detector.IsGame(new(3));Assert(reads.Count==1,"Foreground churn started concurrent workers");
            reads[0].Completion.SetResult(new(false));Flush();Assert(reads.Count==2&&reads[1].Window==new IntPtr(3),"Worker did not skip a superseded foreground");
            reads[1].Completion.SetResult(new(true,123,()=>alive,()=>released++));Flush();
            Assert(detector.IsGame(new(3))&&changed==2&&reads.Count==2,"A valid cached classification was not reused");
            alive=false;Assert(!detector.IsGame(new(3))&&reads.Count==3,"Recycled PID/HWND reused an exited process classification");
            reads[2].Completion.SetResult(new(false,124));Flush();Assert(released==1,"Replaced identity handle was not released");
        });
        test("Foreground game failed probe retries finitely and cancels retry after leaving the game window",()=>
        {
            var queued=new ConcurrentQueue<Action>();var delayed=new Queue<Action>();int attempts=0;
            using var detector=new ForegroundGameDetector(queued.Enqueue,()=>{},(_,_)=>{attempts++;return Task.FromException<ForegroundGameProbeResult>(new UnauthorizedAccessException());},_=>42,(_,action)=>delayed.Enqueue(action));
            void Flush(){Assert(SpinWait.SpinUntil(()=>!queued.IsEmpty,2000),"Failed probe did not settle");while(queued.TryDequeue(out var action))action();}
            Assert(!detector.IsGame(new(1)),"A failed probe classified a game");Flush();
            Assert(delayed.Count==1,"Initial negative result did not retry module loading");delayed.Dequeue()();Flush();delayed.Dequeue()();Flush();
            Assert(attempts==3&&delayed.Count==0,"Negative detection kept polling without a bound");
            detector.IsGame(new(2));Flush();Assert(delayed.Count==1,"A new foreground did not get a new retry budget");
            detector.IsGame(IntPtr.Zero);delayed.Dequeue()();Assert(attempts==4,"A delayed probe ran after returning to the desktop");
        });
        test("Foreground game disposed worker releases its late identity without publishing",()=>
        {
            var completion=new TaskCompletionSource<ForegroundGameProbeResult>();int release=0,changed=0;
            var detector=new ForegroundGameDetector(_=>throw new Exception("Disposed worker dispatched"),()=>changed++,(_,_)=>completion.Task,_=>1,(_,_)=>{});
            detector.IsGame(new(1));detector.Dispose();completion.SetResult(new(true,1,()=>true,()=>release++));
            Assert(SpinWait.SpinUntil(()=>release==1,2000)&&changed==0,"Shutdown leaked or published the worker identity");
        });
    }
}
