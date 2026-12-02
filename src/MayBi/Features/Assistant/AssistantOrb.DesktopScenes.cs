using System;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class AssistantOrb
{
    private static void Arm(DrawingContext dc,Pen pen,Point from,Point elbow,Point hand)
    {var path=new StreamGeometry();using(var g=path.Open()){g.BeginFigure(from,false,false);g.QuadraticBezierTo(elbow,hand,true,false);}dc.DrawGeometry(null,pen,path);dc.DrawEllipse(pen.Brush,null,hand,3.1,3.1);}
    private void DrawDesktopSceneEffects(DrawingContext dc,PetCue cue,double p,Brush ink,bool quiet)
    {
        double reveal=quiet?1:Math.Min(1,Math.Min(p/.13,(1-p)/.15));
        double reach=quiet?.9:Pulse(p,.06,.45,.92);
        var arm=new Pen(ink,3.4){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        dc.PushClip(new RectangleGeometry(new Rect(-28,-28,156,156),10,10));dc.PushOpacity(Math.Clamp(reveal,0,1));
        if(cue==PetCue.CpuPeak)
        {
            // A tiny hand wipes the same forehead the eyes look toward.
            double handX=78-25*reach+(quiet?0:7*Math.Sin(p*Math.PI*3)*reach),handY=48-31*reach;
            Arm(dc,arm,new(84,57),new(109,25),new(handX,handY));
            dc.DrawLine(new Pen(Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#A9DDE8"),4.5),new(handX-6,handY+3),new(handX+4,handY+3));
            if(!quiet)for(int i=0;i<3;i++)
            {double q=(p*1.35+i*.22)%1,x=93+i*7,y=21+q*42;dc.PushOpacity(Math.Sin(q*Math.PI));dc.DrawEllipse(UI.Brush("#A9DDE8"),null,new(x,y),1.8,3.5);dc.Pop();}
        }
        else if(cue==PetCue.Download)
        {
            double boxX=52+(quiet?0:8*Math.Sin(p*Math.PI)),boxY=73-(quiet?0:7*Math.Sin(p*Math.PI));
            var box=new Rect(boxX-18,boxY-11,36,27);var boxInk=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#C7AB7C");
            dc.DrawRoundedRectangle(boxInk,new Pen(ink,2),box,3,3);dc.DrawLine(new Pen(body,1.4),new(boxX,box.Top),new(boxX,box.Top+10));dc.DrawLine(new Pen(body,1.4),new(box.Left,box.Top+8),new(box.Right,box.Top+8));
            Arm(dc,arm,new(18,60),new(15,82),new(box.Left+2,boxY+4));Arm(dc,arm,new(84,60),new(93,82),new(box.Right-2,boxY+4));
            if(!quiet)for(int i=0;i<3;i++)
            {double q=Math.Clamp((p-.12-i*.1)/.65,0,1);dc.PushOpacity(Math.Sin(q*Math.PI));dc.DrawRoundedRectangle(ink,null,new Rect(81+19*q+i*2,45-23*Math.Sin(q*Math.PI)+i*9,5,7),1,1);dc.Pop();}
        }
        else
        {
            double bounce=quiet?0:Math.Abs(Math.Sin(p*Math.PI*3))*18;
            double ballX=quiet?106:94+14*Math.Sin(p*Math.PI),ballY=91-bounce;
            var ballInk=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#B8D6C8");
            dc.DrawEllipse(ballInk,new Pen(ink,1.4),new(ballX,ballY),8,8);dc.DrawLine(new Pen(body,1.3),new(ballX-6,ballY-3),new(ballX+6,ballY+3));
            Arm(dc,arm,new(85,60),new(109,57),new(95+8*reach,76-5*reach));
            if(!quiet&&p>.2&&p<.85){dc.DrawLine(new Pen(ink,1.8),new(109,98),new(118,98));dc.DrawLine(new Pen(ink,1.8),new(113,104),new(122,104));}
        }
        dc.Pop();dc.Pop();
    }
}
