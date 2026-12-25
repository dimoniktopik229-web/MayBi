using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace MayBi;

internal static class Installer
{
    internal static string InstallDirectory=>InstallPaths.Current;
    internal static string ShortcutPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"MayBi.lnk");
    private const string UninstallKey=InstallPaths.RegistryKey;
    public static void Run(string[] args)
    {
        bool silent=args.Contains("--silent");
        if(silent)
        {
            try {string target=InstallPaths.FromArguments(args,InstallDirectory);Install(target,StartupArgument(args),SceneHostPackage(args),InstallPrerequisites.FromArguments(args),InstallSteps.Reporter(args));if(args.Contains("--launch"))Launch(target);}
            catch(Exception ex) {File.WriteAllText(Path.Combine(Path.GetDirectoryName(Environment.ProcessPath)!,"install-error.txt"),ex.ToString());Environment.ExitCode=1;}
            return;
        }
        var application=new Application();application.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("/MayBi;component/Theme.xaml",UriKind.Relative)});
        application.Run(CreateWindow(args));
    }
    internal static Window CreateWindow(string[] args)=>InstallerWindow.Create(args);
    private static bool? StartupArgument(string[] args)
    {
        int index=Array.IndexOf(args,"--start-with-windows");
        return index>=0 && index+1<args.Length && bool.TryParse(args[index+1],out bool value)?value:null;
    }
    // Writing under Program Files needs administrator rights. The elevated copy only installs; the app is opened afterwards by this normal-rights process.
    internal static void InstallElevated(string target,bool startWithWindows,string? sceneHostPackage,IReadOnlyCollection<string>? components=null,Action<int>? step=null)
    {
        var start=new ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=true,Verb="runas"};
        start.ArgumentList.Add("--silent");start.ArgumentList.Add("--install-dir");start.ArgumentList.Add(target);
        start.ArgumentList.Add("--start-with-windows");start.ArgumentList.Add(startWithWindows.ToString());
        if(sceneHostPackage!=null){start.ArgumentList.Add("--scene-host-dir");start.ArgumentList.Add(sceneHostPackage);}
        if(components?.Count>0){start.ArgumentList.Add(InstallPrerequisites.Argument);start.ArgumentList.Add(string.Join(',',components));}
        using var steps=step==null?null:new InstallSteps(step);
        if(steps!=null){start.ArgumentList.Add(InstallSteps.Argument);start.ArgumentList.Add(steps.Id);}
        try
        {
            using var elevated=Process.Start(start)??throw new IOException("Could not start the administrator installer.");
            // Windows answers only after the person pressed Yes.
            step?.Invoke(components?.Count>0?1:2);
            while(!elevated.WaitForExit(150))steps?.Read();
            if(elevated.ExitCode!=0)throw new IOException("Installation was not completed. Check install-error.txt next to the installer, or choose a folder you can write to.");
        }
        catch(System.ComponentModel.Win32Exception ex) when(ex.NativeErrorCode==1223){throw new IOException("Administrator approval is needed to install in this folder. Approve the Windows prompt, or choose another folder.");}
    }
    internal static string? SceneHostPackage(string[] args)
    {
        int index=Array.IndexOf(args,"--scene-host-dir");
        if(index<0)return null;
        if(index+1>=args.Length||args.Count(value=>value=="--scene-host-dir")!=1||
            !Path.IsPathFullyQualified(args[index+1])||args[index+1].StartsWith(@"\\",StringComparison.Ordinal))
            throw new IOException("--scene-host-dir needs one local package directory with a full drive path.");
        return args[index+1];
    }
    internal static void Launch(string folder,string? language=null)
    {
        var start=new ProcessStartInfo(Path.Combine(folder,"MayBi.exe")){UseShellExecute=true};
        // The language picked in setup becomes the app language (App handles --language on startup).
        if(language!=null){start.ArgumentList.Add("--language");start.ArgumentList.Add(language);}
        Process.Start(start)?.Dispose();
    }
    internal static void Install(string? directory=null,bool? startWithWindows=null,string? sceneHostPackage=null,IReadOnlyCollection<string>? components=null,Action<int>? step=null)
    {
        ValidateArchitecture(Environment.ProcessPath??throw new IOException("Installer executable is unavailable."));
        string previous=InstallDirectory;string target=InstallPaths.Validate(directory??previous);
        // Nothing is downloaded that was not chosen in setup; an update never asks and therefore never downloads.
        if(components?.Count>0){step?.Invoke(1);InstallPrerequisites.Ensure(components);}
        InstallPrerequisites.LogMissing();step?.Invoke(2);
        TrayCaptureBroker.StopForUpdate();
        foreach(string processName in new[]{"MayBi"})
        foreach(var process in Process.GetProcessesByName(processName))
        {
            using(process)
            {
                try {if(process.Id!=Environment.ProcessId && new[]{target,previous}.Any(folder=>new[]{"MayBi.exe"}.Any(name=>string.Equals(process.MainModule?.FileName,Path.Combine(folder,name),StringComparison.OrdinalIgnoreCase))))throw new IOException("Quit MayBi from the system tray before updating.");}
                catch(System.ComponentModel.Win32Exception) { }
                // A process that exits while it is being inspected is no longer running, so it cannot hold the files.
                catch(InvalidOperationException) { }
            }
        }
        Directory.CreateDirectory(target);
        string source=Environment.ProcessPath!;string executable=Path.Combine(target,"MayBi.exe");
        if(!Path.GetFileName(source).StartsWith("MayBi",StringComparison.OrdinalIgnoreCase))throw new IOException("Use MayBi-Setup.exe to install the app.");
        if(sceneHostPackage!=null)WallpaperSceneHost.Install(sceneHostPackage,target);
        else InstallBundledSceneHost(target);
        if(!string.Equals(source,executable,StringComparison.OrdinalIgnoreCase))
        {
            try{File.Copy(source,executable+".new",true);File.Move(executable+".new",executable,true);}
            // Hundreds of MB: a copy that could not replace MayBi.exe is not left behind.
            catch{try{File.Delete(executable+".new");}catch(IOException){}catch(UnauthorizedAccessException){}throw;}
        }
        ExplorerRoutingRegistration.MaintainAfterInstall(Path.Combine(previous,"MayBi.exe"),executable);
        RemoveRetiredHostFiles(target,source);
        File.WriteAllText(Path.Combine(target,"Uninstall.ps1"),Uninstaller);
        foreach(var name in new[]{"LICENSE","START-SHELL-APACHE-LICENSE.txt","EVERYTHING-ES-LICENSE.txt","LUCIDE-LICENSE.txt","FLUENT-ICONS-LICENSE.txt","CURSOR-SETS-LICENSES.txt","MANROPE-OFL.txt","INTER-OFL.txt","NAudio-LICENSE.txt","System.Speech-LICENSE.txt","DOTNET-LICENSE.txt","DOTNET-ThirdPartyNotices.txt","ROMAJI-ThirdPartyNotices.txt","LYRICS-LANGUAGE-LICENSE.txt","WINGET-INDEX-LICENSE.txt","ScreenRecorderLib-LICENSE.txt","QRCoder-LICENSE.txt","ZXing.Net-LICENSE.txt","WEBVIEW2-LICENSE.txt","WEBVIEW2-NOTICE.txt","FILES-SHELL-SELECTION-LICENSE.txt","FFmpeg-NOTICE.txt","STEAM-GAMES-IN-EXPLORER-LICENSE.txt","MACOS-MINIMIZE-ANIMATION-LICENSE.txt","FILE-OPERATION-STYLER-GPL-3.0.txt","WINDOWS-11-SETTINGS-STYLER-GPL-3.0.txt"})
        {
            using var license=typeof(Installer).Assembly.GetManifestResourceStream("MayBi."+name);
            if(license!=null){using var reader=new StreamReader(license);File.WriteAllText(Path.Combine(target,name),reader.ReadToEnd());}
        }
        // GPL components ship their corresponding source next to the license text.
        foreach (string sourceName in CorrespondingSourceArchives)
        {
            using var sourceArchive = typeof(Installer).Assembly.GetManifestResourceStream("MayBi." + sourceName);
            if (sourceArchive != null)
            {
                using var output = File.Create(Path.Combine(target, sourceName));
                sourceArchive.CopyTo(output);
            }
        }
        step?.Invoke(3);
        object? shell=null,shortcut=null;
        try
        {
            var type=Type.GetTypeFromProgID("WScript.Shell") ?? throw new IOException("The Windows shortcut service is unavailable.");
            shell=Activator.CreateInstance(type);dynamic dynamicShell=shell!;shortcut=dynamicShell.CreateShortcut(ShortcutPath);dynamic link=shortcut;
            link.TargetPath=executable;link.WorkingDirectory=target;link.Description="MayBi for Windows";link.IconLocation=executable+",0";link.Save();
            object uninstallLink=dynamicShell.CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Uninstall MayBi.lnk"));
            try{dynamic uninstall=uninstallLink;uninstall.TargetPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),@"WindowsPowerShell\v1.0\powershell.exe");uninstall.Arguments="-NoProfile -ExecutionPolicy Bypass -File \""+Path.Combine(target,"Uninstall.ps1")+"\"";uninstall.WorkingDirectory=target;uninstall.Description="Remove MayBi and optionally all downloaded speech models and personal data";uninstall.IconLocation=executable+",0";uninstall.Save();}
            finally{if(Marshal.IsComObject(uninstallLink))Marshal.FinalReleaseComObject(uninstallLink);}
        }
        finally {if(shortcut!=null)Marshal.FinalReleaseComObject(shortcut);if(shell!=null)Marshal.FinalReleaseComObject(shell);}
        using var key=Registry.CurrentUser.CreateSubKey(UninstallKey);
        key.SetValue("DisplayName","MayBi");key.SetValue("DisplayVersion",typeof(App).Assembly.GetName().Version!.ToString(3));key.SetValue("Publisher","MayBi");key.SetValue("InstallLocation",target);key.SetValue("DisplayIcon",executable);
        key.SetValue("UninstallString","powershell.exe -NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \""+Path.Combine(target,"Uninstall.ps1")+"\"");
        key.SetValue("QuietUninstallString","powershell.exe -NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \""+Path.Combine(target,"Uninstall.ps1")+"\" -Quiet -KeepData");
        key.SetValue("NoModify",1,RegistryValueKind.DWord);key.SetValue("NoRepair",1,RegistryValueKind.DWord);key.SetValue("EstimatedSize",(int)(new FileInfo(executable).Length/1024),RegistryValueKind.DWord);
        // On update, retain autostart preference while updating a prior executable path to the installed copy.
        var startupSettings=HasSavedPreferences?new Store().Load<Settings>("settings"):FactoryDefaults.Create();StartupService.Reconcile(startupSettings);
        bool startupEnabled=startWithWindows??(startupSettings.AutoStart || !HasSavedPreferences && FactoryDefaults.Create().AutoStart);
        StartupService.ApplyWithRollback(startupEnabled,startupSettings.StartupMode,()=>{});
        if (!string.Equals(previous, target, StringComparison.OrdinalIgnoreCase))
        {
            LocalMediaRegistration.MaintainAfterInstall(Path.Combine(previous, "MayBi.exe"), executable);
            RemovePreviousFiles(previous,source);
        }
    }
    internal const string SceneHostErrorFile="SceneHost-install-error.txt";
    // The scene engine is optional: if its files are in use or damaged, MayBi still installs and keeps the old engine.
    private static void InstallBundledSceneHost(string target)
    {
        string report=Path.Combine(target,SceneHostErrorFile);
        try
        {
            using var payload=typeof(Installer).Assembly.GetManifestResourceStream(WallpaperSceneHost.PayloadResource);
            if(payload==null)return;
            StopSceneHosts(target);
            WallpaperSceneHost.InstallBundled(payload,target);
            if(File.Exists(report))File.Delete(report);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or BadImageFormatException)
        {
            try{File.WriteAllText(report,ex.ToString());}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    // Scene companions left from a closed MayBi still hold their DLLs; only those inside this installation are stopped.
    private static void StopSceneHosts(string target)
    {
        string component=Path.Combine(target,WallpaperSceneHost.DirectoryName)+Path.DirectorySeparatorChar;
        foreach(var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(WallpaperSceneHost.Executable)))
        {
            using(process)
            {
                try{if(process.MainModule?.FileName is string path&&path.StartsWith(component,StringComparison.OrdinalIgnoreCase)){process.Kill();process.WaitForExit(5000);}}
                catch(System.ComponentModel.Win32Exception){}
                catch(InvalidOperationException){}
            }
        }
    }
    private static readonly string[] CorrespondingSourceArchives={"MayBi.FileOperationPreview-1.5.0-source.zip","MayBi.NativeSettingsStyler-1.2.1-source.zip"};
    // Only migration cleanup: the application no longer contains a separate renderer/worker.
    internal static readonly string[] RetiredHostFiles={"MayBi.UI.exe","MayBi.Core.exe","MayBi.ico","NATIVE-ThirdPartyNotices.txt","RUST-Library-COPYRIGHT.html"};
    internal static void RemoveRetiredHostFiles(string folder,string source)
    {
        foreach(string name in RetiredHostFiles)
        {string path=Path.Combine(folder,name);if(!string.Equals(path,source,StringComparison.OrdinalIgnoreCase)&&File.Exists(path))File.Delete(path);}
    }
    private static void RemovePreviousFiles(string folder,string source)
    {
        RemoveRetiredHostFiles(folder,source);
        // Moving an installation removes only shipped files, never unrelated files.
        foreach(string name in new[]{"MayBi.exe","Uninstall.ps1","MayBi.FileOperationPreview-1.5.0-source.zip","MayBi.NativeSettingsStyler-1.2.1-source.zip","LICENSE","START-SHELL-APACHE-LICENSE.txt","EVERYTHING-ES-LICENSE.txt","LUCIDE-LICENSE.txt","FLUENT-ICONS-LICENSE.txt","CURSOR-SETS-LICENSES.txt","MANROPE-OFL.txt","INTER-OFL.txt","NAudio-LICENSE.txt","System.Speech-LICENSE.txt","DOTNET-LICENSE.txt","DOTNET-ThirdPartyNotices.txt","ROMAJI-ThirdPartyNotices.txt","LYRICS-LANGUAGE-LICENSE.txt","WINGET-INDEX-LICENSE.txt","ScreenRecorderLib-LICENSE.txt","QRCoder-LICENSE.txt","ZXing.Net-LICENSE.txt","WEBVIEW2-LICENSE.txt","WEBVIEW2-NOTICE.txt","FILES-SHELL-SELECTION-LICENSE.txt","FFmpeg-NOTICE.txt","STEAM-GAMES-IN-EXPLORER-LICENSE.txt","MACOS-MINIMIZE-ANIMATION-LICENSE.txt","FILE-OPERATION-STYLER-GPL-3.0.txt","WINDOWS-11-SETTINGS-STYLER-GPL-3.0.txt"})
        {
            string path=Path.Combine(folder,name);if(string.Equals(path,source,StringComparison.OrdinalIgnoreCase))continue;
            try{if(File.Exists(path))File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        try{if(Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    private static void ValidateArchitecture(string source)
    {
        var process=RuntimeInformation.ProcessArchitecture;var system=RuntimeInformation.OSArchitecture;
        if(process is not (Architecture.X64 or Architecture.Arm64) || system is not (Architecture.X64 or Architecture.Arm64) || process==Architecture.Arm64 && system!=Architecture.Arm64)
            throw new PlatformNotSupportedException("Use the MayBi setup matching your Windows architecture (x64 or ARM64).");
        string name=Path.GetFileName(source);
        foreach(string rid in new[]{"win-x64","win-arm64"})
            if(name.Contains(rid,StringComparison.OrdinalIgnoreCase) && rid!=RuntimePlatform.Rid)throw new IOException("The setup filename does not match its executable architecture. Download the correct official setup.");
        using var stream=File.OpenRead(source);using var reader=new BinaryReader(stream);
        if(stream.Length<64 || reader.ReadUInt16()!=0x5A4D)throw new IOException("Invalid setup executable.");
        stream.Position=0x3C;int offset=reader.ReadInt32();
        if(offset<64 || offset>stream.Length-6)throw new IOException("Invalid setup executable header.");
        stream.Position=offset;
        if(reader.ReadUInt32()!=0x00004550 || reader.ReadUInt16()!=RuntimePlatform.PeMachine)throw new IOException("Setup architecture verification failed. Download the correct official setup.");
    }
    internal static string Uninstaller
    {
        get
        {
            using var stream=typeof(Installer).Assembly.GetManifestResourceStream("MayBi.Uninstall.ps1")??throw new IOException("The bundled uninstaller is missing.");
            using var reader=new StreamReader(stream);return reader.ReadToEnd();
        }
    }
    internal static bool HasSavedPreferences=>File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MayBi","settings.json"));
    internal static void OpenUninstaller()
    {
        if(!OfficialUpdates.IsInstalled(Environment.ProcessPath!))throw new IOException("This is a portable copy. Remove its folder, or use Windows Installed apps for the installed copy.");
        string script=Path.Combine(InstallDirectory,"Uninstall.ps1");
        InstallPaths.Validate(InstallDirectory);
        if(!File.Exists(script) || (File.GetAttributes(script)&FileAttributes.ReparsePoint)!=0)throw new IOException("Run the latest installer to repair the uninstall entry.");
        _=Process.Start(new ProcessStartInfo("powershell.exe"){UseShellExecute=false,CreateNoWindow=true,ArgumentList={"-NoProfile","-ExecutionPolicy","Bypass","-File",script}})??throw new IOException("Could not open the uninstaller.");
    }
}
