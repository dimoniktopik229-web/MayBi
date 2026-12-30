using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows.Media.Imaging;

namespace MayBi;

public sealed partial class Settings
{
    public int ClipboardTemporaryMinutes {get;set;}=10;
    public bool ClipboardTemporaryClearOnLock {get;set;}=true;
}

public sealed partial class ProductivityService
{
    private const int TemporaryClipLimit=12;
    private const long TemporaryImageLimit=32*1024*1024;
    private readonly HashSet<string> temporaryClipIds=new(StringComparer.Ordinal);
    private readonly Dictionary<string,(byte[] Bytes,string Hash)> temporaryImages=new(StringComparer.Ordinal);
    private bool temporaryClearOnLock;
    private uint temporaryClipboardSequence;
    // A new number for every session, 0 between them.
    private int temporarySession,temporarySessions;
    private uint pendingClearSequence;
    private DateTimeOffset pendingClearUntil;
    internal DateTimeOffset? TemporaryClipboardEndsAt {get;private set;}
    internal bool IsTemporaryClip(ClipItem item)=>temporaryClipIds.Contains(item.Id);
    internal static int TemporaryMinutes(int value)=>value is 5 or 10 or 30?value:10;

    internal bool BeginTemporaryClipboard(int minutes,bool clearOnLock,DateTimeOffset now)
    {
        if(_disposed||!ClipboardEnabled||_paused||TemporaryClipboardEndsAt.HasValue)return false;
        TemporaryClipboardEndsAt=now.AddMinutes(TemporaryMinutes(minutes));
        temporarySession=++temporarySessions;temporaryClearOnLock=clearOnLock;temporaryClipboardSequence=0;
        Changed?.Invoke();return true;
    }

    internal void TickTemporaryClipboard(DateTimeOffset now,bool locked=false)
    {
        if(TemporaryClipboardEndsAt is DateTimeOffset due&&(due<=now||locked&&temporaryClearOnLock))EndTemporaryClipboard(now);
        if(pendingClearSequence!=0)TryClearTemporaryWindowsClipboard(now);
    }

    internal void EndTemporaryClipboard(DateTimeOffset now)
    {
        if(!TemporaryClipboardEndsAt.HasValue)return;
        TemporaryClipboardEndsAt=null;temporarySession=0;temporaryClearOnLock=false;
        Clips.RemoveAll(IsTemporaryClip);
        foreach(var image in temporaryImages){CryptographicOperations.ZeroMemory(image.Value.Bytes);_clipImageInfo.Remove(image.Key);}
        temporaryImages.Clear();temporaryClipIds.Clear();thumbnails.Clear();
        if(temporaryClipboardSequence!=0){pendingClearSequence=temporaryClipboardSequence;pendingClearUntil=now.AddSeconds(12);}
        temporaryClipboardSequence=0;
        TryClearTemporaryWindowsClipboard(now);
        Changed?.Invoke();
    }

    private void TrackTemporaryClipboard(uint sequence)
    {
        if(TemporaryClipboardEndsAt.HasValue&&sequence!=0&&sequence==clipboardSequence())temporaryClipboardSequence=sequence;
    }

    // Another part of MayBi borrowed the clipboard and gave the same content back under a new number.
    internal void ClipboardReturned(uint before,uint after)
    {
        if(SameTemporaryClipboard(before,temporaryClipboardSequence))temporaryClipboardSequence=after;
        if(SameTemporaryClipboard(before,pendingClearSequence))pendingClearSequence=after;
    }

    private void TryClearTemporaryWindowsClipboard(DateTimeOffset now)
    {
        if(pendingClearSequence==0)return;
        if(emptyClipboard==null||now>pendingClearUntil||!SameTemporaryClipboard(pendingClearSequence,clipboardSequence())
            ||emptyClipboard(pendingClearSequence))pendingClearSequence=0;
    }
    // False when another program holds the clipboard: the next tick tries again.
    private bool EmptyWindowsClipboard(uint expected)
    {
        if(!OpenTemporaryClipboard(_source?.Handle??IntPtr.Zero))return false;
        try{return !SameTemporaryClipboard(expected,GetClipboardSequenceNumber())||EmptyTemporaryClipboard();}
        finally{CloseTemporaryClipboard();}
    }
    internal static bool SameTemporaryClipboard(uint expected,uint actual)=>expected!=0&&expected==actual;

    private void ForgetTemporaryClip(ClipItem item)
    {
        temporaryClipIds.Remove(item.Id);
        _clipImageInfo.Remove(item.Id);
        if(temporaryImages.Remove(item.Id,out var data))CryptographicOperations.ZeroMemory(data.Bytes);
    }

    private bool AddTemporaryImage(ArraySegment<byte> png,string hash)
    {
        var duplicate=Clips.FirstOrDefault(item=>temporaryImages.TryGetValue(item.Id,out var payload)&&payload.Hash==hash);
        if(duplicate!=null){Touch(duplicate);return false;}
        var item=new ClipItem{Kind="image"};
        temporaryImages.Add(item.Id,(png.AsSpan().ToArray(),hash));
        temporaryClipIds.Add(item.Id);Clips.Insert(0,item);TrimClips();Changed?.Invoke();return true;
    }

    private BitmapSource? ReadTemporaryImage(string id,int decodeWidth)
    {
        if(!temporaryImages.TryGetValue(id,out var payload))return null;
        using var stream=new MemoryStream(payload.Bytes,writable:false);
        if(decodeWidth>0)return DisplayThumbnail.Decode(stream,decodeWidth);
        var bitmap=new PngBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames[0];
        bitmap.Freeze();return bitmap;
    }

    [DllImport("user32.dll",EntryPoint="OpenClipboard")] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool OpenTemporaryClipboard(IntPtr window);
    [DllImport("user32.dll",EntryPoint="EmptyClipboard")] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool EmptyTemporaryClipboard();
    [DllImport("user32.dll",EntryPoint="CloseClipboard")] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool CloseTemporaryClipboard();
}
