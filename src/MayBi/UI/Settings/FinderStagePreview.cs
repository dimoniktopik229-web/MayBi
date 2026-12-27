using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace MayBi;

// The desktop of the MayFinder page and the small pictures on its tiles. Capsules are built by the same code as on the screen.
internal static partial class PanelSettingPreviewScene
{
    internal sealed class FinderStage
    {
        private readonly FrameworkElement[] rings=new FrameworkElement[2];
        internal void Add(int side,FrameworkElement ring)=>rings[side]=ring;
        internal void Highlight(string? part)
        {
            for(int side=0;side<2;side++)if(rings[side] is {} ring)ring.Visibility=part==(side==0?"left":"right")?Visibility.Visible:Visibility.Hidden;
        }
    }

    internal static FinderStage DrawFinderStage(Canvas canvas,Settings s,Rect island,Action<string> pick)
    {
        var stage=new FinderStage();
        var palette=MayFinderAppearance.For(s);
        var work=new Rect(0,0,canvas.Width,canvas.Height);
        string source=MayFinderSlotSettings.ActiveSource(s);
        bool leftOn=source!="Hidden",rightOn=s.MayFinderRightCapsuleEnabled;
        if(!leftOn)source=MayFinderSlotSettings.Normalize(s.MayFinderLeftSlot) is var kept&&kept!="Hidden"?kept:"Network";
        var left=FinderPreviewLeft(s,work,source,palette);var right=FinderPreviewRight(s,work,palette);
        Size leftSize=Measure(left,work.Size),rightSize=Measure(right,work.Size);
        var positions=MayFinderCapsulePlacement.Place(island,work,leftSize,rightSize);

        // An ordinary window below shows how much room the capsules leave.
        double width=Math.Min(560,canvas.Width*.44),height=Math.Max(120,canvas.Height-150);
        PlaceFinderVisual(canvas,WorkWindow(2,L("Design notes"),width,height),new((canvas.Width-width)/2,canvas.Height-height+26),1);

        Side(0,"left",left,positions.Traffic,leftSize,leftOn);
        Side(1,"right",right,positions.Tools,rightSize,rightOn);
        var display=CardDisplay(canvas);
        var pins=FinderPreviewPins(s,display,[display]);
        var rail=pins.Where(pin=>!s.MayFinderMonitoringPositions.ContainsKey(pin.Id)).Aggregate(Rect.Empty,(area,pin)=>Rect.Union(area,pin.Bounds));
        if(s.MayFinderMonitoringJoined&&!rail.IsEmpty)
        {
            var glass=MayFinderEdgeMonitoring.JoinedRailSurface(s);glass.Width=rail.Width;glass.Height=rail.Height;
            AutomationProperties.SetAutomationId(glass,"finder-stage-backdrop");CardPart(canvas,glass,rail.TopLeft,"MayFinder");
        }
        foreach(var pin in pins)CardPart(canvas,ExamplePin(s,pin.Id),pin.Bounds.TopLeft,"MayFinder");
        return stage;

        void Side(int index,string id,FrameworkElement capsule,Point at,Size size,bool on)
        {
            if(on){AutomationProperties.SetAutomationId(capsule,"finder-stage:"+id);PlaceFinderVisual(canvas,capsule,at,1);}
            else
            {
                // The outline runs past the top edge, so a switched-off capsule still hangs from the frame.
                PlaceFinderVisual(canvas,CardScene.Dashed(size.Width,size.Height+18,16),new(at.X,at.Y-18),1);
                var off=UI.Text(L("Off"),13,Brushes.White);off.FontWeight=FontWeights.SemiBold;off.Width=size.Width;off.TextAlignment=TextAlignment.Center;off.IsHitTestVisible=false;
                off.Effect=new DropShadowEffect{BlurRadius=6,ShadowDepth=0,Opacity=.8};
                PlaceFinderVisual(canvas,off,new(at.X,at.Y+(size.Height-18)/2),1);
            }
            var ring=new Rectangle{Width=size.Width+8,Height=size.Height+22,RadiusX=20,RadiusY=20,Stroke=SettingsTheme.NeutralAccent,StrokeThickness=2.4,IsHitTestVisible=false,Visibility=Visibility.Hidden};
            stage.Add(index,ring);PlaceFinderVisual(canvas,ring,new(at.X-4,at.Y-18),1);
            var target=new Border{Width=size.Width,Height=size.Height+8,Background=Brushes.Transparent,Cursor=System.Windows.Input.Cursors.Hand,Tag="MayFinderPreserve"};
            AutomationProperties.SetAutomationId(target,"finder-stage-target:"+id);
            target.MouseEnter+=(_,_)=>ring.Visibility=Visibility.Visible;target.MouseLeave+=(_,_)=>ring.Visibility=Visibility.Hidden;
            target.MouseLeftButtonUp+=(_,args)=>{args.Handled=true;pick(id);};
            PlaceFinderVisual(canvas,target,at,1);
        }
    }

