using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace MayBi;

// Makes room for other programs' sound: the wallpaper gets quieter or silent, then comes back.
internal sealed class WallpaperAudioPolicy
{
    internal static readonly string[] Modes=["Keep","Lower","Mute"];
    internal const double LowerFactor=.3;
    // A notification sound changes nothing; a pause between two songs doesn't bring the wallpaper back.
    internal static readonly TimeSpan Attack=TimeSpan.FromSeconds(2),Release=TimeSpan.FromSeconds(5);
    private DateTime? since;
    private bool other;
    internal double Factor {get;private set;}=1;

    // Returns whether the factor changed. An unknown reading keeps the present state.
    internal bool Update(string mode,bool? heard,bool listening,DateTime now)
    {
        if(!listening){other=false;since=null;}
        else if(heard is {} value)
        {
            if(value==other)since=null;
            else if(now-(since??=now)>=(other?Release:Attack)){other=value;since=null;}
        }
        double factor=!other?1:mode switch{"Lower"=>LowerFactor,"Mute"=>0,_=>1};
        if(factor==Factor)return false;
        Factor=factor;return true;
    }
}

// Asks Windows which programs are making sound right now, off the UI thread and at most once a second.
internal sealed class OtherAudioSampler
{
    internal const float Audible=.005f;
    private const int Unknown=-1;
    private long sampledAt=long.MinValue/2;
    private int sampling,latest=Unknown;

    internal bool? Read()
    {
        long now=Environment.TickCount64;
        // The first reading after a break would be an old one.
        if(now-sampledAt>5000)Volatile.Write(ref latest,Unknown);
        if(now-sampledAt>=900&&Interlocked.Exchange(ref sampling,1)==0)
        {
            sampledAt=now;
            _=Task.Run(()=>
            {
                try{Volatile.Write(ref latest,Sample()?1:0);}
                catch(Exception ex) when(ex is COMException or InvalidCastException or InvalidOperationException or UnauthorizedAccessException){}
                finally{Volatile.Write(ref sampling,0);}
            });
        }
        int value=Volatile.Read(ref latest);
        return value==Unknown?null:value==1;
    }

    // The wallpaper itself plays from MayBi or, for web wallpapers, from the browser parts MayBi started.
    // A program merely launched from MayBi's Start or dock is not MayBi, whatever browser parts it has.
    internal static bool Own(int pid,int self,IReadOnlyDictionary<int,int> parents,Func<int,string> name)
    {
        for(int depth=0;depth<16;depth++)
        {
            if(pid==self)return true;
            if(name(pid) is not ("msedgewebview2" or "MayBi")||!parents.TryGetValue(pid,out int parent)||parent==pid)return false;
            pid=parent;
        }
        return false;
    }

    private static bool Sample()
    {
        IReadOnlyDictionary<int,int>? parents=null;
        using var enumerator=new MMDeviceEnumerator();
        foreach(var device in enumerator.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active))
            using(device)
            {
                var sessions=device.AudioSessionManager.Sessions;
                for(int i=0;i<sessions.Count;i++)
                {
                    using var session=sessions[i];
                    try
                    {
                        if(session.State!=AudioSessionState.AudioSessionStateActive||session.IsSystemSoundsSession||session.AudioMeterInformation.MasterPeakValue<Audible)continue;
                        if(!Own((int)session.GetProcessID,Environment.ProcessId,parents??=MediaSourceIdentity.ProcessParents(),ProcessName))return true;
                    }
                    catch(COMException){/* The session ended while it was read. */}
                }
            }
        return false;
    }

    private static string ProcessName(int pid)
    {
        try{using var process=Process.GetProcessById(pid);return process.ProcessName;}
        catch(Exception ex) when(ex is ArgumentException or InvalidOperationException){return "";}
    }
}
