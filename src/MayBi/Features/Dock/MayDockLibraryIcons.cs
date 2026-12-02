using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class MayDockLibraryIcons
{
    // Called on a worker. External artwork can change while the library stays
    // open; timestamps keep the window-local decode cache from hiding edits.
    internal static string ArtworkKey(Shortcut shortcut,string? custom,int pixels)
    {
        string Stamp(string path)
        {
            if(!Local(path))return path+"|unavailable";
            try{var file=new FileInfo(path);return path+"|"+file.Length+"|"+file.LastWriteTimeUtc.Ticks;}
            catch{return path+"|unavailable";}
        }
        string key=MayDockLibraryPolicy.Id(shortcut)+"|"+pixels;
        if(custom!=null)key+="|custom:"+Stamp(custom);
        string target=Environment.ExpandEnvironmentVariables(shortcut.Target);
        if(shortcut.AppId==null&&Local(target)&&Path.GetExtension(target).Equals(".url",StringComparison.OrdinalIgnoreCase))
        {
            key+="|url:"+Stamp(target);
            if(ReadInternetShortcutIcon(target) is {} icon)key+="|icon:"+Stamp(icon);
        }
        return key;
    }
    internal static async Task<BitmapSource?> ResolveAsync(Shortcut? shortcut,string? custom,int pixels)
    {
        var source=custom==null?null:await DockFiles.Icon(custom,pixels);
        return source??(shortcut==null?null:await GetAsync(shortcut,pixels));
    }

    internal static async Task<BitmapSource?> GetAsync(Shortcut shortcut,int pixels,string? executable=null)
    {
        // A running packaged app may expose a shared package identity while
        // its actual executable has distinct artwork. Keep pinned shortcut
        // choices, but let callers supply the verified running process path.
        if(executable!=null&&Local(executable)&&Path.GetExtension(executable).Equals(".exe",StringComparison.OrdinalIgnoreCase))
        {
            // Use package artwork for the exact executable declared by this
            // manifest application. Shared/reused AUMIDs must still retain the
            // actual process icon rather than a sibling product's package logo.
            if(shortcut.AppId is {} appId&&await AppIconCache.PackagedAsync(appId,executable,pixels) is {} package)return package;
            var actual=await AppIconCache.GetAsync(new Shortcut{Name=shortcut.Name,Target=executable},pixels);
            if(actual!=null)return actual;
        }
        var system=await AppIconCache.GetAsync(shortcut,pixels);
        if(system!=null||shortcut.AppId!=null)return system;
        var path=Environment.ExpandEnvironmentVariables(shortcut.Target);
        if(!Local(path)||!Path.GetExtension(path).Equals(".url",StringComparison.OrdinalIgnoreCase))return null;
        // Steam and other launchers use InternetShortcut files with a real local
        // .ico. Only read that local icon field, never resolve URLs or remote paths.
        var icon=await Task.Run(()=>ReadInternetShortcutIcon(path));
        if(icon==null)return null;
        if(Path.GetExtension(icon).Equals(".ico",StringComparison.OrdinalIgnoreCase))
            return await Task.Run(()=>ReadIco(icon,pixels));
        if(DockPinPolicy.ValidIconPath(icon))return await DockFiles.Icon(icon,pixels);
        if(Path.GetExtension(icon).Equals(".exe",StringComparison.OrdinalIgnoreCase)||Path.GetExtension(icon).Equals(".dll",StringComparison.OrdinalIgnoreCase))
            return await AppIconCache.GetAsync(new Shortcut{Name=shortcut.Name,Target=icon},pixels);
        return null;
    }
    internal static bool Local(string? path)
    {
        if(string.IsNullOrEmpty(path)||!Path.IsPathFullyQualified(path)||path.Length<3||path[1]!=':'||path.Any(char.IsControl))return false;
        try{return new DriveInfo(Path.GetPathRoot(path)!).DriveType is DriveType.Fixed or DriveType.Removable or DriveType.CDRom;}catch{return false;}
    }
    private static string? ReadInternetShortcutIcon(string path)
    {
        try
        {
            using var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
            if(stream.Length>65536)return null;
            var bytes=new byte[65537];int n=stream.ReadAtLeast(bytes,(int)stream.Length,false);
            if(n>65536||stream.ReadByte()!=-1)return null;
            using var input=new MemoryStream(bytes,0,n,false);using var reader=new StreamReader(input,System.Text.Encoding.UTF8,true);
            bool section=false;string? line;
            while((line=reader.ReadLine())!=null)
            {
                line=line.Trim();
                if(line.StartsWith('[')){section=line.Equals("[InternetShortcut]",StringComparison.OrdinalIgnoreCase);continue;}
                if(!section||!line.StartsWith("IconFile=",StringComparison.OrdinalIgnoreCase))continue;
                string icon=Environment.ExpandEnvironmentVariables(line["IconFile=".Length..].Trim().Trim('"'));
                return Local(icon)?icon:null;
            }
        }
        catch{}
        return null;
    }
    private static BitmapSource? ReadIco(string path,int pixels)
    {
        try
        {
            if(new FileInfo(path).Length>8*1024*1024)return null;
            using var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            var decoder=new IconBitmapDecoder(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            var bitmap=decoder.Frames.OrderBy(x=>x.PixelWidth>=pixels?0:1).ThenBy(x=>x.PixelWidth>=pixels?x.PixelWidth:-x.PixelWidth).FirstOrDefault();
            if(bitmap!=null&&bitmap.CanFreeze)bitmap.Freeze();return bitmap;
        }
        catch{return null;}
    }
}

// Owned by one open library, so page turns share pending decodes without
// retaining its custom/InternetShortcut artwork for the lifetime of MayBi.
internal sealed class MayDockLibraryArtworkCache
{
    internal const int Limit=256;
    private readonly Dictionary<string,Task<BitmapSource?>> entries=new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<string> order=new();
    internal Task<BitmapSource?> GetAsync(string key,Func<Task<BitmapSource?>> read)
    {
        lock(entries)
        {
            if(entries.TryGetValue(key,out var cached))return cached;
            while(entries.Count>=Limit)entries.Remove(order.Dequeue());
            var task=read();entries[key]=task;order.Enqueue(key);return task;
        }
    }
    internal void Clear(){lock(entries){entries.Clear();order.Clear();}}
}
