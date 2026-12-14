using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace MayBi;

// Every cursor is drawn by MayBi from vector shapes on a 32-unit grid: shapes and palettes
// scale with the selected size. The pictures are original; nothing is copied from another theme.
internal static class CursorArt
{
    internal sealed record Shape(string Id,string Title,double Outline,PenLineJoin Join,string Arrow);
    internal sealed record Palette(string Id,string Title,Color Top,Color Bottom,Color Edge,Color Detail);

    internal static readonly Shape[] Shapes=
    [
        new("Classic","Classic",1.5,PenLineJoin.Miter,"M4,3 L4,24.5 L9.3,19.6 L12.8,27.6 L16.4,26 L12.9,18.1 L20,18.1 Z"),
        new("Rounded","Rounded",2.1,PenLineJoin.Round,"M4,3 L4,24.5 L9.3,19.6 L12.8,27.6 L16.4,26 L12.9,18.1 L20,18.1 Z"),
        new("Slim","Slim",1.1,PenLineJoin.Miter,"M4,3 L4,23 L8.6,18.9 L11.6,26 L13.8,25 L10.8,18 L17,18 Z"),
        new("North","North",1.3,PenLineJoin.Round,"M4,3 L24,17 L14,17 L10,26 Z"),
        new("Kite","Kite",1.4,PenLineJoin.Round,"M4,3 L24,13 L16,16 L12,25 Z"),
        new("Quill","Quill",1.2,PenLineJoin.Round,"M4,3 Q18,8 21,16 L13,15 L17,25 L14,26 L10,17 L6,22 Z"),
        new("Bold","Bold",2.4,PenLineJoin.Round,"M3.5,2.5 L3.5,26 L9.5,20.6 L13,28.5 L18,26.3 L14.5,18.8 L22,18.8 Z"),
    ];

    internal static readonly Palette[] Palettes=
    [
        new("Glass","Liquid glass",Color.FromRgb(255,255,255),Color.FromRgb(222,230,238),Color.FromRgb(28,32,38),Color.FromRgb(90,140,220)),
        new("Peach","Peach",Color.FromRgb(255,234,194),Color.FromRgb(241,121,84),Color.FromRgb(84,39,27),Colors.White),
        new("Lilac","Lilac",Color.FromRgb(244,226,255),Color.FromRgb(170,121,223),Color.FromRgb(56,31,80),Colors.White),
        new("Frost","Frost",Color.FromRgb(212,249,252),Color.FromRgb(112,151,247),Color.FromRgb(22,51,90),Colors.White),
        new("Graphite","Graphite",Color.FromRgb(58,62,70),Color.FromRgb(22,24,28),Color.FromRgb(250,250,252),Color.FromRgb(160,200,255)),
        new("Accent","Accent",Colors.Transparent,Colors.Transparent,Color.FromRgb(255,255,255),Color.FromRgb(255,255,255)),
        new("Sakura","Sakura",Color.FromRgb(255,226,236),Color.FromRgb(244,166,192),Color.FromRgb(120,40,70),Color.FromRgb(214,80,128)),
        new("Mint","Mint",Color.FromRgb(214,252,236),Color.FromRgb(110,214,176),Color.FromRgb(16,70,56),Color.FromRgb(20,140,110)),
        new("Ocean","Ocean",Color.FromRgb(140,206,255),Color.FromRgb(36,104,220),Color.FromRgb(255,255,255),Color.FromRgb(200,236,255)),
        new("Sunset","Sunset",Color.FromRgb(255,196,110),Color.FromRgb(238,82,120),Color.FromRgb(255,255,255),Color.FromRgb(255,236,200)),
        new("Gold","Gold",Color.FromRgb(255,232,150),Color.FromRgb(204,150,40),Color.FromRgb(70,46,8),Color.FromRgb(140,90,10)),
        new("Neon","Neon",Color.FromRgb(16,18,24),Color.FromRgb(6,8,12),Color.FromRgb(70,240,255),Color.FromRgb(255,80,220)),
        new("Contrast","High contrast",Color.FromRgb(0,0,0),Color.FromRgb(0,0,0),Color.FromRgb(255,255,255),Color.FromRgb(255,230,0)),
    ];

