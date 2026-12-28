using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal enum DockTileKind{App,Folder,Discord}

// Approved mockup dk-look: every dock icon sits on its own rounded tile. The tile takes its colour
// from the logo: a logo that is already a plate (Telegram's disc) melts into a tile of its rim colour,
// a many-coloured or dark logo gets a white tile, a one-colour or light logo a dark one.
internal static class DockTileLook
{
    internal const double Radius=.24;
    internal sealed record Look(Color Top,Color Bottom,Point From,Point To,double Share,BitmapSource? Logo=null);
    private static readonly ConditionalWeakTable<BitmapSource,Look> looks=new();
    private static Color Hex(int rgb)=>Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);
    private static Look Down(int top,int bottom,double share,BitmapSource? logo=null)=>new(Hex(top),Hex(bottom),new(.5,0),new(.5,1),share,logo);
    private static Look White(BitmapSource? logo=null,double share=.7)=>Down(0xFFFFFF,0xE3E6EA,share,logo);

    internal static DockTileKind Kind(Shortcut item)
    {
        string target=Environment.ExpandEnvironmentVariables((item.Target??"").Trim().Trim('"')),file=Path.GetFileNameWithoutExtension(target);
        if(item.AppId==null&&(file.Equals("explorer",StringComparison.OrdinalIgnoreCase)||target.Length>0&&Path.GetExtension(target).Length==0&&!target.Contains("://",StringComparison.Ordinal)))return DockTileKind.Folder;
        return file.StartsWith("Discord",StringComparison.OrdinalIgnoreCase)||item.Name.StartsWith("Discord",StringComparison.OrdinalIgnoreCase)?DockTileKind.Discord:DockTileKind.App;
    }
    // "cover" is the part of the original picture the logo takes: a small square inside empty space is a logo, not a plate.
    internal static Look For(BitmapSource logo,double cover,DockTileKind kind)
    {
        if(kind==DockTileKind.Folder)return Down(0x5B6A80,0x38434F,.74);
        if(!logo.IsFrozen)return Read(logo,cover,kind);
        return looks.GetValue(logo,source=>Read(source,cover,kind));
    }
    private static Look Read(BitmapSource logo,double cover,DockTileKind kind)
    {
        try
        {
            var image=logo.Format==PixelFormats.Bgra32?logo:new FormatConvertedBitmap(logo,PixelFormats.Bgra32,null,0);
            int w=image.PixelWidth,h=image.PixelHeight;if(w<4||h<4)return White();
            var pixels=new byte[checked(w*h*4)];image.CopyPixels(pixels,w*4,0);
            int step=Math.Max(1,Math.Max(w,h)/128),seen=0,solid=0;
            double light=0,saturation=0,weight=0,hueX=0,hueY=0;
            for(int y=0;y<h;y+=step)for(int x=0;x<w;x+=step)
            {
                seen++;int i=(y*w+x)*4;if(pixels[i+3]<128)continue;solid++;
                double b=pixels[i]/255d,g=pixels[i+1]/255d,r=pixels[i+2]/255d,max=Math.Max(r,Math.Max(g,b)),min=Math.Min(r,Math.Min(g,b)),chroma=max-min;
                light+=.2126*r+.7152*g+.0722*b;saturation+=chroma;if(chroma<.02)continue;
                double hue=(max==r?(g-b)/chroma:max==g?2+(b-r)/chroma:4+(r-g)/chroma)*Math.PI/3;
                hueX+=Math.Cos(hue)*chroma;hueY+=Math.Sin(hue)*chroma;weight+=chroma;
            }
            if(solid==0)return White();
            light/=solid;saturation/=solid;double fill=solid/(double)seen;
            bool square=Math.Abs(w-h)<=Math.Max(w,h)*.12;
            if(square&&cover>=.8&&fill>=.72)
            {
                if(Rim(pixels,w,h) is {} rim)
                {
                    if(kind==DockTileKind.Discord&&light<.8&&Unplate(pixels,w,h,Average(rim.Top,rim.Bottom)) is {} glyph)return White(glyph,.66);
                    return rim;
                }
                // A picture that already fills its square is its own tile.
                if(fill>=.93)return new(Edge(pixels,w,h,true),Edge(pixels,w,h,false),new(.5,0),new(.5,1),1);
            }
            bool oneHue=weight>0&&Math.Sqrt(hueX*hueX+hueY*hueY)/weight>=.8;
            if(saturation<.12)return light<.45?White():Dark(null);
            if(!oneHue||light<.2)return White();
            double angle=Math.Atan2(hueY,hueX);if(angle<0)angle+=Math.PI*2;
            return Dark(Pure(angle));
        }
        catch(Exception error)when(error is NotSupportedException or OverflowException or ArgumentException or OutOfMemoryException){return White();}
    }
    private static Look Dark(Color? hue)
    {
        Color top=Hex(0x2F3640),bottom=Hex(0x1C2128);
        if(hue is {} tint){top=Mix(top,tint,.06);bottom=Mix(bottom,tint,.03);}
        return new(top,bottom,new(.5,0),new(.5,1),.68);
    }
    private static Color Pure(double angle)
    {
        double sector=angle*3/Math.PI,x=1-Math.Abs(sector%2-1);
        var (r,g,b)=sector switch{<1=>(1d,x,0d),<2=>(x,1,0),<3=>(0,1,x),<4=>(0,x,1),<5=>(x,0,1),_=>(1,0,x)};
        return Color.FromRgb((byte)(r*255),(byte)(g*255),(byte)(b*255));
    }
    private static Color Mix(Color a,Color b,double t)=>Color.FromRgb((byte)Math.Round(a.R+(b.R-a.R)*t),(byte)Math.Round(a.G+(b.G-a.G)*t),(byte)Math.Round(a.B+(b.B-a.B)*t));
    private static Color Average(Color a,Color b)=>Mix(a,b,.5);
    private static Color Edge(byte[] pixels,int w,int h,bool top)
    {
        double r=0,g=0,b=0;int n=0,y=top?Math.Max(1,h/24):h-1-Math.Max(1,h/24);
        for(int x=w/8;x<w-w/8;x++){int i=(y*w+x)*4;if(pixels[i+3]<200)continue;b+=pixels[i];g+=pixels[i+1];r+=pixels[i+2];n++;}
        return n==0?Hex(0x2F3640):Color.FromRgb((byte)(r/n),(byte)(g/n),(byte)(b/n));
    }
    // The colour along the logo's outline, when it is one even colour or one even gradient. The tile continues it.
    private static Look? Rim(byte[] pixels,int w,int h)
    {
        const int rays=96;var samples=new List<(double X,double Y,double[] C)>();
        double cx=(w-1)/2d,cy=(h-1)/2d,reach=Math.Sqrt(cx*cx+cy*cy),inside=Math.Max(1.5,Math.Min(w,h)*.045);
        for(int ray=0;ray<rays;ray++)
        {
            double angle=ray*Math.PI*2/rays,dx=Math.Cos(angle),dy=Math.Sin(angle);
            for(double d=reach;d>0;d-=.5)
            {
                int x=(int)Math.Round(cx+dx*d),y=(int)Math.Round(cy+dy*d);
                if(x<0||y<0||x>=w||y>=h||pixels[(y*w+x)*4+3]<200)continue;
                x=(int)Math.Round(cx+dx*(d-inside));y=(int)Math.Round(cy+dy*(d-inside));int i=(y*w+x)*4;
                if(pixels[i+3]>=200)samples.Add(((double)x/w-.5,(double)y/h-.5,[pixels[i+2],pixels[i+1],pixels[i]]));
                break;
            }
        }
        if(samples.Count<rays*.9)return null;
        double n=samples.Count,mx=0,my=0;var mean=new double[3];
        foreach(var s in samples){mx+=s.X/n;my+=s.Y/n;for(int c=0;c<3;c++)mean[c]+=s.C[c]/n;}
        double xx=0,yy=0,xy=0;var px=new double[3];var py=new double[3];
        foreach(var s in samples)
        {
            double x=s.X-mx,y=s.Y-my;xx+=x*x;yy+=y*y;xy+=x*y;
            for(int c=0;c<3;c++){px[c]+=x*(s.C[c]-mean[c]);py[c]+=y*(s.C[c]-mean[c]);}
        }
        double det=xx*yy-xy*xy;if(Math.Abs(det)<1e-9)return null;
        var kx=new double[3];var ky=new double[3];
        for(int c=0;c<3;c++){kx[c]=(px[c]*yy-py[c]*xy)/det;ky[c]=(py[c]*xx-px[c]*xy)/det;}
        int odd=0;
        foreach(var s in samples)
        {
            double off=0;for(int c=0;c<3;c++){double d=s.C[c]-mean[c]-kx[c]*(s.X-mx)-ky[c]*(s.Y-my);off+=d*d;}
            if(off>34*34)odd++;
        }
        if(odd>samples.Count*.1)return null;
        double gx=0,gy=0,sign=0;for(int c=0;c<3;c++){gx+=kx[c]*kx[c];gy+=ky[c]*ky[c];sign+=kx[c]*ky[c];}
        gx=Math.Sqrt(gx);gy=Math.Sqrt(gy);double length=Math.Sqrt(gx*gx+gy*gy);
        double ux=length<1?0:(sign<0?-gx:gx)/length,uy=length<1?1:gy/length;
        Color At(double x,double y)
        {
            byte Channel(int c)=>(byte)Math.Clamp(Math.Round(mean[c]+kx[c]*(x-mx)+ky[c]*(y-my)),0,255);
            return Color.FromRgb(Channel(0),Channel(1),Channel(2));
        }
        double half=.5*(Math.Abs(ux)+Math.Abs(uy));ux*=half;uy*=half;
        return new(At(-ux,-uy),At(ux,uy),new(.5-ux,.5-uy),new(.5+ux,.5+uy),1);
    }
    // Discord ships a white face on a blue plate; its tile is white, so the face takes the plate's blue.
    private static BitmapSource? Unplate(byte[] pixels,int w,int h,Color plate)
    {
        int channel=plate.R<=plate.G&&plate.R<=plate.B?2:plate.G<=plate.B?1:0,from=channel==2?plate.R:channel==1?plate.G:plate.B;
        if(from>200)return null;
        var output=new byte[w*h*4];int left=w,top=h,right=-1,bottom=-1;
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)
        {
            int i=(y*w+x)*4;double face=Math.Clamp((pixels[i+channel]-from-12)/(243d-from),0,1)*pixels[i+3]/255;
            // The antialiased outline of the plate itself is not part of the face.
            double ox=(x+.5)/w-.5,oy=(y+.5)/h-.5;if(ox*ox+oy*oy>.21)face=0;
            output[i]=plate.B;output[i+1]=plate.G;output[i+2]=plate.R;output[i+3]=(byte)Math.Round(face*255);
            if(face>.3){left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);}
        }
        if(right-left<w*.2||bottom-top<h*.2)return null;
        var image=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,output,w*4);image.Freeze();
        var face1=new CroppedBitmap(image,new Int32Rect(left,top,right-left+1,bottom-top+1));face1.Freeze();return face1;
    }

    private static readonly Brush plate=Gradient(Color.FromArgb(0x38,255,255,255),Color.FromArgb(0x14,255,255,255)),rimLight=CreateRim();
    internal static Brush Plate=>MayFinderAppearance.Light?MayFinderAppearance.Tile:plate;
    private static Brush Gradient(Color top,Color bottom){var brush=new LinearGradientBrush(top,bottom,90);brush.Freeze();return brush;}
    private static Brush CreateRim()
    {
        var brush=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=new(0,1)};
        brush.GradientStops.Add(new(Color.FromArgb(0x50,255,255,255),0));brush.GradientStops.Add(new(Color.FromArgb(0x16,255,255,255),.14));brush.GradientStops.Add(new(Color.FromArgb(0x16,255,255,255),1));
        brush.Freeze();return brush;
    }
    internal static Brush Fill(Look look,bool gray)
    {
        static Color Gray(Color c){byte v=(byte)Math.Round(.2126*c.R+.7152*c.G+.0722*c.B);return Color.FromRgb(v,v,v);}
        var brush=new LinearGradientBrush(gray?Gray(look.Top):look.Top,gray?Gray(look.Bottom):look.Bottom,look.From,look.To);brush.Freeze();return brush;
    }
    internal static Grid Build(double size,Brush fill,FrameworkElement logo,double? corner=null)
    {
        double radius=corner??size*Radius;logo.HorizontalAlignment=HorizontalAlignment.Center;logo.VerticalAlignment=VerticalAlignment.Center;
        var layers=new Grid{Width=size,Height=size,IsHitTestVisible=false};
        layers.Children.Add(new Border{Background=fill,CornerRadius=new(radius)});
        layers.Children.Add(logo);
        layers.Children.Add(new Border{BorderBrush=rimLight,BorderThickness=new(Math.Max(.75,size/76)),CornerRadius=new(radius)});
        return layers;
    }
    // Spark stands without a tile, the library picture is a tile by itself, the rest stand on glass.
    internal static FrameworkElement Utility(string id,double size,bool gray=false)
    {
        FrameworkElement Art(double width)
        {
            var art=DockUtilityArtwork.Create(id,width);
            if(gray&&art is Image{Source:BitmapSource color} image)image.Source=DockIconVisual.Monochrome(color);
            return art;
        }
        if(id is "utility:start" or DockUtilityArtwork.WhiteStart or "utility:search" or DockUtilityArtwork.OpenSearch||Accessibility.HighContrast)return Art(size);
        if(id!="utility:library")return Build(size,Plate,Art(size*(id=="utility:recycle"?.76:.74)));
        double wide=size*1.14;var picture=Art(wide);picture.Margin=new(-size*.07);
        return new Grid{Width=size,Height=size,IsHitTestVisible=false,Clip=new RectangleGeometry(new Rect(0,0,size,size),size*Radius,size*Radius),Children={picture}};
    }
}
