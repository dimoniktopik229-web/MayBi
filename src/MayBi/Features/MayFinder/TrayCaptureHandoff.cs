using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace MayBi;

internal sealed record TrayHandoffIcon(long Owner,uint Uid,Guid IconGuid,uint Callback,uint Version,uint Pid,long Created,uint Thread,string ClassName);
internal sealed record TrayHandoff(DateTime CreatedUtc,Guid Nonce,uint ExplorerPid,long ExplorerCreated,long ExplorerHwnd,TrayHandoffIcon[] Icons);

// A short, one-shot handoff between graceful MayBi updates. This is not a saved
// inventory and never restores a previous Windows session or guesses a protocol.
// Imported tuples are untrusted hints until callback/version are freshly observed.
internal static class TrayCaptureHandoff
{
    internal static string ProfilePath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MayBi","Runtime","tray-warm-handoff.bin");
    private static readonly object gate=new();
    private static readonly HashSet<Guid> consumed=new();
    private static readonly byte[] entropy=Encoding.UTF8.GetBytes("MayBi notification capture warm handoff v1");
    internal static bool Eligible(TrayHandoff value,DateTime now,uint pid,long created,long hwnd,Func<TrayHandoffIcon,bool> ownerValid)
    {
        if(value.Nonce==Guid.Empty || value.CreatedUtc>now.AddSeconds(5) || now-value.CreatedUtc>TimeSpan.FromSeconds(180) ||
            value.ExplorerPid!=pid || value.ExplorerCreated!=created || value.ExplorerHwnd!=hwnd || value.Icons==null || value.Icons.Length>4096)return false;
        return true;
    }
    internal static bool IconEligible(TrayHandoffIcon icon,Func<TrayHandoffIcon,bool> ownerValid)=>
        icon.Owner!=0 && icon.Pid!=0 && icon.Created!=0 && icon.Thread!=0 && !string.IsNullOrEmpty(icon.ClassName) &&
        icon.Callback>=0x400 && icon.Callback<=0xffff && icon.Version is 0 or 3 or 4 && (icon.Version<4||icon.Uid<=ushort.MaxValue) && ownerValid(icon);
    // A single-file app loads its parts from the exe on first use. An observer whose
    // exe was moved or deleted can still save the handoff if they are loaded up front.
    internal static void Warm()
    {
        try{Protect(JsonSerializer.SerializeToUtf8Bytes(new TrayHandoff(default,default,0,0,0,Array.Empty<TrayHandoffIcon>())),false);}
        catch(Exception){}
    }
    internal static void Write(string path,TrayHandoff value)
    {
        byte[] plain=JsonSerializer.SerializeToUtf8Bytes(value);byte[] encrypted=Protect(plain,false);
        string? dir=Path.GetDirectoryName(path);if(dir!=null)Directory.CreateDirectory(dir);
        string temporary=path+".tmp";
        try{File.WriteAllBytes(temporary,encrypted);File.Move(temporary,path,true);}
        finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
    internal static TrayHandoffIcon[] Consume(string path,DateTime now,uint pid,long created,long hwnd,Func<TrayHandoffIcon,bool> ownerValid)
    {
        string processing=path+".consume-"+Guid.NewGuid().ToString("N");
        try
        {
            if(!File.Exists(path))return Array.Empty<TrayHandoffIcon>();
            File.Move(path,processing);
            if(new FileInfo(processing).Length>2*1024*1024)return Array.Empty<TrayHandoffIcon>();
            var value=JsonSerializer.Deserialize<TrayHandoff>(Protect(File.ReadAllBytes(processing),true));
            if(value==null)return Array.Empty<TrayHandoffIcon>();
            lock(gate){if(!consumed.Add(value.Nonce))return Array.Empty<TrayHandoffIcon>();}
            if(!Eligible(value,now,pid,created,hwnd,ownerValid))return Array.Empty<TrayHandoffIcon>();
            var result=new List<TrayHandoffIcon>();var identities=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var icon in value.Icons)
            {
                var identity=new MayFinderTrayBackend.IconIdentity(new IntPtr(icon.Owner),icon.Uid,icon.IconGuid);
                if(IconEligible(icon,ownerValid)&&identities.Add(identity.Key))result.Add(icon);
            }
            return result.ToArray();
        }
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or JsonException or System.Security.Cryptography.CryptographicException or ArgumentException)
        {return Array.Empty<TrayHandoffIcon>();}
        finally{try{if(File.Exists(processing))File.Delete(processing);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
    private static byte[] Protect(byte[] bytes,bool decrypt)
    {
        var input=new Blob{Length=bytes.Length,Data=Marshal.AllocHGlobal(bytes.Length)};
        var extra=new Blob{Length=entropy.Length,Data=Marshal.AllocHGlobal(entropy.Length)};Blob output=default;
        try
        {
            Marshal.Copy(bytes,0,input.Data,bytes.Length);Marshal.Copy(entropy,0,extra.Data,entropy.Length);
            bool success=decrypt?CryptUnprotectData(ref input,IntPtr.Zero,ref extra,IntPtr.Zero,IntPtr.Zero,1,out output):CryptProtectData(ref input,"MayBi short-lived tray handoff",ref extra,IntPtr.Zero,IntPtr.Zero,1,out output);
            if(!success)throw new System.Security.Cryptography.CryptographicException(Marshal.GetLastWin32Error());
            var result=new byte[output.Length];Marshal.Copy(output.Data,result,0,result.Length);return result;
        }
        finally{Marshal.FreeHGlobal(input.Data);Marshal.FreeHGlobal(extra.Data);if(output.Data!=IntPtr.Zero)LocalFree(output.Data);}
    }
    [StructLayout(LayoutKind.Sequential)]private struct Blob{internal int Length;internal IntPtr Data;}
    [DllImport("crypt32.dll",CharSet=CharSet.Unicode,SetLastError=true)]private static extern bool CryptProtectData(ref Blob input,string description,ref Blob entropy,IntPtr reserved,IntPtr prompt,uint flags,out Blob output);
    [DllImport("crypt32.dll",SetLastError=true)]private static extern bool CryptUnprotectData(ref Blob input,IntPtr description,ref Blob entropy,IntPtr reserved,IntPtr prompt,uint flags,out Blob output);
    [DllImport("kernel32.dll")]private static extern IntPtr LocalFree(IntPtr memory);
}
