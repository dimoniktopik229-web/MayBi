using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Draws the finer snow and rain, and what lies or breaks on a top edge, to transparent PNG files, so they can be
// laid over the approved mockup's own picture: --diagnostics <dir> --isolated-diagnostics --weather-preview-only
internal static class WeatherPreviewDiagnostics
{
    internal static Task Run(string directory,Action<string,bool> check)
    {
        Directory.CreateDirectory(directory);
        void Save(string name,Visual visual,int width,int height)
        {
            var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);image.Render(visual);
            var pixels=new byte[width*height*4];image.CopyPixels(pixels,width*4,0);
            check("Drew "+name,Array.Exists(pixels,value=>value!=0));
            using var file=File.Create(Path.Combine(directory,"weather-"+name+".png"));
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));encoder.Save(file);
        }
        foreach(string kind in new[]{"Snow","Rain"})
        {
            foreach(string style in new[]{"Soft","Depth"})
            {
                var weather=new DesktopWeather();var look=new DesktopEffectLayer.Look(kind,50,100,100,0,style);
                weather.Build(look,365,230);weather.Pose(3);Save($"{kind}-{style}-tile".ToLowerInvariant(),weather,365,230);
                weather.Build(look,598,470);
                foreach(double time in new[]{3,3.4,5.5}){weather.Pose(time);Save(FormattableString.Invariant($"{kind}-{style}-scene-{time}").ToLowerInvariant(),weather,598,470);}
            }
        }
        // The mockup's window and dock: the same widths, corners and dice.
        SettledEdge Edge(double width,double radius,bool dock,bool rain,uint seed)
        {
            var edge=new SettledEdge(width,radius,dock,rain,1,seed,0);var size=new Size(width+2*SettledEdge.Side,SettledEdge.Above+SettledEdge.FallBelow);
            edge.Measure(size);edge.Arrange(new Rect(size));return edge;
        }
        int wide=(int)(416+2*SettledEdge.Side),high=(int)(SettledEdge.Above+SettledEdge.FallBelow);
        var window=Edge(416,12,false,false,3);
        foreach(double gathered in new[]{.25,.6,1}){window.Pose(gathered);Save(FormattableString.Invariant($"edge-snow-{gathered}"),window,wide,high);}
        window.Crumble(0);
        foreach(double time in new[]{.15,.5,.9}){window.Fall(time);Save(FormattableString.Invariant($"edge-fall-{time}"),window,wide,high);}
        check("The fallen snow is gone after its time",!window.Fall(1.4));
        Save("edge-dock",Edge(441,21,true,false,8),(int)(441+2*SettledEdge.Side),high);
        foreach(double time in new[]{3,3.1,3.2}){var wet=Edge(416,12,false,true,0);wet.Splash(time);Save(FormattableString.Invariant($"edge-splash-{time}"),wet,wide,high);}
        return Task.CompletedTask;
    }
}
