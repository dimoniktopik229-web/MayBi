using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace MayBi;

// Finds Everything.exe on this PC when the saved path is empty or points to nothing,
// for example after loading a settings copy on a new computer.
internal static class EverythingLocator
{
    internal static string Resolve(string current,IEnumerable<string?>? places=null)
    {
        if(File.Exists(current))return current;
        return (places??Places()).FirstOrDefault(path=>path!=null&&Path.GetFileName(path).Equals("Everything.exe",StringComparison.OrdinalIgnoreCase)&&File.Exists(path))??current;
    }

    // Installer entry, the usual folders, then a running copy (a portable one has no other trace).
    private static IEnumerable<string?> Places()
    {
        foreach(var hive in new[]{Registry.LocalMachine,Registry.CurrentUser})
            foreach(string root in new[]{@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Everything",@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Everything"})
                yield return Installed(hive,root);
        foreach(var folder in new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.LocalApplicationData})
            yield return Path.Combine(Environment.GetFolderPath(folder),"Everything","Everything.exe");
        foreach(var process in Process.GetProcessesByName("Everything"))
            using(process)yield return ExecutableOf(process);
    }

    private static string? Installed(RegistryKey hive,string subkey)
    {
        try
        {
            using var key=hive.OpenSubKey(subkey);
            return key?.GetValue("InstallLocation") is string folder&&folder.Length>0?Path.Combine(folder.Trim('"'),"Everything.exe"):null;
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException){return null;}
    }

    private static string? ExecutableOf(Process process)
    {
        try{return process.MainModule?.FileName;}
        catch(Exception error)when(error is System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException){return null;}
    }
}
