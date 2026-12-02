using System;
using System.Linq;

namespace MayBi;

internal static class InteractionHotfixTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value){if(!value)throw new Exception("Assertion failed");}
        test("Hover pages preserve explicit choices while hiding the retired island system page",()=>
        {
            var s=new Settings{HoverFollowsWidgets=false};s.Normalize();foreach(var view in s.HoverViews)view.Enabled=true;foreach(var widget in s.Widgets)widget.Enabled=false;
            var before=s.Widgets.Select(w=>(w.Id,w.Enabled)).ToArray();
            Assert(HoverPagePolicy.Pages(s).Length==HoverPagePolicy.Ids.Length-1 && !HoverPagePolicy.Pages(s).Contains("system") && s.HoverViews.Single(v=>v.Id=="system").Enabled && !s.ClipboardHistory && before.SequenceEqual(s.Widgets.Select(w=>(w.Id,w.Enabled))));
            foreach(var tool in s.Tools.Where(t=>HoverPagePolicy.IsTool(t.Id)))
            {tool.Enabled=false;Assert(!HoverPagePolicy.Pages(s).Contains(tool.Id) && HoverPagePolicy.Pages(s).Length==HoverPagePolicy.Ids.Length-2);tool.Enabled=true;}
            s.HoverViews.Single(v=>v.Id=="system").Enabled=false;Assert(!HoverPagePolicy.Pages(s).Contains("system"));
            s.HoverViews.Reverse();Assert(HoverPagePolicy.Pages(s).SequenceEqual(s.HoverViews.Where(v=>v.Enabled && v.Id!="system").Select(v=>v.Id)));
        });
        test("Closed countdown selects a running session before a paused one and labels paused time",()=>
        {
            var now=new DateTimeOffset(2026,11,27,12,0,0,TimeSpan.Zero);var focus=new Countdown();var timer=new Countdown();
            focus.Start(120,now,"break");timer.Start(60,now);
            Countdown? Active(bool focusEnabled=true,bool timerEnabled=true)=>IslandCountdownPolicy.Select(focus,focusEnabled,timer,timerEnabled,now);
            Assert(Active()==focus);
            focus.Pause(now);Assert(Active()==timer && Active(timerEnabled:false)==focus);
            Assert(IslandCountdownPolicy.ClosedSummary(timer,false,now)==Localization.Text("Timer")+"  01:00");
            Assert(IslandCountdownPolicy.ClosedSummary(focus,true,now)=="Ⅱ "+Localization.Text("Break")+"  02:00");
            Assert(IslandCountdownPolicy.PreviewLabel(focus,true,now)==Localization.Text("Break")+Localization.Text(" · paused"));
            timer.Pause(now);Assert(Active()==focus && Active(focusEnabled:false)==timer);
            timer.Resume(now);Assert(Active()==timer && IslandCountdownPolicy.Select(focus,true,timer,true,now.AddSeconds(60))==focus);
            focus.Reset();timer.Reset();Assert(Active()==null && IslandCountdownPolicy.PreviewLabel(timer,false,now)==Localization.Text("Timer"));
        });
        test("Mixer fallback is compact app identity and process lookup uses local limited query",()=>
        {
            Assert(MixerAppIcon.Monogram("Discord")=="DI" && MixerAppIcon.Monogram("LEDKeeper")=="LE" && MixerAppIcon.Monogram("System sounds")=="SS" && MixerAppIcon.Monogram(" ! ")=="•");
            string? local=AudioMixer.LocalProcessImage((uint)Environment.ProcessId);
            Assert(local!=null && local.Equals(Environment.ProcessPath,StringComparison.OrdinalIgnoreCase) && AudioMixer.LocalProcessImage(0)==null && AudioMixer.LocalProcessImage(uint.MaxValue)==null);
            var shortcut=new Shortcut{Name="Current process",Target=local!};var first=AppIconCache.GetAsync(shortcut);var second=AppIconCache.GetAsync(shortcut);
            var icon=first.GetAwaiter().GetResult();Assert(ReferenceEquals(first,second) && icon is {IsFrozen:true,PixelWidth:>0});
        });
    }
}
