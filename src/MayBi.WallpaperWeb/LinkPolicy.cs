using System.IO;
using System.Net;
using System.Text.RegularExpressions;

namespace MayBi.WallpaperWeb;

/// <summary>What a wallpaper opened from a web address may be and may reach.</summary>
public static partial class LinkPolicy
{
    public const int MaximumLength=2048;
    /// <summary>Marks a load failure that crosses the helper's pipe; the rest is the reason.</summary>
    public const string FailurePrefix="link:";
    private static readonly string[] VideoFiles=[".mp4",".m4v",".webm",".mov",".ogv"];
    // Addresses of this computer and of the home network. "EXCLUDE" lets the chosen page through when it lives there itself.
    private static readonly string[] LocalHosts=["localhost","*.localhost","*.local","0.0.0.0","127.*.*.*","10.*.*.*","192.168.*.*","169.254.*.*",
        ..Enumerable.Range(16,16).Select(part=>"172."+part+".*.*"),"::","::1","::ffff:*","fe80:*",
        // "[" is how an IPv6 address starts together with its port. Without it "fc*" would also close sites like fcbarcelona.com.
        "[fc*","[fd*"];

    /// <summary>The address to open, or null when the text is not a plain http(s) address. "site.com/page" means https.</summary>
    public static Uri? Parse(string? text)
    {
        text=text?.Trim()??"";
        if(text.Length is 0 or >MaximumLength||text.Any(c=>char.IsWhiteSpace(c)||char.IsControl(c)))return null;
        if(!text.Contains("://",StringComparison.Ordinal))text="https://"+text;
        if(!Uri.TryCreate(text,UriKind.Absolute,out var uri)||uri.Scheme is not ("https" or "http")||uri.UserInfo.Length>0||uri.Port<=0)return null;
        bool host=uri.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6||
            uri.HostNameType==UriHostNameType.Dns&&(uri.Host.Contains('.')||uri.Host=="localhost");
        return host&&!uri.AbsoluteUri.StartsWith(LocalProjectPolicy.Origin,StringComparison.OrdinalIgnoreCase)?uri:null;
    }

    /// <summary>A video file or a YouTube video, as far as the address tells.</summary>
    public static bool IsVideo(Uri link)=>YouTubeId(link)!=null||VideoFiles.Contains(Path.GetExtension(link.AbsolutePath),StringComparer.OrdinalIgnoreCase);

    public static string? YouTubeId(Uri link)
    {
        string host=link.Host.ToLowerInvariant();
        string[] path=link.AbsolutePath.Split('/',StringSplitOptions.RemoveEmptyEntries);
        string? id=null;
        if(host=="youtu.be")id=path.FirstOrDefault();
        else if(host is "youtube.com" or "www.youtube.com" or "m.youtube.com" or "music.youtube.com" or "www.youtube-nocookie.com")
            id=path is ["watch"]?link.Query.TrimStart('?').Split('&').FirstOrDefault(pair=>pair.StartsWith("v=",StringComparison.Ordinal))?[2..]:
                path is ["shorts" or "live" or "embed",var video,..]?video:null;
        return id!=null&&VideoId().IsMatch(id)?id:null;
    }

    /// <summary>YouTube plays only inside a page, so a video gets one of ours that fills the screen without its controls.</summary>
    internal static string PlayerPage(string id)=>
        "<!doctype html><html><head><meta charset=\"utf-8\"><style>html,body{margin:0;height:100%;background:#000;overflow:hidden}"+
        "iframe{position:fixed;top:50%;left:50%;width:max(100vw,177.78vh);height:max(100vh,56.25vw);transform:translate(-50%,-50%);border:0}</style></head><body>"+
        "<iframe allow=\"autoplay; encrypted-media\" src=\"https://www.youtube-nocookie.com/embed/"+id+"?autoplay=1&amp;mute=1&amp;controls=0&amp;disablekb=1&amp;loop=1&amp;playlist="+id+
        "&amp;playsinline=1&amp;rel=0&amp;iv_load_policy=3\"></iframe></body></html>";

    /// <summary>Chromium's resolver rules: a page from the internet cannot reach this computer or the home network, by any protocol.</summary>
    public static string ResolverRules(Uri link)
    {
        string own=link.HostNameType==UriHostNameType.IPv6?IPAddress.Parse(link.DnsSafeHost).ToString():link.IdnHost;
        return string.Join(", ",LocalHosts.Select(host=>"MAP "+host+" ~NOTFOUND").Prepend("EXCLUDE "+own));
    }

    /// <summary>The page may reload itself or move within its own site; only while it opens may it be sent to another one.</summary>
    public static bool MayNavigate(string address,Uri? current)=>
        Uri.TryCreate(address,UriKind.Absolute,out var target)&&target.Scheme is "https" or "http"&&
        (current==null||SameSite(target.Host,current.Host));
    private static bool SameSite(string a,string b)=>a.Equals(b,StringComparison.OrdinalIgnoreCase)||
        a.EndsWith("."+b,StringComparison.OrdinalIgnoreCase)||b.EndsWith("."+a,StringComparison.OrdinalIgnoreCase);

    /// <summary>Failures that pass by themselves once the network or the site is back. Chromium calls a refused connection "Unknown".</summary>
    public static bool Temporary(string reason)=>reason is "Unknown" or "Timeout" or "ServerUnreachable" or "ConnectionAborted" or "ConnectionReset" or "Disconnected" or
        "CannotConnect" or "HostNameNotResolved" or "HTTP 408" or "HTTP 429"||reason.StartsWith("HTTP 5",StringComparison.Ordinal);

    [GeneratedRegex(@"\A[A-Za-z0-9_-]{11}\z",RegexOptions.CultureInvariant)]private static partial Regex VideoId();
}
