using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using Windows.Graphics;
using Windows.UI.Composition;

namespace MayBi;

// Direct2D geometry interop for a retained compositor clip. Coordinates are
// converted from WPF DIPs to physical pixels once when the contour changes.
[ComVisible(true),ClassInterface(ClassInterfaceType.None)]
internal sealed class CompositionGeometrySource:IGeometrySource2D,ICompositionGeometrySource2DInterop,ICustomQueryInterface,IDisposable
{
    private IntPtr geometry;
    private CompositionGeometrySource(IntPtr geometry)=>this.geometry=geometry;

    internal static CompositionGeometrySource Create(Geometry contour,double scale)
    {
        ArgumentNullException.ThrowIfNull(contour);
        if(!double.IsFinite(scale)||scale<=0)throw new ArgumentOutOfRangeException(nameof(scale));
        var iid=new Guid("06152247-6F50-465A-9245-118BFD3B6007");
        Marshal.ThrowExceptionForHR(D2D1CreateFactory(0,ref iid,IntPtr.Zero,out var factory));
        IntPtr path=IntPtr.Zero,sink=IntPtr.Zero;
        try
        {
            // ID2D1Factory::CreatePathGeometry and ID2D1PathGeometry::Open.
            Marshal.ThrowExceptionForHR(Method<CreateOut>(factory,10)(factory,out path));
            Marshal.ThrowExceptionForHR(Method<CreateOut>(path,17)(path,out sink));
            var flattened=contour.GetFlattenedPathGeometry(.1/scale,ToleranceType.Absolute);
            Method<SetMode>(sink,3)(sink,flattened.FillRule==FillRule.Nonzero?1:0);
            var begin=Method<Begin>(sink,5);var lines=Method<Lines>(sink,6);var end=Method<SetMode>(sink,8);
            Point2 NativePoint(Point point)
            {
                point=flattened.Transform?.Transform(point)??point;
                return new((float)(point.X*scale),(float)(point.Y*scale));
            }
            foreach(var figure in flattened.Figures)
            {
                if(!figure.IsFilled)continue;
                begin(sink,NativePoint(figure.StartPoint),0);
                var points=new List<Point2>();
                foreach(var segment in figure.Segments)
                {
                    if(segment is PolyLineSegment poly)foreach(var point in poly.Points)points.Add(NativePoint(point));
                    else if(segment is LineSegment line)points.Add(NativePoint(line.Point));
                    else throw new InvalidOperationException("Flattened geometry contained a curve.");
                }
                if(points.Count>0)lines(sink,points.ToArray(),(uint)points.Count);
                end(sink,figure.IsClosed?1:0);
            }
            Marshal.ThrowExceptionForHR(Method<Close>(sink,9)(sink));
            var result=new CompositionGeometrySource(path);path=IntPtr.Zero;return result;
        }
        finally
        {
            if(sink!=IntPtr.Zero)Marshal.Release(sink);
            if(path!=IntPtr.Zero)Marshal.Release(path);
            Marshal.Release(factory);
        }
    }

    internal CompositionPath CreateCompositionPath()=>new(this);

    // C#/WinRT exposes the WinRT marker interface. Forward only the native
    // geometry interface to a classic CLR CCW; no Win2D or custom native DLL.
    public CustomQueryInterfaceResult GetInterface(ref Guid iid,out IntPtr result)
    {
        if(iid==typeof(ICompositionGeometrySource2DInterop).GUID)
        {
            result=Marshal.GetComInterfaceForObject(this,typeof(ICompositionGeometrySource2DInterop),CustomQueryInterfaceMode.Ignore);
            return CustomQueryInterfaceResult.Handled;
        }
        result=IntPtr.Zero;return CustomQueryInterfaceResult.NotHandled;
    }

    public int GetGeometry(out IntPtr value)
    {
        value=geometry;if(value==IntPtr.Zero)return unchecked((int)0x80004005);
        Marshal.AddRef(value);return 0;
    }
    public int TryGetGeometryUsingFactory(IntPtr factory,out IntPtr value){value=IntPtr.Zero;return unchecked((int)0x80004001);}
    public void Dispose(){Release();GC.SuppressFinalize(this);}
    private void Release(){var value=Interlocked.Exchange(ref geometry,IntPtr.Zero);if(value!=IntPtr.Zero)Marshal.Release(value);}
    ~CompositionGeometrySource()=>Release();

    private static T Method<T>(IntPtr value,int slot)where T:Delegate
        =>Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(value),slot*IntPtr.Size));
    [StructLayout(LayoutKind.Sequential)]private readonly struct Point2(float x,float y){public readonly float X=x,Y=y;}
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int CreateOut(IntPtr self,out IntPtr value);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate void SetMode(IntPtr self,int mode);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate void Begin(IntPtr self,Point2 point,int figureBegin);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate void Lines(IntPtr self,[In]Point2[] points,uint count);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate int Close(IntPtr self);
    [DllImport("d2d1.dll",ExactSpelling=true)]private static extern int D2D1CreateFactory(int type,ref Guid iid,IntPtr options,out IntPtr factory);
}

// Native Windows SDK contract: windows.graphics.interop.h.
[ComVisible(true),Guid("0657AF73-53FD-47CF-84FF-C8492D2A80A3"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface ICompositionGeometrySource2DInterop
{
    [PreserveSig]int GetGeometry(out IntPtr value);
    [PreserveSig]int TryGetGeometryUsingFactory(IntPtr factory,out IntPtr value);
}
