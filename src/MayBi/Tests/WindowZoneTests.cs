using System;
using System.Linq;
using System.Text.Json;
using System.Windows;
using Drawing=System.Drawing;

namespace MayBi;

internal static class WindowZoneTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool ok,string reason){if(!ok)throw new Exception(reason);}
        test("Window zones fill the work area without touching each other",()=>
        {
            foreach(var (id,_) in WindowZonePolicy.Layouts)foreach(double scale in new[]{1,1.5})foreach(var work in new[]{new Drawing.Rectangle(0,0,1920,1040),new Drawing.Rectangle(-1080,-300,1080,1880)})
            {
                var zones=WindowZonePolicy.Place(work,WindowZonePolicy.Shapes(new Settings{WindowZoneLayout=id},work.Height>work.Width),scale);var area=new Rect(work.X,work.Y,work.Width,work.Height);
                Assert(zones.Length>=2&&zones.All(area.Contains),id+": a zone leaves the display.");
                for(int a=0;a<zones.Length;a++)for(int b=a+1;b<zones.Length;b++)Assert(!zones[a].IntersectsWith(zones[b]),id+": zones overlap.");
                Assert(zones.Min(z=>z.Left)==work.Left+16*scale&&Math.Abs(zones.Max(z=>z.Bottom)-(work.Bottom-16*scale))<=1,id+": the outer margin is wrong.");
            }
        });
        test("The pointer picks its zone, also between two of them, and none far outside",()=>
        {
            var zones=WindowZonePolicy.Place(new(0,0,1200,600),WindowZonePolicy.Shapes(new Settings(),false),1);
            Assert(zones.Length==3&&WindowZonePolicy.At(zones,new(100,300),16)==0&&WindowZonePolicy.At(zones,new(900,100),16)==1&&WindowZonePolicy.At(zones,new(900,500),16)==2,"The wrong zone was picked.");
            Assert(WindowZonePolicy.At(zones,new(600,100),16)>=0&&WindowZonePolicy.At(zones,new(1400,100),16)==-1,"The gap or the outside is wrong.");
        });
        test("Own zones are kept, damaged ones are dropped",()=>
        {
            var s=new Settings{WindowZoneLayout="Custom",WindowZones=[new(0,0,.3,1),new(.3,0,.7,1),new(.9,0,.3,1),new(0,0,.01,1),new(double.NaN,0,1,1)]};s.Normalize();
            var again=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(s))!;again.Normalize();
            Assert(again.WindowZones.Count==2&&WindowZonePolicy.Shapes(again,true).SequenceEqual(again.WindowZones),"The person's zones changed.");
            again.WindowZones.Clear();Assert(WindowZonePolicy.Shapes(again,false).Length==3,"An empty own layout shows nothing.");
            var bad=new Settings{WindowZoneLayout="Spiral"};WindowZonePolicy.Normalize(bad);Assert(bad.WindowZoneLayout=="Main","A damaged layout was kept.");
        });
    }
}
