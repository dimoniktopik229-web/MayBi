using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows.Media.Imaging;

namespace MayBi;

// What the library knows about a wallpaper besides its name. Zero, empty or false means "not said".
internal sealed record WallpaperInfo(int Width=0,int Height=0,long Bytes=0,string Rating="",bool Sound=false,bool Colors=false)
{
    // Steam's own tags, in English as the author chose them.
    internal IReadOnlyList<string> Tags {get;init;}=[];
    internal string Category=>Tags.Count>0?Tags[0]:"";
    // Landscape, Portrait, Square or "".
    internal string Orientation=>Width<=0||Height<=0?"":Width>Height?"Landscape":Width<Height?"Portrait":"Square";
}

// Reads size, orientation, tags, age rating and abilities from the file and its project.json.
// It opens files, so call it away from the UI thread; answers are remembered until the file changes.
internal static class WallpaperMetadata
{
    internal static readonly string[] Ratings=["Everyone","Questionable","Mature"];
    private static readonly ConcurrentDictionary<string,(long Stamp,WallpaperInfo Info)> cache=new(StringComparer.OrdinalIgnoreCase);

    internal static WallpaperInfo Read(WallpaperEntry entry,CancellationToken cancellation=default)
    {
        cancellation.ThrowIfCancellationRequested();
        string project=Project(entry);
        long stamp=Stamp(entry.Path)^(Stamp(project)*31);
        if(cache.TryGetValue(entry.Path,out var known)&&known.Stamp==stamp)return known.Info;
        var info=new WallpaperInfo();
        Attempt(()=>info=FromProject(project,info));
        Attempt(()=>info=info with{Bytes=Size(entry,project,cancellation)});
        Attempt(()=>
        {
            var (width,height)=entry.Kind switch
            {
                "Image"=>ImageSize(entry.Path),
                "Video"=>VideoSize(entry.Path),
                "Engine"=>SceneSize(entry),
                _=>(0,0)
            };
            info=info with{Width=width,Height=height};
        });
        if(cache.Count>=2000)cache.Clear();
        cache[entry.Path]=(stamp,info);
        return info;
    }

