using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

internal enum FrameGlowMotion{Flow,Breathe,Comet,Still}

// A named look: its colors, how it moves, how far the light spreads and how much it listens to music.
internal sealed record FrameGlowPreset(string Id,string Title,string[] Colors,FrameGlowMotion Motion,double Spread,double Line,double Speed,double Music,bool Rainbow=false);

internal static class FrameGlowPresets
{
    internal static readonly FrameGlowPreset[] All=
    [
        new("Aurora","Aurora",["#5EEAD4","#A78BFA","#60A5FA"],FrameGlowMotion.Flow,26,.8,1,.5),
        new("Neon","Neon",["#FF2BD6","#22D3EE"],FrameGlowMotion.Flow,18,1.35,1.6,.6),
        new("Sunset","Sunset",["#FF8A3D","#FF2D78","#FFD45C"],FrameGlowMotion.Flow,24,.9,.8,.5),
        new("Ocean","Ocean",["#38BDF8","#2DD4BF","#6366F1"],FrameGlowMotion.Breathe,28,.7,.7,.5),
        new("Mint","Mint",["#3BFFB0","#00C2FF"],FrameGlowMotion.Flow,22,1,1.1,.5),
        new("Soft","Soft light",["#FFF1E0","#FFD6E8"],FrameGlowMotion.Breathe,34,.45,.6,.3),
        new("Pulse","Pulse",["#7C5CFF","#FF5C8A"],FrameGlowMotion.Breathe,22,1,1.4,1),
        new("Rainbow","Rainbow",["#FF3B3B","#FFB020","#3BFF7A","#3BC8FF","#8A5CFF","#FF3BD5"],FrameGlowMotion.Flow,22,1,1.2,.5,true),
        new("Comet","Comet",["#FFFFFF","#7DD3FC"],FrameGlowMotion.Comet,20,.9,1,.4),
        new("Calm","Calm",["#E2E8F0","#94A3B8"],FrameGlowMotion.Still,24,.7,1,.3)
    ];

    internal static FrameGlowPreset Find(string? id)=>All.FirstOrDefault(preset=>preset.Id==id)??All[0];

    internal static Color? ParseColor(string? text)
    {
        if(string.IsNullOrWhiteSpace(text))return null;
        text=text.Trim().TrimStart('#');
        if(text.Length!=6||!uint.TryParse(text,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out uint value))return null;
        return Color.FromRgb((byte)(value>>16),(byte)(value>>8),(byte)value);
    }

    internal static Color Mix(Color a,Color b,double t)
    {
        t=Math.Clamp(t,0,1);
        return Color.FromArgb((byte)Math.Round(a.A+(b.A-a.A)*t),(byte)Math.Round(a.R+(b.R-a.R)*t),(byte)Math.Round(a.G+(b.G-a.G)*t),(byte)Math.Round(a.B+(b.B-a.B)*t));
    }

    // Light needs bright colors: a dark album cover or accent is lifted so the glow still shows.
    internal static Color Lift(Color color,double floor=.72)
    {
        double max=Math.Max(color.R,Math.Max(color.G,color.B))/255.0;
        if(max<=0)return Color.FromRgb(200,200,210);
        if(max>=floor)return Color.FromRgb(color.R,color.G,color.B);
        double gain=floor/max;
        return Color.FromRgb((byte)Math.Min(255,color.R*gain),(byte)Math.Min(255,color.G*gain),(byte)Math.Min(255,color.B*gain));
    }

