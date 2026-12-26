using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// The preview card: the top of a screen with the island and the capsules, lit by the real glow.
internal sealed class FrameGlowPreview:FrameworkElement
{
    private static readonly Brush Glass=Frozen(new LinearGradientBrush(Color.FromRgb(20,21,26),Color.FromRgb(2,3,5),90));
    private static readonly Pen Rim=Frozen(new Pen(new SolidColorBrush(Color.FromArgb(40,255,255,255)),.8));
    private readonly FrameGlowScene scene=new();
    private readonly System.Diagnostics.Stopwatch clock=new();
    private FrameGlowLook? look;
    private bool edge=true,island=true,left,right,activities,activityShown,running,dirty=true;
    private double span=1,lastFrame=-1;
    private Size built;
    private readonly List<Geometry> shapes=new();

    internal FrameGlowPreview()
    {
        ClipToBounds=true;Focusable=false;IsHitTestVisible=false;
        Loaded+=(_,_)=>Start();Unloaded+=(_,_)=>Stop();
        IsVisibleChanged+=(_,_)=>{if(IsVisible)Start();else Stop();};
    }

    private static T Frozen<T>(T value) where T:Freezable{value.Freeze();return value;}

    internal void Configure(FrameGlowLook look,bool edge,bool island,bool left,bool right,bool activities,double span,bool activityShown)
    {
        this.look=look;this.edge=edge;this.island=island;this.left=left;this.right=right;this.activities=activities;this.span=span;this.activityShown=activityShown;
        dirty=true;InvalidateVisual();
    }

    // Everything fits a narrow card by getting smaller together.
    // The right end stays clear of the preview's own buttons.
    internal static double Unit(double width,bool activity)=>Math.Min(1.15,width/(activity?838:668));

    // The island and capsules as they hang from the top of a screen of the given width; the activity stands between the island and the right capsule.
    internal static (Rect Island,Rect Left,Rect Right,Rect Activity) Places(double width,double unit,bool shown=true)
    {
        double island=190*unit,capsule=112*unit,activity=58*unit,gap=12*unit,center=width/2;
        double right=center+island/2+gap;
        return (new(center-island/2,0,island,36*unit),new(center-island/2-gap-capsule,0,capsule,33*unit),new(shown?right+activity+gap:right,0,capsule,33*unit),new(right,0,activity,33*unit));
    }

    private static (Geometry Island,Geometry Left,Geometry Right,Geometry Activities) Layout(double width,double unit,bool shown=true)
    {
        var (island,left,right,activity)=Places(width,unit,shown);
        Geometry Hanging(Rect place,double radius)=>IslandGeometry.Create(place.Width,place.Height,radius*unit,true,place.X);
        return (Hanging(island,16),Hanging(left,15),Hanging(right,15),Hanging(activity,14));
    }

    private void Rebuild(Size size)
    {
        dirty=false;built=size;shapes.Clear();
        if(look==null||size.Width<20||size.Height<20){scene.Build(Geometry.Empty,Rect.Empty,1,look??FrameGlowLook.From(new Settings(),Colors.White),0);return;}
        var (islandShape,leftShape,rightShape,activityShape)=Layout(size.Width,Unit(size.Width,activityShown),activityShown);
        if(island)shapes.Add(islandShape);
        if(left)shapes.Add(leftShape);
        if(right)shapes.Add(rightShape);
        if(activities)shapes.Add(activityShape);
        var region=FrameGlowShape.Build(new Rect(0,0,size.Width,size.Height),edge,span,size.Width/2,1,shapes);
        var band=edge?FrameGlowShape.Band(new Rect(0,0,size.Width,size.Height),span,size.Width/2,1,island?islandShape.Bounds:Rect.Empty,shapes):null;
        scene.Build(region,new Rect(0,0,size.Width,size.Height),1,look,18,band);
        // Parts that don't glow are still drawn, so the picture stays a real screen.
        shapes.Clear();shapes.Add(islandShape);shapes.Add(leftShape);shapes.Add(rightShape);if(activityShown)shapes.Add(activityShape);
    }

    private void Start()
    {
        if(running||!IsVisible)return;
        running=true;clock.Start();
        System.Windows.Media.CompositionTarget.Rendering+=Frame;
    }

    private void Stop()
    {
        if(!running)return;
        running=false;clock.Stop();
        System.Windows.Media.CompositionTarget.Rendering-=Frame;
    }

