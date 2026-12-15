using System;
using System.Linq;
using System.Windows.Media;
namespace MayBi;
internal static class FocusDimTests
{
    internal static void Run(Action<string,Action> test)
    {
        void Assert(bool condition,string reason="Focus dimming invariant failed"){if(!condition)throw new Exception(reason);}
        var now=DateTimeOffset.UtcNow;
        test("Focus dimming is off by default and odd values are cleaned up",()=>
        {
            var fresh=new Settings();fresh.Normalize();
            Assert(!fresh.FocusDimEnabled&&!fresh.FocusDimWithTimer&&fresh.FocusDimStrength==55&&fresh.FocusDimStyle=="Black"&&fresh.FocusDimFadeMs==260,"defaults");
            Assert(fresh.FocusDimAllDisplays&&fresh.FocusDimPauseGames&&fresh.FocusDimPauseFullscreen&&!fresh.FocusDimHideFromCapture,"pause defaults");
            Assert(fresh.FocusDimHotkeyEnabled&&fresh.FocusDimHotkeyModifiers=="Ctrl+Alt"&&fresh.FocusDimHotkeyKey=="F","shortcut defaults");
            var odd=new Settings{FocusDimStrength=400,FocusDimFadeMs=-5,FocusDimStyle="Neon",FocusDimHotkeyModifiers="Win",FocusDimHotkeyKey="F12"};odd.Normalize();
            Assert(odd.FocusDimStrength==90&&odd.FocusDimFadeMs==0&&odd.FocusDimStyle=="Black"&&odd.FocusDimHotkeyModifiers=="Ctrl+Alt"&&odd.FocusDimHotkeyKey=="F","normalize");
            var low=new Settings{FocusDimStrength=0,FocusDimFadeMs=5000};low.Normalize();
            Assert(low.FocusDimStrength==10&&low.FocusDimFadeMs==800,"bounds");
        });
        test("Focus dimming follows the switch and the work part of focus sessions",()=>
        {
            var idle=new Countdown();
            Assert(!FocusDimPolicy.Wanted(new Settings(),idle,null,now),"off by default");
            Assert(FocusDimPolicy.Wanted(new Settings{FocusDimEnabled=true},idle,null,now),"switch");
            var timer=new Settings{FocusDimWithTimer=true};
            Assert(!FocusDimPolicy.Wanted(timer,idle,null,now),"no session");
            var work=new Countdown();work.Start(1500,now,"work");
            Assert(FocusDimPolicy.FocusWork(work,now)&&FocusDimPolicy.Wanted(timer,work,null,now),"work session dims");
            Assert(!FocusDimPolicy.Wanted(timer,work,work.RunId,now),"snoozed session");
            Assert(!FocusDimPolicy.Wanted(timer,work,null,now.AddSeconds(1600)),"finished session");
            var rest=new Countdown();rest.Start(300,now,"break");
            Assert(!FocusDimPolicy.Wanted(timer,rest,null,now),"break lifts the shade");
            work.Pause(now.AddSeconds(10));
            Assert(!FocusDimPolicy.Wanted(timer,work,null,now.AddSeconds(10)),"paused session");
            var next=new Countdown();next.Start(1500,now,"work");
            Assert(FocusDimPolicy.Wanted(timer,next,work.RunId,now),"a new session ends the snooze");
            Assert(!FocusDimPolicy.Wanted(new Settings(),next,null,now),"timer link off");
        });
        test("Focus dimming steps aside in games and full-screen apps when asked",()=>
        {
            var s=new Settings();
            Assert(FocusDimPolicy.PauseReason(s,true,false)=="Game"&&FocusDimPolicy.PauseReason(s,false,true)=="Fullscreen"&&FocusDimPolicy.PauseReason(s,false,false)=="","reasons");
            var keep=new Settings{FocusDimPauseGames=false,FocusDimPauseFullscreen=false};
            Assert(FocusDimPolicy.PauseReason(keep,true,true)=="","options off");
        });
        test("Focus dimming shades, strength and fade are real values",()=>
        {
            var accent=Color.FromRgb(200,100,50);
            Assert(FocusDimPolicy.StyleTitles.Select(style=>style.Id).SequenceEqual(Settings.FocusDimStyles),"every style has a title");
            Assert(FocusDimPolicy.StyleTitles.Select(style=>FocusDimPolicy.ShadeColor(style.Id,accent)).Distinct().Count()==FocusDimPolicy.StyleTitles.Length,"distinct shades");
            Assert(FocusDimPolicy.ShadeColor("Black",accent)==Colors.Black,"black");
            var tinted=FocusDimPolicy.ShadeColor("Accent",accent);
            Assert(tinted.R>tinted.B&&tinted.R<accent.R,"accent shade is a dark accent");
            Assert(FocusDimPolicy.Alpha(0)==0&&FocusDimPolicy.Alpha(100)==255&&FocusDimPolicy.Alpha(55)==140,"alpha");
            var s=new Settings{FocusDimFadeMs=300};
            Assert(FocusDimPolicy.FadeMs(s,true)==300&&FocusDimPolicy.FadeMs(s,false)==0,"motion");
            s.ReduceMotion=true;Assert(FocusDimPolicy.FadeMs(s,true)==0,"reduce motion");
        });
        test("Focus dimming keeps the taskbar and Start bright and treats the desktop as nothing in front",()=>
        {
            foreach(string shell in new[]{"Shell_TrayWnd","Shell_SecondaryTrayWnd","Windows.UI.Core.CoreWindow","#32768","MultitaskingViewFrame"})
                Assert(FocusDimPolicy.Classify(shell)==FocusTargetKind.Hold,"hold "+shell);
            Assert(FocusDimPolicy.Classify("Progman")==FocusTargetKind.Desktop&&FocusDimPolicy.Classify("WorkerW")==FocusTargetKind.Desktop,"desktop");
            Assert(FocusDimPolicy.Classify("Chrome_WidgetWin_1")==FocusTargetKind.Window&&FocusDimPolicy.Classify("Notepad")==FocusTargetKind.Window,"apps");
        });
        test("Focus dimming settings reset and export with the Content page, shortcut excluded from shared looks",()=>
        {
            var keys=FocusDimPolicy.SettingNames();
            Assert(keys.Length==12,"property count");
            Assert(keys.All(key=>PreferenceReset.Categories["Content"].Contains(key)),"reset");
            // Shared looks carry the shade but never this machine's shortcut.
            Assert(keys.Where(key=>!key.Contains("Hotkey")).All(key=>CustomizationProfile.CustomizationKeys.Contains(key)),"export");
            Assert(!keys.Where(key=>key.Contains("Hotkey")).Any(key=>CustomizationProfile.CustomizationKeys.Contains(key)),"shortcut stays private");
        });
        test("Focus dimming shortcut joins MayBi shortcut conflict checks",()=>
        {
            var fresh=new Settings();
            Assert(HotkeyPolicy.ConflictTarget(fresh,"FocusDim")==null,"default shortcut is free");
            var clash=new Settings{FocusDimHotkeyKey=fresh.HotkeyKey,FocusDimHotkeyModifiers=fresh.HotkeyModifiers};
            Assert(HotkeyPolicy.ConflictTarget(clash,"FocusDim")=="Panel"&&HotkeyPolicy.ConflictTarget(clash,"Panel")=="FocusDim","clash found both ways");
            clash.FocusDimHotkeyEnabled=false;
            Assert(HotkeyPolicy.ConflictTarget(clash,"Panel")==null,"disabled shortcut never clashes");
        });
    }
}
