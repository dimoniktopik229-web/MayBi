using System;
using System.Buffers.Binary;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace MayBi;
internal static class TrayCaptureNativeLibrary
{
    internal const string Resource="MayBi.TrayCapture.Native.x64";
    private static readonly object gate=new();
    internal static bool ImageValid(ReadOnlySpan<byte> bytes)
    {
        if(bytes.Length is <512 or >2097152||BinaryPrimitives.ReadUInt16LittleEndian(bytes)!=0x5a4d)return false;
        int pe=BinaryPrimitives.ReadInt32LittleEndian(bytes[0x3c..]);
        if(pe<64||pe>bytes.Length-264||BinaryPrimitives.ReadUInt32LittleEndian(bytes[pe..])!=0x4550||BinaryPrimitives.ReadUInt16LittleEndian(bytes[(pe+4)..])!=0x8664)return false;
        ushort optional=BinaryPrimitives.ReadUInt16LittleEndian(bytes[(pe+20)..]),flags=BinaryPrimitives.ReadUInt16LittleEndian(bytes[(pe+22)..]);
        if(optional<232||pe+24+optional>bytes.Length||(flags&0x2000)==0||BinaryPrimitives.ReadUInt16LittleEndian(bytes[(pe+24)..])!=0x20b)return false;
        return BinaryPrimitives.ReadUInt32LittleEndian(bytes[(pe+24+112+14*8)..])==0;
    }
    internal static string CachePath(string root,string hash)
    {
        if(hash.Length!=64)throw new ArgumentException("Invalid native component digest.");
        foreach(char value in hash)if(!char.IsAsciiHexDigit(value))throw new ArgumentException("Invalid native component digest.");
        return Path.Combine(Path.GetFullPath(root),hash.ToUpperInvariant(),"MayBi.TrayCapture.Native.dll");
    }
    internal static string CacheRoot(string localApplicationData)=>Path.Combine(Path.GetFullPath(localApplicationData),"MayBiNativeCache","TrayCapture");
    internal static string Extract()
    {
        if(RuntimeInformation.ProcessArchitecture!=Architecture.X64)throw new PlatformNotSupportedException("Native tray capture requires Windows x64.");
        using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource)??throw new FileNotFoundException("The native tray component is unavailable in this build.");
        if(stream.Length is <512 or >2097152)throw new InvalidDataException("Invalid native component size.");
        byte[] bytes=new byte[(int)stream.Length];stream.ReadExactly(bytes);
        // User data may be relocated through a junction; executable components
        // keep their own physical cache and retain the strict link checks below.
        return ExtractImage(CacheRoot(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)),bytes);
    }
    internal static string ExtractImage(string root,byte[] bytes)
    {
        if(!ImageValid(bytes))throw new BadImageFormatException("The native tray component must be an x64 native DLL.");
        string hash=Convert.ToHexString(SHA256.HashData(bytes));
        string path=CachePath(root,hash);lock(gate)
        {
            EnsureDirectory(root);EnsureDirectory(Path.GetDirectoryName(path)!);
            if(!File.Exists(path))
            {
                string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                try{using(var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))file.Write(bytes);File.Move(temporary,path,false);}
                finally{if(File.Exists(temporary))File.Delete(temporary);}
            }
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Native component links are not permitted.");
            using var verified=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(verified.Length!=bytes.Length||!CryptographicOperations.FixedTimeEquals(SHA256.HashData(verified),SHA256.HashData(bytes)))throw new InvalidDataException("Native component checksum mismatch.");
            return path;
        }
    }
    private static void EnsureDirectory(string path)
    {
        string? parent=Path.GetDirectoryName(path);
        string profile=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData).TrimEnd(Path.DirectorySeparatorChar);
        if(parent!=null&&path.Length>profile.Length&&!string.Equals(parent,profile,StringComparison.OrdinalIgnoreCase))EnsureDirectory(parent);
        Directory.CreateDirectory(path);if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Native component directory links are not permitted.");
    }
}
