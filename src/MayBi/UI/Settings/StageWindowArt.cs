using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// Dark sample windows and the pictures of the MayStage page. The thumbnails are the stage's own cards.
internal static partial class PanelSettingPreviewScene
{
    private static Brush Paper(byte alpha)=>new SolidColorBrush(Color.FromArgb(alpha,255,255,255));

    // An ordinary dark window: title bar with the program's icon, then content that suits the program.
    private static FrameworkElement WorkWindow(int app,string title,double width,double height)
    {
        // While the card is still being measured the window may get no room at all.
        width=Math.Max(60,width);height=Math.Max(40,height);
        var body=new Canvas{ClipToBounds=true};
        void Line(double x,double y,double length,double thick=6,byte alpha=44)=>Box(body,new(x,y,Math.Max(1,length),thick),Paper(alpha),null,thick/2);
        double inner=height-34;
        if(app is 0 or 3)
        {
            Box(body,new(0,0,width*.26,inner),Paper(10),null,0);
            for(int row=0;row<4;row++)Line(16,20+row*24,width*.15,6,(byte)(row==0?110:44));
            for(int row=0;22+row*30<inner-16;row++)
            {
                Box(body,new(width*.31,15+row*30,18,18),UI.Brush(row%3==1?"#6B9BD8":row%3==2?"#8974CC":"#E7A852"),null,5);
                Line(width*.31+30,21+row*30,width*(.24+row%3*.08));Line(width*.84,21+row*30,width*.09,6,26);
            }
        }
        else if(app==1)
        {
            Box(body,new(14,12,width-28,24),Paper(16),null,12);
            double picture=Math.Min(inner*.42,width*.34);
            body.Children.Add(Placed(new Rectangle{Width=width-width*.28,Height=picture,RadiusX=8,RadiusY=8,Fill=new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill},Opacity=.85},width*.14,52));
            for(int row=0;70+picture+row*20<inner-10;row++)Line(width*.14,70+picture+row*20,width*(row%4==3?.38:.72-row%2*.06),row==0?9:6,(byte)(row==0?120:44));
        }
        else
        {
            Line(22,22,width*.42,9,120);
            for(int row=0;50+row*20<inner-10;row++)Line(22,50+row*20,width*(.78-row%3*.13));
        }
        var name=UI.Text(title,12.5,Paper(230));name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;name.VerticalAlignment=VerticalAlignment.Center;name.FontWeight=FontWeights.SemiBold;
        var icon=new Image{Width=16,Height=16,Source=PanelSampleIcon(app),Margin=new(12,0,9,0)};
        var buttons=new Path{Data=Geometry.Parse("M0,5 H9 M23,.5 H32 V9.5 H23Z M46,.5 L55,9.5 M55,.5 L46,9.5"),Stroke=Paper(150),StrokeThickness=1.1,VerticalAlignment=VerticalAlignment.Center,Margin=new(10,0,14,0)};
        DockPanel.SetDock(icon,Dock.Left);DockPanel.SetDock(buttons,Dock.Right);
        var bar=new Border{Height=34,Background=Paper(12),Child=new DockPanel{Children={icon,buttons,name}}};
        DockPanel.SetDock(bar,Dock.Top);
        return new Border{Width=width,Height=height,CornerRadius=new(9),Background=UI.Brush("#1F2127"),BorderBrush=Paper(38),BorderThickness=new(1),ClipToBounds=true,IsHitTestVisible=false,
            Child=new DockPanel{Children={bar,body}}};
    }

    private static FrameworkElement Placed(FrameworkElement part,double x,double y){Canvas.SetLeft(part,x);Canvas.SetTop(part,y);return part;}

    private static Border StageArt(params (FrameworkElement Part,double X,double Y)[] parts)
    {
        var scene=new Canvas{Width=300,Height=112,HorizontalAlignment=HorizontalAlignment.Center};
        foreach(var (part,x,y) in parts)scene.Children.Add(Placed(part,x,y));
        return new Border{Child=scene,Height=112,ClipToBounds=true,CornerRadius=new(12,12,0,0),Background=PanelPreviewBackdrop,IsHitTestVisible=false};
    }

    // A whole card drawn smaller, so that its badge and title shrink with it and nothing is cut off.
    private static FrameworkElement Small(FrameworkElement card)=>new Viewbox{Width=66,Height=45,Child=card};

    // Mockup mk14-09 draws a window as a quiet card: a colour dot, its name and a few lines.
    private static readonly string[] SketchDots=["#2F80D8","#4D63D0","#D89A2B"];
    private static FrameworkElement SketchWindow(int kind,string? title,double width,double height,bool outlined=false)
    {
        width=Math.Max(40,width);height=Math.Max(28,height);
        bool small=height<60;double bar=small?11:27,dot=small?4:8,line=small?3:6,inset=small?6:13;
        var body=new Canvas{Width=width,Height=height,ClipToBounds=true,Clip=new RectangleGeometry(new(0,0,width,height),small?6:11,small?6:11)};
        Box(body,new(0,0,width,bar),Paper(14),null,0);
        Box(body,new(inset,(bar-dot)/2,dot,dot),UI.Brush(SketchDots[Math.Abs(kind)%SketchDots.Length]),null,dot/2);
        if(title!=null)
        {
            var name=UI.Text(title,11.5,Paper(230));name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;
            name.Width=Math.Max(1,width-inset*2-dot-7);
            body.Children.Add(Placed(name,inset+dot+7,bar/2-8));
        }
        for(int row=0;row<3&&bar+line*(2+row*2.6)<height-line;row++)
            Box(body,new(inset,bar+line*(1.4+row*2.6),Math.Max(1,(width-inset*2)*(row==0?.68:row==1?.96:.82)),line),Paper(44),null,line/2);
        return new Border{Width=width,Height=height,CornerRadius=new(small?6:11),Background=UI.Brush("#1F2127"),IsHitTestVisible=false,
            Child=new Grid{Children={body,new Border{CornerRadius=new(small?6:11),BorderBrush=outlined?SettingsTheme.NeutralAccent:Paper(38),BorderThickness=new(outlined?2:1)}}}};
    }

    internal static Border StageOpenWindows(IMayDockSurfaceSettings surface,Settings shared)
        =>StageArt((SketchWindow(0,null,54,35,true),52,13),(SketchWindow(1,null,54,35,true),52,54),
            (SketchWindow(0,L("Browser¦stage"),134,82),122,13));

    internal static Border StageMinimizedWindow(IMayDockSurfaceSettings surface,Settings shared)
    {
        var icons=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(string color in new[]{"#2F80D8","#D89A2B","#22A55A"})icons.Children.Add(new Border{Width=14,Height=14,CornerRadius=new(4),Background=UI.Brush(color),Margin=new(3,0,3,0)});
        var bar=new Border{Child=icons,Padding=new(5,4,5,4),CornerRadius=new(9),Background=UI.Brush("#E016181D"),BorderBrush=Paper(38),BorderThickness=new(1)};
        var way=new Path{Data=Geometry.Parse("M112,87 C98,84 86,72 85,56"),Stroke=SettingsTheme.NeutralAccent,StrokeThickness=1.6,StrokeDashArray=new(){2.5,2.2},
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
        var tip=new Path{Data=Geometry.Parse("M80.5,61 L85,55.500 L90,60.500"),Stroke=SettingsTheme.NeutralAccent,StrokeThickness=1.6,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round};
        return StageArt((SketchWindow(2,null,60,40,true),57,13),(way,0,0),(tip,0,0),(bar,112,76));
    }

    // Mockup mk14-09: one plain card per style, so that glass, shadow and frame are told apart at a glance.
    internal static Border StageCardStyle(string style)
    {
        var card=new Border{Width=100,Height=60,CornerRadius=new(8),
            Background=style=="Glass"?Paper(58):UI.Brush(style=="Soft"?"#2A2D38":"#1F2127"),
            BorderBrush=style=="Framed"?Paper(196):Paper(110),BorderThickness=new(style=="Framed"?3:style=="Glass"?1:0)};
        if(style=="Soft")card.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=22,ShadowDepth=7,Direction=270,Opacity=.6,Color=Colors.Black};
        var art=StageArt((card,100,26));
        art.Background=new RadialGradientBrush((Color)ColorConverter.ConvertFromString("#4A4E66"),(Color)ColorConverter.ConvertFromString("#1C1E27")){RadiusX=.7,RadiusY=1,Center=new(.5,.3),GradientOrigin=new(.5,.3)};
        return art;
    }
}
