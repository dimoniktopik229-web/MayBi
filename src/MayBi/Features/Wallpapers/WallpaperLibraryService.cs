using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;
using MayBi.WallpaperWeb;

namespace MayBi;

internal sealed record WallpaperDiscovery(string EnginePath,IReadOnlyList<WallpaperEntry> Entries);

internal static partial class WallpaperLibraryService
{
    private const long MetadataLimit=2*1024*1024;
    private static readonly string[] ProjectTypes={"scene","web","video","image"};
    // Whether the wallpaper can be opened: its file is there, or it is a web address.
    internal static bool Available(string path)=>WallpaperLink.IsLink(path)||File.Exists(path);
    internal static string Kind(string path)=>WallpaperLink.IsLink(path)?LinkPolicy.Parse(path)!=null?"Web":"Unsupported":System.IO.Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" or ".png" or ".bmp"=>"Image",
        ".mp4" or ".wmv" or ".m4v" or ".avi"=>"Video",
        ".json" or ".pkg"=>"Engine",
        ".html" or ".htm"=>"Web",
        _=>"Unsupported"
    };
    internal static WallpaperEntry Import(string path)
    {
        path=System.IO.Path.GetFullPath(path);
        if(Directory.Exists(path))return ReadProject(System.IO.Path.Combine(path,"project.json"));
        if(!File.Exists(path))throw new FileNotFoundException(Localization.Text("Wallpaper file was not found."),path);
        string kind=Kind(path);if(kind=="Unsupported")throw new InvalidDataException(Localization.Text("This wallpaper format is not supported."));
        if(System.IO.Path.GetExtension(path).Equals(".json",StringComparison.OrdinalIgnoreCase))return ReadProject(path);
        // Local imports keep references. Removing a library item never deletes the source.
        var item=new WallpaperEntry{Path=path,Name=System.IO.Path.GetFileNameWithoutExtension(path),Kind=kind};
        if(kind=="Image")item.PreviewPath=path;
        else if(kind is "Engine" or "Web" && File.Exists(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!,"project.json")))return ReadProject(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!,"project.json"));
        else if(kind=="Web")
        {
            // A lone page is served with its parent folder as the allowed root, which would expose unrelated files.
            // Give it a private folder of its own instead (it keeps working when it needs no sibling files).
            try
            {
                string root=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MayBi","Wallpapers","Web");
                string id=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(path.ToLowerInvariant())))[..24];
                string folder=System.IO.Path.Combine(root,id),copy=System.IO.Path.Combine(folder,System.IO.Path.GetFileName(path));
                if(!string.Equals(System.IO.Path.GetDirectoryName(path),folder,StringComparison.OrdinalIgnoreCase))
                {
                    if(new FileInfo(path).Length>MetadataLimit*16)throw new InvalidDataException(Localization.Text("This wallpaper format is not supported."));
                    Directory.CreateDirectory(folder);File.Copy(path,copy,true);item.Path=copy;
                }
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or NotSupportedException){throw new IOException(Localization.Text("Could not copy the web wallpaper into the library folder."),ex);}
        }
        return item;
    }
    internal static WallpaperEntry ReadProject(string project,bool requireComplete=false,CancellationToken cancellation=default)
    {
        using var json=ReadMetadata(project);var root=json.RootElement;string dir=System.IO.Path.GetDirectoryName(project)!;
        if(root.ValueKind!=JsonValueKind.Object)throw new InvalidDataException(Localization.Text("This is not a supported Wallpaper Engine project."));
        if(!root.TryGetProperty("type",out var type)||type.ValueKind!=JsonValueKind.String||!ProjectTypes.Contains(type.GetString(),StringComparer.OrdinalIgnoreCase))throw new InvalidDataException(Localization.Text("This is not a supported Wallpaper Engine project."));
        string preview=ContainedFile(dir,root.TryGetProperty("preview",out var p)&&p.ValueKind==JsonValueKind.String?p.GetString():null);
        var entry=new WallpaperEntry{Path=System.IO.Path.GetFullPath(project),Name=root.TryGetProperty("title",out var title)&&title.ValueKind==JsonValueKind.String?title.GetString()??System.IO.Path.GetFileName(dir):System.IO.Path.GetFileName(dir),Kind="Engine",PreviewPath=preview,WorkshopId=Digits().IsMatch(System.IO.Path.GetFileName(dir))?System.IO.Path.GetFileName(dir):""};
        // Video projects contain an ordinary media file. Play that file directly;
        // scene/web projects remain engine projects and are never flattened to a preview.
        if(type.GetString()!.Equals("video",StringComparison.OrdinalIgnoreCase)||type.GetString()!.Equals("image",StringComparison.OrdinalIgnoreCase))
        {
            string media=ContainedFile(dir,root.TryGetProperty("file",out var file)&&file.ValueKind==JsonValueKind.String?file.GetString():null);
            string expected=type.GetString()!.Equals("video",StringComparison.OrdinalIgnoreCase)?"Video":"Image";
            if(media.Length==0||Kind(media)!=expected)throw new InvalidDataException(Localization.Text("The project media file is missing, outside its folder, or unsupported. Add a local image or MP4 video instead."));
            entry.Path=media;entry.Kind=expected;entry.WorkshopSource="ProjectMedia";if(expected=="Image")entry.PreviewPath=media;
        }
        else if(type.GetString()!.Equals("web",StringComparison.OrdinalIgnoreCase)&&WebEntryFile(project,root).Length>0)
            entry.Kind="Web";
        if(requireComplete)
        {
            string payload=entry.Kind switch
            {
                "Engine"=>ScenePackagePath(project,root),
                "Web"=>WebEntryFile(project,root),
                _=>entry.Path
            };
            if(payload.Length==0||new FileInfo(payload).Length==0)
                throw new InvalidDataException(Localization.Text("The Workshop project has missing or incomplete files."));
            if(entry.Kind=="Engine")
            {
                if(Path.GetExtension(payload).Equals(".pkg",StringComparison.OrdinalIgnoreCase))
                    WorkshopSceneMedia.ValidatePackage(payload,cancellation);
                else
                {
                    using var scene=ReadMetadata(payload);
                    if(scene.RootElement.ValueKind!=JsonValueKind.Object)
                        throw new InvalidDataException(Localization.Text("The Workshop project has missing or incomplete files."));
                }
            }
        }
        return entry;
    }
    internal static string WebEntryFile(string source)
    {
        if(Kind(source)=="Web")return ContainedFile(Path.GetDirectoryName(source)!,Path.GetFileName(source));
        using var metadata=ReadMetadata(source);
        var root=metadata.RootElement;
        return root.ValueKind==JsonValueKind.Object&&root.TryGetProperty("type",out var type)&&type.ValueKind==JsonValueKind.String&&
            string.Equals(type.GetString(),"web",StringComparison.OrdinalIgnoreCase)?WebEntryFile(source,root):"";
    }
    private static string WebEntryFile(string source,JsonElement root)
    {
        string? name=root.TryGetProperty("file",out var file)&&file.ValueKind==JsonValueKind.String?file.GetString():"index.html";
        string path=ContainedFile(Path.GetDirectoryName(source)!,name);
        return Kind(path)=="Web"?path:"";
    }
    internal static JsonDocument ReadMetadata(string path)
    {
        var info=new FileInfo(path);if(!info.Exists||info.Length>MetadataLimit)throw new InvalidDataException(Localization.Text("Wallpaper metadata is missing or too large."));
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);return JsonDocument.Parse(stream,new JsonDocumentOptions{MaxDepth=32,AllowTrailingCommas=true,CommentHandling=JsonCommentHandling.Skip});
    }
    internal static string ContainedFile(string directory,string? relative)
    {
        if(string.IsNullOrWhiteSpace(relative)||System.IO.Path.IsPathRooted(relative)||relative.Contains(':'))return "";
        if(relative.Split(System.IO.Path.DirectorySeparatorChar,System.IO.Path.AltDirectorySeparatorChar)
            .Any(component=>component==".."||(component!="."&&(component.EndsWith('.')||component.EndsWith(' ')))))return "";
        try
        {
            string root=System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(directory));
            string path=System.IO.Path.GetFullPath(System.IO.Path.Combine(root,relative));
            string remainder=System.IO.Path.GetRelativePath(root,path);
            if(remainder is "." or ".."||remainder.StartsWith(".."+System.IO.Path.DirectorySeparatorChar,StringComparison.Ordinal)||
                System.IO.Path.IsPathRooted(remainder)||!File.Exists(path))return "";
            string segment=root;
            foreach(string component in remainder.Split(System.IO.Path.DirectorySeparatorChar))
            {
                segment=System.IO.Path.Combine(segment,component);
                if((File.GetAttributes(segment)&FileAttributes.ReparsePoint)!=0)return "";
            }
            return path;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){return "";}
    }
    internal static bool HasCover(WallpaperEntry project)=>project.Kind is "Engine" or "Web"&&File.Exists(project.PreviewPath)&&
        (Kind(project.PreviewPath)=="Image"||IsAnimatedCover(project.PreviewPath));
    internal static bool IsAnimatedCover(string path)=>System.IO.Path.GetExtension(path).Equals(".gif",StringComparison.OrdinalIgnoreCase);
    internal static WallpaperEntry AsCover(WallpaperEntry project,string? cache=null,CancellationToken cancellation=default)
    {
        if(!HasCover(project))
            throw new InvalidDataException(Localization.Text("This project has no supported still cover."));
        string path=IsAnimatedCover(project.PreviewPath)
            ? WorkshopSceneMedia.ExtractCover(project.PreviewPath,cache??throw new ArgumentNullException(nameof(cache)),cancellation)
            : project.PreviewPath;
        return AsNativeAsset(project,path,"Cover");
    }
    internal static WallpaperEntry AsNativeAsset(WallpaperEntry project,string path,string source)
    {
        string kind=Kind(path);
        if(kind is not ("Image" or "Video"))throw new InvalidDataException(Localization.Text("This wallpaper format is not supported."));
        return new WallpaperEntry{Path=path,Kind=kind,WorkshopId=project.WorkshopId,WorkshopSource=source,
            Name=project.Name,PreviewPath=kind=="Image"?path:project.PreviewPath};
    }
    internal static string PackagePath(WallpaperEntry project)
    {
        if(project.Kind!="Engine"||!File.Exists(project.Path))return "";
        if(System.IO.Path.GetExtension(project.Path).Equals(".pkg",StringComparison.OrdinalIgnoreCase))return project.Path;
        if(!System.IO.Path.GetExtension(project.Path).Equals(".json",StringComparison.OrdinalIgnoreCase))return "";
        using var metadata=ReadMetadata(project.Path);
        return ScenePackagePath(project.Path,metadata.RootElement);
    }
    private static string ScenePackagePath(string project,JsonElement value)
    {
        if(value.ValueKind!=JsonValueKind.Object||!value.TryGetProperty("type",out var type)||type.ValueKind!=JsonValueKind.String||
            !string.Equals(type.GetString(),"scene",StringComparison.OrdinalIgnoreCase))return "";
        string? file=value.TryGetProperty("file",out var name)&&name.ValueKind==JsonValueKind.String?name.GetString():"scene.pkg";
        string directory=System.IO.Path.GetDirectoryName(project)!;
        string? extension=System.IO.Path.GetExtension(file);
        if(string.Equals(extension,".pkg",StringComparison.OrdinalIgnoreCase))return ContainedFile(directory,file);
        if(string.Equals(extension,".json",StringComparison.OrdinalIgnoreCase))
        {
            string packaged=ContainedFile(directory,System.IO.Path.ChangeExtension(file,".pkg"));
            return packaged.Length>0?packaged:ContainedFile(directory,file);
        }
        return "";
    }
    internal static string? WorkshopId(string input)
    {
        input=input.Trim();if(Digits().IsMatch(input))return input;
        if(!Uri.TryCreate(input,UriKind.Absolute,out var uri)||uri.Scheme!="https"||!uri.Host.Equals("steamcommunity.com",StringComparison.OrdinalIgnoreCase)||uri.AbsolutePath!="/sharedfiles/filedetails/")return null;
        foreach(string pair in uri.Query.TrimStart('?').Split('&')){var parts=pair.Split('=',2);if(parts.Length==2&&parts[0]=="id"&&Digits().IsMatch(parts[1]))return parts[1];}
        return null;
    }
    internal static Uri WorkshopUri(string id)
    {
        if(!Digits().IsMatch(id))throw new ArgumentException("Invalid Workshop item ID.",nameof(id));
        return new Uri("steam://url/CommunityFilePage/"+id);
    }
    internal static IReadOnlyList<string> SteamLibraries(IEnumerable<string> steamRoots,CancellationToken cancellation=default)
    {
        cancellation.ThrowIfCancellationRequested();
        var result=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(string candidate in steamRoots)
        {
            cancellation.ThrowIfCancellationRequested();
            if(string.IsNullOrWhiteSpace(candidate))continue;
            // One malformed registry path or unreadable libraryfolders.vdf must not break
            // wallpaper discovery or the Steam integration for every other library.
            try
            {
                string root=System.IO.Path.GetFullPath(candidate);if(!Directory.Exists(root))continue;result.Add(root);
                string vdf=System.IO.Path.Combine(root,"steamapps","libraryfolders.vdf");
                if(!File.Exists(vdf)||new FileInfo(vdf).Length>MetadataLimit)continue;
                foreach(Match m in LibraryPath().Matches(File.ReadAllText(vdf)))
                {
                    cancellation.ThrowIfCancellationRequested();
                    string path=m.Groups[1].Value.Replace("\\\\","\\");
                    try{if(Directory.Exists(path))result.Add(System.IO.Path.GetFullPath(path));}
                    catch(Exception ex) when(ex is ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException){}
                }
            }
            catch(Exception ex) when(ex is ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException){}
        }
        cancellation.ThrowIfCancellationRequested();
        return result.ToArray();
    }
    internal static WallpaperDiscovery Discover(IEnumerable<string> roots,CancellationToken cancellation=default)
    {
        var entries=new List<WallpaperEntry>();string engine="";
        foreach(string root in SteamLibraries(roots,cancellation))
        {
            cancellation.ThrowIfCancellationRequested();
            string installation=System.IO.Path.Combine(root,"steamapps","common","wallpaper_engine");
            if(engine.Length==0)foreach(string exe in new[]{"wallpaper64.exe","wallpaper32.exe"}){string path=System.IO.Path.Combine(installation,exe);if(File.Exists(path)){engine=path;break;}}
            var steamInstallation=SteamWorkshopAcquisition.ReadInstallation(root);
            string workshopFolder=System.IO.Path.Combine(root,"steamapps","workshop","content","431960");
            foreach(string folder in new[]{workshopFolder,System.IO.Path.Combine(installation,"projects","myprojects")})
            {
                if(!Directory.Exists(folder))continue;
                try
                {
                    // One directory level only: no recursive scan, network calls or writes.
                    foreach(string directory in Directory.EnumerateDirectories(folder).Take(2000))
                    {
                        cancellation.ThrowIfCancellationRequested();if(entries.Count>=1000)break;
                        string project=System.IO.Path.Combine(directory,"project.json");if(!File.Exists(project))continue;
                        try
                        {
                            if(folder==workshopFolder)
                            {
                                if(steamInstallation is {} snapshot&&SteamWorkshopAcquisition.FindReady(snapshot,Path.GetFileName(directory),cancellation) is {} ready)entries.Add(ready.Entry);
                            }
                            else entries.Add(ReadProject(project));
                        }
                        catch(Exception ex) when(ex is IOException or JsonException or InvalidDataException or UnauthorizedAccessException or ArgumentException){}
                    }
                }catch(UnauthorizedAccessException){}catch(IOException){}
            }
        }
        return new(engine,entries.DistinctBy(x=>x.Path,StringComparer.OrdinalIgnoreCase).ToArray());
    }
    internal static WallpaperEntry? FindDownloaded(IEnumerable<string> roots,string id,CancellationToken cancellation=default)
    {
        cancellation.ThrowIfCancellationRequested();
        if(!Digits().IsMatch(id))return null;
        // Only polling needs a signature to compare successive snapshots.
        return SteamWorkshopAcquisition.FindReady(SteamLibraries(roots,cancellation),id,cancellation,includeSignature:false)?.Entry;
    }
    internal static IEnumerable<string> InstalledSteamRoots()
    {
        string? registry=null;try{registry=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;}catch(Exception ex) when(ex is UnauthorizedAccessException or System.Security.SecurityException){}
        if(!string.IsNullOrEmpty(registry))yield return registry;
        yield return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
        // These conventional locations are checked, never enumerated recursively.
        foreach(var drive in DriveInfo.GetDrives().Where(x=>x.DriveType==DriveType.Fixed))foreach(string location in new[]{"Steam","Games\\Steam","SteamLibrary"})yield return System.IO.Path.Combine(drive.RootDirectory.FullName,location);
    }
    [GeneratedRegex(@"\A[0-9]{1,20}\z",RegexOptions.CultureInvariant)]private static partial Regex Digits();
    [GeneratedRegex("\\\"path\\\"\\s*\\\"([^\\\"]+)\\\"",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)]private static partial Regex LibraryPath();
}
