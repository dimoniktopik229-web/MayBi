using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
namespace MayBi;
// Vector artwork: one retained idle transform, only while visible and motion is enabled.
internal sealed class WeatherArtwork : FrameworkElement
{
    private static readonly Dictionary<string,BitmapSource> images=new();
    internal static string ConditionAsset(int code)=>code switch
    {
        45 or 48=>"fog",
        >=95=>"storm",
        >=71 and <=77 or 85 or 86=>"snow",
        >=51 and <=67 or >=80 and <=82=>"rain",
        >=2=>"overcast",
        _=>"sun"
    };
    internal static BitmapSource Artwork(string name)
    {
        if(images.TryGetValue(name,out var saved))return saved;
        var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
        // The files are 1254 px; the largest view is 132 units wide, so 640 px still covers 300% scaling at a quarter of the memory.
        image.DecodePixelWidth=640;
        image.UriSource=new Uri("pack://application:,,,/Assets/VisualPreviews/weather-"+name+".png");image.EndInit();image.Freeze();
        // The original transparent assets have differently sized margins. Trim
        // their empty area once so heroes and forecast glyphs share a visual scale.
        var readable=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
        int width=image.PixelWidth,height=image.PixelHeight,stride=width*4;
        var pixels=new byte[height*stride];
        readable.CopyPixels(pixels,stride,0);
        int left=width,right=0,top=height,bottom=0;
        for(int y=0;y<height;y++)for(int x=0;x<width;x++)
        {
            if(pixels[y*stride+x*4+3]<36)continue;
            left=Math.Min(left,x);right=Math.Max(right,x);
            top=Math.Min(top,y);bottom=Math.Max(bottom,y);
        }
        if(right<=left||bottom<=top)return images[name]=image;
        int padding=Math.Max(2,Math.Min(right-left,bottom-top)/12);
        left=Math.Max(0,left-padding);top=Math.Max(0,top-padding);
        right=Math.Min(width-1,right+padding);bottom=Math.Min(height-1,bottom+padding);
        var artwork=new CroppedBitmap(image,new Int32Rect(left,top,right-left+1,bottom-top+1));
        artwork.Freeze();
        return images[name]=artwork;
    }
    internal int Code {get;set;}
    internal bool Day {get;set;}=true;
    internal bool ReduceMotion {get;set;}
    internal bool DecorativeMotion {get;set;}=true;
    private readonly TranslateTransform drift=new();
    private Window? host;
    internal WeatherArtwork()
    {
        Width=132;Height=110;RenderTransform=drift;IsHitTestVisible=false;
        Loaded+=(_,_)=>{host=Window.GetWindow(this);if(host!=null)host.StateChanged+=HostChanged;RefreshMotion();};
        Unloaded+=(_,_)=>{if(host!=null)host.StateChanged-=HostChanged;host=null;drift.BeginAnimation(TranslateTransform.YProperty,null);};
        IsVisibleChanged+=(_,_)=>RefreshMotion();
    }
    private void HostChanged(object? sender,EventArgs e)=>RefreshMotion();
    internal void RefreshMotion()
    {
        drift.BeginAnimation(TranslateTransform.YProperty,null);
        if(!IsLoaded || !IsVisible || !DecorativeMotion || ReduceMotion || !Motion.Enabled || host?.WindowState==WindowState.Minimized)return;
        var animation=new DoubleAnimation(-2,2,TimeSpan.FromSeconds(4.5)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
        Timeline.SetDesiredFrameRate(animation,Math.Min(Motion.FrameLimit,60));drift.BeginAnimation(TranslateTransform.YProperty,animation);
    }
    protected override void OnRender(DrawingContext dc)
    {
        // Preserve the approved image colors in every theme. Clear nights retain the moon below.
        if(Day || Code>=2)
        {
            var image=Artwork(ConditionAsset(Code));double scale=Math.Min(ActualWidth/image.PixelWidth,ActualHeight/image.PixelHeight);
            double width=image.PixelWidth*scale,height=image.PixelHeight*scale;
            dc.DrawImage(image,new Rect((ActualWidth-width)/2,(ActualHeight-height)/2,width,height));return;
        }
        base.OnRender(dc);dc.PushTransform(new ScaleTransform(ActualWidth/132,ActualHeight/110));
        bool rain=Code is >=51 and <=67 or >=80 and <=82 or >=95,snow=Code is >=71 and <=77 or 85 or 86,cloud=Code>=2;
        Brush sky=UI.Brush(Day?"#FFD888":"#D3DDFB");
        if(Day && Code<=2)
        {
            var halo=new RadialGradientBrush(Color.FromArgb(65,255,190,90),Colors.Transparent);dc.DrawEllipse(halo,null,new Point(76,42),48,42);
            dc.DrawEllipse(new LinearGradientBrush(Color.FromRgb(255,236,171),Color.FromRgb(237,171,73),90),null,new Point(76,39),22,22);
            if(!cloud){var ray=new Pen(UI.Brush("#AAEBC57D"),1.5);for(int i=0;i<8;i++){double angle=i*Math.PI/4;dc.DrawLine(ray,new Point(76+Math.Cos(angle)*29,39+Math.Sin(angle)*29),new Point(76+Math.Cos(angle)*34,39+Math.Sin(angle)*34));}}
        }
        else if(!Day && Code<=2)
        {
            // As large as the clouds of the other hours, in the middle of its place.
            var moon=Geometry.Combine(new EllipseGeometry(new Point(64,57),38,38),new EllipseGeometry(new Point(82,42),34,34),GeometryCombineMode.Exclude,null);dc.DrawGeometry(sky,null,moon);
            foreach(var p in new[]{new Point(18,24),new Point(114,70),new Point(108,14)}){dc.DrawLine(new Pen(sky,1),new(p.X-2,p.Y),new(p.X+2,p.Y));dc.DrawLine(new Pen(sky,1),new(p.X,p.Y-2),new(p.X,p.Y+2));}
        }
        if(cloud)
        {
            var geometry=new GeometryGroup{FillRule=FillRule.Nonzero};geometry.Children.Add(new EllipseGeometry(new Point(53,58),21,19));geometry.Children.Add(new EllipseGeometry(new Point(75,53),25,24));geometry.Children.Add(new EllipseGeometry(new Point(97,65),20,17));geometry.Children.Add(new RectangleGeometry(new Rect(34,57,64,25),10,10));
            dc.DrawGeometry(new LinearGradientBrush(Day?Color.FromRgb(238,244,250):Color.FromRgb(167,185,214),Day?Color.FromRgb(153,178,201):Color.FromRgb(89,116,157),90),null,geometry);
        }
        if(rain){var pen=new Pen(UI.Brush("#78BDF8"),2){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};for(int i=0;i<4;i++)dc.DrawLine(pen,new Point(45+i*16,88),new Point(41+i*16,97));}
        if(snow)for(int i=0;i<4;i++)dc.DrawEllipse(Brushes.White,null,new Point(43+i*18,92+(i%2)*5),1.8,1.8);
        if(Code>=95){var bolt=Geometry.Parse("M74,79 L65,96 H75 L70,108 L87,89 H76 L82,79 Z");dc.DrawGeometry(UI.Brush("#FFE2A2"),null,bolt);}
        if(Code is 45 or 48){var pen=new Pen(UI.Brush("#A5B5C8"),2);dc.DrawLine(pen,new(30,90),new(105,90));dc.DrawLine(pen,new(42,97),new(115,97));}
        dc.Pop();
    }
}
