using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class MonitorSensorTests
{
    internal static void Run(Action<string,bool> check)
    {
        var fresh=new Settings();
        check("Every sensor but the app list is on at first",MonitorSensors.Ids.All(id=>MonitorSensors.Get(fresh,id).On==(id!="processes")));
        check("The old switches decide until a sensor is changed",!MonitorSensors.Get(new Settings{MonitorNetwork=false},"network").On);
        var edited=new Settings{MonitorStorage=false};MonitorSensors.Edit(edited,"storage").Color="#5AA9FF";
        check("The first change keeps the old state",edited.MonitorSensors["storage"] is {On:false,Show:"Percent",Color:"#5AA9FF"});
        var odd=new Settings{MonitorSeconds=7,MonitorSensors=new(){["cpu"]=new(){Show="Nonsense",Color="red",WarnAbove=500,Seconds=4},["moon"]=new(),["memory"]=null!}};odd.Normalize();
        check("Unknown values are cleaned",odd.MonitorSeconds==3&&odd.MonitorSensors.Count==1&&odd.MonitorSensors["cpu"] is {Show:"Percent",Color:"",WarnAbove:99,Seconds:0});
        var again=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(edited))!;
        check("Sensor settings survive saving",again.MonitorSensors["storage"] is {On:false,Color:"#5AA9FF"});
        check("Reset brings the sensors back",PreferenceReset.ResetCandidate(edited,"System").MonitorSensors.Count==0);

        var plan=new SensorSchedule();var own=new Settings();MonitorSensors.Edit(own,"cpu").Seconds=1;MonitorSensors.Edit(own,"memory").Seconds=10;
        check("A closed page reads nothing",plan.Due(own,false,1000).Length==0);
        check("An open page reads every sensor that is on",plan.Due(own,true,2000).Length==5);
        check("Each sensor keeps its own pace",plan.Due(own,true,3000).SequenceEqual(["cpu"])&&plan.Due(own,true,5000).SequenceEqual(["cpu","network","storage","battery"]));
        MonitorSensors.Edit(own,"cpu").WarnAbove=90;
        check("A limit keeps its sensor awake",plan.Due(own,false,9000).SequenceEqual(["cpu"]));
        var limit=MonitorSensors.Get(own,"cpu");
        check("A short peak is no warning",!plan.Warn("cpu",limit,95,0)&&!plan.Warn("cpu",limit,40,5000)&&!plan.Warn("cpu",limit,95,9000)&&!plan.Warn("cpu",limit,95,14000));
        check("Ten seconds above the limit are",plan.Warn("cpu",limit,95,19000));
        var battery=new MonitorSensor{WarnAbove=20};
        check("The battery warns below its limit",MonitorSensors.Exceeds("battery",battery,15)&&!MonitorSensors.Exceeds("battery",battery,60)&&!MonitorSensors.Exceeds("cpu",new(),100)&&!MonitorSensors.Exceeds("cpu",limit,null));

        SensorSample At(long seconds,long idle,long total,long received,double? clock=null)=>new(seconds*System.Diagnostics.Stopwatch.Frequency,idle,total,clock,4UL<<30,16UL<<30,received,0,[new("C:\\",50L<<30,200L<<30),new("D:\\",10L<<30,100L<<30)],new("chrome",1,2L<<30));
        var one=At(1,100,1000,0);var two=At(3,160,1200,4L<<20,3800);
        check("The first processor reading waits for the second",SensorFeed.Create("cpu",one,null).Missing&&SensorFeed.Create("cpu",two,one).Value==70);
        check("The clock replaces the percent on the tile",SensorFeed.Create("cpu",two,one).Text.Contains("3")&&!SensorFeed.Create("cpu",two,one).Text.Contains('%')&&SensorFeed.Create("cpu",At(3,160,1200,0),one).Text.Contains("70"));
        check("Memory, disk, network and app readings",SensorFeed.Create("memory",two,null).Value==75&&SensorFeed.Create("storage",two,null) is {Value:90} disk&&disk.Detail.StartsWith("D:")&&SensorFeed.Create("network",two,one).Value==2&&SensorFeed.Create("processes",two,null).Value==2);
    }
}
