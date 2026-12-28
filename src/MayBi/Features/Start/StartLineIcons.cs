using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Start's independent line artwork on a shared 24-DIP canvas. Draw the contours
// directly: the old PNG masks retained their noisy double edges at small sizes.
internal static class StartLineIcons
{
    private const double StrokeWidth=1.65;
    private static readonly Dictionary<string,string> paths=new(StringComparer.Ordinal)
    {
        ["audio"]="M4,9 H8 L13,5 V19 L8,15 H4 Z M17,8 Q21,12 17,16 M20,5 Q26,12 20,19",
        ["brand"]="M3,18 L12,5 Q13.5,3 15,4.5 Q16.5,6 15,8 L6,21 Q4.5,23 3,21.5 Q1.5,20 3,18 Z M10,18 L19,5 Q20.5,3 22,4.5 Q23.5,6 22,8 L13,21 Q11.5,23 10,21.5 Q8.5,20 10,18 Z",
        ["calendar"]="M8,3 V7 M16,3 V7 M3,10 H21 M5,5 H19 Q21,5 21,7 V20 Q21,22 19,22 H5 Q3,22 3,20 V7 Q3,5 5,5 Z M7,14 H9 M15,14 H17 M7,18 H9 M15,18 H17",
        ["calls"]="M6,3 L10,8 L7.5,10.5 Q10,15 14,17 L16.5,14.5 L21,18 Q21,21 18,21 C10,21 3,14 3,6 Q3,3 6,3 Z",
        ["clipboard"]="M8,5 H5 Q4,5 4,6 V21 H20 V6 Q20,5 19,5 H16 M8,3 H16 V7 H8 Z M8,12 H16 M8,16 H14",
        ["close"]="M5,5 L19,19 M19,5 L5,19",
        ["download"]="M12,3 V16 M7,11 L12,16 17,11 M4,17 V21 H20 V17",
        ["folder"]="M3,7 H10 L12,9 H21 V20 H3 Z M3,7 V4 H10 L12,6 H21 V9",
        ["grid"]="M5,3 H9 Q11,3 11,5 V9 Q11,11 9,11 H5 Q3,11 3,9 V5 Q3,3 5,3 Z M15,3 H19 Q21,3 21,5 V9 Q21,11 19,11 H15 Q13,11 13,9 V5 Q13,3 15,3 Z M5,13 H9 Q11,13 11,15 V19 Q11,21 9,21 H5 Q3,21 3,19 V15 Q3,13 5,13 Z M15,13 H19 Q21,13 21,15 V19 Q21,21 19,21 H15 Q13,21 13,19 V15 Q13,13 15,13 Z",
        ["home"]="M3,11 L12,3 21,11 M5,9 V21 H10 V15 H14 V21 H19 V9",
        ["messages"]="M5,4 H17 Q19,4 19,6 V13 Q19,15 17,15 H11 L7,18 V15 H5 Q3,15 3,13 V6 Q3,4 5,4 Z M7,8 H15 M7,11 H13 M19,9 H20 Q22,9 22,11 V18 Q22,20 20,20 H18 V23 L14,20 H11",
        ["notes"]="M14,3 H6 Q4,3 4,5 V20 Q4,22 6,22 H18 Q20,22 20,20 V9 Z M14,3 V9 H20 M8,13 H16 M8,17 H16",
        ["phone"]="M8,2 H16 Q18,2 18,4 V20 Q18,22 16,22 H8 Q6,22 6,20 V4 Q6,2 8,2 Z M10,18 H14",
        ["photo-style"]="M5,4 H19 Q21,4 21,6 V18 Q21,20 19,20 H5 Q3,20 3,18 V6 Q3,4 5,4 Z M3,16 L8,11 13,16 17,12 21,16 M15,8 A1.5,1.5 0 1 1 12,8 A1.5,1.5 0 1 1 15,8 M7,23 H17",
        ["photos"]="M5,6 H19 Q21,6 21,8 V20 Q21,22 19,22 H5 Q3,22 3,20 V8 Q3,6 5,6 Z M7,6 V3 H18 M3,17 L8,12 14,18 17,15 21,19 M17,10 H17.01",
        ["pin"]="M9,3 H17 M10,3 L10,9 7,12 V14 H19 V12 L16,9 V3 M13,14 V22",
        ["power"]="M12,2 V12 M6,5 A9,9 0 1 0 18,5",
        ["recent"]="M5,7 A9,9 0 1 1 3,14 M3,3 V8 H8 M12,7 V12 L16,14",
        ["search"]="M10.5,3 A7.5,7.5 0 1 1 10.5,18 A7.5,7.5 0 1 1 10.5,3 M16,16 L21,21",
        ["settings"]="M10,3 H14 L14.5,5.2 L16.3,6.3 L18.4,5.8 L20.4,9.2 L18.8,10.8 V13.2 L20.4,14.8 L18.4,18.2 L16.3,17.7 L14.5,18.8 L14,21 H10 L9.5,18.8 L7.7,17.7 L5.6,18.2 L3.6,14.8 L5.2,13.2 V10.8 L3.6,9.2 L5.6,5.8 L7.7,6.3 L9.5,5.2 Z M15.25,12 A3.25,3.25 0 1 1 8.75,12 A3.25,3.25 0 1 1 15.25,12",
        ["slabs"]="M3,6 H5 M11,6 H21 M3,18 H13 M19,18 H21 M8,3 A3,3 0 1 1 8,9 A3,3 0 1 1 8,3 M16,15 A3,3 0 1 1 16,21 A3,3 0 1 1 16,15",
        ["star"]="M12,2.5 L15,8.5 21.5,9.5 17,14 18,21 12,17.5 6,21 7,14 2.5,9.5 9,8.5 Z",
        ["timer"]="M9,2 H15 M12,2 V5 M12,5 A8,8 0 1 1 12,21 A8,8 0 1 1 12,5 M12,9 V13 L15,15 M18,6 L20,4",
        ["transfer"]="M4,3 H12 L16,7 V10 M12,3 V7 H16 M4,3 V21 H5 M9,13 H22 M18,9 L22,13 18,17 M19,19 H7 M10,16 L7,19 10,22",
        ["trash"]="M3,6 H21 M9,6 V3 H15 V6 M6,6 L7,21 H17 L18,6 M10,10 V17 M14,10 V17",
        ["windows"]="M3,17 V5 Q3,3 5,3 H16 Q18,3 18,5 V7 M3,7 H18 M8,9 H20 Q22,9 22,11 V20 Q22,22 20,22 H8 Q6,22 6,20 V11 Q6,9 8,9 Z M6,13 H22"
    };
    private static readonly Dictionary<string,Geometry> geometries=new(StringComparer.Ordinal);
    private static Geometry GeometryFor(string name)
    {
        if(geometries.TryGetValue(name,out var geometry))return geometry;
        geometry=Geometry.Parse(paths[name]);geometry.Freeze();geometries.Add(name,geometry);return geometry;
    }
    private static Pen Outline(Brush ink)=>new(ink,StrokeWidth){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};

