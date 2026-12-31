using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace MayBi;

internal enum ProgressSource { Steam, Browser, Copy, MayBi, Update }
internal enum ProgressOperationState { Running, Paused, Cancelled, Failed, Completed }

// One running transfer shown on the island. Fraction is null when the total is unknown.
internal sealed record ProgressOperation(string Id,ProgressSource Source,string Name,double? Fraction,long Done,long? Total,double BytesPerSecond,double? SecondsRemaining,
    string Verb="",string? EtaText=null,string? Path=null,bool Paused=false,bool NotifyWhenDone=true,ProgressOperationState State=ProgressOperationState.Running)
{
    private ProgressOperationState state=Paused&&State==ProgressOperationState.Running?ProgressOperationState.Paused:State;
    public ProgressOperationState State {get=>state;init=>state=value;}
    public bool Paused
    {
        get=>state==ProgressOperationState.Paused;
        init{if(value)state=ProgressOperationState.Paused;else if(Paused)state=ProgressOperationState.Running;}
    }
    internal bool Terminal=>State is ProgressOperationState.Cancelled or ProgressOperationState.Failed or ProgressOperationState.Completed;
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
        ProgressSource.Steam=>"Steam",ProgressSource.Browser=>"Browser",ProgressSource.MayBi=>"MayBi download",ProgressSource.Update=>"MayBi update",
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
            ?Localization.Format("{0} · {1}",Percent(operations[0].Fraction),Short(operations[0].Name)):Short(operations[0].Name);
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
        if(operation.State==ProgressOperationState.Running&&operation.BytesPerSecond>1)parts.Add(Speed(operation.BytesPerSecond));
        if(operation.State==ProgressOperationState.Running)
        {
            if(operation.SecondsRemaining is double seconds&&seconds>0)parts.Add(Duration(seconds));
            else if(!string.IsNullOrWhiteSpace(operation.EtaText))parts.Add(operation.EtaText!);
        }
        return string.Join(" · ",parts);
    }
    // The short line of a hover row: "248 of 400 MB · 20 seconds".
    internal static string RowDetail(ProgressOperation operation)
    {
        var parts=new List<string>();
        if(operation.Total is long total&&total>0)parts.Add(Localization.Format("{0} of {1}",BytesIn(operation.Done,total),Bytes(total)));
        else if(operation.Done>0)parts.Add(Bytes(operation.Done));
        if(operation.SecondsRemaining is double seconds&&seconds>0)parts.Add(TimeWords(seconds));
        else if(!string.IsNullOrWhiteSpace(operation.EtaText))parts.Add(operation.EtaText!);
        return string.Join(" · ",parts);
    }
    internal static string TimeWords(double seconds)
    {
        if(seconds>=3600)return Localization.Format("{0} h {1} min",(int)(seconds/3600),(int)(seconds%3600/60));
        bool minutes=seconds>=60;int count=Math.Max(1,(int)Math.Ceiling(minutes?seconds/60:seconds));
        int form=Localization.Language!="ru"?(count==1?0:3):count%100 is >=11 and <=14?2:(count%10) switch{1=>0,2 or 3 or 4=>1,_=>2};
        string[] words=minutes?["{0} minute","{0} minutes (few)","{0} minutes (many)","{0} minutes"]:["{0} second","{0} seconds (few)","{0} seconds (many)","{0} seconds"];
        return Localization.Format(words[form],count);
    }
    // Uses the unit of the total, so "41.2 of 65 GB" never mixes units.
    internal static string BytesIn(long value,long total)
    {
        double scale=1;int unit=0;double t=total;while(t>=1024&&unit<4){t/=1024;scale*=1024;unit++;}
        double v=value/scale;return v.ToString(unit==0||v>=100?"0":"0.#",Localization.DisplayCulture);
    }
    internal static (double? Fraction,double Speed) Combined(IReadOnlyList<ProgressOperation> operations)
    {
        double speed=operations.Sum(o=>o.State==ProgressOperationState.Running?o.BytesPerSecond:0);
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
    private readonly Dictionary<(ProgressSource Source,string Id),DateTimeOffset> expires=new();
    private sealed class Signal
    {
        private readonly SemaphoreSlim wake=new(0,1);
        internal void Set(){if(wake.CurrentCount==0)try{wake.Release();}catch(SemaphoreFullException){}}
        internal Task<bool> Wait(int delay,CancellationToken token)=>wake.WaitAsync(delay,token);
    }
    private (Signal Steam,Signal Browser,Signal Copy,Signal Expiry) signals=new(new(),new(),new(),new());
    private SteamDownloads? steam;
    private BrowserDownloads? browser;
    private ExplorerFileOperations? copy;
    private CancellationTokenSource? stop;
    private volatile bool paused,eco;
    internal bool Eco {get=>eco;set=>eco=value;}
    private string configuration="";
    internal IReadOnlyList<ProgressOperation> Operations {get;private set;}=Array.Empty<ProgressOperation>();
    internal bool Any=>Operations.Count>0;
    internal event Action? Changed;
    internal event Action<ProgressOperation>? Completed;
    // A browser finished this file. Raised on the reader's thread.
    internal event Action<string>? FileArrived;
    internal ProgressActivities(Dispatcher dispatcher)=>this.dispatcher=dispatcher;

    internal static ProgressOperation[] Merge(IReadOnlyDictionary<ProgressSource,ProgressOperation[]> sources)
        =>sources.OrderBy(p=>p.Key).SelectMany(p=>p.Value.OrderBy(o=>o.Name,StringComparer.CurrentCultureIgnoreCase).ThenBy(o=>o.Id,StringComparer.Ordinal)).ToArray();
    internal const double FinishFraction=.97;
    internal static bool Finished(ProgressOperation last)=>last.NotifyWhenDone&&
        last.State is not (ProgressOperationState.Cancelled or ProgressOperationState.Failed)&&last.Fraction is >=FinishFraction;

    internal void Configure(bool steamOn,bool browserOn,bool copyOn,string downloads,bool pausedNow)
    {
        if(!dispatcher.CheckAccess()){dispatcher.Invoke(()=>Configure(steamOn,browserOn,copyOn,downloads,pausedNow));return;}
        string key=$"{steamOn}|{browserOn}|{copyOn}|{downloads}";
        paused=pausedNow;
        if(key==configuration){WakeSources();return;}
        configuration=key;StopWorker();
        signals=new(new(),new(),new(),new());
        if(!steamOn)Publish(ProgressSource.Steam,Array.Empty<ProgressOperation>(),false);
        if(!browserOn||downloads.Length==0)Publish(ProgressSource.Browser,Array.Empty<ProgressOperation>(),false);
        if(!copyOn)Publish(ProgressSource.Copy,Array.Empty<ProgressOperation>(),false);
        if(!steamOn&&(!browserOn||downloads.Length==0)&&!copyOn)return;
        stop=new();var token=stop.Token;var current=signals;
        if(steamOn)
        {
            var reader=steam=new SteamDownloads(current.Steam.Set);
            Start(ProgressSource.Steam,current.Steam,now=>{var operations=reader.Poll(now,out var finished);return(operations,finished);},
                ()=>reader.Active?1000:SteamDownloads.IdleLook,token);
        }
        if(browserOn&&downloads.Length>0)
        {
            var reader=browser=new BrowserDownloads(downloads,current.Browser.Set,arrived:path=>{if(!token.IsCancellationRequested)FileArrived?.Invoke(path);});
            Start(ProgressSource.Browser,current.Browser,now=>(reader.Poll(now,items=>Publish(ProgressSource.Browser,items,true,token:token)),null),
                ()=>reader.Active?(Eco?1500:500):Timeout.Infinite,token);
        }
        if(copyOn)
        {
            var reader=copy=new ExplorerFileOperations(current.Copy.Set);
            Start(ProgressSource.Copy,current.Copy,now=>(reader.Poll(now,Eco?1000:300),null),
                ()=>reader.Delay(DateTimeOffset.UtcNow,Eco?1000:300,Eco?5000:2500),token);
        }
        _=Task.Run(()=>Expire(current.Expiry,token));
    }
    internal void SetPaused(bool value){if(paused==value)return;paused=value;WakeSources();}
    private void WakeSources(){var current=signals;current.Steam.Set();current.Browser.Set();current.Copy.Set();}
    private void Start(ProgressSource source,Signal wake,Func<DateTimeOffset,(ProgressOperation[] Operations,IReadOnlySet<string>? Confirmed)> poll,
        Func<int> delay,CancellationToken token)=>_=Task.Run(async()=>
    {
        try
        {
            while(!token.IsCancellationRequested)
            {
                if(!paused)try
                {
                    var sample=poll(DateTimeOffset.UtcNow);
                    Publish(source,sample.Operations,true,confirmed:sample.Confirmed,token:token);
                }
                catch{/* A source read can fail while its files or windows change. */ }
                await wake.Wait(paused?Timeout.Infinite:delay(),token).ConfigureAwait(false);
            }
        }
        catch(OperationCanceledException){}
    });
    private async Task Expire(Signal wake,CancellationToken token)
    {
        try
        {
            while(!token.IsCancellationRequested)
            {
                var now=DateTimeOffset.UtcNow;int delay;bool changed=false;
                lock(gate)
                {
                    if(token.IsCancellationRequested)return;
                    foreach(var group in expires.Where(p=>p.Value<=now).Select(p=>p.Key).ToArray().GroupBy(k=>k.Source))
                    {
                        var ids=group.Select(k=>k.Id).ToHashSet(StringComparer.Ordinal);
                        bySource[group.Key]=bySource[group.Key].Where(o=>!ids.Contains(o.Id)).ToArray();
                        foreach(var key in group)expires.Remove(key);
                        changed=true;
                    }
                    delay=expires.Count==0?Timeout.Infinite:Math.Max(1,(int)Math.Ceiling((expires.Values.Min()-now).TotalMilliseconds));
                }
                if(changed)Dispatch(token);
                await wake.Wait(delay,token).ConfigureAwait(false);
            }
        }
        catch(OperationCanceledException){}
    }
    internal void UpdateMayBi(UrlDownloadSnapshot snapshot)
    {
        var operations=snapshot.State is "connecting" or "downloading"
            ?new[]{new ProgressOperation("maybi-url",ProgressSource.MayBi,snapshot.Name.Length>0?snapshot.Name:Localization.Text("MayBi download"),snapshot.Progress,snapshot.Received,snapshot.Total,snapshot.BytesPerSecond,snapshot.SecondsRemaining,NotifyWhenDone:false)}
            :Array.Empty<ProgressOperation>();
        Publish(ProgressSource.MayBi,operations,false);
    }
    // Download of a new MayBi version; percent < 0 clears the entry.
    internal void UpdateRelease(string version,int percent,long size)
    {
        var operations=percent<0?Array.Empty<ProgressOperation>()
            :new[]{new ProgressOperation("maybi-update",ProgressSource.Update,Localization.Format("MayBi {0}",version),Math.Clamp(percent,0,100)/100.0,size*Math.Clamp(percent,0,100)/100,size,0,null,"Downloading",NotifyWhenDone:false)};
        Publish(ProgressSource.Update,operations,false);
    }
    // Test hook and the single entry point for every source.
    internal void Publish(ProgressSource source,ProgressOperation[] operations,bool announce,DateTimeOffset? sampledAt=null,IReadOnlySet<string>? confirmed=null,
        CancellationToken token=default)
    {
        List<ProgressOperation> done=new();bool schedule=false;
        lock(gate)
        {
            if(token.IsCancellationRequested)return;
            var old=bySource.GetValueOrDefault(source)??Array.Empty<ProgressOperation>();
            var current=new Dictionary<string,ProgressOperation>(StringComparer.Ordinal);
            foreach(var operation in operations)
                if(!operation.Terminal||!current.ContainsKey(operation.Id))current[operation.Id]=operation;
            var now=sampledAt??DateTimeOffset.UtcNow;
            if(!announce)
                foreach(var key in expires.Keys.Where(k=>k.Source==source).ToArray())expires.Remove(key);
            foreach(var last in old)
            {
                var key=(source,last.Id);
                if(!announce||current.TryGetValue(last.Id,out var next)&&!next.Terminal){expires.Remove(key);continue;}
                if(last.Terminal)
                {
                    if(last.State==ProgressOperationState.Cancelled&&confirmed?.Contains(last.Id)==true&&expires.TryGetValue(key,out var deadline)&&now<deadline)
                    {
                        expires.Remove(key);current[last.Id]=last with{State=ProgressOperationState.Completed};continue;
                    }
                    if(expires.TryGetValue(key,out var until)&&now<until)current[last.Id]=last;
                    else{expires.Remove(key);current.Remove(last.Id);}
                }
                else if(next==null&&source==ProgressSource.Steam)
                {
                    // A network estimate is not proof of completion. Production Steam polls provide manifest confirmations.
                    bool finish=confirmed?.Contains(last.Id)??Finished(last);
                    current[last.Id]=last with{State=finish?ProgressOperationState.Completed:ProgressOperationState.Cancelled};
                }
            }
            if(announce)foreach(var operation in current.Values.Where(o=>o.Terminal).ToArray())
            {
                var key=(source,operation.Id);if(expires.ContainsKey(key))continue;
                bool completed=operation.State==ProgressOperationState.Completed;
                if(completed&&!operation.NotifyWhenDone){current.Remove(operation.Id);continue;}
                var terminal=operation with{BytesPerSecond=0,SecondsRemaining=null,EtaText=null};
                if(completed)
                {
                    terminal=terminal with{Fraction=1,Done=terminal.Total??terminal.Done};
                    done.Add(terminal);
                }
                current[terminal.Id]=terminal;
                expires[key]=now.AddSeconds(completed?2:4);schedule=true;
            }
            operations=current.Values.OrderBy(o=>o.Name,StringComparer.CurrentCultureIgnoreCase).ThenBy(o=>o.Id,StringComparer.Ordinal).ToArray();
            if(old.SequenceEqual(operations))return;
            bySource[source]=operations;
        }
        if(schedule)signals.Expiry.Set();
        Dispatch(token,done);
    }
    private void Dispatch(CancellationToken token,List<ProgressOperation>? done=null)
    {
        void Apply()
        {
            if(token.IsCancellationRequested)return;
            ProgressOperation[] merged;lock(gate)merged=Merge(bySource);
            if(!Operations.SequenceEqual(merged))
            {
                Operations=merged;
                try{Changed?.Invoke();}catch{/* Display failures never stop monitoring. */}
            }
            if(done!=null)foreach(var operation in done)try{Completed?.Invoke(operation);}catch{}
        }
        if(dispatcher.CheckAccess())Apply();else dispatcher.BeginInvoke(Apply);
    }
    private void StopWorker()
    {
        stop?.Cancel();stop?.Dispose();stop=null;
        steam?.Dispose();browser?.Dispose();copy?.Dispose();steam=null;browser=null;copy=null;
    }
    public void Dispose()
    {
        if(!dispatcher.CheckAccess()){dispatcher.Invoke(Dispose);return;}
        StopWorker();configuration="";
        lock(gate){expires.Clear();bySource.Clear();}
        Dispatch(default);
    }
}
