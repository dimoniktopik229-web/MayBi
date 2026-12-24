using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

// The library, Start and the app picker read one list of installed programs.
// A list that was read before is shown at once, also when it is old; the new
// read runs in the background and its result replaces the old one.
internal sealed class SharedAppCatalog:IAppCatalog
{
    internal static readonly SharedAppCatalog Current=new(new WindowsAppCatalog());
    internal const long FreshMs=5*60*1000;
    // The library asks two seconds after a shortcut changed. A read that is
    // younger than that has started after the change and already sees it.
    internal const long JoinMs=2000;
    private readonly IAppCatalog source;
    private readonly Func<long> clock;
    private readonly object sync=new();
    private Task<IReadOnlyList<InstalledApp>>? running;
    private IReadOnlyList<InstalledApp>? known;
    private long started,finished;
    internal SharedAppCatalog(IAppCatalog source,Func<long>? clock=null){this.source=source;this.clock=clock??(()=>Environment.TickCount64);}

    /// <summary>The last complete list, or null before the first read ends.</summary>
    internal IReadOnlyList<InstalledApp>? Known{get{lock(sync)return known;}}

    /// <summary>Reads the programs again. A read that has only just started is shared.</summary>
    public Task<IReadOnlyList<InstalledApp>> DiscoverAsync(CancellationToken cancellationToken)
    {
        lock(sync)
        {
            if(running==null)Start(null);
            else if(clock()-started>=JoinMs)Start(running);
            return running!.WaitAsync(cancellationToken);
        }
    }

    /// <summary>A list from the last few minutes, or the read that is under way, or a new read.</summary>
    internal Task<IReadOnlyList<InstalledApp>> FreshAsync(CancellationToken cancellationToken)
    {
        lock(sync)
        {
            if(running==null&&known!=null&&clock()-finished<FreshMs)return Task.FromResult(known).WaitAsync(cancellationToken);
            if(running==null)Start(null);
            return running!.WaitAsync(cancellationToken);
        }
    }

    /// <summary>Gets the list ready before it is needed.</summary>
    internal void Warm()=>_=FreshAsync(CancellationToken.None).ContinueWith(task=>_=task.Exception,TaskContinuationOptions.OnlyOnFaulted);

    internal static bool Same(IReadOnlyList<InstalledApp>? first,IReadOnlyList<InstalledApp>? second)
        =>ReferenceEquals(first,second)||first!=null&&second!=null&&first.SequenceEqual(second);

    private void Start(Task? previous)
    {
        started=clock();
        var read=Task.Run(async()=>
        {
            if(previous!=null)try{await previous.ConfigureAwait(false);}catch{}
            // One caller that goes away must not stop the read for the others.
            return await source.DiscoverAsync(CancellationToken.None).ConfigureAwait(false);
        });
        running=read;
        _=read.ContinueWith(task=>
        {
            lock(sync)
            {
                if(task.IsCompletedSuccessfully){known=Same(known,task.Result)?known:task.Result;finished=clock();}
                else _=task.Exception;
                if(ReferenceEquals(running,read))running=null;
            }
        },CancellationToken.None,TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
    }
}
