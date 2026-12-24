using System;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace MayBi;

internal readonly record struct DownloadArchivePreview(int Entries,long UnpackedBytes,long ArchiveBytes,DateTime Modified);

internal static class DownloadArchive
{
    private const long MaximumBytes=2L*1024*1024*1024;

    internal static DownloadArchivePreview Preview(string source)
    {
        using var file=File.Open(source,FileMode.Open,FileAccess.Read,FileShare.Read);
        using var archive=new ZipArchive(file);
        return Inspect(source,file,archive);
    }

    internal static string ExtractCopy(string source,string parent,DownloadArchivePreview expected,Action<string,string>? writeStream=null)
    {
        writeStream??=File.WriteAllText;
        string destination=Destination(source,parent);
        if(File.Exists(destination)||Directory.Exists(destination))throw new IOException(Localization.Text("A folder with this name already exists."));
        using var file=File.Open(source,FileMode.Open,FileAccess.Read,FileShare.Read);
        using var archive=new ZipArchive(file);
        if(Inspect(source,file,archive)!=expected)throw new IOException(Localization.Text("The ZIP changed. Open its preview again."));
        string stage=Path.Combine(parent,".maybi-zip-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try
        {
            string? mark=InternetMark(source);
            if(mark!=null&&!KeepsMarks(stage,mark,writeStream))mark=null;
            var buffer=new byte[65536];
            foreach(var entry in archive.Entries)
            {
                string path=Path.Combine(stage,Relative(entry));
                if(IsDirectory(entry)){Directory.CreateDirectory(path);continue;}
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using(var output=File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var input=entry.Open())
                {
                    long written=0;
                    for(int read;(read=input.Read(buffer,0,buffer.Length))!=0;)
                    {
                        written+=read;
                        if(written>entry.Length)throw new InvalidDataException(Localization.Text("A ZIP entry has an invalid size."));
                        output.Write(buffer,0,read);
                    }
                    if(written!=entry.Length)throw new InvalidDataException(Localization.Text("A ZIP entry has an invalid size."));
                }
                if(mark!=null)writeStream(path+":Zone.Identifier",mark);
            }
            Directory.Move(stage,destination);
            return destination;
        }
        finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
    }

    // Windows marks a downloaded file with this hidden stream and warns before running it. Extracted
    // files must keep the ZIP's mark, as Explorer does. Null when the ZIP has none or the disk has no streams.
    private static string? InternetMark(string source)
    {
        if(!OperatingSystem.IsWindows())return null;
        try
        {
            using var stream=File.OpenRead(source+":Zone.Identifier");
            var bytes=new char[4096];
            using var reader=new StreamReader(stream);
            int length=reader.ReadBlock(bytes,0,bytes.Length);
            return length==0?null:new string(bytes,0,length);
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException or NotSupportedException){return null;}
    }

    // FAT32 and exFAT flash drives have no streams, so the mark cannot go there. Asked once, on a file of
    // our own: a disk that takes it here must take it on every extracted file.
    private static bool KeepsMarks(string folder,string mark,Action<string,string> writeStream)
    {
        string probe=Path.Combine(folder,".maybi-mark-probe");
        File.WriteAllBytes(probe,Array.Empty<byte>());
        try{writeStream(probe+":Zone.Identifier",mark);return true;}
        catch(Exception error)when(error is IOException or NotSupportedException){return false;}
        finally{File.Delete(probe);}
    }

    internal static string Destination(string source,string parent)=>Path.Combine(parent,Path.GetFileNameWithoutExtension(source));

    private static DownloadArchivePreview Inspect(string source,FileStream file,ZipArchive archive)
    {
        if(archive.Entries.Count>10000)throw new InvalidDataException(Localization.Text("The ZIP has too many entries."));
        long size=0;int files=0;
        foreach(var entry in archive.Entries)
        {
            _=Relative(entry);
            if(IsDirectory(entry))continue;
            files++;
            if(entry.Length<0||entry.Length>MaximumBytes-size)throw new InvalidDataException(Localization.Text("The extracted ZIP exceeds 2 GiB."));
            size+=entry.Length;
        }
        if(files==0)throw new InvalidDataException(Localization.Text("The ZIP contains no files."));
        return new(files,size,file.Length,File.GetLastWriteTimeUtc(source));
    }

    private static string Relative(ZipArchiveEntry entry)
    {
        string full=entry.FullName.Replace('\\','/');
        var parts=full.TrimEnd('/').Split('/');
        int unixType=(entry.ExternalAttributes>>16)&0xf000;
        if(unixType is not (0 or 0x4000 or 0x8000)||(entry.ExternalAttributes&(int)FileAttributes.ReparsePoint)!=0
            ||parts.Any(part=>part.Length==0||part is "." or ".."||part.EndsWith('.')||part.EndsWith(' ')
                ||part.IndexOfAny(Path.GetInvalidFileNameChars())>=0||DeviceName(part)))
            throw new InvalidDataException(Localization.Text("The ZIP contains an unsafe file path."));
        return Path.Combine(parts);
    }

    private static bool IsDirectory(ZipArchiveEntry entry)=>entry.FullName.EndsWith('/')||entry.FullName.EndsWith('\\');

    private static bool DeviceName(string value)
    {
        string name=value.Split('.')[0].TrimEnd().ToUpperInvariant();
        return name is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$"
            ||name.Length==4&&(name.StartsWith("COM",StringComparison.Ordinal)||name.StartsWith("LPT",StringComparison.Ordinal))
                &&"0123456789¹²³".Contains(name[3]);
    }
}
