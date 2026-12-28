using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace MayBi;

internal sealed class WindowsStartupRegistration : IStartupRegistration
{
    private const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ConsentKey=@"Software\MayBi\Startup";
    private const string LinkDescription="MayBi startup shortcut";
    private readonly string executable;
    private string LinkPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"MayBi.lnk");
    internal WindowsStartupRegistration(string executable){this.executable=executable;}
    private sealed record Snapshot(object? Run,RegistryValueKind Kind,byte[]? Link,object? Consent,RegistryValueKind ConsentKind);
    public object Capture()
    {
        using var run=Registry.CurrentUser.OpenSubKey(RunKey);using var consent=Registry.CurrentUser.OpenSubKey(ConsentKey);
        object? value=run?.GetValue("MayBi",null,RegistryValueOptions.DoNotExpandEnvironmentNames);
        object? opt=consent?.GetValue("Enabled",null,RegistryValueOptions.DoNotExpandEnvironmentNames);
        return new Snapshot(value,value==null?RegistryValueKind.None:run!.GetValueKind("MayBi"),File.Exists(LinkPath)?File.ReadAllBytes(LinkPath):null,opt,opt==null?RegistryValueKind.None:consent!.GetValueKind("Enabled"));
    }
    internal static bool OwnsCommand(object? command)
    {
        if(command is not string text || text.Length<=14 || !text.StartsWith('"') || !text.EndsWith("\" --background",StringComparison.Ordinal))return false;
        string path=text[1..^14];
        return Path.IsPathFullyQualified(path) && !path.Contains('"') && string.Equals(Path.GetFileName(path),"MayBi.exe",StringComparison.OrdinalIgnoreCase);
    }
    internal bool RegistryEnabled(){using var key=Registry.CurrentUser.OpenSubKey(RunKey);return OwnsCommand(key?.GetValue("MayBi"));}
    private bool OwnsLink()
    {
        if(!File.Exists(LinkPath))return false;
        object? shell=null,link=null;
        try{shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!);link=((dynamic)shell!).CreateShortcut(LinkPath);return (string)((dynamic)link).Description==LinkDescription && (string)((dynamic)link).Arguments=="--background" && string.Equals(Path.GetFileName((string)((dynamic)link).TargetPath),"MayBi.exe",StringComparison.OrdinalIgnoreCase);}
        finally{Release(link);Release(shell);}
    }
    internal (bool Enabled,string Mode) Detect(string savedMode)
    {
        using var key=Registry.CurrentUser.OpenSubKey(ConsentKey);
        if(key?.GetValue("Enabled") is int value && value==1)return(true,"Service");
        if(OwnsLink())return(true,"StartupFolder");
        if(RegistryEnabled())return(true,"Registry");
        return(false,StartupTransition.Normalize(savedMode));
    }
    public void Validate(bool enabled,string mode)
    {
        using var run=Registry.CurrentUser.OpenSubKey(RunKey);
        var value=run?.GetValue("MayBi");
        if(enabled && mode=="Registry" && value!=null && !OwnsCommand(value))throw new IOException("The MayBi startup registry entry belongs to another application.");
        bool ownedLink=OwnsLink();
        if(enabled && mode=="StartupFolder" && File.Exists(LinkPath) && !ownedLink)throw new IOException("The MayBi startup shortcut belongs to another application.");
        if(enabled && mode=="Service")EnsureServiceInstalled();
    }
    public void Change(bool enabled,string mode)
    {
        Validate(enabled,mode);
        using var run=Registry.CurrentUser.CreateSubKey(RunKey);
        var value=run.GetValue("MayBi");
        bool ownedLink=OwnsLink();
        if(OwnsCommand(value))run.DeleteValue("MayBi",false);
        if(ownedLink)File.Delete(LinkPath);
        using var consent=Registry.CurrentUser.CreateSubKey(ConsentKey);consent.DeleteValue("Enabled",false);
        if(!enabled)return;
        if(mode=="Registry")run.SetValue("MayBi","\""+executable+"\" --background");
        else if(mode=="Service")consent.SetValue("Enabled",1,RegistryValueKind.DWord);
        else
        {
            object? shell=null,link=null;
            try{Directory.CreateDirectory(Path.GetDirectoryName(LinkPath)!);shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!);link=((dynamic)shell!).CreateShortcut(LinkPath);dynamic shortcut=link;shortcut.TargetPath=executable;shortcut.Arguments="--background";shortcut.WorkingDirectory=Path.GetDirectoryName(executable);shortcut.Description=LinkDescription;shortcut.Save();}
            finally{Release(link);Release(shell);}
        }
    }
    internal static StartupServiceState ReadServiceState()
    {
        try
        {
            using var identity=System.Security.Principal.WindowsIdentity.GetCurrent();
            using var registration=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\MayBiStartup");
            if(registration==null)return StartupServiceState.Missing;
            using var service=registration.OpenSubKey("Parameters");
            if(service?.GetValue("Owner") as string!="MayBiStartup.v1")return StartupServiceState.DifferentOwner;
            if(service.GetValue("UserSid") as string!=identity.User?.Value)return StartupServiceState.DifferentUser;
            using var controller=new System.ServiceProcess.ServiceController("MayBiStartup");
            return controller.Status==System.ServiceProcess.ServiceControllerStatus.Running?StartupServiceState.Ready:StartupServiceState.Stopped;
        }
        catch(Exception error) when(error is UnauthorizedAccessException or System.Security.SecurityException || error is System.ComponentModel.Win32Exception{NativeErrorCode:5} || error.InnerException is System.ComponentModel.Win32Exception{NativeErrorCode:5})
        {return StartupServiceState.AccessDenied;}
        catch(Exception error) when(error is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {return StartupServiceState.Unavailable;}
    }
    private static void EnsureServiceInstalled()
    {
        var state=ReadServiceState();
        if(state!=StartupServiceState.Ready)throw new StartupServiceUnavailableException(state);
    }
    public void Restore(object snapshot)
    {
        var previous=(Snapshot)snapshot;
        using var run=Registry.CurrentUser.CreateSubKey(RunKey);if(previous.Run==null)run.DeleteValue("MayBi",false);else run.SetValue("MayBi",previous.Run,previous.Kind);
        if(previous.Link==null){if(File.Exists(LinkPath))File.Delete(LinkPath);}else File.WriteAllBytes(LinkPath,previous.Link);
        using var consent=Registry.CurrentUser.CreateSubKey(ConsentKey);if(previous.Consent==null)consent.DeleteValue("Enabled",false);else consent.SetValue("Enabled",previous.Consent,previous.ConsentKind);
    }
    private static void Release(object? value){if(value!=null && Marshal.IsComObject(value))Marshal.FinalReleaseComObject(value);}
}
