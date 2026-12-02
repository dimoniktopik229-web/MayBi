using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

// Shared presentation choices for the library and desktop widgets. They never
// change the monitoring interval or allocate a second sampling engine.
internal static class WidgetPresentation
{
    internal static readonly string[] Sizes=["Mini","Standard","Wide"];
    internal static readonly string[] Meters=["Fill","Ring","Numbers"];
    internal static readonly string[] DesktopModes=["Always","Desktop","Library","Hover"];
    internal static readonly string[] LibraryModes=["Always","Editing","Hover"];
    internal static string Meter(string? id)=>Meters.Contains(id)?id!:"Fill";
    internal static string DesktopMode(string? id)=>DesktopModes.Contains(id)?id!:"Always";
    internal static string LibraryMode(string? id)=>LibraryModes.Contains(id)?id!:"Always";
    internal static int DesktopWidth(string? size)=>size switch{"Mini"=>180,"Wide"=>340,_=>220};
    internal static (int Width,int Height) PageSize(string? size)=>size switch{"Mini"=>(160,112),"Wide"=>(420,160),_=>(260,180)};
    internal static bool DesktopVisible(string? mode,bool library,bool external)=>DesktopMode(mode) switch
    {"Desktop"=>!library&&!external,"Library"=>library,_=>!library};
    internal static bool BodyVisible(string? mode,bool hover,bool editing=false)=>mode switch{"Hover"=>hover||editing,"Editing"=>editing,_=>true};
    internal static string ChoiceCaption(string id)=>id switch
    {"Mini"=>"Mini widget","Standard"=>"Standard widget","Wide"=>"Wide widget","Fill"=>"Meter fill","Ring"=>"Meter ring","Numbers"=>"Meter numbers","Desktop"=>"Desktop only","Library"=>"Library only","Hover"=>"On hover only","Editing"=>"While editing",_=>"Always"};
    internal static Brush Tint(string? id)=>Tint(id,MayFinderAppearance.Light);
    internal static Brush Tint(string? id,bool light)=>Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush(id switch
    {"Green"=>light?"#2B6841":"#A7D3B2","Amber"=>light?"#87581D":"#DFC08C","Violet"=>light?"#694A8C":"#BAA7D9","Blue"=>light?"#275F82":"#8AC2E4","Rose"=>light?"#864761":"#E2A4BC",_=>light?"#505050":"#F2F3F5"});
    internal static bool IsMeter(string id)=>id is "cpu" or "ram" or "gpu" or "disk" or "disk-activity" or "battery";
}

// A small vector meter rather than a bitmap or a perpetual animation. Updating
// the existing value invalidates exactly one drawing; hidden meters do no work.
internal sealed class WidgetVectorMeter:FrameworkElement
{
    private double? value;
    private Brush paint=Brushes.White;
    private readonly bool ring;
    internal WidgetVectorMeter(bool ring){this.ring=ring;Width=ring?27:double.NaN;Height=ring?27:4;IsHitTestVisible=false;SnapsToDevicePixels=true;}
    internal void Update(double? next,Brush color)
    {
        next=next.HasValue&&double.IsFinite(next.Value)?Math.Clamp(next.Value,0,100):null;
        if(value==next&&Equals(paint,color))return;value=next;paint=color;InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);if(value is not double amount||ActualWidth<=0||ActualHeight<=0)return;
        double fraction=amount/100d;var track=new SolidColorBrush(Accessibility.HighContrast?SystemColors.WindowTextColor:Color.FromArgb(48,160,160,160));track.Freeze();
        if(!ring){var bounds=new Rect(0,0,ActualWidth,ActualHeight);dc.DrawRoundedRectangle(track,null,bounds,2,2);if(fraction>0)dc.DrawRoundedRectangle(paint,null,new Rect(0,0,ActualWidth*fraction,ActualHeight),2,2);return;}
        double r=Math.Max(0,Math.Min(ActualWidth,ActualHeight)/2-2.5);if(r==0)return;Point c=new(ActualWidth/2,ActualHeight/2);var pen=new Pen(paint,3){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        dc.DrawEllipse(null,new Pen(track,3),c,r,r);if(fraction<=0)return;if(fraction>=.999){dc.DrawEllipse(null,pen,c,r,r);return;}
        double theta=2*Math.PI*fraction-Math.PI/2;var arc=new StreamGeometry();using(var g=arc.Open()){g.BeginFigure(new Point(c.X,c.Y-r),false,false);g.ArcTo(new Point(c.X+r*Math.Cos(theta),c.Y+r*Math.Sin(theta)),new Size(r,r),0,fraction>.5,SweepDirection.Clockwise,true,false);}arc.Freeze();dc.DrawGeometry(null,pen,arc);
    }
}
