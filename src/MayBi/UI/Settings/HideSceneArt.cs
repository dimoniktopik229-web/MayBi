using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Small pictures for "Forced hiding": what is on the screen when MayBi leaves, and which alerts still come.
internal static class HideSceneArt
{
    private static Brush Ink(string value)=>UI.Brush(value);
    private static Brush Down(params (string Color,double At)[] stops)
    {
        var brush=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=new(0,1)};
        foreach(var (color,at) in stops)brush.GradientStops.Add(new((Color)ColorConverter.ConvertFromString(color),at));
        brush.Freeze();return brush;
    }
    private static void Shape(DrawingGroup scene,string path,Brush fill)=>scene.Children.Add(new GeometryDrawing(fill,null,Geometry.Parse(path)));
    private static void Box(DrawingGroup scene,double x,double y,double width,double height,double radius,Brush fill)
        =>scene.Children.Add(new GeometryDrawing(fill,null,new RectangleGeometry(new Rect(x,y,width,height),radius,radius)));
    private static void Dot(DrawingGroup scene,double x,double y,double radius,Brush fill)
        =>scene.Children.Add(new GeometryDrawing(fill,null,new EllipseGeometry(new Point(x,y),radius,radius)));

    // A road at sunset with a player line under it: 320 × 180.
    private static DrawingGroup FilmScene(bool bars,double play)
    {
        var scene=new DrawingGroup{ClipGeometry=new RectangleGeometry(new Rect(0,0,320,180))};
        Box(scene,0,0,320,180,0,Down(("#2B1B4D",0),("#B14A6B",.45),("#FFA65C",.75)));
        var glow=new RadialGradientBrush();
        glow.GradientStops.Add(new((Color)ColorConverter.ConvertFromString("#FFF3CF"),0));
        glow.GradientStops.Add(new((Color)ColorConverter.ConvertFromString("#FFD27D"),.35));
        glow.GradientStops.Add(new((Color)ColorConverter.ConvertFromString("#00FFB25C"),1));
        glow.Freeze();
        Dot(scene,160,104,46,glow);
        Shape(scene,"M0,112 L38,86 L68,104 L104,70 L138,104 L160,94 L190,110 L224,80 L264,110 L288,94 L320,114 L320,180 L0,180 Z",Ink("#5D2A55"));
        Shape(scene,"M0,128 L60,116 L114,126 L160,120 L220,126 L270,116 L320,126 L320,180 L0,180 Z",Ink("#2F1838"));
        Shape(scene,"M152,122 L168,122 L238,180 L82,180 Z",Ink("#1A0F22"));
        Shape(scene,"M159,126 L161,126 L162,134 L158,134 Z M157,140 L163,140 L165,152 L155,152 Z M154,160 L166,160 L170,180 L150,180 Z",Ink("#FFCF8A"));
        if(bars){Box(scene,0,0,320,16,0,Brushes.Black);Box(scene,0,164,320,16,0,Brushes.Black);}
        Box(scene,20,152,280,4,2,Ink("#55FFFFFF"));Box(scene,20,152,128,4,2,Brushes.White);Dot(scene,148,154,5,Brushes.White);
        scene.Children.Add(new GeometryDrawing(Ink("#A0000000"),new Pen(Ink("#B0FFFFFF"),1.4*play),new EllipseGeometry(new Point(160,90),16*play,16*play)));
        double p=play;
        var mark=new StreamGeometry();
        using(var draw=mark.Open()){draw.BeginFigure(new(160-3.6*p,90-6.4*p),true,true);draw.LineTo(new(160-3.6*p,90+6.4*p),true,false);draw.LineTo(new(160+7*p,90),true,false);}
        mark.Freeze();scene.Children.Add(new GeometryDrawing(Brushes.White,null,mark));
        return scene;
    }

    // The scenes below are drawn at 200 × 104, the shape of a tile.
    private static DrawingGroup Placed(DrawingGroup scene,double x,double y,double width,double height)
    {
        double scale=Math.Max(width/320,height/180);
        var fitted=new DrawingGroup{Transform=new MatrixTransform(scale,0,0,scale,x-(320*scale-width)/2,y-(180*scale-height)/2)};
        fitted.Children.Add(scene);
        var clipped=new DrawingGroup{ClipGeometry=new RectangleGeometry(new Rect(x,y,width,height),4,4)};
        clipped.Children.Add(fitted);
        return clipped;
    }
    private static DrawingGroup Tile()=>new(){ClipGeometry=new RectangleGeometry(new Rect(0,0,200,104))};
    private static void Lights(DrawingGroup scene,double x,double y)
    {
        string[] colors=["#FF6B61","#FFC04D","#4FD06A"];
        for(int i=0;i<3;i++)Dot(scene,x+i*7,y,2.4,Ink(colors[i]));
    }

    private static DrawingGroup PlayerScene()
    {
        var scene=Tile();
        var wall=new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill};
        Box(scene,0,0,200,104,0,wall);
        Box(scene,27,15,146,82,8,Ink("#50000000"));
        Box(scene,28,13,144,80,7,Ink("#1C1C1F"));Lights(scene,36,20);
        scene.Children.Add(Placed(FilmScene(false,1.4),28,27,144,66));
        scene.Children.Add(new GeometryDrawing(null,new Pen(Ink("#40FFFFFF"),1),new RectangleGeometry(new Rect(28,13,144,80),7,7)));
        return scene;
    }
    private static DrawingGroup TabScene()
    {
        var scene=Tile();
        Box(scene,0,0,200,104,0,Ink("#E9EBF0"));Box(scene,0,0,200,18,0,Ink("#C9CED8"));
        Box(scene,6,4,58,18,5,Ink("#F7F8FA"));Box(scene,68,6,44,10,4,Ink("#DDE1E8"));
        Box(scene,0,18,200,15,0,Ink("#F7F8FA"));Box(scene,8,21,184,9,4.5,Ink("#DFE3EA"));
        Box(scene,11,8,6,6,2,Ink("#E5484D"));Box(scene,21,9.5,34,3,1.5,Ink("#A4AAB6"));
        scene.Children.Add(Placed(FilmScene(false,1.5),8,40,128,58));
        for(int i=0;i<3;i++)Box(scene,143,40+i*20.5,49,16,3,Ink("#C5CBD6"));
        return scene;
    }
    private static DrawingGroup GameScene()
    {
        var scene=Tile();
        Box(scene,0,0,200,104,0,Down(("#0D2B45",0),("#3FB0A8",1)));
        Dot(scene,150,30,13,Ink("#F7F3D0"));
        Shape(scene,"M0,66 L26,46 L44,58 L74,30 L100,58 L122,44 L152,66 L176,52 L200,66 L200,106 L0,106 Z",Ink("#14514F"));
        Shape(scene,"M0,82 Q50,68 100,80 T200,76 L200,106 L0,106 Z",Ink("#0B2F33"));
        Shape(scene,"M92,82 L95,62 L105,62 L108,82 Z",Ink("#E9704F"));Dot(scene,100,57,6,Ink("#FFD9B0"));
        var line=new Pen(Ink("#D9E4EA"),3){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        scene.Children.Add(new GeometryDrawing(null,line,Geometry.Parse("M107,66 L125,59")));
        scene.Children.Add(new GeometryDrawing(null,new Pen(Brushes.White,1.4),Geometry.Parse("M131,54 A7,7 0 1 1 145,54 A7,7 0 1 1 131,54 M138,43 V48 M138,60 V65 M127,54 H132 M144,54 H149")));
        Box(scene,9,9,58,6,3,Ink("#80000000"));Box(scene,9,9,42,6,3,Ink("#FF6464"));
        Box(scene,9,18,46,5,2.5,Ink("#80000000"));Box(scene,9,18,30,5,2.5,Ink("#5AB4FF"));
        for(int i=0;i<3;i++)scene.Children.Add(new GeometryDrawing(Ink("#60000000"),new Pen(Ink(i==1?"#FFE08A":"#90FFFFFF"),1),new RectangleGeometry(new Rect(9+i*16,83,13,13),3,3)));
        return scene;
    }

    // The same pictures serve the tiles and the big preview.
    internal static Brush Scene(string kind)
    {
        var scene=kind switch{"WindowPlayer"=>PlayerScene(),"TabVideo"=>TabScene(),"Games"=>GameScene(),_=>FilmScene(true,1)};
        var brush=new DrawingBrush(scene){Stretch=Stretch.UniformToFill};
        brush.Viewbox=kind is "WindowPlayer" or "TabVideo" or "Games"?new(0,0,200,104):new(0,0,320,180);
        brush.ViewboxUnits=BrushMappingMode.Absolute;
        if(brush.CanFreeze)brush.Freeze();
        return brush;
    }

    internal static Border Tile(string kind)=>new(){Height=104,CornerRadius=new(12,12,0,0),Background=Scene(kind),IsHitTestVisible=false};

    // An alert that may arrive while MayBi is hidden.
    internal static Border Alert(string kind)
    {
        var (accent,shade,glyph,title,text)=kind switch
        {
            "Calls"=>("#4FCB76","#1D5B38",Call,"Mom¦alert","Incoming call"),
            "Alarms"=>("#FFB648","#6A4313",Alarm,"7:00","Time to get up"),
            "Important"=>("#B98CFF","#3F2A6B",Person,"Anya¦alert","Where are you?"),
            _=>("#5AA9FF","#1C3F6D",Arrow,"Download¦alert","The file is ready")
        };
        bool plain=Accessibility.HighContrast;
        var icon=new Border{Width=32,Height=32,CornerRadius=new(10),Background=plain?SystemColors.HighlightBrush:Ink(accent),Margin=new(0,0,9,0),
            Child=new System.Windows.Shapes.Path{Data=Geometry.Parse(glyph),Fill=plain?SystemColors.HighlightTextBrush:Brushes.White,Stretch=Stretch.Uniform,Width=18,Height=18,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
        Brush ink=plain?SystemColors.WindowTextBrush:Brushes.White;
        TextBlock Line(string value,double size,Brush brush)=>new(){Text=Localization.Text(value),FontSize=size,Foreground=brush,TextTrimming=TextTrimming.CharacterEllipsis};
        var name=Line(title,12,ink);name.FontWeight=FontWeights.SemiBold;
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={name,Line(text,10.5,plain?ink:Ink("#B9BCC3"))}};
        var row=new DockPanel{Margin=new(9,0,9,0),VerticalAlignment=VerticalAlignment.Center};
        DockPanel.SetDock(icon,Dock.Left);row.Children.Add(icon);row.Children.Add(words);
        var card=new Border{Child=row,Height=50,Margin=new(12,28,12,0),VerticalAlignment=VerticalAlignment.Top,CornerRadius=new(15),
            Background=plain?SystemColors.WindowBrush:Ink("#0C0D10"),BorderBrush=plain?ink:Ink("#24FFFFFF"),BorderThickness=new(1)};
        var light=new RadialGradientBrush{Center=new(.5,0),GradientOrigin=new(.5,0),RadiusX=1.1,RadiusY=1.1};
        light.GradientStops.Add(new((Color)ColorConverter.ConvertFromString(shade),0));
        light.GradientStops.Add(new((Color)ColorConverter.ConvertFromString("#191A1E"),.85));
        light.Freeze();
        var art=new Border{Child=card,Height=104,CornerRadius=new(12,12,0,0),Background=plain?SystemColors.WindowBrush:light,IsHitTestVisible=false};
        MayFinderAppearance.Preserve(art);
        return art;
    }

    private const string Call="F1 M 6.99 2.07 A 2 2 0 0 1 9.3 3 l .08 .15 .66 1.47 a 2.5 2.5 0 0 1 -.44 2.72 l -.13 .13 -1.05 .98 c -.19 .17 -.04 .86 .64 2.04 .6 1.06 1.1 1.56 1.35 1.58 h .1 l 2.05 -.64 a 1.5 1.5 0 0 1 1.56 .45 l .1 .11 1.35 1.88 a 2 2 0 0 1 -.13 2.5 l -.12 .12 -.54 .52 a 3.5 3.5 0 0 1 -3.72 .7 q -2.9 -1.17 -5.29 -5.33 T 3.82 5.14 a 3.5 3.5 0 0 1 2.26 -2.8 l .19 -.06 z";
    private const string Alarm="F1 M 7.76 3.37 A 3.16 3.16 0 0 0 2 5.19 c 0 1.08 .53 2.03 1.35 2.61 a 7 7 0 0 0 1.36 6.78 l -1.56 1.57 a .5 .5 0 0 0 .7 .7 l 1.57 -1.56 a 7 7 0 0 0 9.16 0 l 1.57 1.56 a .5 .5 0 0 0 .7 -.7 l -1.56 -1.57 a 7 7 0 0 0 1.35 -6.8 3.17 3.17 0 1 0 -4.41 -4.42 7 7 0 0 0 -4.47 0 M 5.16 3 c .66 0 1.25 .3 1.65 .77 a 7 7 0 0 0 -3.06 3.07 A 2.2 2.2 0 0 1 5.17 3 m 8.02 .76 A 2.16 2.16 0 0 1 17 5.18 c 0 .66 -.3 1.25 -.76 1.65 a 7 7 0 0 0 -3.06 -3.07 M 9.5 6 c .28 0 .5 .22 .5 .5 V 10 h 2.5 a .5 .5 0 0 1 0 1 h -3 a .5 .5 0 0 1 -.5 -.5 v -4 c 0 -.28 .22 -.5 .5 -.5";
    private const string Person="F1 M 9 2 a 4 4 0 1 0 0 8 4 4 0 0 0 0 -8 m -5 9 a 2 2 0 0 0 -2 2 c 0 1.7 .83 2.97 2.13 3.8 A 9 9 0 0 0 9 18 q .62 0 1.21 -.06 a 5.5 5.5 0 0 1 .05 -6.94 z m 15 3.5 a 4.5 4.5 0 1 1 -9 0 4.5 4.5 0 0 1 9 0 m -4.02 -2.64 a .5 .5 0 0 0 -.96 0 l -.47 1.53 H 12 c -.48 0 -.69 .65 -.3 .95 l 1.26 .94 -.48 1.53 c -.15 .49 .38 .89 .77 .59 l 1.25 -.95 1.25 .95 c .4 .3 .92 -.1 .77 -.59 l -.48 -1.53 1.25 -.94 c .4 -.3 .2 -.95 -.3 -.95 h -1.54 z";
    private const string Arrow="F1 M 15.24 16.5 a .75 .75 0 0 1 .1 1.5 H 4.76 a .75 .75 0 0 1 -.1 -1.5 h 10.6 M 10 2 c .38 0 .7 .28 .75 .65 v 10.3 l 2.97 -2.98 c .27 -.26 .68 -.29 .98 -.07 l .08 .07 c .27 .27 .3 .68 .07 .98 l -.07 .08 -4.24 4.25 -.07 .07 -.1 .05 -.03 .03 -.1 .03 -.11 .03 -.07 .01 H 10 l -.15 -.01 -.08 -.03 a 1 1 0 0 1 -.26 -.14 l -4.29 -4.29 A .75 .75 0 0 1 6.2 9.9 l .08 .07 2.97 2.97 V 2.75 c 0 -.41 .34 -.75 .75 -.75";
}
