using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// One ready set of recording options: what to record, how sharp and with which sound.
public sealed class CapturePreset
{
    public string Id {get;set;}="";
    public string Name {get;set;}="";
    public string Source {get;set;}="Display"; // Display, Window or Area
    public int Height {get;set;}               // 0 keeps the size of the source; 1440, 1080 or 720
    public int Fps {get;set;}=30;
    public string Format {get;set;}="Mp4";     // Mp4 or Gif
    public int Quality {get;set;}=85;
    public bool Pointer {get;set;}=true;
    public bool SystemAudio {get;set;}
    public bool Microphone {get;set;}
}

// A preset is only a shortcut: choosing one copies its values into the ordinary recording settings.
internal static class CapturePresets
{
    internal const int OwnLimit=12;
    internal static readonly int[] Heights=[0,1440,1080,720],Rates=[24,30,60];
    internal static readonly string[] Sources=["Display","Window","Area"];
    internal static CapturePreset[] BuiltIn()=>
    [
        new(){Id="Game",Name=Localization.Text("Game"),Source="Display",Height=1080,Fps=60,Quality=85,SystemAudio=true},
        new(){Id="Call",Name=Localization.Text("Call"),Source="Area",Height=1080,Fps=30,Quality=60,SystemAudio=true,Microphone=true},
        new(){Id="Light",Name=Localization.Text("Light file"),Source="Display",Height=720,Fps=30,Quality=60},
        new(){Id="Gif",Name="GIF",Source="Area",Height=720,Fps=15,Format="Gif"}
    ];
    internal static bool IsBuiltIn(string id)=>id is "Game" or "Call" or "Light" or "Gif";
    // The ready sets, with the user's own changes to them, and then the sets the user made.
    internal static CapturePreset[] All(Settings s)
    {
        var saved=s.CapturePresets;
        return BuiltIn().Select(ready=>saved.FirstOrDefault(p=>p.Id==ready.Id)??ready).Concat(saved.Where(p=>!IsBuiltIn(p.Id))).ToArray();
    }
    internal static CapturePreset? Selected(Settings s)=>All(s).FirstOrDefault(p=>p.Id==s.CapturePreset);

    internal static bool Select(Settings s,string id)
    {
        if(All(s).FirstOrDefault(p=>p.Id==id) is not {} preset)return false;
        s.CapturePreset=id;s.CaptureSourceKind=preset.Source;SetHeight(s,preset.Height);s.CaptureFormat=preset.Format;if(preset.Format=="Gif")s.CaptureGifFps=preset.Fps;else s.CaptureRecordingFps=preset.Fps;s.CaptureQuality=preset.Quality;
        s.CaptureRecordingPointer=preset.Pointer;s.CaptureRecordingSystemAudio=preset.SystemAudio;s.CaptureRecordingMicrophone=preset.Microphone;
        return true;
    }
    // Call after any of the copied settings changed: the chosen set remembers the new values.
    internal static void Keep(Settings s,string? name=null)
    {
        if(Selected(s) is not {} current)return;
        var next=Read(s,current.Id,name==null?current.Name:Clean(name) is {Length:>0} typed?typed:current.Name);
        int index=s.CapturePresets.FindIndex(p=>p.Id==next.Id);
        if(index<0)s.CapturePresets.Add(next);else s.CapturePresets[index]=next;
    }
    // Makes a new set from the current recording settings and selects it. Null when the list is full.
    internal static CapturePreset? Add(Settings s,string? name=null)
    {
        if(s.CapturePresets.Count(p=>!IsBuiltIn(p.Id))>=OwnLimit)return null;
        var preset=Read(s,Guid.NewGuid().ToString("N"),Clean(name) is {Length:>0} typed?typed:Localization.Text("My set"));
        s.CapturePresets.Add(preset);s.CapturePreset=preset.Id;return preset;
    }
    // Deletes the user's own set; a ready one returns to its original values.
    internal static void Remove(Settings s,string id)
    {
        s.CapturePresets.RemoveAll(p=>p.Id==id);
        if(s.CapturePreset!=id)return;
        if(IsBuiltIn(id))Select(s,id);else s.CapturePreset="";
    }

    internal static int Height(Settings s)=>s.CaptureRecording720p?720:s.CaptureMaximumHeight;
    internal static void SetHeight(Settings s,int height){s.CaptureRecording720p=height==720;s.CaptureMaximumHeight=height==720?0:height;}
    internal static int Rate(int fps)=>Rates.Contains(fps)?fps:30;
    internal static int GifRate(int fps)=>MayBiTools.GifRates.Contains(fps)?fps:15;

    private static CapturePreset Read(Settings s,string id,string name)=>new()
    {
        Id=id,Name=name,Source=s.CaptureSourceKind,Height=Height(s),Format=s.CaptureFormat,Fps=s.CaptureFormat=="Gif"?s.CaptureGifFps:s.CaptureRecordingFps,Quality=s.CaptureQuality,
        Pointer=s.CaptureRecordingPointer,SystemAudio=s.CaptureRecordingSystemAudio,Microphone=s.CaptureRecordingMicrophone
    };
    private static string Clean(string? name){name=(name??"").Trim();return name.Length>40?name[..40].Trim():name;}
    internal static List<CapturePreset> Normalize(List<CapturePreset>? presets)
    {
        var result=new List<CapturePreset>();int own=0;
        foreach(var p in presets??[])
        {
            if(p==null||string.IsNullOrWhiteSpace(p.Id)||p.Id.Length>64||result.Any(r=>r.Id==p.Id)||!IsBuiltIn(p.Id)&&++own>OwnLimit)continue;
            p.Name=Clean(p.Name);if(p.Name.Length==0)p.Name=Localization.Text("My set");
            if(!Sources.Contains(p.Source))p.Source="Display";
            if(p.Height is not (0 or 720 or 1080 or 1440 or 2160))p.Height=0;
            if(p.Format!="Gif")p.Format="Mp4";p.Fps=p.Format=="Gif"?GifRate(p.Fps):Rate(p.Fps);p.Quality=Math.Clamp(p.Quality,30,100);result.Add(p);
        }
        return result;
    }
}
