using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
namespace MayBi;
internal sealed record MayFinderNetworkApp(string Name,int Pid,int Connections,double? Upload,double? Download,bool Partial=false);
// IP Helper counts TCP payload only, not UDP, QUIC or a process's file I/O.
internal sealed class MayFinderNetwork
{
    private readonly INetworkCounterApi api;
    private readonly Action? demand;
    private readonly Func<long> clock;
    private readonly Func<uint,string> name;
    private readonly double frequency;
    private readonly bool probeAllowed;
    private bool deniedKnown;
    private readonly Dictionary<string,(ulong Sent,ulong Received,long Time)> before=new();
    internal string Status {get;private set;}="Ожидание измерения TCP IPv4";
    internal bool AccessDenied {get;private set;}
    // Called on the same shared worker before the next detail capture. Retain
    // permission knowledge but don't average traffic across a hidden popup.
    internal void ResetObservation()=>before.Clear();
    internal MayFinderNetwork(Action? demand=null,INetworkCounterApi? api=null,Func<long>? clock=null,double frequency=0,Func<uint,string>? name=null)
    {
        this.demand=demand;this.api=api??new NetworkCounterNative();this.clock=clock??Stopwatch.GetTimestamp;this.frequency=frequency>0?frequency:Stopwatch.Frequency;this.name=name??Name;
        probeAllowed=NetworkCounterAccess.LaunchAllowed(false,Environment.GetCommandLineArgs());
    }
    internal MayFinderNetworkApp[] Capture()
    {
        demand?.Invoke();AccessDenied=false;
        try
        {
            var rows=new List<(uint Pid,double? Up,double? Down)>();var seen=new HashSet<string>();bool denied=false,disabled=false;long now=clock();
            foreach(var connection in api.Connections())
            {
                if(connection.State!=5)continue;
                string key=connection.Key;seen.Add(key);var sample=api.Read(connection);
                if(sample.Error==0&&!sample.Enabled)
                {
                    // One ordinary-privilege probe establishes ERROR_ACCESS_DENIED;
                    // only an explicit user action can launch the elevated helper.
                    if(deniedKnown)denied=true;
                    else if(probeAllowed){uint enabled=api.Enable(connection);if(enabled==5){denied=deniedKnown=true;}else if(enabled!=0)disabled=true;}
                    else disabled=true;
                    before.Remove(key);rows.Add((connection.Pid,null,null));continue;
                }
                if(sample.Error!=0||!sample.Enabled)
                {denied|=sample.Error==5;disabled=true;before.Remove(key);rows.Add((connection.Pid,null,null));continue;}
                double? up=null,down=null;
                if(before.TryGetValue(key,out var old)&&now>old.Time&&sample.Sent>=old.Sent&&sample.Received>=old.Received)
                {double seconds=(now-old.Time)/frequency;up=(sample.Sent-old.Sent)/seconds;down=(sample.Received-old.Received)/seconds;}
                before[key]=(sample.Sent,sample.Received,now);rows.Add((connection.Pid,up,down));
            }
            foreach(string key in before.Keys.Where(k=>!seen.Contains(k)).ToArray())before.Remove(key);
            AccessDenied=denied;
            Status=denied?"Для скоростей приложений нужно разрешить подсчёт TCP. UDP, QUIC и IPv6 не учитываются.":disabled?"Часть счётчиков TCP недоступна. UDP, QUIC и IPv6 не учитываются.":"Скорости TCP IPv4 · без UDP, QUIC и IPv6 · новые соединения ожидают второй замер";
            return Aggregate(rows,name);
        }
        catch(Exception error)when(error is InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        {Status="Счётчики TCP недоступны: "+error.GetType().Name;return [];}
    }
    internal static MayFinderNetworkApp[] Aggregate(IEnumerable<(uint Pid,double? Up,double? Down)> rows,Func<uint,string> name)=>
        OrderApps(rows.GroupBy(r=>r.Pid).Select(g=>new MayFinderNetworkApp(name(g.Key),(int)g.Key,g.Count(),
            g.Any(r=>r.Up.HasValue)?g.Sum(r=>r.Up??0):null,g.Any(r=>r.Down.HasValue)?g.Sum(r=>r.Down??0):null,
            g.Any(r=>!r.Up.HasValue||!r.Down.HasValue))).ToArray());
    internal static MayFinderNetworkApp[] OrderApps(IEnumerable<MayFinderNetworkApp> apps)=>apps
        .OrderByDescending(app=>app.Upload.HasValue||app.Download.HasValue?(app.Upload??0)+(app.Download??0):double.NegativeInfinity)
        .ThenBy(app=>app.Name,StringComparer.CurrentCultureIgnoreCase).ThenBy(app=>app.Pid).ToArray();
    private static string Name(uint pid){try{using var process=Process.GetProcessById((int)pid);return process.ProcessName;}catch{return "PID "+pid;}}
}
