using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using Color=System.Windows.Media.Color;
using SolidColorBrush=System.Windows.Media.SolidColorBrush;

namespace MayBi;

// What lies behind a clear strip: how bright it is and how motley, both 0 to 1.
internal readonly record struct StripBackdrop(double Light,double Spread)
{
    internal double Motley=>Math.Clamp((Spread-.06)/.12,0,1);

    // One copy of a thin row of the screen. Nothing of it is kept but the two numbers.
    internal static StripBackdrop? Read(System.Windows.Rect row)
    {
        int width=(int)row.Width,height=(int)Math.Max(1,row.Height);if(width<8)return null;
        try
        {
            using var copy=new Bitmap(width,height,PixelFormat.Format32bppRgb);
            using(var graphics=Graphics.FromImage(copy))graphics.CopyFromScreen((int)row.X,(int)row.Y,0,0,copy.Size);
            var light=new List<double>();
            for(int x=2;x<width;x+=Math.Max(1,width/48)){var c=copy.GetPixel(x,height/2);light.Add((.2126*c.R+.7152*c.G+.0722*c.B)/255);}
            return Of(light);
        }
        catch(Exception ex)when(ex is System.ComponentModel.Win32Exception or ArgumentException or ExternalException or InvalidOperationException){return null;}
    }
    internal static StripBackdrop Of(IReadOnlyCollection<double> light)
    {
        double middle=light.Average();return new(middle,Math.Sqrt(light.Average(v=>(v-middle)*(v-middle))));
    }
}

// The colors of the content over glass that may be gone. The brushes stay the same objects, so nothing is rebuilt.
internal sealed class StripInk
{
    private static readonly Color White=System.Windows.Media.Colors.White,Night=Color.FromRgb(0x20,0x23,0x31);
    internal readonly SolidColorBrush Main=new(White),Quiet=new(White),Hover=new(White),Down=new(White);
    internal bool Dark {get;private set;}
    internal double Shade {get;private set;}
    internal StripInk()=>Paint(false,0,false);

    // Dark words need a bright place; a motley one asks for more light before it changes.
    internal static bool DarkOver(StripBackdrop? behind,double clear,string style)
    {
        if(clear<=0||behind is not {} place)return style=="Light";
        double glass=style switch{"Light"=>.95,"Dark"=>.04,_=>place.Light*.42+.06};
        return glass+(place.Light-glass)*clear>.5+.22*place.Motley;
    }
    internal void Update(StripBackdrop? behind,double clear,string style)
    {
        bool dark=DarkOver(behind,clear,style);
        Shade=dark||behind==null?0:Math.Round(behind.Value.Motley*clear,2);
        Paint(dark,clear,style=="Light");
    }
    private void Paint(bool dark,double clear,bool lightGlass)
    {
        Dark=dark;
        if(Accessibility.HighContrast){foreach(var brush in new[]{Main,Quiet,Down})brush.Color=System.Windows.SystemColors.WindowTextColor;Hover.Color=System.Windows.SystemColors.HighlightColor;return;}
        var ink=dark?Night:White;Main.Color=ink;
        // Quieter words come closer to the full ink when no glass carries them.
        Quiet.Color=Faded(ink,.74+.26*.65*clear);Hover.Color=Faded(ink,dark?.14:.17);
        Down.Color=dark?clear>.05&&!lightGlass?Color.FromRgb(0x0B,0x5A,0x67):Color.FromRgb(0x17,0x8A,0x9C):Color.FromRgb(0x6E,0xD6,0xE2);
    }
    private static Color Faded(Color color,double alpha)=>Color.FromArgb((byte)Math.Round(255*Math.Clamp(alpha,0,1)),color.R,color.G,color.B);
}
