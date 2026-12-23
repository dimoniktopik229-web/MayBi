using System;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
namespace MayBi;
internal static class ActivityToolsTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string message){if(!value)throw new Exception(message);}
        test("Quick access secondary action rows reflow without dropping or overlapping controls",()=>
        {
            var panel=new SecondaryToolGrid(3,108);
            var first=new Border{MinHeight=28};var second=new Border{MinHeight=42};var last=new Border{MinHeight=30};
            panel.Children.Add(first);panel.Children.Add(second);panel.Children.Add(last);
            void Layout(double width){panel.Measure(new Size(width,double.PositiveInfinity));panel.Arrange(new Rect(new Size(width,panel.DesiredSize.Height)));}
            Layout(350);
            Rect a=LayoutInformation.GetLayoutSlot(first),b=LayoutInformation.GetLayoutSlot(second),c=LayoutInformation.GetLayoutSlot(last);
            Assert(a.Y==0&&b.Y==0&&c.Y==0&&a.Right<b.Left&&b.Right<c.Left&&panel.DesiredSize.Height==42,"Wide actions should share one row with no overlapping hit area.");
            Layout(280);
            a=LayoutInformation.GetLayoutSlot(first);b=LayoutInformation.GetLayoutSlot(second);c=LayoutInformation.GetLayoutSlot(last);
            Assert(a.Y==0&&b.Y==0&&c.Y>=42&&panel.DesiredSize.Height==72,"Medium actions should wrap the remaining control below the first row.");
            Layout(200);
            a=LayoutInformation.GetLayoutSlot(first);b=LayoutInformation.GetLayoutSlot(second);c=LayoutInformation.GetLayoutSlot(last);
            Assert(a.Y==0&&b.Y>=28&&c.Y>=70&&panel.DesiredSize.Height==100,"Narrow actions should use three stacked, fully measured rows.");
            second.Visibility=Visibility.Collapsed;Layout(200);
            Assert(LayoutInformation.GetLayoutSlot(last).Y>=28&&panel.DesiredSize.Height==58,"A collapsed action must not consume a row.");
        });
        test("Tools live activity rows retain controls and invoke refreshed producer actions",()=>
        {
            var rows=new MayBiTools.ActivityRows();int opened=0,canceled=0;
            MayBiActivity Item(string id,string value,Action open,Action? cancel)=>new(id,"Synthetic "+id,"timer",value,"",open,cancel,null,1);
            rows.Update([Item("event","00:02",()=>opened+=1,()=>canceled+=1)]);
            var open=(Button)rows.Body.Children[0];var cancel=(Button)rows.Body.Children[1];
            rows.Update([Item("event","00:01",()=>opened+=10,()=>canceled+=10)]);
            Assert(ReferenceEquals(open,rows.Body.Children[0])&&ReferenceEquals(cancel,rows.Body.Children[1]),"A producer tick replaced focused activity controls.");
            Assert(Equals(open.Content,"Synthetic event · 00:01"),"Retained controls show stale elapsed time.");
            open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(opened==10&&canceled==10,"Retained controls invoked stale producer callbacks.");
            rows.Update([Item("event","00:00",()=>{},null)]);Assert(rows.Body.Children.Count==1&&ReferenceEquals(open,rows.Body.Children[0]),"Removing cancellation replaced the open control or left a stale action.");
            rows.Update([]);Assert(rows.Body.Children.Count==1&&rows.Body.Children[0] is TextBlock,"Removing the last activity left stale producer controls.");
        });
        test("Tools inline activity rows navigate within their host and preserve producer cancellation",()=>
        {
            int external=0,canceled=0;string selected="";MayBiActivity? opened=null;
            var rows=new MayBiTools.ActivityRows(activity=>{opened=activity;selected=activity.Id;});
            rows.Update([new("record","Recording","screen","00:01","",()=>external++,()=>canceled++,null,1)]);
            var open=(Button)rows.Body.Children[0];
            rows.Update([new("record","Recording","screen","00:02","",()=>external+=10,()=>canceled+=10,null,1)]);
            open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ((Button)rows.Body.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(external==0&&selected=="record"&&opened?.Value=="00:02"&&canceled==10,"An inline row opened an external host, used stale data, or replaced cancellation.");
        });
        test("Tools activity rows preserve configured order when arrivals change",()=>
        {
            var rows=new MayBiTools.ActivityRows();MayBiActivity Item(string id)=>new(id,id,"timer","1","",()=>{},null,null,1);
            rows.Update([Item("first"),Item("second")]);var first=rows.Body.Children[0];var second=rows.Body.Children[1];
            rows.Update([Item("second"),Item("first"),Item("third")]);
            Assert(rows.Body.Children.Count==3&&ReferenceEquals(second,rows.Body.Children[0])&&ReferenceEquals(first,rows.Body.Children[1]),"Activity reordering lost controls or displayed an obsolete order.");
        });
        test("Legacy download capsule settings are ignored without breaking other capsules",()=>
        {
            const string saved="""{"DownloadsEnabled":true,"DownloadsFolder":"C:/old-downloads","MayFinderLeftSlot":"Downloads","CapsuleLeftOrder":["Media","Downloads","Volume"],"ActivityKindOrder":["event","download","record","power","transfer"],"ActivityEnabledKinds":["event","record","download","power","transfer"],"ProgressBrowser":false}""";
            var s=JsonSerializer.Deserialize<Settings>(saved)!;s.Normalize();
            Assert(!s.ActivityKindOrder.Contains("download")&&!s.ActivityEnabledKinds.Contains("download"),"A retired activity category is still configurable.");
            Assert(s.CapsuleLeftOrder.SequenceEqual(new[]{"Media","Volume"})&&MayFinderSlotSettings.ActiveSource(s)=="Media","Legacy left selection did not fall back to a remaining source.");
            Assert(!s.ProgressBrowser&&s.ActivityKindOrder.IndexOf("event")<s.ActivityKindOrder.IndexOf("record")&&s.ActivityKindOrder[0]=="timer","An unrelated preference or priority was changed.");
            var registry=new MayBiActivityRegistry();
            foreach(var id in new[]{"download-arrival","maybi-url-download","workspace-restore","phone-transfer","event-countdown","power-countdown","record"})
                registry.Publish(id,id,"timer","1","",()=>{},null,null);
            Assert(registry.Ordered(s).Select(x=>x.Id).SequenceEqual(new[]{"event-countdown","workspace-restore","record","power-countdown","phone-transfer"}),"Removed producers resurfaced or an unrelated capsule was lost/reordered.");
            var imported=new Settings{MayFinderLeftSlot="Media"};
            CustomizationProfile.Import("{\"format\":\"luma.layout.v1\",\"values\":"+saved+"}",imported);
            Assert(imported.ActivityKindOrder.SequenceEqual(s.ActivityKindOrder)&&imported.CapsuleLeftOrder.SequenceEqual(s.CapsuleLeftOrder),"A legacy exported layout did not drop the removed slots.");
            var roundTrip=JsonSerializer.Serialize(s);
            Assert(!roundTrip.Contains("DownloadsEnabled")&&!roundTrip.Contains("DownloadsFolder"),"A retired setting was written again.");
        });
        test("Tools activity registry preserves selection and cancels only the requested producer",()=>
        {
            var s=new Settings();s.Normalize();var registry=new MayBiActivityRegistry();int cancelled=0;registry.Publish("record-screen","Recording","screen","00:12","",()=>{},()=>cancelled++,2);registry.Publish("event-countdown","Meeting","timer","04:00","",()=>{},null,null);registry.Select("record-screen");registry.Publish("record-screen","Recording","screen","00:13","",()=>{},()=>cancelled++,.25);
            Assert(registry.Front(s)?.Id=="record-screen","A value refresh stole the selected front activity.");Assert(registry.Ordered(s).Single(a=>a.Id=="record-screen").Progress==.25,"Progress was not refreshed.");registry.Cycle(s,1);Assert(registry.Front(s)?.Id=="event-countdown","Vertical cycle did not reach the next activity.");registry.Cycle(s,-1);Assert(registry.Front(s)?.Id=="record-screen","Reverse cycle did not restore the previous activity.");registry.Front(s)!.Cancel!();Assert(cancelled==1,"Cancel invoked more than the selected action.");registry.Remove("record-screen");Assert(registry.Ordered(s).Length==1&&registry.Front(s)?.Id=="event-countdown","Removing a recording removed another producer.");
        });
        test("Activity projection caches unchanged observations without losing mutable preferences or callbacks",()=>
        {
            var s=new Settings();s.Normalize();var registry=new MayBiActivityRegistry();int opened=0,cancelled=0;
            Action firstOpen=()=>opened++,secondOpen=()=>opened+=10,cancel=()=>cancelled++;
            registry.Publish("record-screen","Recording","screen","00:12","",firstOpen,null,.1);
            registry.Publish("event-meeting","Meeting","timer","04:00","",firstOpen,null,null);
            var initial=registry.OrderedSnapshot(s);
            for(int i=0;i<100;i++)Assert(ReferenceEquals(initial,registry.OrderedSnapshot(s)),"An unchanged read discarded the ordered projection.");
            registry.Publish("record-screen","Recording","screen","00:12","",firstOpen,null,.1);
            Assert(ReferenceEquals(initial,registry.OrderedSnapshot(s)),"An identical publication discarded the ordered projection.");
            registry.Publish("record-screen","Recording","screen","00:12","",secondOpen,cancel,.1);registry.Select("record-screen");
            Assert(!ReferenceEquals(initial,registry.OrderedSnapshot(s)),"Changed callbacks did not invalidate the projection.");
            registry.Front(s)!.Open();registry.Front(s)!.Cancel!();Assert(opened==10&&cancelled==1,"Updated callbacks were lost.");
            var beforePriority=registry.OrderedSnapshot(s);int record=s.ActivityKindOrder.IndexOf("record"),eventIndex=s.ActivityKindOrder.IndexOf("event");
            (s.ActivityKindOrder[record],s.ActivityKindOrder[eventIndex])=(s.ActivityKindOrder[eventIndex],s.ActivityKindOrder[record]);
            Assert(!ReferenceEquals(beforePriority,registry.OrderedSnapshot(s))&&registry.OrderedSnapshot(s)[0].Id=="event-meeting","In-place priority change left stale order.");
            s.ActivityEnabledKinds.Remove("record");Assert(registry.Front(s)?.Id=="event-meeting","In-place visibility change left stale activity.");
            s.ActivityEnabledKinds.Add("record");Assert(registry.Front(s)?.Id=="record-screen","Re-enabled selection was not restored.");
            var independent=registry.Ordered(s);independent[0]=independent[1];Assert(registry.OrderedSnapshot(s)[0].Id=="event-meeting","Independent array mutated the cached snapshot.");
            registry.Remove("event-meeting");Assert(registry.OrderedSnapshot(s).Length==1,"Removed activity was retained in projection.");
        });
        test("Tools activity preferences normalize invalid imports and preserve enabled availability",()=>
        {
            var s=new Settings{ActivityKindOrder=["invalid","event","event"],ActivityEnabledKinds=["record","invalid"],SmartDiskFreeGb=double.NaN,SmartRamPercent=1000,SmartHungSeconds=-5,SmartWarningCooldownMinutes=0};s.Normalize();Assert(s.ActivityKindOrder.Count==ActivityOrder.Default.Length&&s.ActivityKindOrder.Distinct().Count()==ActivityOrder.Default.Length&&s.ActivityKindOrder[1]=="event","Activity order was not repaired deterministically.");Assert(s.ActivityEnabledKinds.SequenceEqual(new[]{"record"}),"An unavailable or disabled activity was silently enabled.");Assert(s.SmartDiskFreeGb==10&&s.SmartRamPercent==99&&s.SmartHungSeconds==5&&s.SmartWarningCooldownMinutes==1,"Malformed warning thresholds escaped safe limits.");
        });
        test("Every kind of content has exactly one place and agrees with the older switches",()=>
        {
            var s=new Settings();s.Normalize();
            foreach(string kind in ContentPlaces.Kinds)foreach(string place in new[]{ContentPlaces.Capsule,ContentPlaces.Island,ContentPlaces.Nowhere})
            {
                ContentPlaces.Set(s,kind,place);s.Normalize();
                Assert(ContentPlaces.Of(s,kind)==place,kind+" did not move to "+place+".");
            }
            Assert(!s.WeatherOnClosed&&!s.PrivacyDotEnabled&&s.ClosedMediaContent=="None"&&s.ActivityEnabledKinds.Count==0,"An older switch was left on.");
            s.WeatherOnClosed=true;Assert(ContentPlaces.Of(s,"weather")==ContentPlaces.Island,"The older weather switch was ignored.");
            ContentPlaces.Set(s,"music",ContentPlaces.Capsule);ContentPlaces.Set(s,"lyrics",ContentPlaces.Island);
            Assert(ContentPlaces.Of(s,"music")==ContentPlaces.Capsule&&ContentPlaces.Of(s,"lyrics")==ContentPlaces.Island,"Lyrics on the island moved the music.");
            s=new Settings{ContentPlaces=new(){["unknown"]="Capsule",["battery"]="Sideways"}};s.Normalize();Assert(s.ContentPlaces.Count==0,"Invalid places survived.");
        });
        test("Every island and capsule setting can be applied, cancelled, saved, shared, reset and restored",()=>SettingPathTests.Follow(
            ("VolumeInIsland",false),("IslandVolumeLook","Ticks"),("DeviceFeedback",false),
            ("CapsuleShape","Plate"),("TimerLook","Drop"),("CapsuleGap",14d),("CapsuleWheel",false),("CapsuleMove",false),("CapsuleSnap",false),
            ("CapsuleAppear","Drop"),("CapsuleAppearMs",CapsuleMotion.LongestMs),
            ("ContentPlaces",new System.Collections.Generic.Dictionary<string,string>{["battery"]="Capsule"})));
        test("The capsule and the island never show the same activity",()=>
        {
            var s=new Settings();s.Normalize();var registry=new MayBiActivityRegistry();
            registry.Publish("record-screen","Recording","screen","00:12","",()=>{},null,null);registry.Publish("content-battery","Battery","battery","54 %","",()=>{},null,null);
            Assert(registry.OrderedSnapshot(s).Length==1&&registry.OnIsland(s,false)==null&&registry.OnIsland(s,true)==null,"The defaults changed.");
            ContentPlaces.Set(s,"record",ContentPlaces.Island);ContentPlaces.Set(s,"battery",ContentPlaces.Capsule);
            Assert(registry.OrderedSnapshot(s).Single().Id=="content-battery"&&registry.OnIsland(s,false)?.Id=="record-screen","A moved activity stayed behind.");
            ContentPlaces.Set(s,"record",ContentPlaces.Nowhere);ContentPlaces.Set(s,"battery",ContentPlaces.Island);
            Assert(registry.OrderedSnapshot(s).Length==0&&registry.OnIsland(s,false)==null&&registry.OnIsland(s,true)?.Id=="content-battery","A hidden activity is still shown.");
        });
        test("The chosen order decides which capsule stands at the island",()=>
        {
            var old=new Settings{ActivityKindOrder=["record","event","power","workspace","transfer"]};old.Normalize();Assert(old.ActivityKindOrder.SequenceEqual(ActivityOrder.Default),"An untouched order was not updated.");
            var s=new Settings();s.Normalize();ContentPlaces.Set(s,"downloads",ContentPlaces.Capsule);var registry=new MayBiActivityRegistry();Action none=()=>{};string tea=NamedTimerSchedule.ActivityId(Guid.NewGuid());
            registry.Publish("record-screen","Recording","screen","00:12","",none,null,null);
            registry.Publish(tea,"Tea","timer","12:00","",none,none,0,new(DateTimeOffset.UtcNow.AddMinutes(12),true,none));registry.SelectNextTimer(s);
            Assert(registry.Front(s)?.Id==tea,"The timer is second in the order and the recording third.");
            registry.Publish("content-downloads","Downloads","downloads","62 %","",none,null,.62);Assert(registry.Front(s)?.Id=="content-downloads","Downloads are first in the order.");
            ActivityOrder.Move(s,"record",0);Assert(ActivityOrder.Rows(s)[0]=="record"&&s.ActivityKindOrder.Count==ActivityOrder.Default.Length&&s.ActivityKindOrder[^1]=="workspace","The row did not move alone.");
            Assert(registry.Front(s)?.Id=="record-screen","A new order did not reach the island.");
            registry.Cycle(s,1);Assert(registry.Front(s)?.Id=="content-downloads","The wheel no longer turns to the next capsule.");
            registry.Publish("event-countdown","Meeting","timer","15","",none,null,null);Assert(registry.Front(s)?.Id=="content-downloads","A new activity pushed aside the one the person chose.");
        });
        test("Every capsule entrance starts away, ends at rest and turns back without a jump",()=>
        {
            foreach(string kind in CapsuleMotion.Kinds)
            {
                var end=CapsuleMotion.Pose(kind,1,false);Assert(end==new CapsulePose(0,0,1,1,1,1),"The capsule does not come to rest: "+kind);
                Assert(CapsuleMotion.Pose(kind,0,true)==(kind=="None"?end with{Opacity=0,Content=0}:end),"Leaving does not start at rest: "+kind);
                if(kind!="None"){var start=CapsuleMotion.Pose(kind,0,false);Assert(start.Shift<=-.9||start.Drop<=-1||start.Opacity<=0||start.ScaleX<=0,"The capsule is already there at the start: "+kind);}
            }
            foreach(double time in new[]{.1,.4,.9})Assert(Math.Abs(CapsuleMotion.Pose("Out",time,false).Shift-CapsuleMotion.Pose("Out",CapsuleMotion.Turn(time),true).Shift)<.001,"Turning back jumps.");
            foreach(double x in new[]{-100d,-60,-20,-8,-4})
            {
                var outline=CapsuleMotion.Joined(x,102,41,18,-4);Assert(outline.Bounds.Right<=x+102.5&&Math.Abs(outline.Bounds.Height-41)<.5,"The stretched edge has a wrong size at "+x);
            }
            Assert(CapsuleMotion.Joined(-60,102,41,18,-4).FillContains(new System.Windows.Point(-20,30))&&!CapsuleMotion.Joined(-4,102,41,18,-4).FillContains(new System.Windows.Point(-2,30)),"The neck does not hold the capsule or never lets it go.");
            Assert(CapsuleMotion.Neck(-10,3,35,8,41,14) is {} neck&&!neck.FillContains(new System.Windows.Point(-CapsuleMotion.Shoulder(41)-1,36))&&CapsuleMotion.Neck(8,3,35,8,41,14)==null,"The neck of a round capsule does not break.");
        });
        test("Live observations preserve activity order within a kind and keep cycle neighbors stable",()=>
        {
            var s=new Settings();s.Normalize();var registry=new MayBiActivityRegistry();
            registry.Publish("event-first","First","timer","10%","",()=>{},null,null);registry.Publish("event-second","Second","timer","20%","",()=>{},null,null);registry.Publish("event-third","Third","timer","30%","",()=>{},null,null);registry.Select("event-second");
            registry.Publish("event-first","First","timer","11%","",()=>{},null,null);
            Assert(registry.Ordered(s).Select(activity=>activity.Id).SequenceEqual(new[]{"event-first","event-second","event-third"}),"Updating a producer changed its position in the carousel.");
            registry.Cycle(s,-1);Assert(registry.Front(s)?.Id=="event-first","A live observation changed the selected activity's previous neighbor.");
            registry.Remove("event-first");registry.Publish("event-first","New arrival","timer","0%","",()=>{},null,null);
            Assert(registry.Ordered(s)[^1].Id=="event-first","A genuinely new arrival did not receive a new sequence position.");
        });
        test("Activity wheel keeps every full notch, fractional remainder and direction reversal",()=>
        {
            int remainder=0;
            Assert(ActivityCapsuleSurface.WheelSteps(30,ref remainder)==0&&remainder==30,"A partial notch advanced selection.");
            Assert(ActivityCapsuleSurface.WheelSteps(330,ref remainder)==-3&&remainder==0,"A combined wheel packet lost full notches.");
            Assert(ActivityCapsuleSurface.WheelSteps(-250,ref remainder)==2&&remainder==-10,"The negative wheel packet lost steps or remainder.");
            Assert(ActivityCapsuleSurface.WheelSteps(120,ref remainder)==-1&&remainder==0,"A previous fractional movement delayed a reversed full notch.");
        });
        test("Activity registry cycles arbitrary notch counts in one selection update",()=>
        {
            var s=new Settings();s.Normalize();var registry=new MayBiActivityRegistry();
            foreach(string id in new[]{"event-a","event-b","event-c","event-d"})registry.Publish(id,id,"timer","1%","",()=>{},null,null);
            registry.Select("event-a");registry.Cycle(s,3);Assert(registry.Front(s)?.Id=="event-d","A multi-notch update moved only one row.");
            registry.Cycle(s,-5);Assert(registry.Front(s)?.Id=="event-c","A large reverse update did not wrap correctly.");
            registry.Cycle(s,0);Assert(registry.Front(s)?.Id=="event-c","A zero update changed the selection.");
        });
        test("Left capsule normalization retains the legacy current source and hidden visibility across reload",()=>
        {
            var s=new Settings{MayFinderLeftSlot="Weather",CapsuleLeftOrder=["Media","Network","Reminder"]};s.Normalize();
            Assert(MayFinderSlotSettings.ActiveSource(s)=="Weather"&&s.CapsuleLeftOrder.SequenceEqual(new[]{"Media","Network","Reminder","Weather"}),"Legacy current source was replaced or left outside its editor.");
            s.MayFinderTrafficEnabled=false;s.Normalize();var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;restored.Normalize();
            Assert(MayFinderSlotSettings.ActiveSource(restored)=="Hidden"&&restored.MayFinderLeftSlot=="Weather"&&restored.CapsuleLeftOrder.Contains("Weather"),"Reload lost a hidden source or silently reenabled it.");
        });
        test("Left capsule edits swap duplicates and update only the selected source",()=>
        {
            var s=new Settings{MayFinderLeftSlot="Network",CapsuleLeftOrder=["Network","Volume","Media"]};s.Normalize();MayFinderSlotSettings.Replace(s,"Network","Volume");s.Normalize();
            Assert(s.MayFinderLeftSlot=="Volume"&&s.CapsuleLeftOrder.SequenceEqual(new[]{"Volume","Network","Media"}),"Selecting an existing item silently removed a row or did not update live content.");
            MayFinderSlotSettings.Replace(s,"Media","Weather");Assert(s.MayFinderLeftSlot=="Volume","Editing another carousel item stole the current selection.");MayFinderSlotSettings.Remove(s,"Volume");s.Normalize();
            Assert(s.MayFinderLeftSlot=="Network"&&!s.CapsuleLeftOrder.Contains("Volume"),"Removing the current item left a stale selection.");MayFinderSlotSettings.Cycle(s,-1);Assert(s.MayFinderLeftSlot=="Weather","Reverse cycling did not wrap to the final configured item.");
            MayFinderSlotSettings.Select(s,"Battery");s.Normalize();Assert(s.CapsuleLeftOrder.Contains("Battery")&&MayFinderSlotSettings.ActiveSource(s)=="Battery","The legacy picker and carousel do not share selection.");
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;restored.Normalize();Assert(restored.CapsuleLeftOrder.SequenceEqual(s.CapsuleLeftOrder)&&restored.MayFinderLeftSlot=="Battery","Selected content did not survive serialization.");
        });
        test("Left capsule retains all available configured sources instead of truncating late additions",()=>
        {
            var available=MayFinderSlotSettings.Sources.Where(id=>id!="Hidden").ToArray();
            var s=new Settings{CapsuleLeftOrder=available.ToList()};s.Normalize();s.Normalize();
            Assert(available.Length>8&&s.CapsuleLeftOrder.SequenceEqual(available),"Normalization silently discarded configured items after the eighth row.");
        });
        test("Left capsule wheel consumes every full notch and discards obsolete partial gestures",()=>
        {
            var wheel=new MayFinderLeftWheel();wheel.Configure("Next");
            Assert(wheel.Consume(30)==0&&wheel.Consume(90)==1,"A high-resolution wheel lost a partial notch.");
            Assert(wheel.Consume(-300)==-2&&wheel.Consume(-60)==-1,"A multi-notch wheel lost steps or the fractional remainder.");
            Assert(wheel.Consume(90)==0&&wheel.Consume(-30)==0&&wheel.Consume(-90)==-1,"Reversing the wheel retained stale motion from the previous direction.");
            Assert(wheel.Consume(90)==0,"A partial gesture fired early.");wheel.Configure("Volume");
            Assert(wheel.Consume(30)==0&&wheel.Consume(90)==1&&wheel.Consume(240)==2,"Switching the wheel action leaked earlier motion or applied the wrong number of volume steps.");
            wheel.Consume(60);wheel.Reset();Assert(wheel.Consume(60)==0,"A gesture from the previous visible capsule was retained.");
            wheel.Configure("None");Assert(wheel.Consume(240)==0,"A disabled wheel action consumed input.");
        });
        test("Left capsule multi-notch cycling wraps in either direction without revising its order",()=>
        {
            var s=new Settings{MayFinderLeftSlot="Network",CapsuleLeftOrder=["Network","Volume","Media","Battery"]};s.Normalize();
            MayFinderSlotSettings.Cycle(s,2);Assert(s.MayFinderLeftSlot=="Media","A two-notch gesture advanced only one source.");
            MayFinderSlotSettings.Cycle(s,-3);Assert(s.MayFinderLeftSlot=="Battery","Reverse multi-notch cycling did not wrap.");
            MayFinderSlotSettings.Cycle(s,8);MayFinderSlotSettings.Cycle(s,0);
            Assert(s.MayFinderLeftSlot=="Battery"&&s.CapsuleLeftOrder.SequenceEqual(new[]{"Network","Volume","Media","Battery"}),"An entire rotation changed source or order.");
        });
        test("Left capsule distinguishes absent or unavailable readings from measured zero",()=>
        {
            var battery=System.Windows.Forms.BatteryChargeStatus.Unknown;
            Assert(MayFinderWindow.BatterySlotText(battery,-1)==Localization.Text("Unavailable"),"Windows unknown (255) battery status was mistaken for an absent battery.");
            Assert(MayFinderWindow.BatterySlotText(System.Windows.Forms.BatteryChargeStatus.NoSystemBattery,1)==Localization.Text("No battery"),"A desktop without a battery reported a percentage.");
            Assert(MayFinderWindow.BatterySlotText(System.Windows.Forms.BatteryChargeStatus.Critical,0)=="0%"&&MayFinderWindow.BatterySlotText(System.Windows.Forms.BatteryChargeStatus.High,float.NaN)==Localization.Text("Unavailable"),"A measured empty battery and an invalid reading were not distinguished.");
            Assert(MayFinderWindow.VolumeSlotText(false,0)==Localization.Text("Unavailable")&&MayFinderWindow.VolumeSlotText(true,0)=="0%"&&MayFinderWindow.VolumeSlotText(true,.5f)=="50%"&&MayFinderWindow.VolumeSlotText(true,float.NaN)==Localization.Text("Unavailable"),"An unavailable audio output was presented as a measured reading.");
        });
        test("Left capsule Russian save feedback uses authored labels without internal option values",()=>
        {
            try
            {
                Localization.Configure(new Settings{UiLanguage="ru"});var s=new Settings();var before=JsonSerializer.SerializeToElement(s);
                s.CapsuleLeftOrder=["Volume"];s.MayFinderLeftSlot="Battery";s.CapsuleLeftWheel="Next";s.CapsuleLeftDoubleClick="Mixer";
                string feedback=SettingsChangeFeedback.Describe(before,s);
                Assert(feedback.StartsWith("Сохранено · ",StringComparison.Ordinal)&&feedback.Contains("обновлено",StringComparison.Ordinal)&&feedback.Contains("ещё 1",StringComparison.Ordinal),"Saved feedback fragments were not localized.");
                Assert(!feedback.Contains("updated",StringComparison.Ordinal)&&!feedback.Contains("Capsule Left",StringComparison.Ordinal)&&!feedback.Contains("May Finder",StringComparison.Ordinal)&&!feedback.Contains("Battery",StringComparison.Ordinal)&&!feedback.Contains("Mixer",StringComparison.Ordinal),"Feedback exposed an internal property or option instead of its authored caption.");
            }
            finally{Localization.Configure(new Settings());}
        });
        test("Tools event display retains total hours across day boundaries",()=>
        {
            Assert(EventCountdownText.Format(86400)=="24:00:00","A one-day event wrapped back to zero hours.");Assert(EventCountdownText.Format(172800)=="48:00:00","A two-day event wrapped back to zero hours.");Assert(EventCountdownText.Format(172801)=="48:00:01"&&EventCountdownText.Format(3599.1)=="1:00:00","Event display lost ceiling precision or remainder seconds.");
        });
        test("Tools safe event deadline survives serialization and pause without power actions",()=>
        {
            var now=new DateTimeOffset(2026,11,11,12,0,0,TimeSpan.Zero);var state=new MayBiEventState{Name="User event"};state.Countdown.Start(90,now);var restored=JsonSerializer.Deserialize<MayBiEventState>(JsonSerializer.Serialize(state))!;Assert(restored.Countdown.Remaining(now.AddSeconds(30))==60&&restored.Name=="User event","The persisted deadline or user title changed.");restored.Countdown.Pause(now.AddSeconds(30));Assert(!restored.Countdown.Running&&restored.Countdown.Remaining(now.AddHours(1))==60,"Paused time leaked away.");restored.Countdown.Resume(now.AddHours(1));Assert(!restored.Countdown.Complete(now.AddHours(1).AddSeconds(59))&&restored.Countdown.Complete(now.AddHours(1).AddSeconds(60)),"The resumed event completed at the wrong instant.");Assert(!restored.Countdown.Complete(now.AddHours(2)),"One event completed twice.");
        });
        test("Tools warnings cool down independently for each drive and application reason",()=>
        {
            var now=DateTimeOffset.UtcNow;var policy=new SmartWarningCooldown();var pause=TimeSpan.FromMinutes(15);Assert(policy.Accept("disk:C",now,pause),"First disk warning was hidden.");Assert(!policy.Accept("disk:C",now.AddMinutes(14),pause),"A repeated warning escaped cooldown.");Assert(policy.Accept("ram",now.AddMinutes(1),pause),"A disk warning suppressed a distinct memory reason.");Assert(policy.Accept("disk:D",now.AddMinutes(2),pause),"One drive suppressed another drive.");Assert(policy.Accept("disk:C",now.AddMinutes(15),pause),"The elapsed cooldown never reopened.");
        });
        test("Tools warnings discard scans across preference changes and reset a disabled hung observation",()=>
        {
            var settings=new Settings{SmartDiskWarnings=true,SmartHungWarnings=true};var scan=new SmartWarningScanState();
            Assert(scan.Configure(settings),"First scan did not initialize the hung observation window.");
            var first=scan.Options!;Assert(first.Enabled&&first.Disks&&first.Hungs,"Initial warning scan missed enabled policies.");
            settings.HideFullscreen=!settings.HideFullscreen;
            Assert(!scan.Configure(settings)&&scan.IsCurrent(first),"An unrelated settings save invalidated a live warning scan.");
            settings.SmartDiskFreeGb+=1;
            Assert(!scan.Configure(settings)&&!scan.IsCurrent(first),"A scan with an obsolete disk threshold stayed eligible.");
            var second=scan.Options!;settings.SmartDiskWarnings=false;
            Assert(!scan.Configure(settings)&&!scan.IsCurrent(second)&&scan.Options!.Enabled,"Disabling disk warnings left their old scan eligible or stopped enabled hung checks.");
            var third=scan.Options!;settings.SmartHungWarnings=false;
            Assert(scan.Configure(settings)&&!scan.IsCurrent(third)&&!scan.Options!.Enabled,"Disabling hung warnings failed to reset the observation window.");
            settings.SmartHungWarnings=true;
            Assert(scan.Configure(settings)&&!scan.IsCurrent(third),"Re-enabling the same warning options revived an earlier in-flight scan or hung observation.");
            settings.SmartHungSeconds+=1;Assert(scan.Configure(settings),"Changing the hung threshold left an obsolete observation window.");
        });
        test("Tools warning number fields revert to the latest accepted value",()=>
        {
            double value=90;int writes=0;
            string Commit(string text)=>SmartWarningNumberEdit.Commit(text,()=>value,30,99,next=>{value=(int)next;writes++;});
            Assert(Commit("75")=="75"&&value==75&&writes==1,"The accepted value was not applied.");
            Assert(Commit("invalid")=="75"&&Commit("100")=="75"&&writes==1,"An invalid edit restored the original page value or overwrote the setting.");
            Assert(Commit("75")=="75"&&writes==1,"Leaving an unchanged field caused a settings save.");
            Assert(Commit("81.5")=="81"&&value==81&&writes==2,"A normalized whole-number setting and its displayed value diverged.");
        });
        test("Tools warnings force inside delivery without Windows balloons",()=>
        {
            var s=new Settings{NotificationDelivery="Windows",QuietHours=false};var notices=new InternalNotifications();int balloons=0;notices.Post(s,new("smart-warning","Synthetic warning","Synthetic detail"),false,_=>balloons++,DateTimeOffset.UtcNow,insideOnly:true);Assert(notices.Count==1&&balloons==0,"A smart warning escaped the island-only route.");
        });
    }
}
