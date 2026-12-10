using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace MayBi;

internal enum ProgressSource { Steam, Browser, Copy, MayBi }

// One running transfer shown on the island. Fraction is null when the total is unknown.
internal sealed record ProgressOperation(string Id,ProgressSource Source,string Name,double? Fraction,long Done,long? Total,double BytesPerSecond,double? SecondsRemaining,
    string Verb="",string? EtaText=null,string? Path=null,bool Paused=false,bool NotifyWhenDone=true)
{
    internal string Icon=>ProgressText.Icon(Source,Verb);
}

// Bytes per second from growing counters. Short samples are smoothed; a stalled counter decays to zero.
internal sealed class SpeedMeter(double stallSeconds=12)
{
    private long lastBytes=-1;
    private DateTimeOffset lastAt,lastGrowth;
    private double speed;
    internal double Current(DateTimeOffset now)=>lastBytes<0?0:(now-lastGrowth).TotalSeconds>stallSeconds?0:speed;
    internal void Push(long bytes,DateTimeOffset now)
    {
        if(lastBytes<0||bytes<lastBytes){lastBytes=bytes;lastAt=lastGrowth=now;speed=0;return;}
        double seconds=(now-lastAt).TotalSeconds;if(seconds<.25)return;
        // An unchanged counter keeps its last sample time, so a slowly rewritten
        // file (Steam updates its manifest every few seconds) is not overestimated.
        if(bytes==lastBytes)return;
        double sample=(bytes-lastBytes)/seconds;
        speed=speed<=0?sample:speed*.6+sample*.4;lastGrowth=now;
        lastBytes=bytes;lastAt=now;
    }
}

