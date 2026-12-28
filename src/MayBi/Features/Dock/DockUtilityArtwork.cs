using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Original beveled graphite-and-silver symbols. Only utility artwork is
// generated here; installed applications retain their own cleaned icon pixels.
internal static class DockUtilityArtwork
{
    internal const string WhiteStart="utility:start-white",OpenSearch="utility:search-open";
    // The Start icon of the dock follows the white icon; the other styles keep Spark here.
    internal static string Face(string id,Settings settings)=>id=="utility:start"&&settings.StartMenuIconStyle=="WindowsWhite"?WhiteStart:id;
    internal static FrameworkElement Create(string id,double size,bool sampleFull=false)
    {
        if(!Accessibility.HighContrast && PreviewArtwork.DockIcon(id,sampleFull) is ImageSource artwork)
        {
            var generated=new Image{Source=artwork,Width=size,Height=size,Stretch=Stretch.Uniform,IsHitTestVisible=false};
            RenderOptions.SetBitmapScalingMode(generated,BitmapScalingMode.HighQuality);
            return generated;
        }
        Brush ink=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#F2F3F3");
        Brush silver=Accessibility.HighContrast?ink:new LinearGradientBrush(Color.FromRgb(247,248,248),Color.FromRgb(143,149,153),90);
        Brush dark=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#B72C2C2C");
        Brush shade=Accessibility.HighContrast?SystemColors.WindowBrush:new LinearGradientBrush(Color.FromArgb(208,94,96,97),Color.FromArgb(204,27,28,29),90);
        var group=new DrawingGroup();
        group.Children.Add(new GeometryDrawing(Brushes.Transparent,null,new RectangleGeometry(new Rect(0,0,32,32))));
        void Shape(string path,Brush? fill,Brush? stroke,double width=1.45)
        {var pen=stroke==null?null:new Pen(stroke,width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};group.Children.Add(new GeometryDrawing(fill,pen,Geometry.Parse(path)));}
        switch(id)
        {
            case "utility:library":
                Shape("M4,7 Q4,4 7,4 L22,4 Q25,4 25,7 L25,22 7,22 Q4,22 4,19 Z",shade,null);
                Shape("M8,9 Q8,6 11,6 L27,6 Q30,6 30,9 L30,26 Q30,29 27,29 L11,29 Q8,29 8,26 Z",silver,null);
                Shape("M12,10 L18,10 18,16 12,16 Z M21,10 L26,10 26,16 21,16 Z M12,19 L18,19 18,25 12,25 Z M21,19 L26,19 26,25 21,25 Z",dark,null);
                break;
            case "utility:recycle":
                Shape("M6,10 L8.8,27 Q9,29 12,29 L20,29 Q23,29 23.2,27 L26,10 Z",shade,ink,.65);
                Shape("M7,7 Q7,5 10,5 L22,5 Q25,5 25,7 L27,8 Q28,10 26,11 L6,11 Q4,10 5,8 Z",silver,null);
                Shape("M13,5 L13,3 Q16,2 19,3 L19,5 M12,15 L13,24 M20,15 L19,24",null,ink,1.25);
                break;
            case "utility:start":
                // Spark, the same face as on the island.
                group.Children.Clear();group.Children.Add(CornerStartSpark.Head());break;
            case WhiteStart:
                for(int pane=0;pane<4;pane++)group.Children.Add(new GeometryDrawing(MayFinderAppearance.Ink,null,new RectangleGeometry(new Rect(7.6+pane%2*8.9,7.6+pane/2*8.9,7.9,7.9),1.1,1.1)));
                break;
            case "utility:search" or OpenSearch:
                Shape("M14.6,7.6 A7,7 0 1 1 14.59,7.6 M19.8,19.8 L24.6,24.6",null,id==OpenSearch?StartCards.AccentInk(MayFinderAppearance.Live):MayFinderAppearance.Ink,1.9);break;
            case "utility:add":
                Shape("M16,3 A13,13 0 1 1 15.99,3",shade,null);
                Shape("M16,9 L16,23 M9,16 L23,16",null,silver,3);break;
            default:
                Shape("M5,5 Q5,3 8,3 L24,3 Q27,3 27,5 L27,27 Q27,29 24,29 L8,29 Q5,29 5,27 Z",shade,null);
                Shape("M9,10 L23,10 M9,16 L23,16 M9,22 L23,22",null,silver,1.7);
                Shape("M13,7 L16,7 16,13 13,13 Z M19,13 L22,13 22,19 19,19 Z M11,19 L14,19 14,25 11,25 Z",ink,null);break;
        }
        if(group.CanFreeze)group.Freeze();var image=new DrawingImage(group);image.Freeze();
        return new Image{Source=image,Width=size*.92,Height=size*.92,Stretch=Stretch.Uniform,IsHitTestVisible=false};
    }
}
