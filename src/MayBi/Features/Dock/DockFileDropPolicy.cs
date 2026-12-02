using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace MayBi;

internal static class DockFileDropPolicy
{
    // No command line text, shell verb, protocol or shortcut arguments are
    // accepted. The executable receives each existing local file as one arg.
    private static readonly HashSet<string> CommandHosts=new(StringComparer.OrdinalIgnoreCase){"cmd","powershell","powershell_ise","pwsh","wscript","cscript","mshta","rundll32","regsvr32","regasm","msbuild","installutil","dotnet","node","python","pythonw","py","bash","sh","wsl"};
    internal static bool LocalPath(string? path)=>!string.IsNullOrWhiteSpace(path)&&!path.Any(char.IsControl)&&Path.IsPathFullyQualified(path)&&!path.StartsWith(@"\\",StringComparison.Ordinal)&&!path.StartsWith("//",StringComparison.Ordinal)&&!path[2..].Contains(':');
    internal static bool Candidate(Shortcut shortcut)
    {
        if(shortcut.AppId!=null||!DockPinPolicy.Valid(shortcut))return false;
        var target=Environment.ExpandEnvironmentVariables(shortcut.Target.Trim());
        return LocalPath(target)&&(Path.GetExtension(target).ToLowerInvariant() is ".exe" or ".lnk")&&!CommandHosts.Contains(Path.GetFileNameWithoutExtension(target));
    }
    internal static ProcessStartInfo? CreateStartInfo(Shortcut shortcut,IEnumerable<string> paths,Func<string,string?>? resolve=null,Func<string,bool>? exists=null)
    {
        if(!Candidate(shortcut))return null;
        exists??=File.Exists;
        var files=paths.Take(61).ToArray();
        if(files.Length is 0 or >60||files.Any(path=>!LocalPath(path)||!exists(path)))return null;
        var target=Environment.ExpandEnvironmentVariables(shortcut.Target.Trim());
        var exe=(resolve??(path=>WorkspaceService.MatchExecutable(path)))(target);
        if(exe==null||!LocalPath(exe)||!Path.GetExtension(exe).Equals(".exe",StringComparison.OrdinalIgnoreCase)||CommandHosts.Contains(Path.GetFileNameWithoutExtension(exe))||!exists(exe))return null;
        var info=new ProcessStartInfo(Path.GetFullPath(exe)){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)??""};
        foreach(string path in files.Distinct(StringComparer.OrdinalIgnoreCase))info.ArgumentList.Add(Path.GetFullPath(path));
        return info;
    }
}
