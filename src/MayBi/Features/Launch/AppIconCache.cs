using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Media;

namespace MayBi;

internal static class AppIconCache
{
    private static readonly Dictionary<string,Task<BitmapSource?>> cache=new(StringComparer.OrdinalIgnoreCase);
    private static readonly Queue<string> order=new();
    private static readonly Dictionary<string,long> created=new(StringComparer.OrdinalIgnoreCase);
    private const long NegativeTtlMs=3*60*1000;
    private static readonly ConditionalWeakTable<BitmapSource,object> shellFallback=new();
    internal static BitmapSource MarkShellFallback(BitmapSource source){shellFallback.GetValue(source,_=>new object());return source;}
    internal static bool IsShellFallback(BitmapSource source)=>shellFallback.TryGetValue(source,out _);
    internal static Task<BitmapSource?> GetAsync(Shortcut shortcut,int pixels=32)
    {
        string target=Environment.ExpandEnvironmentVariables(shortcut.Target);
        if(shortcut.AppId==null && target.Equals("explorer.exe",StringComparison.OrdinalIgnoreCase))target=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
        if(shortcut.AppId==null && target.StartsWith("ms-settings:",StringComparison.OrdinalIgnoreCase))target=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"ImmersiveControlPanel","SystemSettings.exe");
        string path=shortcut.AppId is null?target:"shell:AppsFolder\\"+shortcut.AppId;
        if(shortcut.AppId!=null && !WindowsAppCatalog.ValidAppId(shortcut.AppId) || shortcut.AppId==null && !LocalPath(path))return Task.FromResult<BitmapSource?>(null);
        pixels=Math.Clamp(pixels,16,256);string key=path+"|"+pixels;
        return Cached(key,()=>Read(path,pixels));
    }
    internal static Task<BitmapSource?> PackagedAsync(string appId,string executable,int pixels)
    {
        if(!WindowsAppCatalog.ValidAppId(appId)||!LocalPath(executable))return Task.FromResult<BitmapSource?>(null);
        pixels=Math.Clamp(pixels,16,256);
        return Cached("package:"+appId+"|"+executable+"|"+pixels,()=>ShellWorker.Run(ShellWorker.IconLane(executable),()=>PackageAppIcon.Read(appId,pixels,executable)));
    }
    private static Task<BitmapSource?> Cached(string key,Func<Task<BitmapSource?>> extract)
    {
        lock(cache)
        {
            long now=Environment.TickCount64;
            if(cache.TryGetValue(key,out var value))
            {
                bool expired=value.IsCompletedSuccessfully&&value.Result==null&&created.TryGetValue(key,out long at)&&now-at>NegativeTtlMs;
                if(!expired)return value;
                cache.Remove(key);created.Remove(key);
            }
            while(cache.Count>=256&&order.Count>0){string old=order.Dequeue();cache.Remove(old);created.Remove(old);}
            var task=extract();cache[key]=task;created[key]=now;order.Enqueue(key);return task;
        }
    }
    internal static Task<BitmapSource?> Thumbnail(string path,int pixels,bool thumbnailOnly=false)=>!LocalPath(path)?Task.FromResult<BitmapSource?>(null):Read(path,Math.Clamp(pixels,64,768),true,thumbnailOnly);
    // Notification senders can use desktop AUMIDs without a package separator.
    // Resolve only a single shell identity; never execute or parse a command.
    internal static Task<BitmapSource?> NotificationIcon(string appId)=>!NotificationIdentity(appId)?Task.FromResult<BitmapSource?>(null):Read("shell:AppsFolder\\"+appId,96);
    internal static bool NotificationIdentity(string? appId)=>!string.IsNullOrWhiteSpace(appId)&&appId.Length<=256&&appId.All(c=>char.IsLetterOrDigit(c)||c is '.' or '_' or '-' or '!' or ' ');
    internal static Task<BitmapSource?> NotificationFileIcon(string path)=>!LocalPath(path)?Task.FromResult<BitmapSource?>(null):Read(path,96);
    // A shortcut is read on its own disk, the icon it points to on that one's
    // disk: a shortcut on the desktop to a program on a sleeping disk must not
    // hold back the icons of all other programs.
    private static async Task<BitmapSource?> Read(string path,int pixels,bool thumbnail=false,bool thumbnailOnly=false)
    {
        try
        {
            if(Path.GetExtension(path).Equals(".lnk",StringComparison.OrdinalIgnoreCase)&&LocalPath(path))
            {
                var link=await ShellWorker.Run(ShellWorker.IconLane(path),()=>LocalLink(path)).ConfigureAwait(false);
                if(!thumbnail&&link.Icon is {} resource&&await ShellWorker.Run(ShellWorker.IconLane(resource),()=>ResourceIcon(resource,link.Index,pixels)).ConfigureAwait(false) is {} custom)return custom;
                path=link.Target;
            }
            return await ShellWorker.Run(ShellWorker.IconLane(path),()=>Extract(path,pixels,thumbnail,thumbnailOnly)).ConfigureAwait(false);
        }
        catch{return null;}
    }
    private static BitmapSource? Extract(string path,int pixels=32,bool thumbnail=false,bool thumbnailOnly=false)
    {
        IShellItemImageFactory? factory=null;IntPtr bitmap=IntPtr.Zero;
        try
        {
            const string appsFolder="shell:AppsFolder\\";
            if(!thumbnail&&path.StartsWith(appsFolder,StringComparison.Ordinal)&&PackageAppIcon.Read(path[appsFolder.Length..],pixels) is {} packaged)return packaged;
            if(!path.StartsWith("shell:AppsFolder\\",StringComparison.Ordinal))
            {
                if(Path.GetExtension(path).Equals(".url",StringComparison.OrdinalIgnoreCase))return null;
                if(!LocalPath(path))return null;
                // Ask the original resource for the requested HICON before the
                // Shell's cached HBITMAP path. This retains the icon mask and
                // avoids small cached images and Shell-added carrier surfaces.
                string extension=Path.GetExtension(path);
                if(!thumbnail&&(extension.Equals(".exe",StringComparison.OrdinalIgnoreCase)||extension.Equals(".dll",StringComparison.OrdinalIgnoreCase)||extension.Equals(".ico",StringComparison.OrdinalIgnoreCase))&&ResourceIcon(path,0,pixels) is {} direct)return direct;
            }
            var iid=typeof(IShellItemImageFactory).GUID;if(SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out factory)!=0 || factory==null)return null;
            // SIIGBF_THUMBNAILONLY prevents a file association icon from being
            // mistaken for content; other callers retain their existing fallback.
            if(factory.GetImage(new SizeNative{Width=pixels,Height=pixels},thumbnail?(thumbnailOnly?0x9u:1u):0x104u, out bitmap)!=0 || bitmap==IntPtr.Zero)return null;
            var result=ReadBitmap(bitmap);return result!=null&&!thumbnail?MarkShellFallback(result):result;
        }
        catch{return null;}
        finally{if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);ShellWorker.Release(factory);}
    }
    // Read the Shell's BGRA pixels explicitly. WPF's generic HBITMAP import may
    // discard transparency and expose the icon's rectangular backing surface.
    internal static BitmapSource? ReadBitmap(IntPtr bitmap)
    {
        if(GetObject(bitmap,Marshal.SizeOf<BitmapNative>(),out var info)==0||info.Width<1||info.Height<1||info.Width>2048||info.Height>2048)return null;
        int stride=checked(info.Width*4);var pixels=new byte[checked(stride*info.Height)];
        var format=new BitmapInfo{Size=40,Width=info.Width,Height=-info.Height,Planes=1,Bits=32};
        IntPtr dc=GetDC(IntPtr.Zero);try{if(GetDIBits(dc,bitmap,0,(uint)info.Height,pixels,ref format,0)==0)return null;}finally{ReleaseDC(IntPtr.Zero,dc);}
        bool alpha=false;for(int i=3;i<pixels.Length;i+=4)if(pixels[i]!=0){alpha=true;break;}
        var source=BitmapSource.Create(info.Width,info.Height,96,96,alpha?PixelFormats.Pbgra32:PixelFormats.Bgr32,null,pixels,stride);source.Freeze();return source;
    }
    // Never ask the Shell to resolve web URLs, UNC paths or remote shortcut icons.
    internal static bool LocalPath(string path)=>Path.IsPathFullyQualified(path) && !path.StartsWith(@"\\") && path.Length>2 && path[1]==':' && DriveInfo(path);
    private static bool DriveInfo(string path)
    {try{return new System.IO.DriveInfo(Path.GetPathRoot(path)!).DriveType is DriveType.Fixed or DriveType.Removable or DriveType.CDRom;}catch{return false;}}
    private static (string Target,string? Icon,int Index) LocalLink(string path)
    {
        if(!LocalPath(path) || !Path.GetExtension(path).Equals(".lnk",StringComparison.OrdinalIgnoreCase) || !File.Exists(path))return ("",null,0);
        object? shell=null,link=null;
        try
        {
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!);
            link=((dynamic)shell!).CreateShortcut(path);
            string target=Environment.ExpandEnvironmentVariables(Convert.ToString(((dynamic)link).TargetPath)??"");
            string icon=Environment.ExpandEnvironmentVariables(Convert.ToString(((dynamic)link).IconLocation)??"");int index=0,comma=icon.LastIndexOf(',');
            if(comma>=0&&int.TryParse(icon[(comma+1)..].Trim(),out int parsed)){index=parsed;icon=icon[..comma];}
            icon=icon.Trim().Trim('"');return (target,LocalPath(icon)?icon:null,index);
        }
        finally{ShellWorker.Release(link);ShellWorker.Release(shell);}
    }
    internal static BitmapSource? ResourceIcon(string path,int index,int pixels)
    {
        if(!LocalPath(path)||!File.Exists(path))return null;
        IntPtr large=IntPtr.Zero,small=IntPtr.Zero;
        try
        {
            if(SHDefExtractIcon(path,index,0,out large,out small,(uint)pixels)!=0||large==IntPtr.Zero)return null;
            var image=Imaging.CreateBitmapSourceFromHIcon(large,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());image.Freeze();return image;
        }
        catch{return null;}
        finally{if(large!=IntPtr.Zero)DestroyIcon(large);if(small!=IntPtr.Zero&&small!=large)DestroyIcon(small);}
    }
    [StructLayout(LayoutKind.Sequential)]private struct SizeNative{public int Width,Height;}
    [StructLayout(LayoutKind.Sequential)]private struct BitmapNative{public int Type,Width,Height,WidthBytes;public ushort Planes,Bits;public IntPtr Data;}
    [StructLayout(LayoutKind.Sequential)]private struct BitmapInfo{public uint Size;public int Width,Height;public ushort Planes,Bits;public uint Compression,ImageSize;public int X,Y;public uint Colors,Important;}
    [DllImport("gdi32.dll",EntryPoint="GetObjectW")]private static extern int GetObject(IntPtr bitmap,int size,out BitmapNative value);
    [DllImport("gdi32.dll")]private static extern int GetDIBits(IntPtr dc,IntPtr bitmap,uint first,uint count,[Out]byte[] pixels,ref BitmapInfo info,uint usage);
    [DllImport("user32.dll")]private static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")]private static extern int ReleaseDC(IntPtr window,IntPtr dc);
    [ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory{[PreserveSig]int GetImage(SizeNative size,uint flags,out IntPtr bitmap);}
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=true)]private static extern int SHCreateItemFromParsingName(string path,IntPtr bind,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IShellItemImageFactory? item);
    [DllImport("gdi32.dll")]private static extern bool DeleteObject(IntPtr value);
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,EntryPoint="SHDefExtractIconW")]private static extern int SHDefExtractIcon(string path,int index,uint flags,out IntPtr large,out IntPtr small,uint size);
    [DllImport("user32.dll")]private static extern bool DestroyIcon(IntPtr icon);
}
