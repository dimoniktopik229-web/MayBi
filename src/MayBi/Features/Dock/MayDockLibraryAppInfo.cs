using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace MayBi;

/// <summary>One entry from Windows' list of installed programs.</summary>
internal sealed record InstalledProgram(string Name,string Publisher="",string Version="",string InstallLocation="",string DisplayIcon="",
    string UninstallString="",long SizeKb=0,string InstallDate="",bool SystemComponent=false);

/// <summary>The app's own uninstaller, split into the program and its arguments.</summary>
internal sealed record UninstallCommand(string File,string Arguments);

// Finds a library app in Windows' installed programs list so the library can
// show its details and open its own uninstaller. Matching is strict: when two
// programs fit equally well nothing is chosen, because opening the wrong
// uninstaller would remove the wrong app.
internal static class MayDockLibraryAppInfo
{
    private const string UninstallKey=@"Software\Microsoft\Windows\CurrentVersion\Uninstall";
    private static readonly Regex MsiInstall=new(@"^/I\s*(\{[0-9A-F-]{36}\})",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    internal static IReadOnlyList<InstalledProgram> ReadPrograms()
    {
        var found=new List<InstalledProgram>();
        foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
        foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})
        {
            try
            {
                using var root=RegistryKey.OpenBaseKey(hive,view);
                using var list=root.OpenSubKey(UninstallKey,false);
                if(list==null)continue;
                foreach(var name in list.GetSubKeyNames().Take(2048))
                {
                    try
                    {
                        using var key=list.OpenSubKey(name,false);
                        if(key?.GetValue("DisplayName") is not string display||string.IsNullOrWhiteSpace(display))continue;
                        string Text(string value)=>key.GetValue(value) is string text&&text.Length<=4096?text.Trim():"";
                        long size=key.GetValue("EstimatedSize") is int kb&&kb>0?kb:0;
                        found.Add(new(display.Trim(),Text("Publisher"),Text("DisplayVersion"),Text("InstallLocation"),Text("DisplayIcon"),Text("UninstallString"),size,Text("InstallDate"),
                            key.GetValue("SystemComponent") is int system&&system==1));
                    }
                    catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or SecurityException){}
                }
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or SecurityException){}
        }
        return found.DistinctBy(p=>(p.Name,p.UninstallString)).ToArray();
    }

    internal static InstalledProgram? Match(IEnumerable<InstalledProgram> programs,string name,string? executable)
    {
        string? exe=Clean(executable);
        int Score(InstalledProgram p)
        {
            if(p.SystemComponent||string.IsNullOrWhiteSpace(p.UninstallString))return 0;
            int path=0;
            if(exe!=null&&Clean(p.DisplayIcon) is {} icon&&icon.Equals(exe,StringComparison.OrdinalIgnoreCase))path=4;
            else if(exe!=null&&Clean(p.InstallLocation)?.TrimEnd('\\') is {Length:>3} folder&&exe.StartsWith(folder+"\\",StringComparison.OrdinalIgnoreCase))path=3;
            string title=name.Trim();int named=0;
            if(title.Length>0&&p.Name.Equals(title,StringComparison.CurrentCultureIgnoreCase))named=2;
            else if(title.Length>=4&&(p.Name.StartsWith(title+" ",StringComparison.CurrentCultureIgnoreCase)||title.StartsWith(p.Name+" ",StringComparison.CurrentCultureIgnoreCase)&&p.Name.Length>=4))named=1;
            return path+named;
        }
        var ranked=programs.Select(p=>(Program:p,Score:Score(p))).Where(p=>p.Score>=2).OrderByDescending(p=>p.Score).ToArray();
        if(ranked.Length==0)return null;
        var best=ranked[0];
        // Two different uninstallers with the same score: refuse to guess.
        if(ranked.Skip(1).Any(p=>p.Score==best.Score&&!p.Program.UninstallString.Equals(best.Program.UninstallString,StringComparison.OrdinalIgnoreCase)))return null;
        return best.Program;
    }

    internal static UninstallCommand? Command(string? raw)
    {
        if(string.IsNullOrWhiteSpace(raw)||raw.Length>4096||raw.Any(char.IsControl))return null;
        string text=Environment.ExpandEnvironmentVariables(raw.Trim());
        string file,arguments;
        if(text.StartsWith('"'))
        {
            int end=text.IndexOf('"',1);if(end<=1)return null;
            file=text[1..end];arguments=text[(end+1)..].Trim();
        }
        else
        {
            int end=text.IndexOf(".exe",StringComparison.OrdinalIgnoreCase);if(end<0)return null;
            file=text[..(end+4)];arguments=text[(end+4)..].Trim();
        }
        if(Path.GetFileName(file).Equals("msiexec.exe",StringComparison.OrdinalIgnoreCase)||file.Equals("msiexec",StringComparison.OrdinalIgnoreCase))
        {
            // Some packages register /I, which opens the repair wizard; the
            // product code is the same, so ask Windows Installer to remove it.
            arguments=MsiInstall.Replace(arguments,"/X$1");
            return Regex.IsMatch(arguments,@"^/X\s*\{[0-9A-F-]{36}\}",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)?new("msiexec.exe",arguments):null;
        }
        if(!Path.IsPathFullyQualified(file)||file.StartsWith(@"\\",StringComparison.Ordinal)||!Path.GetExtension(file).Equals(".exe",StringComparison.OrdinalIgnoreCase))return null;
        return new(file,arguments);
    }

    internal static string? Size(long kb)
    {
        if(kb<=0)return null;
        double mb=kb/1024d;
        return mb>=1024?Localization.Format("{0:0.0} GB",mb/1024):Localization.Format("{0:0} MB",Math.Max(1,mb));
    }

    internal static DateTime? InstallDate(string? value)=>
        value is {Length:8}&&DateTime.TryParseExact(value,"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)?date:null;

    private static string? Clean(string? path)
    {
        if(string.IsNullOrWhiteSpace(path))return null;
        string value=Environment.ExpandEnvironmentVariables(path.Trim());
        int comma=value.LastIndexOf(',');
        if(comma>0&&int.TryParse(value[(comma+1)..].Trim(),out _))value=value[..comma];
        value=value.Trim().Trim('"');
        try{return Path.IsPathFullyQualified(value)?Path.GetFullPath(value):null;}catch(Exception ex) when(ex is ArgumentException or NotSupportedException or PathTooLongException){return null;}
    }
}
