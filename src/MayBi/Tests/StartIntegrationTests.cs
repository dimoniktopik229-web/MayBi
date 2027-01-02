using System;
using System.IO;
using System.Linq;

namespace MayBi;

internal static class StartIntegrationTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string reason){if(!value)throw new Exception(reason);}
        test("Spark keeps the eyes on the small screen in every pet scene",()=>
        {
            var spark=new AssistantOrb{Width=64,Height=64,PreviewSettings=new Settings(),Character="Spark",PreviewMode=true};
            var cat=new AssistantOrb{Width=64,Height=64,PreviewSettings=new Settings(),Character="Cat",PreviewMode=true};
            double farthest=0;
            void Watch(PetCue? cue,PowerCountdownMood? mood,PetRareScene? rare)
            {
                spark.StartPetScene(cue,mood,rare,1000);cat.StartPetScene(cue,mood,rare,1000);
                for(int step=0;step<=40;step++)
                {
                    spark.SeekPetScene(step/40d);cat.SeekPetScene(step/40d);farthest=Math.Max(farthest,Math.Abs(cat.Gaze.X));
                    Assert(Math.Abs(spark.Gaze.X)<=AssistantOrb.SparkGazeX+.001&&Math.Abs(spark.Gaze.Y)<=AssistantOrb.SparkGazeY+.001,
                        $"Spark looks past the screen in {cue}{mood}{rare} at {step/40d:0.00}: {spark.Gaze}");
                    Assert(Math.Sign(spark.Gaze.X)==Math.Sign(cat.Gaze.X),$"Spark looks the other way in {cue}{mood}{rare}.");
                }
            }
            foreach(var cue in Enum.GetValues<PetCue>())Watch(cue,null,null);
            foreach(var mood in Enum.GetValues<PowerCountdownMood>())Watch(null,mood,null);
            foreach(var rare in Enum.GetValues<PetRareScene>())Watch(null,null,rare);
            Assert(farthest>6,"The other pets lost their wide look: "+farthest);
        });
        test("Native pet refresh reaches unloaded views and keeps draft previews isolated",()=>
        {
            var live=new AssistantOrb{Width=64,Height=64,Character="Orb",ReduceMotion=true};
            var draft=new Settings{PetCharacter="Cat"};
            var preview=new AssistantOrb{PreviewSettings=draft,Character="Cat",PreviewMode=true,ReduceMotion=true};
            var active=(System.Windows.Application.Current as App)?.Settings;
            try
            {
                AssistantOrb.ApplyLivePetSettings(new Settings{PetCharacter="Spark",ReduceMotion=true});
                Assert(live.Character=="Spark"&&!live.IsLoaded,"Unloaded native view retained the old pet.");
                Assert(preview.Character=="Cat"&&draft.PetCharacter=="Cat","Applied pet escaped into draft preview.");
                Assert(live.Presentation==PetPresentation.IslandHead,"Native pet default includes the body.");
                byte[] Render(PetPresentation presentation)
                {
                    live.Presentation=presentation;live.Measure(new System.Windows.Size(64,64));live.Arrange(new System.Windows.Rect(0,0,64,64));
                    // An unloaded FrameworkElement queues its OnRender invalidation.
                    // Draw through the same native renderer without a dispatcher turn.
                    var visual=new System.Windows.Media.DrawingVisual();using(var context=visual.RenderOpen())live.DrawCharacter(context,false);
                    var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(64,64,96,96,System.Windows.Media.PixelFormats.Pbgra32);bitmap.Render(visual);var pixels=new byte[64*64*4];bitmap.CopyPixels(pixels,64*4,0);return pixels;
                }
                var head=Render(PetPresentation.IslandHead);var full=Render(PetPresentation.FullCharacter);
                Assert(!head.SequenceEqual(full),"Head presentation still renders the full character.");
                Assert(Enumerable.Range(0,64*6).All(i=>head[(58*64+i)*4+3]==0),"Island head includes torso or feet below the CRT.");
                Assert(Enumerable.Range(0,64*8).Any(i=>full[(56*64+i)*4+3]>0),"Full studio character lost its feet asset.");
            }
            finally{if(active!=null)AssistantOrb.ApplyLivePetSettings(active);}
        });
        test("Balance reacts only to three actual moves within five seconds",()=>
        {
            var moves=new PetMoveBurst();Assert(!moves.Complete(0,true)&&!moves.Complete(1000,false)&&!moves.Complete(2000,true)&&moves.Complete(4000,true),"Move burst policy lost.");Assert(!moves.Complete(5000,true)&&!moves.Complete(11000,true)&&!moves.Complete(12000,true),"Isolated moves caused dizziness.");
        });
        test("Pet event sampler emits actual transitions without per-tick repetition",()=>
        {
            var sampler=new PetEventSampler();var now=new DateTime(2026,11,8,12,0,0);
            Assert(sampler.Sample(now,"",false,0).Count==0,"Startup invented a scene.");
            Assert(sampler.Sample(now,"Track A",true,0).SequenceEqual(new[]{PetCue.Music}),"Playback start missing.");
            Assert(sampler.Sample(now,"Track A",true,0).Count==0,"Music retriggered each sample.");
            Assert(sampler.Sample(now.AddMinutes(1),"Track A",true,125).SequenceEqual(new[]{PetCue.Minute,PetCue.Idle}),"Clock/idle transition missing.");
            Assert(sampler.Sample(now.AddMinutes(1),"Track A",true,320).Count==0,"Idle repeated.");
            Assert(sampler.Sample(now.AddMinutes(1),"Track A",true,0).SequenceEqual(new[]{PetCue.Stretch}),"Long idle recovery duplicated or missing.");
            sampler.Sample(now.AddMinutes(1),"Track A",true,125);
            Assert(sampler.Sample(now.AddMinutes(1),"Track A",true,0).SequenceEqual(new[]{PetCue.Wake}),"Short idle recovery missing.");
        });
        test("Pet rare policy obeys controls cooldown no repeats and priority",()=>
        {
            var s=new Settings{PetReactionChance=100,PetReactionCooldownSeconds=10};var policy=new PetReactionPolicy(_=>0);
            Assert(!policy.Accept(PetCue.Sneeze,0,s,false),"Busy pet accepted scene.");Assert(policy.Accept(PetCue.Sneeze,0,s,true),"Eligible scene missing.");
            Assert(!policy.Accept(PetCue.Bubbles,9000,s,true)&&!policy.Accept(PetCue.Sneeze,11000,s,true),"Cooldown or repeats lost.");Assert(policy.Accept(PetCue.Bubbles,11000,s,true),"Different later scene rejected.");
            s.PetReactionChance=0;Assert(!policy.Accept(PetCue.Sneeze,30000,s,true),"Zero chance triggered rare scene.");s.PetRareReactions=false;Assert(!policy.Accept(PetCue.Stretch,50000,s,true),"Disabled rare scene played.");
            foreach(var cue in new[]{PetCue.Wake,PetCue.Menu,PetCue.Search,PetCue.Drag,PetCue.Music,PetCue.Minute,PetCue.Notification})Assert(policy.Accept(cue,50000,s,true),"Ordinary reaction incorrectly gated by rarity: "+cue);
            s.PetLiveReactions=false;Assert(!policy.Accept(PetCue.Wake,50000,s,true),"Global switch ignored.");
        });
        test("Pet preferences persist normalize and survive layout round trip",()=>
        {
            var s=new Settings{PetReactionChance=200,PetReactionCooldownSeconds=-3,PowerTimerAppearance="bad"};s.Normalize();Assert(s.PetReactionChance==100&&s.PetReactionCooldownSeconds==10&&s.PowerTimerAppearance=="Auto","Invalid reaction preferences escaped normalization.");
            s.PowerTimerAppearance="Spring";s.PetRareReactions=false;var restored=System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(s))!;Assert(!restored.PetRareReactions&&restored.PowerTimerAppearance=="Spring","Preferences lost during storage round trip.");var imported=new Settings();CustomizationProfile.Import(CustomizationProfile.Export(s),imported);Assert(imported.PowerTimerAppearance=="Spring"&&!imported.PetRareReactions,"Layout dropped reactions.");
            foreach(string key in new[]{"PetLiveReactions","PetRareReactions","PetReactionChance","PetReactionCooldownSeconds","PowerTimerAppearance"})Assert(PreferenceReset.Categories["IslandPet"].Contains(key)&&!PreferenceReset.Categories["Appearance"].Contains(key)&&!PreferenceReset.Categories["StartPet"].Contains(key),"Pet preference reset has incorrect category ownership: "+key);
        });
        test("Island pet reset restores every Island pet preference while Start reset preserves them",()=>
        {
            string root=Path.Combine(Path.GetTempPath(),"MayBi-pet-reset-fixture-"+Guid.NewGuid().ToString("N"));
            var keys=new[]{"PetLiveReactions","PetRareReactions","PetReactionChance","PetReactionCooldownSeconds","PowerTimerAppearance"};
            var settings=new Settings{PetLiveReactions=false,PetRareReactions=false,PetReactionChance=87,PetReactionCooldownSeconds=231,PowerTimerAppearance="Quiet",StartMenuCorner="TopLeft"};
            var expected=System.Text.Json.JsonSerializer.SerializeToElement(settings);
            try
            {
                var store=new Store(root);var defaults=FactoryDefaults.Create();
                PreferenceReset.Reset(store,settings,"StartMenu");
                var afterStart=System.Text.Json.JsonSerializer.SerializeToElement(settings);
                foreach(string key in keys)Assert(afterStart.GetProperty(key).GetRawText()==expected.GetProperty(key).GetRawText(),"Start reset changed pet preference: "+key);
                Assert(settings.StartMenuCorner==defaults.StartMenuCorner,"Start reset did not reset its own placement.");
                settings.StartMenuCorner="TopLeft";
                PreferenceReset.Reset(store,settings,"IslandPet");
                var actual=System.Text.Json.JsonSerializer.SerializeToElement(settings);var saved=System.Text.Json.JsonSerializer.SerializeToElement(store.Load<Settings>("settings"));var target=System.Text.Json.JsonSerializer.SerializeToElement(defaults);
                foreach(string key in keys)Assert(actual.GetProperty(key).GetRawText()==target.GetProperty(key).GetRawText()&&saved.GetProperty(key).GetRawText()==target.GetProperty(key).GetRawText(),"Island pet reset did not restore and persist pet preference: "+key);
                Assert(settings.StartMenuCorner=="TopLeft","Island pet reset changed Start placement.");
            }
            finally{if(Directory.Exists(root)){foreach(string file in Directory.GetFiles(root))File.Delete(file);Directory.Delete(root);}}
        });
        test("Timer appearance stays with session and all reveal shapes fit the host",()=>
        {
            foreach(var mode in Enum.GetValues<TimerAppearance>())
            {
                var choice=new PowerReactionSession(_=>0);choice.Begin(TimeSpan.FromMinutes(5),DateTimeOffset.UtcNow,mode.ToString(),0);Assert(choice.Appearance==mode&&choice.SceneAt==null,"Explicit style or zero rare chance ignored.");
                foreach(double p in new[]{0d,.25,.5,.75,1})Assert(new System.Windows.Rect(0,0,96,38).Contains(PowerCountdownAnimation.Shape(p,mode).Bounds),"Reveal leaves its host.");
            }
        });
        test("Countdown expressions never replace important assistant status visuals",()=>
        {
            byte[] Render(AssistantOrb orb){orb.Measure(new System.Windows.Size(64,64));orb.Arrange(new System.Windows.Rect(0,0,64,64));var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(64,64,96,96,System.Windows.Media.PixelFormats.Pbgra32);bitmap.Render(orb);var pixels=new byte[64*64*4];bitmap.CopyPixels(pixels,64*4,0);return pixels;}
            foreach(var state in new[]{AssistantState.Listening,AssistantState.Thinking,AssistantState.Speaking,AssistantState.Error,AssistantState.Approval})
            foreach(var pack in Enum.GetValues<PowerReactionPack>())
            {
                var expected=new AssistantOrb{Width=64,Height=64,ReduceMotion=true,Character="Orb",State=state};var actual=new AssistantOrb{Width=64,Height=64,ReduceMotion=true,Character="Orb"};actual.CountdownSession(1,pack);actual.ReactToCountdown(PowerCountdownMood.Burst,5);actual.State=state;
                Assert(Render(expected).SequenceEqual(Render(actual)),"Countdown obscured assistant status: "+state+"/"+pack);
            }
            foreach(var pack in Enum.GetValues<PowerReactionPack>())
            {
                var expected=new AssistantOrb{Width=64,Height=64,ReduceMotion=true,Character="Orb"};var actual=new AssistantOrb{Width=64,Height=64,ReduceMotion=true,Character="Orb"};actual.CountdownSession(1,pack);actual.ReactToCountdown(PowerCountdownMood.Burst,5);actual.ResetCountdownSession();
                Assert(Render(expected).SequenceEqual(Render(actual)),"Reset left a countdown eye expression behind: "+pack);
            }
        });
        test("Reaction packs are chosen once per accepted timer session",()=>
        {
            int draws=0;using var timer=new StartPowerTimer(_=>{},_=>{},max=>{draws++;return max==4?2:0;});var now=DateTimeOffset.UtcNow;
            timer.ScheduleDuration(StartPowerAction.Sleep,TimeSpan.FromMinutes(5),now,false);long id=timer.Reactions.Id;var due=timer.Due;
            Assert(draws==4&&timer.Reactions.Pack==PowerReactionPack.Spring,"Session choice missing.");
            timer.Tick(now.AddSeconds(12));timer.Tick(now.AddSeconds(29));Assert(draws==4&&timer.Reactions.Id==id&&timer.Due==due,"Tick redrew a pack or altered deadline.");
            Assert(!timer.Reactions.TakeScene(now.AddSeconds(19),due,true)&&!timer.Reactions.TakeScene(now.AddSeconds(21),due,false),"Scene ignored delay or interaction guard.");
            Assert(timer.Reactions.TakeScene(now.AddSeconds(22),due,true)&&!timer.Reactions.TakeScene(now.AddSeconds(23),due,true),"Scene repeated or never played.");
            timer.ScheduleDuration(StartPowerAction.Restart,TimeSpan.FromSeconds(5),now,false);Assert(timer.Reactions.Id==id+1&&timer.Reactions.SceneAt==null&&draws==7,"Replacement did not start one new session.");
            timer.Cancel();Assert(!timer.Reactions.TakeScene(now.AddMinutes(1),due,true),"Cancelled scene remained eligible.");
        });
        test("Reaction probability boundaries and last thirty seconds are deterministic",()=>
        {
            var now=DateTimeOffset.UtcNow;foreach(int roll in new[]{14,15}){var session=new PowerReactionSession(max=>max==100?roll:0);session.Begin(TimeSpan.FromSeconds(121),now);Assert((session.SceneAt!=null)==(roll<15),"Wrong 15 percent boundary.");Assert(!session.TakeScene(now.AddSeconds(91),now.AddSeconds(121),true),"Scene ran in last thirty seconds.");}
            foreach(int seconds in new[]{0,1,5,10,30,31,120}){var session=new PowerReactionSession(_=>0);session.Begin(TimeSpan.FromSeconds(seconds),now);Assert(session.SceneAt==null,"Short timer got a background scene.");}
        });
        test("Power capability fixtures never advertise unavailable actions",()=>
        {
            var none=new StartPowerCapabilities(false,false);Assert(none.Actions().SequenceEqual(new[]{StartPowerAction.Shutdown,StartPowerAction.Restart}),"Unsupported actions exposed.");
            var ready=new StartPowerCapabilities(true,true,true,false);Assert(ready.Actions().Contains(StartPowerAction.Hibernate)&&ready.Actions().Contains(StartPowerAction.UpdateShutdown)&&!ready.Actions().Contains(StartPowerAction.UpdateRestart),"Conditional update availability lost.");
        });
        test("Power update readiness toggles both update actions without changing sleep capabilities",()=>
        {
            var original=new StartPowerCapabilities(true,false);var ready=original.WithUpdates(true);
            Assert(ready.Sleep&&!ready.Hibernate&&ready.Actions().Contains(StartPowerAction.UpdateShutdown)&&ready.Actions().Contains(StartPowerAction.UpdateRestart),"Update actions not exposed together.");
            Assert(ready.WithUpdates(false)==original,"Clearing Windows Update readiness changed hardware capabilities.");
        });
        test("Power deadline handles immediate, delayed and failed execution without repetition",()=>
        {
            int calls=0,errors=0;var now=DateTimeOffset.UtcNow;using var timer=new StartPowerTimer(_=>{calls++;throw new InvalidOperationException();},_=>errors++,_=>0);
            foreach(int seconds in new[]{0,1,5,10,30,31,59,60,3599,3600,86400}){timer.ScheduleDuration(StartPowerAction.Shutdown,TimeSpan.FromSeconds(seconds),now,false);timer.Tick(now.AddSeconds(seconds).AddMinutes(5));timer.Tick(now.AddDays(3));}
            Assert(calls==11&&errors==11&&timer.Due==null,"Immediate/late/error action repeated or vanished.");
        });
        test("Power duration accepts seconds minutes hours with a one-day limit",()=>
        {
            Assert(StartPowerDuration.TryParse("5",StartPowerUnit.Seconds,out var seconds)&&seconds==TimeSpan.FromSeconds(5),"Seconds were interpreted as minutes.");
            Assert(StartPowerDuration.TryParse("5",StartPowerUnit.Minutes,out var minutes)&&minutes==TimeSpan.FromMinutes(5),"Minute conversion failed.");
            Assert(StartPowerDuration.TryParse("24",StartPowerUnit.Hours,out var hours)&&hours==TimeSpan.FromDays(1),"Hour conversion failed.");
            Assert(!StartPowerDuration.TryParse("25",StartPowerUnit.Hours,out _)&&!StartPowerDuration.TryParse("999999999",StartPowerUnit.Hours,out _)&&!StartPowerDuration.TryParse("-1",StartPowerUnit.Seconds,out _),"Invalid duration accepted.");
        });
        test("Power countdown placement handles sides and mixed DPI without overlap",()=>
        {
            foreach(double scale in new[]{1d,1.25,1.5,2})
            {
                var screen=new System.Windows.Rect(-1920,0,1920,1080);var island=new System.Windows.Rect(-1200,0,400*scale,42*scale);var right=PowerDropPlacement.Place(island,screen,scale);
                Assert(right is {Left:false}&&right.Value.Bounds.Left>=island.Right+PowerDropPlacement.Gap*scale-.01&&screen.Contains(right.Value.Bounds),"Right countdown overlaps or leaves the monitor.");
                var edge=new System.Windows.Rect(-400*scale,0,400*scale,42*scale);var left=PowerDropPlacement.Place(edge,screen,scale);Assert(left is {Left:true}&&left.Value.Bounds.Right<=edge.Left-PowerDropPlacement.Gap*scale+.01,"Edge countdown does not fall back safely.");
            }
            Assert(PowerDropPlacement.Remaining(86400)=="24:00:00"&&PowerDropPlacement.Remaining(4.1)=="00:05","Countdown formatting wrapped or rounded early.");
        });
        test("MayFinder reserves a stable timer slot and keeps edge capsules inside their monitor",()=>
        {
            var trafficSize=new System.Windows.Size(126,38);var toolsSize=new System.Windows.Size(184,38);
            foreach(double dpi in new[]{1d,1.25,1.5,2})
            {
                var work=new System.Windows.Rect(-1920/dpi,0,1920/dpi,1040/dpi);
                foreach(double x in new[]{work.Left,work.Left+(work.Width-400)/2,work.Right-400})
                foreach(double y in new[]{work.Top,work.Bottom-42})
                {
                    var island=new System.Windows.Rect(x,y,400,42);var actual=MayFinderCapsulePlacement.Place(island,work,trafficSize,toolsSize);
                    var traffic=new System.Windows.Rect(actual.Traffic,trafficSize);var tools=new System.Windows.Rect(actual.Tools,toolsSize);
                    Assert(work.Contains(traffic)&&work.Contains(tools),"An edge capsule leaves its monitor.");
                    var drop=PowerDropPlacement.Place(island,work,1);
                    Assert(!island.IntersectsWith(traffic)&&!island.IntersectsWith(tools)&&!traffic.IntersectsWith(tools),"A fitted capsule overlaps the island or its sibling.");
                    Assert(drop is {} timer&&!timer.Bounds.IntersectsWith(traffic)&&!timer.Bounds.IntersectsWith(tools),"Timer slot is occupied at the monitor edge.");
                    Assert(traffic.Top==work.Top&&tools.Top==work.Top,"A capsule detached from the monitor top.");
                    if(island.Left-PowerDropPlacement.MayFinderOffset-trafficSize.Width>=work.Left&&island.Right+PowerDropPlacement.MayFinderOffset+toolsSize.Width<=work.Right)
                        Assert(Math.Abs(tools.Left-island.Right-PowerDropPlacement.MayFinderOffset)<.01&&Math.Abs(island.Left-traffic.Right-PowerDropPlacement.MayFinderOffset)<.01,"Capsules lost their symmetric fixed countdown slots.");
                }
            }
        });
        test("Power menu tail is one connected outline above and below its source",()=>
        {
            var box=new System.Windows.Rect(10,40,300,200);
            foreach(bool above in new[]{true,false})foreach(double x in new[]{28d,160,292})
            {
                var anchor=new System.Windows.Point(x,above?250:30);var shape=StartPowerFlyoutContour.Create(box,anchor,above);
                Assert(shape.GetOutlinedPathGeometry().Figures.Count==1,"Power menu tail detached into a second outline.");
                Assert(Math.Abs((above?shape.Bounds.Bottom:shape.Bounds.Top)-anchor.Y)<.01,"Tail lost its real source anchor.");
                double center=Math.Clamp(anchor.X,box.Left+40,box.Right-40),edge=above?box.Bottom:box.Top;
                Assert(shape.FillContains(new System.Windows.Point(center,edge-.5))&&shape.FillContains(new System.Windows.Point(center,edge+.5)),"Tail has an unfilled seam where it joins the body.");
                Assert(shape.FillContains(new System.Windows.Point(160,140)),"Tail correction damaged menu content space.");
            }
        });
        test("Power countdown urgency preserves the final seconds",()=>
        {
            Assert(PowerCountdownState.Mood(31)==PowerCountdownMood.Calm&&PowerCountdownState.Mood(30)==PowerCountdownMood.Worried&&PowerCountdownState.Mood(10)==PowerCountdownMood.Panic&&PowerCountdownState.Mood(5)==PowerCountdownMood.Burst,"Countdown stages changed at wrong deadlines.");
            Assert(PowerDropPlacement.Remaining(0)=="00:00","Final countdown disappeared early.");
        });
        test("Shell icons preserve transparent corners and actual white details",()=>
        {
            var icon=StartVisualDiagnostics.SyntheticIcon();var pixels=new byte[32*32*4];icon.CopyPixels(pixels,32*4,0);
            Assert(icon.IsFrozen&&pixels[3]==0,"Transparent icon corner was flattened.");int white=(10*32+16)*4;Assert(pixels[white]==255&&pixels[white+1]==255&&pixels[white+2]==255&&pixels[white+3]==255,"A legitimate white detail was erased.");
        });
        test("Power timer cancels, replaces and executes a due action once",()=>
        {
            var calls=new System.Collections.Generic.List<StartPowerAction>();var now=DateTimeOffset.UtcNow;
            using var timer=new StartPowerTimer(calls.Add,ex=>throw new Exception("Unexpected power test failure",ex));
            timer.Schedule(StartPowerAction.Shutdown,5,now);timer.Tick(now.AddMinutes(4));Assert(calls.Count==0,"Action ran before its deadline.");
            timer.Cancel();timer.Tick(now.AddMinutes(6));Assert(calls.Count==0,"Cancelled action ran.");
            timer.Schedule(StartPowerAction.Shutdown,5,now);timer.Schedule(StartPowerAction.Sleep,10,now);timer.Tick(now.AddMinutes(6));Assert(calls.Count==0,"Replaced timer ran.");timer.Tick(now.AddMinutes(11));timer.Tick(now.AddMinutes(12));Assert(calls.SequenceEqual(new[]{StartPowerAction.Sleep})&&timer.Due==null,"Due action was lost or repeated.");
            bool rejected=false;try{timer.Schedule(StartPowerAction.Restart,-1,now);}catch(ArgumentOutOfRangeException){rejected=true;}Assert(rejected,"Negative timer accepted.");
        });
        test("Power update actions request installation without forced application closure",()=>
        {
            Assert(StartPower.Flags(StartPowerAction.UpdateShutdown)==(8|64)&&StartPower.Flags(StartPowerAction.UpdateRestart)==(4|64),"Update action lost the Windows install-updates flag.");
            foreach(var action in Enum.GetValues<StartPowerAction>())Assert((StartPower.Flags(action)&3)==0,"Power command forcibly closes apps.");
        });
        test("Start keys route bare Win and Ctrl Win for both sides",()=>
        {
            foreach(int win in new[]{0x5B,0x5C})
            {
                var p=new StartKeyPolicy();Assert(p.Process(win,true,false,false,false)==StartKeyAction.Pass,"Win down blocked chords.");
                Assert(p.Process(win,false,false,false,false)==StartKeyAction.MayBi,"Bare release did not route to MayBi.");
                p=new();p.Process(win,true,true,false,false);Assert(p.Process(win,false,true,false,false)==StartKeyAction.Windows,"Ctrl Win did not route to Windows.");
                p=new();p.Process(win,true,false,false,false);p.Process(0xA3,true,true,false,false);p.Process(0xA3,false,true,false,false);
                Assert(p.Process(win,false,false,false,false)==StartKeyAction.Windows,"Released Control lost the native Start gesture.");
            }
        });
        test("Start keys preserve Win chords, repeats and orphan releases",()=>
        {
            foreach(int key in new[]{0x45,0x4C,0x52,0x44,0x09,0x10,0x12,0x53})
            {
                var p=new StartKeyPolicy();p.Process(0x5B,true,false,false,false);p.Process(key,true,false,false,false);p.Process(key,false,false,false,false);
                Assert(p.Process(0x5B,false,false,false,false)==StartKeyAction.Pass,"A Windows shortcut was replaced: "+key);
            }
            var repeat=new StartKeyPolicy();repeat.Process(0x5B,true,false,false,false);repeat.Process(0x5B,true,false,false,false);
            Assert(repeat.Process(0x5B,false,false,false,false)==StartKeyAction.MayBi && repeat.Process(0x5B,false,false,false,false)==StartKeyAction.Pass,"Repeats triggered twice.");
            var modifier=new StartKeyPolicy();modifier.Process(0x5B,true,false,false,true);Assert(modifier.Process(0x5B,false,false,false,false)==StartKeyAction.Pass,"Pre-held Shift was ignored.");
        });
        test("Normal keyboard events never query Windows modifiers or dispatch a launcher action",()=>
        {
            var p=new StartKeyPolicy();int reads=0;bool Modifier(int _) {reads++;return false;}
            foreach(int key in new[]{0x11,0xA2,0xA3,0x09,0x10,0x12,0x1B,0x57,0x41,0x20,0x01,0x25,0x26,0x27,0x28})
                for(int i=0;i<1000;i++)Assert(p.Process(key,true,Modifier)==StartKeyAction.Pass&&p.Process(key,false,Modifier)==StartKeyAction.Pass,"Ordinary input was replaced.");
            Assert(reads==0&&!p.Tracking,"Normal keyboard activity queried modifiers or retained a gesture.");
            p.Process(0x5B,true,Modifier);
            int before=reads;
            p.Process(0x09,true,Modifier);p.Process(0x09,false,Modifier);
            Assert(reads==before&&p.Process(0x5B,false,Modifier)==StartKeyAction.Pass,"Win+Tab was not preserved.");
            p.Process(0x5B,true,Modifier);p.Reset();
            Assert(!p.Tracking&&p.Process(0x5B,false,Modifier)==StartKeyAction.Pass,"A resumed hook reused a Win press from before suspension.");
            p.Process(0x5B,true,Modifier);Assert(p.Process(0x5B,false,Modifier)==StartKeyAction.MayBi,"Resuming lost the normal Win action.");
        });
        test("The first Win press after the lock screen opens MayBi Start",()=>
        {
            var p=new StartKeyPolicy();bool Free(int _)=>false;
            // Win + L: the lock screen takes the release of Win.
            p.Process(0x5B,true,Free);p.Process(0x4C,true,Free);
            p.Process(0x5B,true,Free);
            Assert(p.Process(0x5B,false,Free)==StartKeyAction.MayBi,"A Win press remembered from before the lock screen swallowed the next one.");
            // A held Win repeats and stays one press.
            p.Process(0x5B,true,Free);p.Process(0x09,true,Free);p.Process(0x5B,true,key=>key==0x5B);
            Assert(p.Process(0x5B,false,Free)==StartKeyAction.Pass,"A repeat of a held Win forgot the shortcut.");
        });
        test("Win key replacement is suspended for windowed games and all managed fullscreen states",()=>
        {
            var game=new VisibilitySnapshot(1,1,new(42),new(42),new(42),System.Windows.Rect.Empty,System.Windows.Rect.Empty,"main",false,true,true);
            Assert(StartKeyPolicy.SuspendFor(game),"Windowed game did not suspend keyboard replacement.");
            Assert(StartKeyPolicy.SuspendFor(game with{FullscreenManaged=true,FullscreenRevealed=true}),"Revealing the island during a game reinstalled keyboard replacement.");
            Assert(StartKeyPolicy.SuspendFor(game with{Game=false,FullscreenManaged=true}),"Fullscreen app did not suspend keyboard replacement.");
            Assert(!StartKeyPolicy.SuspendFor(game with{Game=false,FullscreenManaged=false}),"Normal desktop application remained suspended.");
            Assert(!StartKeyPolicy.SuspendFor(game with{Eligible=false}),"An exited game kept the hook suspended.");
        });
        test("Start keeps differently sourced app variants and removes exact duplicate identities",()=>
        {
            var one=new InstalledApp("Browser","C:/b.lnk"){FileVersion="59.1",ExecutablePath="C:/normal/browser.exe"};
            var two=new InstalledApp("Browser","C:/c.lnk");
            var matches=StartAppSearch.Match(new[]{new InstalledApp("My Browser","C:/a.lnk"),one,one,two,new InstalledApp("Editor","C:/d.lnk")},"browser");
            Assert(matches.Length==3&&matches[0]==one&&matches[1]==two,"App search ranking/deduplication failed.");
            Assert(StartAppSearch.VariantDetail(one).Contains("59.1")&&StartAppSearch.VariantDetail(one).Contains("C:/normal/browser.exe")
                &&StartAppSearch.VariantDetail(two)=="C:/c.lnk","Available version/source or unresolved shortcut was lost.");
            InstalledApp Same(string shortcut,string arguments)=>new("Browser",shortcut){ExecutablePath="C:/normal/browser.exe",Arguments=arguments};
            Assert(StartAppSearch.Match(new[]{Same("C:/menu.lnk",""),Same("C:/desktop.lnk",""),Same("C:/private.lnk","--private")},"browser").Select(a=>a.Target).SequenceEqual(["C:/menu.lnk","C:/private.lnk"]),"Two shortcuts of one program stand twice, or one with its own arguments is lost.");
            Assert(StartAppSearch.Match(new[]{Same("C:/menu.lnk","--source-shortcut-location=start-menu"),Same("C:/desktop.lnk","--source-shortcut-location=desktop"),Same("C:/profile.lnk","--profile=2 --source-shortcut-location=desktop")},"browser").Select(a=>a.Target).SequenceEqual(["C:/menu.lnk","C:/profile.lnk"]),"The place a shortcut names makes a second program, or a profile is lost.");
            var preference=new Settings{StartPreferredAppVariants=new(){{"Browser",two.Identity}}};preference.NormalizeStartMenu();
            Assert(StartAppSearch.Match(matches,new StartSearchQuery("browser"),preference.StartPreferredAppVariants)[0]==two,"Preferred app did not lead its own group.");
        });
        test("Start finds a program by the beginning of a word, its letters, its file, the other layout and its use",()=>
        {
            InstalledApp[] apps=[new("Barcode tool","C:/barcode.lnk"),new("Visual Studio Code","C:/vsc.lnk"),new("Chrome","C:/chrome.lnk"),new("Телеграм","C:/telegram.lnk"),new("Paint","C:/mspaint.lnk"),new("Painter","C:/painter.lnk"),new("Paintball","C:/ball.lnk")];
            string First(string text,Settings? settings=null)=>StartAppSearch.Match(apps,new StartSearchQuery(text),settings:settings).FirstOrDefault()?.Name??"";
            Assert(First("code")=="Visual Studio Code"&&First("vsc")=="Visual Studio Code"&&First("mspaint")=="Paint","A program was not found the way the library finds it.");
            Assert(First("сркщь")=="Chrome"&&First("ntktu")=="Телеграм"&&First("nothing like it")=="","The other keyboard layout was not understood.");
            var settings=new Settings();MayDockLibraryExtras.RecordLaunch(settings,apps[5].ToShortcut(),1);
            Assert(First("pain",settings)=="Painter"&&First("pain")=="Paint"&&First("paint",settings)=="Paint","The use of a program did not decide between equal matches only.");
        });
        test("Start knows the programs of Windows by their files, whatever Windows calls them",()=>
        {
            InstalledApp[] apps=[new("Git CMD","C:/git.lnk"),new("Registry Editor","C:/Registry Editor.lnk"),new("Calculator","shell:calc","Calc_1!App"),new("Regular notes","C:/regular.lnk")];
            InstalledApp[] Find(string text)=>StartAppSearch.Match(apps,new StartSearchQuery(text),where:file=>file is "cmd.exe" or "services.msc" or "main.cpl"?"C:/Windows/"+file:null);
            Assert(Find("cmd")[0].Target=="C:/Windows/cmd.exe"&&Find("cmd")[1]==apps[0]&&Find("сьв")[0].Target=="C:/Windows/cmd.exe","«cmd» does not open the command line of Windows first.");
            Assert(Find("regedit").SequenceEqual([apps[1]])&&Find("regedit.exe").SequenceEqual([apps[1]])&&Find("calc").SequenceEqual([apps[2]]),"A program of Windows stands twice or not under its own name.");
            Assert(Find("reg")[0]==apps[1]&&Find("reg")[1]==apps[3]&&Find("rege").SequenceEqual([apps[1]]),"The name does not come before the file, or the beginning of a file is not enough.");
            Assert(Find("services.msc")[0].Target=="C:/Windows/services.msc"&&Find("main.cpl").Length==1&&Find("main").Length==0&&Find("winver").Length==0,"A page is offered that was not written out, or a program that is not there.");
            Assert(StartAppSearch.Match(apps,"regedit").Length==0,"Without Windows its programs are offered.");
        });
        test("A path written into Start is opened, not searched for",()=>
        {
            string root=Path.Combine(Path.GetTempPath(),"MayBi path "+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(Path.Combine(root,"Films"));File.WriteAllText(Path.Combine(root,"film list.txt"),"");
            try
            {
                string[] At(string text)=>StartFileSearch.Find(root,text,default).GetAwaiter().GetResult().Paths;
                Assert(At(root)[0]==root&&At('"'+root+'"')[0]==root&&At(root+"\\").Length==3,"The folder is not first, or what is in it is missing.");
                Assert(At(root+"\\fil").SequenceEqual([Path.Combine(root,"Films"),Path.Combine(root,"film list.txt")])&&At(root+"\\none").Length==0,"The path does not go on while it is typed.");
                Assert(StartFileSearch.Place("%windir%")==Environment.GetFolderPath(Environment.SpecialFolder.Windows)&&StartFileSearch.Place("c:")==@"c:\"&&StartFileSearch.Place("report: 50%")==null&&StartFileSearch.Place("a/b")==null&&StartFileSearch.Place("%nothing%")==null,"A question is taken for a place, or a place for a question.");
            }
            finally{Directory.Delete(root,true);}
        });
        test("Start search supports mixed whitespace and prioritizes title matches",()=>
        {
            Assert(StartUniversalSearch.Match("Notes for Work"," work\tNOTES  "),"Multi-word query did not match all title tokens.");
            Assert(!StartUniversalSearch.Match("Notes for Work","notes timer"),"A missing search word was accepted.");
            Assert(StartUniversalSearch.TitleRank("Timer","timer")>StartUniversalSearch.TitleRank("Timer settings","timer") && StartUniversalSearch.TitleRank("Timer settings","timer")>StartUniversalSearch.TitleRank("Focus timer","timer"),"Exact, prefix and partial matches are ranked incorrectly.");
        });
        test("Start calculation evaluates compound durations, percentages and decimal operators locally",()=>
        {
            Assert(StartCalculation.Evaluate("2 ч 15 мин + 40 мин")==new StartCalculationResult(10500,true),"Compound duration");
            Assert(StartCalculation.Evaluate("2 h - 1 h 5 min")==new StartCalculationResult(3300,true),"Subtracted compound");
            Assert(StartCalculation.Evaluate("15 процентов от 2800")==new StartCalculationResult(420,false),"Russian percent");
            Assert(StartCalculation.Evaluate("2,5 + 3 × 4")==new StartCalculationResult(14.5m,false),"Decimal and precedence");
            foreach(string invalid in new[]{"2 / 0","370 d","2 ч +","123","report 2026","12:30","2 h 4 nonsense"})
                Assert(StartCalculation.Evaluate(invalid)==null,"Invalid expression was consumed: "+invalid);
        });
        test("Start file path formats preserve apostrophes and encode URI fragments",()=>
        {
            const string path=@"C:\Project files\O'Brien #2.txt";
            Assert(StartFilePath.PowerShellLiteral(path)==@"'C:\Project files\O''Brien #2.txt'","PowerShell literal mismatch");
            string? url=StartFilePath.FileLink(path);
            Assert(url!=null&&url.StartsWith("file:///C:/Project%20files/",StringComparison.Ordinal)&&url.Contains("%23",StringComparison.Ordinal),
                "URI lost path spaces or fragment.");
            Assert(StartFilePath.FileLink(@"C:relative.txt")==null&&StartFilePath.FileLink(@"\\?\C:\file.txt")==null,"Unsafe device or relative path accepted.");
        });
        test("Start reused query and settings index retain the original culture-sensitive matches and ranking",()=>
        {
            bool OriginalMatch(string title,string query)=>query.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).All(word=>title.Contains(word,StringComparison.CurrentCultureIgnoreCase));
            int OriginalRank(string title,string query)=>title.Equals(query,StringComparison.CurrentCultureIgnoreCase)?3:title.StartsWith(query,StringComparison.CurrentCultureIgnoreCase)?2:OriginalMatch(title,query)?1:0;
            var originalCulture=System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                foreach(string culture in new[]{"en-US","ru-RU","tr-TR"})
                {
                    System.Globalization.CultureInfo.CurrentCulture=new(culture);
                    foreach(string query in new[]{""," \t ","Timer","timer settings","  NOTES\u00a0work ","таймер","İ","Theme","CPU"})
                    {
                        var matcher=new StartSearchQuery(query);
                        foreach(string title in new[]{"","Timer","Timer settings","Focus timer","Notes for Work","ТАЙМЕР","i","İ","I","ı"})
                            Assert(matcher.Match(title)==OriginalMatch(title,query)&&matcher.TitleRank(title)==OriginalRank(title,query),"Token reuse changed matching or rank for "+culture+" / "+query+" / "+title);
                        var expected=SettingsWindow.BuildSettingsSearchIndex().Where(item=>OriginalMatch(Localization.Text(item.Title)+" "+item.Title+" "+item.Keywords,query))
                            .OrderByDescending(item=>Math.Max(OriginalRank(item.Title,query),OriginalRank(Localization.Text(item.Title),query))).DistinctBy(item=>item.Title).Take(5).ToArray();
                        Assert(StartUniversalSearch.Settings(matcher).SequenceEqual(expected),"Cached raw index changed settings search results: "+culture+" / "+query);
                    }
                }
            }
            finally{System.Globalization.CultureInfo.CurrentCulture=originalCulture;}
        });
        test("Start search does not repeat visible MayBi tools in actions",()=>
        {
            Assert(StartUniversalSearch.Actions("таймер").Any(result=>result.Id=="timer"),"Timer alias was not searchable.");
            Assert(!StartUniversalSearch.Actions("таймер",new[]{"Timer"}).Any(result=>result.Id=="timer"),"Already-visible timer was repeated as an action.");
        });
        test("Start search aliases survive settings reload and only resolve to registered destinations",()=>
        {
            var settings=new Settings{StartCommandAliases=[new(" Мой склад ","tools-downloads"),new("мой склад","timer"),new("Удалить всё","cmd.exe"),new("Bad\ninput","timer")]};
            var restored=System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(settings))!;
            restored.NormalizeStartMenu();
            Assert(restored.StartCommandAliases.Count==1&&StartUniversalSearch.MatchAlias(restored.StartCommandAliases,"МОЙ СКЛАД")?.Id=="tools-downloads"
                &&StartUniversalSearch.MatchAlias(restored.StartCommandAliases,"мой")==null,"Invalid or duplicate phrases escaped normalization.");
            Assert(PreferenceReset.Categories["StartMenu"].Contains("StartCommandAliases"),"Alias is absent from Start reset.");
        });
        test("Working hours span midnight and local meeting time follows daylight-saving transitions",()=>
        {
            var from=new TimeOnly(22,0);var to=new TimeOnly(6,0);
            Assert(WorldWorkingHours.IsWorking(new TimeOnly(4,15),from,to)&&WorldWorkingHours.IsWorking(from,from,to)
                &&!WorldWorkingHours.IsWorking(to,from,to)&&!WorldWorkingHours.IsWorking(new TimeOnly(12,0),from,to),"Night shift boundary failed.");
            var newYork=TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
            Assert(!WorldWorkingHours.TryLocalInstant(new DateTime(2026,3,8,2,30,0),newYork,out _,out _),"Spring-forward gap was accepted.");
            Assert(WorldWorkingHours.TryLocalInstant(new DateTime(2026,11,1,1,30,0),newYork,out var overlap,out bool ambiguous)
                &&ambiguous&&overlap.Offset==TimeSpan.FromHours(-4),"Fall-back overlap should show the earlier instant.");
        });
        test("Daily plan keeps completed items until the selected boundary and requires an explicit carry",()=>
        {
            var plan=new DailyPlanDocument{Day=new(2026,11,29),ChangeHour=4};
            var a=new DailyPlanItem("a","Completed",true);var b=new DailyPlanItem("b","Pending",false);
            var c=new DailyPlanItem("c","Pending 2",false);
            Assert(plan.Add(a)&&plan.Add(b)&&!plan.Add(b)&&plan.Add(c)&&!plan.Add(new("d","Too much",false)),"Daily limit or identity failed.");
            Assert(!plan.Advance(new DateTime(2026,11,30,3,59,0))&&plan.Today.Count==3,"Items rolled over early.");
            Assert(plan.Advance(new DateTime(2026,11,30,4,0,0))&&plan.Today.Count==0&&plan.ToCarry.SequenceEqual(new[]{b,c}),"Items carried automatically or included completed work.");
            Assert(plan.Add(c)&&plan.Today.SequenceEqual(new[]{c})&&plan.ToCarry.SequenceEqual(new[]{b}),"Explicit carry did not move exactly one entry.");
        });
        test("Daily plan follows its tasks and never offers a finished or deleted one for the next day",()=>
        {
            string root=Path.Combine(Path.GetTempPath(),"MayBi-daily-plan-"+Guid.NewGuid().ToString("N"));
            try
            {
                var store=new Store(root);using var service=new ProductivityService(store,_=>{},false);
                Assert(service.AddTask("Finished elsewhere")&&service.AddTask("Renamed")&&service.AddTask("Deleted"),"The tasks were not added.");
                var tasks=service.Tasks.ToArray();
                var plan=new DailyPlanDocument{Day=new(2026,11,29)};
                foreach(var task in tasks)Assert(plan.Add(new(task.Id,task.Text,task.Done)),"A task was not planned.");
                int told=0;service.Changed+=()=>told++;
                // The island and the widgets tell everyone, so an open plan hears of it.
                service.SetTaskDone(tasks[0].Id,true);service.SetTaskDone(tasks[0].Id,true);Assert(told==1,"A finished task was not announced exactly once.");
                tasks[1].Text="New name";service.RemoveTask(tasks[2].Id);
                Assert(plan.Sync(service.Tasks)&&!plan.Sync(service.Tasks),"The plan did not settle after one update.");
                Assert(plan.Today.Select(item=>(item.Text,item.Done)).SequenceEqual([("Finished elsewhere",true),("New name",false),("Deleted",false)]),"Today's entries do not follow their tasks.");
                service.SetTaskDone(tasks[0].Id,false);Assert(plan.Sync(service.Tasks)&&!plan.Today[0].Done,"A task opened again stays finished in the plan.");
                // Saved, then finished elsewhere while the plan was closed, and read again on the next day.
                store.Save("daily-plan",plan);service.SetTaskDone(tasks[0].Id,true);
                var next=store.Load<DailyPlanDocument>("daily-plan");next.Normalize();
                Assert(next.Advance(new DateTime(2026,11,30,1,0,0),service.Tasks)&&next.Today.Count==0&&next.ToCarry.Select(item=>item.Text).SequenceEqual(["New name"]),"A finished or deleted task was offered for the next day.");
                service.SetTaskDone(tasks[1].Id,true);Assert(next.Sync(service.Tasks)&&next.ToCarry.Count==0,"An offer stays after its task was finished.");
                // A task list that cannot be read says nothing about the plan: only the day moves on.
                File.WriteAllText(Path.Combine(root,"productivity.json"),"{bad json");
                using var unread=new ProductivityService(new Store(root),_=>{},false);
                var kept=new DailyPlanDocument{Day=new(2026,11,29),Today=[new("a","Kept",false)],ToCarry=[new("b","Offered",false)]};
                Assert(!kept.Follow(unread,new DateTime(2026,11,29,12,0,0))&&kept.Today.Count==1&&kept.ToCarry.Count==1,"An unreadable task list changed the plan.");
                Assert(kept.Follow(unread,new DateTime(2026,11,30,12,0,0))&&kept.ToCarry.Single().Text=="Kept","An unreadable task list lost the unfinished entry.");
            }
            finally{if(Directory.Exists(root))Directory.Delete(root,true);}
        });
        test("MayBi CPU budget normalizes an actual process delta to the whole machine",()=>
        {
            var before=TimeSpan.FromSeconds(10);var after=TimeSpan.FromSeconds(12);
            Assert(MayBiResourceBudget.ProcessorPercent(before,after,5,4)==10,"CPU budget confused one core with the whole machine.");
            Assert(MayBiResourceBudget.ProcessorPercent(after,before,5,4)==0&&MayBiResourceBudget.ProcessorPercent(before,after,1,1)==100,"CPU budget accepted impossible percentages.");
        });
        test("Download ZIP previews and extracts a copy without overwrite or escaped paths",()=>
        {
            string root=Path.Combine(Path.GetTempPath(),"MayBi-download-zip-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
            void Make(string path,string name)
            {
                using var file=new FileStream(path,FileMode.CreateNew);
                using var zip=new System.IO.Compression.ZipArchive(file,System.IO.Compression.ZipArchiveMode.Create);
                using var entry=new StreamWriter(zip.CreateEntry(name).Open());entry.Write("MayBi test");
            }
            try
            {
                string source=Path.Combine(root,"sample.zip");Make(source,"inner/report.txt");
                var preview=DownloadArchive.Preview(source);string dest=DownloadArchive.ExtractCopy(source,root,preview);
                Assert(preview.Entries==1&&File.ReadAllText(Path.Combine(dest,"inner","report.txt"))=="MayBi test"&&File.Exists(source),"ZIP copy or source failed.");
                try{DownloadArchive.ExtractCopy(source,root,preview);throw new Exception("Existing folder was accepted.");}catch(IOException){}
                foreach(string rejected in new[]{"../outside.txt","safe/NUL.txt","safe/stream:alt.txt","/absolute.txt"})
                {
                    string unsafePath=Path.Combine(root,Guid.NewGuid()+".zip");Make(unsafePath,rejected);
                    try{DownloadArchive.Preview(unsafePath);throw new Exception("Unsafe entry accepted: "+rejected);}catch(InvalidDataException){}
                }
            }
            finally{Directory.Delete(root,true);}
        });
        test("Files extracted from a downloaded ZIP keep its internet mark",()=>
        {
            string root=Path.Combine(Path.GetTempPath(),"MayBi-zip-mark-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
            try
            {
                string source=Path.Combine(root,"downloaded.zip"),mark="[ZoneTransfer]\r\nZoneId=3\r\n";
                using(var file=new FileStream(source,FileMode.CreateNew))
                using(var zip=new System.IO.Compression.ZipArchive(file,System.IO.Compression.ZipArchiveMode.Create))
                    foreach(string name in new[]{"setup.exe","docs/readme.txt"}){using var entry=new StreamWriter(zip.CreateEntry(name).Open());entry.Write("MayBi test");}
                File.WriteAllText(source+":Zone.Identifier",mark);
                string dest=DownloadArchive.ExtractCopy(source,root,DownloadArchive.Preview(source));
                Assert(File.ReadAllText(Path.Combine(dest,"setup.exe")+":Zone.Identifier")==mark&&File.ReadAllText(Path.Combine(dest,"docs","readme.txt")+":Zone.Identifier")==mark,"Extracted files lost the internet mark.");
                // A FAT32 or exFAT flash drive refuses every such stream; the files must still come out.
                string flash=Path.Combine(root,"flash");Directory.CreateDirectory(flash);int refused=0;
                dest=DownloadArchive.ExtractCopy(source,flash,DownloadArchive.Preview(source),(_,_)=>{refused++;throw new IOException("No streams on this disk.");});
                Assert(refused==1&&File.ReadAllText(Path.Combine(dest,"docs","readme.txt"))=="MayBi test"&&Directory.GetFiles(dest,"*",SearchOption.AllDirectories).Length==2,"A disk without streams broke extraction.");
            }
            finally{Directory.Delete(root,true);}
        });
        test("Start web search keeps the query in one encoded browser argument",()=>
        {
            string root=Path.Combine(Path.GetTempPath(),"MayBi-browser-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);string exe=Path.Combine(root,"browser.exe");File.WriteAllText(exe,"");
            try
            {
                var s=new Settings{StartSearchBrowser=exe,StartBrowsers=new(){new(){Name="Test",Path=exe}}};
                var info=StartWebSearch.StartInfo(s,"слово & a=1 \" --profile bad");Assert(!info.UseShellExecute && info.ArgumentList.Count==1 && info.ArgumentList[0].Contains("%26"),"Search text escaped the URL argument.");
                s.StartSearchBrowser="";Assert(StartWebSearch.StartInfo(s,"test").UseShellExecute,"System browser fallback missing.");
            }finally{File.Delete(exe);Directory.Delete(root);}
        });
        test("Start Everything query cannot inject helper command options",()=>
        {
            var info=EverythingSearch.QueryInfo("es.exe","-exit -save-settings","results.txt");
            Assert(!info.UseShellExecute && info.CreateNoWindow && info.ArgumentList[^2]=="-search*" && info.ArgumentList[^1]=="-exit -save-settings","Query was parsed as helper control arguments.");
        });
    }
}
