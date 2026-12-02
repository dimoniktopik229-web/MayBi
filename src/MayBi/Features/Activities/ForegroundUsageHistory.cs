using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

public sealed class ForegroundUsageBucket
{
    public DateOnly Day {get;set;}
    public string App {get;set;}="";
    public bool Game {get;set;}
    public double Seconds {get;set;}
}
internal sealed class ForegroundUsageHistory
{
    private readonly string file;
    private readonly List<ForegroundUsageBucket> buckets=new();
    private bool loaded,enabled,blocked,dirty;
    private int retention=7;
    private DateTimeOffset lastSave;
    internal IReadOnlyList<ForegroundUsageBucket> Buckets=>buckets;
    internal string Error {get;private set;}="";
    internal ForegroundUsageHistory(Store store)=>file=Path.Combine(store.DirectoryPath,"foreground-usage.local.json");
    internal void Configure(bool value,int days,DateTimeOffset now)
    {
        enabled=value;retention=Math.Clamp(days,1,30);
        if(!loaded)
        {
            loaded=true;
            try{if(File.Exists(file))buckets.AddRange(LocalHistoryStorage.Read<ForegroundUsageBucket[]>(file,2*1024*1024)??[]);}
            catch{blocked=true;Error="Could not read app usage history. Clear it to reset this file.";}
        }
        Prune(now);if(File.Exists(file)||enabled){dirty=true;Save(now,true);}
    }
    private void Prune(DateTimeOffset now)
    {
        DateOnly today=DateOnly.FromDateTime(now.Date),oldest=today.AddDays(1-retention);
        var valid=buckets.Where(b=>b!=null&&b.Day>=oldest&&b.Day<=today&&SafeLabel(b.App)&&double.IsFinite(b.Seconds)&&b.Seconds>0)
            .GroupBy(b=>(b.Day,b.App,b.Game)).OrderByDescending(g=>g.Key.Day).Take(3000)
            .Select(g=>new ForegroundUsageBucket{Day=g.Key.Day,App=g.Key.App,Game=g.Key.Game,Seconds=Math.Min(86400,g.Sum(b=>b.Seconds))}).ToArray();
        buckets.Clear();buckets.AddRange(valid);
    }
    internal static bool SafeLabel(string? name)=>!string.IsNullOrWhiteSpace(name)&&name.Length<=80&&!name.Any(c=>char.IsControl(c)||c is '/' or '\\' or ':');
    internal void Add(string app,bool game,double seconds,DateTimeOffset now)
    {
        if(!enabled||!SafeLabel(app)||!double.IsFinite(seconds)||seconds<=0||seconds>5)return;
        var day=DateOnly.FromDateTime(now.Date);var bucket=buckets.FirstOrDefault(b=>b.Day==day&&b.App==app&&b.Game==game);
        if(bucket==null){if(buckets.Count(b=>b.Day==day)>=100)return;bucket=new(){Day=day,App=app,Game=game};buckets.Add(bucket);}
        bucket.Seconds=Math.Min(86400,bucket.Seconds+seconds);dirty=true;Save(now,false);
    }
    internal (string App,bool Game,double Seconds)[] Totals(int days,DateTimeOffset now)
    {
        Prune(now);DateOnly first=DateOnly.FromDateTime(now.Date).AddDays(1-Math.Clamp(days,1,7));
        return buckets.Where(b=>b.Day>=first).GroupBy(b=>(b.App,b.Game)).Select(g=>(g.Key.App,g.Key.Game,g.Sum(b=>b.Seconds))).OrderByDescending(g=>g.Item3).ToArray();
    }
    internal void Clear(){buckets.Clear();blocked=false;dirty=true;Save(DateTimeOffset.Now,true);}
    internal void Flush()=>Save(DateTimeOffset.Now,true);
    private void Save(DateTimeOffset now,bool force)
    {
        if(blocked||!dirty||!force&&now-lastSave<TimeSpan.FromMinutes(1))return;
        string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            Prune(now);if(File.Exists(file)&&(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new IOException();
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(output,buckets);output.Flush(true);}File.Move(temp,file,true);dirty=false;lastSave=now;Error="";
        }
        catch{Error="Could not save app usage history.";try{File.Delete(temp);}catch{}}
    }
}
