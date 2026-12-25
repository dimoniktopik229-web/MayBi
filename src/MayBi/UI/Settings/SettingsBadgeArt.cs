using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// The coloured row badge of mockup v3-7: a soft gradient tile with a filled white picture.
// The mockup's own icons are drawn here on its 40-unit tile. Every other row keeps its own outline from
// SettingsRowIcons or the glyph sets; Solid turns that outline into the same filled style.
internal static class SettingsBadgeArt
{
    internal const double Size=32;
    private const double Tile=40;

    // "f" fills, "s<width>" strokes, "i" and "c<width>" do the same in the tile's own colour; "@" is the opacity. Coordinates follow the mockup's 40 px tile.
    private static readonly Dictionary<string,string> Pictures=new(StringComparer.Ordinal)
    {
        ["size"]="f@.6 M9,22 H14.5 Q16.7,22 16.7,24.2 V29.3 Q16.7,31.5 14.5,31.5 H9 Q6.8,31.5 6.8,29.3 V24.2 Q6.8,22 9,22 Z|s2 M13,19.5 L19.5,13.3|f M21.8,9.3 H30.4 Q33.3,9.3 33.3,12.2 V20.5 Q33.3,23.4 30.4,23.4 H21.8 Q19,23.4 19,20.5 V12.2 Q19,9.3 21.8,9.3 Z",
        ["gap"]="f M8,13.2 H13.2 Q15.8,13.2 15.8,15.8 V25 Q15.8,27.7 13.2,27.7 H8 Q5.4,27.7 5.4,25 V15.8 Q5.4,13.2 8,13.2 Z|f M27,13.2 H32.2 Q34.8,13.2 34.8,15.8 V25 Q34.8,27.7 32.2,27.7 H27 Q24.4,27.7 24.4,25 V15.8 Q24.4,13.2 27,13.2 Z|f M17,20.4 L19.6,17.9 V19.6 H20.6 V17.9 L23.2,20.4 20.6,22.9 V21.2 H19.6 V22.9 Z",
        ["shape"]="f@.6 M13.8,7.5 A7.6,7.6 0 1 1 13.79,7.5 Z|f M18.6,15 H30 Q33.3,15 33.3,18.4 V30 Q33.3,33.4 30,33.4 H18.6 Q15.2,33.4 15.2,30 V18.4 Q15.2,15 18.6,15 Z",
        ["label"]="f M16,6.7 H24.4 Q27.3,6.7 27.3,9.6 V18.2 Q27.3,21 24.4,21 H16 Q13.1,21 13.1,18.2 V9.6 Q13.1,6.7 16,6.7 Z|f@.5 M11.8,25.3 H28.6 A3.8,3.8 0 0 1 28.6,32.9 H11.8 A3.8,3.8 0 0 1 11.8,25.3 Z|s2.2 M13.2,29.1 H27.2",
        ["magnify"]="f@.6 M6.6,23.2 H10.6 Q12.7,23.2 12.7,25.3 V29.2 Q12.7,31.3 10.6,31.3 H6.6 Q4.5,31.3 4.5,29.2 V25.3 Q4.5,23.2 6.6,23.2 Z M29.6,23.2 H33.7 Q35.8,23.2 35.8,25.3 V29.2 Q35.8,31.3 33.7,31.3 H29.6 Q27.5,31.3 27.5,29.2 V25.3 Q27.5,23.2 29.6,23.2 Z|f M16.8,12.8 H23.5 Q26.2,12.8 26.2,15.5 V28.6 Q26.2,31.3 23.5,31.3 H16.8 Q14.1,31.3 14.1,28.6 V15.5 Q14.1,12.8 16.8,12.8 Z|f M20.1,3.2 L22.9,6.8 H21.2 V10.3 H19 V6.8 H17.3 Z",
        ["indicator"]="f M14.3,7 H26 Q29.3,7 29.3,10.4 V22.2 Q29.3,25.5 26,25.5 H14.3 Q11,25.5 11,22.2 V10.4 Q11,7 14.3,7 Z|s2.6 M16.4,30.6 H24",
        ["background"]="s1.5@.75 M7.8,13.2 L16.4,8 M15.4,14.4 L22.6,10.2|f@.35 M10.2,21.7 H30 A5.2,5.2 0 0 1 30,32.1 H10.2 A5.2,5.2 0 0 1 10.2,21.7 Z|s1.4 M10.2,21.7 H30 A5.2,5.2 0 0 1 30,32.1 H10.2 A5.2,5.2 0 0 1 10.2,21.7 Z|f M10,24 H14 Q15,24 15,25 V29 Q15,30 14,30 H10 Q9,30 9,29 V25 Q9,24 10,24 Z M18.1,24 H22.1 Q23.1,24 23.1,25 V29 Q23.1,30 22.1,30 H18.1 Q17.1,30 17.1,29 V25 Q17.1,24 18.1,24 Z M26.2,24 H30.2 Q31.2,24 31.2,25 V29 Q31.2,30 30.2,30 H26.2 Q25.2,30 25.2,29 V25 Q25.2,24 26.2,24 Z",
        ["preview"]="f M11,5.6 H29.2 Q31.9,5.6 31.9,8.4 V18.8 Q31.9,21.6 29.2,21.6 H22.6 L20.1,24.3 17.6,21.6 H11 Q8.3,21.6 8.3,18.8 V8.4 Q8.3,5.6 11,5.6 Z|i M10.3,8 H30 V9.8 H10.3 Z|f@.6 M8.8,27.2 H31.4 Q34.4,27.2 34.4,30.2 V31.4 Q34.4,34.4 31.4,34.4 H8.8 Q5.8,34.4 5.8,31.4 V30.2 Q5.8,27.2 8.8,27.2 Z",
        ["more"]="s1.6@.7 M7.6,11.8 H32.4 M7.6,20.3 H32.4 M7.6,28.8 H32.4|f M25,8.6 A3.2,3.2 0 1 1 24.99,8.6 Z M14,17.1 A3.2,3.2 0 1 1 13.99,17.1 Z M21.5,25.6 A3.2,3.2 0 1 1 21.49,25.6 Z",
        ["scale"]="s1.6 M9.5,8.5 H30.8 Q34,8.5 34,11.7 V28.6 Q34,31.8 30.8,31.8 H9.5 Q6.3,31.8 6.3,28.6 V11.7 Q6.3,8.5 9.5,8.5 Z|s2.6 M12.8,27.6 L16.5,16 20.2,27.6|s2@.65 M24.2,27.6 L26.7,20 29.2,27.6",
        ["transparency"]="f@.6 M7.4,7.6 H13.8 V14 H7.4 Z M13.8,14 H20 V20.2 H13.8 Z M7.4,20.2 H13.8 V26.6 H7.4 Z M13.8,26.6 H20 V33 H13.8 Z|f M20,7.6 H33 V33 H20 Z",
        ["density"]="s3.4 M8.6,9.4 H31.6 M8.6,23.4 H31.6|s3.4@.6 M8.6,16.4 H31.6 M8.6,30.4 H31.6",
        ["wheel"]="s1.9 M20,6.6 A7.4,7.4 0 0 1 27.4,14 V27 A7.4,7.4 0 0 1 12.6,27 V14 A7.4,7.4 0 0 1 20,6.6 Z|s3 M20,12 V16.6",
        ["pulse"]="s2.8 M7,21 H13.5 L17.5,10 L23,30 L27,21 H33",
        ["colors"]="f M20.2,20.4 V34.6 A14.2,14.2 0 0 1 7.9,13.3 Z|f@.7 M20.2,20.4 L7.9,13.3 A14.2,14.2 0 0 1 32.5,13.3 Z|f@.35 M20.2,20.4 L32.5,13.3 A14.2,14.2 0 0 1 20.2,34.6 Z"
    };

