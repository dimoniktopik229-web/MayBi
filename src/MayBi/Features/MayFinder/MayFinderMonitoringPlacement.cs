using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace MayBi;

public sealed class MonitoringPinPosition
{
    public string Monitor {get;set;}="";
    public double X {get;set;}
    public double Y {get;set;}
}

internal static class MayFinderMonitoringPlacement
{
    internal static bool ValidPinId(string? id)=>id is "cpu" or "ram" or "gpu" or "network" or "disk-activity" or "disk" or "battery" or "clock"||id is {Length:7}&&id.StartsWith("disk:",StringComparison.Ordinal)&&MayFinderDrivePins.Normalize(id[5..]) is string drive&&drive!="C:"&&id=="disk:"+drive;
    internal static double NormalizeScale(double value)=>double.IsFinite(value)?Math.Clamp(value,.75,1.8):1;
    internal static double Scale(Settings settings,string id)=>settings.MayFinderMonitoringScaleOverrides.TryGetValue(id,out double value)?NormalizeScale(value):MiniWidgets.Scale(settings.MiniWidgetSize);
    internal static Size Size(Settings settings,string id){double scale=Scale(settings,id);return new((id=="network"&&!MiniWidgets.IsTile(settings,id)?MayFinderEdgePolicy.NetworkWidth:MayFinderEdgePolicy.Size)*scale,(MayFinderEdgePolicy.Size+(MiniWidgets.HasCaption(settings,id)?MiniWidgets.CaptionHeight:0))*scale);}
    internal static bool MoveEnabled(Settings settings,string id)=>settings.MayFinderMonitoringMoveOverrides.TryGetValue(id,out bool value)?value:settings.MayFinderMonitoringMoveEnabled;
    internal static bool SnapToGrid(Settings settings,string id)=>settings.MayFinderMonitoringSnapOverrides.TryGetValue(id,out bool value)?value:settings.MayFinderMonitoringSnapToGrid;
    internal static void ResetSize(Settings settings,string id)=>settings.MayFinderMonitoringScaleOverrides.Remove(id);
    internal static void ResetPosition(Settings settings,string id)=>settings.MayFinderMonitoringPositions.Remove(id);
    internal static string PinIdForDrive(string drive)=>MayFinderDrivePins.Normalize(drive)=="C:"?"disk":"disk:"+MayFinderDrivePins.Normalize(drive);
    internal static bool AutoHide(Settings settings,string id)=>settings.MayFinderMonitoringAutoHideOverrides is {} overrides&&overrides.TryGetValue(id,out bool value)?value:settings.MayFinderMonitoringAutoHide;
    internal static bool IsCapacity(string id)=>id=="disk"||id.StartsWith("disk:",StringComparison.Ordinal);
    internal static bool Valid(MonitoringPinPosition? position)=>position!=null&&!string.IsNullOrWhiteSpace(position.Monitor)&&double.IsFinite(position.X)&&double.IsFinite(position.Y);
    internal static Rect Restore(Rect workPixels,double scale,Size size,MonitoringPinPosition position)
    {
        if(workPixels.IsEmpty||!double.IsFinite(scale)||scale<=0)return Rect.Empty;
        double width=Math.Min(workPixels.Width,size.Width*scale),height=Math.Min(workPixels.Height,size.Height*scale);
        return new(workPixels.X+Math.Clamp(position.X,0,1)*Math.Max(0,workPixels.Width-width),workPixels.Y+Math.Clamp(position.Y,0,1)*Math.Max(0,workPixels.Height-height),width,height);
    }
    internal static Rect ClampAndSnap(Rect workPixels,double scale,Size size,Point topLeft,bool snap,int grid)
    {
        if(workPixels.IsEmpty||!double.IsFinite(scale)||scale<=0||!double.IsFinite(topLeft.X)||!double.IsFinite(topLeft.Y))return Rect.Empty;
        double width=Math.Min(workPixels.Width,size.Width*scale),height=Math.Min(workPixels.Height,size.Height*scale);
        double x=topLeft.X-workPixels.X,y=topLeft.Y-workPixels.Y;
        if(snap){double step=Math.Clamp(grid,8,64)*scale;x=Math.Round(x/step)*step;y=Math.Round(y/step)*step;}
        return new(workPixels.X+Math.Clamp(x,0,Math.Max(0,workPixels.Width-width)),workPixels.Y+Math.Clamp(y,0,Math.Max(0,workPixels.Height-height)),width,height);
    }
    internal static MonitoringPinPosition Save(string monitor,Rect workPixels,Rect pin)=>new()
    {
        Monitor=monitor,X=workPixels.Width>pin.Width?Math.Clamp((pin.X-workPixels.X)/(workPixels.Width-pin.Width),0,1):0,
        Y=workPixels.Height>pin.Height?Math.Clamp((pin.Y-workPixels.Y)/(workPixels.Height-pin.Height),0,1):0
    };
    internal static Rect AvoidOverlap(Rect candidate,Rect workPixels,double scale,bool snap,int grid,IEnumerable<Rect> occupied)
    {
        var others=occupied.Where(rect=>!rect.IsEmpty).ToArray();
        bool Clear(Rect rect)=>!others.Any(other=>rect.IntersectsWith(other));
        if(Clear(candidate))return candidate;
        double step=(snap?Math.Clamp(grid,8,64):8)*scale;
        // Only resolve the drop, never run a search on pointer-move frames.
        for(int radius=1;radius<=32;radius++)for(int y=-radius;y<=radius;y++)for(int x=-radius;x<=radius;x++)
        {
            if(Math.Abs(x)!=radius&&Math.Abs(y)!=radius)continue;
            var option=ClampAndSnap(workPixels,scale,new(candidate.Width/scale,candidate.Height/scale),new(candidate.X+x*step,candidate.Y+y*step),snap,grid);
            if(Clear(option))return option;
        }
        return candidate;
    }
}