    // The same color turned around the color wheel, for a second tone that belongs with the first.
    internal static Color Turn(Color color,double degrees)
    {
        double r=color.R/255.0,g=color.G/255.0,b=color.B/255.0;
        double max=Math.Max(r,Math.Max(g,b)),min=Math.Min(r,Math.Min(g,b)),delta=max-min;
        double hue=delta==0?0:max==r?60*(((g-b)/delta)%6):max==g?60*((b-r)/delta+2):60*((r-g)/delta+4);
        double saturation=max==0?0:delta/max;
        if(saturation<.08)return Mix(color,Color.FromRgb(180,200,255),.35);
        hue=((hue+degrees)%360+360)%360;
        double c=max*saturation,x=c*(1-Math.Abs(hue/60%2-1)),m=max-c;
        (double R,double G,double B) p=hue<60?(c,x,0d):hue<120?(x,c,0d):hue<180?(0d,c,x):hue<240?(0d,x,c):hue<300?(x,0d,c):(c,0d,x);
        return Color.FromRgb((byte)Math.Round((p.R+m)*255),(byte)Math.Round((p.G+m)*255),(byte)Math.Round((p.B+m)*255));
    }
}

// Everything the glow needs to draw, resolved from the settings, the accent and the music now playing.
internal sealed record FrameGlowLook(FrameGlowPreset Preset,Color[] Colors,FrameGlowMotion Motion,double Spread,double Line,double Opacity,double Speed,double Music,bool Repeat,string Form="Aura")
{
    internal static FrameGlowLook From(Settings s,Color accent,CoverPalette music=default,string? trying=null)
    {
        var preset=FrameGlowPresets.Find(trying??s.FrameGlowPreset);
        Color[] own=preset.Colors.Select(text=>FrameGlowPresets.ParseColor(text)??System.Windows.Media.Colors.White).ToArray();
        Color[] colors=s.FrameGlowColorSource switch
        {
            "Accent"=>[FrameGlowPresets.Lift(accent),FrameGlowPresets.Lift(FrameGlowPresets.Turn(accent,38))],
            "Music" when music.Primary.A>0=>[FrameGlowPresets.Lift(music.Primary),FrameGlowPresets.Lift(music.Secondary.A>0?music.Secondary:FrameGlowPresets.Turn(music.Primary,40))],
            "Custom"=>[FrameGlowPresets.ParseColor(s.FrameGlowColor1)??System.Windows.Media.Colors.White,FrameGlowPresets.ParseColor(s.FrameGlowColor2)??System.Windows.Media.Colors.White],
            _=>own
        };
        bool repeat=preset.Rainbow&&ReferenceEquals(colors,own);
        return new(preset,colors,preset.Motion,preset.Spread*s.FrameGlowSize/100.0,preset.Line*s.FrameGlowLine/100.0,s.FrameGlowBrightness/100.0,preset.Speed*s.FrameGlowSpeed/100.0,s.FrameGlowMusic?preset.Music:0,repeat,s.FrameGlowForm);
    }
}

// The shape the glow outlines: the top edge of the screen joined with the island and the capsules.
// Everything is in screen pixels. The edge is a band just above the screen, so its lower side is the edge itself.
internal static class FrameGlowShape
{
    // Where the lit part of the edge starts and ends.
    internal static (double Left,double Right) Span(Rect monitor,double span,double centerX,double scale)
    {
        if(span>=.999)return (monitor.Left,monitor.Right);
        double width=Math.Max(40,monitor.Width*Math.Clamp(span,.05,1));
        double left=Math.Clamp(centerX-width/2,monitor.Left,Math.Max(monitor.Left,monitor.Right-width));
        return (left,left+width);
    }

    internal static FrameGlowBand Band(Rect monitor,double span,double centerX,double scale,Rect island,IEnumerable<Geometry> parts)
    {
        var (left,right)=Span(monitor,span,centerX,scale);
        return new(Build(monitor,false,1,centerX,scale,parts),left,right,island);
    }

