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
            Assert(WindowPinBadge.Place(free,0,1)==(890,268)&&WindowPinBadge.Place(free,0,2)==(880,236));
            var full=new Native.Rect{Left=0,Top=0,Right=1920,Bottom=1040};
            Assert(WindowPinBadge.Place(full,0,1)==(1770,0)&&WindowPinBadge.Place(full,40,1)==(1770,40));
            var screen=new System.Drawing.Rectangle(0,0,1920,1080);
            Assert(!WindowPinBadge.Covers(full,screen));full.Bottom=1080;Assert(WindowPinBadge.Covers(full,screen));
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
