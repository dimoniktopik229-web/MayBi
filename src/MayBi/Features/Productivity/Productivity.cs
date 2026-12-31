using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace MayBi;

public sealed class TaskItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Text { get; set; } = "";
    public bool Done { get; set; }
}

public sealed class ShelfItem
{
    public string Path { get; set; } = "";
    [JsonIgnore] public string Name => System.IO.Path.GetFileName(Path.TrimEnd(System.IO.Path.DirectorySeparatorChar,System.IO.Path.AltDirectorySeparatorChar));
    [JsonIgnore] public bool Exists => File.Exists(Path) || Directory.Exists(Path);
}

public sealed class ClipItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Kind { get; set; } = "text";
    public string Text { get; set; } = "";
    /// <summary>DPAPI-protected (CurrentUser) base64 of <see cref="Text"/> as persisted; plaintext <see cref="Text"/> is still accepted when reading older files.</summary>
    public string? Enc { get; set; }
    public string ImagePath { get; set; } = "";
    public bool Pinned { get; set; }
    public string Category { get; set; } = "";
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
    [JsonIgnore] public string Label => Kind=="image" ? "Image" : Text.Replace('\r',' ').Replace('\n',' ');
}

public readonly record struct ClipImageInfo(int Width,int Height,long Bytes);

public sealed class ProductivityData
{
    public string Note { get; set; } = "";
    public List<TaskItem> Tasks { get; set; } = new();
    public List<ShelfItem> Shelf { get; set; } = new();
    public List<ClipItem> Clips { get; set; } = new();
}

/// <summary>UI-thread service. Clipboard capture is opt-in on each process start and notification-driven.</summary>
public sealed partial class ProductivityService : IDisposable
{
    private const int MaxImageBytes=10*1024*1024;
    private readonly Store _store;
    private readonly Action<Exception> _log;
    private readonly bool _nativeClipboard;
    private readonly string _cache;
    private readonly ThumbnailCache thumbnails=new();
    internal ThumbnailCache DisplayThumbnails=>thumbnails;
    private bool clipboardConfigured;
    private readonly Dictionary<string,string> _imageHashes=new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,(long Length,DateTime Modified)> _validatedImages=new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,((string? Path,long Length,DateTime Modified) Version,ClipImageInfo Info)> _clipImageInfo=new(StringComparer.Ordinal);
    private HwndSource? _source;
    private bool _disposed, _writingClipboard;
    private uint _lastWriteSequence;
    private string _note="";
    private bool _paused;
    private readonly uint[] _excludedFormats;
    public event Action? Changed;
    public List<TaskItem> Tasks { get; } = new();
    public List<ShelfItem> Shelf { get; } = new();
    public List<ClipItem> Clips { get; } = new();
    public bool ClipboardEnabled { get; private set; }
    public string? LastError { get; private set; }
    public bool ClipboardPaused
    {
        get => _paused;
        set { if(_paused==value || _disposed)return; _paused=value; captureGeneration++; Changed?.Invoke(); }
    }
    public string Note
    {
        get => _note;
        // The editor owns its debounce and calls Save; avoid rebuilding it on every keystroke.
        set { if(_disposed)return;var next=Bound(value,50000);if(_note==next)return;_note=next;Changed?.Invoke(); }
    }
    public ProductivityService(Store store,Action<Exception> log) : this(store,log,true) { }