    internal static Geometry Edge(Rect monitor,double span,double centerX,double scale)
    {
        const double Above=400;
        if(span>=.999)
        {
            var band=new RectangleGeometry(new Rect(monitor.Left-Above,monitor.Top-Above,monitor.Width+Above*2,Above));
            band.Freeze();return band;
        }
        var (left,right)=Span(monitor,span,centerX,scale);
        double width=right-left;
        double taper=Math.Min(width*.22,170*scale),lift=36*scale,top=monitor.Top;
        // The ends curve up off the screen, so the light fades in instead of stopping at a corner.
        var figure=new PathFigure{StartPoint=new Point(left,top-Above),IsClosed=true,IsFilled=true};
        figure.Segments.Add(new LineSegment(new Point(left,top-lift),true));
        figure.Segments.Add(new BezierSegment(new Point(left+taper*.45,top-lift*.05),new Point(left+taper*.55,top),new Point(left+taper,top),true));
        figure.Segments.Add(new LineSegment(new Point(right-taper,top),true));
        figure.Segments.Add(new BezierSegment(new Point(right-taper*.55,top),new Point(right-taper*.45,top-lift*.05),new Point(right,top-lift),true));
        figure.Segments.Add(new LineSegment(new Point(right,top-Above),true));
        var path=new PathGeometry([figure]);path.Freeze();
        return path;
    }

    // A part counts when it sits in the upper part of the screen; one docked lower down would stretch the glow over the whole display.
    internal static bool Near(Rect monitor,Rect part)=>!part.IsEmpty&&part.Width>0&&part.Height>0&&part.IntersectsWith(monitor)&&part.Top<monitor.Top+monitor.Height*.35;

    internal static Geometry Build(Rect monitor,bool edge,double span,double centerX,double scale,IEnumerable<Geometry> parts)
    {
        Geometry? result=edge?Edge(monitor,span,centerX,scale):null;
        foreach(var part in parts)
        {
            if(part.IsEmpty()||!Near(monitor,part.Bounds))continue;
            result=result==null?part:Geometry.Combine(result,part,GeometryCombineMode.Union,null,.25,ToleranceType.Absolute);
        }
        if(result==null)return Geometry.Empty;
        if(result.CanFreeze&&!result.IsFrozen)result.Freeze();
        return result;
    }

    // Puts a window-local outline (in device-independent units) into screen pixels.
    internal static Geometry ToScreen(Geometry local,Rect windowPixels,double dpiX,double dpiY)
    {
        if(local.IsEmpty())return Geometry.Empty;
        var matrix=Matrix.Identity;matrix.Scale(dpiX,dpiY);matrix.Translate(windowPixels.Left,windowPixels.Top);
        var group=new GeometryGroup{Transform=new MatrixTransform(matrix)};group.Children.Add(local);
        var flat=group.GetFlattenedPathGeometry(.25,ToleranceType.Absolute);flat.Freeze();
        return flat;
    }
}

// The drawing itself. It is built once for a shape and then only its brushes and opacity change, so a frame is cheap.
// The light is a field painted into a small bitmap, clipped so that it only falls outside the shape.
internal sealed class FrameGlowScene
{
    private readonly DrawingGroup root=new();
    private readonly DrawingGroup light=new();
    private readonly DrawingGroup comet=new();
    private readonly TranslateTransform shift=new();
    private readonly LinearGradientBrush flow=new(){MappingMode=BrushMappingMode.Absolute};
    private readonly LinearGradientBrush core=new(){MappingMode=BrushMappingMode.Absolute};
    private readonly RadialGradientBrush spot=new(){MappingMode=BrushMappingMode.Absolute};
    private readonly FrameGlowField field=new();
    private double drift,along=-1;
    private Color[] shown=[],wanted=[];
    private FrameGlowLook? look;
    private Rect area=Rect.Empty;
    private double period=800,scale=1,lastTime=double.NaN,cometY;

    internal FrameGlowScene(){flow.Transform=shift;core.Transform=shift;}

    internal Drawing Drawing=>root;
    internal bool Empty {get;private set;}=true;
    // Colors still fading toward new ones; the owner keeps drawing until this is false.
    internal bool Blending=>shown.Length!=wanted.Length||!shown.SequenceEqual(wanted);
    internal double Strength {get;private set;}

