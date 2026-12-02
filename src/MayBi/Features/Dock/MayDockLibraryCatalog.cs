using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

// Read saved shell metadata on an STA worker; never execute or Resolve a link.
internal static class MayDockLibraryCatalog
{
    internal sealed record Group(Shortcut Main,IReadOnlyList<Shortcut> Alternatives);
    // A Start Menu directory often exposes architecture-specific launchers,
    // documentation and uninstall links for the *same* named application.
    // Keep these searchable and reachable without drawing duplicate cards.
    internal static IReadOnlyList<Group> GroupApps(IEnumerable<Shortcut> items)
    {
        var list=items.ToArray();var main=new Dictionary<string,Shortcut>(StringComparer.OrdinalIgnoreCase);
        string? Folder(Shortcut a)=>a.AppId==null&&Path.GetExtension(a.Target).Equals(".lnk",StringComparison.OrdinalIgnoreCase)?Path.GetDirectoryName(a.Target):null;
        string Key(string folder,string name)=>folder+"\0"+name.Trim();
        foreach(var a in list)if(Folder(a) is {} parent)main.TryAdd(Key(parent,a.Name),a);
        var grouped=new Dictionary<Shortcut,List<Shortcut>>();var alternate=new HashSet<Shortcut>();
        foreach(var a in list)
        {
            if(Folder(a) is not {} folder)continue;
            var simple=Regex.Replace(a.Name,@"\s*\((?:x86|x64|32[- ]?bit|64[- ]?bit|arm64)(?:\s+[^)]*)?\)\s*$","",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant).Trim();
            simple=Regex.Replace(simple,@"(?:\s+(?:help|tutorial|documentation|readme|uninstaller?)$|^uninstall\s+)","",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant).Trim();
            if(simple==a.Name||!main.TryGetValue(Key(folder,simple),out var root)||ReferenceEquals(root,a))continue;
            // Only fold into the actual base launcher in the same folder.
            if(!grouped.TryGetValue(root,out var alternatives)){alternatives=[];grouped[root]=alternatives;}
            alternatives.Add(a);alternate.Add(a);
        }
        return list.Where(a=>!alternate.Contains(a)).Select(a=>new Group(a,grouped.TryGetValue(a,out var alternatives)?alternatives:[])).ToArray();
    }
    internal static Task<IReadOnlyList<Shortcut>> DeduplicateAsync(IEnumerable<InstalledApp> apps,CancellationToken token,Action<Shortcut,string?>? observed=null)
        =>ShellWorker.Run<IReadOnlyList<Shortcut>>(()=>
        {
            object? shell=null,explorer=null;
            try
            {
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!);
                explorer=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!);
                return Deduplicate(apps.Select(a=>a.ToShortcut()),item=>
                {
                    token.ThrowIfCancellationRequested();
                    if(item.AppId!=null)return "app:"+item.AppId.ToUpperInvariant();
                    var path=Environment.ExpandEnvironmentVariables(item.Target.Trim());
                    if(!MayDockLibraryIcons.Local(path))return null;
                    if(Path.GetExtension(path).Equals(".lnk",StringComparison.OrdinalIgnoreCase))
                    {
                        object? link=null,folder=null,entry=null;
                        try
                        {
                            string appId="";
                            try
                            {
                                folder=((dynamic)explorer!).NameSpace(Path.GetDirectoryName(path));
                                if(folder!=null)
                                {
                                    entry=((dynamic)folder).ParseName(Path.GetFileName(path));
                                    appId=entry==null?"":Convert.ToString(((dynamic)entry).ExtendedProperty("System.AppUserModel.ID"))??"";
                                }
                            }
                            catch{}
                            link=((dynamic)shell!).CreateShortcut(path);
                            string target=Convert.ToString(((dynamic)link).TargetPath)??"";
                            string arguments=Convert.ToString(((dynamic)link).Arguments)??"";
                            return ShortcutIdentity(appId,target,arguments);
                        }
                        catch{return null;}
                        finally{ShellWorker.Release(link);ShellWorker.Release(entry);ShellWorker.Release(folder);}
                    }
                    if(Path.GetExtension(path).Equals(".url",StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            if(new FileInfo(path).Length>65536)return null;
                            bool section=false;
                            foreach(var value in File.ReadLines(path))
                            {
                                string line=value.Trim();
                                if(line.StartsWith('[')){section=line.Equals("[InternetShortcut]",StringComparison.OrdinalIgnoreCase);continue;}
                                if(section&&line.StartsWith("URL=",StringComparison.OrdinalIgnoreCase))return "url:"+line[4..].Trim();
                            }
                        }
                        catch{}
                    }
                    return LaunchIdentity(path,"");
                },observed);
            }
            finally{ShellWorker.Release(explorer);ShellWorker.Release(shell);}
        },token);
    internal static string? WindowMatchKey(string? identity)
    {
        if(string.IsNullOrEmpty(identity))return null;
        if(identity.StartsWith("app:",StringComparison.OrdinalIgnoreCase))return identity;
        if(!identity.StartsWith("launch:",StringComparison.OrdinalIgnoreCase))return null;
        int end=identity.IndexOf('\0',7);if(end<0)return null;
        var path=identity[7..end];
        return Path.IsPathFullyQualified(path)&&Path.GetExtension(path).Equals(".exe",StringComparison.OrdinalIgnoreCase)?DockPinPolicy.Key(path):null;
    }
    internal static string? ShortcutIdentity(string? appId,string target,string arguments)
    {
        // A package alias without arguments is the same entry as AppsFolder.
        // An explicit profile/document argument remains a distinct launcher.
        if(WindowsAppCatalog.ValidAppId(appId)&&string.IsNullOrWhiteSpace(arguments))return "app:"+appId!.ToUpperInvariant();
        return LaunchIdentity(target,arguments);
    }
    internal static string? LaunchIdentity(string target,string arguments)
    {
        if(string.IsNullOrWhiteSpace(target))return null;
        target=Environment.ExpandEnvironmentVariables(target.Trim());
        arguments=arguments.Trim();
        // Older Discord shortcuts retain a Squirrel self-launch switch even
        // when they point at the new Discord.exe entry point. Only this exact
        // observed alias is folded; channels, profiles and other switches stay.
        if(Path.GetFileName(target).Equals("Discord.exe",StringComparison.OrdinalIgnoreCase)&&Regex.IsMatch(arguments,@"^--processStart\s+(?:Discord\.exe|""Discord\.exe"")$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))arguments="";
        const string apps="shell:AppsFolder\\";
        var activation=arguments.Length==0&&target.StartsWith(apps,StringComparison.OrdinalIgnoreCase)?target[apps.Length..]:Path.GetFileName(target).Equals("explorer.exe",StringComparison.OrdinalIgnoreCase)&&arguments.StartsWith(apps,StringComparison.OrdinalIgnoreCase)?arguments[apps.Length..]:null;
        if(WindowsAppCatalog.ValidAppId(activation))return "app:"+activation!.ToUpperInvariant();
        // Other arguments are exact: one executable can expose different targets.
        try{return "launch:"+(Path.IsPathFullyQualified(target)?Path.GetFullPath(target):target).ToUpperInvariant()+"\0"+arguments;}
        catch{return null;}
    }
    internal static IReadOnlyList<Shortcut> Deduplicate(IEnumerable<Shortcut> apps,Func<Shortcut,string?> resolve,Action<Shortcut,string?>? observed=null)
    {
        var seen=new HashSet<string>(StringComparer.Ordinal);var result=new List<Shortcut>();
        foreach(var item in apps.Where(MayDockLibraryPolicy.Valid))
        {
            var resolved=resolve(item);observed?.Invoke(item,resolved);
            var key=resolved??MayDockLibraryPolicy.Id(item).ToUpperInvariant();
            if(seen.Add(key))result.Add(item);
        }
        return result.OrderBy(a=>a.Name,StringComparer.CurrentCultureIgnoreCase).Take(MayDockLibraryPolicy.MaxApps).ToArray();
    }
}
