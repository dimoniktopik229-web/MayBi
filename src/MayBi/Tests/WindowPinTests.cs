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
        test("Pinned borders use COLORREF, custom color and accent fallback",()=>
        {
            var s=new Settings{PinnedWindowColor="#123456"};s.Normalize();
            Assert(WindowPinPolicy.ColorRef(WindowPinPolicy.ColorFor(s,Colors.White))==0x563412);
            s.PinnedWindowColor="invalid";s.Normalize();
            Assert(s.PinnedWindowColor=="Accent"&&WindowPinPolicy.ColorFor(s,Colors.Green)==Colors.Green);
        });
        test("Always on top uses the standard Russian translation",()=>
            Assert(Localization.Russian["Always on top"]=="Поверх остальных окон"&&Localization.Russian["Keep on top"]==Localization.Russian["Always on top"]));
    }
}
