using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;

namespace MayBi;

// Saves that must not hold the interface: the caller's thread only takes the snapshot, one thread writes it.
// Every guarantee of a direct Save holds, because both go through WriteDocument.
public sealed partial class Store
{
    private sealed class WaitingSave(string name,Action write,Action<Exception?> done)
    {
        internal readonly string Name=name;
        internal readonly Action Write=write;
        internal readonly Action<Exception?> Done=done;
    }
    internal static readonly TimeSpan WaitLimit=TimeSpan.FromSeconds(5);
    // Lock order: DocumentGate, then waiting. SaveLater takes only the second one, never the one held during disk work.
    private readonly List<WaitingSave> waiting=new();
    private bool writerRunning;

    // done gets null once this value or a newer directly saved one is on disk, or the error; it runs on whatever thread
    // finished the work. A newer snapshot of the same document takes the place of a waiting one, and only its done runs.
    internal void SaveLater<T>(string name,T value,Action<Exception?> done)
    {
        _=DocumentPath(name);
        JsonNode? snapshot;
        try{snapshot=JsonSerializer.SerializeToNode(value,Options);}
        catch(Exception ex) when(IsDocumentFailure(ex)){lock(DocumentGate)Protect(name,ex,DiagnosticStage.StoreSave);throw;}
        var save=new WaitingSave(name,()=>{RequireTrustedLoad(name);WriteDocument<T>(name,()=>snapshot);},done);
        lock(waiting)
        {
            int at=waiting.FindIndex(item=>Same(item,name));
            if(at<0)waiting.Add(save);else waiting[at]=save;
            if(writerRunning)return;
            writerRunning=true;
        }
        try{new Thread(WriteWaiting){IsBackground=true,Name="MayBi settings writer"}.Start();}
        catch{lock(waiting)writerRunning=false;throw;}
    }

    // False when something still waits after the limit. What failed was already reported to its done.
    internal bool Flush(TimeSpan limit)=>FinishWaiting(null,limit);

    private bool FinishWaiting(string? name,TimeSpan limit)
    {
        var elapsed=Stopwatch.StartNew();
        lock(waiting)
            while(name==null?waiting.Count>0||writerRunning:waiting.Exists(item=>Same(item,name)))
            {
                var left=limit-elapsed.Elapsed;
                if(left<=TimeSpan.Zero||!Monitor.Wait(waiting,left))return false;
            }
        return true;
    }

    private void WriteWaiting()
    {
        var elapsed=Stopwatch.StartNew();
        while(true)
        {
            WaitingSave save;
            lock(waiting)
            {
                if(waiting.Count==0){writerRunning=false;Monitor.PulseAll(waiting);return;}
                save=waiting[0];
            }
            // While another process holds the profile, the gate is free between two tries.
            if(TryWrite(save,elapsed))elapsed.Restart();else Thread.Sleep(25);
        }
    }

    private bool TryWrite(WaitingSave save,Stopwatch elapsed)
    {
        Exception? failure=null;
        lock(DocumentGate)
        {
            // Replaced by a newer snapshot, or overtaken by a direct Save of the same document.
            if(!ReferenceEquals(Waiting(save.Name),save))return true;
            try
            {
                using var lease=TryWriteLease(elapsed);
                if(lease==null)return false;
                save.Write();
            }
            catch(Exception ex)
            {
                if(IsDocumentFailure(ex))Protect(save.Name,ex,DiagnosticStage.StoreSave);
                failure=ex;
            }
            TakeWaiting(save);
        }
        try{save.Done(failure);}catch(Exception ex){Log(ex);}
        return true;
    }

    private static bool Same(WaitingSave item,string name)=>string.Equals(item.Name,name,StringComparison.OrdinalIgnoreCase);
    private WaitingSave? Waiting(string name){lock(waiting)return waiting.Find(item=>Same(item,name));}
    private bool TakeWaiting(WaitingSave save)
    {
        lock(waiting){bool taken=waiting.Remove(save);if(taken)Monitor.PulseAll(waiting);return taken;}
    }
}