    // Tests opt out of every native clipboard call, including registration and writes, and may stand in for the Windows clipboard.
    internal ProductivityService(Store store,Action<Exception> log,bool nativeClipboard,Func<uint>? sequence=null,Func<uint,bool>? empty=null)
    {
        _store=store; _log=log; _nativeClipboard=nativeClipboard;
        clipboardSequence=sequence??GetClipboardSequenceNumber; emptyClipboard=nativeClipboard?EmptyWindowsClipboard:empty;
        _cache=System.IO.Path.GetFullPath(System.IO.Path.Combine(store.DirectoryPath,"clipboard-images"));
        _excludedFormats=nativeClipboard ? new[]{RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing"),RegisterClipboardFormat("CanIncludeInClipboardHistory"),RegisterClipboardFormat("CanUploadToCloudClipboard")} : Array.Empty<uint>();
        var data=store.Load<ProductivityData>("productivity");
        _note=Bound(data.Note,50000);
        Tasks.AddRange(data.Tasks ?? new()); Shelf.AddRange(data.Shelf ?? new()); Clips.AddRange(data.Clips ?? new());
        // Text that an older version left readable on disk still has to be written once, protected.
        bool readable=Clips.Any(c=>c is {Kind:"text",Text.Length:>0} && string.IsNullOrEmpty(c.Enc));
        _ui=System.Windows.Threading.Dispatcher.CurrentDispatcher; DecryptClips();
        if(!readable && data.Note==_note && !Clips.Contains(null!) && !Tasks.Contains(null!) && !Shelf.Contains(null!))_saved=Content();
        // The chosen limit arrives with ApplyClipboardSettings; until then a longer saved history must survive.
        clipLimit=Settings.ClipboardKeepMaximum;Normalize();clipLimit=30;
        PurgeOrphanImages();
    }

    private static readonly byte[] DpapiMagic=System.Text.Encoding.ASCII.GetBytes("MBDPAPI1");
    private static readonly byte[] DpapiEntropy=System.Text.Encoding.UTF8.GetBytes("MayBi.Clipboard.v1");
    private readonly System.Windows.Threading.Dispatcher _ui;
    private readonly HashSet<string> _encryptedImages=new(StringComparer.OrdinalIgnoreCase);
    private static string ProtectText(string text)=>Convert.ToBase64String(ProtectedData.Protect(System.Text.Encoding.UTF8.GetBytes(text),DpapiEntropy,DataProtectionScope.CurrentUser));
    private static string UnprotectText(string enc)=>System.Text.Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(enc),DpapiEntropy,DataProtectionScope.CurrentUser));
    private static byte[] ProtectImage(ReadOnlySpan<byte> png)
    {
        var sealedBytes=ProtectedData.Protect(png.ToArray(),DpapiEntropy,DataProtectionScope.CurrentUser);
        var all=new byte[DpapiMagic.Length+sealedBytes.Length];DpapiMagic.CopyTo(all,0);sealedBytes.CopyTo(all,DpapiMagic.Length);return all;
    }
    private static bool IsProtectedImage(byte[] bytes)=>bytes.Length>DpapiMagic.Length && bytes.AsSpan(0,DpapiMagic.Length).SequenceEqual(DpapiMagic);
    /// <summary>Reads a stored clip image, accepting both encrypted files and older plaintext PNGs.</summary>
    internal static byte[] ReadImageBytes(string path)
    {
        var bytes=File.ReadAllBytes(path);
        return IsProtectedImage(bytes) ? ProtectedData.Unprotect(bytes[DpapiMagic.Length..],DpapiEntropy,DataProtectionScope.CurrentUser) : bytes;
    }
    private void DecryptClips()
    {
        foreach(var clip in Clips)
        {
            if(clip==null || string.IsNullOrEmpty(clip.Enc))continue;
            try { clip.Text=UnprotectText(clip.Enc); }
            catch(Exception ex) when(ex is CryptographicException or FormatException) { clip.Text=""; }
            clip.Enc=null;
        }
    }
    private ClipItem ProtectedCopy(ClipItem clip)
    {
        if(clip.Kind!="text")return clip;
        return new ClipItem{Id=clip.Id,Kind=clip.Kind,Text="",Enc=ProtectText(clip.Text),ImagePath="",Pinned=clip.Pinned,Category=clip.Category,Timestamp=clip.Timestamp};
    }
    /// <summary>Rewrites a legacy plaintext PNG in the cache as an encrypted file (once per path per run).</summary>
    private void EncryptImageInPlace(string path)
    {
        if(!ConfinedImage(path) || _encryptedImages.Contains(path) || !File.Exists(path))return;
        var bytes=File.ReadAllBytes(path);
        if(!IsProtectedImage(bytes))
        {
            var temp=path+".tmp";
            File.WriteAllBytes(temp,ProtectImage(bytes));File.Move(temp,path,true);
        }
        _encryptedImages.Add(path);
    }

    public bool Save()
    {
        if(_disposed)return false;
        try { Normalize(); EncryptImages(); _store.Save("productivity",new ProductivityData{Note=_note,Tasks=Tasks,Shelf=Shelf,Clips=Clips.Where(c=>!IsTemporaryClip(c)).Select(ProtectedCopy).ToList()}); _saved=Content(); return true; }
        catch(Exception ex) { ReportError(ex); return false; }
    }
    /// <summary>Writes the document only when something in it differs from what is on disk, as after a failed write.</summary>
    public bool SaveChanges()
    {
        if(_disposed)return false;
        if(_saved==null || !_saved.SequenceEqual(Content()))return Save();
        try { EncryptImages(); return true; }
        catch(Exception ex) { ReportError(ex); return false; }
    }
    private void EncryptImages() { foreach(var clip in Clips)if(clip.Kind=="image"&&!IsTemporaryClip(clip))EncryptImageInPlace(clip.ImagePath); }
    // What the last load or write left on disk; null when that is not known. Tasks are changed in place by their views,
    // so the values are compared, not a mark that every view would have to set. Texts are shared, not copied.
    private List<object>? _saved;
    private List<object> Content()
    {
        var all=new List<object>{_note};
        foreach(var task in Tasks)all.Add((task.Id,task.Text,task.Done));
        foreach(var file in Shelf)all.Add(file.Path);
        foreach(var clip in Clips)if(!IsTemporaryClip(clip))all.Add((clip.Id,clip.Kind,clip.Text,clip.ImagePath,clip.Pinned,clip.Category,clip.Timestamp));
        return all;
    }

    public bool AddTask(string text)
    {
        if(_disposed || string.IsNullOrWhiteSpace(text) || Tasks.Count>=100)return false;
        Tasks.Add(new(){Text=Bound(text.Trim(),20000)}); Commit(); return true;
    }
    public void CompleteTask(string id)=>SetTaskDone(id,true);
    internal void SetTaskDone(string id,bool done)
    {if(!_disposed && Tasks.Find(t=>t.Id==id) is {} task && task.Done!=done){task.Done=done;Commit();}}
    public void RemoveTask(string id) { if(!_disposed && Tasks.RemoveAll(t=>t.Id==id)>0)Commit(); }
    public int AddFiles(IEnumerable<string> paths)
    {
        if(_disposed || paths==null)return 0;
        int added=0;
        foreach(var path in paths)
        {
            if(Shelf.Count>=40)break;
            var full=CanonicalPath(path);
            if(full==null || Shelf.Any(s=>string.Equals(s.Path,full,StringComparison.OrdinalIgnoreCase)))continue;
            Shelf.Add(new(){Path=full}); added++;
        }
        if(added>0)Commit(); return added;
    }
    public void RemoveFile(string path)
    {
        if(_disposed)return;
        var full=CanonicalPath(path);
        if(full!=null && Shelf.RemoveAll(s=>string.Equals(s.Path,full,StringComparison.OrdinalIgnoreCase))>0)Commit();
    }

    // False when the saved settings could not be read: their defaults must not cut or clear the history that is on disk.
    internal bool SettingsKnown {get;init;}=true;
    // Whether Tasks are the saved ones; a document that could not be read says nothing about them.
    internal bool TasksKnown=>!_store.FellBack("productivity");
    private int clipLimit;
    private bool keepImages=true,skipPasswords=true;
    private IReadOnlyCollection<string> excludedClipApps=Array.Empty<string>();
    internal void ApplyClipboardSettings(Settings settings)
    {
        if(_disposed)return;
        keepImages=settings.ClipboardKeepImages;skipPasswords=settings.ClipboardSkipPasswords;
        excludedClipApps=settings.ClipboardExcludedApps.ToArray();
        int limit=SettingsKnown?settings.ClipboardKeepCount:Settings.ClipboardKeepMaximum;
        if(clipLimit==limit)return;
        clipLimit=limit;
        int before=Clips.Count;TrimClips();if(Clips.Count!=before)Commit();
    }
    // The program that put the data there, or the one in front when Windows does not name an owner.
    private bool CopiedInExcludedApp()
    {
        if(excludedClipApps.Count==0)return false;
        var owner=GetClipboardOwner();
        return ForcedHidePolicy.ListedApp(excludedClipApps,WindowProcess.Executable(owner!=IntPtr.Zero?owner:GetForegroundWindow()));
    }
    private bool MarkedPrivate()=>skipPasswords&&_excludedFormats.Any(f=>f!=0 && IsClipboardFormatAvailable(f));

    public void SetClipboardEnabled(bool enabled)
    {
        if(_disposed)return;
        if(!enabled)
        {
            if(clipboardConfigured && !ClipboardEnabled && !_paused && Clips.Count==0 || !SettingsKnown && !ClipboardEnabled && !_paused)return;
            EndTemporaryClipboard(DateTimeOffset.UtcNow);
            DetachListener(); ClipboardEnabled=false; captureGeneration++; _paused=false; ClearClips();clipboardConfigured=true; Changed?.Invoke(); return;
        }
        if(ClipboardEnabled)return;
        try
        {
            if(_nativeClipboard)
            {
                var parameters=new HwndSourceParameters("MayBiClipboard") { ParentWindow=new IntPtr(-3),WindowStyle=0,Width=0,Height=0 };
                _source=new HwndSource(parameters); _source.AddHook(ClipboardMessage);
                if(!AddClipboardFormatListener(_source.Handle))throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            ClipboardEnabled=true; LastError=null; Changed?.Invoke();
        }
        catch(Exception ex) { DetachListener(); ReportError(ex); Changed?.Invoke(); }
    }

    public void CopyClip(ClipItem item) => TryCopyClip(item);

    public bool TryCopyClip(ClipItem item,string? textVariant=null)
    {
        if(_disposed || !_nativeClipboard || !ClipboardEnabled || item==null)return false;
        var clip=Clips.FirstOrDefault(c=>c.Id==item.Id);
        if(clip==null)return false;
        try
        {
            _writingClipboard=true;
            if(clip.Kind=="text")
            {
                // Only the original or a form the history itself offers can be written.
                if(textVariant!=null && !SmartClipboard.IsOfferedText(clip,textVariant))return false;
                // SetText exports only Unicode text, without HTML/RTF or simulated paste.
                System.Windows.Clipboard.SetText(textVariant ?? clip.Text);
            }
            else
            {
                var bitmap=LoadClipImage(clip);
                if(bitmap==null)return false;
                System.Windows.Clipboard.SetImage(bitmap);
            }
            _lastWriteSequence=clipboardSequence();if(IsTemporaryClip(clip))TrackTemporaryClipboard(_lastWriteSequence);LastError=null; return true;
        }
        catch(Exception ex) { ReportError(ex); return false; }
        finally { _writingClipboard=false; }
    }

    public BitmapSource? LoadClipImage(ClipItem item,int decodeWidth=0)
    {
        if(_disposed || !ClipboardEnabled || item==null)return null;
        var clip=Clips.FirstOrDefault(c=>c.Id==item.Id && c.Kind=="image");
        if(clip==null)return null;
        try
        {
            if(IsTemporaryClip(clip))return ReadTemporaryImage(clip.Id,decodeWidth);
            if(!ValidImageFile(clip.ImagePath))return null;
            string thumbnailKey=clip.Id+"|"+decodeWidth+"|"+File.GetLastWriteTimeUtc(clip.ImagePath).Ticks;
            if(decodeWidth>0 && thumbnails.Get(thumbnailKey) is BitmapSource cached)return cached;
            using var stream=new MemoryStream(ReadImageBytes(clip.ImagePath),writable:false);
            if(decodeWidth>0)
            {
                var thumbnail=DisplayThumbnail.Decode(stream,decodeWidth);thumbnails.Add(thumbnailKey,thumbnail);return thumbnail;
            }
            var decoder=new PngBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            var bitmap=decoder.Frames[0]; bitmap.Freeze(); return bitmap;
        }
        catch(Exception ex) { ReportError(ex); return null; }
    }

    public ClipImageInfo? GetClipImageInfo(ClipItem item)
    {
        if(_disposed || !ClipboardEnabled || item==null)return null;
        var clip=Clips.FirstOrDefault(c=>c.Id==item.Id && c.Kind=="image");
        if(clip==null)return null;
        try
        {
            bool temporary=IsTemporaryClip(clip);
            var file=temporary ? null : GetImageFile(clip.ImagePath);
            if(!temporary && file==null){_clipImageInfo.Remove(clip.Id);return null;}
            (string? Path,long Length,DateTime Modified) version=file==null ? default : (file.FullName,file.Length,file.LastWriteTimeUtc);
            if(_clipImageInfo.TryGetValue(clip.Id,out var cached) && cached.Version==version)return cached.Info;
            _clipImageInfo.Remove(clip.Id);
            byte[] png;
            if(file!=null)png=ReadImageBytes(file.FullName);
            else if(temporaryImages.TryGetValue(clip.Id,out var payload))png=payload.Bytes;
            else return null;
            if(png.Length>MaxImageBytes)return null;
            using var stream=new MemoryStream(png,writable:false);
            var decoder=new PngBitmapDecoder(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
            if(decoder.Frames.Count!=1)return null;
            var frame=decoder.Frames[0];
            int width=frame.PixelWidth,height=frame.PixelHeight;
            if(width<=0 || height<=0 || (long)width*height>25000000)return null;
            var info=new ClipImageInfo(width,height,png.LongLength);
            _clipImageInfo[clip.Id]=(version,info);return info;
        }
        catch(Exception ex) { ReportError(ex); return null; }
    }

    public bool SaveClipImage(ClipItem item,string destination)
    {
        var bitmap=LoadClipImage(item);
        if(bitmap==null)return false;
        try
        {
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var encoded=new MemoryStream();encoder.Save(encoded);encoded.Position=0;
            FreshTempFile.Replace(encoded,destination); LastError=null; return true;
        }
        catch(Exception ex) { ReportError(ex); return false; }
    }

    public void SetClipCategory(string id,string category)
    {
        if(_disposed)return;
        var clip=Clips.FirstOrDefault(c=>c.Id==id);if(clip==null)return;
        clip.Category=Bound(category.Trim(),60);if(IsTemporaryClip(clip))Changed?.Invoke();else Commit();
    }
    public void ToggleClipPin(string id)
    {
        if(_disposed)return;
        var clip=Clips.FirstOrDefault(c=>c.Id==id);
        if(clip==null || IsTemporaryClip(clip) || (!clip.Pinned && Clips.Count(c=>c.Pinned)>=20))return;
        clip.Pinned=!clip.Pinned; TrimClips(); Commit();
    }
    public void RemoveClip(string id)
    {
        if(_disposed)return;
        var clip=Clips.FirstOrDefault(c=>c.Id==id);
        if(clip==null)return;
        Clips.Remove(clip);thumbnails.Clear();_clipImageInfo.Remove(id);
        if(IsTemporaryClip(clip)){ForgetTemporaryClip(clip);Changed?.Invoke();}
        else{DeleteImage(clip.ImagePath);Commit();}
    }
    /// <summary>Removes everything except pinned items. Returns how many items went.</summary>
    public int ClearUnpinnedClips()
    {
        if(_disposed)return 0;
        var gone=Clips.Where(c=>!c.Pinned||IsTemporaryClip(c)).ToArray();if(gone.Length==0)return 0;
        foreach(var clip in gone){Clips.Remove(clip);_clipImageInfo.Remove(clip.Id);if(IsTemporaryClip(clip))ForgetTemporaryClip(clip);else DeleteImage(clip.ImagePath);}
        thumbnails.Clear();PurgeOrphanImages();Commit();return gone.Length;
    }
    /// <summary>Puts back a text item that was just removed, at its old place. Images and temporary items cannot come back.</summary>
    public bool RestoreClip(ClipItem item,int index)
    {
        if(_disposed || !ClipboardEnabled || item==null || item.Kind!="text" || string.IsNullOrEmpty(item.Text) || Clips.Any(c=>c.Id==item.Id || c.Kind=="text" && c.Text==item.Text))return false;
        if(item.Pinned && Clips.Count(c=>c.Pinned)>=20)item.Pinned=false;
        Clips.Insert(Math.Clamp(index,0,Clips.Count),item);TrimClips();Commit();return Clips.Contains(item);
    }
    public void ClearClips()
    {
        if(_disposed)return;
        foreach(var clip in Clips)if(IsTemporaryClip(clip))ForgetTemporaryClip(clip);else DeleteImage(clip.ImagePath);
        Clips.Clear();thumbnails.Clear();_clipImageInfo.Clear(); _imageHashes.Clear(); PurgeOrphanImages(); Commit();
    }

    internal bool IngestText(string? text)
    {
        if(_disposed || !ClipboardEnabled || _paused || string.IsNullOrWhiteSpace(text))return false;
        var value=Bound(text,20000);
        // Short numeric codes (OTP/PIN style) are almost always secrets; never keep them in history.
        var trimmed=value.Trim();
        if(skipPasswords && trimmed.Length is>=4 and <=8 && trimmed.All(char.IsAsciiDigit))return false;
        bool temporary=TemporaryClipboardEndsAt.HasValue;
        var duplicate=Clips.FirstOrDefault(c=>c.Kind=="text" && c.Text==value&&IsTemporaryClip(c)==temporary);
        if(duplicate!=null) { Touch(duplicate); return false; }
        var item=new ClipItem{Kind="text",Text=value};
        if(temporary)temporaryClipIds.Add(item.Id);
        Clips.Insert(0,item);TrimClips();if(temporary)Changed?.Invoke();else Commit();return true;
    }
    internal bool IngestImage(byte[]? png)=>png!=null && IngestImage(new ArraySegment<byte>(png));
    internal bool IngestImage(ArraySegment<byte> png,bool lasting=false)
    {
        if(_disposed || !ClipboardEnabled || _paused || !keepImages || png.Array==null || png.Count==0 || png.Count>MaxImageBytes)return false;
        string? path=null;
        try
        {
            using(var input=new MemoryStream(png.Array,png.Offset,png.Count,false))
            {
                var decoder=new PngBitmapDecoder(input,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                if(decoder.Frames.Count!=1 || (long)decoder.Frames[0].PixelWidth*decoder.Frames[0].PixelHeight>25000000)return false;
            }
            var hash=Convert.ToHexString(SHA256.HashData(png.AsSpan()));
            if(TemporaryClipboardEndsAt.HasValue&&!lasting)return AddTemporaryImage(png,hash);
            foreach(var clip in Clips.Where(c=>c.Kind=="image"))
            {
                if(!_imageHashes.TryGetValue(clip.ImagePath,out var existing) && ValidImageFile(clip.ImagePath))
                {
                    // A restored history may contain dozens of multi-megabyte PNGs.
                    // Hash existing files in place rather than allocating a full array for each.
                    _imageHashes[clip.ImagePath]=existing=Convert.ToHexString(SHA256.HashData(ReadImageBytes(clip.ImagePath)));
                }
                if(existing==hash) { Touch(clip); return false; }
            }
            EnsureCache();
            path=System.IO.Path.Combine(_cache,Guid.NewGuid().ToString("N")+".png");
            using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))file.Write(ProtectImage(png.AsSpan()));
            _imageHashes[path]=hash;_encryptedImages.Add(path);
            // Just encoded and written here: the list does not need to decrypt and decode it to trust it.
            if(GetImageFile(path) is {} written)_validatedImages[path]=(written.Length,written.LastWriteTimeUtc);
            Clips.Insert(0,new(){Kind="image",ImagePath=path}); TrimClips(); Commit(); return true;
        }
        catch(Exception ex) { if(path!=null)DeleteImage(path); ReportError(ex); return false; }
    }

    private IntPtr ClipboardMessage(IntPtr hwnd,int message,IntPtr wparam,IntPtr lparam,ref bool handled)
    {
        if(message!=0x031D || !ClipboardEnabled || _paused || _writingClipboard || _disposed)return IntPtr.Zero;
        try
        {
            TickTemporaryClipboard(DateTimeOffset.UtcNow);
            var sequence=clipboardSequence();
            var capture=CopiedNow();
            if(sequence!=0 && sequence==_lastWriteSequence)return IntPtr.Zero;
            if(MarkedPrivate() || CopiedInExcludedApp())return IntPtr.Zero;
            var data=System.Windows.Clipboard.GetDataObject();
            if(data==null)return IntPtr.Zero;
            string? text=null; ArraySegment<byte> png=default;
            if(data.GetDataPresent(DataFormats.UnicodeText))text=data.GetData(DataFormats.UnicodeText) as string;
            else if(keepImages && data.GetDataPresent(DataFormats.Bitmap) && data.GetData(DataFormats.Bitmap) is BitmapSource bitmap)
            {
                if((long)bitmap.PixelWidth*bitmap.PixelHeight>25000000)return IntPtr.Zero;
                if(!bitmap.IsFrozen){if(!bitmap.CanFreeze)return IntPtr.Zero;bitmap.Freeze();}
                _=CaptureImage(bitmap,capture);
                return IntPtr.Zero;
            }
            // Delayed-rendering clipboard owners can change while data is fetched.
            // Reject that notification instead of recording a new owner's protected data.
            if(!StillWanted(capture) || MarkedPrivate())return IntPtr.Zero;
            if(!string.IsNullOrWhiteSpace(text)){TrackTemporaryClipboard(sequence);IngestText(text);}
            else if(png.Array!=null&&png.Count!=0){TrackTemporaryClipboard(sequence);IngestImage(png);}
        }
        catch(Exception ex) { ReportError(ex); }
        return IntPtr.Zero;
    }

    // Copied at this clipboard sequence, while capture was on and in this temporary session (0: the lasting history).
    internal readonly record struct ClipboardCapture(uint Sequence,int Generation,int Session);
    private int captureGeneration;
    private readonly Func<uint> clipboardSequence;
    private readonly Func<uint,bool>? emptyClipboard;
    internal ClipboardCapture CopiedNow()=>new(clipboardSequence(),captureGeneration,temporarySession);
    // A newer clipboard change, the end of its temporary session, or capture paused or switched off since makes a capture void.
    private bool StillWanted(ClipboardCapture capture)=>!_disposed && ClipboardEnabled && !_paused && capture.Generation==captureGeneration
        && (capture.Session==0 || capture.Session==temporarySession) && capture.Sequence==clipboardSequence();
    // PNG encoding and hashing are heavy: the frozen bitmap is finished on a worker thread. The session learns the
    // sequence before that, so that ending it meanwhile still clears the picture from the Windows clipboard.
    internal System.Threading.Tasks.Task CaptureImage(BitmapSource bitmap,ClipboardCapture capture)
    {
        if(!StillWanted(capture))return System.Threading.Tasks.Task.CompletedTask;
        if(capture.Session!=0)TrackTemporaryClipboard(capture.Sequence);
        var ui=_ui;
        return System.Threading.Tasks.Task.Run(()=>
        {
            try
            {
                var encoder=new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var stream=new MemoryStream(); encoder.Save(stream);
                if(stream.Length>MaxImageBytes || !stream.TryGetBuffer(out var buffer))return;
                ui.BeginInvoke(new Action(()=>{if(StillWanted(capture) && !MarkedPrivate())IngestImage(buffer,capture.Session==0);}));
            }
            catch(Exception ex) { try{ui.BeginInvoke(new Action(()=>ReportError(ex)));}catch(InvalidOperationException){} }
        });
    }

    private void Touch(ClipItem item) { item.Timestamp=DateTimeOffset.UtcNow;Clips.Remove(item);Clips.Insert(0,item);if(IsTemporaryClip(item))Changed?.Invoke();else Commit(); }
    private void Commit() { Save(); Changed?.Invoke(); }
    private void ReportError(Exception error) { LastError=error.Message; _log(error); }
    private static string Bound(string? text,int limit) => text==null ? "" : text.Length>limit ? text[..limit] : text;
    private static string? CanonicalPath(string? path)
    {
        if(string.IsNullOrWhiteSpace(path))return null;
        try { return System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(path)); }
        catch(Exception ex) when(ex is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
    }
    private void Normalize()
    {
        _note=Bound(_note,50000);
        var tasks=Tasks.Where(t=>t!=null && !string.IsNullOrWhiteSpace(t.Text)).Take(100).ToList();
        var ids=new HashSet<string>(StringComparer.Ordinal);
        foreach(var task in tasks) { if(string.IsNullOrWhiteSpace(task.Id) || !ids.Add(task.Id)) { task.Id=Guid.NewGuid().ToString("N"); ids.Add(task.Id); } task.Text=Bound(task.Text,20000); }
        Tasks.Clear(); Tasks.AddRange(tasks);
        var shelf=Shelf.Where(s=>s!=null).Select(s=>CanonicalPath(s.Path)).Where(p=>p!=null).Distinct(StringComparer.OrdinalIgnoreCase).Take(40).Select(p=>new ShelfItem{Path=p!}).ToList();
        Shelf.Clear(); Shelf.AddRange(shelf);
        var clips=Clips.Where(c=>c!=null&&(IsTemporaryClip(c)||c.Kind=="text"&&!string.IsNullOrWhiteSpace(c.Text)||c.Kind=="image"&&ValidImageFile(c.ImagePath))).OrderByDescending(c=>c.Timestamp).ToList();
        Clips.Clear();ids.Clear();var texts=new HashSet<string>(StringComparer.Ordinal);var images=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var clip in clips)
        {
            if(IsTemporaryClip(clip)){Clips.Add(clip);continue;}
            clip.Category=Bound((clip.Category??"").Trim(),60);
            clip.Text=clip.Kind=="text" ? Bound(clip.Text,20000) : "";
            if(clip.Kind=="text") { clip.ImagePath=""; if(!texts.Add(clip.Text))continue; }
            else { clip.ImagePath=System.IO.Path.GetFullPath(clip.ImagePath); if(!images.Add(clip.ImagePath))continue; }
            if(string.IsNullOrWhiteSpace(clip.Id) || !ids.Add(clip.Id)) { clip.Id=Guid.NewGuid().ToString("N"); ids.Add(clip.Id); }
            Clips.Add(clip);
        }
        TrimClips();
        foreach(var id in _clipImageInfo.Keys.Where(id=>!ids.Contains(id)&&!temporaryClipIds.Contains(id)).ToArray())_clipImageInfo.Remove(id);
    }
    private void TrimClips()
    {
        int pinned=0,regular=0,temporary=0;long imageBytes=0;
        foreach(var clip in Clips.ToArray())
        {
            if(IsTemporaryClip(clip))
            {
                if(temporaryImages.TryGetValue(clip.Id,out var payload))imageBytes+=payload.Bytes.Length;
                if(++temporary<=TemporaryClipLimit&&imageBytes<=TemporaryImageLimit)continue;
                Clips.Remove(clip);ForgetTemporaryClip(clip);continue;
            }
            if(clip.Pinned ? ++pinned<=20 : ++regular<=clipLimit)continue;
            Clips.Remove(clip);thumbnails.Clear();_clipImageInfo.Remove(clip.Id); DeleteImage(clip.ImagePath);
        }
    }
    private void EnsureCache()
    {
        Directory.CreateDirectory(_cache);
        if((File.GetAttributes(_cache)&FileAttributes.ReparsePoint)!=0)throw new IOException("The clipboard cache folder cannot be a link.");
    }
    private bool ConfinedImage(string? path)
    {
        if(string.IsNullOrEmpty(path))return false;
        try
        {
            var full=System.IO.Path.GetFullPath(path);
            return string.Equals(System.IO.Path.GetDirectoryName(full),_cache,StringComparison.OrdinalIgnoreCase)
                && string.Equals(System.IO.Path.GetExtension(full),".png",StringComparison.OrdinalIgnoreCase)
                && Guid.TryParseExact(System.IO.Path.GetFileNameWithoutExtension(full),"N",out _)
                && (!Directory.Exists(_cache) || (File.GetAttributes(_cache)&FileAttributes.ReparsePoint)==0);
        }
        catch(Exception ex) when(ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException) { return false; }
    }
    private FileInfo? GetImageFile(string? path)
    {
        if(!ConfinedImage(path))return null;
        var file=new FileInfo(path!);
        return file.Exists && file.Length>0 && file.Length<=MaxImageBytes+4096 && (file.Attributes&FileAttributes.ReparsePoint)==0 ? file : null;
    }
    // How many times a stored picture was read back and decoded.
    internal int ImageChecks{get;private set;}
    private bool ValidImageFile(string? path)
    {
        try
        {
            var file=GetImageFile(path);
            if(file==null)return false;
            var version=(file.Length,file.LastWriteTimeUtc);
            if(_validatedImages.TryGetValue(path!,out var validated) && validated==version)return true;
            ImageChecks++;
            var plain=ReadImageBytes(path!);
            if(plain.Length>MaxImageBytes)return false;
            using var stream=new MemoryStream(plain,writable:false);
            var decoder=new PngBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            if(decoder.Frames.Count!=1 || (long)decoder.Frames[0].PixelWidth*decoder.Frames[0].PixelHeight>25000000)return false;
            _validatedImages[path!]=version; return true;
        }
        catch(Exception ex) { ReportError(ex); return false; }
    }
    private void DeleteImage(string? path)
    {
        if(!ConfinedImage(path))return;
        try { File.Delete(path!); _imageHashes.Remove(path!); _validatedImages.Remove(path!); }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { ReportError(ex); }
    }
    private void PurgeOrphanImages()
    {
        if(!Directory.Exists(_cache))return;
        try
        {
            if((File.GetAttributes(_cache)&FileAttributes.ReparsePoint)!=0)return;
            var retained=Clips.Where(c=>c.Kind=="image").Select(c=>c.ImagePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach(var path in Directory.EnumerateFiles(_cache,"*.png"))if(!retained.Contains(path))DeleteImage(path);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { ReportError(ex); }
    }
    private void DetachListener()
    {
        if(_source==null)return;
        try { RemoveClipboardFormatListener(_source.Handle); _source.RemoveHook(ClipboardMessage); _source.Dispose(); }
        catch(Exception ex) { ReportError(ex); }
        finally { _source=null; }
    }
    public void Dispose()
    {
        if(_disposed)return;
        EndTemporaryClipboard(DateTimeOffset.UtcNow);Save();DetachListener();thumbnails.Clear();_clipImageInfo.Clear();ClipboardEnabled=false;_disposed=true;
    }
    [DllImport("user32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool AddClipboardFormatListener(IntPtr hwnd);
    [DllImport("user32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] private static extern IntPtr GetClipboardOwner();
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern uint RegisterClipboardFormat(string name);
    [DllImport("user32.dll")] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool IsClipboardFormatAvailable(uint format);
}
