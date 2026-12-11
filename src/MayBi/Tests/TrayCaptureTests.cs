using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal static class TrayCaptureTests
{
    internal static void Run(Action<string,bool> test)
    {
        TrayNativeTransportTests.Run(test);
        var request=new byte[64];BitConverter.GetBytes(0x3154424Du).CopyTo(request,0);
        test("Tray observer protocol accepts only bounded read context and health operations",TrayCaptureBroker.ValidRequest(request)&&!TrayCaptureBroker.ValidRequest(request.AsSpan(0,63)));
        test("An observer from another MayBi folder is replaced, the same copy is kept",TrayCaptureBroker.OtherCopy(@"C:\old\MayBi.exe",@"C:\new\MayBi.exe")&&!TrayCaptureBroker.OtherCopy(@"C:\New\MayBi.exe",@"C:\new\MayBi.exe")&&!TrayCaptureBroker.OtherCopy(@"C:\old\MayBi.exe",null));
        test("An observer whose MayBi is still running, or cannot be read, is never stopped",TrayCaptureBroker.HostRunning(@"C:\old\MayBi.exe",new[]{@"C:\OLD\MayBi.exe"})&&TrayCaptureBroker.HostRunning(@"C:\old\MayBi.exe",new string?[]{null})&&!TrayCaptureBroker.HostRunning(@"C:\old\MayBi.exe",new[]{@"C:\new\MayBi.exe"}));
        request[4]=5;test("Tray observer protocol rejects unknown commands",!TrayCaptureBroker.ValidRequest(request));
        request[4]=2;request[0]=0;test("Tray observer protocol rejects unrelated frames",!TrayCaptureBroker.ValidRequest(request));
        BitConverter.GetBytes(0x3154424Du).CopyTo(request,0);request[5]=1;
        test("Tray observer dispatches a context gesture with or without a forwarded foreground grant, never for old clients or diagnostics",TrayCaptureBroker.ValidRequest(request)&&TrayCaptureBroker.DispatchAuthorized(request[5],request[6])&&!TrayCaptureBroker.DispatchAuthorized(0,0)&&TrayCaptureBroker.DispatchAuthorized(2,0)&&!TrayCaptureBroker.DispatchAuthorized(3,1)&&!TrayCaptureBroker.DispatchAuthorized(2,1));
        request[5]=3;request[6]=(byte)TrayContextRejection.SelectedOwnerMismatch;
        bool reportOnly=TrayCaptureBroker.ValidRequest(request);request[6]=255;bool unknownStage=!TrayCaptureBroker.ValidRequest(request);request[5]=1;request[6]=1;
        test("Tray observer rejection diagnostics accept bounded known stages and never become dispatch authority",reportOnly&&unknownStage&&!TrayCaptureBroker.ValidRequest(request)&&!TrayCaptureBroker.DispatchAuthorized(1,1));
        var diagnosticsRequest=new byte[64];BitConverter.GetBytes(0x3154424Du).CopyTo(diagnosticsRequest,0);diagnosticsRequest[4]=4;
        BitConverter.GetBytes(12).CopyTo(diagnosticsRequest,48);BitConverter.GetBytes(3).CopyTo(diagnosticsRequest,52);
        bool validCounts=TrayCaptureBroker.ValidRequest(diagnosticsRequest);
        BitConverter.GetBytes(13).CopyTo(diagnosticsRequest,52);bool tooManyContexts=!TrayCaptureBroker.ValidRequest(diagnosticsRequest);
        BitConverter.GetBytes(-1).CopyTo(diagnosticsRequest,48);bool negativeCount=!TrayCaptureBroker.ValidRequest(diagnosticsRequest);
        diagnosticsRequest[5]=1;diagnosticsRequest[6]=(byte)TrayAccessibleMenuStage.Search;diagnosticsRequest[7]=2;
        BitConverter.GetBytes(1).CopyTo(diagnosticsRequest,48);BitConverter.GetBytes(unchecked((int)0x80131505)).CopyTo(diagnosticsRequest,52);
        bool validMenuResult=TrayCaptureBroker.ValidRequest(diagnosticsRequest);diagnosticsRequest[7]=3;
        test("Tray observer diagnostic operation bounds snapshot counts and menu attempts without dispatch authority",validCounts&&tooManyContexts&&negativeCount&&validMenuResult&&!TrayCaptureBroker.ValidRequest(diagnosticsRequest)&&!TrayCaptureBroker.DispatchAuthorized(0,0));
        var accessibleEvidence=new TrayAccessibleMenuResult(TrayAccessibleMenuStage.Menu,0,1,1);
        test("Tray accessible menu success requires an actual successful invocation stage",accessibleEvidence.Succeeded&&!(accessibleEvidence with{Stage=TrayAccessibleMenuStage.Search}).Succeeded&&!(accessibleEvidence with{HResult=unchecked((int)0x80131505)}).Succeeded);
        using(var numeric=JsonDocument.Parse(JsonSerializer.Serialize(accessibleEvidence)))
        {test("Tray accessible menu diagnostics contain only stage HRESULT attempts and matches",numeric.RootElement.EnumerateObject().Count()==4&&!numeric.RootElement.TryGetProperty("Title",out _)&&!numeric.RootElement.TryGetProperty("Identity",out _));}
        int grants=0;uint grantedPid=0;
        bool Grant(uint pid){grants++;grantedPid=pid;return true;}
        bool quiet=!TrayContextForeground.GrantBroker(0,70,true,Grant)&&!TrayContextForeground.GrantBroker(1,70,true,Grant)&&!TrayContextForeground.GrantBroker(3,70,true,Grant)&&!TrayContextForeground.GrantBroker(2,70,false,Grant)&&!TrayContextForeground.GrantBroker(2,0,true,Grant)&&!TrayContextForeground.GrantBroker(2,uint.MaxValue,true,Grant)&&grants==0;
        test("Tray foreground authority is never granted by health lookup diagnostics invalid peer or ASFW_ANY",quiet);
        test("Tray foreground authority goes only to the validated specific broker for a context gesture",TrayContextForeground.GrantBroker(2,70,true,Grant)&&grants==1&&grantedPid==70);
        var dispatchTarget=new TrayContextTarget(new IntPtr(0x123456),31,0x8001,4,new(42,123456789),1,1);int posted=0;bool grantedBeforePost=false;
        var diagnostic=new TrayContextAttempt("synthetic","CallbackQueued",42,123).WithTarget(dispatchTarget with{Uid=uint.MaxValue,Version=0,Process=new(42,123456789,71,"Synthetic_NotifyIconHostWindow")});
        using(var json=JsonDocument.Parse(JsonSerializer.Serialize(diagnostic)))
        {
            var evidence=json.RootElement;
            test("Tray context diagnostics serialize the actual legacy owner tuple without pointer conversion or UID truncation",evidence.GetProperty("OwnerHwnd").GetInt64()==0x123456&&evidence.GetProperty("Uid").GetUInt32()==uint.MaxValue&&evidence.GetProperty("Callback").GetUInt32()==0x8001&&evidence.GetProperty("Version").GetUInt32()==0&&evidence.GetProperty("OwnerThread").GetUInt32()==71&&evidence.GetProperty("OwnerClass").GetString()=="Synthetic_NotifyIconHostWindow");
        }
        string dispatchStage=TrayContextForeground.Dispatch(dispatchTarget,-10,20,pid=>{grantedBeforePost=pid==42;return grantedBeforePost;},(hwnd,callback,w,l)=>{var expected=TrayContextProtocol.Messages(4,31,-10,20)[posted];posted++;return grantedBeforePost&&hwnd==dispatchTarget.Owner&&callback==dispatchTarget.Callback&&w==expected.W&&l==expected.L;});
        test("Tray dispatch grants only the exact captured owner before queuing its genuine native callback",dispatchStage=="CallbackQueued"&&posted==3);
        posted=0;
        test("Tray dispatch still posts the callback when foreground authority is denied",TrayContextForeground.Dispatch(dispatchTarget,0,0,_=>false,(_,_,_,_)=>{posted++;return true;})==TrayContextForeground.QueuedWithoutForeground&&posted==3);
        posted=0;
        test("Tray dispatch invalid protocol cannot grant foreground authority or post guessed messages",TrayContextForeground.Dispatch(dispatchTarget with{Version=8},0,0,Grant,(_,_,_,_)=>{posted++;return true;})=="InvalidDispatchTarget"&&grants==1&&posted==0);
        test("Tray dispatch reports a failed callback separately from queued success",TrayContextForeground.Dispatch(dispatchTarget,0,0,_=>true,(_,_,_,_)=>false)=="CallbackPostFailed");
        bool dispatchCurrent=true;posted=0;
        test("Tray dispatch deadline or accepted tuple change during foreground handoff prevents callback delivery",TrayContextForeground.Dispatch(dispatchTarget,0,0,_=>{dispatchCurrent=false;return true;},(_,_,_,_)=>{posted++;return true;},()=>dispatchCurrent)=="DispatchExpiredOrRegistrationChanged"&&posted==0);
        int validityChecks=0;posted=0;
        test("Tray dispatch rechecks registration evidence between genuine legacy callback messages",TrayContextForeground.Dispatch(dispatchTarget with{Version=0},0,0,_=>true,(_,_,_,_)=>{posted++;return true;},()=>++validityChecks<=2)=="DispatchExpiredOrRegistrationChanged"&&posted==1);
        test("Tray observer self tests never query or dispatch real tray registrations",!TrayCaptureHost.TryGet(default,out _));
        var guid=new Guid("87c7315e-3a28-463d-a64f-e2a3b830cb5e");var owner=new IntPtr(0x123456);var stamp=new TrayOwnerStamp(42,123456789);
        var add=new TrayCapturePacket(0,owner,31,0x21,0x8001,null,guid);var identity=add.Identity;
        var wire=new byte[1484];void Put(int offset,uint n)=>BitConverter.GetBytes(n).CopyTo(wire,offset);
        Put(0,0x34753423);Put(4,4);Put(8,956);Put(12,(uint)owner.ToInt64());Put(16,31);Put(20,0x21);Put(24,0x8001);Put(808,4);guid.ToByteArray().CopyTo(wire,944);wire[^1]=0xa5;
        test("Tray capture decodes the real1484-byte extended wire prefix without treating it as native x64 NID",TrayCapturePacket.TryParse(wire,out var packet)&&packet.Owner==owner&&packet.IconGuid==guid&&packet.Callback==0x8001&&packet.Version==4&&wire[^1]==0xa5);
        test("Tray capture rejects truncated GUID or version fields",!TrayCapturePacket.TryParse(wire.AsSpan(0,959),out _)&&!TrayCapturePacket.TryParse(wire.AsSpan(0,100),out _));
        var cache=new TrayCaptureCache();cache.Observe(add,true,stamp,1);cache.TryGet(identity,out var initial);
        cache.Observe(add with{Operation=4,Version=4},true,stamp,1);
        cache.Observe(add with{Callback=0x8002},false,stamp,1);
        test("Tray capture rejected duplicate ADD cannot change callback or reset version",cache.TryGet(identity,out var retained)&&retained.Callback==0x8001&&retained.Version==4&&retained.Generation==initial.Generation);
        cache.Observe(add with{Operation=1,Flags=0x20,Callback=0x8009,Version=999},true,stamp,1);
        test("Tray capture partial MODIFY preserves callback and negotiated version instead of interpreting balloon timeout",cache.TryGet(identity,out var unchanged)&&unchanged.Callback==0x8001&&unchanged.Version==4);
        var unknown=new TrayCaptureCache();unknown.Observe(add with{Operation=1},true,stamp,1);
        test("Tray capture a pre-existing icon MODIFY does not invent version0",!unknown.TryGet(identity,out _));
        unknown.Observe(add with{Operation=4,Version=4},true,stamp,1);
        test("Tray capture accepted SETVERSION completes a genuinely captured callback tuple",unknown.TryGet(identity,out var known)&&known.Version==4);
        unknown.Observe(add with{Operation=4,Version=8},true,stamp,1);
        test("Tray capture future unknown protocol versions disable context dispatch",!unknown.TryGet(identity,out _));
        cache.Observe(add,true,stamp,1);cache.TryGet(identity,out var newAdd);
        test("Tray capture a genuine accepted ADD starts a new generation at legacy version0",newAdd.Version==0&&newAdd.Generation!=initial.Generation);
        cache.Observe(add with{Operation=2},false,stamp,1);
        test("Tray capture DELETE invalidates both GUID and owner UID aliases even on forwarding failure",!cache.TryGet(identity,out _)&&!cache.TryGet(new(owner,31,Guid.Empty),out _));
        cache.Observe(add,true,stamp,1);cache.Observe(add with{Operation=1},true,stamp with{Created=987654321},1);
        test("Tray capture recycled process identity cannot inherit the old version",!cache.TryGet(identity,out _));
        cache.Observe(add,true,stamp,1);cache.Observe(add with{Operation=1},true,stamp,2);
        test("Tray capture a new Explorer epoch cannot inherit the old protocol",!cache.TryGet(identity,out _));
        cache.Observe(add,true,stamp,2);cache.RemoveWindow(owner);
        test("Tray capture destroyed owner HWND invalidates every alias",!cache.TryGet(identity,out _));
        var existing=new TrayCaptureCache();
        test("Tray capture a refused re-ADD of an icon registered before MayBi recovers its callback with an inferred version3",existing.ObserveExisting(add,stamp,1)&&existing.TryGet(identity,out var recovered)&&recovered.Callback==0x8001&&recovered.Version==3);
        existing.Observe(add with{Operation=4,Version=4},true,stamp,1);
        test("Tray capture a SETVERSION after a refused re-ADD replaces the inferred version",existing.TryGet(identity,out var negotiated)&&negotiated.Version==4&&negotiated.Callback==0x8001);
        test("Tray capture a refused re-ADD never overrides an already accepted callback",!existing.ObserveExisting(add with{Callback=0x8005},stamp,1)&&existing.TryGet(identity,out var kept)&&kept.Callback==0x8001);
        test("Tray capture a refused re-ADD without a valid callback or as another operation recovers nothing",!new TrayCaptureCache().ObserveExisting(add with{Flags=0x20},stamp,1)&&!new TrayCaptureCache().ObserveExisting(add with{Operation=1},stamp,1));
        test("Tray capture inferred versions are never written to the warm handoff",existing.Export(1).Length==1&&new Func<bool>(()=>{var c=new TrayCaptureCache();c.ObserveExisting(add,stamp,1);return c.Export(1).Length==0;})());
        test("Tray Qt convention matches only Qt tray message window classes",TrayQtConvention.IsTrayWindowClass("Qt6111TrayIconMessageWindowClass")&&TrayQtConvention.IsTrayWindowClass("Qt51519TrayIconMessageWindowClass")&&!TrayQtConvention.IsTrayWindowClass("QtTrayIconMessageWindowClass")&&!TrayQtConvention.IsTrayWindowClass("QtXTrayIconMessageWindowClass")&&!TrayQtConvention.IsTrayWindowClass("Electron_NotifyIconHostWindow"));
        var qt=new TrayCaptureCache();var qtAdd=add with{IconGuid=Guid.Empty,Flags=1,Uid=0,Callback=TrayQtConvention.Callback};
        test("Tray Qt convention adopts WM_APP+101 with NOTIFYICON_VERSION_4 for a pre-start Qt icon",qt.ObserveExisting(qtAdd,stamp,1,TrayQtConvention.Version)&&qt.TryGet(qtAdd.Identity,out var qtTarget)&&qtTarget.Callback==0x8065&&qtTarget.Version==4&&qt.Export(1).Length==0);
        var qtModified=new TrayCaptureCache();qtModified.Observe(qtAdd with{Operation=1},true,stamp,1);bool modifiedReady=qtModified.TryGet(qtAdd.Identity,out _);
        test("Tray Qt convention completes a pre-start Qt icon already known from a MODIFY with its callback",!modifiedReady&&qtModified.ObserveExisting(qtAdd,stamp,1,TrayQtConvention.Version)&&qtModified.TryGet(qtAdd.Identity,out var modifiedTarget)&&modifiedTarget.Callback==0x8065&&modifiedTarget.Version==4&&qtModified.Export(1).Length==0);
        var qtOther=new TrayCaptureCache();qtOther.Observe(qtAdd with{Operation=1,Callback=0x8001},true,stamp,1);
        test("Tray Qt convention never overrides a different callback learned from a MODIFY",!qtOther.ObserveExisting(qtAdd,stamp,1,TrayQtConvention.Version)&&!qtOther.TryGet(qtAdd.Identity,out _));
        var separate=new TrayCaptureCache();var otherGuid=Guid.NewGuid();
        var first=add with{Uid=0};var second=first with{IconGuid=otherGuid,Callback=0x8002};var legacy=first with{IconGuid=Guid.Empty,Flags=1,Callback=0x8003};
        separate.Observe(first,true,stamp,1);separate.Observe(first with{Operation=4,Version=4},true,stamp,1);
        separate.Observe(second,true,stamp,1);separate.Observe(second with{Operation=4,Version=3},true,stamp,1);
        separate.Observe(legacy,true,stamp,1);separate.Observe(first with{Operation=2},false,stamp,1);
        test("Tray capture distinct GUID icons and legacy UID0 remain independent on shared owner HWND",!separate.TryGet(first.Identity,out _)&&separate.TryGet(second.Identity,out var other)&&other.Callback==0x8002&&other.Version==3&&separate.TryGet(legacy.Identity,out var classic)&&classic.Callback==0x8003&&classic.Version==0);

        var liveOwner=stamp with{Thread=43,ClassName="SyntheticOwner"};var lasting=new TrayCaptureCache();
        lasting.Observe(add,true,liveOwner,1);lasting.Observe(add with{Operation=4,Version=4},true,liveOwner,1);lasting.TryGet(identity,out var originallyAccepted);
        int falseDestroy=lasting.VerifyWindow(owner,new(TrayWindowState.Present,liveOwner));
        int uncertainDestroy=lasting.VerifyWindow(owner,new(TrayWindowState.Unknown));
        test("Tray capture accessibility destroy hints and unavailable owner probes preserve a verified live registration",falseDestroy==0&&uncertainDestroy==0&&lasting.TryGet(identity,out var afterHints)&&afterHints==originallyAccepted);
        test("Tray capture an unavailable shell probe preserves its lifetime evidence while refusing unverified dispatch",!TrayCaptureLifetime.Changed(liveOwner,new(TrayWindowState.Unknown))&&!TrayCaptureLifetime.Matches(liveOwner,new(TrayWindowState.Unknown))&&TrayCaptureLifetime.Matches(liveOwner,new(TrayWindowState.Present,liveOwner)));
        for(int i=0;i<25000;i++)lasting.Observe(add with{Operation=1,Flags=0x20},true,liveOwner,1);
        test("Tray capture aged sessions and repeated tooltip changes retain the exact accepted generation and negotiated version",lasting.TryGet(identity,out var aged)&&aged==originallyAccepted);
        lasting.Observe(second,true,liveOwner,1);
        int recycled=lasting.VerifyWindow(owner,new(TrayWindowState.Present,liveOwner with{Created=liveOwner.Created+1}));
        test("Tray capture a positively recycled owner invalidates every registration from its old lifetime",recycled==2&&lasting.Counts.Entries==0);
        lasting.Observe(add,true,liveOwner,1);
        test("Tray capture a positively destroyed owner still invalidates its accepted registration",lasting.VerifyWindow(owner,new(TrayWindowState.Missing))==1&&!lasting.TryGet(identity,out _));
        var bounded=new TrayCaptureCache(2);bounded.Observe(first,true,liveOwner,1);bounded.Observe(second,true,liveOwner,1);
        bounded.Observe(legacy,true,liveOwner,1);bounded.Observe(first with{Operation=1,Callback=0x8009},true,liveOwner,1);
        test("Tray capture admission exhaustion preserves existing long-lived protocols and continues their modifications",bounded.RejectedAdmissions==1&&bounded.Counts.Ready==2&&bounded.TryGet(first.Identity,out var admitted)&&admitted.Callback==0x8009&&!bounded.TryGet(legacy.Identity,out _));
        bounded.Remove(first.Identity);
        test("Tray capture invalid native evidence for one identity does not remove another GUID on the same owner",bounded.TryGet(second.Identity,out _)&&!bounded.TryGet(first.Identity,out _));
        var neverCompleted=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using(var stopping=new CancellationTokenSource())
        {
            var awaiting=TrayContextWait.Complete(neverCompleted.Task,Environment.TickCount64+1500,stopping.Token);stopping.Cancel();
            test("Tray capture stopping the observer cancels a context even when its window never completes the request",awaiting.Wait(200)&&!awaiting.Result&&!neverCompleted.Task.IsCompleted);
        }
        var timedOut=TrayContextWait.Complete(neverCompleted.Task,Environment.TickCount64+10,CancellationToken.None).GetAwaiter().GetResult();neverCompleted.SetResult(true);
        test("Tray capture an expired queued context finishes false and cannot turn successful after a late completion",!timedOut);
        test("Tray capture a completed context within its live deadline preserves dispatch success",TrayContextWait.Complete(Task.FromResult(true),Environment.TickCount64+1500,CancellationToken.None).GetAwaiter().GetResult());

        var now=DateTime.UtcNow;
        var icon=new TrayHandoffIcon(owner.ToInt64(),31,guid,0x8001,4,42,stamp.Created,44,"SyntheticOwner");
        var handoff=new TrayHandoff(now,Guid.NewGuid(),55,666,777,new[]{icon});
        test("Tray warm handoff rejects expiration and changed Explorer PID creation or HWND",!TrayCaptureHandoff.Eligible(handoff,now.AddSeconds(181),55,666,777,_=>true)&&!TrayCaptureHandoff.Eligible(handoff,now,56,666,777,_=>true)&&!TrayCaptureHandoff.Eligible(handoff,now,55,667,777,_=>true)&&!TrayCaptureHandoff.Eligible(handoff,now,55,666,778,_=>true));
        test("Tray warm handoff rejects a recycled owner rather than trusting matching icon labels",!TrayCaptureHandoff.IconEligible(icon,_=>false));
        var hintCache=new TrayCaptureCache();hintCache.ImportHint(icon,1);
        test("Tray warm handoff unchanged owner and live identity do not prove callback or version",!hintCache.TryGet(identity,out _));
        var freshStamp=new TrayOwnerStamp(icon.Pid,icon.Created,icon.Thread,icon.ClassName);
        hintCache.Observe(add with{Operation=4,Version=3},true,freshStamp,1);
        test("Tray warm handoff a fresh version alone never authorizes the old hinted callback",!hintCache.TryGet(identity,out _));
        hintCache.Observe(add with{Operation=1,Callback=0x8009},true,freshStamp,1);
        test("Tray warm handoff only fresh accepted callback plus version enables context",hintCache.TryGet(identity,out var refreshed)&&refreshed.Callback==0x8009&&refreshed.Version==3);
        hintCache.ImportHint(icon,1);
        test("Tray warm handoff cannot overwrite protocol already captured in the current host",hintCache.TryGet(identity,out var preserved)&&preserved.Callback==0x8009&&preserved.Version==3);
        var v3=TrayContextProtocol.Messages(3,0xfedcba98,-10,20);var v4=TrayContextProtocol.Messages(4,31,-10,20);
        test("Tray context v3 sends additional unpacked WM_CONTEXTMENU and preserves full32-bit UID",v3.Length==3&&v3[2].W.ToInt64()==0xfedcba98&&v3[2].L.ToInt64()==0x7b);
        test("Tray context v4 packs signed screen coordinates and16-bit icon identity",v4.Length==3&&v4.All(m=>(short)(m.W.ToInt64()&0xffff)==-10&&(short)((m.W.ToInt64()>>16)&0xffff)==20&&((m.L.ToInt64()>>16)&0xffff)==31)&&(v4[2].L.ToInt64()&0xffff)==0x7b);
        test("Tray context v4 delivers RBUTTONDOWN and RBUTTONUP before WM_CONTEXTMENU like Explorer",(v4[0].L.ToInt64()&0xffff)==0x204&&(v4[1].L.ToInt64()&0xffff)==0x205);
        string directory=Path.Combine(Path.GetTempPath(),"MayBi.TrayCaptureTests."+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);string path=Path.Combine(directory,"fixture.bin");
        try
        {
            TrayCaptureHandoff.Write(path,handoff);var protectedBytes=File.ReadAllBytes(path);
            var imported=TrayCaptureHandoff.Consume(path,now,55,666,777,_=>true);
            File.WriteAllBytes(path,protectedBytes);
            var duplicate=TrayCaptureHandoff.Consume(path,now,55,666,777,_=>true);
            test("Tray warm handoff imports once and rejects replay of the same protected record",imported.Length==1&&duplicate.Length==0&&!File.Exists(path));
            TrayCaptureHandoff.Write(path,handoff with{Nonce=Guid.NewGuid()});var changed=File.ReadAllBytes(path);changed[changed.Length/2]^=0x5a;File.WriteAllBytes(path,changed);
            test("Tray warm handoff rejects current-user protected data tampering",TrayCaptureHandoff.Consume(path,now,55,666,777,_=>true).Length==0&&!File.Exists(path));
        }
        finally{if(File.Exists(path))File.Delete(path);Directory.Delete(directory,false);}
    }
}
