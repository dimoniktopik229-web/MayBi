using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

internal static class VisibilitySyncTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool condition,string message){if(!condition)throw new Exception(message);}
        test("Visibility foreground capture validates each distinct candidate only once",()=>
        {
            IntPtr previous=new(1),current=new(2),shell=new(3);
            var calls=new List<IntPtr>();
            bool IsExternal(IntPtr window){calls.Add(window);return window==current||window==previous;}
            var external=VisibilityForegroundSelection.Resolve(current,false,previous,IsExternal);
            Assert(external.External==current&&external.Retained==current&&external.Rule==current&&calls.SequenceEqual(new[]{current}),"Valid foreground was inspected repeatedly or did not replace retained app");
            calls.Clear();
            var transient=VisibilityForegroundSelection.Resolve(shell,true,current,IsExternal);
            Assert(transient.External==IntPtr.Zero&&transient.Retained==current&&transient.Rule==current&&calls.SequenceEqual(new[]{current}),"Shell foreground did not use one fresh retained-app validation");
            calls.Clear();
            var desktop=VisibilityForegroundSelection.Resolve(shell,false,current,IsExternal);
            Assert(desktop.External==IntPtr.Zero&&desktop.Retained==current&&desktop.Rule==IntPtr.Zero&&calls.SequenceEqual(new[]{shell,current}),"Desktop foreground unexpectedly retained active coverage");
            calls.Clear();
            var invalid=VisibilityForegroundSelection.Resolve(shell,false,shell,IsExternal);
            Assert(invalid==default&&calls.SequenceEqual(new[]{shell}),"A disappeared current/retained HWND was validated twice or remained active");
            calls.Clear();
            var stale=VisibilityForegroundSelection.Resolve(IntPtr.Zero,true,shell,IsExternal);
            Assert(stale==default&&calls.SequenceEqual(new[]{shell}),"A stale retained HWND survived a transient foreground");
            calls.Clear();
            Assert(VisibilityForegroundSelection.Resolve(IntPtr.Zero,true,IntPtr.Zero,IsExternal)==default&&calls.Count==0,"Missing foreground triggered unnecessary native inspection");
        });
        test("Visibility sync coalesces quick foreground location and hover changes into one shared current snapshot",()=>
        {
            var queued=new Queue<Action>();int captures=0;long stamp=10;var seen=new List<VisibilitySnapshot>();
            var pump=new VisibilityDecisionPump(()=>{captures++;return new(captures,stamp,new(1),new(1),new(1),new(0,0,800,600),new(0,0,800,600),"main",true,true);},queued.Enqueue);
            for(int owner=0;owner<4;owner++)pump.Changed+=snapshot=>{Assert(pump.IsDispatching,"Owner ran outside shared decision");seen.Add(snapshot);};
            pump.Request();stamp=20;pump.Request();stamp=30;pump.Request();Assert(queued.Count==1,"Duplicate decision turns were queued");queued.Dequeue()();
            Assert(captures==1&&seen.Count==4&&seen.All(snapshot=>ReferenceEquals(snapshot,seen[0])&&snapshot.Timestamp==30),"Owners observed different foreground moments");
            seen.Clear();stamp=40;pump.Request();queued.Dequeue()();Assert(captures==2&&seen.All(snapshot=>snapshot.Timestamp==40),"A quick reversal used stale snapshot data");
        });
        test("Visibility sync retains independent opt-ins and rejects other-monitor fullscreen coverage",()=>
        {
            var snapshot=new VisibilitySnapshot(1,100,new(1),new(1),new(1),new(-1920,0,1920,1040),new(-1920,0,1920,1080),"left",true,true);
            var display=new Rect(-1920,0,1920,1080);var work=new Rect(-1920,0,1920,1040);
            Assert(snapshot.Covers("left",display,work,true,false)&&snapshot.Covers("left",display,work,false,true)&&!snapshot.Covers("right",display,work,true,true)&&!snapshot.Covers("left",display,work,false,false),"Coverage changed independent rules");
            foreach(bool enabled in new[]{false,true})foreach(bool engaged in new[]{false,true})
                Assert(MayFinderHidePolicy.Hide(enabled,engaged,true,new(0,0,36,36),snapshot.Frame)==(enabled&&!engaged),"A shared snapshot overrode a local opt-in or hover");
            var restored=snapshot with{Sequence=2,Maximized=false,Frame=new(500,500,100,100),WindowBounds=new(500,500,100,100)};
            Assert(!restored.Covers("left",display,work,true,true),"Restore retained fullscreen decision");
        });
        test("Fullscreen mask has small DPI-scaled edge wake zones and preserves floating rest bounds",()=>
        {
            var display=new Rect(-1920,0,1920,1080);
            var top=FullscreenWakePolicy.Zone(new(-1200,0,300,44),display,1);
            var bottom=FullscreenWakePolicy.Zone(new(-1900,982,60,60),display,1.5);
            var floating=new Rect(-900,300,280,210);
            Assert(top==new Rect(-1200,0,300,3)&&bottom==new Rect(-1900,1075.5,60,4.5),"Edge discovery leaked a visible strip or used the work-area edge");
            Assert(FullscreenWakePolicy.Zone(floating,display,1)==floating,"A floating card's input wake area became monitor-sized");
            Assert(FullscreenWakePolicy.Zone(Rect.Empty,display,1).IsEmpty,"An absent surface intercepted fullscreen input");
            Assert(FullscreenWakePolicy.Zone(new(5,5,50,30),display,1).IsEmpty,"A surface on the next monitor produced a fake wake strip");
            Assert(FullscreenWakePolicy.Zone(new(-2000,0,80,30),display,1).IsEmpty,"A surface only touching a monitor boundary produced a wake strip");
            Assert(FullscreenWakePolicy.Zone(new(-1950,0,80,30),display,1)==new Rect(-1920,0,50,3),"The partially overlapping wake strip was not clipped to the monitor");
        });
        test("Fullscreen managed game allows deliberate reveal and retains windowed game suppression",()=>
        {
            var game=new VisibilitySnapshot(1,100,new(1),new(1),new(1),new(0,0,1920,1080),new(0,0,1920,1080),"main",false,true,true);
            var managed=game with{FullscreenManaged=true};var revealed=managed with{FullscreenRevealed=true};
            Assert(game.GameOn("main")&&!managed.GameOn("main")&&!managed.GameOn("other"),"Windowed game suppression was confused with fullscreen discovery");
            Assert(managed.Covers("main",new(0,0,1920,1080),new(0,0,1920,1040),true,true)&&!revealed.Covers("main",new(0,0,1920,1080),new(0,0,1920,1040),true,true),"A deliberate fullscreen reveal retained the local tuck decision");
            Assert(!(managed with{Monitor="other"}).Covers("main",new(0,0,1920,1080),new(0,0,1920,1040),true,true),"Fullscreen mask crossed monitors");
        });
        test("Hidden fullscreen surfaces pause costly background work even for an unknown game",()=>
        {
            var unknown=new VisibilitySnapshot(1,1,new(1),new(1),new(1),new(0,0,2560,1440),new(0,0,2560,1440),"main",false,true,FullscreenManaged:true);
            Assert(unknown.PauseBackgroundWork,"Unrecognised borderless fullscreen application kept background sampling active.");
            Assert(!(unknown with{FullscreenRevealed=true}).PauseBackgroundWork,"Deliberate fullscreen hover did not resume visible features.");
            Assert(!(unknown with{Eligible=false}).PauseBackgroundWork,"Returning to desktop kept sampling paused.");
            Assert((unknown with{Game=true,FullscreenManaged=false}).PauseBackgroundWork,"Recognised windowed game did not pause sampling.");
            Assert(!(unknown with{Game=false,FullscreenManaged=false}).PauseBackgroundWork,"Normal apps were affected.");
        });
        test("Fullscreen hover leave ignores retained inactive WPF focus while preserving active editing and native capture",()=>
        {
            Assert(!FullscreenWakePolicy.HoldsReveal(true,false,false,false,false),"Retained inactive keyboard focus pinned the fullscreen reveal");
            Assert(!FullscreenWakePolicy.HoldsReveal(true,true,false,false,false),"A stale active flag without native foreground pinned the fullscreen reveal");
            Assert(FullscreenWakePolicy.HoldsReveal(true,true,true,false,false),"Active overlay editing lost its reveal");
            Assert(FullscreenWakePolicy.HoldsReveal(false,false,false,true,true)&&!FullscreenWakePolicy.HoldsReveal(false,false,false,true,false),"Native capture and stale WPF capture were confused");
        });
        test("Visibility sync automatic curves share settings duration and reverse without endpoint flashes",()=>
        {
            var settings=new Settings{AnimationMs=360,ReduceMotion=false,EcoMode=false};var targets=new[]{new TranslateTransform(),new TranslateTransform(),new TranslateTransform(),new TranslateTransform()};
            try
            {
                Motion.Configure(settings);Assert(VisibilityTransition.Duration(settings)==360,"Animation speed preference was ignored");
                for(int i=0;i<targets.Length;i++)VisibilityTransition.Go(targets[i],TranslateTransform.YProperty,-(i+1)*40,settings);
                if(!Motion.Enabled){Assert(targets.Select((target,i)=>target.Y==-(i+1)*40).All(value=>value),"Reduced motion did not apply all decisions together");return;}
                foreach(var target in targets)VisibilityTransition.DiagnosticProgress(target,TranslateTransform.YProperty,.5);
                double phase=targets[0].Y/-40;
                Assert(phase>0&&phase<1&&targets.Select((target,i)=>Math.Abs(target.Y/(-(i+1)*40)-phase)<.001).All(value=>value),"Automatic surfaces used different progress curves");
                var changed=new List<double>();var first=targets[0];double midpoint=first.Y;first.Changed+=(_,_)=>changed.Add(first.Y);
                VisibilityTransition.Go(first,TranslateTransform.YProperty,0,settings);
                Assert(Math.Abs(first.Y-midpoint)<.001&&!changed.Any(value=>Math.Abs(value)<.001||Math.Abs(value+40)<.001),"Reversal flashed an endpoint before its new clock");
                VisibilityTransition.DiagnosticProgress(first,TranslateTransform.YProperty,.5);Assert(first.Y>midpoint&&first.Y<0,"Hover reversal did not move continuously toward reveal");
                settings.EcoMode=true;Motion.Configure(settings);foreach(var target in targets)VisibilityTransition.Go(target,TranslateTransform.YProperty,0,settings);
                Assert(targets.All(target=>target.Y==0),"Eco retained delayed automatic visibility");
            }
            finally{foreach(var target in targets)VisibilityTransition.Cancel(target,TranslateTransform.YProperty);Motion.Configure(new Settings());}
        });
        test("Visibility sync common animation clocks preserve configured 30 and 60 FPS limits",()=>
        {
            int originalLimit=Motion.FrameLimit;var target=new TranslateTransform();
            try
            {
                var settings=new Settings{AnimationMs=360,ReduceMotion=false,EcoMode=false};Motion.Configure(settings);
                foreach(int limit in new[]{30,60})
                {
                    Motion.FrameLimit=limit;
                    bool animated=VisibilityTransition.Go(target,TranslateTransform.YProperty,-limit,settings);
                    Assert(animated?VisibilityTransition.DiagnosticFrameRate(target,TranslateTransform.YProperty)==limit:!Motion.Enabled&&target.Y==-limit,"Common visibility clock ignored the configured frame limit");
                    VisibilityTransition.Cancel(target,TranslateTransform.YProperty);
                }
            }
            finally{VisibilityTransition.Cancel(target,TranslateTransform.YProperty);Motion.Configure(new Settings());Motion.FrameLimit=originalLimit;}
        });
        test("Cancelled tuck to the same destination resumes instead of leaving a partly hidden surface",()=>
        {
            var target=new TranslateTransform();var property=TranslateTransform.YProperty;
            var settings=new Settings{AnimationMs=360,ReduceMotion=false,EcoMode=false};
            try
            {
                Motion.Configure(settings);
                // A cached identical destination must distinguish an unfinished
                // cancelled transition from a live clock or an actual endpoint.
                Assert(!VisibilityTransition.CanKeepDestination(-12,-30,false,true),"A cancelled frame was treated as settled");
                Assert(VisibilityTransition.CanKeepDestination(-12,-30,true,true),"A live transition would be restarted every visibility pass");
                Assert(!VisibilityTransition.CanKeepDestination(-12,-30,true,false),"Reduced motion would leave the old clock running");
                Assert(VisibilityTransition.CanKeepDestination(-30,-30,false,false),"A settled reduced-motion frame was treated as pending");
                if(!Motion.Enabled)return;
                VisibilityTransition.Go(target,property,-30,settings);
                VisibilityTransition.DiagnosticProgress(target,property,.4);
                double intermediate=target.Y;
                VisibilityTransition.Cancel(target,property);
                Assert(intermediate<0&&intermediate>-30&&Math.Abs(intermediate-target.Y)<.001,"Cancellation failed to preserve the interrupted frame");
                Assert(!VisibilityTransition.CanKeepDestination(target.Y,-30,VisibilityTransition.IsActive(target,property),Motion.Enabled),"The identical destination would not be resumed after game suppression");
                VisibilityTransition.Go(target,property,-30,settings);
                Assert(VisibilityTransition.IsActive(target,property),"The cancelled transition did not restart");
                settings.ReduceMotion=true;Motion.Configure(settings);VisibilityTransition.Go(target,property,-30,settings);
                Assert(target.Y==-30&&!VisibilityTransition.IsActive(target,property),"Reduced motion did not settle the resumed frame immediately");
            }
            finally{VisibilityTransition.Cancel(target,property);Motion.Configure(new Settings());}
        });
    }
}