    // The light is a soft field from the edge and every outline (see FrameGlowField); Aura and Lights add a bright line along the outline on top.
    // band only says that the top edge is lit; the region already holds it.
    internal void Build(Geometry region,Rect area,double scale,FrameGlowLook look,double cometY,FrameGlowBand? band=null)
    {
        this.area=area;this.scale=Math.Max(.5,scale);this.look=look;this.cometY=cometY;
        root.Children.Clear();light.Children.Clear();comet.Children.Clear();
        Empty=region.IsEmpty()||area.IsEmpty||area.Width<1||area.Height<1;
        if(Empty)return;
        var clip=Geometry.Combine(new RectangleGeometry(area),region,GeometryCombineMode.Exclude,null,.25,ToleranceType.Absolute);clip.Freeze();
        root.ClipGeometry=clip;
        period=Math.Max(620*this.scale,area.Width*.42);
        flow.StartPoint=core.StartPoint=new Point(area.Left,0);flow.EndPoint=core.EndPoint=new Point(area.Left+period,0);
        flow.SpreadMethod=core.SpreadMethod=look.Repeat?GradientSpreadMethod.Repeat:GradientSpreadMethod.Reflect;
        SetColors(look.Colors,true);
        field.Place(region,area,this.scale,look.Spread/26.0);
        if(field.Source!=null)root.Children.Add(new ImageDrawing(field.Source,field.Area));
        double line=look.Line,shine=look.Form switch{"Aura"=>1,"Lights"=>.35,_=>0};
        if(line>0&&shine>0)
        {
            // Half of each stroke lies inside the shape and is clipped away.
            var halo=new DrawingGroup{Opacity=.45*shine};halo.Children.Add(new GeometryDrawing(null,Stroke(core,Math.Max(3,6.5*line*this.scale)),region));
            var edge=new DrawingGroup{Opacity=shine};edge.Children.Add(new GeometryDrawing(null,Stroke(core,Math.Max(1.6,2.8*line*this.scale)),region));
            light.Children.Add(halo);light.Children.Add(edge);
        }
        root.Children.Add(light);
        if(look.Motion==FrameGlowMotion.Comet)
        {
            double spread=look.Spread*this.scale;
            spot.RadiusX=280*this.scale;spot.RadiusY=150*this.scale;
            comet.Children.Add(new GeometryDrawing(null,Stroke(spot,spread*1.6),region));
            root.Children.Add(comet);
        }
        lastTime=double.NaN;
        PaintField();
    }

    // How tall the glow window is for a look: the light has faded out by its lower edge.
    internal static double FieldHeight(FrameGlowLook look,double scale)=>FrameGlowField.Height(look.Form,look.Spread/26.0,scale);

    // How many times the light field was computed, for the tests.
    internal int Paints {get;private set;}
    // The pose in the bitmap now; not a number when the shape or the colors changed since.
    private (double Drift,double Along) painted=(double.NaN,double.NaN);
    private void PaintField()
    {
        if(look==null||field.Empty)return;
        field.Paint(look.Form,shown,drift,along);painted=(drift,along);Paints++;
    }

    private static Pen Stroke(Brush brush,double width)=>new(brush,Math.Max(.5,width)){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};

    // New colors (a new song, a new accent) fade in over about a second instead of jumping.
    internal void SetColors(Color[] colors,bool now=false)
    {
        if(colors.Length==0)return;
        wanted=colors.ToArray();
        if(now||shown.Length==0){shown=wanted.ToArray();Paint();return;}
        // A palette with another number of colors starts from the current gradient read at the new stops, so it still fades.
        if(shown.Length!=wanted.Length){var from=shown;shown=Enumerable.Range(0,wanted.Length).Select(i=>Sample(from,wanted.Length==1?0:i/(double)(wanted.Length-1))).ToArray();Paint();}
    }

    private static Color Sample(Color[] colors,double at)
    {
        if(colors.Length==1)return colors[0];
        double place=Math.Clamp(at,0,1)*(colors.Length-1);int index=Math.Min((int)place,colors.Length-2);
        return FrameGlowPresets.Mix(colors[index],colors[index+1],place-index);
    }

