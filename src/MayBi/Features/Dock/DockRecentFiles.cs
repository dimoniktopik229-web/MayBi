using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

// Read only the shell's bounded local Recent directory on demand. There is no
// watcher, recursive scan, telemetry, indexing, or modification of its links.
internal static class DockRecentFiles
{
    internal static bool Candidate(string? path)=>!string.IsNullOrWhiteSpace(path)&&!path.Any(char.IsControl)&&Path.IsPathFullyQualified(path)&&!path.StartsWith(@"\\",StringComparison.Ordinal)&&!path.StartsWith("//",StringComparison.Ordinal);
    internal static Task<Shortcut[]> ReadAsync()=>ShellWorker.Run(()=>
    {
        object? shell=null;
        try
        {
            string root=Environment.GetFolderPath(Environment.SpecialFolder.Recent);
            if(!Candidate(root)||!Directory.Exists(root))return Array.Empty<Shortcut>();
            var links=Directory.EnumerateFiles(root,"*.lnk").Take(1024).Select(p=>new FileInfo(p)).OrderByDescending(f=>f.LastWriteTimeUtc).Take(80);
            var result=new System.Collections.Generic.List<Shortcut>();
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!);
            foreach(var linkFile in links)
            {
                object? link=null;
                try
                {
                    link=((dynamic)shell!).CreateShortcut(linkFile.FullName);
                    string target=Convert.ToString(((dynamic)link).TargetPath)??"";
                    // Never follow URL/network targets or shell commands. These
                    // entries open an existing local document only on a click.
                    if(!Candidate(target)||!File.Exists(target)||DockExternalDragPolicy.LauncherDrop([target]))continue;
                    if(result.Any(s=>s.Target.Equals(target,StringComparison.OrdinalIgnoreCase)))continue;
                    result.Add(new(){Name=Path.GetFileName(target),Target=target});if(result.Count>=12)break;
                }
                catch{}
                finally{ShellWorker.Release(link);}
            }
            return result.ToArray();
        }
        finally{ShellWorker.Release(shell);}
    },CancellationToken.None);
}
