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
        // Probe both sides of every take-off and landing, not just the key poses.
        check("Start Spark takes off and lands without a position snap in all four corners", CornerStartLayout.Corners.All(corner =>
        {
            double x = CornerStartLayout.Left(corner) ? 1 : -1;
            double y = CornerStartLayout.Top(corner) ? 1 : -1;
            Point Mirror(double dx, double dy) => home + new Vector(x * dx, y * dy);
            return longScenes.All(scene => new[] { .095, .185, .85, .945 }.All(p =>
            {
                Point Frame(double phase) => StartExpeditionChoreography.Sample(scene, phase,
                    home, Mirror(95, 150), Mirror(210, 170), Mirror(330, 215), 1).Center;
                return (Frame(p + .001) - Frame(p)).Length < .20 &&
                    (Frame(p) - Frame(p - .001)).Length < .20;
            }));
        }));
        check("Start Spark finishes every story with a neutral face and limbs",
            longScenes.Concat(shortScenes).All(scene => new[] { At(scene,0), At(scene,1) }.All(pose =>
                pose.Look == 0 && pose.Grip == 0 && pose.Walk == 0 && pose.Squash == 0 && pose.Curiosity == 0 && pose.Prop == 0)));
        check("Start Spark long scenes have distinct paths",longScenes.Select(i=>At(i,.46).Center).Distinct().Count()==longScenes.Length);
        check("Start Spark's scout stops at each open window",At(0,.395).Center==visit && At(0,.595).Center==survey && At(0,.395).Walk==0);
        check("Start Spark looks at the viewer between two glass taps",At(1,.405).Grip>.9 && At(1,.503).Grip>.9 && At(1,.455).Grip<.1 && At(1,.405).Look==0);
        check("Start Spark catches the runaway pixel by hand",At(2,.365).Prop==2 && At(2,.59).Grip>.9 && At(2,.8).Prop==0);
        check("Start Spark holds the flashlight before a startled hop",At(3,.44).Prop==3 && At(3,.56).Squash<0 && At(3,.92).Prop==0);
        check("Start Spark short scenes are distinct poses and stay near the edge",At(4,.45).Curiosity>0 && At(5,.45).Walk>.9 &&
            shortScenes.SelectMany(i=>Enumerable.Range(0,101).Select(frame=>At(i,frame/100d))).All(sample=>(sample.Center-home).Length<20));
    }
}
