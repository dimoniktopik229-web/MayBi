using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Threading;
using Microsoft.Win32;

namespace MayBi;

internal static class MayDockRegisteredApps
{
    // App Paths registers launch executables. Uninstall strings may contain
    // installers/commands, so they are deliberately never used as applications.
    internal static IReadOnlyList<InstalledApp> Read(CancellationToken token)
    {
        var found=new List<InstalledApp>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
        foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})
        {
            token.ThrowIfCancellationRequested();
            try
            {
                using var root=RegistryKey.OpenBaseKey(hive,view);
                using var apps=root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths",false);
                if(apps==null)continue;
                foreach(var name in apps.GetSubKeyNames().Take(512))
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        using var key=apps.OpenSubKey(name,false);
                        var path=Executable(key?.GetValue(null) as string);
                        if(path==null||!seen.Add(path))continue;
                        string title=Path.GetFileNameWithoutExtension(path);
                        try{var product=FileVersionInfo.GetVersionInfo(path).ProductName;if(!string.IsNullOrWhiteSpace(product)&&product.Length<=256)title=product;}
                        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){}
                        found.Add(new(title,path));
                    }
                    catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or SecurityException){}
                }
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or SecurityException){}
        }
        return found.DistinctBy(a=>a.Target,StringComparer.OrdinalIgnoreCase).ToArray();
    }
    internal static string? Executable(string? value)
    {
        if(string.IsNullOrWhiteSpace(value)||value.Length>32768)return null;
        var path=Environment.ExpandEnvironmentVariables(value.Trim());
        if(path.StartsWith('"')&&path.EndsWith('"'))path=path[1..^1];
        if(!MayDockLibraryIcons.Local(path)||!Path.GetExtension(path).Equals(".exe",StringComparison.OrdinalIgnoreCase))return null;
        try{return File.Exists(path)?Path.GetFullPath(path):null;}catch{return null;}
    }
}
