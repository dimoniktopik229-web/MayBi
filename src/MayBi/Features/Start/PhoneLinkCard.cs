using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

// Phone Link maintains this same local card for Windows Start even with its windows closed.
// Only the device header is read; notification and message contents are not imported.
internal static class PhoneLinkCard
{
    private static readonly object gate=new();
    private static DateTime cachedWrite;
    private static long cachedLength=-1;
    private static PhoneLinkState? cached;
    internal static PhoneLinkState? Read()
    {
        try
        {
            string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Packages","Microsoft.YourPhone_8wekyb3d8bbwe","LocalState","StartMenu","StartMenuCompanion.json");
            lock(gate)
            {
                var info=new FileInfo(path);if(!info.Exists)return null;
                if(cached!=null&&info.LastWriteTimeUtc==cachedWrite&&info.Length==cachedLength)return cached;
                using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
                if(stream.Length>4*1024*1024)return null;
                using var reader=new StreamReader(stream);var state=Parse(reader.ReadToEnd());
                cachedWrite=info.LastWriteTimeUtc;cachedLength=info.Length;cached=state;return state;
            }
        }
        catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}catch(JsonException){return null;}
    }
    internal static PhoneLinkState? Parse(string json)
    {
        using var document=JsonDocument.Parse(json);
        var root=document.RootElement;
        if(!root.TryGetProperty("speak",out var speech)||speech.ValueKind!=JsonValueKind.String)return null;
        string status=speech.GetString()??"";
        string[] connected={"Установлено подключение к компьютеру","Connected to your PC","Connected to PC","Connected to this PC"};
        string[] disconnected={"Не подключен","Не подключён","Не подключено","Нет подключения","Отключен","Отключён","Disconnected","Not connected","Connecting to"," - Подключение к"};
        // Check negative states before positive substrings.
        if(disconnected.Any(s=>status.Contains(s,StringComparison.OrdinalIgnoreCase)))return PhoneLinkState.Offline;
        string? marker=connected.FirstOrDefault(s=>status.Contains(s,StringComparison.OrdinalIgnoreCase));
        if(marker==null)return null;
        string name=status[..status.IndexOf(marker,StringComparison.OrdinalIgnoreCase)].Trim(' ','-','—','–');
        string? image=null,mirror=null;
        if(root.TryGetProperty("body",out var body)&&body.ValueKind==JsonValueKind.Array&&body.GetArrayLength()>0)
            ReadHeader(body[0],ref image,ref mirror);
        return new(true,name,IntPtr.Zero,System.Windows.Rect.Empty,"Phone Link Start card",PictureData:image,MirrorUri:mirror);
    }
    private static void ReadHeader(JsonElement node,ref string? image,ref string? mirror)
    {
        if(node.ValueKind==JsonValueKind.Array){foreach(var child in node.EnumerateArray())ReadHeader(child,ref image,ref mirror);return;}
        if(node.ValueKind!=JsonValueKind.Object)return;
        if(node.TryGetProperty("type",out var type)&&type.GetString()=="Image"&&image==null&&node.TryGetProperty("url",out var picture))
        {
            string? value=picture.GetString();if(value?.StartsWith("data:image/",StringComparison.Ordinal)==true&&value.Length<1024*1024)image=value;
        }
        if(node.TryGetProperty("selectAction",out var action)&&action.TryGetProperty("url",out var url))
        {
            string? value=url.GetString();if(value!=null&&value.StartsWith("ms-phone:remoting?",StringComparison.OrdinalIgnoreCase)&&value.Contains("packagename=yourphone.phonescreen",StringComparison.OrdinalIgnoreCase))mirror=value;
        }
        foreach(var property in node.EnumerateObject())if(property.Value.ValueKind is JsonValueKind.Array or JsonValueKind.Object)ReadHeader(property.Value,ref image,ref mirror);
    }
}
