using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;

namespace MayBi;

internal static class NetworkCounterTests
{
    private sealed class Fake:INetworkCounterApi
    {
        internal NetworkTcpConnection[] Rows=[];
        internal Func<NetworkTcpConnection,NetworkTcpSample> Sample=_=>new(0,true,100,200);
        internal Func<NetworkTcpConnection,NetworkTcpSample> Flag=_=>new(0,false);
        internal uint EnableResult;
        internal readonly List<uint> Enabled=[];
        internal int DataReads;
        public IReadOnlyList<NetworkTcpConnection> Connections()=>Rows;
        public NetworkTcpSample Read(NetworkTcpConnection row){DataReads++;return Sample(row);}
        public NetworkTcpSample CollectionEnabled(NetworkTcpConnection row)=>Flag(row);
        public uint Enable(NetworkTcpConnection row){Enabled.Add(row.LocalPort);return EnableResult;}
    }
    // Opens a real loopback connection and looks for it in the system table; the counters are not switched on.
    private static bool LoopbackSeen()
    {
        if(!System.Net.Sockets.Socket.OSSupportsIPv6)return new NetworkCounterNative().Connections()!=null;
        using var listener=new System.Net.Sockets.TcpListener(System.Net.IPAddress.IPv6Loopback,0);listener.Start();
        int port=((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        using var client=new System.Net.Sockets.TcpClient(System.Net.Sockets.AddressFamily.InterNetworkV6);client.Connect(System.Net.IPAddress.IPv6Loopback,port);
        using var accepted=listener.AcceptTcpClient();
        uint network=(uint)((port&0xff)<<8|port>>8);var api=new NetworkCounterNative();
        foreach(var row in api.Connections())
            if(row.V6!=null&&row.Pid==Environment.ProcessId&&row.State==5&&row.RemotePort==network)return api.CollectionEnabled(row).Error is 0 or 5;
        return false;
    }
    internal static void Run(Action<string,bool> test)
    {
        NetworkCounterAutomaticTests.Run(test);
        NetworkCounterServiceTests.Run(test);
        string nonce=new('A',64);var args=new[]{NetworkCounterAccess.WorkerSwitch,"4242","638000000000000000",nonce};
        test("Network counter worker accepts only its fixed parent identity and random nonce arguments",NetworkCounterWorker.TryParse(args,out var parsed)&&parsed.ParentPid==4242&&parsed.Nonce==nonce);
        test("Network counter worker rejects diagnostic mixed roles extra paths and malformed identities",
            !NetworkCounterWorker.TryParse(args.Concat(new[]{"--isolated-diagnostics"}).ToArray(),out _)&&
            !NetworkCounterWorker.TryParse(new[]{args[0],"0",args[2],nonce},out _)&&
            !NetworkCounterWorker.TryParse(new[]{args[0],args[1],"-1",nonce},out _)&&
            !NetworkCounterWorker.TryParse(new[]{args[0],args[1],args[2],new string('Z',64)},out _)&&
            !NetworkCounterWorker.TryParse(new[]{args[0],args[1],args[2],"C:\\arbitrary.exe"},out _));
        bool Matches(int pid=4242,long time=638000000000000000,string path="C:\\MayBi\\MayBi.exe",uint session=1)=>
            NetworkCounterWorker.ParentMatches(parsed,pid,time,path,"c:\\maybi\\maybi.exe",session,1);
        test("Network counter worker binds parent PID start time session and exact executable",Matches()&&!Matches(pid:4243)&&!Matches(time:638000000000000001)&&!Matches(session:2)&&!Matches(path:"C:\\other.exe"));
        test("Network counter worker malformed early role exits without entering the application",NetworkCounterWorker.TryHandle(new[]{NetworkCounterAccess.WorkerSwitch,"--self-test"},out int refused)&&refused==2);
        test("Network counter malformed role prefixes never fall through into the normal application",NetworkCounterWorker.TryHandle(new[]{NetworkCounterAccess.WorkerSwitch+"-invalid","--self-test"},out int invalidRole)&&invalidRole==2);
        var launch=NetworkCounterAccess.LaunchRequest("C:\\MayBi\\MayBi.exe",4242,parsed.ParentCreated,nonce);
        test("Network counter elevation launches only the same executable and four fixed arguments",launch.FileName=="C:\\MayBi\\MayBi.exe"&&launch.UseShellExecute&&launch.Verb=="runas"&&launch.WindowStyle==ProcessWindowStyle.Hidden&&launch.ArgumentList.SequenceEqual(args));
        int launches=0;
        bool cancelled=NetworkCounterAccess.TryLaunch(launch,_=>{launches++;throw new Win32Exception(1223);},out var cancelledProcess,out var cancelledStatus);
        test("Network counter UAC cancellation is explicit and does not retry",!cancelled&&cancelledProcess==null&&launches==1&&cancelledStatus.Contains("cancelled",StringComparison.OrdinalIgnoreCase));
        using(var disabled=new NetworkCounterAccess(true,_=>{launches++;return null;}))
            test("Network counter diagnostics cannot invoke even an injected launcher",!disabled.Request().GetAwaiter().GetResult()&&launches==1);
        test("Network counter native launch gate rejects self tests diagnostics and worker recursion",!NetworkCounterAccess.LaunchAllowed(false,new[]{"--self-test"})&&!NetworkCounterAccess.LaunchAllowed(false,new[]{"--isolated-diagnostics"})&&!NetworkCounterAccess.LaunchAllowed(false,new[]{NetworkCounterAccess.WorkerSwitch})&&NetworkCounterAccess.LaunchAllowed(false,Array.Empty<string>()));
        var lease=new NetworkCounterLease(0);
        test("Network counter lease limits scans to two seconds and expires without UI demand",lease.ScanDue(0)&&!lease.ScanDue(1999)&&lease.ScanDue(2000)&&!lease.ScanDue(6000)&&!lease.Expired(29999)&&lease.Expired(30000));
        lease.Demand(40000);test("Network counter fresh UI demand renews the bounded worker lease",lease.ScanDue(40000)&&!lease.Expired(69999)&&lease.Expired(70000));
        NetworkTcpConnection Row(uint port,uint state=5)=>new(11,state,1,port,2,443);
        var api=new Fake{Rows=[Row(1),Row(2),Row(3,2)],Flag=row=>new(0,row.LocalPort==1)};
        bool denied=NetworkCounterWorker.EnablePass(api,()=>0,2000,()=>false);
        test("Network counter helper preserves already enabled flags ignores listeners and never reads traffic payload counters",!denied&&api.Enabled.SequenceEqual(new uint[]{2})&&api.DataReads==0);
        api.Enabled.Clear();NetworkCounterWorker.EnablePass(api,()=>0,2000,()=>true);
        test("Network counter stop signal prevents privileged counter writes",api.Enabled.Count==0);
        var owner=new byte[NetworkCounterNative.Owner6Size];
        for(int i=0;i<16;i++){owner[i]=(byte)(i+1);owner[24+i]=(byte)(0xa0+i);}
        owner[16]=7;owner[20]=0x1f;owner[21]=0x90;owner[40]=9;owner[44]=0x01;owner[45]=0xbb;owner[48]=5;owner[52]=42;
        var six=NetworkCounterNative.ReadOwner6(owner);var native=NetworkCounterNative.Row6(six);
        test("IPv6 connections keep their owner state ports scopes and addresses in the native row",six.Pid==42&&six.State==5&&six.LocalPort==0x901f&&six.RemotePort==0xbb01&&
            native.Length==NetworkCounterNative.Row6Size&&native[0]==5&&native.AsSpan(4,16).SequenceEqual(owner.AsSpan(0,16))&&native[20]==7&&native.AsSpan(24,4).SequenceEqual(owner.AsSpan(20,4))&&
            native.AsSpan(28,16).SequenceEqual(owner.AsSpan(24,16))&&native[44]==9&&native.AsSpan(48,4).SequenceEqual(owner.AsSpan(44,4)));
        test("IPv6 and IPv4 connections never share a counter key",six.Key!=(six with{V6=null}).Key&&six.Key!=(six with{V6=six.V6! with{RemoteScope=8}}).Key);
        test("The native connection table reads both address families without failing",LoopbackSeen());
        long elapsed=0;api.Flag=_=>{elapsed=2001;return new(0,false);};NetworkCounterWorker.EnablePass(api,()=>elapsed,2000,()=>false);
        test("Network counter deadline is checked again after reading the collection flag",api.Enabled.Count==0);
        api.Flag=_=>new(0,false);api.EnableResult=5;elapsed=0;
        test("Network counter native access denial stops the worker pass without pretending success",NetworkCounterWorker.EnablePass(api,()=>elapsed,2000,()=>false)&&api.Enabled.Count==1);
        var data=new Fake{Rows=[Row(1)]};long ticks=1000;int demands=0;
        var network=new MayFinderNetwork(()=>demands++,data,()=>ticks,1000,_=>"Synthetic application");
        var first=network.Capture().Single();ticks=3000;data.Sample=_=>new(0,true,700,2000);var positive=network.Capture().Single();
        test("Network counter real sample deltas produce positive per application TCP upload and download",first.Upload==null&&first.Download==null&&positive.Upload==300&&positive.Download==900&&!positive.Partial&&demands==2);
        data.Rows=[Row(1),Row(2)];data.Sample=row=>row.LocalPort==1?new(0,true,900,2600):new(5,false);ticks=4000;var partial=network.Capture().Single();
        test("Network counter denied connections preserve measured rates and explicit partial availability",partial.Upload==200&&partial.Download==600&&partial.Partial&&network.AccessDenied);
        data.Rows=[Row(1)];data.Sample=_=>new(0,true,1,2);ticks=5000;var reset=network.Capture().Single();
        test("Network counter reset is unknown rather than a fabricated zero or negative speed",reset.Upload==null&&reset.Download==null&&reset.Partial);
        network.ResetObservation();ticks=8000;data.Sample=_=>new(0,true,7000,9000);var reopened=network.Capture().Single();
        ticks=9000;data.Sample=_=>new(0,true,7200,9400);var next=network.Capture().Single();
        test("Reopened network details start a fresh baseline rather than averaging the hidden period",reopened.Upload==null&&reopened.Download==null&&next.Upload==200&&next.Download==400);
    }
}
