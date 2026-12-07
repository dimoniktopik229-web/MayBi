using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;

namespace MayBi;

// One writer owns publication order. While disk I/O is blocked, retain only the
// latest snapshot; the UI never waits for serialization, disk or shutdown.
internal sealed class WallpaperRuntimeStatusWriter
{
    private readonly object sync=new();
    private readonly Action<object> publish;
    private object? latest;
    private bool running,completed;
    private Task worker=Task.CompletedTask;
    internal Task Idle {get{lock(sync)return worker;}}
    internal WallpaperRuntimeStatusWriter(string path):this(snapshot=>
    {
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllText(temporary,JsonSerializer.Serialize(snapshot));
            File.Move(temporary,path,true);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        { /* A locked support file must not interrupt playback. */ }
        finally
        {
            try{File.Delete(temporary);}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
        }
    }){}
    internal WallpaperRuntimeStatusWriter(Action<object> publish)=>this.publish=publish;
    internal void Enqueue(object snapshot)
    {
        lock(sync)
        {
            if(completed)return;
            latest=snapshot;
            if(!running){running=true;worker=Task.Run(Drain);}
        }
    }
    // Drain the already queued final stopped snapshot. No later enqueue can
    // resurrect it and disposal does not synchronously join a disk operation.
    internal void Complete(){lock(sync)completed=true;}
    private void Drain()
    {
        while(true)
        {
            object snapshot;
            lock(sync)
            {
                if(latest==null){running=false;return;}
                snapshot=latest;latest=null;
            }
            publish(snapshot);
        }
    }
}