    // The rows that are on the mockup itself.
    private static readonly Dictionary<string,(string Picture,string Hue)> Named=new(StringComparer.Ordinal)
    {
        ["Dock icon size"]=("size","size"),["Dock icon spacing"]=("gap","gap"),["Dock icon style"]=("shape","shape"),
        ["Dock icon labels"]=("label","label"),["Magnify icons on hover"]=("magnify","magnify"),["Running indicator shape"]=("indicator","indicator"),
        ["Dock background material"]=("background","background"),["Show live window previews on hover"]=("preview","preview"),
        ["Content scale"]=("scale","scale"),["Window transparency"]=("transparency","transparency"),["Row density"]=("density","density"),
        ["Zoom with Ctrl and mouse wheel"]=("wheel","wheel"),["Dock icon color"]=("colors","color"),["Feature status"]=("pulse","indicator")
    };

    // Sampled from the mockup's tiles.
    internal static readonly IReadOnlyDictionary<string,(string Top,string Bottom)> Hues=new Dictionary<string,(string,string)>(StringComparer.Ordinal)
    {
        ["size"]=("#73A3FF","#456CB8"),["gap"]=("#6ECFE0","#41909E"),["shape"]=("#F28887","#C05958"),["label"]=("#FFC665","#B8893A"),
        ["magnify"]=("#B991FF","#7F5EB8"),["indicator"]=("#7FD79A","#4F9765"),["background"]=("#77BDFF","#4882B8"),["preview"]=("#FFAB6E","#B87341"),
        ["more"]=("#A3A3AA","#6C6C72"),["scale"]=("#F4AB8C","#AE7359"),["transparency"]=("#88C6FF","#5689B8"),["density"]=("#9ACF88","#659056"),
        ["wheel"]=("#CFABFF","#9073B8"),["color"]=("#FF88AB","#B85673"),["indigo"]=("#8C8CFF","#4A44C8"),
        // The flat tiles of the five sounds of v3-27.
        ["mk-blue"]=("#79A8FF","#3F68C4"),["mk-teal"]=("#6AD4DE","#2F8C99"),["mk-pink"]=("#FF97AE","#C0506F"),["mk-amber"]=("#FFCB6B","#C48A2C"),["mk-violet"]=("#BE9BFF","#7A56BE"),["mk-green"]=("#80DC9C","#3F9A5C"),["mk-orange"]=("#FFAE74","#C46E34"),["mk-red"]=("#FF8F86","#BF4C47"),["mk-sky"]=("#84C8FF","#3E80BE"),["mk-indigo"]=("#8C8CFF","#4A44C8"),["mk-grey"]=("#A9A9B0","#66666E"),
        ["snd-blue"]=("#5A7BFF","#5A7BFF"),["snd-green"]=("#1F9D57","#1F9D57"),["snd-orange"]=("#D98A2B","#D98A2B"),["snd-purple"]=("#8A4FD0","#8A4FD0"),["snd-teal"]=("#2B9FB4","#2B9FB4")
    };

