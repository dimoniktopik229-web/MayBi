using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Xml.Linq;
using Windows.Management.Deployment;

namespace MayBi;

// Read the installed application's own manifest artwork. Shell can return a
// cached 32px image even when the package ships an unplated 256px logo.
internal static class PackageAppIcon
{
    internal static BitmapSource? Read(string appId,int pixels,string? expectedExecutable=null)
    {
        if(!WindowsAppCatalog.ValidAppId(appId))return null;
        try
        {
            int separator=appId.IndexOf('!');string family=appId[..separator],application=appId[(separator+1)..];
            var manager=new PackageManager();
            foreach(var package in manager.FindPackagesForUser("",family).Take(8))
            {
                if(package.IsResourcePackage||package.IsFramework)continue;
                var icon=ReadInstalled(package.InstalledLocation.Path,application,pixels,expectedExecutable);
                if(icon!=null)return icon;
            }
        }
        catch{} // Access restrictions or resource-only packages retain Shell fallback.
        return null;
    }
    internal static BitmapSource? ReadInstalled(string root,string application,int pixels,string? expectedExecutable=null)
    {
        try
        {
            if(!AppIconCache.LocalPath(root))return null;
            string manifest=Path.Combine(root,"AppxManifest.xml");
            if(new FileInfo(manifest).Length>2*1024*1024)return null;
            using var reader=XmlReader.Create(manifest,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=2*1024*1024});
            var document=XDocument.Load(reader);
            var app=document.Descendants().FirstOrDefault(x=>x.Name.LocalName=="Application"&&(string?)x.Attribute("Id")==application);
            if(expectedExecutable!=null)
            {
                string? declared=(string?)app?.Attribute("Executable");
                string? actual=declared==null?null:ContainedPath(root,declared);
                if(actual==null||!actual.Equals(Path.GetFullPath(expectedExecutable),StringComparison.OrdinalIgnoreCase))return null;
            }
            var visual=app?.Elements().FirstOrDefault(x=>x.Name.LocalName=="VisualElements");
            if(visual==null)return null;
            foreach(string name in new[]{"Square44x44Logo","Square150x150Logo","Logo"})
            {
                string? logo=(string?)visual.Attribute(name);if(string.IsNullOrWhiteSpace(logo))continue;
                foreach(string candidate in Candidates(root,logo,pixels,name=="Square150x150Logo"?150:44))
                {
                    var image=ReadImage(candidate);if(image!=null)return image;
                }
            }
        }
        catch{}
        return null;
    }
    internal static IEnumerable<string> Candidates(string root,string logo,int pixels,int logicalSize=44)
    {
        // Resource URIs, traversal, remote paths and non-image payloads are not
        // filesystem logo paths. Never resolve them or leave the package root.
        string? path=ContainedPath(root,logo);if(path==null)return Array.Empty<string>();
        string extension=Path.GetExtension(path);if(!extension.Equals(".png",StringComparison.OrdinalIgnoreCase)&&!extension.Equals(".jpg",StringComparison.OrdinalIgnoreCase)&&!extension.Equals(".jpeg",StringComparison.OrdinalIgnoreCase))return Array.Empty<string>();
        string? directory=Path.GetDirectoryName(path);if(directory==null||!Directory.Exists(directory))return Array.Empty<string>();
        string stem=Path.GetFileNameWithoutExtension(path);
        return Directory.EnumerateFiles(directory,stem+"*"+extension).Take(512)
            .Where(file=>AssetVariant(stem,Path.GetFileNameWithoutExtension(file)))
            .Select(file=>new{Path=file,Size=VariantSize(Path.GetFileNameWithoutExtension(file),logicalSize),Unplated=Path.GetFileName(file).Contains("altform-unplated",StringComparison.OrdinalIgnoreCase)})
            .OrderBy(x=>x.Size>=pixels?0:1).ThenBy(x=>x.Size>=pixels?x.Size:-x.Size).ThenBy(x=>x.Unplated?0:1).ThenBy(x=>x.Path,StringComparer.OrdinalIgnoreCase).Select(x=>x.Path).ToArray();
    }
    internal static string? ContainedPath(string root,string relative)
    {
        try
        {
            if(string.IsNullOrWhiteSpace(relative)||Path.IsPathRooted(relative)||relative.Contains(':')||relative.Split('\\','/').Any(x=>x==".."))return null;
            string prefix=Path.GetFullPath(root).TrimEnd('\\','/')+Path.DirectorySeparatorChar;
            string path=Path.GetFullPath(Path.Combine(prefix,relative));
            return path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)?path:null;
        }
        catch{return null;}
    }
    private static bool AssetVariant(string stem,string name)
    {
        if(name.Equals(stem,StringComparison.OrdinalIgnoreCase))return true;
        if(!name.StartsWith(stem+".",StringComparison.OrdinalIgnoreCase))return false;
        // Select ordinary full-colour artwork, never high-contrast silhouettes
        // or a light-theme-only alternative without knowing the target theme.
        string suffix=name[(stem.Length+1)..];
        return Regex.IsMatch(suffix,@"^(?:targetsize-\d+|scale-\d+)(?:_altform-unplated)?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    private static int VariantSize(string name,int logical)
    {
        var target=Regex.Match(name,@"\.targetsize-(\d+)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        if(target.Success&&int.TryParse(target.Groups[1].Value,out int size))return Math.Clamp(size,1,4096);
        var scale=Regex.Match(name,@"\.scale-(\d+)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        return scale.Success&&int.TryParse(scale.Groups[1].Value,out int percent)?Math.Clamp(logical*percent/100,1,4096):logical;
    }
    private static BitmapSource? ReadImage(string path)
    {
        try
        {
            if(new FileInfo(path).Length>16*1024*1024)return null;
            using var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            var image=decoder.Frames.FirstOrDefault();
            if(image==null||image.PixelWidth<1||image.PixelHeight<1||image.PixelWidth>2048||image.PixelHeight>2048)return null;
            image.Freeze();return image;
        }
        catch{return null;}
    }
}
