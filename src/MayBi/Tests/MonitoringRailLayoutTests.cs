using System;
using System.Linq;
using System.Windows;

namespace MayBi;

internal static class MonitoringRailLayoutTests
{
    internal static void Run(Action<string,bool> test)
    {
        string[] ids=["cpu","ram","network","disk","disk:D:"];
        foreach(string direction in new[]{"Vertical","Horizontal"})
        foreach(string corner in new[]{"TopLeft","TopRight","BottomLeft","BottomRight"})
        foreach(double scale in new[]{1d,1.25,1.5,2d})
        {
            var work=new Rect(-2560/scale,-1440/scale,2560/scale,1400/scale);
            var layout=MayFinderEdgePolicy.RailLayout(work,corner,ids,id=>new Size(id=="network"?64:36,36),direction);
            bool horizontal=direction=="Horizontal",left=corner.EndsWith("Left",StringComparison.Ordinal),top=corner.StartsWith("Top",StringComparison.Ordinal);
            var cpu=layout.Pins.Single(pin=>pin.Id=="cpu").Bounds;
            var d=layout.Pins.Single(pin=>pin.Id=="disk:D:").Bounds;
            test("Monitoring "+direction+" remains a single axis including independent drive pins at every corner and DPI",
                layout.Pins.Length==5&&work.Contains(layout.Bounds)&&
                (horizontal?layout.Bounds.Width==236&&layout.Bounds.Height==36&&layout.Pins.All(pin=>pin.Bounds.Y==0)&&Math.Abs(cpu.X-d.X)==200:
                    layout.Bounds.Width==64&&layout.Bounds.Height==208&&layout.Pins.All(pin=>left?pin.Bounds.X==0:pin.Bounds.Right==64)&&d.Y==172));
            test("Monitoring "+direction+" stays beside Start at the selected corner",
                Math.Abs((left?layout.Bounds.Left-work.Left:work.Right-layout.Bounds.Right)-(horizontal?67:8))<.001&&
                Math.Abs((top?layout.Bounds.Top-work.Top:work.Bottom-layout.Bounds.Bottom)-(horizontal?8:67))<.001);
        }
        var varied=MayFinderEdgePolicy.RailLayout(new Rect(0,0,500,300),"TopRight",["cpu","ram","network"],id=>id switch{"cpu"=>new Size(72,72),"ram"=>new Size(36,36),_=>new Size(64,36)},"Horizontal");
        test("Monitoring horizontal layout respects per-pin scale without wrapping or overlapping",varied.Bounds==new Rect(247,8,186,72)&&varied.Pins[0].Bounds==new Rect(114,0,72,72)&&varied.Pins[1].Bounds==new Rect(71,0,36,36)&&varied.Pins[2].Bounds==new Rect(0,0,64,36));
        var crowded=MayFinderEdgePolicy.RailLayout(new Rect(0,0,170,150),"TopLeft",ids,id=>new Size(id=="network"?64:36,36),"Horizontal");
        test("Monitoring overflow selects only complete pins on its chosen axis",crowded.Pins.Select(pin=>pin.Id).SequenceEqual(new[]{"cpu","ram"})&&crowded.Bounds==new Rect(67,8,79,36));
        var vertical=MayFinderEdgePolicy.RailLayout(new Rect(0,0,100,900),"TopLeft",Enumerable.Range(0,12).Select(index=>"disk:"+(char)('A'+index)+":").ToArray(),_=>new Size(36,36),"Vertical");
        test("Monitoring vertical capacity pins use a single column without the legacy six-row cap",vertical.Pins.Length==12&&vertical.Bounds.Height==509&&vertical.Pins.All(pin=>pin.Bounds.X==0));
        test("Monitoring unusable work areas and unknown direction remain bounded",MayFinderEdgePolicy.RailLayout(Rect.Empty,"TopLeft",ids,_=>new Size(36,36),"Horizontal").Bounds.IsEmpty&&MayFinderEdgePolicy.RailLayout(new Rect(0,0,40,40),"BottomRight",ids,_=>new Size(36,36),"Vertical").Bounds.IsEmpty&&MayFinderEdgePolicy.RailLayout(new Rect(0,0,500,500),"TopLeft",["cpu","ram"],_=>new Size(36,36),"invalid").Bounds==new Rect(8,67,36,79));
        var joinedHorizontal=MayFinderEdgePolicy.RailLayout(new Rect(0,0,500,300),"TopLeft",["cpu","network"],id=>new Size(id=="network"?64:36,36),"Horizontal",true);
        var joinedVertical=MayFinderEdgePolicy.RailLayout(new Rect(0,0,500,300),"BottomRight",["cpu","network"],id=>new Size(id=="network"?64:36,36),"Vertical",true);
        test("Monitoring joined row reserves four DIP around complete pins and a two DIP internal gap",joinedHorizontal.Bounds==new Rect(67,8,110,44)&&joinedHorizontal.Pins[0].Bounds==new Rect(4,4,36,36)&&joinedHorizontal.Pins[1].Bounds==new Rect(42,4,64,36));
        test("Monitoring joined column keeps the same inset and compact gap at the opposite corner",joinedVertical.Bounds==new Rect(420,151,72,82)&&joinedVertical.Pins[0].Bounds==new Rect(32,4,36,36)&&joinedVertical.Pins[1].Bounds==new Rect(4,42,64,36));
    }
}
