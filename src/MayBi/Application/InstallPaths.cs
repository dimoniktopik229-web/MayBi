using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace MayBi;

internal static class InstallPaths
{
    internal const string RegistryKey=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\MayBi";
    internal static string Default=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"MayBi");
    internal static bool IsAdministrator
    {
        get
        {
            using var identity=System.Security.Principal.WindowsIdentity.GetCurrent();
            return new System.Security.Principal.WindowsPrincipal(identity).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
    }
    // True when the current (non-elevated) process cannot write to the folder, for example under Program Files.
    internal static bool NeedsElevation(string target)
    {
        if(IsAdministrator)return false;
        try
        {
            string? folder=Path.GetFullPath(target);
            while(folder!=null && !Directory.Exists(folder))folder=Path.GetDirectoryName(folder);
            if(folder==null)return true;
            using(File.Create(Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp"),1,FileOptions.DeleteOnClose)){}
            return false;
        }
        catch(UnauthorizedAccessException){return true;}
        catch(IOException){return false;}
    }
    internal static string Current=>Registered??Default;
    internal static string? Registered
    {
        get
        {
            using var key=Registry.CurrentUser.OpenSubKey(RegistryKey);
            if(key?.GetValue("InstallLocation") is string path)
                try{return Validate(path);}catch(IOException){}catch(ArgumentException){}
            return null;
        }
    }
    internal static string Validate(string path)
    {
        if(string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || path.StartsWith(@"\\",StringComparison.Ordinal))throw new IOException("Choose a local folder with a full drive path.");
        string full=Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if(!string.Equals(Path.GetFileName(full),"MayBi",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose a dedicated MayBi folder, such as D:\\Apps\\MayBi.");
        for(var directory=new DirectoryInfo(full);directory!=null;directory=directory.Parent)
            if(directory.Exists && (directory.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Choose a folder outside symbolic links or junctions.");
        if(string.Equals(full,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MayBi"),StringComparison.OrdinalIgnoreCase))throw new IOException("This folder holds your personal data. Choose a different installation folder.");
        return full;
    }
    internal static string FromArguments(string[] args,string fallback)
    {
        int index=Array.IndexOf(args,"--install-dir");
        if(index<0)return Validate(fallback);
        if(index+1>=args.Length || args.Count(a=>a=="--install-dir")!=1)throw new IOException("--install-dir needs one installation folder.");
        return Validate(args[index+1]);
    }
    internal static bool OwnsExecutable(string path)
    {
        string full=Path.GetFullPath(path);
        return string.Equals(full,Path.Combine(Current,"MayBi.exe"),StringComparison.OrdinalIgnoreCase);
    }
}
