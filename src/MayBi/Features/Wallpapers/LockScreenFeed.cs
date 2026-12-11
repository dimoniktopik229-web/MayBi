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
    internal const int HeaderSize=4096,PathOffset=48,PathMax=1024,DemandOffset=44,IdentityOffset=2104;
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
    internal uint Placement {get;private set;}=uint.MaxValue;
    internal ulong Identity {get;private set;}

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
            uint tick;
            try{tick=view.ReadUInt32(DemandOffset);}catch(ObjectDisposedException){return false;}
            if(tick==0)return false;
            uint age=unchecked((uint)Environment.TickCount-tick);
            return age<DemandWindow.TotalMilliseconds;
        }
    }

    // MayBi placement names -> mod fit codes (0 cover, 1 stretch, 2 fit, 3 center).
    internal static uint PlacementCode(string? placement)=>placement switch{"Fill"=>0u,"Stretch"=>1u,"Fit"=>2u,"Center"=>3u,_=>uint.MaxValue};

    internal void SetMode(LockScreenFeedMode mode,string path="",string? placement=null,string? identity=null)
    {
        if(disposed)return;
        if(mode==LockScreenFeedMode.File&&(path.Length==0||path.Length>=PathMax||path.Contains('\0')))mode=LockScreenFeedMode.None;
        if(mode!=LockScreenFeedMode.File)path="";
        uint code=mode==LockScreenFeedMode.None?uint.MaxValue:PlacementCode(placement);
        // Lets the mod tell whether its recorded boot loop still shows this wallpaper.
        ulong id=mode==LockScreenFeedMode.None||string.IsNullOrEmpty(identity)?0:IdentityHash(identity+"|"+code);
        try
        {
            lock(sync)
            {
                if(disposed||(Mode==mode&&Path==path&&Placement==code&&Identity==id))return;
                BeginWrite();WriteMode(mode,path,code);view.Write(IdentityOffset,id);Identity=id;EndWrite();
            }
        }
        catch(Exception ex) when(ex is ObjectDisposedException or UnauthorizedAccessException or System.IO.IOException){}
    }

    // Copies one BGRA frame (top-down, stride = width*4) when the lock screen wants it.
    internal bool Publish(byte[] frame,int width,int height)
    {
        if(disposed||Mode!=LockScreenFeedMode.Frames||!Demanded)return false;
        if(width<16||height<16||width>MaximumWidth||height>MaximumHeight)return false;
        int bytes=width*height*4;if(frame.Length<bytes)return false;
        // Runs on the scene reader thread: never let a closing feed throw into it.
        try
        {
            lock(sync)
            {
                if(disposed||Mode!=LockScreenFeedMode.Frames)return false;
                BeginWrite();
                try
                {
                    view.Write(20,(uint)width);view.Write(24,(uint)height);view.Write(28,(uint)(width*4));
                    view.WriteArray(HeaderSize,frame,0,bytes);
                }
                finally{EndWrite();}
            }
            return true;
        }
        catch(Exception ex) when(ex is ObjectDisposedException or UnauthorizedAccessException or System.IO.IOException){return false;}
    }

    // FNV-1a, never 0 (0 means unknown to the mod).
    internal static ulong IdentityHash(string text)
    {
        ulong hash=14695981039346656037UL;
        foreach(char c in text){hash^=c;hash*=1099511628211UL;}
        return hash==0?1:hash;
    }

    private void WriteMode(LockScreenFeedMode mode,string path,uint placement=uint.MaxValue)
    {
        view.Write(16,(uint)mode);view.Write(32,placement);
        var chars=path.ToCharArray();
        view.WriteArray(PathOffset,chars,0,chars.Length);
        if(chars.Length<PathMax)view.Write(PathOffset+chars.Length*2,(char)0);
        view.Write(36,(uint)chars.Length);
        Mode=mode;Path=path;Placement=placement;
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