internal static class ProgressText
{
    internal static string Icon(ProgressSource source,string verb)=>source switch{ProgressSource.Steam=>"gamepad",ProgressSource.Copy=>verb=="Moving"?"folder":"copy",_=>"downloads"};
    internal static string SourceName(ProgressSource source,string verb)=>Localization.Text(source switch
    {
        ProgressSource.Steam=>"Steam",ProgressSource.Browser=>"Browser",ProgressSource.MayBi=>"MayBi download",
        _=>verb switch{"Moving"=>"Moving files","Deleting"=>"Deleting files",_=>"Copying files"}
    });
    internal static double? Eta(long? total,long done,double speed)=>total is long t&&t>done&&speed>1?(t-done)/speed:null;
    internal static string Bytes(double bytes)
    {
        if(!double.IsFinite(bytes)||bytes<0)bytes=0;
        string[] units={"B","KB","MB","GB","TB"};int unit=0;
        while(bytes>=1024&&unit<units.Length-1){bytes/=1024;unit++;}
        string number=bytes.ToString(unit==0||bytes>=100?"0":"0.#",Localization.DisplayCulture);
        return number+" "+Localization.Text(units[unit]);
    }
    internal static string Speed(double bytesPerSecond)=>Bytes(bytesPerSecond)+Localization.Text("/s");
    internal static string Duration(double seconds)
    {
        if(seconds<60)return Localization.Format("{0} s left",Math.Max(1,(int)Math.Ceiling(seconds)));
        if(seconds<3600)return Localization.Format("{0} min left",(int)Math.Ceiling(seconds/60));
        return Localization.Format("{0} h {1} min left",(int)(seconds/3600),(int)(seconds%3600/60));
    }
    internal static string Percent(double? fraction)=>fraction is double value?Localization.Format("{0:0}%",Math.Floor(value*100)):"";
    // The closed island is narrow: a long name must not push the percentage out of view.
    private static string Short(string name)=>name.Length>22?name[..21].TrimEnd()+"…":name;
    internal static string Closed(IReadOnlyList<ProgressOperation> operations)
    {
        if(operations.Count==0)return "";
        if(operations.Count==1)return operations[0].Fraction.HasValue
            ?Localization.Format("{0} · {1}",Short(operations[0].Name),Percent(operations[0].Fraction)):Short(operations[0].Name);
        int count=operations.Count;
        int form=Localization.Language!="ru"?2:count%100 is >=11 and <=14?2:(count%10) switch{1=>0,2 or 3 or 4=>1,_=>2};
        string[] captions=operations.All(o=>o.Source!=ProgressSource.Copy)?["{0} download","{0} downloads (few)","{0} downloads"]
            :operations.All(o=>o.Source==ProgressSource.Copy&&o.Verb=="Copying")?["{0} copy","{0} copies (few)","{0} copies"]
            :["{0} transfer","{0} transfers (few)","{0} transfers"];
        return Localization.Format(captions[form],count);
    }
    // "41.2 of 65 GB · 18 MB/s · 22 min left"
    internal static string Detail(ProgressOperation operation)
    {
        var parts=new List<string>();
        if(operation.Total is long total&&total>0)parts.Add(Localization.Format("{0} of {1}",BytesIn(operation.Done,total),Bytes(total)));
        else if(operation.Done>0)parts.Add(Bytes(operation.Done));
        if(operation.Paused)parts.Add(Localization.Text("Paused"));
        if(!operation.Paused&&operation.BytesPerSecond>1)parts.Add(Speed(operation.BytesPerSecond));
        if(!operation.Paused)
        {
            if(operation.SecondsRemaining is double seconds&&seconds>0)parts.Add(Duration(seconds));
            else if(!string.IsNullOrWhiteSpace(operation.EtaText))parts.Add(operation.EtaText!);
        }
        return string.Join(" · ",parts);
    }
    // Uses the unit of the total, so "41.2 of 65 GB" never mixes units.
    private static string BytesIn(long value,long total)
    {
        double scale=1;int unit=0;double t=total;while(t>=1024&&unit<4){t/=1024;scale*=1024;unit++;}
        double v=value/scale;return v.ToString(unit==0||v>=100?"0":"0.#",Localization.DisplayCulture);
    }
    internal static (double? Fraction,double Speed) Combined(IReadOnlyList<ProgressOperation> operations)
    {
        double speed=operations.Sum(o=>o.Paused?0:o.BytesPerSecond);
        if(operations.Count==1)return(operations[0].Fraction,speed);
        if(operations.All(o=>o.Total is >0)){long total=operations.Sum(o=>o.Total!.Value);return(total>0?Math.Clamp(operations.Sum(o=>(double)o.Done)/total,0,1):null,speed);}
        if(operations.All(o=>o.Fraction.HasValue))return(operations.Average(o=>o.Fraction!.Value),speed);
        return(null,speed);
    }