    // A capsule hanging from the top edge of a small desktop.
    private static Border FinderArt(double height,FrameworkElement capsule,double scale)
    {
        capsule.HorizontalAlignment=HorizontalAlignment.Center;capsule.VerticalAlignment=VerticalAlignment.Top;capsule.LayoutTransform=new ScaleTransform(scale,scale);
        return new Border{Child=new Grid{Children={capsule}},Height=height,ClipToBounds=true,CornerRadius=new(12,12,0,0),Background=PanelPreviewBackdrop,IsHitTestVisible=false};
    }

    private static Settings FinderSample(Settings s)
    {
        var copy=PreferenceReset.CloneOf(s);
        copy.MayFinderLeftCapsuleWidth=copy.MayFinderLeftCapsuleHeight=copy.MayFinderRightCapsuleWidth=copy.MayFinderRightCapsuleHeight=0;
        return copy;
    }

    internal static Border FinderLook(Settings s,string style)
    {
        // "Like Windows" takes the colour of the Windows theme, so on a light one the real capsule would repeat
        // the white tile. Mockup v3-10 tells it apart as a plain panel with square corners.
        if(style=="System")return FinderArt(92,WindowsLookArt(),.86);
        var copy=FinderSample(s);copy.MayFinderStyle=style;copy.MayFinderRightIcons=MayFinderRightIcons.Default;
        return FinderArt(92,FinderPreviewRight(copy,new(0,0,900,500),MayFinderAppearance.For(copy)),.86);
    }

    private static Border WindowsLookArt()
    {
        var ink=Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White;
        var words=UI.Text("EN",13,ink);words.FontWeight=FontWeights.SemiBold;words.VerticalAlignment=VerticalAlignment.Center;
        var row=new StackPanel{Orientation=Orientation.Horizontal,Children={words}};
        foreach(var icon in new[]{new System.Windows.Shapes.Path{Data=Geometry.Parse(HideArt.Wifi),Fill=ink,Width=15,Height=15,Stretch=Stretch.Uniform},(FrameworkElement)Icons.Create("volume",15,ink)}){icon.Margin=new(14,0,0,0);icon.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(icon);}
        return new Border{Child=row,Padding=new(24,10,24,10),CornerRadius=new(0,0,4,4),BorderThickness=new(1),BorderBrush=UI.Brush("#2EFFFFFF"),
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#F4202226")};
    }

    internal static Border FinderSource(Settings s,string source)
    {
        var copy=FinderSample(s);var palette=MayFinderAppearance.For(copy);
        // Mockup v3-10 draws what each of the six everyday choices holds; the rarer ones show their real capsule.
        return FinderArt(92,FinderSourceArt(source,palette)??FinderPreviewLeft(copy,new(0,0,900,500),source,palette),1);
    }

    private static FrameworkElement? FinderSourceArt(string source,MayFinderAppearance.Palette palette)
    {
        bool contrast=Accessibility.HighContrast;
        var ink=palette.Ink;
        Brush Hue(string color)=>contrast?SystemColors.WindowTextBrush:UI.Brush(color);
        TextBlock Words(string text){var words=UI.Text(text,11.5,ink);words.FontWeight=FontWeights.SemiBold;words.VerticalAlignment=VerticalAlignment.Center;words.TextWrapping=TextWrapping.NoWrap;return words;}
        var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        void Add(FrameworkElement part){part.VerticalAlignment=VerticalAlignment.Center;if(row.Children.Count>0)part.Margin=new(8,0,0,0);row.Children.Add(part);}
        switch(source)
        {
            case "Network":
                StackPanel Line(string arrow,string color,string speed)
                {
                    var mark=Words(arrow);mark.Foreground=Hue(color);mark.Margin=new(0,0,4,0);
                    return new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Children={mark,Words(L(speed))}};
                }
                Add(new StackPanel{Children={Line("↓","#6AD1E3","646 KB/s¦art"),Line("↑","#FFAB7A","318 KB/s¦art")}});
                break;
            case "Volume":
                Add(Icons.Create("volume",16,ink));
                Add(new Grid{Width=40,Height=5,Children=
                {
                    new Border{CornerRadius=new(3),Background=ink,Opacity=.2},
                    new Border{Width=26,CornerRadius=new(3),Background=ink,HorizontalAlignment=HorizontalAlignment.Left}
                }});
                Add(Words("65"));
                break;
            case "Media":
                Add(new Border{Width=24,Height=24,CornerRadius=new(6),Background=new LinearGradientBrush(Color.FromRgb(255,122,138),Color.FromRgb(122,91,214),45)});
                var wave=new StackPanel{Orientation=Orientation.Horizontal,Height=22};
                foreach(double height in new double[]{8,16,11,20,12,7})
                    wave.Children.Add(new Rectangle{Width=3,Height=height,RadiusX=2,RadiusY=2,Margin=new(0,0,3,0),Fill=contrast?SystemColors.WindowTextBrush:SettingsTheme.NeutralAccent,VerticalAlignment=VerticalAlignment.Center});
                Add(wave);
                break;
            case "Timer":
                Add(new Grid{Width=22,Height=22,Children=
                {
                    new Ellipse{Width=21,Height=21,Stroke=ink,StrokeThickness=3,Opacity=.2},
                    new System.Windows.Shapes.Path{Data=Geometry.Parse("M 11,2 A 9,9 0 1 1 2.4,13.7"),Stroke=contrast?SystemColors.WindowTextBrush:SettingsTheme.NeutralAccent,StrokeThickness=3,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round}
                }});
                Add(Words("04:12"));
                break;
            case "Weather":
                var sun=new Ellipse{Width=18,Height=18,Fill=Hue("#FFC665")};
                if(!contrast)sun.Effect=new DropShadowEffect{Color=Color.FromRgb(255,198,101),BlurRadius=8,ShadowDepth=0,Opacity=.6};
                Add(sun);Add(Words("22°"));
                break;
            case "Battery":
                Add(new Border{Width=28,Height=14,CornerRadius=new(4),BorderBrush=ink,BorderThickness=new(1.5),Padding=new(1.5),
                    Child=new Border{Width=17,CornerRadius=new(2),Background=Hue("#5BE07F"),HorizontalAlignment=HorizontalAlignment.Left}});
                Add(Words("74 %"));
                break;
            default:return null;
        }
        var plate=new Border{Width=104,Height=44,CornerRadius=new(0,0,16,16),Background=palette.Capsule,Child=row};
        if(!contrast)plate.Effect=new DropShadowEffect{BlurRadius=16,ShadowDepth=8,Direction=270,Opacity=.45};
        System.Windows.Documents.TextElement.SetFontFamily(plate,IslandMockupStyle.Font);
        return plate;
    }

