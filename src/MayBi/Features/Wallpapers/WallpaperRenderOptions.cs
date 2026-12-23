using System;

namespace MayBi;

// This budget belongs to MayBi's native scene frames. MediaPlayer videos retain
// their source resolution and clock; it is not a promise to throttle every format.
internal sealed record WallpaperRenderOptions(int Width,int Height,int Fps)
{
    internal const int MaxFrameSide=4096;
    internal const int MaxFramePixels=3840*2160;
    internal static readonly string[] QualityChoices={"Low","Balanced","High"};
    internal static readonly int[] FpsChoices={15,30,60,120};
    internal static readonly string[] ResolutionChoices={"Display","1080","720","Quality"};
    internal static bool IsSupportedFrame(int width,int height)=>
        width is >=1 and <=MaxFrameSide&&height is >=1 and <=MaxFrameSide&&(long)width*height<=MaxFramePixels;
    internal static WallpaperRenderOptions Create(string quality,int fps,int width,int height,string resolution="Quality")
    {
        width=Math.Max(1,width);
        height=Math.Max(1,height);
        var (longSide,shortSide)=resolution switch
        {
            "Display"=>(MaxFrameSide,MaxFrameSide),
            "1080"=>(1920,1080),
            "720"=>(1280,720),
            _=>quality switch{"Low"=>(640,360),"High"=>(1920,1080),_=>(960,540)}
        };
        var (maxWidth,maxHeight)=width>=height?(longSide,shortSide):(shortSide,longSide);
        double scale=Math.Min(1,Math.Min(maxWidth/(double)width,maxHeight/(double)height));
        scale=Math.Min(scale,Math.Sqrt(MaxFramePixels/((double)width*height)));
        // Native dimensions need no resampling. Preserve both display axes
        // when they already fit the transport, including odd physical sizes.
        int outputWidth=scale==1?width:Math.Max(1,(int)Math.Floor(width*scale));
        int outputHeight=scale==1?height:Math.Max(1,(int)Math.Floor(height*scale));
        return new(outputWidth,outputHeight,Array.IndexOf(FpsChoices,fps)>=0?fps:30);
    }
    internal static double Brightness(double value)=>double.IsFinite(value)?Math.Clamp(value,0,1):1;
    internal static double Blur(double value)=>double.IsFinite(value)?Math.Clamp(value,0,12):0;
    internal static double Speed(double value)=>double.IsFinite(value)?Math.Clamp(value,.5,1.5):1;
}