    private static readonly Regex percent=new(@"(\d{1,3})\s*%",RegexOptions.CultureInvariant);
    private static readonly Regex size=new(@"(\d[\d\s  .,]*)\s*([KMGTКМГТ]?)\s*(?:i?B|Б|байт)",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
    internal static double? ParsePercent(string? text)
    {
        if(string.IsNullOrEmpty(text))return null;var match=percent.Match(text);
        return match.Success&&int.TryParse(match.Groups[1].Value,out int value)&&value<=100?value/100d:null;
    }
    // Explorer writes sizes with the user's culture: "8,67 ГБ", "1.2 MB", "3 450 KB".
    internal static double? ParseBytes(string? text)
    {
        if(string.IsNullOrEmpty(text))return null;var match=size.Match(text);if(!match.Success)return null;
        string number=Regex.Replace(match.Groups[1].Value,@"[\s  ]","").TrimEnd('.',',');
        int separator=Math.Max(number.LastIndexOf(','),number.LastIndexOf('.'));
        if(separator>=0){string whole=number[..separator].Replace(",","").Replace(".","");number=whole+"."+number[(separator+1)..];}
        if(!double.TryParse(number,NumberStyles.Float,CultureInfo.InvariantCulture,out double value))return null;
        int power=char.ToUpperInvariant(match.Groups[2].Value.FirstOrDefault()) switch{'K' or 'К'=>1,'M' or 'М'=>2,'G' or 'Г'=>3,'T' or 'Т'=>4,_=>0};
        return value*Math.Pow(1024,power);
    }
    // Only the part after "speed:" / "скорость:" is a rate; the chart caption also carries a percentage.
    internal static double? ParseRate(string? text)
    {
        if(string.IsNullOrEmpty(text))return null;
        var match=Regex.Match(text,@"(\d[\d\s  .,]*\s*[KMGTКМГТ]?\s*(?:i?B|Б))\s*/\s*(?:s|с)",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
        return match.Success?ParseBytes(match.Groups[1].Value):null;
    }
}

// Collects the running transfers of every enabled source and publishes one ordered list on the UI thread.
internal sealed class ProgressActivities : IDisposable
{
    private readonly Dispatcher dispatcher;
    private readonly object gate=new();
    private readonly Dictionary<ProgressSource,ProgressOperation[]> bySource=new();
    private readonly Dictionary<(ProgressSource Source,string Id),DateTimeOffset> missing=new();
    private readonly SemaphoreSlim wake=new(0);
    private SteamDownloads? steam;
    private BrowserDownloads? browser;
    private ExplorerFileOperations? copy;
    private CancellationTokenSource? stop;
    private Task? worker;
    private bool paused;
    internal bool Eco {get;set;}
    private string configuration="";
    internal IReadOnlyList<ProgressOperation> Operations {get;private set;}=Array.Empty<ProgressOperation>();
    internal bool Any=>Operations.Count>0;
    internal event Action? Changed;
    internal event Action<ProgressOperation>? Completed;
    internal ProgressActivities(Dispatcher dispatcher)=>this.dispatcher=dispatcher;

    internal static ProgressOperation[] Merge(IReadOnlyDictionary<ProgressSource,ProgressOperation[]> sources)
        =>sources.OrderBy(p=>p.Key).SelectMany(p=>p.Value.OrderBy(o=>o.Name,StringComparer.CurrentCultureIgnoreCase).ThenBy(o=>o.Id,StringComparer.Ordinal)).ToArray();
    // An operation that leaves the list near its end finished; one that leaves early was cancelled.
    internal const double FinishFraction=.97;
    internal static bool Finished(ProgressOperation last)=>last.NotifyWhenDone&&last.Fraction is >=FinishFraction;

    internal void Configure(bool steamOn,bool browserOn,bool copyOn,string downloads,bool pausedNow)
    {
        string key=$"{steamOn}|{browserOn}|{copyOn}|{downloads}";
        lock(gate)paused=pausedNow;
        if(key==configuration){Wake();return;}
        configuration=key;StopWorker();
        if(steamOn)steam=new SteamDownloads(Wake);
        if(browserOn&&downloads.Length>0)browser=new BrowserDownloads(downloads,Wake);
        if(copyOn)copy=new ExplorerFileOperations();
        foreach(ProgressSource source in new[]{ProgressSource.Steam,ProgressSource.Browser,ProgressSource.Copy})
            if(source switch{ProgressSource.Steam=>steam==null,ProgressSource.Browser=>browser==null,_=>copy==null})Publish(source,Array.Empty<ProgressOperation>(),false);
        if(steam==null&&browser==null&&copy==null)return;
        stop=new();var token=stop.Token;worker=Task.Run(()=>Work(token));
    }
    internal void SetPaused(bool value){lock(gate)paused=value;if(!value)Wake();}
    private void Wake(){if(wake.CurrentCount==0)try{wake.Release();}catch(SemaphoreFullException){}}
    private async Task Work(CancellationToken token)
    {
        try
        {
            while(!token.IsCancellationRequested)
            {
                bool active=steam?.Active==true||browser?.Active==true||copy?.Active==true,quiet,grace;
                lock(gate){quiet=paused;grace=missing.Count>0;}
                // Idle: Steam and browser files wake us through their folder watchers.
                // Only Explorer's copy window needs a slow check (one FindWindow call).
                int delay=quiet?Timeout.Infinite:grace?1500:active?(Eco?4000:2000):copy!=null?(Eco?5000:2500):Timeout.Infinite;
                await wake.WaitAsync(delay,token).ConfigureAwait(false);
                lock(gate)quiet=paused;if(quiet)continue;
                var now=DateTimeOffset.UtcNow;
                if(steam is {} steamSource)
                {
                    HashSet<string>? finished=null;
                    var operations=Safe(()=>steamSource.Poll(now,out finished));
                    if(operations!=null)Publish(ProgressSource.Steam,operations,true,now,finished);
                }
                if(browser is {} browserSource&&Safe(()=>browserSource.Poll(now)) is {} downloads)Publish(ProgressSource.Browser,downloads,true,now);
                if(copy is {} copySource&&Safe(()=>copySource.Poll(now)) is {} copies)Publish(ProgressSource.Copy,copies,true,now);
            }
        }
        catch(OperationCanceledException){}
    }
    private static ProgressOperation[]? Safe(Func<ProgressOperation[]> poll){try{return poll();}catch{return null;}}
    internal void UpdateMayBi(UrlDownloadSnapshot snapshot)
    {
        var operations=snapshot.State is "connecting" or "downloading"
            ?new[]{new ProgressOperation("maybi-url",ProgressSource.MayBi,snapshot.Name.Length>0?snapshot.Name:Localization.Text("MayBi download"),snapshot.Progress,snapshot.Received,snapshot.Total,snapshot.BytesPerSecond,snapshot.SecondsRemaining,NotifyWhenDone:false)}
            :Array.Empty<ProgressOperation>();
        Publish(ProgressSource.MayBi,operations,false);
    }
    // Test hook and the single entry point for every source.
    internal void Publish(ProgressSource source,ProgressOperation[] operations,bool announce,DateTimeOffset? sampledAt=null,IReadOnlySet<string>? confirmed=null)
    {
        ProgressOperation[] merged;List<ProgressOperation> done=new();
        lock(gate)
        {
            var old=bySource.GetValueOrDefault(source)??Array.Empty<ProgressOperation>();
            var current=operations.ToList();var ids=operations.Select(o=>o.Id).ToHashSet(StringComparer.Ordinal);
            var now=sampledAt??DateTimeOffset.UtcNow;
            foreach(var last in old)
            {
                var key=(source,last.Id);
                if(announce&&!ids.Contains(last.Id))
                {
                    var gone=confirmed?.Contains(last.Id)==true?last with{Fraction=1}:last;
                    if(Finished(gone))done.Add(gone);
                    if(gone.Fraction is not >=FinishFraction)
                    {
                        if(!missing.TryGetValue(key,out var since))missing[key]=since=now;
                        if(now-since<TimeSpan.FromSeconds(4)){current.Add(last);continue;}
                    }
                }
                missing.Remove(key);
            }
            operations=current.OrderBy(o=>o.Name,StringComparer.CurrentCultureIgnoreCase).ThenBy(o=>o.Id,StringComparer.Ordinal).ToArray();
            if(old.SequenceEqual(operations))return;
            bySource[source]=operations;merged=Merge(bySource);
        }
        void Apply()
        {
            Operations=merged;
            try{Changed?.Invoke();}catch{/* Display failures never stop monitoring. */}
            foreach(var operation in done)try{Completed?.Invoke(operation);}catch{}
        }
        if(dispatcher.CheckAccess())Apply();else dispatcher.BeginInvoke(Apply);
    }
    private void StopWorker()
    {
        stop?.Cancel();Wake();
        try{worker?.Wait(3000);}catch(AggregateException){}
        stop?.Dispose();stop=null;worker=null;
        steam?.Dispose();browser?.Dispose();steam=null;browser=null;copy=null;
    }
    public void Dispose(){StopWorker();configuration="";}
}
