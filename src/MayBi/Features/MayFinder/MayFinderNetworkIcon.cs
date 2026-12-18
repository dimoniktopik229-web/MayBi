using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal readonly record struct NetworkProcessIdentity(int Pid,long Created,string Path);
internal sealed class NetworkProcessIconCache
{
    private readonly Dictionary<(int Pid,long Created),(Task<ImageSource?> Image,long RequestedAt)> cache=new();
    private readonly Queue<(int Pid,long Created)> order=new();
    private readonly Func<NetworkProcessIdentity,Task<ImageSource?>> load;
    internal NetworkProcessIconCache(Func<NetworkProcessIdentity,Task<ImageSource?>> load)=>this.load=load;
    internal Task<ImageSource?> Get(NetworkProcessIdentity identity)=>Get(identity,Environment.TickCount64);
    internal Task<ImageSource?> Get(NetworkProcessIdentity identity,long now)
    {
        lock(cache)
        {
            var key=(identity.Pid,identity.Created);
            bool cached=cache.TryGetValue(key,out var entry);
            if(cached)
            {
                // Recheck misses periodically. AppIconCache throttles actual shell extraction.
                var image=entry.Image;
                if(!image.IsCompleted || (image.IsCompletedSuccessfully && image.Result!=null) || now-entry.RequestedAt<30_000)
                    return image;
            }
            var task=load(identity);
            if(!cached)
            {
                if(cache.Count>=128)cache.Remove(order.Dequeue());
                order.Enqueue(key);
            }
            cache[key]=(task,now);
            return task;
        }
    }
}

// Polling only validates a limited-information process handle and its creation
// time. Shell extraction uses the existing path cache and never runs per poll.
internal sealed class MayFinderNetworkIcon:Grid
{
    private static readonly NetworkProcessIconCache images=new(async identity=>await AppIconCache.GetAsync(new Shortcut{Name="",Target=identity.Path},pixels:80));
    private readonly bool diagnostics;
    private readonly FrameworkElement generic;
    private NetworkProcessIdentity? identity;
    private int pid,generation;
    private bool pending;
    internal MayFinderNetworkIcon(int pid,bool diagnostics,double size=40)
    {
        this.pid=pid;this.diagnostics=diagnostics;Width=Height=size;IsHitTestVisible=false;VerticalAlignment=VerticalAlignment.Center;
        // Protected processes and synthetic rows keep a single-stroke fallback without shell access.
        var tone=MayFinderWidgets.NetworkTone((pid%4) switch{0=>"down",1=>"ram",2=>"cpu",_=>"gpu"});
        generic=new Border{CornerRadius=new(size*.28),Background=MayFinderWidgets.Faded(tone,.14),Child=Icons.Create("screen",size*.55,tone)};
        MayFinderAppearance.Preserve(generic);Children.Add(generic);
        Loaded+=(_,_)=>Refresh(this.pid);Unloaded+=(_,_)=>++generation;
    }
    internal async void Refresh(int processId)
    {
        pid=processId;
        if(diagnostics||!IsLoaded||pending)return;
        pending=true;int request=++generation;var prior=identity;
        try
        {
            var current=await Task.Run(()=>Read(processId,prior));
            if(request!=generation||!IsLoaded||pid!=processId)return;
            if(current==null){identity=null;Fallback();return;}
            if(identity==current&&Children[0] is Image)return;
            var source=await images.Get(current.Value);
            if(request!=generation||!IsLoaded||pid!=processId)return;
            identity=current;if(source==null){Fallback();return;}Children.Clear();Children.Add(new Image{Source=source,Stretch=Stretch.Uniform,IsHitTestVisible=false});
        }
        catch{if(request==generation){identity=null;Fallback();}}
        finally
        {
            pending=false;
            // A row can be reattached while its previous request is still in flight.
            if(IsLoaded&&(request!=generation||pid!=processId))Refresh(pid);
        }
    }
    private void Fallback(){if(Children.Count==1&&ReferenceEquals(Children[0],generic))return;Children.Clear();Children.Add(generic);}
    private static NetworkProcessIdentity? Read(int pid,NetworkProcessIdentity? prior)
    {
        if(pid<=0)return null;var handle=OpenProcess(0x1000,false,(uint)pid);if(handle==IntPtr.Zero)return null;
        try
        {
            if(!GetProcessTimes(handle,out var created,out _,out _,out _))return null;
            long stamp=((long)created.High<<32)|created.Low;if(prior is {} old&&old.Pid==pid&&old.Created==stamp)return old;
            var path=new StringBuilder(32768);int size=path.Capacity;if(!QueryFullProcessImageName(handle,0,path,ref size))return null;
            return new(pid,stamp,path.ToString());
        }
        finally{CloseHandle(handle);}
    }
    [StructLayout(LayoutKind.Sequential)]private struct FileTime{internal uint Low,High;}
    [DllImport("kernel32.dll")]private static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll")]private static extern bool GetProcessTimes(IntPtr process,out FileTime creation,out FileTime exit,out FileTime kernel,out FileTime user);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]private static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder path,ref int size);
    [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
}
