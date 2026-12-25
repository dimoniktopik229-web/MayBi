using System;
using System.Windows.Media;

namespace MayBi;
internal static class WindowPinTests
{
    internal static void Run(Action<string,Action> test)
    {
        void Assert(bool ok){if(!ok)throw new Exception("Window pin policy invariant");}
        test("Session pins handle toggling, closure, handle reuse and exit",()=>
        {
            var pins=new WindowPinPolicy();DockWindowIdentity first=new(1,2),second=new(2,3);
            Assert(pins.Add(first)&&!pins.Add(first)&&pins.Remove(first)&&pins.Empty);
            pins.Add(first);pins.Add(second);
            Assert(!pins.Contains(new(1,4))&&pins.Remove(first)&&pins.Contains(second));
            foreach(var id in pins.Snapshot())pins.Remove(id);
            Assert(pins.Empty);
        });
        test("Elevation and inaccessible windows disable pinning",()=>
            Assert(!WindowPinPolicy.Allowed(true)&&!WindowPinPolicy.Allowed(null)&&WindowPinPolicy.Allowed(false)));
        test("The pin sits over the corner, moves into the title bar without room above and leaves fullscreen alone",()=>
        {
            var free=new Native.Rect{Left=100,Top=300,Right=900,Bottom=800};
            Assert(WindowPinBadge.Place(free,0,1)==(887,268,false)&&WindowPinBadge.Place(free,0,2)==(874,236,false));
            var full=new Native.Rect{Left=0,Top=0,Right=1920,Bottom=1040};
            Assert(WindowPinBadge.Place(full,0,1)==(1770,0,true)&&WindowPinBadge.Place(full,40,1)==(1770,40,true));
            var screen=new System.Drawing.Rectangle(0,0,1920,1080);
            Assert(!WindowPinBadge.Covers(full,screen));full.Bottom=1080;Assert(WindowPinBadge.Covers(full,screen));
        });
        test("The pin opens from above the window and leaves the window's own buttons alone",()=>
        {
            bool At(int x,int y,bool open)=>WindowPinBadge.Under(x,y,887,268,300,false,open,160,1);
            Assert(At(870,290,false)&&!At(870,305,false)&&!At(800,290,false)&&!At(890,290,false));
            Assert(At(800,290,true)&&At(870,305,true)&&!At(700,290,true)&&!At(870,311,true));
            Assert(WindowPinBadge.Under(1760,20,1770,0,0,true,false,160,1)&&!WindowPinBadge.Under(1760,33,1770,0,0,true,false,160,1));
        });
        test("The pin uses the custom color and falls back to the accent",()=>
        {
            var s=new Settings{PinnedWindowColor="#123456"};s.Normalize();
            Assert(WindowPinPolicy.ColorFor(s,Colors.White)==Color.FromRgb(0x12,0x34,0x56));
            s.PinnedWindowColor="invalid";s.Normalize();
            Assert(s.PinnedWindowColor=="Accent"&&WindowPinPolicy.ColorFor(s,Colors.Green)==Colors.Green);
        });
        test("Always on top uses the standard Russian translation",()=>
            Assert(Localization.Russian["Always on top"]=="Поверх остальных окон"&&Localization.Russian["Keep on top"]==Localization.Russian["Always on top"]));
    }
}