    // Keep Border.Background as the ink contract used by theme and rail selection.
    // Rendering directly also avoids an intermediate opacity-mask bitmap.
    private sealed class LineIcon(Geometry geometry):Border
    {
        protected override void OnRender(DrawingContext drawing)
        {
            if(Background==null)return;
            double scale=Math.Min(ActualWidth,ActualHeight)/24;
            if(scale<=0)return;
            drawing.PushTransform(new MatrixTransform(scale,0,0,scale,(ActualWidth-24*scale)/2,(ActualHeight-24*scale)/2));
            drawing.DrawGeometry(null,Outline(Background),geometry);drawing.Pop();
        }
    }
    internal static FrameworkElement Create(string name,double size,Brush? ink=null)
    {
        if(!paths.ContainsKey(name))return Icons.Create(name,size,ink??MayFinderAppearance.Ink);
        var icon=new LineIcon(GeometryFor(name)){Width=size,Height=size,Background=ink??MayFinderAppearance.Ink,IsHitTestVisible=false,Tag="StartLineIcon",UseLayoutRounding=true};
        MayFinderAppearance.Preserve(icon);return icon;
    }
    internal static void Apply(FrameworkElement root,MayFinderAppearance.Palette palette)
    {
        var seen=new HashSet<DependencyObject>();
        void Visit(DependencyObject item)
        {
            if(!seen.Add(item))return;
            if(item is Border {Tag:"StartLineIcon"} icon)icon.Background=palette.Ink;
            if(item is Visual)for(int i=0;i<VisualTreeHelper.GetChildrenCount(item);i++)Visit(VisualTreeHelper.GetChild(item,i));
            foreach(var child in LogicalTreeHelper.GetChildren(item))if(child is DependencyObject next)Visit(next);
        }
        Visit(root);
    }
    internal static Button Button(string name,string label,Action action,MayFinderAppearance.Palette palette,double size=29)
    {
        var button=UI.CaptionButton(label,action);button.Content=Create(name,19,palette.Ink);
        button.Width=button.Height=size;button.MinHeight=0;button.Padding=new(4);button.Margin=new(0);
        button.Background=Brushes.Transparent;button.Tag=new CornerRadius(7);button.ToolTip=Localization.Text(label);
        return button;
    }
    internal static string Tool(string kind)=>kind;
}
