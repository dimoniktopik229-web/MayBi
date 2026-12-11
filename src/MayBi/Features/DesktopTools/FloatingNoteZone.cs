using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace MayBi;

public sealed record FloatingNoteZonePreferences
{
    public bool Enabled {get;init;}
    public string Monitor {get;init;}="";
    public int Left {get;init;}=67;
    public int Top {get;init;}=8;
    public int Width {get;init;}=30;
    public int Height {get;init;}=84;
    public int Gap {get;init;}=12;
}

internal enum FloatingNoteZoneStatus { Ready, Disabled, Disconnected, Full, Empty, Changed, SaveFailed, LimitReached }
internal sealed record FloatingNoteZoneMove(FloatingNoteData Note,string OriginalMonitor,double OriginalX,double OriginalY,Rect Bounds);
internal sealed record FloatingNoteZonePlan(FloatingNoteZoneStatus Status,FloatingNoteZonePreferences Preferences,DesktopScreen? Display,FloatingNoteZoneMove[] Items);

internal static class FloatingNoteZonePlacement
{
    internal static FloatingNoteZonePreferences Normalize(FloatingNoteZonePreferences? preferences)
    {
        var zone=preferences??new();
        int left=Math.Clamp(zone.Left,0,95),top=Math.Clamp(zone.Top,0,95);
        var monitor=zone.Monitor is {Length:<=1024} id&&!id.Any(char.IsControl)?id:"";
        return zone with{Monitor=monitor,Left=left,Top=top,Width=Math.Clamp(zone.Width,5,100-left),Height=Math.Clamp(zone.Height,5,100-top),Gap=Math.Clamp(zone.Gap,0,64)};
    }

    internal static DesktopScreen? Display(FloatingNoteZonePreferences zone,IReadOnlyList<DesktopScreen> displays)
        =>zone.Monitor.Length==0?displays.FirstOrDefault(display=>display.Primary)??displays.FirstOrDefault()
            :displays.FirstOrDefault(display=>string.Equals(display.Id,zone.Monitor,StringComparison.OrdinalIgnoreCase));

    internal static Rect Bounds(DesktopScreen display,FloatingNoteZonePreferences zone)
    {
        var work=display.Work;
        if(work.IsEmpty)return Rect.Empty;
        double x=Math.Ceiling(work.Left+work.Width*zone.Left/100),y=Math.Ceiling(work.Top+work.Height*zone.Top/100);
        double right=Math.Floor(work.Left+work.Width*(zone.Left+zone.Width)/100),bottom=Math.Floor(work.Top+work.Height*(zone.Top+zone.Height)/100);
        return right>x&&bottom>y?new(x,y,right-x,bottom-y):Rect.Empty;
    }

    internal static Rect FindSlot(Rect zone,double scale,int gap,IEnumerable<Rect> occupied)
    {
        if(zone.IsEmpty||!double.IsFinite(scale)||scale<=0)return Rect.Empty;
        double width=Math.Ceiling(FloatingNoteWindow.NoteSize.Width*scale),height=Math.Ceiling(FloatingNoteWindow.NoteSize.Height*scale);
        if(width>zone.Width||height>zone.Height)return Rect.Empty;
        double inset=Math.Ceiling(gap*scale);
        var obstacles=occupied.Where(rect=>!rect.IsEmpty&&double.IsFinite(rect.X)&&double.IsFinite(rect.Y)).ToArray();
        var xs=obstacles.Select(rect=>Math.Ceiling(rect.Right+inset)).Append(zone.Left)
            .Where(x=>x>=zone.Left&&x+width<=zone.Right).Distinct().Order().ToArray();
        var ys=obstacles.Select(rect=>Math.Ceiling(rect.Bottom+inset)).Append(zone.Top)
            .Where(y=>y>=zone.Top&&y+height<=zone.Bottom).Distinct().Order();
        // An available position can be slid up and left until it touches
        // the zone edge or another note's gap. Only test those boundaries.
        foreach(double y in ys)
            foreach(double x in xs)
                if(obstacles.All(rect=>rect.Right+inset<=x||x+width+inset<=rect.Left||rect.Bottom+inset<=y||y+height+inset<=rect.Top))
                    return new(x,y,width,height);
        return Rect.Empty;
    }

    internal static IEnumerable<FloatingNoteData> NotesOn(DesktopScreen display,IReadOnlyList<DesktopScreen> screens,IEnumerable<FloatingNoteData> notes)
        =>notes.Where(note=>!note.ExpiredHidden&&WorkspaceLayout.Target(note.Position?.Monitor??"",screens).Id==display.Id);

    internal static Rect Position(DesktopScreen display,FloatingNoteData note)
        =>MayFinderMonitoringPlacement.Restore(display.Work,display.Scale,FloatingNoteWindow.NoteSize,note.Position??new());

    internal static MonitoringPinPosition Save(DesktopScreen display,Rect target)
    {
        var exactSize=MayFinderMonitoringPlacement.ClampAndSnap(display.Work,display.Scale,FloatingNoteWindow.NoteSize,target.TopLeft,false,1);
        return MayFinderMonitoringPlacement.Save(display.Id,display.Work,exactSize);
    }

    internal static FloatingNoteZonePlan Plan(FloatingNoteZonePreferences preferences,IReadOnlyList<DesktopScreen> screens,IEnumerable<FloatingNoteData> notes)
    {
        var zone=Normalize(preferences);
        if(!zone.Enabled)return new(FloatingNoteZoneStatus.Disabled,zone,null,[]);
        if(Display(zone,screens) is not {} display)return new(FloatingNoteZoneStatus.Disconnected,zone,null,[]);
        var available=Bounds(display,zone);
        var proposed=new List<FloatingNoteZoneMove>();
        var occupied=new List<Rect>();
        foreach(var note in NotesOn(display,screens,notes))
        {
            var target=FindSlot(available,display.Scale,zone.Gap,occupied);
            if(target.IsEmpty)return new(FloatingNoteZoneStatus.Full,zone,display,[]);
            occupied.Add(target);
            var original=note.Position??new();
            proposed.Add(new(note,original.Monitor,original.X,original.Y,target));
        }
        return new(proposed.Count>0?FloatingNoteZoneStatus.Ready:FloatingNoteZoneStatus.Empty,zone,display,proposed.ToArray());
    }
}
