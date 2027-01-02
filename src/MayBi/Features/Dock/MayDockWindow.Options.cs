using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class MayDockWindow
{

    internal (bool Horizontal,int Segments,double IconWidth,double IndicatorOpacity,double IndicatorWidth,double IndicatorHeight) DiagnosticPanelOptions()
    {
        if(!coordinator.Fixture)throw new InvalidOperationException();
        var tile=tiles.Values.FirstOrDefault(t=>t.Entry.Windows.Length>0);
        return(horizontal,SurfaceSettings.MayDockSegmented?railSegmentCount:0,tile?.ArtworkWidth??0,tile?.IndicatorOpacity??0,tile?.IndicatorWidth??0,tile?.IndicatorHeight??0);
    }
    private int railSegmentCount;
    internal (string? Count,int Windows,bool Halo,bool TopBadge) DiagnosticRichIndicator()
        =>coordinator.Fixture?tiles.Values.MaxBy(tile=>tile.Entry.Windows.Length)?.IndicatorPresentation??default:default;
    private void UpdateSegmentedRail()
    {
        // The pinned/running boundary is a cue on the shared glass, not a cut in it.
        // Only explicit custom dividers may split a segmented rail.
        RailSlot[] slots=SurfaceSettings.MayDockSegmented?motionItems.Select(item=>new RailSlot(item.Center,item.Length,
            customDividers.Values.Contains(item.Element))).ToArray():[];
        var body=CreateRailGeometry(SurfaceSettings,horizontal,railWidth,railCross,RailContentStart(),slots);
        railSegmentCount=body.Children.Count;
        rail.Data=touch.Data=body;
    }
    // Where the glass of the dock can be seen right now, in screen pixels: one piece, or several when it is
    // split. Nothing while the dock is away, slides or shows icons without a rail.
    internal System.Collections.Generic.List<(Rect Pixels,double Radius)> RailPieces()
    {
        var pieces=new System.Collections.Generic.List<(Rect,double)>();
        if(!IsVisible||Sliding||rail.Opacity<.3||rail.Data is not GeometryGroup body||PresentationSource.FromVisual(rail)==null)return pieces;
        foreach(var child in body.Children)
            if(child is RectangleGeometry piece)pieces.Add((new Rect(rail.PointToScreen(piece.Rect.TopLeft),rail.PointToScreen(piece.Rect.BottomRight)),piece.RadiusX));
        return pieces;
    }
    internal readonly record struct RailSlot(double Center,double Length,bool Divider);

    internal static GeometryGroup CreateRailGeometry(IMayDockSurfaceSettings settings,bool horizontal,double length,double cross,
        double contentStart,IReadOnlyList<RailSlot> slots)
    {
        var group=new GeometryGroup{FillRule=FillRule.Nonzero};
        if(!double.IsFinite(length)||!double.IsFinite(cross)||length<=0||cross<=0)return group;
        double segmentStart=0;
        void Segment(double end)
        {
            double from=segmentStart,to=end;
            if(to-from<2)return;
            var rect=horizontal?new Rect(from,.5,to-from,cross-1):new Rect(.5,from,cross-1,to-from);
            double radius=Math.Min(cross/2,settings.MayDockCornerRadius);
            group.Children.Add(new RectangleGeometry(rect,radius,radius));
        }
        if(settings.MayDockSegmented)
        {
            foreach(var slot in slots)
            {
                if(!slot.Divider)continue;
                double gap=Math.Max(8,slot.Length),center=contentStart+slot.Center;
                double from=Math.Max(0,center-gap/2),to=Math.Min(length,center+gap/2);
                if(to<=from)continue;
                if(to<=segmentStart)continue;
                Segment(Math.Max(from,segmentStart));segmentStart=to;
            }
        }
        Segment(length);group.Freeze();
        return group;
    }
    private double RailContentStart()
    {
        double axis=horizontal?Width:Height,offset=horizontal?scroll.HorizontalOffset:scroll.VerticalOffset;
        return reserve-offset-(axis-railWidth)/2;
    }
    private MenuItem PanelOptionsMenu()
    {
        var menu=new MenuItem{Header=Localization.Text("Dock layout and motion")};
        var edges=new MenuItem{Header=Localization.Text("Dock screen edge")};
        foreach(string edge in DockPlacement.Edges)
        {
            var selected=edge;var item=Menu(edge,()=>{SurfaceSettings.MayDockEdge=selected;app.ChangeSettings();});item.IsCheckable=true;item.IsChecked=SurfaceSettings.MayDockEdge==edge;edges.Items.Add(item);
        }
        menu.Items.Add(edges);
        void Toggle(string label,bool value,Action<bool> set){var item=new MenuItem{Header=Localization.Text(label),IsCheckable=true,IsChecked=value};item.Click+=(_,_)=>{set(item.IsChecked);app.ChangeSettings();};menu.Items.Add(item);}
        Toggle("Segmented dock",SurfaceSettings.MayDockSegmented,v=>SurfaceSettings.MayDockSegmented=v);
        Toggle("Preview folders on hover",SurfaceSettings.MayDockFolderHoverPreview,v=>SurfaceSettings.MayDockFolderHoverPreview=v);
        menu.Items.Add(Menu("Reset dock position",()=>{SurfaceSettings.MayDockOffsetX=SurfaceSettings.MayDockOffsetY=0;app.ChangeSettings();}));
        return menu;
    }
}
