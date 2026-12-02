using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

internal static class CompositionGeometryTests
{
    internal static void Run(Action<string,Action> test)
    {
        test("Compositor path preserves curved concave contours, fill holes and transforms at 100 150 200 percent",()=>
        {
            var curved=Geometry.Parse("M0,20 C0,8 8,0 20,0 L180,0 C192,0 200,8 200,20 L200,90 L120,90 C110,90 110,110 100,110 C90,110 90,90 80,90 L0,90 Z");
            var hole=Geometry.Parse("F0 M0,0 L160,0 160,120 0,120 Z M40,30 L120,30 120,90 40,90 Z").Clone();
            hole.Transform=new MatrixTransform(1,.15,.2,1,13,17);
            var combined=new CombinedGeometry(GeometryCombineMode.Union,new RectangleGeometry(new Rect(5,8,70,50),12,12),new EllipseGeometry(new Point(95,60),35,25));
            foreach(var geometry in new[]{curved,hole,combined})
            foreach(double scale in new[]{1d,1.5,2d})
            {
                using var source=CompositionGeometrySource.Create(geometry,scale);
                var edge=geometry.GetWidenedPathGeometry(new Pen(Brushes.Black,.6/scale),.01/scale,ToleranceType.Absolute);
                // Constructor exercises the actual native query of both WinRT
                // IGeometrySource2D and classic IGeometrySource2DInterop.
                var path=source.CreateCompositionPath();
                Marshal.ThrowExceptionForHR(source.GetGeometry(out var native));
                try
                {
                    var contains=Marshal.GetDelegateForFunctionPointer<FillContains>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(native),7*IntPtr.Size));
                    for(int y=-7;y<145;y+=13)
                    for(int x=-9;x<220;x+=13)
                    {
                        var point=new Point(x+.37,y+.61);
                        if(edge.FillContains(point))continue;
                        bool expected=geometry.FillContains(point,.1/scale,ToleranceType.Absolute);
                        Marshal.ThrowExceptionForHR(contains(native,new((float)(point.X*scale),(float)(point.Y*scale)),IntPtr.Zero,.1f,out int actual));
                        if(expected!=(actual!=0))throw new Exception($"Compositor clip differs at {point}, DPI scale {scale}, expected {expected}, native {actual}, geometry {geometry}.");
                    }
                    GC.KeepAlive(path);
                }
                finally{Marshal.Release(native);}
            }
        });
    }
    [StructLayout(LayoutKind.Sequential)]private readonly struct Point2(float x,float y){public readonly float X=x,Y=y;}
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int FillContains(IntPtr self,Point2 point,IntPtr transform,float tolerance,out int contains);
}
