using System;
using System.Windows;

namespace MayBi;

internal static class StartUpperExpeditionFootworkTests
{
    internal static void Run(Action<string,bool> check)
    {
        foreach(double scale in new[]{.8,1.0,1.5})
        foreach(double side in new[]{-1.0,1.0})
        {
            Point home=new(600,100),floor=home+new Vector(side*110,200)*scale;
            var first=Pose(.185);var compressed=Pose(.192);var loaded=Pose(.210);
            Point? sole=side>0?first.RightSole:first.LeftSole;
            Point? sole2=side>0?compressed.RightSole:compressed.LeftSole;
            Point? sole3=side>0?loaded.RightSole:loaded.LeftSole;
            check($"Start Spark upper planted landing sole {side}/{scale}",sole.HasValue && sole==sole2 && sole==sole3);
            check($"Start Spark upper landing absorbs weight {side}/{scale}",(compressed.Center-loaded.Center).Length>scale);
            var gathering=Pose(.867);var push=Pose(.875);
            check($"Start Spark upper step before climbing {side}/{scale}",gathering.LeftSole.HasValue && gathering.RightSole.HasValue && push.Center.Y>floor.Y);
            var grip=Pose(.936);
            check($"Start Spark upper climb catches with both hands {side}/{scale}",grip.FirstHand==1 && grip.SecondHand==1);
            var original=new StartExpeditionSample(home,Walk:.4);
            check($"Start Spark upper short scene preserved {side}/{scale}",StartUpperExpeditionFootwork.Apply(4,.4,home,floor,scale,original)==original);
            StartExpeditionSample Pose(double p)=>StartUpperExpeditionFootwork.Apply(0,p,home,floor,scale,new(floor));
        }
    }
}