    internal static Border FinderOurs(Settings s)
    {
        var copy=FinderSample(s);var palette=MayFinderAppearance.For(copy);var work=new Rect(0,0,900,300);
        var row=new Canvas{Width=640,Height=200};
        var left=FinderPreviewLeft(copy,work,"Network",palette);var right=FinderPreviewRight(copy,work,palette);
        Size leftSize=Measure(left,work.Size),rightSize=Measure(right,work.Size);
        var island=new Path{Data=IslandGeometry.Create(200,34,16,true),Fill=UI.Brush("#0B0C0F")};
        PlaceFinderVisual(row,left,new(196-leftSize.Width,0),1);PlaceFinderVisual(row,island,new(220,0),1);PlaceFinderVisual(row,right,new(444,0),1);
        PlaceFinderVisual(row,WorkWindow(2,L("Design notes"),420,170),new(110,72),1);
        return FinderArt(116,row,.56);
    }

    internal static Border FinderNext()
    {
        var plan=new Canvas{Width=300,Height=116};
        PlaceFinderVisual(plan,CardScene.Dashed(260,20,10),new(20,10),1);PlaceFinderVisual(plan,CardScene.Dashed(112,54,10),new(32,42),1);PlaceFinderVisual(plan,CardScene.Dashed(112,54,10),new(156,42),1);
        var words=UI.Text(L("In progress¦finder"),12.5,UI.Brush("#33190D"));words.FontWeight=FontWeights.SemiBold;
        var chip=new Border{Child=words,Background=SettingsTheme.NeutralAccent,CornerRadius=new(13),Padding=new(16,5,16,6),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        var art=FinderArt(116,plan,1);
        ((Grid)art.Child).Children.Insert(0,new Border{Background=UI.Brush("#8C0A0E14")});
        // Only the picture waits: the badge on it stays bright, as in the mockup.
        ((Grid)art.Child).Children.Add(chip);
        return art;
    }
}
