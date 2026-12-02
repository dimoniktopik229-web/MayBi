using System;
using System.IO;
using System.Security.Cryptography;

namespace MayBi;

internal static class MayDockLibraryImports
{
    internal static Shortcut Create(string profile,string source)
    {
        if(!MayDockLibraryIcons.Local(source))throw new InvalidDataException("A local shortcut is required.");
        var item=new Shortcut{Name=Path.GetFileNameWithoutExtension(source.TrimEnd('\\','/')),Target=source};
        if(!DockPinPolicy.Valid(item)||!File.Exists(source)&&!Directory.Exists(source))throw new InvalidDataException("Shortcut source is unavailable.");
        string extension=Path.GetExtension(source).ToLowerInvariant();
        if(extension is not (".lnk" or ".url")||Directory.Exists(source))return item;
        // Byte-for-byte shell copies preserve arguments, working directory and
        // icon metadata. Never invoke the shell, resolve or rewrite the link.
        int limit=extension==".url"?65536:1024*1024;
        using var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(input.Length<1||input.Length>limit)throw new InvalidDataException("Shortcut exceeds the library import limit.");
        var bytes=new byte[(int)input.Length];input.ReadExactly(bytes);
        string folder=Path.Combine(profile,"LibraryShortcuts");Directory.CreateDirectory(folder);
        string name=Path.GetFileNameWithoutExtension(source);
        if(name.Length>64)name=name[..64];
        string target=Path.Combine(folder,Convert.ToHexString(SHA256.HashData(bytes))+"-"+name+extension);
        if(!File.Exists(target))
        {
            string temporary=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
            try
            {
                using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){output.Write(bytes);output.Flush(true);}
                try{File.Move(temporary,target,false);}
                catch(IOException) when(File.Exists(target))
                {
                    // A simultaneous explicit import may have already written it.
                    if(new FileInfo(target).Length!=bytes.Length||!File.ReadAllBytes(target).AsSpan().SequenceEqual(bytes))throw;
                }
            }
            finally{if(File.Exists(temporary))File.Delete(temporary);}
        }
        if(new FileInfo(target).Length!=bytes.Length||!File.ReadAllBytes(target).AsSpan().SequenceEqual(bytes))throw new InvalidDataException("Saved library shortcut does not match the source.");
        item.Target=target;return item;
    }
}
