using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

public sealed partial class Settings
{
    public bool MayDockLibrarySearchMore {get;set;}=true;
}

// Lets the library search box also find MayBi settings and the user's own
// files. Files come from a small, bounded list of the user's folders that is
// read in the background and kept for a few minutes; nothing outside those
// folders is read, and nothing is opened until the user picks a result.
internal static class MayDockLibraryWideSearch
{
    internal const int MaxFiles=30000,MaxDepth=4;
    // Same small penalty the app search gives a query typed in the other layout;
    // the threshold allows for it so a swapped word start still counts.
    private const int SwappedPenalty=40;
    private static readonly TimeSpan Fresh=TimeSpan.FromMinutes(5);
    private static readonly string[] SkippedFolders=["node_modules",".git","bin","obj","__pycache__","AppData"];
    private static Task<string[]>? files;
    private static string[]? knownFiles;
    private static DateTime filesRead;
    private static IReadOnlyList<SettingsSearchItem>? settingsIndex;

    internal static IReadOnlyList<string> Roots()
    {
        string profile=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var roots=new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            profile.Length>0?Path.Combine(profile,"Downloads"):"",Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),Environment.GetFolderPath(Environment.SpecialFolder.MyVideos)
        };
        return roots.Where(r=>r.Length>0&&Directory.Exists(r)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    internal static Task<string[]> Files()
    {
        if(files is {IsCompletedSuccessfully:true})knownFiles=files.Result;
        if(files==null||files.IsFaulted||files.IsCompleted&&DateTime.UtcNow-filesRead>Fresh)
        {filesRead=DateTime.UtcNow;files=Task.Run(()=>ReadFiles(Roots(),CancellationToken.None));}
        // After a pause the list from before answers at once; the next letter already uses the new one.
        return knownFiles!=null&&!files.IsCompleted?Task.FromResult(knownFiles):files;
    }

    internal static string[] ReadFiles(IEnumerable<string> roots,CancellationToken token)
    {
        var found=new List<string>();
        var options=new EnumerationOptions{RecurseSubdirectories=false,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint};
        var pending=new Queue<(string Path,int Depth)>(roots.Select(r=>(r,0)));
        while(pending.Count>0&&found.Count<MaxFiles)
        {
            token.ThrowIfCancellationRequested();
            var (folder,depth)=pending.Dequeue();
            try
            {
                foreach(var file in Directory.EnumerateFiles(folder,"*",options)){found.Add(file);if(found.Count>=MaxFiles)break;}
                if(depth>=MaxDepth)continue;
                foreach(var child in Directory.EnumerateDirectories(folder,"*",options))
                    if(!SkippedFolders.Contains(Path.GetFileName(child),StringComparer.OrdinalIgnoreCase))pending.Enqueue((child,depth+1));
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException){}
        }
        return found.ToArray();
    }

    internal static IReadOnlyList<string> MatchFiles(IEnumerable<string> paths,string query,int take)
    {
        string q=MayDockLibrarySearch.Normalize(query);
        if(q.Length<2)return [];
        string swapped=MayDockLibrarySearch.Normalize(MayDockLibrarySearch.SwapLayout(q));
        return paths.Select(p=>(Path:p,Score:Math.Max(MayDockLibrarySearch.ScoreText(Path.GetFileNameWithoutExtension(p),q),
                swapped!=q?MayDockLibrarySearch.ScoreText(Path.GetFileNameWithoutExtension(p),swapped)-SwappedPenalty:0)))
            .Where(p=>p.Score>=MayDockLibrarySearch.WordStart-SwappedPenalty)
            .OrderByDescending(p=>p.Score).ThenBy(p=>p.Path.Length).ThenBy(p=>p.Path,StringComparer.OrdinalIgnoreCase)
            .Select(p=>p.Path).Take(take).ToArray();
    }

    internal static IReadOnlyList<SettingsSearchItem> SettingsIndex()=>settingsIndex??=SettingsWindow.BuildSettingsSearchIndex();

    internal static IReadOnlyList<SettingsSearchItem> MatchSettings(IEnumerable<SettingsSearchItem> index,string query,int take)
    {
        string q=MayDockLibrarySearch.Normalize(query);
        if(q.Length<2)return [];
        int Score(SettingsSearchItem item)
        {
            int title=Math.Max(MayDockLibrarySearch.ScoreText(Localization.Text(item.Title),q),MayDockLibrarySearch.ScoreText(item.Title,q));
            if(title>=MayDockLibrarySearch.WordStart)return title;
            return q.Length>=3&&MayDockLibrarySearch.Normalize(item.Keywords).Split(' ').Any(word=>word.StartsWith(q,StringComparison.Ordinal))?MayDockLibrarySearch.FileName:0;
        }
        return index.Select(i=>(Item:i,Score:Score(i))).Where(i=>i.Score>0)
            .OrderByDescending(i=>i.Score).ThenByDescending(i=>i.Item.Control.Length>0).ThenBy(i=>i.Item.Title.Length)
            .Select(i=>i.Item).DistinctBy(i=>(i.Category,i.Title)).Take(take).ToArray();
    }
}

public sealed partial class SettingsWindow
{
    /// <summary>Where a search result lives, as the settings window names it.</summary>
    internal static string SearchResultPath(SettingsSearchItem item)=>
        CategoryTitle(item.Category)+(item.Section.Length>0?"  /  "+Localization.Text(FriendlySection(item.Section)):"");
}