    // The Windows cursor roles, the registry names Windows reads, and where each one points.
    internal static readonly (string Role,Point Hotspot)[] Roles=
    [
        ("Arrow",new(4,3)),("Help",new(4,3)),("AppStarting",new(4,3)),("Wait",new(16,16)),("Crosshair",new(16,16)),("IBeam",new(16,16)),
        ("NWPen",new(5,27)),("No",new(16,16)),("SizeNS",new(16,16)),("SizeWE",new(16,16)),("SizeNWSE",new(16,16)),("SizeNESW",new(16,16)),
        ("SizeAll",new(16,16)),("UpArrow",new(16,3)),("Hand",new(12,3)),("Pin",new(4,3)),("Person",new(4,3)),
    ];

    internal static Shape ShapeFor(string id)=>Shapes.FirstOrDefault(shape=>shape.Id==id)??Shapes[0];
    internal static Palette PaletteFor(string id)=>Palettes.FirstOrDefault(palette=>palette.Id==id)??Palettes[0];

    internal static BitmapSource Render(string role,Shape shape,Palette palette,int size,bool shadow,Color accent)
    {
        double scale=size/32.0;
        var top=palette.Id=="Accent"?Lighten(accent,.22):palette.Top;var bottom=palette.Id=="Accent"?accent:palette.Bottom;
        var fill=new LinearGradientBrush(top,bottom,90);fill.Freeze();
        var edge=new SolidColorBrush(palette.Edge);edge.Freeze();
        var detail=new SolidColorBrush(palette.Detail);detail.Freeze();
        var outline=new Pen(edge,shape.Outline){LineJoin=shape.Join,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};outline.Freeze();
        var drawing=new DrawingVisual();
        using(var dc=drawing.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(scale,scale));
            Draw(dc,role,shape,fill,edge,detail,outline);
            dc.Pop();
        }
        if(shadow&&palette.Id!="Contrast")
            drawing.Effect=new DropShadowEffect{Color=palette.Id=="Neon"?palette.Edge:Colors.Black,BlurRadius=(palette.Id=="Neon"?6:3)*scale,ShadowDepth=palette.Id=="Neon"?0:1.4*scale,Direction=300,Opacity=palette.Id=="Neon"?.9:.42};
        var root=new ContainerVisual();root.Children.Add(drawing);
        var bitmap=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);bitmap.Render(root);bitmap.Freeze();
        return bitmap;
    }

    private static Color Lighten(Color color,double amount)=>Color.FromRgb((byte)(color.R+(255-color.R)*amount),(byte)(color.G+(255-color.G)*amount),(byte)(color.B+(255-color.B)*amount));

    private static Geometry G(string data)=>Geometry.Parse(data);
    private static Geometry Turned(Geometry geometry,double angle)
    {
        var copy=geometry.Clone();copy.Transform=new RotateTransform(angle,16,16);return copy;
    }

    private static void Draw(DrawingContext dc,string role,Shape shape,Brush fill,Brush edge,Brush detail,Pen outline)
    {
        var arrow=G(shape.Arrow);
        void Body(Geometry geometry){dc.DrawGeometry(fill,outline,geometry);}
        void Line(string data,double width)
        {
            // A stroked glyph: a wider edge line first, the fill line on top.
            var path=G(data);
            var under=new Pen(edge,width+shape.Outline*2){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            var over=new Pen(fill,width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            dc.DrawGeometry(null,under,path);dc.DrawGeometry(null,over,path);
        }
        // The mark inside a badge is dark on a light badge and white on a dark one.
        Brush mark=detail is SolidColorBrush {Color:var tone}&&tone.R*.3+tone.G*.59+tone.B*.11>150?new SolidColorBrush(Color.FromRgb(24,26,30)):Brushes.White;
        void Badge(Action<Point> inside)
        {
            var center=new Point(23,24);
            dc.DrawEllipse(detail,new Pen(edge,shape.Outline),center,5.6,5.6);
            inside(center);
        }
        var doubleArrow=G("M16,3 L22,10 L18.2,10 L18.2,22 L22,22 L16,29 L10,22 L13.8,22 L13.8,10 L10,10 Z");
        switch(role)
        {
            case "Arrow":Body(arrow);break;
            case "Help":
                Body(arrow);
                Badge(center=>
                {
                    var text=new FormattedText("?",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),9,mark,1);
                    dc.DrawText(text,new Point(center.X-text.Width/2,center.Y-text.Height/2));
                });
                break;
            case "AppStarting":
                Body(arrow);
                Badge(center=>dc.DrawGeometry(null,new Pen(mark,1.6){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},
                    G(FormattableString.Invariant($"M{center.X},{center.Y-3.2} A3.2,3.2 0 1 1 {center.X-3.2},{center.Y}"))));
                break;
            case "Wait":
                Line("M16,6 A10,10 0 1 1 6,16",3.4);
                dc.DrawEllipse(detail,new Pen(edge,shape.Outline*.8),new Point(16,6),2.6,2.6);
                break;
            case "Crosshair":
                Line("M16,3 V12 M16,20 V29 M3,16 H12 M20,16 H29",2);
                dc.DrawEllipse(detail,new Pen(edge,shape.Outline*.7),new Point(16,16),1.6,1.6);
                break;
            case "IBeam":Line("M11.5,4 Q16,4 16,8 Q16,4 20.5,4 M16,8 V24 M11.5,28 Q16,28 16,24 Q16,28 20.5,28",1.8);break;
            case "NWPen":
                Body(G("M5,27 L7,20 L21,6 Q23,4 25,6 L26,7 Q28,9 26,11 L12,25 Z"));
                dc.DrawGeometry(detail,null,G("M5,27 L7,20 L12,25 Z"));
                break;
            case "No":
                Line("M16,6 A10,10 0 1 1 15.99,6 M9,9 L23,23",3);
                break;
            case "SizeNS":Body(doubleArrow);break;
            case "SizeWE":Body(Turned(doubleArrow,90));break;
            case "SizeNWSE":Body(Turned(doubleArrow,-45));break;
            case "SizeNESW":Body(Turned(doubleArrow,45));break;
            case "SizeAll":
                Body(new CombinedGeometry(GeometryCombineMode.Union,G("M16,2 L21,8 L17.6,8 L17.6,24 L21,24 L16,30 L11,24 L14.4,24 L14.4,8 L11,8 Z"),
                    Turned(G("M16,2 L21,8 L17.6,8 L17.6,24 L21,24 L16,30 L11,24 L14.4,24 L14.4,8 L11,8 Z"),90)));
                break;
            case "UpArrow":Body(G("M16,3 L24,13 L19,13 L19,29 L13,29 L13,13 L8,13 Z"));break;
            case "Hand":
                // A pointing hand built from rounded parts: the index finger, a palm and a thumb.
                var hand=new CombinedGeometry(GeometryCombineMode.Union,new RectangleGeometry(new Rect(10,2.5,4.4,14),2.2,2.2),
                    new CombinedGeometry(GeometryCombineMode.Union,new RectangleGeometry(new Rect(8.4,12,15.2,16),4.2,4.2),
                        new RectangleGeometry(new Rect(4.6,15.2,6.6,4.2),2.1,2.1){Transform=new RotateTransform(28,8,17)}));
                Body(hand);
                var knuckle=new Pen(edge,shape.Outline*.6){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
                dc.DrawLine(knuckle,new Point(14.4,13.8),new Point(14.4,17));dc.DrawLine(knuckle,new Point(18.8,14.4),new Point(18.8,17.4));
                break;
            case "Pin":Body(arrow);Badge(center=>dc.DrawEllipse(mark,null,new Point(center.X,center.Y-.6),1.8,1.8));break;
            case "Person":
                Body(arrow);
                Badge(center=>{dc.DrawEllipse(mark,null,new Point(center.X,center.Y-1.6),1.6,1.6);dc.DrawGeometry(mark,null,G(FormattableString.Invariant($"M{center.X-2.8},{center.Y+3} Q{center.X},{center.Y-.6} {center.X+2.8},{center.Y+3} Z")));});
                break;
            default:Body(arrow);break;
        }
    }

    // A one-image .cur: a 32-bit bitmap with straight alpha, an empty mask and the hotspot.
    internal static byte[] Cursor(BitmapSource image,Point hotspot)=>Cursor([image],hotspot);

    // A .cur file may hold the same cursor at several sizes; Windows picks the one that matches the
    // pointer size and display scale it needs, so the cursor stays sharp at 125 %, 150 % and 200 %
    // instead of being stretched from one picture.
    internal static byte[] Cursor(IReadOnlyList<BitmapSource> images,Point hotspot)
    {
        var entries=new List<(int Width,int Height,byte[] Data,int HotX,int HotY)>();
        foreach(var image in images)
        {
            var pixels=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
            int width=pixels.PixelWidth,height=pixels.PixelHeight,stride=width*4;
            var data=new byte[stride*height];pixels.CopyPixels(data,stride,0);
            int maskStride=(width+31)/32*4;
            double scale=width/32.0;
            using var body=new MemoryStream();using var bodyWriter=new BinaryWriter(body);
            bodyWriter.Write(40);bodyWriter.Write(width);bodyWriter.Write(height*2);bodyWriter.Write((short)1);bodyWriter.Write((short)32);bodyWriter.Write(0);
            bodyWriter.Write(data.Length+maskStride*height);bodyWriter.Write(0);bodyWriter.Write(0);bodyWriter.Write(0);bodyWriter.Write(0);
            for(int row=height-1;row>=0;row--)bodyWriter.Write(data,row*stride,stride);
            bodyWriter.Write(new byte[maskStride*height]);
            bodyWriter.Flush();
            entries.Add((width,height,body.ToArray(),Math.Clamp((int)Math.Round(hotspot.X*scale),0,width-1),Math.Clamp((int)Math.Round(hotspot.Y*scale),0,height-1)));
        }
        using var stream=new MemoryStream();using var writer=new BinaryWriter(stream);
        writer.Write((short)0);writer.Write((short)2);writer.Write((short)entries.Count);
        int offset=6+16*entries.Count;
        foreach(var entry in entries)
        {
            writer.Write((byte)(entry.Width>=256?0:entry.Width));writer.Write((byte)(entry.Height>=256?0:entry.Height));writer.Write((byte)0);writer.Write((byte)0);
            writer.Write((short)entry.HotX);writer.Write((short)entry.HotY);
            writer.Write(entry.Data.Length);writer.Write(offset);
            offset+=entry.Data.Length;
        }
        foreach(var entry in entries)writer.Write(entry.Data);
        writer.Flush();return stream.ToArray();
    }

    // The sizes written into one cursor file: the chosen size and the sizes Windows asks for on scaled displays.
    internal static int[] CursorFileSizes(int size)=>new[]{1,1.25,1.5,1.75,2,2.5,3}.Select(factor=>(int)Math.Round(size*factor)).Where(pixels=>pixels<=256).Distinct().ToArray();

    internal static byte[] Cursor(string role,Shape shape,Palette palette,int size,bool shadow,Color accent)=>
        Cursor(Render(role,shape,palette,size,shadow,accent),Roles.First(item=>item.Role==role).Hotspot);

    // The file Windows gets: the cursor at every size a display may ask for.
    internal static byte[] CursorFile(string role,Shape shape,Palette palette,int size,bool shadow,Color accent)=>
        Cursor(CursorFileSizes(size).Select(pixels=>Render(role,shape,palette,pixels,shadow,accent)).ToList(),Roles.First(item=>item.Role==role).Hotspot);
}
