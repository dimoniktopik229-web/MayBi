using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using MayBi.NativeTrayCapture;
namespace MayBi;
internal static class TrayNativeTransportTests
{
    internal static void Run(Action<string,bool> test)
    {
        var owner=new TrayOwnerStamp(42,123456789,17,"SyntheticOwner");var guid=new Guid("218b5279-1666-4b42-a57f-a598bbfc9dde");
        var add=new NativeTrayRecord(1,1,0x123456,0,31,0x21,0x8001,null,guid,owner.Pid,owner.Thread,owner.Created,true);
        test("Native tray bridge preserves exact accepted registration and owner stamp",TrayNativeRecordValidation.TryPacket(add,owner,out var packet)&&packet.Identity.Guid==guid&&packet.Callback==0x8001&&packet.Version==null);
        test("Native tray bridge rejects expired recycled inaccessible and wrong-thread owners",!TrayNativeRecordValidation.TryPacket(add with{OwnerValid=false},owner,out _)&&!TrayNativeRecordValidation.TryPacket(add,owner with{Pid=43},out _)&&!TrayNativeRecordValidation.TryPacket(add,owner with{Created=987654321},out _)&&!TrayNativeRecordValidation.TryPacket(add,owner with{Thread=18},out _)&&!TrayNativeRecordValidation.TryPacket(add,owner with{ClassName=""},out _));
        test("Native tray bridge never trusts rejected ADD or an unknown operation",!TrayNativeRecordValidation.TryPacket(add with{Result=0},owner,out _)&&!TrayNativeRecordValidation.TryPacket(add with{Operation=8},owner,out _));
        var cache=new TrayCaptureCache();cache.Observe(packet,true,owner,1);var version=add with{Operation=4,Version=4};TrayNativeRecordValidation.TryPacket(version,owner,out var versionPacket);cache.Observe(versionPacket,true,owner,1);
        test("Native tray watches only windows that own an icon when windows close",cache.Tracks(packet.Owner)&&!cache.Tracks(new IntPtr(0x7777))&&!new TrayCaptureCache().Tracks(packet.Owner));
        test("Native tray accepted ADD and SETVERSION authorize only their genuine callback",cache.TryGet(packet.Identity,out var target)&&target.Callback==0x8001&&target.Version==4&&target.Process==owner);
        var captureStamp=owner with{ClassName=""};
        bool deferred=cache.ObservePending(packet with{Operation=1,Flags=0x20},captureStamp,1);
        test("Native tray uncertain owner validation quarantines existing evidence instead of erasing its negotiated version",deferred&&cache.PendingOwnerVerification==1&&!cache.TryGet(packet.Identity,out _)&&cache.Counts.Ready==0&&cache.Export(1).Length==0);
        cache.Revalidate(packet.Identity,_=>new(TrayWindowState.Unknown));
        test("Native tray repeated unavailable owner probes never authorize quarantined callbacks",!cache.TryGet(packet.Identity,out _)&&cache.PendingOwnerVerification==1);
        cache.ObservePending(packet with{Operation=1,Callback=0x8009},captureStamp,1);
        cache.Revalidate(packet.Identity,_=>new(TrayWindowState.Present,owner));
        test("Native tray a fresh exact owner probe restores the accepted version and latest callback after transient query failure",cache.TryGet(packet.Identity,out var resumed)&&resumed.Version==4&&resumed.Callback==0x8009&&cache.PendingOwnerVerification==0);
        var unobserved=new TrayCaptureCache();
        test("Native tray uncertain validation cannot admit unknown registrations or inherit a changed owner thread lifetime or Explorer epoch",!unobserved.ObservePending(packet,captureStamp,1)&&!cache.ObservePending(packet,captureStamp with{Thread=18},1)&&!cache.ObservePending(packet,captureStamp with{Created=owner.Created+1},1)&&!cache.ObservePending(packet,captureStamp,2));
        cache.ObservePending(packet with{Operation=1},captureStamp,1);
        cache.Revalidate(packet.Identity,_=>new(TrayWindowState.Present,owner with{ClassName="RecycledOwner"}));
        test("Native tray a confirmed changed owner class discards quarantined protocol rather than restoring stale HWND evidence",!cache.TryGet(packet.Identity,out _)&&cache.Counts.Entries==0);
        cache.Observe(packet,true,owner,1);cache.Observe(versionPacket,true,owner,1);
        cache.ObservePending(packet,captureStamp,1);cache.Revalidate(packet.Identity,_=>new(TrayWindowState.Present,owner));
        test("Native tray an accepted ADD during uncertainty still resets negotiation to its actual legacy version",cache.TryGet(packet.Identity,out var readded)&&readded.Version==0);
        cache.ObservePending(packet with{Operation=1},captureStamp,1);cache.Revalidate(packet.Identity,_=>new(TrayWindowState.Missing));
        test("Native tray confirmed owner destruction removes quarantined evidence",cache.Counts.Entries==0&&!cache.TryGet(packet.Identity,out _));
        var partial=new TrayCaptureCache();TrayNativeRecordValidation.TryPacket(add with{Operation=1},owner,out var modify);partial.Observe(modify,true,owner,1);
        test("Native tray partial MODIFY does not invent a missing callback protocol version",!partial.TryGet(modify.Identity,out _));
        // The actual diagnostic session had 11,230 accepted MODIFYs and no
        // SETVERSION after a cold observer start. Simulate more update traffic
        // than that run, with and without an accepted initial registration.
        var endurance=new TrayCaptureCache();
        endurance.Observe(packet,true,owner,1);endurance.Observe(versionPacket,true,owner,1);
        var tooltipOnly=modify with{Flags=0x20};
        for(int i=0;i<20000;i++)
        {
            endurance.Observe(tooltipOnly,true,owner,1);partial.Observe(tooltipOnly,true,owner,1);
        }
        test("Tray endurance retains a real negotiated context across 20,000 ordinary modifications without degrading it",endurance.TryGet(modify.Identity,out var survived)&&survived.Version==4&&survived.Callback==0x8001&&endurance.Counts.Entries==1);
        test("Tray endurance does not promote cold-start partial data even after prolonged modify traffic",!partial.TryGet(modify.Identity,out _)&&partial.Counts.Entries==1);
        partial.Observe(packet,true,owner,1);partial.Observe(versionPacket,true,owner,1);
        test("Tray endurance recovers immediately when the existing app provides its genuine registration again",partial.TryGet(modify.Identity,out var restored)&&restored.Version==4&&restored.Callback==0x8001);
        test("Native tray GUID is authoritative only when NIF_GUID is present",TrayNativeRecordValidation.Identity(add with{Flags=1}).Guid==Guid.Empty&&TrayNativeRecordValidation.Identity(add).Guid==guid);
        var inbox=new TrayNativeInbox();long token=inbox.Token;var source=new[]{add};inbox.Enqueue(token,source,false);source[0]=add with{Callback=0x8009};inbox.TryTake(out var copied);
        test("Native tray queued records cannot be changed after transport delivery",copied.Records.Length==1&&copied.Records[0].Callback==0x8001);
        inbox.Enqueue(token,new[]{version},false);bool pending=inbox.HasPending;inbox.TryTake(out _);
        test("Native tray exposes a pending accepted protocol change before the host applies it",pending&&!inbox.HasPending);
        inbox.Enqueue(token,new[]{add},false);inbox.Enqueue(token,Array.Empty<NativeTrayRecord>(),true);bool uncertain=inbox.Uncertain;inbox.TryTake(out var gap);
        test("Native tray stream loss immediately rejects contexts and returns no partial batch",uncertain&&gap.Gap&&gap.Records.Length==0&&!inbox.TryTake(out _));
        inbox.Enqueue(token,Array.Empty<NativeTrayRecord>(),true);inbox.CompleteGap(gap);bool stillUncertain=inbox.Uncertain;inbox.TryTake(out var newerGap);inbox.CompleteGap(newerGap);
        test("Native tray an older gap completion cannot clear a newer loss",stillUncertain&&!inbox.Uncertain);
        for(int i=0;i<64;i++)inbox.Enqueue(token,new[]{add with{Sequence=i+1}},false);
        int singles=0;while(inbox.TryTake(out var single)){if(!single.Gap)singles+=single.Records.Length;}
        test("Native tray brief window stalls preserve many small batches without inventing stream loss",singles==64&&inbox.Overflows==0&&!inbox.Uncertain);
        var full=Enumerable.Repeat(add,256).ToArray();
        for(int i=0;i<TrayNativeInbox.MaximumQueuedRecords/256;i++)inbox.Enqueue(token,full,false);
        inbox.Enqueue(token,new[]{add,version},false);inbox.TryTake(out var overflow);
        bool lost=inbox.Uncertain;inbox.CompleteGap(overflow);inbox.TryTake(out var afterOverflow);
        test("Native tray actual queue overflow has an explicit loss boundary and preserves the fresh current batch",inbox.Overflows==1&&lost&&overflow.Gap&&overflow.Records.Length==0&&!inbox.Uncertain&&!afterOverflow.Gap&&afterOverflow.Records.Length==2);
        var recovered=new TrayCaptureCache();
        foreach(var record in afterOverflow.Records)if(TrayNativeRecordValidation.TryPacket(record,owner,out var fresh))recovered.Observe(fresh,true,owner,1);
        test("Native tray fresh complete accepted protocol after queue loss recovers without an Explorer restart",recovered.TryGet(packet.Identity,out var freshTarget)&&freshTarget.Callback==0x8001&&freshTarget.Version==4);
        inbox.Reset();long next=inbox.Token;inbox.CompleteGap(overflow);
        test("Native tray old Explorer batches cannot enter a new attachment",next!=token&&!inbox.Enqueue(token,new[]{add},false)&&!inbox.IsCurrent(token)&&!inbox.Uncertain);
        inbox.Enqueue(next,Enumerable.Repeat(add,TrayNativeInbox.MaximumQueuedRecords+1).ToArray(),false);inbox.TryTake(out var oversized);
        test("Native tray an oversized copied batch cannot exceed the queue memory bound",oversized.Gap&&oversized.Records.Length==0&&!inbox.TryTake(out _)&&inbox.Uncertain);
        test("Native tray ABI2 preserves fixed numeric record sizes and capture-time owner offsets",Marshal.SizeOf<NativeTrayCaptureClient.Header>()==128&&Marshal.SizeOf<NativeTrayCaptureClient.Record>()==96&&Marshal.OffsetOf<NativeTrayCaptureClient.Record>("OwnerPid").ToInt32()==64&&Marshal.OffsetOf<NativeTrayCaptureClient.Record>("OwnerCreated").ToInt32()==72&&Marshal.OffsetOf<NativeTrayCaptureClient.Record>("OwnerValid").ToInt32()==80);
        byte[] image=new byte[512];BinaryPrimitives.WriteUInt16LittleEndian(image,0x5a4d);BinaryPrimitives.WriteInt32LittleEndian(image.AsSpan(0x3c),0x80);BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x80),0x4550);BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x84),0x8664);BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x94),240);BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x96),0x2000);BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x98),0x20b);
        bool native=TrayCaptureNativeLibrary.ImageValid(image);image[0x84]=0x64;image[0x85]=0xaa;
        test("Native tray payload validation rejects wrong architecture and truncated PE",native&&!TrayCaptureNativeLibrary.ImageValid(image)&&!TrayCaptureNativeLibrary.ImageValid(image.AsSpan(0,200)));
        image[0x84]=0x64;image[0x85]=0x86;BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x80+24+112+14*8),1);
        test("Native tray payload validation rejects a managed DLL instead of loading it into Explorer",!TrayCaptureNativeLibrary.ImageValid(image));
        bool refused=false;try{TrayCaptureNativeLibrary.CachePath(Path.GetTempPath(),new string('A',61)+"../");}catch(ArgumentException){refused=true;}
        string path=TrayCaptureNativeLibrary.CachePath(Path.Combine(Path.GetTempPath(),"MayBiFixture"),new string('A',64));
        test("Native tray runtime cache is addressed only by the embedded payload digest",refused&&Path.GetFileName(path)=="MayBi.TrayCapture.Native.dll"&&Path.GetFileName(Path.GetDirectoryName(path))==new string('A',64));
        byte[] fixture=(byte[])image.Clone();BinaryPrimitives.WriteUInt32LittleEndian(fixture.AsSpan(0x80+24+112+14*8),0);
        TestNativeCache(test,fixture);
        using var embedded=Assembly.GetExecutingAssembly().GetManifestResourceStream(TrayCaptureNativeLibrary.Resource);
        if(embedded!=null){using var bytes=new MemoryStream();embedded.CopyTo(bytes);test("Bundled native tray payload is a bounded native x64 DLL",TrayCaptureNativeLibrary.ImageValid(bytes.ToArray()));}
    }
    private static void TestNativeCache(Action<string,bool> test,byte[] image)
    {
        string fixture=Path.Combine(Path.GetTempPath(),"MayBi.NativeCacheTests."+Guid.NewGuid().ToString("N"));
        string local=Path.Combine(fixture,"Local"),relocated=Path.Combine(fixture,"RelocatedData"),profileLink=Path.Combine(local,"MayBi");
        string guardedRoot=Path.Combine(fixture,"GuardedCache"),hashLink=Path.GetDirectoryName(TrayCaptureNativeLibrary.CachePath(guardedRoot,Convert.ToHexString(SHA256.HashData(image))))!;
        Directory.CreateDirectory(local);Directory.CreateDirectory(relocated);Directory.CreateDirectory(guardedRoot);
        try
        {
            bool profileLinked=CreateJunction(profileLink,relocated);
            test("Native tray cache regression fixture creates a relocated synthetic user profile",profileLinked);
            if(!profileLinked)return;
            string cache=TrayCaptureNativeLibrary.CacheRoot(local),extracted=TrayCaptureNativeLibrary.ExtractImage(cache,image);
            test("Native tray physical cache remains usable when the separate MayBi user profile is a junction",File.Exists(extracted)&&cache==Path.Combine(local,"MayBiNativeCache","TrayCapture")&&(File.GetAttributes(Path.Combine(local,"MayBiNativeCache"))&FileAttributes.ReparsePoint)==0&&Directory.GetFileSystemEntries(relocated).Length==0);
            File.WriteAllBytes(extracted,new byte[image.Length]);bool checksumRejected=false;
            try{TrayCaptureNativeLibrary.ExtractImage(cache,image);}catch(InvalidDataException){checksumRejected=true;}
            test("Native tray separate cache still rejects a modified DLL instead of overwriting or trusting it",checksumRejected);
            bool hashLinked=CreateJunction(hashLink,relocated),linkRejected=false;
            if(hashLinked)try{TrayCaptureNativeLibrary.ExtractImage(guardedRoot,image);}catch(IOException){linkRejected=true;}
            test("Native tray separate cache still rejects junctions in the digest directory",hashLinked&&linkRejected&&Directory.GetFileSystemEntries(relocated).Length==0);
            bool ancestorRejected=false;
            try{TrayCaptureNativeLibrary.ExtractImage(Path.Combine(profileLink,"Runtime","TrayCapture"),image);}catch(IOException){ancestorRejected=true;}
            test("Native tray directory checks continue rejecting a linked ancestor inside the user profile",ancestorRejected&&Directory.GetFileSystemEntries(relocated).Length==0);
        }
        finally
        {
            if(Directory.Exists(hashLink))Directory.Delete(hashLink,false);
            if(Directory.Exists(profileLink))Directory.Delete(profileLink,false);
            Directory.Delete(fixture,true);
        }
    }
    private static bool CreateJunction(string link,string target)
    {
        var start=new ProcessStartInfo("cmd.exe"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string argument in new[]{"/c","mklink","/J",link,target})start.ArgumentList.Add(argument);
        using var process=Process.Start(start);if(process==null)return false;
        process.WaitForExit();return process.ExitCode==0&&Directory.Exists(link)&&(File.GetAttributes(link)&FileAttributes.ReparsePoint)!=0;
    }
}
