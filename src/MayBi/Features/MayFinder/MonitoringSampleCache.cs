using System;
using System.Collections.Generic;

namespace MayBi;

// Retains each stream's last observation independently. A CPU-only update cannot
// consume a network baseline, and a RAM-only update cannot consume a CPU delta.
internal sealed class MonitoringSampleCache
{
    internal MonitorSnapshot? Snapshot,Previous;
    internal IReadOnlyList<MonitorProcess> Processes=[];
    internal readonly Dictionary<string,MonitorNetwork> PriorNetworks=new();
    internal readonly Dictionary<string,(double? Up,double? Down)> AdapterRates=new();
    internal long NetworkTimestamp;
    internal double Sent,Received;
    internal (double? Upload,double? Download) NetworkRates;
    // The time axis is fixed even when the user changes the sampling interval.
    internal const long HistoryWindowMs=60_000;
    internal const int HistoryLength=41; // 40 intervals of 1.5 seconds in the synthetic fixture.
    internal readonly List<NetworkHistoryPoint> NetworkHistory=new();
    internal string[] AggregateIds=[];
    internal readonly Dictionary<string,(double Sent,double Received)> AdapterSession=new(StringComparer.OrdinalIgnoreCase);
    internal void ApplySnapshot(MonitoringStream due,MonitorSnapshot? sample,bool ramDetails=false)
    {
        if(sample==null)return;
        bool cpu=(due&MonitoringStream.Cpu)!=0,ram=(due&MonitoringStream.Ram)!=0,disk=(due&MonitoringStream.Disk)!=0;
        if(!cpu&&!ram&&!disk)return;
        if(cpu)Previous=Snapshot;
        // A lightweight RAM poll deliberately skips processes; a detail poll
        // returning no rows, however, must remove the previous process list.
        if(ram&&ramDetails)Processes=sample.Processes;
        Snapshot=sample with
        {
            Idle=cpu?sample.Idle:Snapshot?.Idle,CpuTotal=cpu?sample.CpuTotal:Snapshot?.CpuTotal,
            Available=ram?sample.Available:Snapshot?.Available,Total=ram?sample.Total:Snapshot?.Total,
            Drives=disk?sample.Drives:Snapshot?.Drives??[],Processes=Processes
        };
    }
    internal void ResetCpuObservation()
    {
        Previous=null;
        if(Snapshot!=null)Snapshot=Snapshot with{Idle=null,CpuTotal=null};
    }
    internal void ResetNetworkObservation()
    {
        PriorNetworks.Clear();AdapterRates.Clear();NetworkTimestamp=0;NetworkRates=(null,null);NetworkHistory.Clear();
    }
    internal void ApplyNetwork(MonitoringStream due,IReadOnlyList<MonitorNetwork> samples,string[] aggregateIds,long timestamp,double frequency)
    {
        if((due&MonitoringStream.Network)==0)return;
        double seconds=(timestamp-NetworkTimestamp)/frequency,up=0,down=0;bool matched=false;
        AdapterRates.Clear();
        foreach(var item in samples)
        {
            AdapterRates[item.Id]=(null,null);
            if(!PriorNetworks.TryGetValue(item.Id,out var prior)||NetworkTimestamp==0)continue;
            double? upload=SystemMonitor.Rate(item.Sent,prior.Sent,seconds),download=SystemMonitor.Rate(item.Received,prior.Received,seconds);
            AdapterRates[item.Id]=(upload,download);
            if(upload.HasValue&&download.HasValue)
            {var total=AdapterSession.GetValueOrDefault(item.Id);AdapterSession[item.Id]=(total.Sent+item.Sent-prior.Sent,total.Received+item.Received-prior.Received);}
            if(upload.HasValue&&download.HasValue&&Array.IndexOf(aggregateIds,item.Id)>=0)
            {up+=upload.Value;down+=download.Value;Sent+=item.Sent-prior.Sent;Received+=item.Received-prior.Received;matched=true;}
        }
        PriorNetworks.Clear();foreach(var item in samples)PriorNetworks[item.Id]=item;
        NetworkTimestamp=timestamp;NetworkRates=matched?(up,down):(null,null);AggregateIds=aggregateIds;
        if(matched)AddHistory(Environment.TickCount64,down,up);
        else NetworkHistory.Clear();
    }
    internal void AddHistory(long at,double down,double up)
    {
        NetworkHistory.Add(new(at,down,up));
        int expired=0;
        while(expired<NetworkHistory.Count&&NetworkHistory[expired].At<at-HistoryWindowMs)expired++;
        if(expired>0)NetworkHistory.RemoveRange(0,expired);
    }
}

internal readonly record struct NetworkHistoryPoint(long At,double Down,double Up);
