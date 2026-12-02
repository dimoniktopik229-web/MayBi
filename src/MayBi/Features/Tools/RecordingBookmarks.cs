using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal sealed record RecordingBookmark(long Milliseconds,string Label)
{
    internal TimeSpan Position=>TimeSpan.FromMilliseconds(Milliseconds);
}
internal static class RecordingBookmarks
{
    internal static string Sidecar(string path)=>path+".maybi-bookmarks.json";
    internal static RecordingBookmark[] Normalize(IEnumerable<RecordingBookmark>? bookmarks)
        =>(bookmarks??[]).Where(x=>x!=null&&x.Milliseconds>=0&&x.Milliseconds<=TimeSpan.MaxValue.Ticks/TimeSpan.TicksPerMillisecond)
            .Select(x=>{var label=(x.Label??"").Trim();return new RecordingBookmark(x.Milliseconds,label.Length>100?label[..100]:label);})
            .OrderBy(x=>x.Milliseconds).Take(2000).ToArray();
    internal static void Save(string video,IEnumerable<RecordingBookmark> marks)
    {
        var items=Normalize(marks);var path=Sidecar(video);
        if(items.Length==0){if(File.Exists(path))File.Delete(path);return;}
        var temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllText(temporary,JsonSerializer.Serialize(items));File.Move(temporary,path,true);}
        finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
    internal static RecordingBookmark[] Read(string video)
    {
        try{var path=Sidecar(video);if(!File.Exists(path)||new FileInfo(path).Length>1024*1024)return [];
            return Normalize(JsonSerializer.Deserialize<RecordingBookmark[]>(File.ReadAllText(path)));}
        catch(IOException){return [];}catch(UnauthorizedAccessException){return [];}catch(JsonException){return [];}
    }
}
