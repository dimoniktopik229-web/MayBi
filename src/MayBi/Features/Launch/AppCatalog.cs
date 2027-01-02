using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

public sealed record InstalledApp(string Name,string Target,string? AppId=null)
{
    internal string? ExecutablePath{get;init;}
    // Known only together with the executable: two shortcuts that start the same thing are one program.
    internal string? Arguments{get;init;}
    internal string? FileVersion{get;init;}
    public string Identity=>AppId is null?Path.GetFullPath(Target):AppId;
    public Shortcut ToShortcut()=>new(){Name=Name,Target=Target,AppId=AppId};
}
internal interface IAppCatalog { Task<IReadOnlyList<InstalledApp>> DiscoverAsync(CancellationToken cancellationToken); }
internal static class ShellWorker
{
    // Every lane is one thread with its own queue. Icons use a lane per disk,
    // so a disk that has to spin up holds back only its own icons.
    private sealed class Lane
    {
        internal readonly SemaphoreSlim Gate=new(1,1);
        private readonly System.Collections.Concurrent.BlockingCollection<Action> queue=new();
        internal Lane(string name)
        {
            var worker=new Thread(()=>{foreach(var job in queue.GetConsumingEnumerable())job();}){IsBackground=true,Name=("MayBi native shell worker "+name).TrimEnd()};
            worker.SetApartmentState(ApartmentState.STA);worker.Start();
        }
        internal void Post(Action action)=>queue.Add(action);
    }
    private static readonly Dictionary<string,Lane> lanes=new(StringComparer.OrdinalIgnoreCase);
    private static Lane LaneFor(string name)
    {
        lock(lanes){if(!lanes.TryGetValue(name,out var lane))lanes[name]=lane=new(name);return lane;}
    }
    /// <summary>The icon lane of a local path: its disk, or the shared one for installed apps.</summary>
    internal static string IconLane(string path)=>path.Length>2&&char.IsAsciiLetter(path[0])&&path[1]==':'?"icons "+char.ToUpperInvariant(path[0]):"icons";
    internal static Task<T> Run<T>(Func<T> work,CancellationToken cancellationToken=default)=>Run("",work,cancellationToken);
    internal static async Task<T> Run<T>(string laneName,Func<T> work,CancellationToken cancellationToken=default)
    {
        var lane=LaneFor(laneName);
        await lane.Gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var completion=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            lane.Post(()=>{try{cancellationToken.ThrowIfCancellationRequested();completion.SetResult(work());}catch(Exception ex){completion.SetException(ex);}});
            return await completion.Task.ConfigureAwait(false);
        }
        finally{lane.Gate.Release();}
    }
    internal static void Release(object? value){if(value!=null && Marshal.IsComObject(value))Marshal.FinalReleaseComObject(value);}
}
internal sealed class WindowsAppCatalog:IAppCatalog
{
    internal static IReadOnlyList<(string Path,bool Recursive)> ShortcutSources()=>new[]
    {
        (Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),true),
        (Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),true),
        (Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),false),
        (Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),false)
    }.Where(x=>MayDockLibraryIcons.Local(x.Item1)).DistinctBy(x=>x.Item1,StringComparer.OrdinalIgnoreCase).ToArray();
    internal static bool ValidAppId(string? id)=>!string.IsNullOrWhiteSpace(id) && id.Length<=256 && id.IndexOf('!')>0 && id.LastIndexOf('!')==id.IndexOf('!') && !id.EndsWith('!') && id.All(c=>char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-' or '!');
    internal static IReadOnlyList<InstalledApp> Normalize(IEnumerable<InstalledApp> apps)=>apps.Where(a=>!string.IsNullOrWhiteSpace(a.Name) && (a.AppId!=null?ValidAppId(a.AppId):Path.IsPathFullyQualified(a.Target) && (Path.GetExtension(a.Target).Equals(".lnk",StringComparison.OrdinalIgnoreCase) || Path.GetExtension(a.Target).Equals(".url",StringComparison.OrdinalIgnoreCase))))
        .GroupBy(a=>a.Identity,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).OrderBy(a=>a.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();
    public Task<IReadOnlyList<InstalledApp>> DiscoverAsync(CancellationToken cancellationToken)=>ShellWorker.Run<IReadOnlyList<InstalledApp>>(()=>
    {
        var found=new List<InstalledApp>();object? shell=null,folder=null,items=null;
        try
        {
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!);folder=((dynamic)shell!).NameSpace("shell:AppsFolder");
            if(folder!=null)
            {
                items=((dynamic)folder).Items();int count=((dynamic)items).Count;
                for(int i=0;i<count;i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();object? item=null;
                    try{item=((dynamic)items).Item(i);string id=Convert.ToString(((dynamic)item!).ExtendedProperty("System.AppUserModel.ID"))??"";if(ValidAppId(id))found.Add(new(Convert.ToString(((dynamic)item).Name)??id,"shell:AppsFolder\\"+id,id));}
                    finally{ShellWorker.Release(item);}
                }
            }
        }
        finally{ShellWorker.Release(items);ShellWorker.Release(folder);ShellWorker.Release(shell);}
        foreach(var source in ShortcutSources())Scan(source.Path,found,cancellationToken,source.Recursive);
        var normalized=Normalize(found);
        var namesWithVariants=normalized.GroupBy(a=>a.Name,StringComparer.CurrentCultureIgnoreCase)
            .Where(g=>g.Skip(1).Any()).Select(g=>g.Key).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        return normalized.Select(app=>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if(app.AppId!=null||!namesWithVariants.Contains(app.Name)||!Path.GetExtension(app.Target).Equals(".lnk",StringComparison.OrdinalIgnoreCase))return app;
            try
            {
                string? executable=WorkspaceService.MatchExecutable(app.Target);
                if(executable==null)return app;
                return app with{ExecutablePath=executable,Arguments=WorkspaceService.ShortcutArguments(app.Target),FileVersion=FileVersionInfo.GetVersionInfo(executable).FileVersion};
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or System.ComponentModel.Win32Exception){return app;}
        }).ToArray();
    },cancellationToken);
    internal static void Scan(string directory,List<InstalledApp> found,CancellationToken token,bool recursive)
    {
        token.ThrowIfCancellationRequested();if(!Directory.Exists(directory))return;
        try
        {
            foreach(var file in Directory.EnumerateFiles(directory)){token.ThrowIfCancellationRequested();if(Path.GetExtension(file).Equals(".lnk",StringComparison.OrdinalIgnoreCase) || Path.GetExtension(file).Equals(".url",StringComparison.OrdinalIgnoreCase))found.Add(new(Path.GetFileNameWithoutExtension(file),file));}
            if(recursive)foreach(var child in Directory.EnumerateDirectories(directory))if((File.GetAttributes(child)&FileAttributes.ReparsePoint)==0)Scan(child,found,token,true);
        }
        catch(UnauthorizedAccessException){}catch(DirectoryNotFoundException){}catch(IOException){}
    }
}
