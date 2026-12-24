using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;

namespace MayBi;
internal static class NetworkCounterSetup
{
    internal const string SetupSwitch="--network-counter-setup",RemoveSwitch="--network-counter-remove",Resource="MayBi.NetworkCounterWorker",LockScreenResource="MayBi.LockScreen.Native";
    internal static bool Supported=>RuntimeInformation.OSArchitecture==Architecture.X64&&Assembly.GetExecutingAssembly().GetManifestResourceInfo(Resource)!=null;
    // Run by the uninstaller: the setup role only accepts MayBi itself as its parent.
    internal const string UninstallSwitch="--remove-service";
    internal static async Task<int> RemoveForUninstall(Func<bool> installed,Func<Task<NetworkCounterSetupResult>> remove)
        =>!installed()||(await remove().ConfigureAwait(false)).Success?0:1;
    internal static bool TryHandle(string[] args,out int result)
    {
        result=2;
        if(args is [UninstallSwitch])
        {
            result=RemoveForUninstall(()=>NetworkCounterService.Inspect().Installed||NetworkCounterScheduler.Inspect(),()=>Request(true)).GetAwaiter().GetResult();
            return true;
        }bool role=Array.Exists(args,value=>value.StartsWith(SetupSwitch,StringComparison.OrdinalIgnoreCase)||value.StartsWith(RemoveSwitch,StringComparison.OrdinalIgnoreCase)||value.StartsWith(NetworkCounterProtection.ProtectedSwitch,StringComparison.OrdinalIgnoreCase)||value.StartsWith(NetworkCounterServiceHost.Switch,StringComparison.OrdinalIgnoreCase));
        if(!role)return false;
        if(args.Length!=4||args[0] is not (SetupSwitch or RemoveSwitch)||!NetworkCounterWorker.TryParse(args,args[0],out var parent)||!NetworkCounterWorker.TrustedSetupParent(parent,out string client,out string sid))return true;
        try{if(args[0]==SetupSwitch){if(!Supported){result=3;return true;}Install(client,sid);}else Remove(sid);result=0;}
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or InvalidOperationException or COMException or System.Security.SecurityException or ArgumentException or System.ComponentModel.Win32Exception){result=3;}
        return true;
    }
    internal static async Task<NetworkCounterSetupResult> Request(bool remove,Func<ProcessStartInfo,Process?>? launcher=null)
    {
        if(!remove&&!Supported)return new(false,"Automatic traffic counting is unavailable in this build.");
        try
        {
            using var own=Process.GetCurrentProcess();string nonce=Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
            var info=NetworkCounterAccess.LaunchRequest(Environment.ProcessPath??throw new InvalidOperationException(),own.Id,own.StartTime.ToUniversalTime().Ticks,nonce);
            info.ArgumentList[0]=remove?RemoveSwitch:SetupSwitch;
            var started=await Task.Run(()=>NetworkCounterAccess.TryLaunch(info,launcher??Process.Start,out var process,out var failure)?(Process:process,Failure:""):(Process:(Process?)null,Failure:failure));
            if(started.Process==null)return new(false,started.Failure);
            using var process=started.Process;
            // The setup runs elevated, so this unelevated client cannot safely kill it mid-install; report the timeout instead of a false verdict.
            try{await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(45));}
            catch(TimeoutException){return new(false,"Automatic traffic counting setup is taking longer than expected and may still be finishing. Reopen this page in a minute to check its status.");}
            var service=await Task.Run(NetworkCounterService.Inspect);
            bool installed=service.Installed||await Task.Run(NetworkCounterScheduler.Inspect);
            bool success=process.ExitCode==0&&(remove?!installed:service.Installed&&service.Running);
            return new(success,success?(remove?"MayBi service was removed.":"MayBi service is running."):"MayBi service setup was not verified. Existing settings were preserved.");
        }
        catch(Exception error)when(error is InvalidOperationException or System.ComponentModel.Win32Exception or TimeoutException or UnauthorizedAccessException)
        {return new(false,"Automatic traffic counting setup was not verified. Existing settings were preserved.");}
    }
    // True when this MayBi carries a newer service or lock screen host than the one installed,
    // so Settings offers "Update MayBi service".
    // Settings and the network widget ask every few seconds, and the payloads are
    // tens of MB, so the answer is kept until an installed file changes.
    private static readonly object payloadGate=new();
    private static string? payloadStamp;
    private static bool payloadOutdated;
    internal static bool PayloadOutdated()
    {
        try
        {
            string stamp=Stamp(NetworkCounterProtection.WorkerPath)+"|"+Stamp(LockScreenInjector.DllPath);
            lock(payloadGate)if(payloadStamp==stamp)return payloadOutdated;
            bool outdated=Differs(Resource,NetworkCounterProtection.WorkerPath)||Differs(LockScreenResource,LockScreenInjector.DllPath);
            lock(payloadGate){payloadStamp=stamp;payloadOutdated=outdated;}
            return outdated;
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException){return false;}
    }
    private static string Stamp(string path)
    {
        var info=new FileInfo(path);
        return info.Exists?info.Length+":"+info.LastWriteTimeUtc.Ticks:"-";
    }
    private static bool Differs(string resource,string path)
    {
        using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource);
        if(stream==null)return false;
        if(!File.Exists(path))return true;
        using var file=File.OpenRead(path);
        if(file.Length!=stream.Length)return true;
        return !System.Security.Cryptography.SHA256.HashData(stream).AsSpan().SequenceEqual(System.Security.Cryptography.SHA256.HashData(file));
    }
    private static void Install(string client,string sid)
    {
        string root=NetworkCounterProtection.DirectoryPath,parent=Path.GetDirectoryName(root)!;
        if(!NetworkCounterProtection.SafePath(Path.GetDirectoryName(parent)!,true,false))throw new InvalidOperationException("Program Files permissions are not protected.");
        if(Directory.Exists(parent)&&!NetworkCounterProtection.SafePath(parent,true))throw new InvalidOperationException("MayBi parent directory is not protected.");
        if(!Directory.Exists(parent))new DirectoryInfo(parent).Create(DirectoryAcl(sid));
        if(Directory.Exists(root)&&!NetworkCounterProtection.SafePath(root,true))throw new InvalidOperationException("Counter directory is not protected.");
        if(!Directory.Exists(root))new DirectoryInfo(root).Create(DirectoryAcl(sid));
        if(File.Exists(NetworkCounterProtection.ConfigurationPath)&&(!NetworkCounterProtection.TryRead(out var existing)||existing?.UserSid!=sid))throw new InvalidOperationException("Another account owns this setup.");
        using var payload=Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource)??throw new InvalidOperationException("Worker payload is missing.");
        if(payload.Length<=0||payload.Length>64*1024*1024)throw new InvalidOperationException("Worker payload size is invalid.");
        // MayBi's lock screen host (loaded into LogonUI.exe by the service) ships with it when this build has it.
        byte[]? lockHost=null;
        using(var lockStream=Assembly.GetExecutingAssembly().GetManifestResourceStream(LockScreenResource))
        {
            if(lockStream!=null&&lockStream.Length>0&&lockStream.Length<=64*1024*1024){using var lockBytes=new MemoryStream();lockStream.CopyTo(lockBytes);lockHost=lockBytes.ToArray();}
        }
        var paths=new[]{NetworkCounterProtection.WorkerPath,NetworkCounterProtection.ConfigurationPath,NetworkCounterProtection.NoticesPath,LockScreenInjector.DllPath};
        var backup=new byte[]?[paths.Length];for(int index=0;index<paths.Length;index++){if(File.Exists(paths[index])){if(!NetworkCounterProtection.SafePath(paths[index],false))throw new InvalidOperationException("Counter file is not protected.");backup[index]=File.ReadAllBytes(paths[index]);}}
        NetworkCounterService.Migrate(()=>NetworkCounterScheduler.Stop(sid),()=>
        {
            using var bytes=new MemoryStream();payload.CopyTo(bytes);WriteFixed(paths[0],bytes.ToArray(),sid);
            WriteFixed(paths[1],Encoding.UTF8.GetBytes(NetworkCounterProtection.Serialize(new(NetworkCounterProtection.Version,sid,Path.GetFullPath(client)))),sid);
            string notices="MayBi service. Enables TCP EStats collection in Windows session 0.\n";
            foreach(string name in new[]{"MayBi.LICENSE","MayBi.DOTNET-LICENSE.txt","MayBi.DOTNET-ThirdPartyNotices.txt"})
            {using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name);if(stream!=null){using var reader=new StreamReader(stream);notices+="\n"+reader.ReadToEnd();}}
            WriteFixed(paths[2],Encoding.UTF8.GetBytes(notices),sid);
            if(lockHost!=null)WriteFixed(paths[3],lockHost,sid);
            if(!NetworkCounterProtection.TryRead(out _))throw new InvalidOperationException("Protected files could not be verified.");
        },()=>
        {
            for(int index=0;index<paths.Length;index++){if(backup[index]!=null)WriteFixed(paths[index],backup[index]!,sid);else if(File.Exists(paths[index]))SharingRetry(()=>File.Delete(paths[index]));}
        },()=>NetworkCounterScheduler.Remove(sid));
    }
    private static void Remove(string sid)
    {
        if(NetworkCounterProtection.TryRead(out var configuration)&&configuration?.UserSid!=sid)throw new InvalidOperationException("Another account owns this setup.");
        NetworkCounterService.Remove();
        NetworkCounterScheduler.Remove(sid);
        if(Directory.Exists(NetworkCounterProtection.DirectoryPath)&&(!NetworkCounterProtection.SafePath(NetworkCounterProtection.DirectoryPath,true)||!NetworkCounterProtection.SafePath(Path.GetDirectoryName(NetworkCounterProtection.DirectoryPath)!,true)))throw new InvalidOperationException("Refusing files below an unprotected counter directory.");
        foreach(string path in new[]{NetworkCounterProtection.WorkerPath,NetworkCounterProtection.ConfigurationPath,NetworkCounterProtection.NoticesPath,LockScreenInjector.DllPath})
        {if(File.Exists(path)){if(!NetworkCounterProtection.SafePath(path,false))throw new InvalidOperationException("Refusing an unprotected counter file.");SharingRetry(()=>File.Delete(path));}}
        // Files the lock screen host wrote (loop video, caches). Never follow a link.
        string data=LockScreenInjector.DataPath;
        if(Directory.Exists(data))
        {
            if((File.GetAttributes(data)&FileAttributes.ReparsePoint)!=0)Directory.Delete(data,false);
            else
            {
                foreach(string file in Directory.GetFiles(data))
                SharingRetry(()=>File.Delete(file));   // deletes a file link itself, not its target
                if(Directory.GetFileSystemEntries(data).Length==0)Directory.Delete(data,false);
            }
        }
        try{Microsoft.Win32.Registry.LocalMachine.DeleteSubKeyTree(LockScreenInjector.MachineKey,false);}catch(UnauthorizedAccessException){}
        if(Directory.Exists(NetworkCounterProtection.DirectoryPath)&&Directory.GetFileSystemEntries(NetworkCounterProtection.DirectoryPath).Length==0)Directory.Delete(NetworkCounterProtection.DirectoryPath,false);
    }
    private static DirectorySecurity DirectoryAcl(string sid)
    {
        var acl=new DirectorySecurity();acl.SetOwner(new SecurityIdentifier("S-1-5-32-544"));acl.SetGroup(new SecurityIdentifier("S-1-5-32-544"));acl.SetAccessRuleProtection(true,false);
        var inherit=InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit;
        acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier("S-1-5-18"),FileSystemRights.FullControl,inherit,PropagationFlags.None,AccessControlType.Allow));
        acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier("S-1-5-32-544"),FileSystemRights.FullControl,inherit,PropagationFlags.None,AccessControlType.Allow));
        acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid),FileSystemRights.ReadAndExecute|FileSystemRights.Synchronize,inherit,PropagationFlags.None,AccessControlType.Allow));
        return acl;
    }
    private static void WriteFixed(string path,byte[] bytes,string sid)
        =>SharingRetry(()=>WriteFixedOnce(path,bytes,sid));
    private static void WriteFixedOnce(string path,byte[] bytes,string sid)
    {
        if(Path.GetDirectoryName(path)!=NetworkCounterProtection.DirectoryPath)throw new InvalidOperationException("Unexpected protected output.");
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        var acl=new FileSecurity();acl.SetOwner(new SecurityIdentifier("S-1-5-32-544"));acl.SetGroup(new SecurityIdentifier("S-1-5-32-544"));acl.SetAccessRuleProtection(true,false);
        acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier("S-1-5-18"),FileSystemRights.FullControl,AccessControlType.Allow));
        acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier("S-1-5-32-544"),FileSystemRights.FullControl,AccessControlType.Allow));
        acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid),FileSystemRights.ReadAndExecute|FileSystemRights.Synchronize,AccessControlType.Allow));
        try{using(var stream=new FileInfo(temporary).Create(FileMode.CreateNew,FileSystemRights.FullControl,FileShare.None,4096,FileOptions.None,acl))stream.Write(bytes);File.Move(temporary,path,true);}
        finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
    internal static void SharingRetry(Action operation,Func<long>? clock=null,Action<int>? delay=null)
    {
        clock??=()=>Environment.TickCount64;delay??=System.Threading.Thread.Sleep;long deadline=clock()+5000;
        while(true)
        {
            try{operation();return;}
            catch(IOException error)when((error.HResult&0xffff) is 32 or 33&&clock()<deadline){delay(100);}
        }
    }
}
