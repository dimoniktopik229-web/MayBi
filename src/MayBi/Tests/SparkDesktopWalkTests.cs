using System;
using System.Linq;
using System.Windows;

namespace MayBi;

internal static class SparkDesktopWalkTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string reason){if(!value)throw new Exception(reason);}

        test("Spark's desktop walks are off until the person turns them on",()=>
        {
            var s=new Settings();s.Normalize();
            Assert(!s.PetSparkWalks,"Desktop walks are on by default.");
            s.PetSparkWalks=true;s.ResetCurrentPetPreferences();
            Assert(!s.PetSparkWalks,"Reset this pet keeps Spark's desktop walks on.");
            Assert(CustomizationProfile.CustomizationKeys.Contains(nameof(Settings.PetSparkWalks)),"Desktop walks are missing from customization profiles.");
        });

        test("Spark's hop crouches, arcs over the higher end and lands with a squash",()=>
        {
            double flight=.6;
            var crouch=SparkDesktopWalk.Hop(SparkDesktopWalk.CrouchSeconds*.99,flight);
            Assert(crouch.Travel==0&&crouch.Lift==0&&crouch.ScaleY<.9&&crouch.ScaleX>1.05,"The crouch does not squash in place.");
            var apex=SparkDesktopWalk.Hop(SparkDesktopWalk.CrouchSeconds+flight/2,flight);
            Assert(Math.Abs(apex.Travel-.5)<1e-9&&Math.Abs(apex.Lift-1)<1e-9,"The middle of the flight is not the top of the arc.");
            var land=SparkDesktopWalk.Hop(SparkDesktopWalk.CrouchSeconds+flight+.01,flight);
            Assert(land.Travel==1&&land.Lift==0&&land.ScaleY<1&&!land.Landed,"The landing does not squash at the target.");
            Assert(SparkDesktopWalk.Hop(SparkDesktopWalk.HopTotal(flight)+.01,flight).Landed,"The hop never ends.");

            Point low=new(100,900),high=new(300,500);
            double height=SparkDesktopWalk.HopHeight(low,high,1);
            double highest=Enumerable.Range(0,101).Select(i=>SparkDesktopWalk.HopPoint(low,high,height,new(i/100d,4*(i/100d)*(1-i/100d),1,1,false)).Y).Min();
            Assert(highest<high.Y-20,"An upward hop does not clear the edge it lands on.");
            Assert(SparkDesktopWalk.HopHeight(high,low,1)<height,"A downward hop rises as high as an upward one.");
            Assert(SparkDesktopWalk.FlightSeconds(low,low,1)>=.42&&SparkDesktopWalk.FlightSeconds(new(0,0),new(5000,0),1)<=1.05,"Flight time leaves its range.");
            Assert(SparkDesktopWalk.EmergeScale(0)<.6&&Math.Abs(SparkDesktopWalk.EmergeScale(1)-1)<1e-9,"Spark does not grow out of the island head.");
        });

        test("Spark trails a dragged window on a spring and settles on its edge",()=>
        {
            var spring=new SparkSpring();spring.Snap(new Point(0,0));
            var target=new Point(200,0);double farthest=0;
            for(int i=0;i<180;i++){spring.Step(target,1/60d);farthest=Math.Max(farthest,spring.X);}
            Assert(farthest>200,"The spring settles without any wobble.");
            Assert(Math.Abs(spring.X-200)<2&&Math.Abs(spring.VelocityX)<20,"The spring does not settle on the window edge in three seconds.");
            Assert(SparkDesktopWalk.Lean(-80,1)<0&&SparkDesktopWalk.Lean(500,1)==20,"Spark does not lean against the drag within 20 degrees.");
        });

        test("Spark sits only where there is room: window edges and a bottom dock",()=>
        {
            var work=new Rect(0,0,1920,1040);
            var seat=SparkDesktopWalk.WindowSeat(new Rect(300,200,1000,600),work,1);
            Assert(seat!=null&&seat.Value.Left>=340&&seat.Value.Right<=1140,"A normal window has no seat clear of its caption buttons.");
            Assert(SparkDesktopWalk.WindowSeat(new Rect(300,20,1000,600),work,1)==null,"Spark sits on a window with no room above it.");
            Assert(SparkDesktopWalk.WindowSeat(new Rect(300,200,250,600),work,1)==null,"Spark sits on a window too narrow for her.");
            Assert(SparkDesktopWalk.WindowSeat(new Rect(300,200,1000,600),work,2)!=null&&SparkDesktopWalk.WindowSeat(new Rect(300,90,1000,600),work,2)==null,"The window seat ignores display scaling.");
            var screen=new Rect(0,0,1920,1080);
            Assert(SparkDesktopWalk.DockSeat(new Rect(600,1000,720,64),screen,1)!=null,"A bottom dock has no seat.");
            Assert(SparkDesktopWalk.DockSeat(new Rect(0,300,64,480),screen,1)==null,"Spark stands on a side dock.");
            Assert(SparkDesktopWalk.DockSeat(new Rect(600,8,720,64),screen,1)==null,"Spark stands on a top dock.");
            Assert(SparkDesktopWalk.DockSeat(Rect.Empty,screen,1)==null,"Spark stands on a hidden dock.");
        });

        test("Spark stays in the island for games and fullscreen video",()=>
        {
            var display=new Rect(0,0,1920,1080);
            Assert(SparkDesktopWalk.CoversDisplay(new Rect(0,0,1920,1080),display,false),"A borderless fullscreen window is not detected.");
            Assert(!SparkDesktopWalk.CoversDisplay(new Rect(0,0,1920,1080),display,true),"A captioned maximized window counts as fullscreen.");
            Assert(!SparkDesktopWalk.CoversDisplay(new Rect(100,100,1200,800),display,false),"A small borderless window counts as fullscreen.");
        });

        test("An outing visits one to three perches and walks a little on each",()=>
        {
            var random=new Random(7);
            Assert(SparkDesktopWalk.Plan(false,false,random).Count==0,"Spark goes out with nowhere to stand.");
            for(int i=0;i<200;i++)
            {
                var both=SparkDesktopWalk.Plan(true,true,random);
                Assert(both.Count is >=2 and <=3,"An outing with both perches has the wrong number of stops.");
                for(int v=1;v<both.Count;v++)Assert(both[v].Kind!=both[v-1].Kind,"Spark hops onto the same perch twice in a row.");
                var dock=SparkDesktopWalk.Plan(false,true,random);
                Assert(dock.Count is >=1 and <=2&&dock.All(v=>v.Kind==SparkPerchKind.Dock),"A dock-only outing goes elsewhere.");
                Assert(both.All(v=>v.From is >=.12 and <=.88&&v.To is >=.12 and <=.88&&v.RestBefore>=4&&v.RestAfter<=9),"A stop is planned off the edge or rests too long.");
                var next=SparkDesktopWalk.NextOuting(random);
                Assert(next>=TimeSpan.FromMinutes(10)&&next<=TimeSpan.FromMinutes(20),"Outings are not about a quarter of an hour apart.");
            }
        });
    }
}