    // Rows whose picture stays but whose colour the mockups name (v3-3).
    private static readonly Dictionary<string,string> Recolored=new(StringComparer.Ordinal)
    {
        ["Dragging files to the island"]="indicator",["Gestures on the album cover"]="background",["Restore Windows taskbars"]="more",["Restore the menu and Start"]="more",["Restore the volume window"]="more",["Restore the Windows apps"]="more",["Restore the Windows look"]="more",["Use the selected file manager in Windows"]="size",["Restore Windows File Explorer"]="more",
        
    };
    internal static string? HueOf(string identity)=>Recolored.TryGetValue(identity,out var colour)?colour:Named.TryGetValue(identity,out var own)?own.Hue:SettingsRowGlyphs.ByRow.TryGetValue(identity,out var row)?row.Hue:null;

    internal static Border Badge(string identity,string hue,string? outline,UIElement? fallback=null)
    {
        bool contrast=Accessibility.HighContrast;
        var (top,bottom)=Hues[hue];
        Brush fill=contrast?SystemColors.WindowBrush:new LinearGradientBrush(new GradientStopCollection
            {new(Parse(top),.16),new(Parse(bottom),.84)},new Point(0,0),new Point(0,1));
        if(fill.CanFreeze)fill.Freeze();
        var white=contrast?SystemColors.WindowTextBrush:Brushes.White;
        var ink=contrast?SystemColors.WindowBrush:Frozen(Parse(bottom));
        DrawingGroup? art=Named.TryGetValue(identity,out var own)?Picture(Pictures[own.Picture],white,ink)
            :SettingsRowGlyphs.ByRow.TryGetValue(identity,out var row)?Picture(row.Picture,white,ink):outline==null?null:Solid(outline,white,ink);
        var tile=new Border
        {
            Width=Size,Height=Size,CornerRadius=new(Size/4),Background=fill,Child=art==null?fallback:new Glyph(art),
            BorderBrush=contrast?SystemColors.WindowTextBrush:null,BorderThickness=new(contrast?1:0),
            Tag="MayFinderPreserve",VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left
        };
        System.Windows.Automation.AutomationProperties.SetAutomationId(tile,"row-icon:"+identity);
        return tile;
    }

