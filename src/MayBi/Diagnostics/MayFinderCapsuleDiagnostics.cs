using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class MayFinderCapsuleDiagnostics
{
    internal static void Run(MayFinderWindow finder,Action<string,bool> check)
    {
        if(!finder.Diagnostics||!Array.Exists(Environment.GetCommandLineArgs(),argument=>argument=="--isolated-diagnostics"))
            throw new InvalidOperationException("Capsule geometry checks require isolated synthetic diagnostics.");
        foreach(var window in new[]{finder.TrafficWindow,finder.ToolsWindow})
        {
            window.UpdateLayout();MayFinderGlass.Shape(window);
            var border=(SurfaceBorder)window.Content;var contour=border.Contour;double w=border.ActualWidth,h=border.ActualHeight;
            check(window.Title+" keeps one cached concave contour for WPF paint and native clipping",
                ReferenceEquals(contour,border.Contour)&&ReferenceEquals(contour,MayFinderGlass.Contour(window))&&contour.Bounds.Top==0
                &&contour.FillContains(new Point(w/2,.1))&&!contour.FillContains(new Point(1,h/2))
                &&!MayFinderGlass.Contains(window,new Point(1,h/2))&&MayFinderGlass.Contains(window,new Point(w/2,h/2))
                &&border.InputHitTest(new Point(1,h/2))==null&&border.InputHitTest(new Point(SurfaceBorder.CapsuleShoulderPadding+1,h-1))==null);
            foreach(double scale in new[]{1d,1.25,1.5,2d})
            {
                int width=(int)Math.Ceiling(w*scale),height=(int)Math.Ceiling(h*scale);
                var raster=new RenderTargetBitmap(width,height,96*scale,96*scale,PixelFormats.Pbgra32);raster.Render(border);
                var pixels=new byte[width*height*4];raster.CopyPixels(pixels,width*4,0);
                byte Alpha(int x,int y)=>pixels[(y*width+x)*4+3];
                var region=MayFinderGlass.GeometryRegion(contour,scale);
                try
                {
                    check(window.Title+" stays connected to the top and clears concave side cutouts at "+(int)(scale*100)+" percent raster scale",
                        Alpha(width/2,0)>0&&Alpha(0,height/2)==0&&Alpha(width-1,height/2)==0
                        &&MayFinderGlass.PtInRegion(region,width/2,0)&&!MayFinderGlass.PtInRegion(region,0,height/2));
                }
                finally{MayFinderGlass.DeleteObject(region);}
            }
        }
    }
}
