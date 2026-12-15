using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// One accessory layer, in Spark's own pixel cells: X and Y place the first character
// relative to the top-left corner of the CRT faceplate.
internal sealed record SparkSprite(double X,double Y,string[] Rows);
// Head layers sit on the CRT shell, Tip layers sway with the antenna and Neck layers
// sit under the screen. Every layer moves with the head's own lean and tilt.
internal sealed record SparkAccessoryLook(SparkSprite? Head=null,SparkSprite? Tip=null,SparkSprite? Neck=null);

internal static partial class SparkAccessoryArt
{
    private const int PixelsPerCell=8;
    // The faceplate layer is 765 source pixels (39 pixel cells) wide and is placed at
    // (253,258) on the 1278x1230 mockup that AssistantOrb maps onto 0..100 units.
    private const double Cell=765/39.0;
    private const double UnitX=Cell/12.78,UnitY=Cell/12.3,OriginX=253/12.78,OriginY=258/12.3;
    private static readonly Dictionary<SparkSprite,BitmapSource> bitmaps=new(ReferenceEqualityComparer.Instance);
    private static readonly object gate=new();

    internal static IEnumerable<string> LookIds=>Looks.Keys;
    internal static SparkAccessoryLook? Look(string? id)=>id!=null&&Looks.TryGetValue(id,out var look)?look:null;
    internal static bool PaletteHas(char value)=>Palette.ContainsKey(value);

    internal static Rect UnitRect(SparkSprite sprite)=>new(OriginX+sprite.X*UnitX,OriginY+sprite.Y*UnitY,sprite.Rows[0].Length*UnitX,sprite.Rows.Length*UnitY);

    // The highest point a look reaches, in Spark units (0 is the top of the canvas).
    internal static double Top(SparkAccessoryLook look,bool withNeck)
    {
        double top=double.PositiveInfinity;
        foreach(var sprite in new[]{look.Head,look.Tip,withNeck?look.Neck:null})
            if(sprite!=null)top=Math.Min(top,UnitRect(sprite).Top);
        return top;
    }

    internal static void Draw(DrawingContext dc,SparkSprite? sprite)
    {
        if(sprite==null||sprite.Rows.Length==0)return;
        dc.DrawImage(Image(sprite),UnitRect(sprite));
    }

    internal static BitmapSource Image(SparkSprite sprite)
    {
        lock(gate)
        {
            if(bitmaps.TryGetValue(sprite,out var cached))return cached;
            int width=sprite.Rows[0].Length,height=sprite.Rows.Length;
            int pixelWidth=width*PixelsPerCell,pixelHeight=height*PixelsPerCell;
            var pixels=new uint[pixelWidth*pixelHeight];
            for(int y=0;y<height;y++)
            {
                string row=sprite.Rows[y];
                for(int x=0;x<width&&x<row.Length;x++)
                {
                    if(!Palette.TryGetValue(row[x],out uint color))continue;
                    for(int dy=0;dy<PixelsPerCell;dy++)
                    {
                        int start=(y*PixelsPerCell+dy)*pixelWidth+x*PixelsPerCell;
                        Array.Fill(pixels,color,start,PixelsPerCell);
                    }
                }
            }
            var bitmap=BitmapSource.Create(pixelWidth,pixelHeight,96,96,PixelFormats.Bgra32,null,pixels,pixelWidth*4);
            bitmap.Freeze();
            bitmaps[sprite]=bitmap;
            return bitmap;
        }
    }

    // A small portrait for menus: the accessory alone, centered and scaled to fit.
    internal static void DrawIcon(DrawingContext dc,string id,Rect bounds)
    {
        if(Look(id) is not {} look)return;
        Rect area=Rect.Empty;
        foreach(var sprite in new[]{look.Head,look.Tip,look.Neck})if(sprite!=null)area.Union(UnitRect(sprite));
        if(area.IsEmpty||area.Width<=0||area.Height<=0)return;
        double scale=Math.Min(bounds.Width/area.Width,bounds.Height/area.Height);
        dc.PushTransform(new TranslateTransform(bounds.X+(bounds.Width-area.Width*scale)/2,bounds.Y+(bounds.Height-area.Height*scale)/2));
        dc.PushTransform(new ScaleTransform(scale,scale));
        dc.PushTransform(new TranslateTransform(-area.X,-area.Y));
        Draw(dc,look.Neck);Draw(dc,look.Head);Draw(dc,look.Tip);
        dc.Pop();dc.Pop();dc.Pop();
    }
}

// A still picture of one accessory, for settings rows.
internal sealed class SparkAccessoryIcon:FrameworkElement
{
    private readonly string id;
    internal SparkAccessoryIcon(string id)
    {
        this.id=id;IsHitTestVisible=false;Focusable=false;
        RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
    }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if(ActualWidth>0&&ActualHeight>0)SparkAccessoryArt.DrawIcon(dc,id,new Rect(1,1,Math.Max(0,ActualWidth-2),Math.Max(0,ActualHeight-2)));
    }
}
