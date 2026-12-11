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
    private static readonly HashSet<string> CommandHosts=new(StringComparer.OrdinalIgnoreCase){"cmd","powershell","powershell_ise","pwsh","wscript","cscript","mshta","rundll32","regsvr32","regasm","msbuild","installutil","dotnet","node","python","pythonw","py","bash","sh","wsl","wt","conhost","forfiles","certutil","bitsadmin","wmic","schtasks","msiexec","odbcconf","cmstp","pcalua","scriptrunner","msxsl","ieexec","regedit","reg","netsh","curl","ssh","java","javaw","ruby","perl","php","deno","bun","npx","tsx"};
    // Interpreter/shell locations are denied by full path too, so a renamed or copied host in these folders is still refused.
    private static readonly string[] CommandHostFolders=new[]{Environment.SpecialFolder.System,Environment.SpecialFolder.SystemX86}.Select(f=>Environment.GetFolderPath(f)).Concat(new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Microsoft.NET"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"PowerShell"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Git"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"nodejs")}).Where(f=>f.Length>3).Select(f=>f.TrimEnd('\\')+"\\").ToArray();
    private static bool CommandHost(string path)
    {
        if(CommandHosts.Contains(Path.GetFileNameWithoutExtension(path)))return true;
        string full;try{full=Path.GetFullPath(path);}catch(Exception ex) when(ex is ArgumentException or NotSupportedException or PathTooLongException){return true;}
        var name=Path.GetFileName(full);
        foreach(var folder in CommandHostFolders)if(full.StartsWith(folder,StringComparison.OrdinalIgnoreCase)&&(folder.Contains("Microsoft.NET",StringComparison.OrdinalIgnoreCase)||folder.Contains("PowerShell",StringComparison.OrdinalIgnoreCase)||folder.EndsWith("\\Git\\",StringComparison.OrdinalIgnoreCase)||folder.EndsWith("\\nodejs\\",StringComparison.OrdinalIgnoreCase)||name.StartsWith("powershell",StringComparison.OrdinalIgnoreCase)||name.StartsWith("cmd",StringComparison.OrdinalIgnoreCase)||full.Contains("\\WindowsPowerShell\\",StringComparison.OrdinalIgnoreCase)))return true;
        return false;
    }
    internal static bool LocalPath(string? path)=>!string.IsNullOrWhiteSpace(path)&&!path.Any(char.IsControl)&&Path.IsPathFullyQualified(path)&&!path.StartsWith(@"\\",StringComparison.Ordinal)&&!path.StartsWith("//",StringComparison.Ordinal)&&!path[2..].Contains(':');
    internal static bool Candidate(Shortcut shortcut)
    {
        if(shortcut.AppId!=null||!DockPinPolicy.Valid(shortcut))return false;
        var target=Environment.ExpandEnvironmentVariables(shortcut.Target.Trim());
        return LocalPath(target)&&(Path.GetExtension(target).ToLowerInvariant() is ".exe" or ".lnk")&&!CommandHost(target);
    }
    internal static ProcessStartInfo? CreateStartInfo(Shortcut shortcut,IEnumerable<string> paths,Func<string,string?>? resolve=null,Func<string,bool>? exists=null)
    {
        if(!Candidate(shortcut))return null;
        exists??=File.Exists;
        var files=paths.Take(61).ToArray();
        if(files.Length is 0 or >60||files.Any(path=>!LocalPath(path)||!exists(path)))return null;
        var target=Environment.ExpandEnvironmentVariables(shortcut.Target.Trim());
        var exe=(resolve??(path=>WorkspaceService.MatchExecutable(path)))(target);
        if(exe==null||!LocalPath(exe)||!Path.GetExtension(exe).Equals(".exe",StringComparison.OrdinalIgnoreCase)||CommandHost(exe)||!exists(exe))return null;
        var info=new ProcessStartInfo(Path.GetFullPath(exe)){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)??""};
        foreach(string path in files.Distinct(StringComparer.OrdinalIgnoreCase))info.ArgumentList.Add(Path.GetFullPath(path));
        return info;
    }
}
