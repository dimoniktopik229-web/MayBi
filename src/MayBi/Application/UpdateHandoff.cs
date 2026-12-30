using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace MayBi;

internal static class UpdateSignature
{
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] private struct FileInfo {internal uint Size;internal string Path;internal IntPtr File,Subject;}
    [StructLayout(LayoutKind.Sequential)] private struct TrustData {internal uint Size;internal IntPtr Policy,Sip;internal uint Ui,Revocation,Choice;internal IntPtr File;internal uint State;internal IntPtr StateData,Url;internal uint Flags,Context;}
    [DllImport("wintrust.dll",ExactSpelling=true)] private static extern int WinVerifyTrust(IntPtr window,ref Guid action,ref TrustData data);
    internal static void VerifyIfPresent(string path,bool required=false)
    {
        var file=new FileInfo{Size=(uint)Marshal.SizeOf<FileInfo>(),Path=path};IntPtr pointer=Marshal.AllocHGlobal(Marshal.SizeOf<FileInfo>());
        try
        {
            Marshal.StructureToPtr(file,pointer,false);var data=new TrustData{Size=(uint)Marshal.SizeOf<TrustData>(),Ui=2,Revocation=1,Choice=1,File=pointer};var action=new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");int result=WinVerifyTrust(new IntPtr(-1),ref action,ref data);
            // Existing official releases are unsigned. Once present, Authenticode must pass Windows trust/revocation policy.
            if(result!=0 && (required || result!=unchecked((int)0x800B0100)))throw new IOException("Windows could not validate the setup signature (0x"+result.ToString("X8")+").");
        }
        finally{Marshal.DestroyStructure<FileInfo>(pointer);Marshal.FreeHGlobal(pointer);}
    }
}
internal sealed class UpdateHandoffData
{
    public int ProcessId {get;set;}
    public long StartedUtcTicks {get;set;}
    public string InstalledPath {get;set;}="";
    public string Hash {get;set;}="";
    public string Version {get;set;}="";
    public string ProfileDirectory {get;set;}="";
    public string RestoreId {get;set;}="";
}
internal static class UpdateHandoff
{
    internal sealed class RecoveryBlockedException(string message):IOException(message);
    // Nothing went wrong: the restart only does not fit now. The verified installer stays ready.
    internal class PostponedException(string message="The restart was put off."):IOException(message);
    // MayBi photo, video and library windows run from the same MayBi.exe, so setup cannot replace it while one is open.
    internal sealed class MediaWindowsOpenException():PostponedException(Text){internal const string Text="Close the MayBi photo, video and media library windows, then try again.";}
    internal sealed class OfferChangedException():PostponedException("The release on offer changed before the installation started.");
    // Setup may download missing Windows components first (InstallPrerequisites.Limit) and then copies hundreds of MB.
    internal static readonly TimeSpan SetupLimit=InstallPrerequisites.Limit+TimeSpan.FromMinutes(5);
    // MayBi's own companions leave within seconds of MayBi; the taskbar guard may need up to ten.
    private static readonly TimeSpan CompanionGrace=TimeSpan.FromSeconds(11);
    private static int preparing;
    internal static bool Enabled=>true;
    internal sealed record StagedSetup(string Path,string Hash,Version Version);
    internal static bool TryBegin()=>System.Threading.Interlocked.CompareExchange(ref preparing,1,0)==0;
    internal static void End()=>System.Threading.Interlocked.Exchange(ref preparing,0);
    internal static string Folder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MayBi-Updates");
    // Copying, checking and starting the helper take a while, and the person goes on working meanwhile:
    // the check runs again after every step, and nothing waits between the last one and leaving.
    internal static async System.Threading.Tasks.Task Steps(Action check,Action leave,Action withdraw,params Func<System.Threading.Tasks.Task>[] steps)
    {
        try
        {
            check();
            foreach(var step in steps){await step();check();}
            leave();
        }
        catch{withdraw();throw;}
    }
    // The helper that waits for MayBi to leave. Until MayBi hands over it has changed nothing, so stopping it is safe;
    // left alone it would install as soon as the person quits MayBi by themselves.
    private static Process? waiting;
    internal static void Withdraw()
    {
        if(System.Threading.Interlocked.Exchange(ref waiting,null) is not {} helper)return;
        using(helper)
            try{helper.Kill();helper.WaitForExit(5000);}catch(Exception error) when(error is InvalidOperationException or System.ComponentModel.Win32Exception){}
        // Without it the next start would report an update that did not finish.
        try{File.Delete(Path.Combine(Folder,"handoff.json"));}catch(Exception error) when(error is IOException or UnauthorizedAccessException){}
    }
    // mayRestart: whether MayBi may close now, asked on the interface thread.
    internal static async System.Threading.Tasks.Task Prepare(App app,Func<bool> mayRestart,bool restore=false,StagedSetup? staged=null)
    {
        if(!Enabled)throw new IOException(OfficialUpdates.DisabledMessage);
        if(!TryBegin())throw new PostponedException();   // another update is being prepared
        try
        {
            string installed=Environment.ProcessPath!;
            OfficialUpdates.RequireAutomaticInstallPath(installed);
            string profile=UpdateRecovery.ProfileDirectory(app.Store.DirectoryPath);
            string? restoreId=restore?UpdateRecovery.PreviousId():null;
            if(restore && restoreId==null)throw new IOException("No previous version is available.");
            if(!restore && staged==null)throw new IOException("Download and verify an update first.");
            void Check()
            {
                if(!mayRestart())throw new PostponedException();
                if(LocalMediaRegistration.WindowOpen(installed) || MediaTimelineWindow.AnyUnsavedChanges)throw new MediaWindowsOpenException();
                if(!restore && !MayBiAutoUpdate.Offered(app.ReleaseFeed.Available,staged!))throw new OfferChangedException();
            }
            System.Threading.Tasks.Task Source()=>System.Threading.Tasks.Task.Run(()=>
            {
                Directory.CreateDirectory(Folder);
                if(restore){UpdateRecovery.Read(restoreId!);return;}
                string setup=Path.Combine(Folder,"MayBi-Setup.exe");
                if(!string.Equals(Path.GetFullPath(staged!.Path),setup,StringComparison.OrdinalIgnoreCase))File.Copy(staged.Path,setup,true);
                OfficialUpdates.VerifyFile(setup,staged.Hash);
                OfficialUpdates.InspectSetup(setup,staged.Version);
            });
            string helper=Path.Combine(Folder,"MayBi-UpdateHelper.exe");
            async System.Threading.Tasks.Task Start()
            {
                Flush(()=>app.FlushPreferenceEditors(),()=>app.Store.Save("preference-backup",app.Settings),()=>app.Store.Save("settings",app.Settings),()=>app.Store.Save("session",app.Session));
                using var process=Process.GetCurrentProcess();
                var data=new UpdateHandoffData{ProcessId=process.Id,StartedUtcTicks=process.StartTime.ToUniversalTime().Ticks,InstalledPath=installed,ProfileDirectory=profile,RestoreId=restoreId??"",Hash=restore?"":staged!.Hash,Version=restore?"":staged!.Version.ToString(3)};
                File.WriteAllText(Path.Combine(Folder,"handoff.json"),JsonSerializer.Serialize(data));
                using var ready=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,"Local\\MayBi.UpdateReady."+process.Id);
                waiting=Process.Start(new ProcessStartInfo(helper){UseShellExecute=false,CreateNoWindow=true,ArgumentList={"--update-handoff"}})??throw new IOException("Could not start updater helper.");
                if(!await System.Threading.Tasks.Task.Run(()=>ready.WaitOne(15000)))throw new IOException("Updater did not confirm process identity. Your app remains open.");
            }
            await Steps(Check,()=>
            {
                // A question may have stayed open for longer than the helper waits; without it nothing would reopen MayBi.
                if(waiting?.HasExited!=false)throw new IOException("Updater helper is no longer waiting. Your app remains open.");
                System.Threading.Interlocked.Exchange(ref waiting,null)!.Dispose();
                app.Quit();
            },Withdraw,Source,()=>System.Threading.Tasks.Task.Run(()=>File.Copy(installed,helper,true)),Start);
        }
        finally{End();}
    }
    internal static void Flush(params Action[] saves){foreach(var save in saves)save();}
    internal static bool SameProcess(UpdateHandoffData data,int id,long started,string path)=>data.ProcessId==id && data.StartedUtcTicks==started && string.Equals(data.InstalledPath,path,StringComparison.OrdinalIgnoreCase) && OfficialUpdates.IsInstalled(path);
    internal static void Complete(Func<bool> wait,Action verify,Func<int> install)
    {
        if(!wait())throw new IOException("MayBi did not quit. Installation cancelled.");
        verify();int result=install();if(result!=0)throw new IOException("Setup failed with exit code "+result+".");
    }
    internal static System.Version Validate(UpdateHandoffData data)
    {
        OfficialUpdates.RequireAutomaticInstallPath(data.InstalledPath);
        if(!OfficialUpdates.IsInstalled(data.InstalledPath) || data.ProcessId<=0 || data.StartedUtcTicks<=0 || data.StartedUtcTicks>DateTime.UtcNow.AddMinutes(1).Ticks || !System.Text.RegularExpressions.Regex.IsMatch(data.Hash,"^[A-F0-9]{64}$") || !System.Text.RegularExpressions.Regex.IsMatch(data.Version,@"^\d+\.\d+\.\d+$") || !System.Version.TryParse(data.Version,out var version) || version<=OfficialUpdates.InstalledVersion)throw new IOException("Invalid update handoff.");
        return version;
    }
    internal static void RunInstaller(string path,bool recovery=false)
    {
        if(!Enabled)throw new IOException(OfficialUpdates.DisabledMessage);
        var start=new ProcessStartInfo(path){UseShellExecute=false,CreateNoWindow=true};
        // Program Files is not writable without administrator approval; Windows shows one UAC prompt for the update.
        if(InstallPaths.NeedsElevation(Installer.InstallDirectory)){start.UseShellExecute=true;start.Verb="runas";start.CreateNoWindow=false;}
        if(recovery)start.ArgumentList.Add("--install");
        start.ArgumentList.Add("--silent");
        start.ArgumentList.Add("--install-dir");start.ArgumentList.Add(Installer.InstallDirectory);
        using var installer=Process.Start(start)??throw new IOException("Could not start setup.");
        Await(installer,SetupLimit);
    }
    internal static void Await(Process installer,TimeSpan limit)
    {
        try
        {
            if(!installer.WaitForExit(limit))throw new IOException("Setup timed out. Recovery files are preserved.");
            if(installer.ExitCode!=0)throw new IOException("Setup failed with exit code "+installer.ExitCode+".");
        }
        catch
        {
            // Disposing Process does not stop setup. Establish exit before any fallback mutation or launch.
            bool exited=false;
            try
            {
                if(installer.HasExited)exited=true;
                else
                {
                    try{installer.Kill();}catch(Exception){ /* Still wait: setup may have exited concurrently. */ }
                    exited=installer.WaitForExit(10000);
                }
            }
            catch(Exception){ /* An unobservable process must block recovery. */ }
            if(!exited)throw new RecoveryBlockedException("Setup could not be confirmed stopped. Automatic recovery is blocked; recovery files are preserved. Close setup before using the official installer manually.");
            throw;
        }
    }
    internal static void SignalStarted(string[] args)
    {
        int index=Array.IndexOf(args,"--update-started");
        if(index<0 || index+1>=args.Length || !UpdateRecovery.ValidId(args[index+1]) || !OfficialUpdates.IsInstalled(Environment.ProcessPath!))return;
        try{using var ready=System.Threading.EventWaitHandle.OpenExisting("Local\\MayBi.UpdateStarted."+args[index+1]);ready.Set();}
        catch(System.Threading.WaitHandleCannotBeOpenedException){}
    }
    private static void Launch(string installed,bool requireReady)
    {
        string token=Guid.NewGuid().ToString("N");
        using var ready=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,"Local\\MayBi.UpdateStarted."+token);
        var start=new ProcessStartInfo(installed){UseShellExecute=false,CreateNoWindow=true,ArgumentList={"--background","--update-started",token}};
        using var child=Process.Start(start)??throw new IOException("Could not reopen MayBi.");
        if(!requireReady)return; // Older versions do not implement the startup acknowledgement.
        if(ready.WaitOne(45000))return;
        if(!child.HasExited)
        {
            if(!string.Equals(child.MainModule?.FileName,installed,StringComparison.OrdinalIgnoreCase))throw new RecoveryBlockedException("The updated process identity changed; automatic recovery stopped.");
            try{child.Kill();if(!child.WaitForExit(10000))throw new RecoveryBlockedException("The updated app could not stop; automatic recovery stopped.");}
            catch(System.ComponentModel.Win32Exception){throw new RecoveryBlockedException("The updated app could not stop; recovery files are preserved.");}
        }
        throw new IOException("The updated app did not complete startup. Restoring the saved version.");
    }
    // After MayBi has quit: its companions get a moment to leave, and what is still running from this copy
    // (the Hermes bridge has no window and never leaves by itself) is closed so that setup can replace the file.
    private static void ClearInstalledCopy(string installed)
    {
        for(var clock=Stopwatch.StartNew();;System.Threading.Thread.Sleep(250))
        {
            if(LocalMediaRegistration.WindowOpen(installed))throw new MediaWindowsOpenException();
            if(TaskbarGuard.NewInstance())throw new IOException("MayBi was opened again. Installation cancelled.");
            if(CloseCompanions(installed,clock.Elapsed>=CompanionGrace))return;
        }
    }
    // True when nothing else runs from this file any more, or everything that did was told to stop.
    internal static bool CloseCompanions(string installed,bool stop)
    {
        bool clear=true;using var self=Process.GetCurrentProcess();
        foreach(var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(installed)))
            using(process)
                try
                {
                    if(process.Id==self.Id || process.SessionId!=self.SessionId || !string.Equals(process.MainModule?.FileName,installed,StringComparison.OrdinalIgnoreCase))continue;
                    if(!stop){clear=false;continue;}
                    process.Kill();process.WaitForExit(5000);
                }
                // Already gone, or not ours to stop: setup reports a file that is still in use.
                catch(Exception error) when(error is InvalidOperationException or System.ComponentModel.Win32Exception){}
        return clear;
    }
    // However an update ends, MayBi is opened again. Files are restored only when setup really changed MayBi.exe:
    // a declined Windows prompt leaves nothing to restore, and restoring would ask for approval once more.
    // While setup may still be running (settled=false) only the launch is safe: setup refuses to replace a running MayBi.
    internal static void ComeBack(bool settled,Func<bool> changed,Action restore,Action launch,Action discard,Action<Exception> log)
    {
        void Try(Action step){try{step();}catch(Exception error){if(error is RecoveryBlockedException)settled=false;log(error);}}
        if(settled)Try(()=>{if(changed())restore();});
        Try(launch);
        if(settled)Try(()=>{if(!changed())discard();});
    }
    // A full disk is a likely reason for a failed update: the log must not stop MayBi from opening again.
    private static void Log(Exception error)
    {
        try{Directory.CreateDirectory(Folder);File.AppendAllText(Path.Combine(Folder,"update-error.log"),DateTimeOffset.UtcNow+" "+error+Environment.NewLine);}
        catch(Exception failure) when(failure is IOException or UnauthorizedAccessException){}
    }
    internal static int Run()
    {
        if(!Enabled)return 1;
        string? snapshot=null,previous=null;UpdateHandoffData? data=null;
        try
        {
            if(!string.Equals(Environment.ProcessPath,Path.Combine(Folder,"MayBi-UpdateHelper.exe"),StringComparison.OrdinalIgnoreCase))throw new IOException("Invalid updater helper location.");
            string handoff=Path.Combine(Folder,"handoff.json");if(new FileInfo(handoff).Length>8192)throw new IOException("Invalid update handoff.");
            data=JsonSerializer.Deserialize<UpdateHandoffData>(File.ReadAllText(handoff))??throw new IOException("Missing update handoff.");
            OfficialUpdates.RequireAutomaticInstallPath(data.InstalledPath);
            bool restore=data.RestoreId.Length>0;
            Version? version=restore?null:Validate(data);
            UpdateRecovery.ProfileDirectory(data.ProfileDirectory);
            if(restore)
            {
                if(!OfficialUpdates.IsInstalled(data.InstalledPath))throw new IOException("Invalid recovery destination.");
                var saved=UpdateRecovery.Read(data.RestoreId);
                if(!string.Equals(saved.ProfileDirectory,data.ProfileDirectory,StringComparison.OrdinalIgnoreCase))throw new IOException("Recovery profile does not match the running app.");
            }
            using(var parent=Process.GetProcessById(data.ProcessId))
            {
                if(!SameProcess(data,parent.Id,parent.StartTime.ToUniversalTime().Ticks,parent.MainModule?.FileName??""))throw new IOException("Update process identity changed.");
                using(var ready=System.Threading.EventWaitHandle.OpenExisting("Local\\MayBi.UpdateReady."+data.ProcessId))ready.Set();
                if(!parent.WaitForExit(120000))throw new IOException("MayBi did not quit. Installation cancelled.");
                ClearInstalledCopy(data.InstalledPath);
                previous=UpdateRecovery.PreviousId();
                if(restore){snapshot=UpdateRecovery.Capture(data.InstalledPath,data.ProfileDirectory);UpdateRecovery.Restore(data.RestoreId,data.InstalledPath);UpdateRecovery.HoldAutoUpdate(data.ProfileDirectory);Launch(data.InstalledPath,false);UpdateRecovery.Prune(snapshot);}
                else
                {
                    string setup=Path.Combine(Folder,"MayBi-Setup.exe");
                    // The checked file must be the file that runs elevated: hold it until setup has finished.
                    using var pinned=OfficialUpdates.Pin(setup);
                    OfficialUpdates.VerifyStream(pinned,data.Hash);OfficialUpdates.InspectSetup(setup,version!);
                    snapshot=UpdateRecovery.Capture(data.InstalledPath,data.ProfileDirectory);
                    RunInstaller(setup);
                    OfficialUpdates.VerifyFile(data.InstalledPath,data.Hash);Launch(data.InstalledPath,true);UpdateRecovery.Prune(snapshot);
                }
            }
            File.Delete(handoff);return 0;
        }
        catch(Exception ex)
        {
            // handoff.json stays: the reopened MayBi reads from it that the update did not finish, then cleans up.
            Log(ex);
            try
            {
                if(data==null || !OfficialUpdates.IsAutomaticInstallPath(data.InstalledPath))return 1;
                // Launch only after the original, verified parent has actually exited.
                bool exited;try{using var parent=Process.GetProcessById(data.ProcessId);exited=parent.StartTime.ToUniversalTime().Ticks!=data.StartedUtcTicks || parent.HasExited;}catch(ArgumentException){exited=true;}
                if(!exited)return 1;
                string installed=data.InstalledPath;
                ComeBack(ex is not RecoveryBlockedException,()=>snapshot!=null && UpdateRecovery.Changed(snapshot,installed),()=>UpdateRecovery.Restore(snapshot!,installed),
                    ()=>Launch(installed,false),()=>{if(snapshot!=null)UpdateRecovery.Discard(snapshot,previous);},Log);
            }
            catch(Exception recovery){Log(recovery);}
            return 1;
        }
    }
}
