using System;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace MayBi;

internal sealed class AudioEndpointNameReader(
    Dispatcher dispatcher, Func<string,string> readName,
    Action<AudioEndpointNameReader.Result,AudioEndpointNameReader.Result> apply) : IDisposable
{
    internal readonly record struct Result(string? Name,Exception? Error);
    private (string Output,string Microphone) endpoints=("","");
    private int version;
    private bool running,disposed;

    internal void Refresh(string output,string microphone,bool force=false)
    {
        if(disposed || !force && endpoints==(output,microphone))return;
        endpoints=(output,microphone);version++;
        Start();
    }

    private void Start()
    {
        if(running || disposed || endpoints==("",""))return;
        running=true;
        _=ReadAsync(endpoints.Output,endpoints.Microphone,version);
    }

    private async Task ReadAsync(string output,string microphone,int request)
    {
        var result=await Task.Run(()=>(Read(output),Read(microphone))).ConfigureAwait(false);
        if(dispatcher.HasShutdownStarted)return;
        _=dispatcher.BeginInvoke(DispatcherPriority.Background,()=>
        {
            running=false;
            if(disposed)return;
            if(request==version)apply(result.Item1,result.Item2);
            else Start();
        });
    }

    private Result Read(string id)
    {
        if(id.Length==0)return default;
        try{return new(readName(id),null);}
        catch(Exception error){return new(null,error);}
    }

    public void Dispose()
    {
        disposed=true;
        endpoints=("","");
    }
}
