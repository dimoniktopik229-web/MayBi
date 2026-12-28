using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Interop;

namespace MayBi;

internal sealed partial class MayDockCoordinator
{
    internal MayDockLibraryWindow? Library {get;private set;}
    internal MayDockWindow? LibraryDock {get;private set;}
    private MayDockLibraryMonitor? libraryMonitor;
    private CancellationTokenSource? libraryLifetime;
    private Task? libraryRead;
    private bool libraryDirty;
    private Dictionary<string,string> libraryCatalogWindowKeys=new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyDictionary<string,string> libraryKnownWindowKeys=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyDictionary<string,string> libraryKnownGameNames=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    private IntPtr ribbonObservedWindow;
    private string? ribbonObservedApp;
    private bool ribbonObservationPending,ribbonHistoryDirty,ribbonSaveQueued,ribbonPathRead,ribbonObservedGame;
    private string? ribbonObservedPath;
    private long ribbonHistorySaveAt;
    private void RebuildLibraryWindowKeys()
    {
        if(fixture||headless||disposed)return;
        libraryKnownWindowKeys=MayDockLibraryExtras.KnownWindowKeys(Settings,libraryCatalogWindowKeys,pinMatches);
        libraryKnownGameNames=MayDockLibraryExtras.KnownGameNames(Settings);
        if(ribbonObservedApp==null)ribbonObservationPending=true;
    }
    private string? LibraryKnownWindow(string? appId,string? path,bool game=false)
    {
        if(appId!=null&&libraryKnownWindowKeys.TryGetValue(DockPinPolicy.Key("",appId),out var id))return id.Length>0?id:null;
        if(!string.IsNullOrWhiteSpace(path)&&libraryKnownWindowKeys.TryGetValue(DockPinPolicy.Key(path),out id))return id.Length>0?id:null;
        return game?MayDockLibraryExtras.MatchGameName(libraryKnownGameNames,path):null;
    }
    internal string[] LibraryRunningIds()=>windows.Select(w=>LibraryKnownWindow(w.AppId,w.Path)).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    private void ObserveLibraryForeground(VisibilitySnapshot state,bool retry=false)
    {
        if(fixture||headless||disposed||!Settings.MayDockLibraryEnabled||Dock==null)return;
        if(state.Foreground==IntPtr.Zero||state.ExternalForeground!=state.Foreground)return;
        if(state.Foreground!=ribbonObservedWindow)
        {ribbonObservedWindow=state.Foreground;ribbonObservationPending=true;ribbonPathRead=false;ribbonObservedPath=null;ribbonObservedGame=state.Game;}
        else if(state.Game&&!ribbonObservedGame&&ribbonObservedApp==null){ribbonObservedGame=true;ribbonObservationPending=true;}
        if(!ribbonObservationPending)return;
        var window=windows.FirstOrDefault(w=>w.Handle==ribbonObservedWindow&&!w.Minimized&&DockWindowCatalog.Valid(w));
        var id=window==null?null:LibraryKnownWindow(window.AppId,window.Path,state.Game);
        if(id==null&&state.Eligible&&!retry&&!ribbonPathRead)
        {ribbonPathRead=true;ribbonObservedPath=DockWindowCatalog.ForegroundProcessPath(state.Foreground);}
        if(id==null&&ribbonObservedPath!=null)id=LibraryKnownWindow(null,ribbonObservedPath,state.Game);
        if(id==null){if(retry){ribbonObservationPending=false;ribbonObservedApp=null;}return;}
        ribbonObservationPending=false;ribbonObservedPath=null;
        if(string.Equals(id,ribbonObservedApp,StringComparison.OrdinalIgnoreCase))return;
        ribbonObservedApp=id;
        // A successful explicit dock launch and its immediate foreground event
        // describe one use. Rapid switching also must not inflate frequency.
        if(!MayDockLibraryExtras.RecordForeground(Settings,id,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()))return;
        ribbonHistoryDirty=true;QueueRibbonHistorySave();
    }
    private void QueueRibbonHistorySave()
    {
        // Reuse the UI dispatcher only after an observed change, never a new
        // polling timer. Fullscreen games do not trigger a settings disk write.
        if(ribbonSaveQueued||visibility.Current.PauseBackgroundWork||ribbonHistorySaveAt!=0&&Environment.TickCount64-ribbonHistorySaveAt<30000)return;
        ribbonSaveQueued=true;app.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>
        {ribbonSaveQueued=false;if(!visibility.Current.PauseBackgroundWork)FlushRibbonHistory(false);}));
    }
    private void FlushRibbonHistory(bool force)
    {
        if(!ribbonHistoryDirty||fixture||headless)return;
        long now=Environment.TickCount64;if(!force&&ribbonHistorySaveAt!=0&&now-ribbonHistorySaveAt<30000)return;
        ribbonHistorySaveAt=now;
        try{app.Store.Save("settings",Settings);ribbonHistoryDirty=false;}
        catch(Exception ex){app.Store.Log(ex);}
    }

    internal bool LibraryCatalogLoading {get;private set;}
    internal bool LibraryCatalogFailed {get;private set;}
    internal int LibraryCatalogRevision {get;private set;}
    private void ConfigureLibrary()
    {
        if(!Settings.MayDockLibraryEnabled||Dock==null){DisposeLibrary();return;}
        if(!fixture&&!headless)
        {
            libraryLifetime??=new();RebuildLibraryWindowKeys();
            if(Settings.MayDockLibraryAutoRefresh)libraryMonitor??=new(app.Dispatcher,RequestLibraryCatalog);
            else {libraryMonitor?.Dispose();libraryMonitor=null;}
        }
        if(Library!=null&&Library.IsVisible)
        {
            if(LibraryDock==null||!Surfaces.Any(surface=>ReferenceEquals(surface,LibraryDock)))Library.Close();
            else Library.Configure(LibraryDock.Monitor);
        }
    }
    private void RequestLibraryCatalog()
    {
        if(disposed||fixture||headless||!Settings.MayDockLibraryEnabled||Dock==null)return;
        if(LibraryCatalogLoading){libraryDirty=true;return;}
        _=RefreshLibraryCatalogAsync();
    }
    // Tick of the last successful inventory read; opening the library reuses a fresh one.
    internal long LibraryCatalogStamp{get;private set;}
    internal Task RefreshLibraryCatalogAsync()
    {
        if(disposed||fixture||headless||!Settings.MayDockLibraryEnabled||Dock==null)return Task.CompletedTask;
        if(LibraryCatalogLoading)return libraryRead??Task.CompletedTask;
        libraryLifetime??=new();return libraryRead=ReadLibraryCatalogAsync(libraryLifetime);
    }
    private async Task ReadLibraryCatalogAsync(CancellationTokenSource lifetime)
    {
        LibraryCatalogLoading=true;LibraryCatalogFailed=false;libraryDirty=false;Library?.RefreshCatalog();
        var token=lifetime.Token;
        try
        {
            var found=await SharedAppCatalog.Current.DiscoverAsync(token);
            token.ThrowIfCancellationRequested();
            var registered=await Task.Run(()=>MayDockRegisteredApps.Read(token),token);
            var keys=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            var catalog=await MayDockLibraryCatalog.DeduplicateAsync(found.Concat(registered),token,(item,identity)=>
            {if(MayDockLibraryCatalog.WindowMatchKey(identity) is {} key)keys[MayDockLibraryPolicy.Id(item)]=key;});
            token.ThrowIfCancellationRequested();
            if(!disposed&&ReferenceEquals(libraryLifetime,lifetime))
            {
                var known=catalog.Concat(Settings.MayDockLibraryApps).Concat(MayDockLibraryExtras.KnownPins(Settings)).Select(MayDockLibraryPolicy.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
                libraryCatalogWindowKeys=keys.Where(p=>known.Contains(p.Key)).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.OrdinalIgnoreCase);
                if(MayDockLibraryPolicy.DiscoverCatalog(Settings,catalog)){LibraryCatalogRevision++;SaveLibrary();}
                RebuildLibraryWindowKeys();ObserveLibraryForeground(visibility.Current,true);Library?.RefreshRibbon();LibraryCatalogStamp=Environment.TickCount64;
            }
        }
        catch(OperationCanceledException){}
        catch(Exception ex){if(!disposed&&ReferenceEquals(libraryLifetime,lifetime)){app.Store.Log(ex);LibraryCatalogFailed=true;}}
        finally
        {
            if(ReferenceEquals(libraryLifetime,lifetime))
            {
                LibraryCatalogLoading=false;Library?.RefreshCatalog();
                if(libraryDirty&&!disposed&&Settings.MayDockLibraryAutoRefresh)RequestLibraryCatalog();
            }
        }
    }
    internal void OpenLibrary(DockSurface? source=null)
    {
        var dock=DockFor(source);
        if(disposed||dock==null||!Settings.MayDockLibraryEnabled)return;
        FlushRibbonHistory(true);
        if(Library?.IsVisible==true)
        {
            bool same=ReferenceEquals(LibraryDock,dock);Library.Close();if(same)return;
        }
        if(DockPlacement.GameBlocked(visibility.Current,dock.Monitor))return;
        if(!fixture)Settings.MayDockLibraryMode="Mine";
        MayDockLibraryWindow window;LibraryDock=dock;
        try{window=new MayDockLibraryWindow(this,app,dock.Monitor);}catch{LibraryDock=null;throw;}
        Library=window;window.Closed+=(_,_)=>
        {
            if(ReferenceEquals(Library,window)){dock.Dragging=false;Library=null;LibraryDock=null;app.SetDesktopLibraryVisible(false);}Evaluate();
        };
        app.SetDesktopLibraryVisible(true);
        try{window.Show();window.Present();}catch{if(ReferenceEquals(Library,window)){Library=null;LibraryDock=null;app.SetDesktopLibraryVisible(false);}window.Close();throw;}
        Evaluate();
    }
    private void EvaluateLibrary(VisibilitySnapshot state)
    {
        if(Library?.IsVisible==true&&DockPlacement.GameBlocked(state,Library.Monitor))Library.Close();
    }
    private void DisposeLibrary()
    {
        FlushRibbonHistory(true);ribbonObservedWindow=IntPtr.Zero;ribbonObservedApp=null;ribbonObservationPending=false;ribbonObservedPath=null;ribbonPathRead=false;ribbonObservedGame=false;
        libraryMonitor?.Dispose();libraryMonitor=null;
        var lifetime=libraryLifetime;libraryLifetime=null;lifetime?.Cancel();lifetime?.Dispose();
        libraryRead=null;libraryDirty=false;LibraryCatalogLoading=false;LibraryCatalogFailed=false;
        var current=Library;Library=null;if(LibraryDock!=null)LibraryDock.Dragging=false;LibraryDock=null;app.SetDesktopLibraryVisible(false);current?.Close();
    }
    internal void PinLibraryApp(string id,int index=-1,DockSurface? source=null)
    {
        var item=MayDockLibraryPolicy.Find(Settings,id);
        if(item==null)return;
        source??=LibraryDock;var surface=SurfacePreferences(source);
        var existing=surface.MayDockPins.Any(x=>DockPinPolicy.Identity(x).Equals(id,StringComparison.OrdinalIgnoreCase));
        if(existing){if(index>=0)MovePin(id,index,source);}
        else AddPin(new Shortcut{Name=item.Name,Target=item.Target,AppId=item.AppId},index,source);
    }
    internal void SetLibraryDragging(bool value)
    {
        var dock=LibraryDock;if(dock==null)return;
        dock.Dragging=value;
        if(!value){Evaluate();Library?.Raise();return;}
        RaiseLibraryDock();
    }
    internal void RaiseLibraryDock()
    {
        var dock=LibraryDock;if(dock==null||DockPlacement.GameBlocked(visibility.Current,dock.Monitor))return;
        dock.SetVisible(true);
        var hwnd=new WindowInteropHelper(dock).Handle;
        if(hwnd!=IntPtr.Zero)Native.SetWindowPos(hwnd,new(-1),0,0,0,0,0x13);
        if(Library?.IsVisible==true&&app.MainWindow is OverlayWindow {IsVisible:true,ManuallyHidden:false,GameSuppressed:false} island)
        {
            var islandHandle=new WindowInteropHelper(island).Handle;
            if(islandHandle!=IntPtr.Zero&&System.Windows.Forms.Screen.FromHandle(islandHandle).DeviceName==dock.Monitor)
                Native.SetWindowPos(islandHandle,new(-1),0,0,0,0,0x13);
        }
    }
    internal void SaveLibrary(){if(!disposed)app.ChangeSettings();}
    internal void OpenAsAdministrator(Shortcut item,string target)
    {
        if(disposed||fixture)return;
        try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target){UseShellExecute=true,Verb="runas"});RecordLibraryLaunch(item);}
        // 1223: the person chose No in the Windows permission prompt.
        catch(System.ComponentModel.Win32Exception ex) when(ex.NativeErrorCode==1223){}
        catch(Exception ex){app.Store.Log(ex);app.Notify(Localization.Text("Could not open item"),ex.Message);}
        RefreshAfterAction();
    }
    internal void RecordLibraryLaunch(Shortcut item)
    {
        if(disposed||fixture)return;
        MayDockLibraryExtras.RecordLaunch(Settings,item,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        // Only the usage counters changed. SaveLibrary would reconfigure every window of MayBi while the app is starting.
        try{app.Store.Save("settings",Settings);}catch(Exception ex){app.Store.Log(ex);}
        Library?.InvalidatePageSnapshot();Library?.RefreshRibbon();
    }
    internal void AddPathsToLibrary(IEnumerable<string> paths,int? destinationPage=null)
    {
        if(disposed||fixture)return;
        bool changed=false;
        if(destinationPage is {} requested)
        {
            MayDockLibraryPolicy.EnsurePersonalPages(Settings,Settings.MayDockLibraryPageCapacity);
            if(requested<0||requested>Settings.MayDockLibraryPages.Count)return;
        }
        foreach(var path in paths.Where(p=>!string.IsNullOrWhiteSpace(p)).Take(60))
        {
            var original=new Shortcut{Name=Path.GetFileNameWithoutExtension(path.TrimEnd('\\','/')),Target=path};
            if(!DockPinPolicy.Valid(original)||Settings.MayDockLibraryApps.Any(a=>MayDockLibraryPolicy.Id(a).Equals(MayDockLibraryPolicy.Id(original),StringComparison.OrdinalIgnoreCase)))continue;
            try
            {
                var shortcut=MayDockLibraryImports.Create(app.Store.DirectoryPath,path);
                if(Settings.MayDockLibraryApps.Any(a=>MayDockLibraryPolicy.Id(a).Equals(MayDockLibraryPolicy.Id(shortcut),StringComparison.OrdinalIgnoreCase)))continue;
                if(destinationPage==Settings.MayDockLibraryPages.Count)destinationPage=MayDockLibraryPolicy.CreatePage(Settings,Settings.MayDockLibraryPageCapacity);
                if(!MayDockLibraryPolicy.Add(Settings,shortcut,destinationPage??Library?.InsertionPage))continue;
                string sourceId=MayDockLibraryPolicy.Id(original),copyId=MayDockLibraryPolicy.Id(shortcut);
                if(Settings.MayDockCustomNames.TryGetValue(sourceId,out var name))Settings.MayDockCustomNames[copyId]=name;
                if(Settings.MayDockCustomIcons.TryGetValue(sourceId,out var icon))Settings.MayDockCustomIcons[copyId]=icon;
                if(Settings.MayDockCategoryOverrides.TryGetValue(sourceId,out var category))Settings.MayDockCategoryOverrides[copyId]=category;
                changed=true;
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException)
            {app.Store.Log(ex);app.Notify(Localization.Text("Could not add shortcut to library"),Localization.Text("Choose a local application or shortcut."));}
        }
        if(!changed)return;
        Settings.MayDockLibraryMode="Mine";SaveLibrary();Library?.RefreshCollection(destinationPage);
    }
}


