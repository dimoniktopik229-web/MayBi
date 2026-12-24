using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// The small picture before a value on the closed island and in the capsule beside it: a line icon for most kinds,
// a filled battery, two load rings, a cover, the weather or the red recording dot.
internal static class ContentSymbol
{
    internal static string Glyph(Settings? settings,MayBiActivity activity)
    {
        if(activity.Icon.Contains(':'))return activity.Icon;
        string icon=FunctionIconCatalog.Activity(settings,activity.Id,activity.Icon);
        return icon==activity.Icon&&!Accessibility.HighContrast&&MayBiActivityRegistry.Kind(activity.Id)=="record"?"record-dot":icon;
    }
    // The rings carry their own percentages, so the value is not repeated next to them.
    internal static bool HoldsValue(string glyph)=>glyph.StartsWith("load:",StringComparison.Ordinal);
    private static readonly Brush power=UI.Brush("#FF9B8F"),planned=UI.Brush("#A9C9FF"),microphone=UI.Brush("#FFAE73");
    // Shutdown, events and the microphone have a tint; it is only for light ink on a dark surface.
    internal static Brush Tint(string kind,Brush ink)
    {
        if(Accessibility.HighContrast||ink is not SolidColorBrush solid||ThemeInk.Luminance(solid.Color)<.5)return ink;
        return kind switch{"power"=>power,"event"=>planned,"mic"=>microphone,_=>ink};
    }
    internal static FrameworkElement Create(string glyph,double size,Brush ink,double numbers=13)
    {
        if(glyph==CapsuleRing.Glyph)return new CapsuleRing();
        if(glyph=="record-dot")return new Border{Width=15,Height=15,CornerRadius=new(7.5),Background=UI.Brush("#33FF6B62"),Child=new Ellipse{Width=9,Height=9,Fill=UI.Brush("#FF6B62")}};
        string[] parts=glyph.Split(':');
        switch(parts[0])
        {
            case "weather" when parts.Length==3:
                return new WeatherArtwork{Width=18,Height=15,Code=Number(parts[1]),Day=parts[2]=="1",DecorativeMotion=false};
            case "media":
                return App.Current?.Media.Artwork is {} cover?new Border{Width=16,Height=16,CornerRadius=new(4),Background=new ImageBrush(cover){Stretch=Stretch.UniformToFill}}:Icons.Create("music",size,ink);
            case "battery" when parts.Length==2:return Battery(Number(parts[1]),ink);
            case "load" when parts.Length==3:
                var pair=new StackPanel{Orientation=Orientation.Horizontal};
                pair.Children.Add(Ring(Number(parts[1]),ink));pair.Children.Add(Share(parts[1],ink,10,numbers));
                pair.Children.Add(Ring(Number(parts[2]),ink));pair.Children.Add(Share(parts[2],ink,0,numbers));
                return pair;
            default:return Icons.Create(glyph,size,ink);
        }
    }
    private static int Number(string text)=>int.TryParse(text,NumberStyles.Integer,CultureInfo.InvariantCulture,out int value)?value:0;
    private static TextBlock Share(string value,Brush ink,double gap,double size)
    {
        var text=UI.Text(Localization.Format("{0:0}%",Number(value)),size,ink);text.FontWeight=FontWeights.SemiBold;text.VerticalAlignment=VerticalAlignment.Center;text.Margin=new(6,0,gap,0);text.TextWrapping=TextWrapping.NoWrap;
        TextOptions.SetTextFormattingMode(text,TextFormattingMode.Ideal);TextOptions.SetTextRenderingMode(text,TextRenderingMode.Grayscale);
        System.Windows.Documents.Typography.SetNumeralAlignment(text,FontNumeralAlignment.Tabular);return text;
    }
    private static FrameworkElement Battery(int percent,Brush ink)
    {
        var body=new Grid{Width=20,Height=11};
        body.Children.Add(new Rectangle{Width=17,Height=11,RadiusX=3.5,RadiusY=3.5,Stroke=ink,StrokeThickness=1.3,Opacity=.75,HorizontalAlignment=HorizontalAlignment.Left});
        body.Children.Add(new Rectangle{Width=1.6,Height=4,RadiusX=.8,RadiusY=.8,Fill=ink,Opacity=.75,HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,0,.6,0)});
        body.Children.Add(new Rectangle{Width=Math.Max(1.5,12.4*Math.Clamp(percent,0,100)/100d),Height=6.4,RadiusX=1.6,RadiusY=1.6,Fill=ink,HorizontalAlignment=HorizontalAlignment.Left,Margin=new(2.3,0,0,0)});
        return body;
    }
    private static FrameworkElement Ring(int percent,Brush ink)
    {
        const double size=14,line=2.2,radius=(size-line)/2;double share=Math.Clamp(percent,0,100)/100d;
        var ring=new Grid{Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};
        ring.Children.Add(new Ellipse{Stroke=ink,StrokeThickness=line,Opacity=.22});
        if(share>=.995)ring.Children.Add(new Ellipse{Stroke=ink,StrokeThickness=line});
        else if(share>0)
        {
            double angle=share*Math.PI*2-Math.PI/2,center=size/2;var arc=new StreamGeometry();
            using(var context=arc.Open())
            {
                context.BeginFigure(new Point(center,center-radius),false,false);
                context.ArcTo(new Point(center+radius*Math.Cos(angle),center+radius*Math.Sin(angle)),new Size(radius,radius),0,share>.5,SweepDirection.Clockwise,true,false);
            }
            arc.Freeze();
            ring.Children.Add(new Path{Data=arc,Stroke=ink,StrokeThickness=line,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
        }
        return ring;
    }
}
