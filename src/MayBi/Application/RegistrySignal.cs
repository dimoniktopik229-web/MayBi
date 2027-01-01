using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace MayBi;

// Tells when something under a key of the current user changes, so nobody has to read it again and again.
// The notice comes on a pool thread.
internal sealed class RegistrySignal:IDisposable
{
    private const int NameAndValue=1|4,ThreadAgnostic=0x10000000;
    private readonly Action changed;
    private readonly AutoResetEvent signal=new(false);
    private RegistryKey? key;
    private RegisteredWaitHandle? wait;
    private int disposed;
    // False when Windows refused, or the key is not there: then the caller has to ask by itself.
    internal bool Working {get;private set;}

    internal RegistrySignal(string path,Action changed)
    {
        this.changed=changed;
        try{key=Registry.CurrentUser.OpenSubKey(path,writable:false);}
        catch(Exception ex)when(ex is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException){}
        if(key==null||!Arm())return;
        Working=true;
        wait=ThreadPool.RegisterWaitForSingleObject(signal,(_,_)=>{if(Volatile.Read(ref disposed)!=0)return;Working=Arm();this.changed();},null,Timeout.Infinite,false);
    }
    private bool Arm()
    {
        try{return key is {} open&&RegNotifyChangeKeyValue(open.Handle,true,NameAndValue|ThreadAgnostic,signal.SafeWaitHandle,true)==0;}
        catch(ObjectDisposedException){return false;}
    }
    public void Dispose()
    {
        if(Interlocked.Exchange(ref disposed,1)!=0)return;
        Working=false;wait?.Unregister(null);key?.Dispose();key=null;signal.Dispose();
    }
    [DllImport("advapi32.dll")]private static extern int RegNotifyChangeKeyValue(SafeRegistryHandle key,bool subtree,int filter,SafeWaitHandle signal,bool asynchronous);
}
