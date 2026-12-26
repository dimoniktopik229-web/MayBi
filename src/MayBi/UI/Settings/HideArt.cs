using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// Pictures of the parts that may leave together with the island: Start, MayFinder and monitoring, 220 × 132.
internal static class HideArt
{
    private static Brush Ink(string value)=>UI.Brush(value);
    private static Canvas Sheet()=>new(){Width=220,Height=132};
    private static void Box(Canvas sheet,double x,double y,double width,double height,double radius,Brush fill,Brush? stroke=null)
    {
        var shape=new Rectangle{Width=width,Height=height,RadiusX=radius,RadiusY=radius,Fill=fill,Stroke=stroke,StrokeThickness=stroke==null?0:1};
        Canvas.SetLeft(shape,x);Canvas.SetTop(shape,y);sheet.Children.Add(shape);
    }
    private static void Word(Canvas sheet,double x,double y,string text,double size,Brush color,bool bold=true,double width=double.NaN)
    {
        var word=new TextBlock{Text=Localization.Text(text),FontSize=size,Foreground=color,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextTrimming=TextTrimming.CharacterEllipsis};
        if(!double.IsNaN(width)){word.Width=width;word.TextAlignment=TextAlignment.Center;}
        Canvas.SetLeft(word,x);Canvas.SetTop(word,y);sheet.Children.Add(word);
    }
    private static void Glyph(Canvas sheet,double x,double y,double size,string data,Brush fill)
    {
        var mark=new Path{Data=Geometry.Parse(data),Fill=fill,Stretch=Stretch.Uniform,Width=size,Height=size};
        Canvas.SetLeft(mark,x);Canvas.SetTop(mark,y);sheet.Children.Add(mark);
    }
    private static Border Frame(Canvas sheet)=>new(){Height=132,ClipToBounds=true,CornerRadius=new(12,12,0,0),IsHitTestVisible=false,
        Background=Accessibility.HighContrast?SystemColors.WindowBrush:new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill},
        Child=new Viewbox{Child=sheet,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Top}};

    internal static Border Start()
    {
        var sheet=Sheet();Brush white=Brushes.White,soft=Ink("#A9ADB5");
        Box(sheet,24,8,172,116,13,Ink("#F41A1C21"),Ink("#33FFFFFF"));Box(sheet,29,13,18,106,9,Ink("#10FFFFFF"));
        for(int i=0;i<5;i++)Box(sheet,34,21+i*16,8,8,2.5,Ink(i==0?"#F2A07C":"#66FFFFFF"));
        Word(sheet,54,13,"Good evening",11,white);
        Box(sheet,54,32,134,15,7.5,Ink("#1CFFFFFF"));Word(sheet,63,34.5,"Find apps and files",7,soft,false);
        var apps=new[]{("#FFC65C","Files"),("#4A9CF5","Edge"),("#8B93A3","Settings"),("#5865F2","Discord"),("#1DB954","Spotify")};
        for(int i=0;i<apps.Length;i++)
        {
            Box(sheet,55+i*27,53,19,19,6,Ink(apps[i].Item1));Word(sheet,51+i*27,74,apps[i].Item2,5.6,Ink("#D5D8DD"),false,27);
        }
        Word(sheet,54,86,"Recent¦start",7,soft);
        foreach(var (x,color) in new[]{(54d,"#E07A5F"),(122d,"#5AA9FF")})
        {Box(sheet,x,98,66,19,6,Ink("#14FFFFFF"));Box(sheet,x+5,102,11,11,3,Ink(color));Box(sheet,x+21,103.5,34,3,1.5,Ink("#A0FFFFFF"));Box(sheet,x+21,110,24,3,1.5,Ink("#50FFFFFF"));}
        return Frame(sheet);
    }

    internal static Border Finder()=>Frame(FinderSheet());
    // Two capsules at the top of a 220 × 132 sheet.
    internal static Canvas FinderSheet()
    {
        var sheet=Sheet();
        void Capsule(double x)
        {
            var body=new Path{Data=IslandGeometry.Create(84,32,14,true),Fill=Accessibility.HighContrast?SystemColors.WindowTextBrush:MayFinderAppearance.Island};
            Canvas.SetLeft(body,x);sheet.Children.Add(body);
        }
        Brush ink=Accessibility.HighContrast?SystemColors.WindowBrush:MayFinderAppearance.Ink;
        Capsule(18);Capsule(118);
        Word(sheet,32,4,"↓",8,Ink("#6AD1E3"));Word(sheet,42,4,"646 KB/s¦art",8,ink);
        Word(sheet,32,15,"↑",8,Ink("#FFAB7A"));Word(sheet,42,15,"318 KB/s¦art",8,ink);
        Word(sheet,132,9,"EN",8.6,ink);
        Glyph(sheet,149,10,10,Wifi,ink);Glyph(sheet,164,10,10,Speaker,ink);Glyph(sheet,179,10,10,Bell,ink);
        return sheet;
    }

    internal static Border Meters()=>Frame(MeterSheet());
    // Three rings on a dark plate at 30,34 of a 220 × 132 sheet.
    internal static Canvas MeterSheet()
    {
        var sheet=Sheet();
        Box(sheet,30,34,160,66,18,Ink("#F414161B"),Ink("#33FFFFFF"));
        var meters=new List<(string Color,string Name,int Value)>{("#5BA8FF","CPU",34),("#6BE08D","RAM",62),("#FF8F6B","GPU",18)};
        for(int i=0;i<meters.Count;i++)
        {
            var (color,name,value)=meters[i];double cx=60+i*50,angle=value/100d*Math.PI*2;
            var track=new Ellipse{Width=35.6,Height=35.6,Stroke=Ink("#1FFFFFFF"),StrokeThickness=3.6};
            Canvas.SetLeft(track,cx-17.8);Canvas.SetTop(track,42.2);sheet.Children.Add(track);
            var arc=new PathGeometry([new PathFigure(new(cx,44),[new ArcSegment(new(cx+16*Math.Sin(angle),60-16*Math.Cos(angle)),new(16,16),0,value>50,SweepDirection.Clockwise,true)],false)]);
            sheet.Children.Add(new Path{Data=arc,Stroke=Ink(color),StrokeThickness=3.6,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
            Word(sheet,cx-18,53,value.ToString(),9.5,Brushes.White,true,36);Word(sheet,cx-22,83,name,7,Ink("#C9CCD3"),false,44);
        }
        return sheet;
    }

    internal const string Wifi="F1 M 16.73 7.56 q .6 .62 1.11 1.35 a .75 .75 0 0 1 -1.23 .85 q -.43 -.62 -.94 -1.14 a 7.97 7.97 0 0 0 -12.2 1.14 .75 .75 0 1 1 -1.23 -.86 q .51 -.75 1.1 -1.34 c 3.7 -3.7 9.7 -3.7 13.39 0 m -2.14 1.9 c .47 .46 .88 1.04 1.2 1.64 a .75 .75 0 1 1 -1.34 .69 4.94 4.94 0 0 0 -8.82 -.02 .75 .75 0 0 1 -1.34 -.67 q .45 -.91 1.19 -1.65 a 6.44 6.44 0 0 1 9.11 0 m -1.64 2.38 q .56 .55 .87 1.28 a .75 .75 0 0 1 -1.37 .6 q -.2 -.47 -.56 -.82 a 2.63 2.63 0 0 0 -4.26 .81 .75 .75 0 1 1 -1.38 -.6 q .32 -.71 .86 -1.27 a 4.13 4.13 0 0 1 5.84 0 m -2.03 2.04 a 1.24 1.24 0 1 1 -1.76 1.76 1.24 1.24 0 0 1 1.76 -1.76";
    private const string Speaker="F1 M 12 3 a 1 1 0 0 0 -1.68 -.73 l -3.87 3.6 A .5 .5 0 0 1 6.1 6 H 3.5 C 2.67 6 2 6.67 2 7.5 v 5 c 0 .83 .67 1.5 1.5 1.5 h 2.6 a .5 .5 0 0 1 .35 .13 l 3.87 3.6 a 1 1 0 0 0 1.68 -.74 z m 3.25 1.63 a .5 .5 0 0 1 .71 .04 8 8 0 0 1 0 10.66 .5 .5 0 1 1 -.75 -.66 7 7 0 0 0 0 -9.34 .5 .5 0 0 1 .04 -.7 m -1.17 8.3 a .5 .5 0 0 1 -.19 -.68 4.5 4.5 0 0 0 0 -4.5 .5 .5 0 1 1 .87 -.5 5.5 5.5 0 0 1 0 5.5 .5 .5 0 0 1 -.68 .18";
    private const string Bell="F1 M 12.45 16 a 2.5 2.5 0 0 1 -4.9 0 z M 10 2 a 5.9 5.9 0 0 1 5.98 5.36 l .02 .22 v 3.82 l .95 2.6 .03 .08 .01 .09 v .08 c 0 .32 -.19 .6 -.51 .71 l -.12 .03 -.11 .01 H 3.75 a .75 .75 0 0 1 -.74 -.76 v -.12 l .04 -.12 L 4 11.4 V 7.57 A 5.9 5.9 0 0 1 10 2";
}
