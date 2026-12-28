using System;
using System.Linq;
using System.Windows;

namespace MayBi;

internal static class StartSparkChoreographyTests
{
    internal static void Run(Action<string,bool> check)
    {
        Point home = new(30,30), floor = new(120,180), visit = new(235,212), survey = new(400,256);
        StartExpeditionSample At(int scene,double progress) => StartExpeditionChoreography.Sample(scene,progress,home,floor,visit,survey,1);
        var longScenes = Enumerable.Range(0,StartExpeditionChoreography.LongCount).ToArray();
        var shortScenes = Enumerable.Range(StartExpeditionChoreography.LongCount,StartExpeditionChoreography.ShortCount).ToArray();

        check("Start Spark has four long and two short scenes",longScenes.Length==4 && shortScenes.Length==2 &&
            longScenes.All(i=>StartExpeditionChoreography.DurationMilliseconds(i)>=18000) && shortScenes.All(i=>StartExpeditionChoreography.DurationMilliseconds(i)<=3500));
        check("Start Spark scenes start and end on the same ledge",longScenes.Concat(shortScenes).All(i=>At(i,0).Center==home && At(i,1).Center==home));
        check("Start Spark grips the actual edge of each corner ledge",CornerStartLayout.Corners.All(corner=>
        {
            var ledge=CornerStartLayout.Contour(new Rect(0,0,60,60),0,corner);
            var grip=StartExpeditionChoreography.LedgeGrip(corner);
            var outwards=new Vector(0,CornerStartLayout.Top(corner)?1:-1);
            return ledge.FillContains(grip.Left)&&ledge.FillContains(grip.Right)&&!ledge.FillContains(grip.Left+outwards)&&!ledge.FillContains(grip.Right+outwards);
        }));
        check("Start Spark reaches and releases each hand in sequence",At(0,.035).FirstHand>At(0,.035).SecondHand &&
            At(0,.09).FirstHand==1 && At(0,.09).SecondHand==1 && At(0,.126).FirstHand<At(0,.126).SecondHand &&
            At(0,.15).FirstHand==0 && At(0,.15).SecondHand==0);
        check("Start Spark settles below the upper ledge before looking down",At(0,.095).Center.Y>=home.Y+55 && At(0,.095).LookDown>.9);
        check("Start Spark accelerates into two foot contact",(At(0,.18).Center-At(0,.175).Center).Length>
            (At(0,.16).Center-At(0,.155).Center).Length && At(0,.185).Center==floor && At(0,.191).Squash>.8 && At(0,.214).Center==floor);
        StartExpeditionSample Lower(int scene,double p,double side=1) => StartExpeditionChoreography.Sample(scene,p,
            new Point(side>0?30:970,700),new Point(side>0?125:875,610),visit,survey,1);
        check("Start Spark lower corners use a platform instead of hanging",longScenes.All(scene=>
            Lower(scene,.075).LowerPose && Lower(scene,.075).Dangle==0 && Lower(scene,.075).LookDown==0 &&
            Lower(scene,.075).LeftBootGrip>0 && Lower(scene,.075).RightBootGrip==0 &&
            Lower(scene,.105).RightBootGrip>0 && Lower(scene,.185).LeftLift>0));
        check("Start Spark lower support sole stays fixed while torso loads and other boot swings",longScenes.All(scene=>
        {
            var plant=Lower(scene,.074);var load=Lower(scene,.105);var swing=Lower(scene,.14);var landing=Lower(scene,.166);
            return plant.LeftSole is not null && plant.LeftSole==load.LeftSole && load.LeftSole==swing.LeftSole &&
                swing.LeftSole==landing.LeftSole && (load.Center-plant.Center).Length>3 &&
                swing.RightSole!=load.RightSole && landing.RightSole==Lower(scene,.175).RightSole;
        }));
        check("Start Spark lower trailing boot waits for double support before pushing off",longScenes.All(scene=>
            Lower(scene,.166).LeftSole==Lower(scene,.175).LeftSole &&
            Lower(scene,.166).RightSole==Lower(scene,.185).RightSole &&
            (Lower(scene,.175).Center-Lower(scene,.166).Center).Length<=4 &&
            Lower(scene,.185).LeftSole!=Lower(scene,.175).LeftSole));
        check("Start Spark lower sole contacts mirror in screen coordinates",longScenes.All(scene=>
            new[]{.074,.105,.14,.166,.185,.207}.All(p=>
            {
                var a=Lower(scene,p);var b=Lower(scene,p,-1);
                return Math.Abs(a.LeftSole!.Value.X+b.RightSole!.Value.X-1000)<.001 &&
                    Math.Abs(a.LeftSole.Value.Y-b.RightSole.Value.Y)<.001;
            })));
        check("Start Spark lower platform mirrors boots and inside hand",longScenes.All(scene=>
        {
            var left=Lower(scene,.075);var right=Lower(scene,.075,-1);
            return Math.Abs(left.Center.X+right.Center.X-1000)<.001 && left.Center.Y==right.Center.Y &&
                left.LeftBootGrip==right.RightBootGrip && left.FirstHand>0 && left.SecondHand==0 &&
                right.SecondHand>0 && right.FirstHand==0;
        }));
        check("Start Spark lower platform joins the existing middle route continuously",longScenes.All(scene=>
            (Lower(scene,.214).Center-Lower(scene,.214-.000001).Center).Length<.01 &&
            (Lower(scene,.85).Center-Lower(scene,.85-.000001).Center).Length<.01 &&
            new[]{.045,.105,.15,.925,.962}.All(p=>(Lower(scene,p).Center-Lower(scene,p-.000001).Center).Length<.01)));
        check("Start Spark lower return steps onto platform and sits before tucking",longScenes.All(scene=>
            Lower(scene,.925).LeftBootGrip==1 && Lower(scene,.925).RightBootGrip==1 &&
            Lower(scene,.962).Seat==1 && Lower(scene,1).Center==new Point(30,700)));
        check("Start Spark lower short scenes have separate wave and seated boot taps",
            Lower(4,.44).Wave>0 && Lower(4,.44).LeftLift==0 && Lower(5,.40).Seat>0 &&
            Lower(5,.40).LeftLift>0 && Lower(5,.40).RightLift==0 &&
            Lower(5,.64).RightLift>0 && Lower(5,.64).LeftLift==0);
        check("Start Spark planted lower soles use actual visible contour targets",new[]{"BottomLeft","BottomRight"}.All(corner=>
        {
            var lip=StartExpeditionChoreography.LedgeGrip(corner);
            var geometry=CornerStartLayout.Contour(new Rect(0,0,60,60),0,corner);
            return geometry.FillContains(lip.Left) && geometry.FillContains(lip.Right) &&
                !geometry.FillContains(lip.Left+new Vector(0,-1)) && !geometry.FillContains(lip.Right+new Vector(0,-1));
        }));
        check("Start Spark long scenes have distinct paths",longScenes.Select(i=>At(i,.46).Center).Distinct().Count()==longScenes.Length);
        check("Start Spark walking advances with one fixed supporting sole in every corner",new[]{-1,1}.All(vertical=>new[]{-1,1}.All(side=>
        {
            Point start=new(400,400),ground=start+new Vector(90*side,90*vertical),window=ground+new Vector(75*side,4);
            var a=StartExpeditionChoreography.Sample(0,.219,start,ground,window,window,1);
            var b=StartExpeditionChoreography.Sample(0,.226,start,ground,window,window,1);
            return a.Center!=b.Center && a.LeftSole.HasValue && a.RightSole.HasValue &&
                (side>0?a.LeftSole==b.LeftSole&&a.RightSole!=b.RightSole:a.RightSole==b.RightSole&&a.LeftSole!=b.LeftSole);
        })));
        check("Start Spark's scout stops at each open window",At(0,.395).Center==visit && At(0,.595).Center==survey && At(0,.395).Walk==0);
        check("Start Spark looks at the viewer between two glass taps",At(1,.405).Grip>.9 && At(1,.503).Grip>.9 && At(1,.455).Grip<.1 && At(1,.405).Look==0);
        check("Start Spark catches the runaway pixel by hand",At(2,.365).Prop==2 && At(2,.59).Grip>.9 && At(2,.8).Prop==0);
        check("Start Spark holds the flashlight before a startled hop",At(3,.44).Prop==3 && At(3,.56).Squash<0 && At(3,.92).Prop==0);
        check("Start Spark short scenes are distinct poses and stay near the edge",At(4,.45).Curiosity>0 && At(5,.45).Walk>.9 &&
            shortScenes.SelectMany(i=>Enumerable.Range(0,101).Select(frame=>At(i,frame/100d))).All(sample=>(sample.Center-home).Length<20));
    }
}
