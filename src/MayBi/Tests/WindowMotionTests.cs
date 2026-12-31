using System;
using System.Linq;
using System.Windows;
namespace MayBi;
internal static class WindowMotionTests
{
    internal static void Run(Action<string,Action> test)
    {
        void Assert(bool condition,string reason="Soft windows invariant failed"){if(!condition)throw new Exception(reason);}
        var work=new Rect(0,0,1920,1032);
        WindowMotionDrop Drop(Rect frame,Vector velocity,Vector travel,Rect[]? neighbours=null,double scale=1)=>new(frame,velocity,travel,work,neighbours,scale);
        WindowMotionTuning Tune(string style,double strength=1,double bounce=.5,bool edges=true)=>new(style,strength,bounce,edges);
        // Runs a motion at 60 frames a second and returns the largest distance from the drop and the frame count.
        (double Peak,int Frames,Vector First) Play(WindowMotionEngine engine)
        {
            double peak=0;int frames=0;Vector first=new();
            while(!engine.Done&&frames<1000)
            {
                engine.Step(1/60.0);frames++;
                if(frames==3)first=engine.Offset;
                peak=Math.Max(peak,engine.Offset.Length);
                Assert(engine.Offset.X>=engine.MinX-.001&&engine.Offset.X<=engine.MaxX+.001&&engine.Offset.Y>=engine.MinY-.001&&engine.Offset.Y<=engine.MaxY+.001,"stays on its display ("+engine.Style+")");
                Assert(double.IsFinite(engine.Offset.X)&&double.IsFinite(engine.Offset.Y),"finite ("+engine.Style+")");
            }
            return (peak,frames,first);
        }

        test("Soft windows are off by default and odd values are cleaned up",()=>
        {
            var fresh=new Settings();fresh.Normalize();
            Assert(!fresh.WindowMotionEnabled&&fresh.WindowMotionStyle=="Spring"&&fresh.WindowMotionStrength==100&&fresh.WindowMotionBounce==50&&fresh.WindowMotionEdgeBounce&&fresh.WindowMotionPauseGames&&fresh.WindowMotionPauseFullscreen&&!fresh.WindowMotionPauseBattery,"defaults");
            var odd=new Settings{WindowMotionStyle="Wobbly",WindowMotionStrength=999,WindowMotionBounce=-5};odd.Normalize();
            Assert(odd.WindowMotionStyle=="Spring"&&odd.WindowMotionStrength==200&&odd.WindowMotionBounce==0,"normalize");
            var low=new Settings{WindowMotionStrength=1};low.Normalize();Assert(low.WindowMotionStrength==25,"lowest strength");
            Assert(WindowMotionStyles.All.Select(style=>style.Id).SequenceEqual(new[]{"Spring","Jelly","Landing","Throw","Magnet"}),"five motions");
            Assert(WindowMotionStyles.Find("nope").Id=="Spring"&&WindowMotionTuning.From(new Settings{WindowMotionStyle="Magnet",WindowMotionStrength=150}).Strength==1.5,"tuning");
        });

        test("Soft window settings are saved, reset, undone and shared with the Effects page",()=>
        {
            var keys=typeof(Settings).GetProperties().Select(property=>property.Name).Where(name=>name.StartsWith("WindowMotion",StringComparison.Ordinal)).ToArray();
            Assert(keys.Length==8,"eight settings");
            Assert(keys.All(key=>PreferenceReset.Categories["Effects"].Contains(key)),"reset with Effects");
            Assert(keys.All(key=>CustomizationProfile.CustomizationKeys.Contains(key)),"setup export");
            foreach(var style in WindowMotionStyles.All)
            {
                Assert(Localization.Russian.TryGetValue(style.Title,out var title)&&title.Length>0,"Russian title "+style.Id);
                Assert(Localization.Russian.TryGetValue(style.Description,out var text)&&text.Length>0,"Russian description "+style.Id);
            }
            foreach(string caption in new[]{"Soft windows","Soft windows when you drag them","Motion strength","Springiness","Bounce off the screen edges","When to keep still"})
                Assert(Localization.Russian.ContainsKey(caption),"Russian caption "+caption);
            var reset=PreferenceReset.ResetCandidate(new Settings{WindowMotionEnabled=true,WindowMotionStyle="Throw"},"Effects");
            Assert(!reset.WindowMotionEnabled&&reset.WindowMotionStyle=="Spring","reset to defaults");
        });

        test("Spring sways past the drop in the drag direction and comes back to it",()=>
        {
            var frame=new Rect(600,300,800,500);
            var engine=WindowMotionEngine.Start(Tune("Spring"),Drop(frame,new Vector(1400,0),new Vector(300,0)))!;
            Assert(engine!=null,"starts");
            var (peak,frames,first)=Play(engine);
            Assert(first.X>0,"goes on to the right first");
            Assert(peak>6&&peak<=46.5,"a visible but small sway: "+peak.ToString("0.0"));
            Assert(engine.Done&&engine.Offset==new Vector()&&engine.Rest==new Vector(),"rests where it was let go");
            Assert(frames<=WindowMotionEngine.MaxSeconds*60+2,"finishes in time");
            var stronger=Play(WindowMotionEngine.Start(Tune("Spring",2),Drop(frame,new Vector(1400,0),new Vector(300,0)))!);
            Assert(stronger.Peak>peak,"strength moves it further");
            var bouncy=WindowMotionEngine.Start(Tune("Spring",1,1),Drop(frame,new Vector(1400,0),new Vector(300,0)))!;
            var calm=WindowMotionEngine.Start(Tune("Spring",1,0),Drop(frame,new Vector(1400,0),new Vector(300,0)))!;
            int Crossings(WindowMotionEngine motion){int count=0;double last=0;for(int i=0;i<200&&!motion.Done;i++){motion.Step(1/60.0);if(last>0&&motion.Offset.X<0||last<0&&motion.Offset.X>0)count++;if(motion.Offset.X!=0)last=motion.Offset.X;}return count;}
            Assert(Crossings(bouncy)>Crossings(calm),"springiness swings more");
        });

        test("Soft windows leave a still drop and a click on the title bar alone",()=>
        {
            var frame=new Rect(600,300,800,500);
            Assert(WindowMotionEngine.Start(Tune("Spring"),Drop(frame,new Vector(),new Vector(2,1)))==null,"spring");
            Assert(WindowMotionEngine.Start(Tune("Jelly"),Drop(frame,new Vector(),new Vector(2,1)))==null,"jelly");
            Assert(WindowMotionEngine.Start(Tune("Throw"),Drop(frame,new Vector(),new Vector(2,1)))==null,"throw");
            // A slow drag still gets a gentle sway in the direction it was dragged.
            var slow=WindowMotionEngine.Start(Tune("Spring"),Drop(frame,new Vector(),new Vector(0,-200)));
            Assert(slow!=null&&Play(slow).First.Y<0,"slow drag sways up");
            // A window that fills the free area can't move anywhere.
            Assert(WindowMotionEngine.Start(Tune("Landing"),Drop(work,new Vector(900,0),new Vector(200,0)))==null,"full window");
        });

        test("Jelly wobbles in two directions and Landing dips down then settles",()=>
        {
            var frame=new Rect(600,300,800,500);
            var jelly=WindowMotionEngine.Start(Tune("Jelly"),Drop(frame,new Vector(1600,0),new Vector(250,0)))!;
            bool sideways=false;
            while(!jelly.Done){jelly.Step(1/60.0);if(Math.Abs(jelly.Offset.Y)>.5)sideways=true;}
            Assert(sideways&&jelly.Offset==new Vector(),"jelly wobbles and rests");
            var landing=WindowMotionEngine.Start(Tune("Landing"),Drop(frame,new Vector(),new Vector(0,0)))!;
            Assert(landing!=null,"landing works for every drop");
            var (peak,_,first)=Play(landing);
            Assert(first.Y>0&&peak>=4&&peak<=20*1.6+1&&landing.Offset==new Vector(),"dips and comes back");
            // Flush with the taskbar it hops up instead.
            var low=new Rect(600,532,800,500);
            var hop=WindowMotionEngine.Start(Tune("Landing"),Drop(low,new Vector(),new Vector()))!;
            Assert(Play(hop).First.Y<0,"hops up at the bottom edge");
        });

        test("Throw glides on, slows down, bounces off an edge and stays on screen",()=>
        {
            var frame=new Rect(400,300,600,400);
            var engine=WindowMotionEngine.Start(Tune("Throw"),Drop(frame,new Vector(2400,0),new Vector(300,0)))!;
            Assert(engine!=null&&engine.Style=="Throw","throws");
            Play(engine);
            Assert(engine.Done&&engine.Offset.X>150&&engine.Offset==engine.Rest,"glides to a new spot");
            Assert(frame.Right+engine.Offset.X<=work.Right+.01,"stays on screen");
            // Thrown hard at the right edge: with bounce it comes back off the edge, without it stops there.
            var near=new Rect(1100,300,600,400);
            var bouncing=WindowMotionEngine.Start(Tune("Throw"),Drop(near,new Vector(4000,0),new Vector(300,0)))!;
            double furthest=0;while(!bouncing.Done){bouncing.Step(1/60.0);furthest=Math.Max(furthest,bouncing.Offset.X);}
            // The wall can be hit between two frames, so the furthest frame may sit just short of it.
            Assert(furthest>180&&furthest<=220.01&&bouncing.Offset.X<furthest-40,"bounces back from the edge: "+furthest.ToString("0.0")+" then "+bouncing.Offset.X.ToString("0.0"));
            var stopping=WindowMotionEngine.Start(Tune("Throw",1,.5,false),Drop(near,new Vector(4000,0),new Vector(300,0)))!;
            Play(stopping);
            Assert(Math.Abs(stopping.Offset.X-220)<.01,"stops at the edge");
            // A slow throw is just a soft sway back to the drop.
            var soft=WindowMotionEngine.Start(Tune("Throw"),Drop(frame,new Vector(500,0),new Vector(300,0)));
            Assert(soft==null||Play(soft).Peak<30&&soft.Offset==new Vector(),"slow throw");
            // Already partly off screen: it never goes further out.
            var off=new Rect(1700,300,600,400);
            var outward=WindowMotionEngine.Start(Tune("Throw"),Drop(off,new Vector(3000,0),new Vector(300,0)));
            Assert(outward==null||Play(outward).Peak>=0&&outward.Offset.X<=0,"not further off screen");
        });

        test("Windows keep still for games and for full-screen programs by separate switches",()=>
        {
            // Pause in games, pause in full screen, then what a windowed game, a film, a plain window and a full-screen game give.
            foreach(var (games,fullscreen,expected) in new[]
            {
                (true,true,new[]{"Game","Fullscreen","","Game"}),(true,false,new[]{"Game","","","Game"}),
                (false,true,new[]{"","Fullscreen","","Fullscreen"}),(false,false,new[]{"","","",""})
            })
            {
                var settings=new Settings{WindowMotionPauseGames=games,WindowMotionPauseFullscreen=fullscreen};
                var found=new[]{(true,false),(false,true),(false,false),(true,true)}.Select(scene=>WindowMotionController.Sign(settings,scene.Item1,scene.Item2,false)).ToArray();
                Assert(found.SequenceEqual(expected),$"games {games}, full screen {fullscreen}: {string.Join("/",found)}");
                Assert(WindowMotionController.Sign(settings,false,false,true)==(games?"Game":fullscreen?"Fullscreen":""),"video mode");
            }
        });

        test("Magnet slides a window to a nearby screen edge or window edge",()=>
        {
            var nearLeft=new Rect(22,300,600,400);
            var engine=WindowMotionEngine.Start(Tune("Magnet"),Drop(nearLeft,new Vector(),new Vector(-200,0)))!;
            Assert(engine!=null&&engine.Rest==new Vector(-22,0),"to the left edge");
            Play(engine);Assert(engine.Offset==new Vector(-22,0),"arrives");
            var other=new Rect(900,250,700,600);
            var beside=new Rect(285,320,600,400);
            var pull=WindowMotionEngine.Snap(beside,work,new[]{other},32);
            Assert(Math.Abs(pull.X-15)<.01,"right edge meets the other window: "+pull.X);
            Assert(WindowMotionEngine.Snap(new Rect(500,400,600,300),work,null,32)==new Vector(),"nothing near: no pull");
            // Windows that don't share any height don't snap side by side.
            var above=new Rect(285,0,600,200);
            Assert(WindowMotionEngine.Snap(above,Rect.Empty,new[]{new Rect(900,600,700,300)},32)==new Vector(),"no overlap");
            var nothing=WindowMotionEngine.Start(Tune("Magnet"),Drop(new Rect(500,400,600,300),new Vector(),new Vector(5,0)));
            Assert(nothing==null,"no pull and no drag: nothing happens");
        });

        test("Soft windows feel the same on high DPI displays",()=>
        {
            var frame=new Rect(600,300,1600,1000);
            var big=new Rect(0,0,3840,2064);
            var normal=WindowMotionEngine.Start(Tune("Spring"),new WindowMotionDrop(new Rect(300,150,800,500),new Vector(1400,0),new Vector(300,0),work,null,1))!;
            var scaled=WindowMotionEngine.Start(Tune("Spring"),new WindowMotionDrop(frame,new Vector(2800,0),new Vector(600,0),big,null,2))!;
            double a=Play(normal).Peak,b=Play(scaled).Peak;
            Assert(Math.Abs(b/a-2)<.15,"twice the pixels at 200 %: "+(b/a).ToString("0.00"));
        });
    }
}
