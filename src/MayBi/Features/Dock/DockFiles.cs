using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class DockFiles
{
    internal static Task<BitmapSource?> Icon(string? path,int pixels=144)=>Task.Run<BitmapSource?>(()=>
    {
        if(!DockPinPolicy.ValidIconPath(path))return null;
        try
        {
            if(new FileInfo(path!).Length>32*1024*1024)return null;
            using var stream=File.Open(path!,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(Path.GetExtension(path!).Equals(".ico",StringComparison.OrdinalIgnoreCase))
            {
                var decoder=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                var frame=decoder.Frames.OrderBy(f=>Math.Max(f.PixelWidth,f.PixelHeight)>=pixels?0:1).ThenBy(f=>Math.Max(f.PixelWidth,f.PixelHeight)>=pixels?Math.Max(f.PixelWidth,f.PixelHeight):-Math.Max(f.PixelWidth,f.PixelHeight)).FirstOrDefault();
                if(frame!=null){frame.Freeze();return frame;}
            }
            var header=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames.FirstOrDefault();
            if(header==null)return null;int nativeWidth=header.PixelWidth;stream.Position=0;
            // Preserve the native small raster for the common premultiplied
            // cubic pass; decoding it enlarged first loses its true resolution.
            var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=stream;image.DecodePixelWidth=Math.Min(nativeWidth,Math.Clamp(pixels,32,256));image.EndInit();image.Freeze();return image;
        }
        catch{return null;}
    });
    internal static Task<string[]> Folder(string selected)=>Task.Run(()=>
    {
        string path=Environment.ExpandEnvironmentVariables(selected.Trim());
        if(!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\",StringComparison.Ordinal)||!Directory.Exists(path))return Array.Empty<string>();
        // The popup is a compact, bounded view. It never walks recursively
        // or indexes the user's storage. Explorer remains the full browser.
        // Every entry takes part in the order, or a big folder would show whatever the disk lists first.
        // The listing already says what is a folder, so no entry is asked again.
        return new DirectoryInfo(path).EnumerateFileSystemInfos()
            .OrderBy(entry=>(entry.Attributes&FileAttributes.Directory)!=0?0:1).ThenBy(entry=>entry.Name,StringComparer.CurrentCultureIgnoreCase).Take(16).Select(entry=>entry.FullName).ToArray();
    });
}