    // The outline inside a ready-made glyph, so it can be redrawn filled.
    internal static string? OutlineOf(FrameworkElement glyph)
    {
        IEnumerable<Path> Find(object? node)=>node switch
        {
            Path path=>[path],Decorator box=>Find(box.Child),Panel panel=>panel.Children.Cast<object>().SelectMany(Find),_=>[]
        };
        var data=Find(glyph).Where(path=>path.Data!=null).Select(path=>path.Data.ToString(CultureInfo.InvariantCulture)).ToArray();
        return data.Length==0?null:string.Join(" ",data);
    }

    private static Color Parse(string value)=>(Color)ColorConverter.ConvertFromString(value);
    private static SolidColorBrush Frozen(Color color){var brush=new SolidColorBrush(color);brush.Freeze();return brush;}
    private static Pen Line(Brush brush,double width)
    {
        var pen=new Pen(brush,width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
        pen.Freeze();return pen;
    }

    private static DrawingGroup Picture(string layers,Brush white,Brush ink)
    {
        var art=new DrawingGroup();
        foreach(string layer in layers.Split('|'))
        {
            int gap=layer.IndexOf(' ');string kind=layer[..gap];
            double opacity=1;int at=kind.IndexOf('@');
            if(at>=0){opacity=double.Parse(kind[(at+1)..],CultureInfo.InvariantCulture);kind=kind[..at];}
            var shape=Geometry.Parse(layer[(gap+1)..]);
            // "m" marks a picture drawn by the mockup on its 24-unit grid.
            if(kind[0]=='m')
            {
                shape=shape.Clone();
                shape.Transform=new MatrixTransform(Tile*.7/24,0,0,Tile*.7/24,Tile*.15,Tile*.15);
                kind=kind[1..];
            }
            if(kind[0]=='g')
            {
                shape=shape.Clone();
                shape.Transform=new MatrixTransform(1.25,0,0,1.25,Tile/2-12.5,Tile/2-12.5);
            }
            Drawing part=kind[0] is 's' or 'c'?new GeometryDrawing(null,Line(kind[0]=='c'?ink:white,double.Parse(kind[1..],CultureInfo.InvariantCulture)),shape)
                :new GeometryDrawing(kind[0]=='i'?ink:white,null,shape);
            if(opacity<1)part=new DrawingGroup{Opacity=opacity,Children={part}};
            art.Children.Add(part);
        }
        art.Freeze();return art;
    }

    // Closed shapes are filled, smaller ones behind the main one at part strength; lines that lie on a filled
    // shape are cut out of it in the tile's colour, and the rest stay white.
    private static DrawingGroup Solid(string outline,Brush white,Brush ink)
    {
        var source=PathGeometry.CreateFromGeometry(Geometry.Parse(outline));
        var bounds=source.Bounds;
        double scale=23/Math.Max(1,Math.Max(bounds.Width,bounds.Height));
        var place=new MatrixTransform(scale,0,0,scale,Tile/2-(bounds.X+bounds.Width/2)*scale,Tile/2-(bounds.Y+bounds.Height/2)*scale);
        var parts=source.Figures.Select(figure=>
        {
            var shape=new PathGeometry([figure.Clone()]){Transform=place};
            var flat=shape.GetFlattenedPathGeometry();
            var points=flat.Figures.SelectMany(line=>line.Segments.SelectMany(segment=>segment switch
                {PolyLineSegment many=>many.Points.AsEnumerable(),LineSegment one=>[one.Point],_=>[]}).Prepend(line.StartPoint)).ToArray();
            bool closed=figure.IsClosed||points.Length>3&&(points[0]-points[^1]).Length<.6;
            return (Shape:(Geometry)flat,Points:points,Area:closed?flat.GetArea():0);
        }).ToArray();
        var plates=parts.Where(part=>part.Area>5).OrderByDescending(part=>part.Area).ToList();
        bool Inside(Point[] points,Geometry plate)=>points.Count(point=>plate.FillContains(point))>=points.Length*.6;
        var outer=plates.Where(plate=>!plates.Any(other=>!ReferenceEquals(other.Shape,plate.Shape)&&other.Area>plate.Area&&Inside(plate.Points,other.Shape))).ToArray();
        double main=outer.Length==0?0:outer[0].Area;
        var art=new DrawingGroup();
        foreach(var plate in outer.Reverse())
        {
            var part=new GeometryDrawing(white,Line(white,1.2),plate.Shape);
            art.Children.Add(plate.Area<main*.6?new DrawingGroup{Opacity=.62,Children={part}}:part);
        }
        foreach(var part in parts.Where(part=>!outer.Any(plate=>ReferenceEquals(plate.Shape,part.Shape))))
        {
            bool cut=outer.Any(plate=>Inside(Middle(part.Points),plate.Shape));
            var brush=cut?ink:white;
            art.Children.Add(part.Area>5?new GeometryDrawing(brush,null,part.Shape):new GeometryDrawing(null,Line(brush,2.1),part.Shape));
        }
        art.Freeze();return art;
    }

    // A straight line has only its ends; its middle says more about where it lies.
    private static Point[] Middle(Point[] points)=>points.Length<2?points:points.Zip(points.Skip(1),(a,b)=>new Point((a.X+b.X)/2,(a.Y+b.Y)/2)).ToArray();

    private sealed class Glyph:FrameworkElement
    {
        // Light catches the tile's upper edge.
        private static readonly Pen Edge=Line(Fade(),1.2);
        private static LinearGradientBrush Fade(){var fade=new LinearGradientBrush(Color.FromArgb(70,255,255,255),Color.FromArgb(0,255,255,255),new Point(0,0),new Point(0,.45));fade.Freeze();return fade;}
        private readonly DrawingGroup art;
        internal Glyph(DrawingGroup art){this.art=art;IsHitTestVisible=false;}
        protected override void OnRender(DrawingContext dc)
        {
            double unit=Size/Tile;
            dc.PushTransform(new ScaleTransform(unit,unit));
            if(!Accessibility.HighContrast)
            {
                dc.DrawRoundedRectangle(null,Edge,new Rect(.6,.6,Tile-1.2,Tile-1.2),Tile/4-.6,Tile/4-.6);
                // The mockup's pictures stand on a soft shadow.
                dc.PushOpacity(.16);dc.PushOpacityMask(new DrawingBrush(art){Viewbox=new Rect(0,0,Tile,Tile),ViewboxUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,1.2,Tile,Tile),ViewportUnits=BrushMappingMode.Absolute});
                dc.DrawRectangle(Brushes.Black,null,new Rect(0,0,Tile,Tile));
                dc.Pop();dc.Pop();
            }
            dc.DrawDrawing(art);
            dc.Pop();
        }
    }
}
