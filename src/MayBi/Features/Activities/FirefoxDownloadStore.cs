using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

// Firefox keeps unfinished downloads in each profile's downloads.json: the final name, the .part file,
// the full size and whether it was paused or failed. Only those fields are read.
internal static class FirefoxDownloadStore
{
    internal static IEnumerable<string> ProfileStores()
    {
        string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"Mozilla\Firefox\Profiles");
        string[] profiles;
        try{profiles=Directory.Exists(root)?Directory.GetDirectories(root):Array.Empty<string>();}
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){yield break;}
        foreach(var profile in profiles)yield return Path.Combine(profile,"downloads.json");
    }

    internal static Dictionary<string,ChromiumDownloadHistory.Download> Read(string store,IReadOnlyList<string> paths)
    {
        var matches=new Dictionary<string,ChromiumDownloadHistory.Download>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var file=new FileInfo(store);
            if(!file.Exists||file.Length>4<<20)return matches;
            using var stream=new FileStream(store,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            using var document=JsonDocument.Parse(stream);
            if(!document.RootElement.TryGetProperty("list",out var list)||list.ValueKind!=JsonValueKind.Array)return matches;
            var wanted=paths.ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach(var item in list.EnumerateArray())
            {
                if(!item.TryGetProperty("target",out var target)||Text(target,"partFilePath") is not {} part||!wanted.Contains(part))continue;
                long total=item.TryGetProperty("totalBytes",out var size)&&size.TryGetInt64(out long bytes)?bytes:0;
                // A pause is a cancel that keeps its partial data; an error object is a failure.
                int state=item.TryGetProperty("errorObj",out _)?ChromiumDownloadHistory.Interrupted:
                    item.TryGetProperty("canceled",out var canceled)&&canceled.ValueKind==JsonValueKind.True?ChromiumDownloadHistory.Held:0;
                matches[part]=new(part,Text(target,"path")??"",0,total,state);
            }
        }
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or ArgumentException){}
        return matches;
    }

    private static string? Text(JsonElement element,string name)=>
        element.ValueKind==JsonValueKind.Object&&element.TryGetProperty(name,out var value)&&value.ValueKind==JsonValueKind.String?value.GetString():null;
}
