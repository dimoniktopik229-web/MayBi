using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// The top edge as the glow sees it: where it starts and ends, what it wraps (the island) and
// the outlines that keep their own soft halo. All in the same pixels as the glow window.
internal sealed record FrameGlowBand(Geometry Halo,double Left,double Right,Rect Island);

// The light as a soft field that starts right at the edge and at every outline (the island, the capsules).
// The outline is blurred at a few sizes once per shape; a frame only mixes those blurs with colours that move,
// so it stays cheap, and the light has round corners and no seams wherever two outlines meet.
// Forms: Aura (soft halo; the bright line itself is drawn by the scene), Silk (three veils), Dawn (rays from the edge), Lights (drifting pools).
internal sealed class FrameGlowField
{
    private const double Cell=2;
    // Cells above the area: the edge band lies there, so the first row of the area is lit from above.
    private const int Above=2;
    private static readonly double[] Sizes=[3,7,16,32,64];
    private static readonly double[] Bell=Table(256,4,v=>Math.Exp(-.5*v*v));
    private static readonly double[] Fill=Table(128,8,v=>1-Math.Exp(-v));
    private WriteableBitmap? bitmap;
    private byte[] pixels=[];
    private int columns,rows;
    private bool[] solid=[];
    private float[] smooth=[];
    private float[][] blur=[];
    private double[] shadow=[],mod=[],pool=[];
    private double[][] red=[],green=[],blue=[],centre=[],width=[],power=[];
    private readonly List<(double Center,double Width)> parts=new();
    private double cellX=Cell,cellY=Cell,size=1,scale=1;

    internal ImageSource? Source=>bitmap;
    internal Rect Area {get;private set;}
    internal bool Empty=>bitmap==null;

