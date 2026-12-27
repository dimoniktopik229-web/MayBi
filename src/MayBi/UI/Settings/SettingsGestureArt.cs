using System.Windows;
using System.Windows.Media;

namespace MayBi;

// The small drawings on the gesture cards of the Controls page (mockup v2-03): the island on a dark tile and the
// motion under it. Every gesture has its own drawing; what the person does is light, what moves is the accent.
internal sealed class SettingsGestureArt:FrameworkElement
{
    internal enum Motion { Wheel,MiddleClick,Hover,Dwell,Swipe,ShiftWheel,DropFile,Detach,CoverClick,CoverHold }

    private const double Side=72;
    private readonly Motion motion;

    internal SettingsGestureArt(Motion motion)
    {
        this.motion=motion;
        Width=Height=Side;IsHitTestVisible=false;VerticalAlignment=VerticalAlignment.Center;
    }

    private static Pen Line(Brush brush,double width)=>new(brush,width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};

    protected override void OnRender(DrawingContext dc)
    {
        bool contrast=Accessibility.HighContrast;
        var accent=SettingsTheme.NeutralAccent;
        var light=SettingsTheme.Quiet;
        var island=contrast?SystemColors.WindowTextBrush:Brushes.Black;
        var action=Line(accent,1.9);
        var hand=Line(light,1.7);
        dc.DrawRoundedRectangle(SettingsTheme.Void,new Pen(SettingsTheme.Line,1),new Rect(.5,.5,Side-1,Side-1),12,12);
        // The island hangs from the tile's upper edge, as it hangs from the screen's.
        double width=motion==Motion.Hover?50:motion==Motion.Dwell?56:42,height=motion==Motion.Hover?24:motion==Motion.Dwell?31:14;
        dc.PushTransform(new TranslateTransform((Side-width)/2,1));
        dc.DrawGeometry(island,motion is Motion.Hover or Motion.Dwell?Line(accent,1.2):null,IslandGeometry.Create(width,height,7,true));
        dc.Pop();
        switch(motion)
        {
            case Motion.Wheel:
                Mouse(dc,hand,24,28);
                dc.DrawLine(action,new(33,35),new(33,41));
                Arrow(dc,action,new(54,30),new(54,54));
                break;
            case Motion.MiddleClick:
                Mouse(dc,hand,27,30);
                dc.DrawRoundedRectangle(accent,null,new Rect(33.6,34,4.8,9),2.4,2.4);
                dc.DrawLine(action,new(20,27),new(23.5,30.5));dc.DrawLine(action,new(52,27),new(48.5,30.5));dc.DrawLine(action,new(17,37),new(21,37));dc.DrawLine(action,new(55,37),new(51,37));
                break;
            case Motion.Hover:
                Row(dc,light,22,11,28);
                Pointer(dc,34,38);
                break;
            case Motion.Dwell:
                Row(dc,light,20,9,32);Row(dc,accent,20,16,24);Row(dc,accent,20,22,28);
                Pointer(dc,20,43);
                dc.DrawEllipse(null,hand,new(49,53),9,9);
                dc.DrawLine(action,new(49,53),new(49,47.5));dc.DrawLine(action,new(49,53),new(53,55));
                break;
            case Motion.Swipe:
                dc.DrawEllipse(light,null,new(18,44),5,5);
                Arrow(dc,action,new(27,44),new(56,44));
                break;
            case Motion.ShiftWheel:
                dc.DrawRoundedRectangle(null,hand,new Rect(10,33,22,18),4,4);
                var shift=new StreamGeometry();
                using(var c=shift.Open()){c.BeginFigure(new(21,36.5),true,true);c.PolyLineTo([new(26,42),new(23,42),new(23,47),new(19,47),new(19,42),new(16,42)],true,true);}
                dc.DrawGeometry(light,null,shift);
                Mouse(dc,hand,41,28);
                dc.DrawLine(action,new(50,35),new(50,41));
                Arrow(dc,action,new(43,62),new(58,62),3.4);
                break;
            case Motion.DropFile:
                var page=new StreamGeometry();
                using(var c=page.Open()){c.BeginFigure(new(26,36),true,true);c.PolyLineTo([new(39,36),new(46,43),new(46,63),new(26,63)],true,true);}
                dc.DrawGeometry(contrast?light:UI.Brush("#5B93E8"),Line(contrast?light:UI.Brush("#5B93E8"),2),page);
                dc.DrawLine(Line(Brushes.White,1.6),new(31,50),new(41,50));dc.DrawLine(Line(Brushes.White,1.6),new(31,56),new(38,56));
                Arrow(dc,action,new(36,31),new(36,19),4);
                break;
            case Motion.Detach:
                dc.DrawLine(Line(accent,2.2),new(32,11),new(40,11));
                Arrow(dc,action,new(28,20),new(36,33),4);
                dc.DrawRoundedRectangle(SettingsTheme.CardRaised,hand,new Rect(26,38,36,25),6,6);
                Row(dc,light,32,46,14);Row(dc,accent,32,53,23);
                break;
            case Motion.CoverClick:
                Cover(dc,contrast,24,27,24);
                var play=new StreamGeometry();
                using(var c=play.Open()){c.BeginFigure(new(33,33.5),true,true);c.PolyLineTo([new(41,39),new(33,44.5)],true,true);}
                dc.DrawGeometry(Brushes.White,Line(Brushes.White,1.5),play);
                Pointer(dc,43,46);
                break;
            default:
                Cover(dc,contrast,26,33,20);
                Row(dc,Brushes.White,31,39,10);Row(dc,Brushes.White,31,43,10);Row(dc,Brushes.White,31,47,10);
                dc.DrawEllipse(null,Line(SettingsTheme.Line,2.4),new(36,43),19,19);
                var held=new StreamGeometry();
                using(var c=held.Open()){c.BeginFigure(new(36,24),false,false);c.ArcTo(new(17,43),new Size(19,19),0,true,SweepDirection.Clockwise,true,true);}
                dc.DrawGeometry(null,Line(accent,2.4),held);
                break;
        }
    }