    // A made-up beat, so "Breathe with the music" can be seen without music.
    private static double Beat(double time)=>.35+.65*Math.Pow(Math.Abs(Math.Sin(time*3.2)),4);

    private void Frame(object? sender,EventArgs e)
    {
        double now=clock.Elapsed.TotalSeconds;
        if(now-lastFrame<1/60.0*.8)return;
        lastFrame=now;
        if(dirty||built!=RenderSize){InvalidateVisual();return;}
        scene.Animate(now,look?.Music>0?Beat(now):null,!Motion.Enabled);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var size=RenderSize;
        dc.DrawRectangle(Brushes.Transparent,null,new Rect(size));
        if(dirty||built!=size)Rebuild(size);
        scene.Animate(clock.Elapsed.TotalSeconds,look?.Music>0?Beat(clock.Elapsed.TotalSeconds):null,!Motion.Enabled);
        if(!scene.Empty)dc.DrawDrawing(scene.Drawing);
        foreach(var shape in shapes)dc.DrawGeometry(Glass,Rim,shape);
    }

    // A picture of the light for a tile: the chosen parts glow, all of them are drawn.
    internal static BitmapSource Picture(FrameGlowLook look,Size size,double unit,IReadOnlyCollection<string> parts,double span,bool whole=false)
    {
        const double Scale=2;
        var (island,left,right,activity)=Layout(size.Width,unit);
        if(whole)
        {
            // The "What glows" tiles of mockup 13: everything fits in, the activity is a small one under the island.
            double width=size.Width,height=size.Height;
            Geometry Hanging(double x,double w,double h)=>IslandGeometry.Create(w,h,h*.45,true,x);
            island=Hanging(width*.33,width*.34,height*.34);left=Hanging(width*.05,width*.22,height*.3);right=Hanging(width*.73,width*.22,height*.3);
            activity=parts.Contains("Activities")?new RectangleGeometry(new Rect(width*.33,height*.55,width*.34,height*.32),height*.16,height*.16):Geometry.Empty;
        }
        var lit=new List<Geometry>();
        foreach(var (id,shape) in new[]{("Island",island),("LeftCapsule",left),("RightCapsule",right),("Activities",activity)})
            if(parts.Contains(id))lit.Add(shape);
        bool edge=parts.Contains("Edge");
        var screen=new Rect(size);
        var scene=new FrameGlowScene();
        var region=FrameGlowShape.Build(screen,edge,span,size.Width/2,unit,lit);
        var band=edge?FrameGlowShape.Band(screen,span,size.Width/2,unit,parts.Contains("Island")?island.Bounds:Rect.Empty,lit):null;
        scene.Build(region,screen,unit,look,18*unit,band);
        // A comet caught in a still picture stands at the island, where it is brightest.
        scene.Animate(1.7,null,look.Motion==FrameGlowMotion.Comet);
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(Scale,Scale));
            dc.PushClip(new RectangleGeometry(screen));
            dc.DrawDrawing(scene.Drawing);
            foreach(var shape in new[]{island,left,right,activity})dc.DrawGeometry(Glass,null,shape);
            // The activity's own light: a soft ring and a bright edge around the small pill.
            if(whole&&!activity.IsEmpty())
            {
                dc.DrawGeometry(null,new Pen(new SolidColorBrush(Color.FromArgb(46,255,255,255)),7),activity);
                dc.DrawGeometry(null,new Pen(new SolidColorBrush(Color.FromArgb(170,255,255,255)),1.2),activity);
            }
            var time=new FormattedText("12:30",System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal),12.5*Math.Max(unit,.8),Brushes.White,Scale);
            dc.DrawText(time,new Point(size.Width/2-time.Width/2,(whole?size.Height*.17:18*unit)-time.Height/2));
            if(whole&&parts.Contains("Activities"))
            {
                var loading=new FormattedText("↓ 64 %",System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),9.5,Brushes.White,1);
                dc.DrawText(loading,new Point(size.Width/2-loading.Width/2,size.Height*.71-loading.Height/2));
            }
            dc.Pop();dc.Pop();
        }
        var bitmap=new RenderTargetBitmap((int)(size.Width*Scale),(int)(size.Height*Scale),96,96,PixelFormats.Pbgra32);
        bitmap.Render(visual);bitmap.Freeze();
        return bitmap;
    }
}
