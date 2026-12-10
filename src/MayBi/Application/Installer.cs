using System;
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
            try {string target=InstallPaths.FromArguments(args,InstallDirectory);Install(target,StartupArgument(args),SceneHostPackage(args));if(args.Contains("--launch"))Launch(target);}
            catch(Exception ex) {File.WriteAllText(Path.Combine(Path.GetDirectoryName(Environment.ProcessPath)!,"install-error.txt"),ex.ToString());Environment.ExitCode=1;}
            return;
        }
        var application=new Application();application.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("/MayBi;component/Theme.xaml",UriKind.Relative)});
        application.Run(CreateWindow(args));
    }
    internal static Window CreateWindow(string[] args)
    {
        var window=new Window{Title=Localization.Text("Install MayBi · ")+RuntimePlatform.Rid,Width=620,Height=535,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterScreen};
        window.Icon=System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Assets/island.ico"));window.SourceInitialized+=(_,_)=>Native.DarkTitleBar(window);
        var panel=new StackPanel{Margin=new(36)};panel.Children.Add(UI.Text(Localization.Text("MayBi"),36,UI.Brush("#B4F272")));panel.Children.Add(UI.Text(Localization.Text("A little space. More possibilities."),15,UI.Muted));
        panel.Children.Add(new Border{Height=26});panel.Children.Add(UI.Text(Localization.Text("Music, focus, and your everyday tools — always close.\n\nInstalls for this Windows user only. Choose your folder and startup preference below."),14));
        var folderLabel=UI.Text(Localization.Text("Install folder"),12,UI.Muted);folderLabel.Margin=new(0,20,0,6);panel.Children.Add(folderLabel);
        // New installs go to Program Files; an older per-user location is only kept by silent updates, which use InstallDirectory.
        string suggested=InstallPaths.Default;
        var folder=new TextBox{Text=InstallPaths.FromArguments(args,suggested),MinHeight=36,VerticalContentAlignment=VerticalAlignment.Center};UI.LocalizedName(folder,"Installation folder");
        var row=new DockPanel{Margin=new(0,0,0,6)};
        var browse=UI.CaptionButton("Browse…",()=>
        {
            var picker=new OpenFolderDialog{Title=Localization.Text("Choose where to install MayBi")};
            if(picker.ShowDialog(window)==true)folder.Text=string.Equals(Path.GetFileName(picker.FolderName),"MayBi",StringComparison.OrdinalIgnoreCase)?picker.FolderName:Path.Combine(picker.FolderName,"MayBi");
        });DockPanel.SetDock(browse,Dock.Right);row.Children.Add(browse);row.Children.Add(folder);panel.Children.Add(row);
        var state=UI.Text(Localization.Text("Choose a location you can write to. Your personal settings are kept separately."),11,UI.Muted);state.Margin=new(0,0,0,12);panel.Children.Add(state);
        var startupChoice=new CheckBox{Content=Localization.Text("Start MayBi with Windows"),IsChecked=HasSavedPreferences?StartupService.Enabled():FactoryDefaults.Create().AutoStart,Margin=new(0,0,0,8)};panel.Children.Add(startupChoice);
        var launch=new CheckBox{Content=Localization.Text("Open MayBi after installation"),IsChecked=true};panel.Children.Add(launch);
        var button=UI.CaptionButton("Install MayBi",()=>{},true);button.Click+=async (_,_)=>
        {
            button.IsEnabled=false;
            try
            {
                string target=InstallPaths.Validate(folder.Text.Trim());bool startup=startupChoice.IsChecked==true;string? scene=SceneHostPackage(args);
                if(InstallPaths.NeedsElevation(target))
                {
                    // The Windows approval prompt can open behind this window, so say what is happening and keep the window responsive.
                    state.Text=Localization.Text("Waiting for Windows administrator approval… Look for the shield icon on the taskbar, then press Yes.");
                    window.Activate();
                    await System.Threading.Tasks.Task.Run(()=>InstallElevated(target,startup,scene));
                }
                else
                {
                    state.Text=Localization.Text("Checking the Windows components MayBi needs…");
                    await System.Threading.Tasks.Task.Run(()=>InstallPrerequisites.Ensure());
                    state.Text=Localization.Text("Installing MayBi…");
                    Install(target,startup,scene);
                }
                state.Text=Localization.Text("Installed. Opening MayBi…");
                if(launch.IsChecked==true)Launch(target);window.Close();}
            catch(Exception ex) {state.Text=Localization.Text("Installation failed: ")+ex.Message;button.IsEnabled=true;}
        };panel.Children.Add(button);window.Content=panel;return window;
    }
    private static bool? StartupArgument(string[] args)
    {
        int index=Array.IndexOf(args,"--start-with-windows");
        return index>=0 && index+1<args.Length && bool.TryParse(args[index+1],out bool value)?value:null;
    }
    // Writing under Program Files needs administrator rights. The elevated copy only installs; the app is opened afterwards by this normal-rights process.
    private static void InstallElevated(string target,bool startWithWindows,string? sceneHostPackage)
    {
        var start=new ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=true,Verb="runas"};
        start.ArgumentList.Add("--silent");start.ArgumentList.Add("--install-dir");start.ArgumentList.Add(target);
        start.ArgumentList.Add("--start-with-windows");start.ArgumentList.Add(startWithWindows.ToString());
        if(sceneHostPackage!=null){start.ArgumentList.Add("--scene-host-dir");start.ArgumentList.Add(sceneHostPackage);}
        try
        {
            using var elevated=Process.Start(start)??throw new IOException("Could not start the administrator installer.");
            elevated.WaitForExit();
            if(elevated.ExitCode!=0)throw new IOException("Installation was not completed. Check install-error.txt next to the installer, or choose a folder you can write to.");
        }
        catch(System.ComponentModel.Win32Exception ex) when(ex.NativeErrorCode==1223){throw new IOException("Administrator approval is needed to install in this folder. Approve the Windows prompt, or choose another folder.");}
    }
    private static string? SceneHostPackage(string[] args)
    {
        int index=Array.IndexOf(args,"--scene-host-dir");
        if(index<0)return null;
        if(index+1>=args.Length||args.Count(value=>value=="--scene-host-dir")!=1||
            !Path.IsPathFullyQualified(args[index+1])||args[index+1].StartsWith(@"\\",StringComparison.Ordinal))
            throw new IOException("--scene-host-dir needs one local package directory with a full drive path.");
        return args[index+1];
    }
    private static void Launch(string folder)=>Process.Start(new ProcessStartInfo(Path.Combine(folder,"MayBi.exe")){UseShellExecute=true});
    internal static void Install(string? directory=null,bool? startWithWindows=null,string? sceneHostPackage=null)
    {
        ValidateArchitecture(Environment.ProcessPath??throw new IOException("Installer executable is unavailable."));
        string previous=InstallDirectory;string target=InstallPaths.Validate(directory??previous);
        // An elevated install (Program Files, or an update approved with UAC) also adds missing runtimes.
        if(InstallPaths.IsAdministrator)InstallPrerequisites.Ensure();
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
        if(!string.Equals(source,executable,StringComparison.OrdinalIgnoreCase))
        {
            File.Copy(source,executable+".new",true);File.Move(executable+".new",executable,true);
        }
        ExplorerRoutingRegistration.MaintainAfterInstall(Path.Combine(previous,"MayBi.exe"),executable);
        RemoveRetiredHostFiles(target,source);
        File.WriteAllText(Path.Combine(target,"Uninstall.ps1"),Uninstaller);
        foreach(var name in new[]{"LICENSE","START-SHELL-APACHE-LICENSE.txt","EVERYTHING-ES-LICENSE.txt","LUCIDE-LICENSE.txt","MANROPE-OFL.txt","NAudio-LICENSE.txt","System.Speech-LICENSE.txt","DOTNET-LICENSE.txt","DOTNET-ThirdPartyNotices.txt","ROMAJI-ThirdPartyNotices.txt","LYRICS-LANGUAGE-LICENSE.txt","WINGET-INDEX-LICENSE.txt","ScreenRecorderLib-LICENSE.txt","QRCoder-LICENSE.txt","ZXing.Net-LICENSE.txt","WEBVIEW2-LICENSE.txt","WEBVIEW2-NOTICE.txt","FILES-SHELL-SELECTION-LICENSE.txt","FFmpeg-NOTICE.txt","STEAM-GAMES-IN-EXPLORER-LICENSE.txt","MACOS-MINIMIZE-ANIMATION-LICENSE.txt","FILE-OPERATION-STYLER-GPL-3.0.txt"})
        {
            using var license=typeof(Installer).Assembly.GetManifestResourceStream("MayBi."+name);
            if(license!=null){using var reader=new StreamReader(license);File.WriteAllText(Path.Combine(target,name),reader.ReadToEnd());}
        }
        const string previewSourceName = "MayBi.FileOperationPreview-1.5.0-source.zip";
        using (var sourceArchive = typeof(Installer).Assembly.GetManifestResourceStream("MayBi." + previewSourceName))
        {
            if (sourceArchive != null)
            {
                using var output = File.Create(Path.Combine(target, previewSourceName));
                sourceArchive.CopyTo(output);
            }
        }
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
        foreach(string name in new[]{"MayBi.exe","Uninstall.ps1","MayBi.FileOperationPreview-1.5.0-source.zip","LICENSE","START-SHELL-APACHE-LICENSE.txt","EVERYTHING-ES-LICENSE.txt","LUCIDE-LICENSE.txt","MANROPE-OFL.txt","NAudio-LICENSE.txt","System.Speech-LICENSE.txt","DOTNET-LICENSE.txt","DOTNET-ThirdPartyNotices.txt","ROMAJI-ThirdPartyNotices.txt","LYRICS-LANGUAGE-LICENSE.txt","WINGET-INDEX-LICENSE.txt","ScreenRecorderLib-LICENSE.txt","QRCoder-LICENSE.txt","ZXing.Net-LICENSE.txt","WEBVIEW2-LICENSE.txt","WEBVIEW2-NOTICE.txt","FILES-SHELL-SELECTION-LICENSE.txt","FFmpeg-NOTICE.txt","STEAM-GAMES-IN-EXPLORER-LICENSE.txt","MACOS-MINIMIZE-ANIMATION-LICENSE.txt","FILE-OPERATION-STYLER-GPL-3.0.txt"})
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
