using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Threading;

namespace MayBi;

// Only installed shell entries are watched. Downloaded executables and other
// arbitrary files are never searched or automatically added to the library.
internal sealed class MayDockLibraryMonitor:IDisposable
{
    private readonly Dispatcher dispatcher;
    private readonly Action refresh;
    private readonly DispatcherTimer debounce,poll;
    private readonly IReadOnlyList<(string Path,bool Recursive)> sources;
    private readonly List<FileSystemWatcher> watchers=[];
    private volatile bool disposed;
    private long lastRecreate=-10000;
    internal MayDockLibraryMonitor(Dispatcher dispatcher,Action refresh,IReadOnlyList<(string Path,bool Recursive)>? sources=null,TimeSpan? debounceDelay=null,TimeSpan? pollDelay=null,bool initialRefresh=true,Func<bool>? busy=null)
    {
        this.dispatcher=dispatcher;this.refresh=refresh;
        this.sources=sources?.ToArray()??WindowsAppCatalog.ShortcutSources();
        debounce=new(DispatcherPriority.Background,dispatcher){Interval=debounceDelay??TimeSpan.FromSeconds(2)};
        debounce.Tick+=(_,_)=>{debounce.Stop();if(!disposed)this.refresh();};
        // AppsFolder also changes without shortcut events (Store installation
        // and removal). Its modest shell inventory is the bounded fallback.
        poll=new(DispatcherPriority.Background,dispatcher){Interval=pollDelay??TimeSpan.FromMinutes(5)};
        // The fallback waits out a game; a new shortcut still arrives at once.
        poll.Tick+=(_,_)=>{if(!disposed){EnsureWatchers();if(busy?.Invoke()!=true)this.refresh();}};
        EnsureWatchers();poll.Start();if(initialRefresh)Signal();
    }
    private void EnsureWatchers()
    {
        foreach(var source in sources)
        {
            if(!Directory.Exists(source.Path)||watchers.Any(w=>w.Path.Equals(source.Path,StringComparison.OrdinalIgnoreCase)))continue;
            FileSystemWatcher? watcher=null;
            try
            {
                watcher=new FileSystemWatcher(source.Path){IncludeSubdirectories=source.Recursive,NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite|NotifyFilters.Size};
                watcher.Changed+=Changed;watcher.Created+=Changed;watcher.Deleted+=Changed;watcher.Renamed+=Renamed;watcher.Error+=Error;
                watchers.Add(watcher);watcher.EnableRaisingEvents=true;
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){if(watcher!=null){watchers.Remove(watcher);watcher.Dispose();}/* Five-minute fallback remains active. */}
        }
    }
    internal static bool Relevant(string path)=>Path.GetExtension(path).Equals(".lnk",StringComparison.OrdinalIgnoreCase)||Path.GetExtension(path).Equals(".url",StringComparison.OrdinalIgnoreCase)||!Path.HasExtension(path);
    private void Changed(object sender,FileSystemEventArgs e){if(Relevant(e.FullPath))Signal();}
    private void Renamed(object sender,RenamedEventArgs e){if(Relevant(e.FullPath)||Relevant(e.OldFullPath))Signal();}
    private void Error(object sender,ErrorEventArgs e)
    {
        Signal();
        if(disposed||dispatcher.HasShutdownStarted)return;
        try{dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>Recreate(sender as FileSystemWatcher)));}
        catch(InvalidOperationException) when(dispatcher.HasShutdownStarted){}
    }
    // A watcher that raised Error (buffer overflow, share lost) can be dead; drop it and rebuild.
    // Rebuilds are rate-limited so a persistently failing source cannot spin; the poll timer retries later.
    private void Recreate(FileSystemWatcher? failed)
    {
        if(disposed)return;
        if(failed!=null&&watchers.Remove(failed)){failed.EnableRaisingEvents=false;failed.Changed-=Changed;failed.Created-=Changed;failed.Deleted-=Changed;failed.Renamed-=Renamed;failed.Error-=Error;failed.Dispose();}
        if(Environment.TickCount64-lastRecreate<5000)return;
        lastRecreate=Environment.TickCount64;EnsureWatchers();
    }
    private void Signal()
    {
        if(disposed||dispatcher.HasShutdownStarted)return;
        try
        {
            dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>
            {
                if(disposed)return;debounce.Stop();debounce.Start();
            }));
        }
        catch(InvalidOperationException) when(dispatcher.HasShutdownStarted){}
    }
    public void Dispose()
    {
        if(disposed)return;disposed=true;debounce.Stop();poll.Stop();
        foreach(var watcher in watchers){watcher.EnableRaisingEvents=false;watcher.Changed-=Changed;watcher.Created-=Changed;watcher.Deleted-=Changed;watcher.Renamed-=Renamed;watcher.Error-=Error;watcher.Dispose();}
        watchers.Clear();
    }
}
