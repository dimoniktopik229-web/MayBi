using System;
using System.IO.MemoryMappedFiles;
using System.Threading;

namespace MayBi;

internal enum LockScreenFeedMode:uint { None=0, File=1, Frames=2 }

// Hand-off to MayBi's lock screen mod (native/LockScreenMod), which runs inside
// LogonUI.exe in this same Windows session. The section lives in the session's
// own namespace (Local\), is created with the user's default security (the
// user and SYSTEM), and holds no secrets: only the wallpaper path or pixels.
// Layout must match MayBiFeedView in maybi-lock-screen-live-wallpaper.wh.cpp.
internal sealed class LockScreenFeed:IDisposable
{
    internal const string Name="Local\\MayBiLockScreenFeed";
    internal const uint Magic=0x534C424D; // "MBLS"
    internal const int HeaderSize=4096,PathOffset=48,PathMax=1024,DemandOffset=44;
    internal const int MaximumWidth=3840,MaximumHeight=2160;
    internal const long Capacity=HeaderSize+(long)MaximumWidth*MaximumHeight*4;
    private static readonly TimeSpan DemandWindow=TimeSpan.FromMilliseconds(2500);
    private readonly object sync=new();
    private readonly MemoryMappedFile map;
    private readonly MemoryMappedViewAccessor view;
    private long sequence;
    private bool disposed;
    internal LockScreenFeedMode Mode {get;private set;}
    internal string Path {get;private set;}="";

    internal LockScreenFeed()
    {
        // Pagefile-backed: pages are only committed when frames are written.
        map=MemoryMappedFile.CreateOrOpen(Name,Capacity,MemoryMappedFileAccess.ReadWrite);
        try{view=map.CreateViewAccessor(0,Capacity,MemoryMappedFileAccess.ReadWrite);}
        catch{map.Dispose();throw;}
        lock(sync)
        {
            sequence=view.ReadInt64(8);if((sequence&1)!=0)sequence++;
            view.Write(0,Magic);view.Write(4,1u);view.Write(8,sequence);
            view.Write(40,(uint)Environment.ProcessId);
            WriteMode(LockScreenFeedMode.None,"");
        }
    }

    // True while a lock screen asked for frames in the last couple of seconds.
    internal bool Demanded
    {
        get
        {
            if(disposed)return false;
            uint tick=view.ReadUInt32(DemandOffset);if(tick==0)return false;
            uint age=unchecked((uint)Environment.TickCount-tick);
            return age<DemandWindow.TotalMilliseconds;
        }
    }

    internal void SetMode(LockScreenFeedMode mode,string path="")
    {
        if(disposed)return;
        if(mode==LockScreenFeedMode.File&&(path.Length==0||path.Length>=PathMax||path.Contains('\0')))mode=LockScreenFeedMode.None;
        if(mode!=LockScreenFeedMode.File)path="";
        lock(sync)
        {
            if(Mode==mode&&Path==path)return;
            BeginWrite();WriteMode(mode,path);EndWrite();
        }
    }

    // Copies one BGRA frame (top-down, stride = width*4) when the lock screen wants it.
    internal bool Publish(byte[] frame,int width,int height)
    {
        if(disposed||Mode!=LockScreenFeedMode.Frames||!Demanded)return false;
        if(width<16||height<16||width>MaximumWidth||height>MaximumHeight)return false;
        int bytes=width*height*4;if(frame.Length<bytes)return false;
        lock(sync)
        {
            if(disposed)return false;
            BeginWrite();
            view.Write(20,(uint)width);view.Write(24,(uint)height);view.Write(28,(uint)(width*4));
            view.WriteArray(HeaderSize,frame,0,bytes);
            EndWrite();
        }
        return true;
    }

    private void WriteMode(LockScreenFeedMode mode,string path)
    {
        view.Write(16,(uint)mode);
        var chars=path.ToCharArray();
        view.WriteArray(PathOffset,chars,0,chars.Length);
        if(chars.Length<PathMax)view.Write(PathOffset+chars.Length*2,(char)0);
        view.Write(36,(uint)chars.Length);
        Mode=mode;Path=path;
    }
    // Odd sequence = writing. The reader copies, then rejects the copy if the
    // sequence moved, so it never shows a half-written frame.
    private void BeginWrite(){view.Write(8,++sequence);Thread.MemoryBarrier();}
    private void EndWrite(){Thread.MemoryBarrier();view.Write(8,++sequence);}

    public void Dispose()
    {
        lock(sync)
        {
            if(disposed)return;
            try{BeginWrite();WriteMode(LockScreenFeedMode.None,"");EndWrite();}catch(Exception ex) when(ex is ObjectDisposedException or UnauthorizedAccessException){}
            disposed=true;view.Dispose();map.Dispose();
        }
    }
}
