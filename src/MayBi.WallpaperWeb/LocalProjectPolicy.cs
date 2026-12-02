using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace MayBi.WallpaperWeb;

/// <summary>Read-only project policy. No directory mapping is exposed to Chromium.</summary>
public sealed class LocalProjectPolicy
{
    public const string Origin="https://wallpaper.local";
    public const long MaximumResourceBytes=64*1024*1024;
    public const string ContentSecurityPolicy="default-src 'self'; script-src 'self' 'unsafe-inline' 'unsafe-eval'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; media-src 'self' blob:; font-src 'self' data:; connect-src 'self'; worker-src 'none'; frame-src 'none'; object-src 'none'; form-action 'none'; base-uri 'none'";
    private readonly string root;
    public string ProjectDirectory=>root.TrimEnd(Path.DirectorySeparatorChar);
    public LocalProjectPolicy(string directory)
    {
        root=Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        if(string.Equals(Path.GetPathRoot(root),root,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Use a dedicated wallpaper project directory.",nameof(directory));
        if(!Directory.Exists(root))throw new DirectoryNotFoundException(directory);
        RejectReparse(root);
    }
    public Uri EntryUri(string entry)
    {
        if(Path.IsPathRooted(entry)||entry.Contains(':')||entry.Contains('\\'))throw new ArgumentException("Use a relative HTML path.",nameof(entry));
        var uri=new Uri(Origin+"/"+string.Join('/',entry.Split('/').Select(Uri.EscapeDataString)));
        string path=Resolve(uri);
        if(!Path.GetExtension(path).Equals(".html",StringComparison.OrdinalIgnoreCase)&&!Path.GetExtension(path).Equals(".htm",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Entry must be HTML.");
        using var file=OpenConfined(path);return uri;
    }
    public bool IsLocalUri(string value)=>Uri.TryCreate(value,UriKind.Absolute,out var uri)&&uri.Scheme=="https"&&uri.Host=="wallpaper.local"&&uri.IsDefaultPort&&uri.UserInfo.Length==0;
    public string Resolve(Uri uri)
    {
        if(!IsLocalUri(uri.AbsoluteUri))throw new UnauthorizedAccessException("Only project resources are available.");
        string relative=Uri.UnescapeDataString(uri.AbsolutePath).TrimStart('/');
        if(relative.Contains('\\')||relative.Contains(':')||relative.Contains('\0')||relative.Split('/').Any(p=>p is "." or ".."||p.EndsWith('.')||p.EndsWith(' ')))throw new UnauthorizedAccessException("Invalid project path.");
        string full=Path.GetFullPath(Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar)));
        if(!full.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new UnauthorizedAccessException("Path outside project.");
        return full;
    }
    public (byte[] Data,string Mime) Read(Uri uri)
    {
        string path=Resolve(uri),mime=Mime(path);
        using var stream=OpenConfined(path);
        if(stream.Length>MaximumResourceBytes)throw new InvalidDataException("Resource exceeds 64 MiB.");
        byte[] bytes=new byte[checked((int)stream.Length)];stream.ReadExactly(bytes);return(bytes,mime);
    }
    private FileStream OpenConfined(string path)
    {
        RejectReparse(path);
        var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        try
        {
            // Check the opened handle as well, closing a path/reparse replacement race.
            var result=new StringBuilder(32768);
            uint count=GetFinalPathNameByHandle(stream.SafeFileHandle,result,result.Capacity,0);
            if(count==0||count>=result.Capacity)throw new IOException("Cannot verify opened resource.");
            string final=result.ToString();if(final.StartsWith("\\\\?\\"))final=final[4..];
            if(!final.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new UnauthorizedAccessException("Opened resource outside project.");
            return stream;
        }
        catch{stream.Dispose();throw;}
    }
    internal static void RejectReparse(string path)
    {
        string? current=Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
        while(!string.IsNullOrEmpty(current))
        {
            if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)throw new UnauthorizedAccessException("Reparse points are not allowed in wallpaper paths.");
            current=Path.GetDirectoryName(current);
        }
    }
    private static string Mime(string path)=>Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".html" or ".htm"=>"text/html; charset=utf-8", ".js" or ".mjs"=>"text/javascript; charset=utf-8", ".css"=>"text/css; charset=utf-8", ".json"=>"application/json", ".png"=>"image/png", ".jpg" or ".jpeg"=>"image/jpeg", ".gif"=>"image/gif", ".webp"=>"image/webp", ".avif"=>"image/avif", ".svg"=>"image/svg+xml", ".ico"=>"image/x-icon", ".mp4"=>"video/mp4", ".webm"=>"video/webm", ".mp3"=>"audio/mpeg", ".ogg"=>"audio/ogg", ".wav"=>"audio/wav", ".woff"=>"font/woff", ".woff2"=>"font/woff2", ".ttf"=>"font/ttf", ".otf"=>"font/otf", ".wasm"=>"application/wasm", ".frag" or ".vert" or ".glsl" or ".txt"=>"text/plain; charset=utf-8", ".bin" or ".glb"=>"application/octet-stream", ".gltf"=>"model/gltf+json", _=>throw new UnauthorizedAccessException("Resource type is not allowed.")
    };
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]private static extern uint GetFinalPathNameByHandle(SafeFileHandle handle,StringBuilder path,int size,uint flags);
}

