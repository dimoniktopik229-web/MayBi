using System;
using System.Linq;
using System.Windows;

namespace MayBi;

internal static class StartPlaceTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool ok,string reason){if(!ok)throw new Exception(reason);}
        test("Accent words on the light look are dark enough to read, and a dark accent stays as it is",()=>
        {
            var lime=StartCards.Readable(System.Windows.Media.Color.FromRgb(0xC7,0xFF,0x91));Assert(lime.G<140&&lime.G>lime.R&&lime.R>lime.B,"Lime words are "+lime+".");
            var blue=System.Windows.Media.Color.FromRgb(0x1F,0x3A,0x8A);Assert(StartCards.Readable(blue)==blue,"A dark accent was changed.");
        });
        test("Start opens in the corner unless the dock is chosen and there",()=>
        {
            var s=new Settings();s.Normalize();Assert(s.StartPlace=="Corner"&&!StartDockLayout.Active(s),"The corner is not the default place.");
            s.StartPlace="Dock";s.MayDockEnabled=true;s.Normalize();Assert(StartDockLayout.Active(s),"The dock was not used.");
            s.MayDockEnabled=false;Assert(!StartDockLayout.Active(s)&&s.StartPlace=="Dock","Without the dock Start has no place, or the choice was lost.");
            s.StartPlace="Ceiling";s.Normalize();Assert(s.StartPlace=="Corner","An unknown place was kept.");
        });
        test("Start over the dock is centred on it and grows from its icon at every edge",()=>
        {
            foreach(double scale in new[]{1d,1.5})
            foreach(string edge in new[]{"Bottom","Top","Left","Right"})
            {
                var work=new Rect(1920,100,2560,1400);double thick=70*scale,length=700*scale,icon=54*scale;
                var rail=edge switch{"Bottom"=>new Rect(work.X+900,work.Bottom-thick-8,length,thick),"Top"=>new(work.X+900,work.Y+8,length,thick),"Left"=>new(work.X+8,work.Y+200,thick,length),_=>new Rect(work.Right-thick-8,work.Y+200,thick,length)};
                var at=edge is "Bottom" or "Top"?new Rect(rail.X+10,rail.Y+8,icon,icon):new Rect(rail.X+8,rail.Y+10,icon,icon);
                var f=StartDockLayout.Place(work,scale,new(rail,at,edge,"fixture"),edge);var pane=f.Pane;string name=edge+" "+scale;
                var dips=new Rect((rail.X-work.X)/scale,(rail.Y-work.Y)/scale,rail.Width/scale,rail.Height/scale);
                Assert(pane.Size==StartDockLayout.Size,"Start lost its size: "+name);Assert(!pane.IntersectsWith(dips),"Start covers the dock: "+name);
                double gap=edge switch{"Bottom"=>dips.Top-pane.Bottom,"Top"=>pane.Top-dips.Bottom,"Left"=>pane.Left-dips.Right,_=>dips.Left-pane.Right};
                Assert(Math.Abs(gap-StartDockLayout.Gap)<.01,"The gap to the dock is wrong: "+name);
                bool across=edge is "Bottom" or "Top";double off=across?pane.X+pane.Width/2-(dips.X+dips.Width/2):pane.Y+pane.Height/2-(dips.Y+dips.Height/2);
                Assert(Math.Abs(off)<.01||pane.Top<=StartDockLayout.Edge+.01||pane.Left<=StartDockLayout.Edge+.01,"Start is not over the middle of the dock: "+name);
                Assert(f.Window.Contains(pane),"The window is smaller than its pane: "+name);
                for(double p=0;p<=1;p+=.1)
                {
                    var grown=Rect.Transform(pane,StartDockLayout.Growth(f.Origin,p,edge));grown.Inflate(-.01,-.01);
                    Assert(f.Window.Contains(grown),$"The growing pane is cut at {p:0.0}: {name}");
                }
                Assert(StartDockLayout.Growth(f.Origin,1,edge).IsIdentity,"The open pane is still scaled: "+name);
            }
        });
        test("Start over the dock fits a small screen and works while the dock is not out",()=>
        {
            var small=StartDockLayout.Place(new(0,0,700,420),1,new(new(100,350,500,62),new(108,354,54,54),"Bottom","fixture"),"Bottom");
            Assert(small.Pane.Left>=8&&small.Pane.Right<=692&&small.Pane.Top>=7.99&&small.Pane.Bottom<=338.01,"Start left a small screen: "+small.Pane);
            var tall=StartDockLayout.Place(new(0,0,1920,1040),1,null,"Bottom",86);var plain=StartDockLayout.Place(new(0,0,1920,1040),1,null,"Bottom");
            Assert(tall.Pane.Height==StartDockLayout.Size.Height+86&&tall.Pane.Bottom==plain.Pane.Bottom,"More readings must make Start taller, away from the dock.");
            var two=new Settings{MayFinderGpuEnabled=false,MayFinderNetworkEnabled=false};
            Assert(StartDockLayout.Extra(two)==0&&StartDockLayout.Extra(new Settings())==2*StartDockLayout.ReadingRow,"The pane does not follow the number of readings.");
            Assert(CornerStartLayout.Extra(two)==0&&CornerStartVisual.Preferred(two)==CornerStartVisual.MaximumViewport,"Two readings must keep the approved corner size.");
            Assert(CornerStartVisual.Preferred(new Settings()).Height>=CornerStartVisual.MaximumViewport.Height+StartDockLayout.ReadingRow,"A second row of readings must make the corner pane taller.");
            Assert(CornerStartVisual.Preferred(new Settings{StartMenuHeight=520}).Height==520,"A dragged height must stay as it is.");
            var alone=StartDockLayout.Place(new(0,0,1920,1040),1,null,"Bottom");
            Assert(Math.Abs(alone.Pane.X+alone.Pane.Width/2-960)<.01&&alone.Pane.Bottom<1040,"Without a dock on screen Start has no place.");
        });
        test("Long names of pinned apps open in their place or take two lines",()=>
        {
            static double Wide(string text)=>text.Length*7;
            Assert(StartPinnedName.Fold("Steam",Wide,70)==1&&StartPinnedName.Fold("Visual Studio Code",Wide,95)==2&&StartPinnedName.Fold("Калькулятор",Wide,70)>2,"The lines of a name are counted wrong.");
            Assert(StartPinnedName.Place(200,100,400)==150&&StartPinnedName.Place(30,100,400)==0&&StartPinnedName.Place(380,100,400)==300,"An open name leaves its row.");
            var s=new Settings{StartNameLines="Three"};s.Normalize();Assert(s.StartNameLines=="One"&&StartPinnedName.Extra(s)==0,"One line is not the default.");
            s.StartNameLines="Two";Assert(StartPinnedName.Extra(s)==StartPinnedName.Line,"Two lines have no room over the dock.");
            Assert(CornerStartVisual.Preferred(s).Height==CornerStartVisual.Preferred(new Settings()).Height+StartPinnedName.Line,"Two lines have no room in the corner.");
        });
        test("Start search marks the found letters and shortens long places",()=>
        {
            string Marked(string text,string query)=>string.Concat(CornerStartWindow.Split(text,query).Select(p=>p.Found?"["+p.Text+"]":p.Text));
            Assert(Marked("Отпуск на море","мор")=="Отпуск на [мор]е"&&Marked("Компас и пас","пас")=="Компас и [пас]","A word start does not win: "+Marked("Компас и пас","пас"));
            Assert(Marked("Chrome","xyz")=="Chrome"&&Marked("","a")=="","Marks appeared without a match.");
            Assert(CornerStartWindow.ShortPlace(@"C:\Users\Me\Pictures\Holiday\sea.jpg")=="Pictures › Holiday","The place is not short: "+CornerStartWindow.ShortPlace(@"C:\Users\Me\Pictures\Holiday\sea.jpg"));
        });
        test("Start place travels with profiles and resets with Start",()=>SettingPathTests.Follow((nameof(Settings.StartPlace),"Dock"),(nameof(Settings.StartKind),"Windows"),(nameof(Settings.StartSide),"Left"),(nameof(Settings.StartSideAt),.25),(nameof(Settings.StartWindowsAlign),"Left"),(nameof(Settings.StartNameLines),"Two")));
    }
}
