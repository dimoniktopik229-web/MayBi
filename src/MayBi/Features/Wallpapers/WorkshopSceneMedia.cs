using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Media.Imaging;

namespace MayBi;

internal sealed record WorkshopSceneMediaItem(string Name, string Kind, long Bytes, bool Embedded);

// Extracts explicitly selected self-contained media, never a rendered scene.
// Independent bounded parser of the documented PKGV/TEXV container layout.
// No upstream implementation, asset, executable, decompressor or shader is bundled.
internal static class WorkshopSceneMedia
{
    private const int MaxEntries = 20000, MaxNameBytes = 1024, MaxDirectoryBytes = 16 * 1024 * 1024;
    private const long MaxPackageBytes = 8L * 1024 * 1024 * 1024, MaxMediaBytes = 512L * 1024 * 1024;
    private const long MaxImageBytes = 32L * 1024 * 1024, MaxImagePixels = 40000000;
    private const int MaxCandidates = 512;
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private sealed record Entry(string Name, long Offset, long Length);
    private sealed record Candidate(WorkshopSceneMediaItem Item, long Offset, string Extension);

    internal static void ValidatePackage(string package,CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        using var input=Open(package);
        var (entries,_)=ReadDirectory(input,cancellation);
        if(entries.Count==0)throw Invalid("The Workshop project has missing or incomplete files.");
    }

    // The scene's own JSON, which holds the size of its canvas.
    internal static byte[] SceneDescription(string package,CancellationToken cancellation=default)
    {
        using var input=Open(package);
        var (entries,start)=ReadDirectory(input,cancellation);
        var scene=entries.FirstOrDefault(entry=>entry.Name.Equals("scene.json",StringComparison.OrdinalIgnoreCase));
        if(scene==null||scene.Length>16*1024*1024)throw Invalid("The Workshop project has missing or incomplete files.");
        input.Position=start+scene.Offset;
        var data=new byte[(int)scene.Length];input.ReadExactly(data);
        return data;
    }

    internal static IReadOnlyList<WorkshopSceneMediaItem> List(string package, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        using var input = Open(package);
        return Find(input, cancellation).Select(candidate => candidate.Item).ToArray();
    }

