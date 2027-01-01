using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

internal static partial class PanelSettingPreviewScene
{
    // The strip over the preview desktop, drawn by the same class as on the screen.
    private static void DrawStripStage(Canvas canvas,Settings s,Rect island)
    {
        double width=Math.Min(560,canvas.Width*.44),height=Math.Max(120,canvas.Height-150);
        PlaceFinderVisual(canvas,WorkWindow(2,L("Design notes"),width,height),new((canvas.Width-width)/2,canvas.Height-height+26),1);
        foreach(var (side,at) in StripSides(canvas,s,island))PlaceFinderVisual(canvas,side,at,1);
    }
    private static (FrameworkElement Side,Point At)[] StripSides(Canvas canvas,Settings s,Rect island)
    {
        var palette=MayFinderAppearance.For(s);var look=MayFinderLayout.Look(s);double middle=island.X+island.Width/2;
        var notch=new StripIsland(island.Width,island.Height,s.Radius,s.Preset=="Mac"&&s.DockEdge=="Top"&&!s.AlwaysTucked);
        return new[]{true,false}.Select(left=>
        {
            double span=left?middle:canvas.Width-middle;
            var strip=StripSample(s,palette,left,new(s.MayFinderLayout,span,look.Height,notch,false,!s.MayFinderWingsGrow));
            AutomationProperties.SetAutomationId(strip.Surface,left?"finder-stage:left":"finder-stage:right");
            return((FrameworkElement)strip.Surface,new Point(left?0:middle,island.Y));
        }).ToArray();
    }
    internal static MayFinderStrip StripSample(Settings s,MayFinderAppearance.Palette palette,bool left,StripPlace place,StripBackdrop? behind=null)
    {
        var strip=new MayFinderStrip(left,palette.Surface,palette.Line,s.MayFinderStyle=="Glass"&&!Accessibility.HighContrast){Surface={IsHitTestVisible=false}};
        var faces=new MayFinderStrip.Faces();
        strip.Show(MayFinderLayout.Side(s,left).Select(id=>strip.Make(id,s,faces)));
        faces.Network.Show("646 "+Localization.Text("KB/s"));faces.Program.Name.Text=Localization.Text("Photos¦sample");
        faces.Program.Icon.Child=new Border{CornerRadius=new(4),Background=new LinearGradientBrush(Color.FromRgb(255,143,180),Color.FromRgb(207,60,116),60)};
        faces.Unread.Visibility=Visibility.Visible;
        strip.Arrange(place,false);
        strip.Clear(MayFinderLayout.Look(s).Transparency/100d,behind??new(.38,.12),palette.Style);
        return strip;
    }

    // The small pictures of the four styles, as on the approved prototype.
    internal static Border FinderLayoutArt(Settings s,string layout)
    {
        const double w=200,h=92;
        double clear=layout==MayFinderLayout.Capsules?s.MayFinderCapsuleTransparency/100d:(s.MayFinderStrips.TryGetValue(layout,out var look)?look:MayFinderLayout.Usual(layout)).Transparency/100d;
        var plan=new Canvas{Width=w,Height=h,ClipToBounds=true};
        Brush Fill(double strength)=>Accessibility.HighContrast?SystemColors.WindowTextBrush:new SolidColorBrush(Color.FromArgb((byte)(230*strength),16,18,23));
        void Hang(double x,double width,double height,double radius,double strength)=>Put(new Rectangle{Width=w*width,Height=height+12,RadiusX=radius,RadiusY=radius,Fill=Fill(strength)},w*x,-12);
        void Put(FrameworkElement part,double x,double y){Canvas.SetLeft(part,x);Canvas.SetTop(part,y);plan.Children.Add(part);}
        void Dots(double middle,params double[] at)
        {
            foreach(double x in at)Put(new Rectangle{Width=7,Height=3,RadiusX=1.5,RadiusY=1.5,Fill=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#E6FFFFFF")},w*x-3.5,middle-1.5);
        }
        switch(layout)
        {
            case MayFinderLayout.Line:Hang(-.1,1.2,12,0,1-clear);Dots(6,.05,.12,.19,.81,.88,.95);break;
            case MayFinderLayout.Wings:Hang(.2,.6,18,7,1-clear);Dots(9,.25,.32,.68,.75);break;
            case MayFinderLayout.Plates:
                foreach(double x in new[]{.03,.74})Put(new Rectangle{Width=w*.23,Height=13,RadiusX=6.5,RadiusY=6.5,Fill=Fill(1-clear)},w*x,5);
                Dots(11.5,.08,.145,.21,.79,.855,.92);break;
            default:Hang(.12,.19,16,7,1-clear);Hang(.69,.2,16,7,1-clear);Dots(8,.18,.25,.75,.83);break;
        }
        Hang(.39,.22,18,7,1);
        // The card is wider or narrower than the plan: the picture always fills it from the top.
        var fit=new Viewbox{Child=plan,Stretch=Stretch.UniformToFill,VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Center};
        return new Border{Child=new Grid{Children={fit}},Height=h,ClipToBounds=true,CornerRadius=new(12,12,0,0),Background=PanelPreviewBackdrop,IsHitTestVisible=false};
    }
}