    private static void Mouse(DrawingContext dc,Pen pen,double x,double y)=>dc.DrawRoundedRectangle(null,pen,new Rect(x,y,18,28),9,9);
    private static void Row(DrawingContext dc,Brush brush,double x,double y,double width)=>dc.DrawRoundedRectangle(brush,null,new Rect(x,y-1.25,width,2.5),1.25,1.25);

    private static void Cover(DrawingContext dc,bool contrast,double x,double y,double side)
        =>dc.DrawRoundedRectangle(contrast?SystemColors.HighlightBrush:new LinearGradientBrush(Color.FromRgb(0xF0,0x9A,0x74),Color.FromRgb(0xA5,0x4E,0x62),50),null,new Rect(x,y,side,side),6,6);

    private static void Arrow(DrawingContext dc,Pen pen,Point from,Point to,double head=5)
    {
        dc.DrawLine(pen,from,to);
        var along=to-from;along.Normalize();
        var across=new Vector(-along.Y,along.X);
        dc.DrawLine(pen,to,to-along*head+across*head);
        dc.DrawLine(pen,to,to-along*head-across*head);
    }

    private static void Pointer(DrawingContext dc,double x,double y)
    {
        var shape=new StreamGeometry();
        using(var c=shape.Open())
        {
            c.BeginFigure(new(x,y),true,true);
            c.PolyLineTo([new(x,y+17),new(x+4.4,y+13),new(x+7.4,y+19.5),new(x+10.6,y+18),new(x+7.6,y+11.8),new(x+13,y+11.4)],true,true);
        }
        dc.DrawGeometry(SettingsTheme.Bone,new Pen(SettingsTheme.Void,1),shape);
    }
}