    internal void Place(Geometry region,Rect area,double scale,double size)
    {
        Area=area;this.scale=Math.Max(.3,scale);this.size=Math.Clamp(size,.3,4);
        columns=(int)Math.Clamp(Math.Ceiling(area.Width/Cell),8,1600);
        rows=(int)Math.Clamp(Math.Ceiling(area.Height/Cell),4,600);
        cellX=area.Width/columns;cellY=area.Height/rows;
        if(bitmap==null||bitmap.PixelWidth!=columns||bitmap.PixelHeight!=rows){bitmap=new WriteableBitmap(columns,rows,96,96,PixelFormats.Pbgra32,null);pixels=new byte[columns*rows*4];}
        int total=rows+Above,count=total*columns;
        // The shape at cell size, with the strip just above the area where the edge band lies.
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())
        {
            var m=Matrix.Identity;m.Translate(-area.Left,-(area.Top-Above*cellY));m.Scale(1/cellX,1/cellY);
            dc.PushTransform(new MatrixTransform(m));
            dc.DrawGeometry(Brushes.White,null,region);
            dc.Pop();
        }
        var target=new RenderTargetBitmap(columns,total,96,96,PixelFormats.Pbgra32);target.Render(visual);
        var raw=new byte[count*4];target.CopyPixels(raw,columns*4,0);
        solid=new bool[count];
        var grid=new double[count];
        for(int i=0;i<count;i++){solid[i]=raw[i*4+3]>127;grid[i]=solid[i]?0:1e12;}
        Distance(grid,columns,total,cellX,cellY);
        // The light comes from a thin line along every outline: the cells that touch the shape.
        double touch=1.5*Math.Max(cellX,cellY);
        var line=new double[count];var far=new double[count];
        for(int i=0;i<count;i++){double d=Math.Sqrt(grid[i]);far[i]=solid[i]?0:Math.Min(d,400*this.scale);line[i]=!solid[i]&&d<=touch?1:0;}
        blur=new float[Sizes.Length][];
        for(int s=0;s<Sizes.Length;s++)
        {
            double sigma=Math.Max(.8,Sizes[s]*this.size*this.scale/cellY);
            var b=Blur(line,columns,total,sigma);
            // 1 right on a straight outline, whatever the size.
            double norm=Math.Sqrt(2*Math.PI)*sigma;
            var f=new float[count];
            for(int i=0;i<count;i++)f[i]=solid[i]?0:(float)(b[i]*norm);
            blur[s]=f;
        }
        var soft=Blur(far,columns,total,Math.Max(.8,5*this.scale/cellY));
        smooth=new float[count];
        for(int i=0;i<count;i++)smooth[i]=(float)soft[i];
        // Where the island and the capsules hang into the screen: Dawn leaves a soft shadow under them, Lights gathers there.
        var hang=new double[columns];
        for(int x=0;x<columns;x++)for(int y=Above;y<total;y++)if(solid[y*columns+x]){hang[x]=1;break;}
        parts.Clear();
        for(int x=0;x<columns;)
        {
            if(hang[x]==0){x++;continue;}
            int from=x;while(x<columns&&hang[x]>0)x++;
            parts.Add(((from+x)/2.0*cellX,(x-from)*cellX));
        }
        shadow=Blur(hang,columns,1,Math.Max(.8,14*this.scale/cellX),true);
        mod=new double[columns];pool=new double[columns];
        red=Jagged(3,columns);green=Jagged(3,columns);blue=Jagged(3,columns);centre=Jagged(3,columns);width=Jagged(3,columns);power=Jagged(3,columns);
    }

    internal static double Height(string form,double spread,double scale)=>Math.Clamp((form switch{"Dawn"=>240,"Lights"=>220,"Silk"=>150,_=>170})*spread,90,520)*scale;

    // time moves the light, comet (0–1 along the screen, or less than 0) lights one stretch.
    internal void Paint(string form,Color[] colors,double time,double comet)
    {
        if(bitmap==null||colors.Length==0||blur.Length==0)return;
        double w=Math.Max(1,Area.Width),t=time;
        bool silk=form=="Silk",dawn=form=="Dawn",lights=form=="Lights";
        int layers=silk?3:1;
        if(lights)
        {
            Array.Clear(pool);
            void Add(double center,double spread,double strength){for(int x=0;x<columns;x++){double v=((x+.5)*cellX-center)/spread;pool[x]+=strength*Gauss(v);}}
            Add(w*.17+60*scale*Math.Sin(t*.4),150*scale,.75);
            Add(w*.86+70*scale*Math.Sin(t*.33+1),170*scale,.75);
            double widest=0;foreach(var part in parts)widest=Math.Max(widest,part.Width);
            foreach(var (center,span) in parts)Add(center,Math.Max(80*scale,span*.63),span>=widest?1:.75);
        }
        for(int x=0;x<columns;x++)
        {
            double xp=(x+.5)*cellX,u=xp/w,xd=xp/scale;
            double boost=comet<0?1:1+1.7*Gauss((u-comet)/.07);
            double hue=form switch{"Silk"=>u*1.2-.04*t,"Dawn"=>u*.8-.02*t,"Lights"=>u*1.3-.03*t,_=>u*1.6-.05*t+.03*Math.Sin(u*6+t)};
            for(int j=0;j<layers;j++)
            {
                var c=Palette(colors,hue+.33*j);red[j][x]=c.R;green[j][x]=c.G;blue[j][x]=c.B;
            }
            if(silk)
            {
                double a=u*Math.Tau;
                for(int j=0;j<3;j++)
                {
                    centre[j][x]=Math.Max(3,6+6*j+7*Math.Sin(1.3*a+2.1*j-.3*t)+3*Math.Sin(3.1*a-1.1*j+.2*t))*size*scale;
                    width[j][x]=(4.5+1.8*Math.Cos(2.9*a-j)+1.2*j)*size*scale;
                    power[j][x]=(.22+.1*Math.Sin(3*a+2*j+.2*t))*boost;
                }
            }
            mod[x]=boost*(dawn?.75+.25*Math.Sin(xd/37+3*Math.Sin(xd/190+.3*t))*Math.Sin(xd/83-.2*t):lights?Math.Min(1.2,pool[x]):.85+.15*Math.Sin(u*9-1.3*t));
        }
        float[] b3=blur[0],b7=blur[1],b16=blur[2],b32=blur[3],b64=blur[4];
        for(int y=0;y<rows;y++)
        {
            double fade=Smooth((rows-1-y)/(rows*.3)),ypx=(y+.5)*cellY;
            double fall=dawn?Math.Exp(-ypx/(75*size*scale)):0,lift=Math.Clamp(ypx/(40*scale),0,1);
            int row=(y+Above)*columns;
            for(int x=0;x<columns;x++)
            {
                int i=row+x,at=4*(y*columns+x);
                if(solid[i]||fade<=0){pixels[at]=pixels[at+1]=pixels[at+2]=pixels[at+3]=0;continue;}
                double light,r=red[0][x],g=green[0][x],bl=blue[0][x];
                if(silk)
                {
                    double ds=smooth[i],sum=0,rs=0,gs=0,bs=0;
                    for(int j=0;j<3;j++)
                    {
                        double d=(ds-centre[j][x])/width[j][x];
                        double p=power[j][x]*(Gauss(d)+.25*Gauss(d/4));
                        sum+=p;rs+=p*red[j][x];gs+=p*green[j][x];bs+=p*blue[j][x];
                    }
                    if(sum>1e-4){r=rs/sum;g=gs/sum;bl=bs/sum;}
                    double sheen=Math.Clamp(sum-.25,0,1)*.5;
                    r+=(255-r)*sheen;g+=(255-g)*sheen;bl+=(255-bl)*sheen;
                    light=Filled(2.2*sum)*.9+.3*b16[i]+.2*b32[i];
                }
                else if(dawn)light=fall*mod[x]*(1-.55*shadow[x]*lift)+.35*b3[i]+.25*b16[i];
                else if(lights)light=mod[x]*(.8*b7[i]+.55*b32[i]+.35*b64[i]);
                else light=(.45*b3[i]+.55*b7[i]+.45*b16[i]+.3*b64[i])*mod[x];
                // Right at the outline Aura and Lights run hot, towards white.
                if(!silk&&!dawn){double white=Math.Clamp((b3[i]-.6)*.6,0,.45);r+=(255-r)*white;g+=(255-g)*white;bl+=(255-bl)*white;}
                double alpha=Filled((silk||dawn?2:lights?2.2:2.4)*light)*fade;
                if(alpha<=.002){pixels[at]=pixels[at+1]=pixels[at+2]=pixels[at+3]=0;continue;}
                pixels[at]=(byte)Math.Min(255,bl*alpha);
                pixels[at+1]=(byte)Math.Min(255,g*alpha);
                pixels[at+2]=(byte)Math.Min(255,r*alpha);
                pixels[at+3]=(byte)Math.Min(255,255*alpha);
            }
        }
        bitmap.WritePixels(new Int32Rect(0,0,columns,rows),pixels,columns*4,0);
    }

    // The colours as a ring: hue 0–1 runs through all of them and back to the first, with soft steps.
    private static Color Palette(Color[] colors,double hue)
    {
        int n=colors.Length;if(n==1)return colors[0];
        double place=(hue%1+1)%1*n;int k=(int)Math.Floor(place);double f=Smooth(place-k);
        Color a=colors[k%n],b=colors[(k+1)%n];
        return Color.FromRgb((byte)(a.R+(b.R-a.R)*f),(byte)(a.G+(b.G-a.G)*f),(byte)(a.B+(b.B-a.B)*f));
    }

    // Exact distance to the shape (Felzenszwalb), in pixels: grid holds 0 inside the shape and a huge number elsewhere, and gets squared distances.
    private static void Distance(double[] grid,int columns,int rows,double unitX,double unitY)
    {
        int n=Math.Max(columns,rows);
        var f=new double[n];var d=new double[n];var v=new int[n];var z=new double[n+1];
        for(int x=0;x<columns;x++)Line(grid,x,columns,rows,unitY,f,d,v,z);
        for(int y=0;y<rows;y++)Line(grid,y*columns,1,columns,unitX,f,d,v,z);
    }

    private static void Line(double[] grid,int start,int stride,int n,double unit,double[] f,double[] d,int[] v,double[] z)
    {
        for(int i=0;i<n;i++)f[i]=grid[start+i*stride];
        int k=0;v[0]=0;z[0]=double.NegativeInfinity;z[1]=double.PositiveInfinity;
        for(int q=1;q<n;q++)
        {
            double s=Meet(f,q,v[k],unit);
            while(s<=z[k]){k--;s=Meet(f,q,v[k],unit);}
            k++;v[k]=q;z[k]=s;z[k+1]=double.PositiveInfinity;
        }
        k=0;
        for(int q=0;q<n;q++)
        {
            while(z[k+1]<q*unit)k++;
            double gap=(q-v[k])*unit;d[q]=gap*gap+f[v[k]];
        }
        for(int i=0;i<n;i++)grid[start+i*stride]=d[i];
    }

    private static double Meet(double[] f,int q,int p,double unit)
    {
        double xq=q*unit,xp=p*unit;
        return (f[q]+xq*xq-(f[p]+xp*xp))/(2*(xq-xp));
    }

    // A Gaussian blur as three box blurs. Across, the ends repeat; down, nothing lies past the ends.
    private static double[] Blur(double[] source,int columns,int rows,double sigma,bool across=false)
    {
        var a=(double[])source.Clone();var b=new double[a.Length];
        foreach(int box in Boxes(sigma))
        {
            int r=(box-1)/2;
            Horizontal(a,b,columns,rows,r);
            if(across||rows==1){(a,b)=(b,a);continue;}
            Vertical(b,a,columns,rows,r);
        }
        return a;
    }

    private static void Horizontal(double[] from,double[] to,int columns,int rows,int r)
    {
        double scale=1.0/(2*r+1);
        for(int y=0;y<rows;y++)
        {
            int row=y*columns;
            double sum=(r+1)*from[row];
            for(int j=1;j<=r;j++)sum+=from[row+Math.Min(j,columns-1)];
            for(int x=0;x<columns;x++)
            {
                to[row+x]=sum*scale;
                sum+=from[row+Math.Min(x+r+1,columns-1)]-from[row+Math.Max(x-r,0)];
            }
        }
    }

    private static void Vertical(double[] from,double[] to,int columns,int rows,int r)
    {
        double scale=1.0/(2*r+1);
        for(int x=0;x<columns;x++)
        {
            double sum=0;
            for(int j=0;j<=r&&j<rows;j++)sum+=from[j*columns+x];
            for(int y=0;y<rows;y++)
            {
                to[y*columns+x]=sum*scale;
                if(y+r+1<rows)sum+=from[(y+r+1)*columns+x];
                if(y-r>=0)sum-=from[(y-r)*columns+x];
            }
        }
    }

    private static int[] Boxes(double sigma)
    {
        const int n=3;
        double ideal=Math.Sqrt(12*sigma*sigma/n+1);
        int low=(int)Math.Floor(ideal);if(low%2==0)low--;low=Math.Max(1,low);
        int high=low+2;
        int m=(int)Math.Round((12*sigma*sigma-n*low*low-4*n*low-3*n)/(-4.0*low-4));
        var sizes=new int[n];
        for(int i=0;i<n;i++)sizes[i]=i<m?low:high;
        return sizes;
    }

    private static double[][] Jagged(int count,int length){var result=new double[count][];for(int i=0;i<count;i++)result[i]=new double[length];return result;}

    private static double Smooth(double value){value=Math.Clamp(value,0,1);return value*value*(3-2*value);}

    private static double[] Table(int steps,double end,Func<double,double> f){var table=new double[(int)(steps*end)+1];for(int i=0;i<table.Length;i++)table[i]=f(i/(double)steps);return table;}

    private static double Gauss(double v){v=Math.Abs(v)*256;return v<Bell.Length-1?Bell[(int)v]:0;}

    private static double Filled(double v){if(v<=0)return 0;v*=128;return v<Fill.Length-1?Fill[(int)v]:1;}
}
