using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// The top edge as the ribbon sees it: where it starts and ends, what it wraps (the island) and
// the outlines that keep their own soft halo. All in the same pixels as the glow window.
internal sealed record FrameGlowBand(Geometry Halo,double Left,double Right,Rect Island);

// A silk ribbon of light: three translucent waves that drift against each other. It is computed in a
// small bitmap and stretched over the edge, so it can never have a hard line, and a frame stays cheap.
internal sealed class FrameGlowRibbon
{
    private const int Rows=56,Layers=3;
    private static readonly double[] Bell=Table();
    private WriteableBitmap? bitmap;
    private byte[] pixels=[];
    private double[] ends=[];
    private double columnPixels=4,rowPixels=3,dipCenter,dipHalf,dipRows;

    internal ImageSource Source=>bitmap!;
    internal Rect Area {get;private set;}

    internal void Place(Rect area,FrameGlowBand band,double scale)
    {
        Area=area;
        int columns=(int)Math.Clamp(area.Width/(4*scale),96,640);
        if(bitmap==null||bitmap.PixelWidth!=columns)
        {
            bitmap=new WriteableBitmap(columns,Rows,96,96,PixelFormats.Pbgra32,null);
            pixels=new byte[columns*Rows*4];ends=new double[columns];
        }
        columnPixels=area.Width/columns;rowPixels=area.Height/Rows;
        double taper=Math.Max(1,(band.Right-band.Left)*.16);
        for(int x=0;x<columns;x++)
        {
            double at=area.Left+(x+.5)*columnPixels;
            ends[x]=Smooth(Math.Min(at-band.Left,band.Right-at)/taper);
        }
        // The ribbon dips under the island and passes around it. An island opened wide does not drag it down the screen.
        bool wraps=!band.Island.IsEmpty&&band.Island.Width>0;
        dipCenter=wraps?band.Island.Left+band.Island.Width/2-area.Left:0;
        dipHalf=wraps?band.Island.Width/2+46*scale:1;
        dipRows=wraps?Math.Clamp(band.Island.Bottom-area.Top,0,Math.Min(64*scale,area.Height*.5))/rowPixels:0;
    }

    // time moves the waves, music (0–1) swells them, comet (0–1 along the screen, or less than 0) lights one stretch.
    internal void Paint(Color[] colors,double time,double music,double strand,double comet)
    {
        if(bitmap==null||colors.Length==0)return;
        int columns=bitmap.PixelWidth,count=colors.Length;
        double swell=1+.45*Math.Clamp(music,0,1),spread=Math.Max(4,count);
        Span<double> centre=stackalloc double[Layers],width=stackalloc double[Layers],power=stackalloc double[Layers];
        Span<double> red=stackalloc double[Layers],green=stackalloc double[Layers],blue=stackalloc double[Layers];
        for(int x=0;x<columns;x++)
        {
            double u=(x+.5)/columns,a=Math.Tau*u;
            double phase=spread*u-.095*time+.19*Math.Sin(2*a+.18*time);
            double offset=((x+.5)*columnPixels-dipCenter)/dipHalf;
            double dip=dipRows*Math.Exp(-offset*offset*offset*offset);
            double light=comet<0?1:1+1.7*Gauss((u-comet)/.07);
            for(int j=0;j<Layers;j++)
            {
                double p=1.38*a+j*1.94-time*.29,q=2.8*a-j*1.12+time*.21;
                centre[j]=8+j*2.2+(4.4*Math.Sin(p)+2.6*Math.Sin(q))*swell+dip;
                width[j]=2.9+1.05*Math.Cos(q)+.7*Math.Sin(p)+.38*j;
                power[j]=(.37+.09*Math.Sin(a*3.2+j*2+time*.23))*light;
                double hue=phase+.34*j;int k=(int)Math.Floor(hue);double f=Smooth(hue-k);
                Color from=colors[((k%count)+count)%count],to=colors[(((k+1)%count)+count)%count];
                red[j]=from.R+f*(to.R-from.R);green[j]=from.G+f*(to.G-from.G);blue[j]=from.B+f*(to.B-from.B);
            }
            for(int y=0;y<Rows;y++)
            {
                double sum=0,r=0,g=0,b=0,shine=0;
                for(int j=0;j<Layers;j++)
                {
                    double d=(y-centre[j])/width[j];
                    double weight=power[j]*(Gauss(d)+.36*Gauss(d/2.9));
                    sum+=weight;r+=weight*red[j];g+=weight*green[j];b+=weight*blue[j];
                    shine+=power[j]*Gauss(d*2.2);
                }
                int at=4*(y*columns+x);
                double alpha=ends[x]*Smooth((Rows-1-y)/(Rows*.42))*(1-Math.Exp(-1.55*sum));
                if(alpha<=.002){pixels[at]=pixels[at+1]=pixels[at+2]=pixels[at+3]=0;continue;}
                // The silk catches the light along the middle of a wave.
                double white=Math.Clamp(shine*.3*strand,0,.55),tone=1/sum*(1-white),lift=255*white;
                pixels[at]=(byte)((b*tone+lift)*alpha);
                pixels[at+1]=(byte)((g*tone+lift)*alpha);
                pixels[at+2]=(byte)((r*tone+lift)*alpha);
                pixels[at+3]=(byte)(255*alpha);
            }
        }
        bitmap.WritePixels(new Int32Rect(0,0,columns,Rows),pixels,columns*4,0);
    }

    private static double Smooth(double value)
    {
        value=Math.Clamp(value,0,1);
        return value*value*(3-2*value);
    }

    private static double[] Table()
    {
        var table=new double[1025];
        for(int i=0;i<table.Length;i++){double v=i/256.0;table[i]=Math.Exp(-.5*v*v);}
        return table;
    }

    private static double Gauss(double v)
    {
        v=Math.Abs(v)*256;
        return v<1024?Bell[(int)v]:0;
    }
}
