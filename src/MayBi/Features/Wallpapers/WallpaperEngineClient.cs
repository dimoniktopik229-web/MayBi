using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal sealed record WallpaperProperty(string Key,string Caption,string Type,JsonElement Value,double Minimum,double Maximum,IReadOnlyList<(string Text,JsonElement Value)> Options,double Order=0,string Group="",string Condition="");

internal sealed class WallpaperEngineClient
{
    // Official controls: https://help.wallpaperengine.io/en/functionality/cli.html
    // No undocumented config writes. ArgumentList handles filenames/JSON as individual arguments.
    private readonly Action<ProcessStartInfo> launch;
    private readonly Func<string,bool> running;
    internal WallpaperEngineClient(Action<ProcessStartInfo>? launch=null,Func<string,bool>? running=null)
    {this.launch=launch??(info=>{using var process=Process.Start(info);});this.running=running??IsRunning;}
    internal bool Available(string executable)=>File.Exists(executable)&&new[]{"wallpaper32.exe","wallpaper64.exe"}.Contains(Path.GetFileName(executable),StringComparer.OrdinalIgnoreCase);
    internal bool IsReady(string executable)=>Available(executable)&&running(executable);
    private static readonly object runningLock=new();
    private static string runningExecutable="";
    private static bool runningResult;
    private static long runningStamp;
    // Process enumeration is costly and is asked several times per UI refresh; reuse the answer for a few seconds.
    private static bool IsRunning(string executable)
    {
        lock(runningLock)
        {
            if(runningStamp!=0&&runningExecutable==executable&&Stopwatch.GetElapsedTime(runningStamp).TotalSeconds<3)return runningResult;
        }
        bool result=ScanRunning(executable);
        lock(runningLock){runningExecutable=executable;runningResult=result;runningStamp=Stopwatch.GetTimestamp();}
        return result;
    }
    private static bool ScanRunning(string executable)
    {
        foreach(string name in new[]{"wallpaper32","wallpaper64"})foreach(var process in Process.GetProcessesByName(name))using(process)
        {
            try{if(string.Equals(Path.GetDirectoryName(process.MainModule?.FileName),Path.GetDirectoryName(executable),StringComparison.OrdinalIgnoreCase))return true;}catch(Exception ex) when(ex is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException){}
        }
        return false;
    }
    internal void Open(string executable,string project,int monitor)
    {
        if(!File.Exists(project))throw new FileNotFoundException(Localization.Text("Wallpaper file was not found."),project);
        Send(executable,"openWallpaper","-file",Path.GetFullPath(project),"-monitor",monitor.ToString(CultureInfo.InvariantCulture));
    }
    internal void Close(string executable,int monitor)=>Send(executable,"closeWallpaper","-monitor",monitor.ToString(CultureInfo.InvariantCulture));
    internal void Pause(string executable,bool paused)=>Send(executable,paused?"pause":"play");
    internal void ApplyProperties(string executable,int monitor,IReadOnlyDictionary<string,JsonElement> properties,IReadOnlyList<WallpaperProperty> available)
    {
        if(properties.Count==0)return;
        var valid=Validate(properties,available);string json=JsonSerializer.Serialize(valid);
        if(json.Length>48*1024)throw new InvalidDataException(Localization.Text("Wallpaper properties are too large."));
        Send(executable,"applyProperties","-properties","RAW~("+json+")~END","-monitor",monitor.ToString(CultureInfo.InvariantCulture));
    }
    private void Send(string executable,string command,params string[] arguments)
    {
        if(!IsReady(executable))throw new InvalidOperationException(Localization.Text("Start the installed Wallpaper Engine first."));
        var info=new ProcessStartInfo(Path.GetFullPath(executable)){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(executable)!};
        info.ArgumentList.Add("-control");info.ArgumentList.Add(command);foreach(string argument in arguments)info.ArgumentList.Add(argument);launch(info);
    }
    internal static IReadOnlyList<WallpaperProperty> ReadProperties(string project)
    {
        if(!Path.GetExtension(project).Equals(".json",StringComparison.OrdinalIgnoreCase))return Array.Empty<WallpaperProperty>();
        using var document=WallpaperLibraryService.ReadMetadata(project);var root=document.RootElement;
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("general",out var general)||general.ValueKind!=JsonValueKind.Object||!general.TryGetProperty("properties",out var properties)||properties.ValueKind!=JsonValueKind.Object)return Array.Empty<WallpaperProperty>();
        var result=new List<WallpaperProperty>();
        static double Order(JsonElement p) => p.ValueKind==JsonValueKind.Object && p.TryGetProperty("order",out var order)&&order.ValueKind==JsonValueKind.Number&&order.TryGetDouble(out double n)&&double.IsFinite(n)?n:0;
        string group="";
        foreach(var property in properties.EnumerateObject().Take(2048).OrderBy(x=>Order(x.Value)))
        {
            if(result.Count>=512)break;
            var p=property.Value;if(p.ValueKind!=JsonValueKind.Object||!p.TryGetProperty("type",out var type)||type.ValueKind!=JsonValueKind.String)continue;
            string caption=p.TryGetProperty("text",out var t)&&t.ValueKind==JsonValueKind.String?t.GetString()??property.Name:property.Name;
            string kind=type.GetString()??"";
            if(kind=="group"){group=caption;continue;}
            if(kind is not ("slider" or "bool" or "combo" or "color" or "textinput")||!p.TryGetProperty("value",out var value))continue;
            var options=new List<(string Text,JsonElement Value)>();
            if(p.TryGetProperty("options",out var opts)&&opts.ValueKind==JsonValueKind.Array)foreach(var option in opts.EnumerateArray().Take(100)){if(option.ValueKind==JsonValueKind.Object&&option.TryGetProperty("value",out var val))options.Add((option.TryGetProperty("label",out var label)&&label.ValueKind==JsonValueKind.String?label.GetString()??val.ToString():val.ToString(),val.Clone()));}
            double min=p.TryGetProperty("min",out var lo)&&lo.ValueKind==JsonValueKind.Number&&lo.TryGetDouble(out double l)&&double.IsFinite(l)?l:0;
            double max=p.TryGetProperty("max",out var hi)&&hi.ValueKind==JsonValueKind.Number&&hi.TryGetDouble(out double h)&&double.IsFinite(h)?h:100;
            if(max<min)(min,max)=(max,min);
            string condition=p.TryGetProperty("condition",out var when)&&when.ValueKind==JsonValueKind.String?when.GetString()??"":"";
            result.Add(new(property.Name,caption,kind,value.Clone(),min,max,options,Order(p),group,condition));
        }
        return result;
    }
    internal static Dictionary<string,JsonElement> Validate(IReadOnlyDictionary<string,JsonElement> values,IReadOnlyList<WallpaperProperty> available)
    {
        var result=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
        foreach(var value in values)
        {
            var property=available.FirstOrDefault(x=>x.Key==value.Key)??throw new InvalidDataException(Localization.Text("The wallpaper does not expose this property."));
            bool valid=property.Type switch
            {
                "bool"=>value.Value.ValueKind is JsonValueKind.True or JsonValueKind.False,
                "slider"=>value.Value.ValueKind==JsonValueKind.Number&&value.Value.TryGetDouble(out double number)&&double.IsFinite(number)&&number>=property.Minimum&&number<=property.Maximum,
                "combo"=>property.Options.Any(x=>x.Value.GetRawText()==value.Value.GetRawText()),
                "color"=>value.Value.ValueKind==JsonValueKind.String&&ValidColor(value.Value.GetString()),
                "textinput"=>value.Value.ValueKind==JsonValueKind.String&&(value.Value.GetString()?.Length??0)<=4096,
                _=>false
            };
            if(!valid)throw new InvalidDataException(Localization.Text("Enter a valid wallpaper property value."));result.Add(value.Key,value.Value.Clone());
        }
        return result;
    }
    private static bool ValidColor(string? text)
    {
        string[] pieces=(text??"").Split(' ',StringSplitOptions.RemoveEmptyEntries);
        return pieces.Length==3&&pieces.All(p=>double.TryParse(p,NumberStyles.Float,CultureInfo.InvariantCulture,out double v)&&double.IsFinite(v)&&v>=0&&v<=1);
    }
}
