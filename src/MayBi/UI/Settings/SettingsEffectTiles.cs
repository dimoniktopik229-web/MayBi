using System;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

// The still picture on an effect tile: the particles spread evenly over the whole card, as in the mockup.
internal sealed class EffectTileArt:FrameworkElement
{
    private readonly string kind;
    internal EffectTileArt(string kind){this.kind=kind;IsHitTestVisible=false;}

    private static readonly Geometry Petal=Geometry.Parse("M0,-6 C3.6,-5.4 5.2,-1.4 4.2,2.2 C3.4,4.8 1.2,6 0,6.4 C-1.2,6 -3.4,4.8 -4.2,2.2 C-5.2,-1.4 -3.6,-5.4 0,-6 Z");
    private static readonly Geometry Leaf=Geometry.Parse("M0,-7 C4,-4.5 4.6,2 0,7 C-4.6,2 -4,-4.5 0,-7 Z");
    private static Brush Solid(byte a,byte r,byte g,byte b){var brush=new SolidColorBrush(Color.FromArgb(a,r,g,b));brush.Freeze();return brush;}
    private static Brush Soft(Color color,double middle)
    {
        var brush=new RadialGradientBrush(new GradientStopCollection{new(color,0),new(Color.FromArgb((byte)(color.A*middle),color.R,color.G,color.B),.55),new(Color.FromArgb(0,color.R,color.G,color.B),1)});
        brush.Freeze();return brush;
    }

    protected override void OnRender(DrawingContext dc)
    {
        double width=ActualWidth,height=ActualHeight;
        if(width<1||height<1)return;
        var random=new Random(kind.Length*31+kind[0]);
        // One particle per cell, moved about inside it: even cover with no clumps and no rows.
        void Scatter(double cell,double top,double bottom,Action<Point,double> draw)
        {
            int columns=Math.Max(1,(int)Math.Round(width/cell)),rows=Math.Max(1,(int)Math.Round(height*(bottom-top)/cell));
            double w=width/columns,h=height*(bottom-top)/rows;
            for(int row=0;row<rows;row++)
            for(int column=0;column<columns;column++)
                draw(new Point((column+random.NextDouble())*w,height*top+(row+random.NextDouble())*h),random.NextDouble());
        }
        void Shape(Geometry shape,Brush fill,Point at,double turn,double size,double narrow=1)
        {
            var matrix=Matrix.Identity;matrix.Scale(size*narrow,size*.8/narrow);matrix.Rotate(turn);matrix.Translate(at.X,at.Y);
            dc.PushTransform(new MatrixTransform(matrix));dc.DrawGeometry(fill,null,shape);dc.Pop();
        }
        switch(kind)
        {
            case "Sakura":
                Brush pink=Solid(255,255,160,190),pale=Solid(255,255,200,216);
                Scatter(29,0,1,(at,tone)=>Shape(Leaf,tone<.6?pink:pale,at,random.NextDouble()*360,.6+tone*.25,.62));
                break;
            case "Leaves":
                Brush[] autumn=[Solid(255,250,184,40),Solid(255,245,132,28),Solid(255,226,88,30),Solid(255,255,160,36)];
                Scatter(34,0,1,(at,tone)=>Shape(Leaf,autumn[(int)(tone*autumn.Length)],at,random.NextDouble()*360,.65+random.NextDouble()*.35));
                break;
            case "Fireflies":
                Brush glow=Soft(Color.FromArgb(150,214,240,110),.35),core=Solid(255,247,255,170);
                Scatter(24,.42,.98,(at,tone)=>{dc.DrawEllipse(glow,null,at,3.5+tone*3,3.5+tone*3);dc.DrawEllipse(core,null,at,.8+tone*.8,.8+tone*.8);});
                break;
            case "Stars":
                Brush star=Solid(215,240,244,255);
                Scatter(19,0,.62,(at,tone)=>dc.DrawEllipse(star,null,at,.4+tone*.7,.4+tone*.7));
                var ray=new Pen(Solid(235,255,255,255),.8);ray.Freeze();
                Brush halo=Soft(Color.FromArgb(120,210,225,255),.3);
                Scatter(48,.05,.5,(at,tone)=>
                {
                    double reach=3+tone*2.5;
                    dc.DrawEllipse(halo,null,at,reach,reach);
                    dc.DrawLine(ray,new(at.X-reach,at.Y),new(at.X+reach,at.Y));dc.DrawLine(ray,new(at.X,at.Y-reach),new(at.X,at.Y+reach));
                    dc.DrawEllipse(Brushes.White,null,at,1.3,1.3);
                });
                break;
            case "Fog":
                // Ragged banks, layer on layer over the lower half; the mountain stays in sight above them.
                Brush bank=Soft(Color.FromArgb(120,228,233,240),.6),thin=Soft(Color.FromArgb(75,228,233,240),.5);
                dc.DrawRectangle(new LinearGradientBrush(Color.FromArgb(0,224,231,238),Color.FromArgb(130,224,231,238),90),null,new Rect(0,height*.5,width,height*.5));
                Scatter(13,.52,.98,(at,tone)=>dc.DrawEllipse(tone<.5?bank:thin,null,at,8+random.NextDouble()*17,3+random.NextDouble()*6));
                Scatter(21,.6,1,(at,tone)=>dc.DrawEllipse(thin,null,at,20+tone*22,3+random.NextDouble()*4));
                break;
        }
    }
}
