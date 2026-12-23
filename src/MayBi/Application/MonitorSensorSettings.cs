using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// One reading on the Status page of the island.
public sealed class MonitorSensor
{
    public bool On {get;set;}=true;
    // One of MonitorSensors.Shows(id); the first one is the default.
    public string Show {get;set;}="";
    // #RRGGBB; empty is the color of the same tile on the desktop.
    public string Color {get;set;}="";
    // 0 = no warning. The unit is MonitorSensors.WarnUnit(id). The battery warns below the value.
    public double WarnAbove {get;set;}
    // 0 = Settings.MonitorSeconds.
    public int Seconds {get;set;}
}

public sealed partial class Settings
{
    public Dictionary<string,MonitorSensor> MonitorSensors {get;set;}=new(StringComparer.Ordinal);
    public int MonitorSeconds {get;set;}=3;
    private void NormalizeMonitorSensors()
    {
        if(!MayBi.MonitorSensors.Seconds.Contains(MonitorSeconds))MonitorSeconds=3;
        MonitorSensors=(MonitorSensors??new()).Where(pair=>pair.Value!=null&&MayBi.MonitorSensors.Ids.Contains(pair.Key)).ToDictionary(pair=>pair.Key,pair=>pair.Value,StringComparer.Ordinal);
        foreach(var (id,sensor) in MonitorSensors)
        {
            var shows=MayBi.MonitorSensors.Shows(id);if(!shows.Contains(sensor.Show))sensor.Show=shows[0];
            if(!ValidColor(sensor.Color))sensor.Color="";
            sensor.WarnAbove=double.IsFinite(sensor.WarnAbove)?Math.Clamp(sensor.WarnAbove,0,MayBi.MonitorSensors.WarnUnit(id)=="%"?99:10000):0;
            if(sensor.Seconds!=0&&!MayBi.MonitorSensors.Seconds.Contains(sensor.Seconds))sensor.Seconds=0;
        }
    }
}

internal static class MonitorSensors
{
    internal static readonly string[] Ids=["cpu","memory","network","storage","processes","battery"];
    internal static readonly int[] Seconds=[1,3,10];
    // The six colors of the settings page; the first is the default.
    internal static readonly string[] Colors=["","#5AA9FF","#B98CFF","#55DE7E","#FFC75F","#FF7BA5"];
    internal static string Title(string id)=>id switch{"cpu"=>"CPU","memory"=>"Memory","network"=>"Network speed","storage"=>"Disk space","processes"=>"Memory by app","battery"=>"Battery",_=>id};
    internal static string[] Shows(string id)=>id switch
    {
        "cpu"=>["Percent","Clock","Graph"],"memory"=>["Percent","Amount","Graph"],"network"=>["Speed","Graph"],
        "storage"=>["Percent","Amount"],"processes"=>["Amount"],_=>["Percent"]
    };
    internal static string WarnUnit(string id)=>id switch{"network"=>"MB/s","processes"=>"GB",_=>"%"};
    internal static bool WarnsBelow(string id)=>id=="battery";
    // A sensor the person never changed follows the older switches of the System page.
    internal static MonitorSensor Get(Settings settings,string id)=>settings.MonitorSensors.TryGetValue(id,out var known)?known:
        new(){On=id switch{"network"=>settings.MonitorNetwork,"storage"=>settings.MonitorStorage,"processes"=>false,_=>true},Show=Shows(id)[0]};
    // For changes: the entry is created from the current state first.
    internal static MonitorSensor Edit(Settings settings,string id)
    {
        if(!settings.MonitorSensors.TryGetValue(id,out var known))settings.MonitorSensors[id]=known=Get(settings,id);
        return known;
    }
    internal static int Interval(Settings settings,MonitorSensor sensor)=>sensor.Seconds>0?sensor.Seconds:settings.MonitorSeconds;
    internal static bool Exceeds(string id,MonitorSensor sensor,double? value)=>sensor.WarnAbove>0&&value is double now&&(WarnsBelow(id)?now<sensor.WarnAbove:now>sensor.WarnAbove);
}
