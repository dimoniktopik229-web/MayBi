namespace MayBi;

// Download notices are queued after the filesystem event and can cover the
// compact pet for several seconds. Wait for the existing clock/visibility state
// rather than spending a rare scene invisibly behind the banner.
internal sealed class PetDeferredDownload
{
    private long expires,notBefore;
    internal void Queue(long now){expires=now+30000;notBefore=now+300;}
    internal void Clear(){expires=notBefore=0;}
    internal bool Take(long now,bool visibleIdle,bool priority)
    {
        if(expires==0)return false;
        if(priority||now>expires){Clear();return false;}
        if(now<notBefore||!visibleIdle)return false;
        Clear();return true;
    }
}
