using System;
using System.Linq;
using System.Text.Json;
using System.Windows;

namespace MayBi;

internal static class FloatingNoteZoneTests
{
    internal static void Run(Action<string,bool> check)
    {
        var external=new DesktopScreen("fixture-left","LEFT",new(-1920,24,1920,1176),new(-1920,0,1920,1200),1.5);
        var main=new DesktopScreen("fixture-main","MAIN",new(0,0,1920,1040),new(0,0,1920,1080),1,true);
        var settings=new Settings{FloatingNoteZone=new(){Enabled=true,Monitor=external.Id,Left=30,Top=10,Width=60,Height=80,Gap=20}};
        var roundTrip=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;roundTrip.Normalize();
        check("Floating note zone is off by default and survives the settings round trip",!new Settings().FloatingNoteZone.Enabled&&roundTrip.FloatingNoteZone==settings.FloatingNoteZone);
        var bounds=FloatingNoteZonePlacement.Bounds(external,settings.FloatingNoteZone);
        var first=FloatingNoteZonePlacement.FindSlot(bounds,external.Scale,settings.FloatingNoteZone.Gap,[]);
        var second=FloatingNoteZonePlacement.FindSlot(bounds,external.Scale,settings.FloatingNoteZone.Gap,[first]);
        check("Floating note zone uses the negative-origin working area and scales gaps with display DPI",first.Left<0&&bounds.Contains(first)&&bounds.Contains(second)&&second.Left-first.Right>=30&&Math.Abs(first.Width-420)<.01);
        check("Note pointer positions survive the hand-over between threads on every side of the main display",new[]{(0,0),(-1920,-1),(3840,-1200),(-1,2159)}.All(p=>FloatingNotesService.Unpack(FloatingNotesService.Pack(new(){X=p.Item1,Y=p.Item2}))==new Point(p.Item1,p.Item2)));
        var obstacle=new Rect(bounds.Left+20,bounds.Top,420,315);
        var free=FloatingNoteZonePlacement.FindSlot(bounds,external.Scale,20,[obstacle]);
        check("New notes search around an existing manually placed note without moving it",!free.IsEmpty&&free.Left>=obstacle.Right+30&&bounds.Contains(free));
        var a=new FloatingNoteData{Text="A",Position=new(){Monitor=external.Id,X=.4,Y=.5}};
        var b=new FloatingNoteData{Text="B",Pinned=true,Position=new(){Monitor=external.Id,X=.4,Y=.5}};
        var other=new FloatingNoteData{Text="Other",Position=new(){Monitor=main.Id,X=.5,Y=.5}};
        var hidden=new FloatingNoteData{Text="Hidden",ExpiredHidden=true,Position=new(){Monitor=external.Id}};
        var plan=FloatingNoteZonePlacement.Plan(settings.FloatingNoteZone,[external,main],[a,b,other,hidden]);
        check("Preview includes only visible notes on the selected display and leaves their saved positions untouched",plan.Status==FloatingNoteZoneStatus.Ready&&plan.Items.Select(item=>item.Note).SequenceEqual(new[]{a,b})&&a.Position.X==.4&&b.Pinned&&other.Position.Monitor==main.Id);
        var tooSmall=settings.FloatingNoteZone with{Width=22,Height=35};
        var failed=FloatingNoteZonePlacement.Plan(tooSmall,[external,main],[a,b]);
        check("A full zone returns no partial arrangement and a missing display never redirects notes",failed.Status==FloatingNoteZoneStatus.Full&&failed.Items.Length==0&&FloatingNoteZonePlacement.Plan(settings.FloatingNoteZone,[main],[a,b]).Status==FloatingNoteZoneStatus.Disconnected);
    }
}
