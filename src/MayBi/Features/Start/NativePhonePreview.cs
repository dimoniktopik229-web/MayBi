using System;
using System.Runtime.InteropServices;
using System.Windows;

namespace MayBi;

// The compositor supplies the real Phone Link device picture/preview. No screenshots are stored.
internal sealed class NativePhonePreview:IDisposable
{
    private IntPtr thumbnail,source;
    internal bool Update(IntPtr destination,PhoneLinkState phone,Rect target,bool visible)
    {
        if(source!=phone.Source){Dispose();source=phone.Source;}
        if(source==IntPtr.Zero || phone.Picture.IsEmpty)return false;
        if(thumbnail==IntPtr.Zero && DwmRegisterThumbnail(destination,source,out thumbnail)!=0){thumbnail=IntPtr.Zero;return false;}
        var p=new Properties{Flags=1|2|4|8|16,Destination=NativeRect.From(target),Source=NativeRect.From(phone.Picture),Opacity=255,Visible=visible,ClientOnly=false};
        return DwmUpdateThumbnailProperties(thumbnail,ref p)==0;
    }
    internal void Hide(){if(thumbnail==IntPtr.Zero)return;var p=new Properties{Flags=8,Visible=false};DwmUpdateThumbnailProperties(thumbnail,ref p);}
    public void Dispose(){if(thumbnail!=IntPtr.Zero)DwmUnregisterThumbnail(thumbnail);thumbnail=source=IntPtr.Zero;}
    [StructLayout(LayoutKind.Sequential)]private struct NativeRect{public int Left,Top,Right,Bottom;internal static NativeRect From(Rect r)=>new(){Left=(int)r.Left,Top=(int)r.Top,Right=(int)r.Right,Bottom=(int)r.Bottom};}
    [StructLayout(LayoutKind.Sequential)]private struct Properties{public uint Flags;public NativeRect Destination,Source;public byte Opacity;[MarshalAs(UnmanagedType.Bool)]public bool Visible;[MarshalAs(UnmanagedType.Bool)]public bool ClientOnly;}
    [DllImport("dwmapi.dll")]private static extern int DwmRegisterThumbnail(IntPtr destination,IntPtr source,out IntPtr thumbnail);
    [DllImport("dwmapi.dll")]private static extern int DwmUpdateThumbnailProperties(IntPtr thumbnail,ref Properties properties);
    [DllImport("dwmapi.dll")]private static extern int DwmUnregisterThumbnail(IntPtr thumbnail);
}
