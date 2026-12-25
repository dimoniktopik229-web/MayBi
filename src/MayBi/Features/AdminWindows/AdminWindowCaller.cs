using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace MayBi;

// Is the process that asks really MayBi? Used by the service before it starts the helper and by the helper itself.
// The handle stays open, so the process number cannot be given to another program meanwhile.
internal sealed class AdminWindowCaller:IDisposable
{
    private readonly SafeProcessHandle process;
    internal uint Pid{get;}
    internal long Created{get;}
    internal uint Session{get;}
    private AdminWindowCaller(SafeProcessHandle process,uint pid,long created,uint session){this.process=process;Pid=pid;Created=created;Session=session;}
    internal bool Alive=>WaitForSingleObject(process,0)==258;

    internal static AdminWindowCaller? Verify(uint pid,NetworkCounterConfiguration configuration)
    {
        if(pid==0)return null;
        var handle=OpenProcess(0x101000,false,pid);bool kept=false;
        try
        {
            if(handle.IsInvalid||!GetProcessTimes(handle,out long created,out _,out _,out _)||!ProcessIdToSessionId(pid,out uint session)||session==0)return null;
            if(!Matches(Image(handle),User(handle),configuration)||!ProtectedFile(configuration.ClientPath)||WaitForSingleObject(handle,0)!=258)return null;
            kept=true;return new(handle,pid,created,session);
        }
        finally{if(!kept)handle.Dispose();}
    }
    // The file the administrator wrote down when the service was set up, run by the account it was set up for.
    internal static bool Matches(string image,string? sid,NetworkCounterConfiguration configuration)=>
        image.Length>0&&image.Equals(configuration.ClientPath,StringComparison.OrdinalIgnoreCase)&&sid!=null&&sid==configuration.UserSid;

    // Nobody without administrator rights can replace the file, or put another one in its place or next to it.
    internal static bool ProtectedFile(string path)
    {
        try
        {
            if(!File.Exists(path)||!Protected(new FileInfo(path)))return false;
            for(var folder=new FileInfo(path).Directory;folder?.Parent!=null;folder=folder.Parent)if(!Protected(folder))return false;
            return true;
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or InvalidOperationException){return false;}
    }
    private static bool Protected(FileSystemInfo item)
    {
        if((item.Attributes&FileAttributes.ReparsePoint)!=0)return false;
        System.Security.AccessControl.FileSystemSecurity acl=item is DirectoryInfo folder?folder.GetAccessControl():((FileInfo)item).GetAccessControl();
        string owner=acl.GetOwner(typeof(SecurityIdentifier))?.Value??"";
        return (owner is "S-1-5-32-544" or "S-1-5-18"||owner.StartsWith("S-1-5-80-",StringComparison.Ordinal))&&NetworkCounterProtection.SafeAcl(acl,false);
    }

    internal static string Image(SafeProcessHandle process)
    {
        var path=new StringBuilder(32768);int length=path.Capacity;
        return QueryFullProcessImageName(process,0,path,ref length)?path.ToString():"";
    }
    private static string? User(SafeProcessHandle process)
    {
        if(!OpenProcessToken(process,8,out var token))return null;
        using(token)return TokenUser(token);
    }
    internal static string? TokenUser(SafeAccessTokenHandle token)
    {
        GetTokenInformation(token,1,IntPtr.Zero,0,out int size);if(size<=0||size>65536)return null;
        IntPtr buffer=Marshal.AllocHGlobal(size);
        try{return GetTokenInformation(token,1,buffer,size,out _)?new SecurityIdentifier(Marshal.ReadIntPtr(buffer)).Value:null;}
        finally{Marshal.FreeHGlobal(buffer);}
    }
    public void Dispose()=>process.Dispose();
    [DllImport("kernel32.dll",SetLastError=true)]internal static extern SafeProcessHandle OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll")]internal static extern bool GetProcessTimes(SafeProcessHandle process,out long created,out long exited,out long kernel,out long user);
    [DllImport("kernel32.dll")]internal static extern bool ProcessIdToSessionId(uint pid,out uint session);
    [DllImport("kernel32.dll")]private static extern uint WaitForSingleObject(SafeProcessHandle process,uint milliseconds);
    [DllImport("kernel32.dll",EntryPoint="QueryFullProcessImageNameW",CharSet=CharSet.Unicode)]private static extern bool QueryFullProcessImageName(SafeProcessHandle process,uint flags,StringBuilder text,ref int length);
    [DllImport("advapi32.dll",SetLastError=true)]internal static extern bool OpenProcessToken(SafeProcessHandle process,uint access,out SafeAccessTokenHandle token);
    [DllImport("advapi32.dll",SetLastError=true)]internal static extern bool GetTokenInformation(SafeAccessTokenHandle token,int type,IntPtr buffer,int size,out int needed);
}

// Refusals and starts go to the Windows application log under "MayBi", each kind once per run so that nobody can flood it.
internal static class AdminWindowLog
{
    private static readonly System.Collections.Generic.HashSet<string> written=new();
    internal static void Write(string text)
    {
        lock(written)if(written.Count>=32||!written.Add(text))return;
        IntPtr log=RegisterEventSource(null,"MayBi");if(log==IntPtr.Zero)return;
        IntPtr message=Marshal.StringToHGlobalUni(text),strings=Marshal.AllocHGlobal(IntPtr.Size);
        try{Marshal.WriteIntPtr(strings,message);ReportEvent(log,2,0,1,IntPtr.Zero,1,0,strings,IntPtr.Zero);}
        finally{Marshal.FreeHGlobal(message);Marshal.FreeHGlobal(strings);DeregisterEventSource(log);}
    }
    [DllImport("advapi32.dll",EntryPoint="RegisterEventSourceW",CharSet=CharSet.Unicode)]private static extern IntPtr RegisterEventSource(string? server,string source);
    [DllImport("advapi32.dll",EntryPoint="ReportEventW")]private static extern bool ReportEvent(IntPtr log,ushort type,ushort category,uint id,IntPtr user,ushort count,uint size,IntPtr strings,IntPtr data);
    [DllImport("advapi32.dll")]private static extern bool DeregisterEventSource(IntPtr log);
}
