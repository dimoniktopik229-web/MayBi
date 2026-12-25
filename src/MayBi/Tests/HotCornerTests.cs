using System;
using System.Drawing;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class HotCornerTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool ok,string reason){if(!ok)throw new Exception(reason);}
        test("Hot corners offer the actions of the mockup and every old one still works",()=>
        {
            Assert(HotCornerPolicy.Groups.Length==4&&HotCornerPolicy.Actions.Length==20&&HotCornerPolicy.Actions.Select(a=>a.Id).Distinct().Count()==20,"The list of actions changed: "+HotCornerPolicy.Actions.Length);
            foreach(string id in new[]{"None","Library","ShowDesktop","TaskView","Notifications","QuickSettings","Lock"})
            {
                var s=new Settings{HotCornerTopLeft=id};HotCornerPolicy.Normalize(s);Assert(s.HotCornerTopLeft==id,"An old action was lost: "+id);
            }
        });
        test("A corner keeps its program and its shortcut, and drops a damaged one",()=>
        {
            var s=new Settings{HotCornerTopLeft=@"Open: C:\Program Files\App\app.exe ",HotCornerTopRight="Keys:alt+CTRL+k",HotCornerBottomLeft="Keys:Ctrl+Bogus",HotCornerBottomRight="Format:C"};HotCornerPolicy.Normalize(s);
            Assert(s.HotCornerTopLeft==@"Open:C:\Program Files\App\app.exe"&&s.HotCornerTopRight=="Keys:Alt+Ctrl+K",s.HotCornerTopLeft+" / "+s.HotCornerTopRight);
            Assert(s.HotCornerBottomLeft=="Keys"&&s.HotCornerBottomRight=="ShowDesktop",s.HotCornerBottomLeft+" / "+s.HotCornerBottomRight);
            Assert(HotCornerPolicy.Split(s.HotCornerTopLeft)==("Open",@"C:\Program Files\App\app.exe"),"The drive letter broke the program's path.");
        });
        test("Shortcuts are read as keys with one ordinary key at the end",()=>
        {
            Assert(KeyChord.Parse("Ctrl+Shift+F11") is {} keys&&keys.SequenceEqual(new ushort[]{0x11,0x10,0x7A}),"Ctrl+Shift+F11 is wrong.");
            Assert(KeyChord.Parse("Win+Left") is {} arrow&&arrow.SequenceEqual(new ushort[]{0x5B,0x25})&&KeyChord.Parse("F5") is [0x74],"Named keys are wrong.");
            foreach(string bad in new[]{"","Ctrl","K+Ctrl","Ctrl+Ctrl+K","Ctrl+K+L","F25","Ctrl++"})Assert(KeyChord.Parse(bad)==null,"Accepted as a shortcut: "+bad);
        });
        test("Each display may have its own corners, the shared ones serve the rest",()=>
        {
            var s=new Settings{HotCornerTopRight="Lock"};s.HotCornerMonitors[@"\\.\DISPLAY2"]=new(){TopRight="Note"};HotCornerPolicy.Normalize(s);
            Assert(HotCornerPolicy.Action(s,HotCorner.TopRight,@"\\.\DISPLAY2")=="Lock","Own corners worked while they are off.");
            s.HotCornersPerMonitor=true;
            Assert(HotCornerPolicy.Action(s,HotCorner.TopRight,@"\\.\DISPLAY2")=="Note"&&HotCornerPolicy.Action(s,HotCorner.TopRight,@"\\.\DISPLAY1")=="Lock","The displays share one action.");
            var screens=new[]{new Rectangle(0,0,1920,1080),new Rectangle(1920,0,1920,1080)};
            Assert(HotCornerPolicy.Detect(screens,new(1919,0),6)==HotCorner.None&&HotCornerPolicy.Detect(screens,new(1919,0),6,true)==HotCorner.TopRight,"The corner between two displays is wrong.");
        });
        test("The middle of a side edge acts like a corner, the rest of the edge does not",()=>
        {
            var screens=new[]{new Rectangle(0,0,1920,1080),new Rectangle(1920,0,1920,1080)};
            Assert(HotCornerPolicy.Detect(screens,new(0,540),6)==HotCorner.LeftMiddle&&HotCornerPolicy.Detect(screens,new(3,615),6)==HotCorner.LeftMiddle,"The middle was missed.");
            Assert(HotCornerPolicy.Detect(screens,new(0,640),6)==HotCorner.None&&HotCornerPolicy.Detect(screens,new(20,540),6)==HotCorner.None,"More than the middle acts.");
            Assert(HotCornerPolicy.Detect(screens,new(1919,540),6)==HotCorner.None&&HotCornerPolicy.Detect(screens,new(1919,540),6,true)==HotCorner.RightMiddle&&HotCornerPolicy.Detect(screens,new(3839,540),6)==HotCorner.RightMiddle,"The edge between two displays is wrong.");
            var s=new Settings{HotCornerLeft="Media",HotCornerRight="Bogus"};HotCornerPolicy.Normalize(s);
            Assert(HotCornerPolicy.Action(s,HotCorner.LeftMiddle)=="Media"&&HotCornerPolicy.Action(s,HotCorner.RightMiddle)=="None","The actions of the edges are wrong.");
            var place=HotCornerMark.Place(HotCorner.RightMiddle,screens[1],new(230,380),1.5);Assert(place==new Rectangle(3840-345,540-285,345,570),"The mark stands wrong: "+place);
        });
        test("Every corner action has its icon",()=>
        {
            foreach(var (id,_) in HotCornerPolicy.Actions)Assert(id=="None"||HotCornerIcons.Has(id)&&!HotCornerIcons.For(id).Bounds.IsEmpty,"No icon: "+id);
        });
        test("The drop swells while the pointer waits, bounces when it fires and goes away",()=>
        {
            var start=HotCornerDrop.At(0,.4,double.NaN,double.NaN);var half=HotCornerDrop.At(.2,.4,double.NaN,double.NaN);var full=HotCornerDrop.At(2,.4,double.NaN,double.NaN);
            Assert(start.Out==0&&start.Ink==0&&half.Out is >.3 and <.7&&half.Ring==.5&&full.Out>.98&&full.Ink==1,"The drop grows wrong.");
            Assert(HotCornerDrop.At(.45,.4,.4,double.NaN).Bounce>0&&HotCornerDrop.At(1.5,.4,.4,double.NaN).Out<.001&&HotCornerDrop.At(.45,.4,double.NaN,.2).Out<.001,"The drop stays.");
            Assert(HotCornerDrop.DropTint(.2)==.2&&HotCornerDrop.DropTint(1)>.6,"White pages leave the icon unreadable.");
        });
        test("New corner settings are kept, cleaned and reset",()=>
        {
            var s=new Settings{HotCornerTrigger="Click",HotCornerEffect="Wave",HotCornersPerMonitor=true};s.HotCornerMonitors["A"]=new(){TopLeft="Quiet"};s.Normalize();
            var again=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;again.Normalize();
            Assert(again.HotCornerTrigger=="Click"&&again.HotCornerEffect=="Wave"&&again.HotCornersPerMonitor&&again.HotCornerMonitors["a"].TopLeft=="Quiet","A setting was lost after a restart.");
            var reset=PreferenceReset.ResetCandidate(again,"MayDock");Assert(reset.HotCornerTrigger=="Hover"&&reset.HotCornerEffect=="Drop"&&!reset.HotCornersPerMonitor&&reset.HotCornerMonitors.Count==0,"The reset left something.");
            var bad=new Settings{HotCornerTrigger="Shake",HotCornerEffect=""};HotCornerPolicy.Normalize(bad);Assert(bad.HotCornerTrigger=="Hover"&&bad.HotCornerEffect=="Drop","A damaged choice was kept.");
        });
        test("One press silences MayBi until the quiet hours end and one more brings the sound back",()=>
        {
            var noon=new DateTimeOffset(DateTime.Today.AddHours(12));
            var s=new Settings{QuietHours=false,QuietStart=22,QuietEnd=8,NotificationsSnoozedUntil=null,ModeQuietNotifications=false,VideoModeEnabled=false};
            NotificationPolicy.ToggleQuiet(s,noon);Assert(NotificationPolicy.Quiet(s,noon)&&!s.QuietHours&&s.NotificationsSnoozedUntil==new DateTimeOffset(DateTime.Today.AddDays(1).AddHours(8)),"At noon: "+s.NotificationsSnoozedUntil);
            NotificationPolicy.ToggleQuiet(s,noon);Assert(!NotificationPolicy.Quiet(s,noon),"The sound did not come back.");
            var night=new DateTimeOffset(DateTime.Today.AddHours(23));
            NotificationPolicy.ToggleQuiet(s,night);Assert(s.QuietHours&&NotificationPolicy.Quiet(s,night),"At night the schedule was not used.");
            NotificationPolicy.ToggleQuiet(s,night);Assert(!NotificationPolicy.Quiet(s,night),"At night the sound did not come back.");
        });
    }
}
