using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Forms=System.Windows.Forms;

namespace MayBi;

// Physical pixel geometry is snapshotted once per display change. Synthetic
// snapshots exercise routing/layout without inventing a second real display.
internal sealed record DockDisplaySnapshot(string Id,Rect Bounds,Rect WorkArea,double Scale,bool Primary)
{
    internal static DockDisplaySnapshot[] Read()=>Forms.Screen.AllScreens.Select(screen=>new DockDisplaySnapshot(screen.DeviceName,
        new(screen.Bounds.X,screen.Bounds.Y,screen.Bounds.Width,screen.Bounds.Height),
        new(screen.WorkingArea.X,screen.WorkingArea.Y,screen.WorkingArea.Width,screen.WorkingArea.Height),Native.Scale(screen),screen.Primary)).ToArray();
}
internal sealed record DockMonitorTarget(string Id,IMayDockSurfaceSettings Settings,bool Independent);
internal static class DockMonitorPlanner
{
    internal static DockMonitorTarget[] Targets(Settings settings,IReadOnlyList<DockDisplaySnapshot> displays)
    {
        if(!settings.MayDockIndependentDisplays)return [new("legacy",settings,false)];
        return displays.Where(d=>MayDockDisplayProfilePolicy.ValidMonitorId(d.Id)).DistinctBy(d=>d.Id,StringComparer.OrdinalIgnoreCase).Select((display,index)=>
        {
            var profile=MayDockDisplayProfilePolicy.GetOrCreate(settings,display.Id,Localization.Format("Display {0}",index+1));
            profile.MayDockMonitor=profile.MayStageMonitor=display.Id;
            return new DockMonitorTarget(display.Id,profile,true);
        }).ToArray();
    }
    internal static DockWindow[] WindowsFor(DockMonitorTarget target,IReadOnlyList<DockWindow> windows)
        =>target.Independent?windows.Where(w=>w.Monitor.Equals(target.Id,StringComparison.OrdinalIgnoreCase)).ToArray():windows.ToArray();
}
internal sealed class DockRevealState
{
    internal bool Overridden;
    internal long Leave,Entered;
    internal void Reset(){Overridden=false;Leave=Entered=0;}
}
internal sealed class DockMonitorSession
{
    internal DockMonitorTarget Target {get;}
    internal IMayDockSurfaceSettings Settings=>Target.Settings;
    internal MayDockWindow? Dock;
    internal MayStageWindow? Stage;
    internal RecentFilesEdgeAddon? RecentAddon;
    internal readonly DockProjection Projection=new();
    internal readonly DockRevealState DockReveal=new(),StageReveal=new();
    internal DockMonitorSession(DockMonitorTarget target)=>Target=target;
    internal void Dispose(){Dock?.DisposeSurface();Stage?.DisposeSurface();RecentAddon?.Close();Dock=null;Stage=null;RecentAddon=null;}
}
