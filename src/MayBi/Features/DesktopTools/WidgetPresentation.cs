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
    internal static readonly string[] CustomStyles=["Standard","Segmented","Minimal"];
    internal static string CustomStyle(string? id)=>CustomStyles.Contains(id)?id!:"Standard";
    internal static string CustomStyleCaption(string id)=>CustomStyle(id) switch
    {"Segmented"=>"Segmented tiles","Minimal"=>"Minimal tiles",_=>"Original widget"};
    internal static double CompactTileSize(int width,bool compact)
    {
        double available=Math.Clamp(width,160,340)-(compact?16:24)-4;
        int columns=Math.Clamp((int)(available/70),2,4);
        return Math.Min(96,available/columns-6);
    }
    internal static double? MeterValue(double? value)=>value.HasValue&&double.IsFinite(value.Value)?Math.Clamp(value.Value,0,100):null;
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
        next=WidgetPresentation.MeterValue(next);
        if(value==next&&Equals(paint,color))return;value=next;paint=color;InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);if(value is double amount)Draw(dc,RenderSize,amount,paint,ring,Accessibility.HighContrast);
    }
    internal static void Draw(DrawingContext dc,Size size,double amount,Brush paint,bool ring,bool highContrast)
    {
        if(WidgetPresentation.MeterValue(amount) is not double valid||size.Width<=0||size.Height<=0)return;
        double fraction=valid/100d;var track=new SolidColorBrush(highContrast?SystemColors.WindowTextColor:Color.FromArgb(48,160,160,160));track.Freeze();
        if(!ring){var bounds=new Rect(0,0,size.Width,size.Height);dc.DrawRoundedRectangle(highContrast?null:track,highContrast?new Pen(paint,1):null,bounds,2,2);if(fraction>0)dc.DrawRoundedRectangle(paint,null,new Rect(0,0,size.Width*fraction,size.Height),2,2);return;}
        double r=Math.Max(0,Math.Min(size.Width,size.Height)/2-2.5);if(r==0)return;Point c=new(size.Width/2,size.Height/2);var pen=new Pen(paint,3){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        dc.DrawEllipse(null,new Pen(highContrast?paint:track,highContrast?1:3),c,r,r);if(fraction<=0)return;if(fraction>=.999){dc.DrawEllipse(null,pen,c,r,r);return;}
        double theta=2*Math.PI*fraction-Math.PI/2;var arc=new StreamGeometry();using(var g=arc.Open()){g.BeginFigure(new Point(c.X,c.Y-r),false,false);g.ArcTo(new Point(c.X+r*Math.Cos(theta),c.Y+r*Math.Sin(theta)),new Size(r,r),0,fraction>.5,SweepDirection.Clockwise,true,false);}arc.Freeze();dc.DrawGeometry(null,pen,arc);
    }
}

// The compact background updates only when a sample changes. It never owns a
// clock or sampler, and its low-opacity ink cannot obscure the semantic icon.
internal sealed class WidgetCompactFill(bool segmented):FrameworkElement
{
    private double? value;
    private Brush paint=Brushes.White;
    internal void Update(double? next,Brush color)
    {
        next=WidgetPresentation.MeterValue(next);
        Visibility=next.HasValue?Visibility.Visible:Visibility.Collapsed;
        if(value==next&&Equals(paint,color))return;
        value=next;paint=color;InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if(value is double amount)Draw(dc,RenderSize,amount,paint,segmented,Accessibility.HighContrast);
    }
    internal static void Draw(DrawingContext dc,Size size,double amount,Brush paint,bool segmented,bool highContrast)
    {
        if(WidgetPresentation.MeterValue(amount) is not double valid||size.Width<=0||size.Height<=0)return;
        double fraction=valid/100;
        if(segmented)
        {
            const int count=8;
            double gap=2,width=Math.Max(0,(size.Width-12-gap*(count-1))/count);
            for(int index=0;index<count;index++)
            {
                var rect=new Rect(6+index*(width+gap),Math.Max(0,size.Height-10),width,4);
                if(highContrast)dc.DrawRoundedRectangle(null,new Pen(paint,1),rect,1,1);
                else{dc.PushOpacity(.18);dc.DrawRoundedRectangle(paint,null,rect,1,1);dc.Pop();}
                double part=Math.Clamp(fraction*count-index,0,1);
                if(part>0)dc.DrawRoundedRectangle(paint,null,new Rect(rect.X,rect.Y,rect.Width*part,rect.Height),1,1);
            }
        }
        else if(fraction>0)
        {
            // High contrast uses a small solid level strip instead of tinting
            // the readable system foreground/background combination.
            var rect=highContrast?new Rect(0,size.Height*(1-fraction),3,size.Height*fraction):new Rect(0,size.Height*(1-fraction),size.Width,size.Height*fraction);
            dc.PushOpacity(highContrast?1:.16);dc.DrawRectangle(paint,null,rect);dc.Pop();
        }
    }
}
