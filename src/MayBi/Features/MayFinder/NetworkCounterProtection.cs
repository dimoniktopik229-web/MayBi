using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace MayBi;
internal sealed record NetworkCounterConfiguration(int Version,string UserSid,string ClientPath);
internal readonly record struct NetworkCounterIdentity(int Pid,long Created,int Version);
internal static class NetworkCounterProtection
{
    internal const string ProtectedSwitch="--network-counter-protected-worker";
    internal const int Version=1;
    internal static string DirectoryPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"MayBi","NetworkCounters");
    internal static string WorkerPath=>Path.Combine(DirectoryPath,"MayBi.NetworkCounters.exe");
    internal static string ConfigurationPath=>Path.Combine(DirectoryPath,"NetworkCounters.config");
    internal static string NoticesPath=>Path.Combine(DirectoryPath,"NOTICE.txt");
    internal static string TaskName(string sid)=>"NetworkCounters-"+sid;
    internal const string TaskFolder="\\MayBi";
    internal static string Security(string sid)=>"O:BAG:BAD:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;GRGX;;;"+sid+")";
    internal static bool SidValid(string value)
    {try{return new SecurityIdentifier(value).IsAccountSid();}catch(ArgumentException){return false;}}
    internal static bool ConfigurationValid(NetworkCounterConfiguration value)=>value.Version==Version&&SidValid(value.UserSid)&&Path.IsPathFullyQualified(value.ClientPath)&&value.ClientPath.IndexOfAny(new[]{'\r','\n','\0'})<0&&Path.GetExtension(value.ClientPath).Equals(".exe",StringComparison.OrdinalIgnoreCase);
    internal static string Serialize(NetworkCounterConfiguration value)=>"1\n"+value.UserSid+"\n"+Path.GetFullPath(value.ClientPath)+"\n";
    internal static NetworkCounterConfiguration? Parse(string text)
    {
        string[] lines=text.Replace("\r","").TrimEnd('\n').Split('\n');
        if(lines.Length!=3||lines[0]!="1")return null;var value=new NetworkCounterConfiguration(1,lines[1],lines[2]);return ConfigurationValid(value)?value:null;
    }
    internal static bool SafeAcl(FileSystemSecurity acl,bool requireOwner)
    {
        string owner=acl.GetOwner(typeof(SecurityIdentifier))?.Value??"";
        if(requireOwner&&owner is not "S-1-5-32-544" and not "S-1-5-18")return false;
        const FileSystemRights write=FileSystemRights.WriteData|FileSystemRights.AppendData|FileSystemRights.WriteExtendedAttributes|FileSystemRights.WriteAttributes|FileSystemRights.DeleteSubdirectoriesAndFiles|FileSystemRights.Delete|FileSystemRights.ChangePermissions|FileSystemRights.TakeOwnership;
        foreach(FileSystemAccessRule rule in acl.GetAccessRules(true,true,typeof(SecurityIdentifier)))
        {
            if((rule.PropagationFlags&PropagationFlags.InheritOnly)!=0)continue;
            string sid=rule.IdentityReference.Value;
            if(rule.AccessControlType==AccessControlType.Allow&&((rule.FileSystemRights&write)!=0||((int)rule.FileSystemRights&0x50000000)!=0)&&sid is not "S-1-5-32-544" and not "S-1-5-18"&&!sid.StartsWith("S-1-5-80-",StringComparison.Ordinal))return false;
        }
        return true;
    }
    internal static bool SafePath(string path,bool directory,bool requireOwner=true)
    {
        if(!File.Exists(path)&&!System.IO.Directory.Exists(path))return false;
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
        return directory?SafeAcl(new DirectoryInfo(path).GetAccessControl(),requireOwner):SafeAcl(new FileInfo(path).GetAccessControl(),requireOwner);
    }
    internal static bool TryRead(out NetworkCounterConfiguration? configuration)
    {
        configuration=null;
        try
        {
            if(!SafePath(Path.GetDirectoryName(DirectoryPath)!,true)||!SafePath(Path.GetDirectoryName(Path.GetDirectoryName(DirectoryPath)!)!,true,false)||!SafePath(DirectoryPath,true)||!SafePath(WorkerPath,false)||!SafePath(ConfigurationPath,false))return false;
            if(new FileInfo(ConfigurationPath).Length>32768)return false;
            configuration=Parse(File.ReadAllText(ConfigurationPath,Encoding.UTF8));return configuration!=null;
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException){return false;}
    }
}
internal static class NetworkCounterHandshake
{
    internal static string Name(int pid,string nonce)=>NetworkCounterAccess.EventName(pid,nonce,"Identity");
    internal static MemoryMappedFile Create(int pid,string nonce)=>MemoryMappedFile.CreateNew(Name(pid,nonce),64,MemoryMappedFileAccess.ReadWrite);
    internal static void Write(int parent,string nonce,NetworkCounterIdentity identity)
    {
        using var map=MemoryMappedFile.OpenExisting(Name(parent,nonce),MemoryMappedFileRights.Write);using var view=map.CreateViewAccessor(0,64,MemoryMappedFileAccess.Write);
        view.Write(0,0x4d424e43);view.Write(4,identity.Version);view.Write(8,identity.Pid);view.Write(16,identity.Created);view.Flush();
    }
    internal static NetworkCounterIdentity? Read(MemoryMappedFile map)
    {using var view=map.CreateViewAccessor(0,64,MemoryMappedFileAccess.Read);return view.ReadInt32(0)==0x4d424e43?new(view.ReadInt32(8),view.ReadInt64(16),view.ReadInt32(4)):null;}
}