    private void Paint()
    {
        if(shown.Length==0)return;
        painted=(double.NaN,double.NaN);
        var stops=new GradientStopCollection();var bright=new GradientStopCollection();
        bool repeat=look?.Repeat==true;
        int count=shown.Length;
        for(int i=0;i<count;i++)
        {
            double offset=repeat?i/(double)count:count==1?0:i/(double)(count-1);
            stops.Add(new GradientStop(shown[i],offset));bright.Add(new GradientStop(FrameGlowPresets.Mix(shown[i],Colors.White,.38),offset));
        }
        if(repeat){stops.Add(new GradientStop(shown[0],1));bright.Add(new GradientStop(FrameGlowPresets.Mix(shown[0],Colors.White,.38),1));}
        if(count==1){stops.Add(new GradientStop(shown[0],1));bright.Add(new GradientStop(FrameGlowPresets.Mix(shown[0],Colors.White,.38),1));}
        flow.GradientStops=stops;core.GradientStops=bright;
        var head=FrameGlowPresets.Mix(shown[^1],Colors.White,.55);
        spot.GradientStops=new GradientStopCollection{new(Color.FromArgb(255,head.R,head.G,head.B),0),new(Color.FromArgb(150,shown[0].R,shown[0].G,shown[0].B),.45),new(Color.FromArgb(0,shown[0].R,shown[0].G,shown[0].B),1)};
    }

    // Moves the glow to the given moment. level is the music (0–1) or null when nothing plays.
    internal void Animate(double time,double? level,bool still)
    {
        if(Empty||look==null)return;
        double dt=double.IsNaN(lastTime)?0:Math.Clamp(time-lastTime,0,.25);lastTime=time;
        if(Blending)
        {
            double step=dt<=0?1:1-Math.Exp(-dt/.35);
            for(int i=0;i<shown.Length;i++){var next=FrameGlowPresets.Mix(shown[i],wanted[i],step);shown[i]=Close(next,wanted[i])||next==shown[i]?wanted[i]:next;}
            Paint();
        }
        double speed=look.Speed,t=still?0:time;
        double strength=look.Motion switch
        {
            FrameGlowMotion.Breathe=>.6+.4*(.5+.5*Math.Sin(t*1.25*speed)),
            FrameGlowMotion.Comet=>.42,
            FrameGlowMotion.Flow=>.9+.1*Math.Sin(t*.8*speed),
            _=>1
        };
        if(level is double music&&look.Music>0)strength*=1-look.Music*.4+look.Music*.75*Math.Clamp(music,0,1);
        bool moving=!still&&look.Motion!=FrameGlowMotion.Still;
        // A standing glow rests in a pose where its waves are apart.
        drift=moving?t*speed*(look.Motion==FrameGlowMotion.Breathe?.6:1):5;
        along=-1;
        if(!still&&look.Motion!=FrameGlowMotion.Still)shift.X=(t*speed*70*scale)%(period*2);
        else shift.X=0;
        if(look.Motion==FrameGlowMotion.Comet)
        {
            // Runs from one end to the other and back, slowing near the ends.
            double phase=still?.5:(t*speed*.11)%2;along=phase<1?phase:2-phase;along=along*along*(3-2*along);
            spot.Center=spot.GradientOrigin=new Point(area.Left+area.Width*(.04+.92*along),cometY);
            comet.Opacity=Math.Clamp(level is double beat&&look.Music>0?.75+.5*beat:1,0,1);
        }
        Strength=Math.Clamp(strength,0,1.2);
        root.Opacity=Math.Clamp(look.Opacity*Strength,0,1);
        // A glow that stands still keeps its bitmap: the pose is the same every time.
        if(painted!=(drift,along))PaintField();
    }

    private static bool Close(Color a,Color b)=>Math.Abs(a.R-b.R)<3&&Math.Abs(a.G-b.G)<3&&Math.Abs(a.B-b.B)<3;
}