    // One unreadable part leaves the others in place.
    private static void Attempt(Action read)
    {
        try{read();}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or NotSupportedException or
            ArgumentException or FileFormatException or OverflowException or InvalidOperationException or System.Runtime.InteropServices.COMException){}
    }

    private static string Project(WallpaperEntry entry)
    {
        if(Path.GetExtension(entry.Path).Equals(".json",StringComparison.OrdinalIgnoreCase))return entry.Path;
        // Only media that came from a project belongs to the project.json beside it.
        if(entry.WorkshopSource.Length==0&&entry.Kind is not ("Engine" or "Web"))return "";
        string path=Path.Combine(Path.GetDirectoryName(entry.Path)??"","project.json");
        return File.Exists(path)?path:"";
    }

    private static long Stamp(string path)
    {
        if(path.Length==0)return 0;
        try{return File.GetLastWriteTimeUtc(path).Ticks;}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){return 0;}
    }

    private static WallpaperInfo FromProject(string project,WallpaperInfo info)
    {
        if(project.Length==0)return info;
        using var json=WallpaperLibraryService.ReadMetadata(project);
        return FromProject(json.RootElement,info);
    }

    internal static WallpaperInfo FromProject(JsonElement root,WallpaperInfo info)
    {
        if(root.ValueKind!=JsonValueKind.Object)return info;
        string rating=root.TryGetProperty("contentrating",out var value)&&value.ValueKind==JsonValueKind.String?value.GetString()??"":"";
        string[] tags=root.TryGetProperty("tags",out var list)&&list.ValueKind==JsonValueKind.Array
            ?list.EnumerateArray().Where(tag=>tag.ValueKind==JsonValueKind.String).Select(tag=>tag.GetString()!.Trim())
                .Where(tag=>tag.Length is >0 and <=60).Distinct(StringComparer.OrdinalIgnoreCase).Take(16).ToArray():[];
        bool sound=false,colors=false;
        if(root.TryGetProperty("general",out var general)&&general.ValueKind==JsonValueKind.Object)
        {
            sound=general.TryGetProperty("supportsaudioprocessing",out var audio)&&audio.ValueKind==JsonValueKind.True;
            // Any colour the author lets people choose; Wallpaper Engine adds schemecolor to nearly every project.
            colors=general.TryGetProperty("properties",out var properties)&&properties.ValueKind==JsonValueKind.Object&&
                properties.EnumerateObject().Any(property=>property.Value.ValueKind==JsonValueKind.Object&&
                    property.Value.TryGetProperty("type",out var type)&&type.ValueKind==JsonValueKind.String&&
                    string.Equals(type.GetString(),"color",StringComparison.OrdinalIgnoreCase));
        }
        return info with{Rating=Ratings.FirstOrDefault(known=>known.Equals(rating,StringComparison.OrdinalIgnoreCase))??"",Tags=tags,Sound=sound,Colors=colors};
    }

    private static long Size(WallpaperEntry entry,string project,CancellationToken cancellation)
    {
        // A page or an unpacked scene is a folder of files; a packed scene and media are one file.
        string package=entry.Kind=="Engine"?WallpaperLibraryService.PackagePath(entry):"";
        if(package.EndsWith(".pkg",StringComparison.OrdinalIgnoreCase))return new FileInfo(package).Length;
        if(entry.Kind is not ("Engine" or "Web")||project.Length==0)return new FileInfo(entry.Path).Length;
        long total=0;int count=0;
        foreach(var file in new DirectoryInfo(Path.GetDirectoryName(project)!).EnumerateFiles("*",new EnumerationOptions{RecurseSubdirectories=true,MaxRecursionDepth=8,AttributesToSkip=FileAttributes.ReparsePoint}))
        {
            cancellation.ThrowIfCancellationRequested();
            if(++count>5000)break;
            total+=file.Length;
        }
        return total;
    }

    private static (int Width,int Height) ImageSize(string path)
    {
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
        var frame=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation|BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None).Frames[0];
        // A phone photo is stored sideways with a note to turn it.
        ushort turn=1;
        try{if(frame.Metadata is BitmapMetadata metadata&&metadata.GetQuery("System.Photo.Orientation") is ushort value)turn=value;}
        catch(Exception ex) when(ex is NotSupportedException or InvalidOperationException or ArgumentException or IOException){}
        return turn>=5?(frame.PixelHeight,frame.PixelWidth):(frame.PixelWidth,frame.PixelHeight);
    }

    private static (int Width,int Height) SceneSize(WallpaperEntry entry)
    {
        string package=WallpaperLibraryService.PackagePath(entry);
        if(package.Length==0)return (0,0);
        using var scene=package.EndsWith(".pkg",StringComparison.OrdinalIgnoreCase)
            ?JsonDocument.Parse(new MemoryStream(WorkshopSceneMedia.SceneDescription(package),false),new JsonDocumentOptions{MaxDepth=64,AllowTrailingCommas=true,CommentHandling=JsonCommentHandling.Skip})
            :WallpaperLibraryService.ReadMetadata(package);
        return SceneSize(scene.RootElement);
    }

    internal static (int Width,int Height) SceneSize(JsonElement scene)
    {
        // A 3D scene has a camera instead of a canvas; it fits any screen and has no size of its own.
        if(scene.ValueKind!=JsonValueKind.Object||!scene.TryGetProperty("general",out var general)||general.ValueKind!=JsonValueKind.Object||
            !general.TryGetProperty("orthogonalprojection",out var canvas)||canvas.ValueKind!=JsonValueKind.Object)return (0,0);
        int Side(string name)=>canvas.TryGetProperty(name,out var side)&&side.ValueKind==JsonValueKind.Number&&side.TryGetDouble(out double pixels)&&pixels is >0 and <=32768?(int)Math.Round(pixels):0;
        int width=Side("width"),height=Side("height");
        return width>0&&height>0?(width,height):(0,0);
    }

    private static (int Width,int Height) VideoSize(string path)
    {
        using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
        return VideoSize(stream);
    }

    // MP4 and AVI say their picture size in the header. Other containers stay unknown.
    internal static (int Width,int Height) VideoSize(Stream stream)
    {
        var start=new byte[72];
        int read=stream.ReadAtLeast(start,start.Length,throwOnEndOfStream:false);
        if(read>=72&&start.AsSpan(0,4).SequenceEqual("RIFF"u8)&&start.AsSpan(8,4).SequenceEqual("AVI "u8)&&start.AsSpan(24,4).SequenceEqual("avih"u8))
            return Sane(BinaryPrimitives.ReadUInt32LittleEndian(start.AsSpan(64)),BinaryPrimitives.ReadUInt32LittleEndian(start.AsSpan(68)));
        if(read>=8&&start.AsSpan(4,4).SequenceEqual("ftyp"u8))return Track(stream,0,stream.Length,0);
        return (0,0);
    }

    private static (int Width,int Height) Track(Stream stream,long from,long to,int depth)
    {
        Span<byte> header=stackalloc byte[16];
        for(int boxes=0;boxes<4096&&from+8<=to;boxes++)
        {
            stream.Position=from;stream.ReadExactly(header[..8]);
            long size=BinaryPrimitives.ReadUInt32BigEndian(header);int skip=8;
            string type=Encoding.ASCII.GetString(header.Slice(4,4));
            if(size==1){stream.ReadExactly(header[..8]);size=(long)Math.Min(BinaryPrimitives.ReadUInt64BigEndian(header),long.MaxValue);skip=16;}
            else if(size==0)size=to-from;
            if(size<skip||size>to-from)return (0,0);
            if(depth==0&&type=="moov"||depth==1&&type=="trak")
            {
                // An audio track has a size of zero, so the search goes on to the picture.
                var found=Track(stream,from+skip,from+size,depth+1);
                if(found.Width>0)return found;
            }
            else if(depth==2&&type=="tkhd")
            {
                // The turn matrix and the size, both in 16.16, close the box.
                if(size-skip<44)return (0,0);
                Span<byte> tail=stackalloc byte[44];
                stream.Position=from+size-44;stream.ReadExactly(tail);
                bool turned=BinaryPrimitives.ReadInt32BigEndian(tail)==0&&BinaryPrimitives.ReadInt32BigEndian(tail[4..])!=0;
                var (width,height)=Sane(BinaryPrimitives.ReadUInt32BigEndian(tail[36..])>>16,BinaryPrimitives.ReadUInt32BigEndian(tail[40..])>>16);
                return turned?(height,width):(width,height);
            }
            from+=size;
        }
        return (0,0);
    }

    private static (int Width,int Height) Sane(uint width,uint height)=>width is >0 and <=32768&&height is >0 and <=32768?((int)width,(int)height):(0,0);
}