    internal static string Extract(string package, string item, string cacheDirectory, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        using var input = Open(package);
        Candidate candidate = Find(input, cancellation).SingleOrDefault(candidate => candidate.Item.Name == item)
            ?? throw Invalid("The selected package media is missing or unsupported.");
        // The caller supplies a dedicated MayBi cache. Never use a path/name from
        // the package, and never write in its source directory or a descendant.
        string cache = PrepareCache(package, cacheDirectory);
        string identity = Path.GetFullPath(package).ToUpperInvariant() + "|" + input.Length + "|" +
            File.GetLastWriteTimeUtc(package).Ticks + "|" + candidate.Item.Name;
        string key = Convert.ToHexString(SHA256.HashData(Utf8.GetBytes(identity))).ToLowerInvariant();
        string temporary = Path.Combine(cache, Guid.NewGuid().ToString("N") + ".partial"), target = Path.Combine(cache, key + candidate.Extension);
        if (File.Exists(target)) { ValidateExtracted(target, candidate, cancellation); return target; }
        try
        {
            input.Position = candidate.Offset;
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                byte[] buffer = new byte[64 * 1024];
                long remaining = candidate.Item.Bytes;
                while (remaining > 0)
                {
                    cancellation.ThrowIfCancellationRequested();
                    int read = input.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                    if (read == 0) throw Invalid("The selected package media is truncated.");
                    output.Write(buffer, 0, read); remaining -= read;
                }
                output.Flush(true);
            }
            cancellation.ThrowIfCancellationRequested();
            ValidateExtracted(temporary, candidate, cancellation);
            cancellation.ThrowIfCancellationRequested();
            RejectReparseParents(cache);
            try { File.Move(temporary, target); } // Same-directory atomic publication; never overwrite.
            catch (IOException) when (File.Exists(target)) { ValidateExtracted(target, candidate, cancellation); }
            return target;
        }
        finally { DeletePartial(temporary); }
    }

    internal static string ExtractCover(string source,string cacheDirectory,CancellationToken cancellation=default)
    {
        cancellation.ThrowIfCancellationRequested();
        using var input = new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(input.Length is < 13 or > MaxImageBytes)throw Invalid("This project has no supported still cover.");
        Span<byte> header=stackalloc byte[10];
        input.ReadExactly(header);
        if(!(header[..6].SequenceEqual("GIF87a"u8)||header[..6].SequenceEqual("GIF89a"u8))||
            !SafeDimensions(BinaryPrimitives.ReadUInt16LittleEndian(header[6..]),BinaryPrimitives.ReadUInt16LittleEndian(header[8..])))
            throw Invalid("This project has no supported still cover.");
        string cache=PrepareCache(source,cacheDirectory);
        string identity=Path.GetFullPath(source).ToUpperInvariant()+"|"+input.Length+"|"+File.GetLastWriteTimeUtc(source).Ticks;
        string key=Convert.ToHexString(SHA256.HashData(Utf8.GetBytes(identity))).ToLowerInvariant();
        string target=Path.Combine(cache,"cover-"+key+".png"),temporary=Path.Combine(cache,Guid.NewGuid().ToString("N")+".partial");
        if(File.Exists(target)){ValidateCover(target,cancellation);return target;}
        input.Position=0;
        var decoder=new GifBitmapDecoder(input,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnDemand);
        if(decoder.Frames.Count==0||!SafeDimensions(decoder.Frames[0].PixelWidth,decoder.Frames[0].PixelHeight))
            throw Invalid("This project has no supported still cover.");
        try
        {
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(decoder.Frames[0]));
            using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))encoder.Save(output);
            ValidateCover(temporary,cancellation);
            RejectReparseParents(cache);
            cancellation.ThrowIfCancellationRequested();
            try{File.Move(temporary,target);}
            catch(IOException)when(File.Exists(target)){ValidateCover(target,cancellation);}
            return target;
        }
        finally{DeletePartial(temporary);}
    }

    internal static void DeletePartial(string path)
    {
        // A full, removed or inaccessible cache must not hide the write error or cancellation.
        try { File.Delete(path); }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { }
    }

    private static void ValidateCover(string path,CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw Invalid("A cached media file cannot be a link.");
        using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(input.Length>MaxImageBytes||MediaExtension(input,0,input.Length,cancellation)!=".png")
            throw Invalid("The extracted media did not pass validation.");
    }

    private static string PrepareCache(string source,string cacheDirectory)
    {
        string cache=Path.GetFullPath(cacheDirectory),sourceDirectory=Path.GetDirectoryName(Path.GetFullPath(source))!;
        if(Within(cache,sourceDirectory))throw Invalid("Choose a cache outside the original wallpaper folder.");
        RejectReparseParents(cache);
        Directory.CreateDirectory(cache);
        RejectReparseParents(cache);
        return cache;
    }

    private static void ValidateExtracted(string path, Candidate candidate, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw Invalid("A cached media file cannot be a link.");
        using var extracted = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (extracted.Length != candidate.Item.Bytes || MediaExtension(extracted, 0, extracted.Length, cancellation) != candidate.Extension)
            throw Invalid("The extracted media did not pass validation.");
        if (candidate.Item.Kind != "Image") return;
        extracted.Position = 0;
        var decoder = BitmapDecoder.Create(extracted, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        if (decoder.Frames.Count != 1 || !SafeDimensions(decoder.Frames[0].PixelWidth, decoder.Frames[0].PixelHeight))
            throw Invalid("Only bounded single-frame images are supported.");
    }

    private static FileStream Open(string path)
    {
        var input = new FileStream(Path.GetFullPath(path), FileMode.Open, FileAccess.Read, FileShare.Read);
        if (input.Length is < 16 or > MaxPackageBytes) { input.Dispose(); throw Invalid("Unsupported package size."); }
        return input;
    }

    private static (List<Entry> Entries,long DataStart) ReadDirectory(FileStream input,CancellationToken cancellation)
    {
        input.Position = 0;
        using var reader = new BinaryReader(input, Utf8, leaveOpen: true);
        string magic = SizedString(reader, 32);
        if (magic.Length != 8 || !magic.StartsWith("PKGV", StringComparison.Ordinal) || !magic.AsSpan(4).ToString().All(char.IsAsciiDigit))
            throw Invalid("This is not a supported PKGV package.");
        int count = reader.ReadInt32();
        if (count < 0 || count > MaxEntries) throw Invalid("The package directory exceeds its limit.");
        var entries = new List<Entry>(count);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < count; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            string name = SizedString(reader, MaxNameBytes).Replace('\\', '/').TrimStart('/');
            if (name.Length == 0 || name.Any(character => char.IsControl(character) || character == ':' || character == '#') ||
                name.Split('/').Any(segment => segment is "" or "." or "..") || !names.Add(name))
                throw Invalid("The package contains an unsafe or ambiguous entry name.");
            long offset = reader.ReadUInt32(), length = reader.ReadUInt32();
            entries.Add(new Entry(name, offset, length));
            if (input.Position > MaxDirectoryBytes) throw Invalid("The package directory exceeds its byte limit.");
        }
        long dataStart = input.Position;
        foreach (Entry entry in entries)
            if (entry.Offset > input.Length - dataStart || entry.Length > input.Length - dataStart - entry.Offset)
                throw Invalid("A package entry lies outside the file.");
        long previousEnd = 0;
        foreach (Entry entry in entries.OrderBy(entry => entry.Offset))
        {
            if (entry.Length == 0) continue;
            if (entry.Offset < previousEnd) throw Invalid("Package entries overlap.");
            previousEnd = entry.Offset + entry.Length;
        }
        return (entries,dataStart);
    }

    private static List<Candidate> Find(FileStream input,CancellationToken cancellation)
    {
        var (entries,dataStart)=ReadDirectory(input,cancellation);
        var result = new List<Candidate>();
        foreach (Entry relative in entries)
        {
            cancellation.ThrowIfCancellationRequested();
            var entry = relative with { Offset = dataStart + relative.Offset };
            string extension = Path.GetExtension(entry.Name).ToLowerInvariant();
            if (extension == ".tex")
            {
                try { TextureCandidates(input, entry, result, cancellation); }
                catch (InvalidDataException) { /* Unknown/malformed textures are not offered. */ }
                catch (EndOfStreamException) { }
            }
            else if (extension is ".png" or ".jpg" or ".jpeg" or ".mp4")
                AddCandidate(input, entry.Name, entry.Offset, entry.Length, false, result, cancellation);
            if (result.Count > MaxCandidates) throw Invalid("The package has too many media candidates. Select a smaller package.");
        }
        return result;
    }

    private static void TextureCandidates(FileStream input, Entry entry, List<Candidate> result, CancellationToken cancellation)
    {
        long end = entry.Offset + entry.Length;
        if (entry.Length < 63 || entry.Length > MaxMediaBytes + 1024 * 1024) return;
        input.Position = entry.Offset;
        using var reader = new BinaryReader(input, Utf8, leaveOpen: true);
        if (Stamp(reader, end) != "TEXV0005" || Stamp(reader, end) != "TEXI0001") return;
        _ = Int32(reader, end); // Texture pixel format is irrelevant to a self-contained file payload.
        _ = Int32(reader, end); // Flags.
        int width = Int32(reader, end), height = Int32(reader, end);
        int imageWidth = Int32(reader, end), imageHeight = Int32(reader, end);
        _ = Int32(reader, end); // Hash.
        if (!SafeDimensions(width, height) || !SafeDimensions(imageWidth, imageHeight)) return;
        string container = Stamp(reader, end);
        int version = container switch { "TEXB0001" => 1, "TEXB0002" => 2, "TEXB0003" => 3, "TEXB0004" => 4, _ => 0 };
        if (version == 0) return;
        int images = Int32(reader, end);
        if (images is < 1 or > 64) return;
        int imageFormat = version >= 3 ? Int32(reader, end) : -1;
        bool video = version == 4 && Int32(reader, end) == 1 && imageFormat == -1;
        // TEXB0004 without its MP4 marker retains the V3 mip layout.
        var pending = new List<Candidate>();
        for (int image = 0; image < images; image++)
        {
            cancellation.ThrowIfCancellationRequested();
            int mips = Int32(reader, end);
            if (mips is < 1 or > 32) throw Invalid("Unsupported texture mip count.");
            for (int mip = 0; mip < mips; mip++)
            {
                if (video)
                {
                    if (Int32(reader, end) != 1 || Int32(reader, end) != 2) throw Invalid("Unknown MP4 texture header.");
                    _ = NullString(reader, end, 16384); // Condition metadata is never evaluated.
                    if (Int32(reader, end) != 1) throw Invalid("Unknown MP4 texture header.");
                }
                int mipWidth = Int32(reader, end), mipHeight = Int32(reader, end);
                int compressed = version >= 2 ? Int32(reader, end) : 0;
                int rawBytes = version >= 2 ? Int32(reader, end) : 0;
                int bytes = Int32(reader, end);
                if (!SafeDimensions(mipWidth, mipHeight) || compressed is < 0 or > 1 || rawBytes < 0 || bytes < 1 || bytes > end - input.Position)
                    throw Invalid("Invalid texture payload bounds.");
                long start = input.Position;
                if (mip == 0 && compressed == 0 && (rawBytes == 0 || rawBytes == bytes))
                    AddCandidate(input, entry.Name + "#image-" + (image + 1), start, bytes, true, pending, cancellation);
                input.Position = start + bytes;
            }
        }
        result.AddRange(pending);
    }

    private static void AddCandidate(FileStream input, string name, long offset, long length, bool embedded, List<Candidate> result, CancellationToken cancellation)
    {
        string? extension;
        try { extension = MediaExtension(input, offset, length, cancellation); }
        catch (InvalidDataException) { return; }
        catch (EndOfStreamException) { return; }
        if (extension != null)
            result.Add(new Candidate(new WorkshopSceneMediaItem(name, extension == ".mp4" ? "Video" : "Image", length, embedded), offset, extension));
    }

    private static string? MediaExtension(Stream input, long start, long length, CancellationToken cancellation)
    {
        if (length < 12 || length > MaxMediaBytes || start < 0 || start > input.Length - length) return null;
        input.Position = start;
        Span<byte> signature = stackalloc byte[12]; input.ReadExactly(signature);
        if (signature[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        {
            if (length > MaxImageBytes || length < 45) return null;
            input.Position = start + 8; bool header = false, data = false;
            int chunks = 0;
            Span<byte> chunk = stackalloc byte[8], dimensions = stackalloc byte[8];
            while (input.Position < start + length && ++chunks <= 16384)
            {
                cancellation.ThrowIfCancellationRequested();
                if (start + length - input.Position < 12) return null;
                input.ReadExactly(chunk);
                uint bytes = BinaryPrimitives.ReadUInt32BigEndian(chunk);
                if (bytes > start + length - input.Position - 4) return null;
                if (!header)
                {
                    if (!chunk[4..].SequenceEqual("IHDR"u8) || bytes != 13) return null;
                    input.ReadExactly(dimensions);
                    if (!SafeDimensions(BinaryPrimitives.ReadUInt32BigEndian(dimensions), BinaryPrimitives.ReadUInt32BigEndian(dimensions[4..]))) return null;
                    input.Position -= 8; header = true;
                }
                if (chunk[4..].SequenceEqual("IDAT"u8)) data = true;
                input.Position += bytes + 4L;
                if (chunk[4..].SequenceEqual("IEND"u8)) return header && data && bytes == 0 && input.Position == start + length ? ".png" : null;
            }
            return null;
        }
        if (signature[0] == 255 && signature[1] == 216 && signature[2] == 255)
        {
            if (length > MaxImageBytes) return null;
            input.Position = start + length - 2;
            if (input.ReadByte() != 255 || input.ReadByte() != 217) return null;
            input.Position = start + 2;
            Span<byte> count = stackalloc byte[2], frame = stackalloc byte[5];
            for (int markers = 0; markers < 4096 && input.Position < start + Math.Min(length, 1024 * 1024); markers++)
            {
                cancellation.ThrowIfCancellationRequested();
                if (input.ReadByte() != 255) return null;
                int marker; do { marker = input.ReadByte(); } while (marker == 255 && input.Position < start + length);
                if (marker < 0 || marker is 0 or 0xD9 or 0xDA) return null;
                if (marker is 0xD8 or 0x01 || marker is >= 0xD0 and <= 0xD7) continue;
                if (start + length - input.Position < 2) return null;
                input.ReadExactly(count);
                int bytes = BinaryPrimitives.ReadUInt16BigEndian(count);
                if (bytes < 2 || bytes - 2 > start + length - input.Position) return null;
                if (marker is 0xC0 or 0xC1 or 0xC2)
                {
                    if (bytes < 8) return null;
                    input.ReadExactly(frame);
                    return SafeDimensions(BinaryPrimitives.ReadUInt16BigEndian(frame[3..]), BinaryPrimitives.ReadUInt16BigEndian(frame[1..])) ? ".jpg" : null;
                }
                input.Position += bytes - 2;
            }
            return null;
        }
        if (!signature[4..8].SequenceEqual("ftyp"u8)) return null;
        input.Position = start; bool fileType = false, movie = false, media = false;
        Span<byte> box = stackalloc byte[8];
        for (int boxes = 0; boxes < 16384 && input.Position < start + length; boxes++)
        {
            cancellation.ThrowIfCancellationRequested();
            long boxStart = input.Position;
            if (start + length - boxStart < 8) return null;
            input.ReadExactly(box);
            long bytes = BinaryPrimitives.ReadUInt32BigEndian(box); int headerBytes = 8;
            if (bytes == 1)
            {
                if (start + length - input.Position < 8) return null;
                input.ReadExactly(box); ulong large = BinaryPrimitives.ReadUInt64BigEndian(box);
                if (large > long.MaxValue) return null; bytes = (long)large; headerBytes = 16;
                input.Position = boxStart + 4; input.ReadExactly(box[..4]);
            }
            else if (bytes == 0) bytes = start + length - boxStart;
            if (bytes < headerBytes || bytes > start + length - boxStart) return null;
            ReadOnlySpan<byte> type = headerBytes == 16 ? box[..4] : box[4..];
            if (type.SequenceEqual("ftyp"u8)) fileType = bytes >= 16;
            if (type.SequenceEqual("moov"u8)) movie = bytes > headerBytes && VideoTrack(input, boxStart + headerBytes, boxStart + bytes, 0, cancellation);
            if (type.SequenceEqual("mdat"u8)) media = bytes > headerBytes;
            input.Position = boxStart + bytes;
        }
        return input.Position == start + length && fileType && movie && media ? ".mp4" : null;
    }

    private static bool VideoTrack(Stream input, long start, long end, int depth, CancellationToken cancellation)
    {
        // Follow only the known moov/trak/mdia/hdlr hierarchy; never guess by
        // searching byte patterns inside compressed movie data.
        if (depth > 2) return false;
        input.Position = start;
        Span<byte> header = stackalloc byte[8], handler = stackalloc byte[12];
        for (int count = 0; count < 4096 && input.Position < end; count++)
        {
            cancellation.ThrowIfCancellationRequested();
            long at = input.Position;
            if (end - at < 8) return false;
            input.ReadExactly(header);
            long size = BinaryPrimitives.ReadUInt32BigEndian(header);
            if (size < 8 || size > end - at) return false;
            ReadOnlySpan<byte> type = header[4..];
            if (depth == 2 && type.SequenceEqual("hdlr"u8) && size >= 20)
            {
                input.ReadExactly(handler);
                if (handler[8..12].SequenceEqual("vide"u8)) return true;
            }
            if ((depth == 0 && type.SequenceEqual("trak"u8) || depth == 1 && type.SequenceEqual("mdia"u8)) &&
                VideoTrack(input, at + 8, at + size, depth + 1, cancellation)) return true;
            input.Position = at + size;
        }
        return false;
    }

    private static bool SafeDimensions(long width, long height) => width is > 0 and <= 16384 && height is > 0 and <= 16384 && width * height <= MaxImagePixels;
    private static int Int32(BinaryReader reader, long end)
    { if (reader.BaseStream.Position > end - 4) throw Invalid("Truncated texture header."); return reader.ReadInt32(); }
    private static string Stamp(BinaryReader reader, long end)
    {
        if (reader.BaseStream.Position > end - 9) throw Invalid("Truncated texture stamp.");
        byte[] stamp = reader.ReadBytes(9);
        if (stamp.Length != 9 || stamp[8] != 0) throw Invalid("Invalid texture stamp.");
        return Encoding.ASCII.GetString(stamp, 0, 8);
    }
    private static string SizedString(BinaryReader reader, int maximum)
    {
        int bytes = reader.ReadInt32();
        if (bytes < 1 || bytes > maximum || bytes > reader.BaseStream.Length - reader.BaseStream.Position) throw Invalid("Invalid package string length.");
        try { return Utf8.GetString(reader.ReadBytes(bytes)); }
        catch (DecoderFallbackException) { throw Invalid("Invalid package UTF-8."); }
    }
    private static string NullString(BinaryReader reader, long end, int maximum)
    {
        for (int length = 0; length <= maximum && reader.BaseStream.Position < end; length++)
            if (reader.ReadByte() == 0) return "";
        throw Invalid("Texture condition metadata exceeds its limit.");
    }
    private static bool Within(string path, string directory) => path.Equals(directory, StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith(directory.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    private static void RejectReparseParents(string path)
    {
        for (var directory = new DirectoryInfo(path); directory != null; directory = directory.Parent)
            if (directory.Exists && (directory.Attributes & FileAttributes.ReparsePoint) != 0)
                throw Invalid("A wallpaper extraction cache cannot use linked directories.");
    }
    private static InvalidDataException Invalid(string message) => new(Localization.Text(message));
}
