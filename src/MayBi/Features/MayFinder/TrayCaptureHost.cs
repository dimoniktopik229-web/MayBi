using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

// Only the known 32-bit-handle prefix is decoded. On Windows 26300 the actual
// Shell_NotifyIcon packet is 1484 bytes, including an opaque trailing extension.
// Forwarding always uses the original WM_COPYDATA, including that extension.
internal readonly record struct TrayCapturePacket(uint Operation,IntPtr Owner,uint Uid,uint Flags,uint Callback,uint? Version,Guid IconGuid)
{
    internal MayFinderTrayBackend.IconIdentity Identity=>new(Owner,Uid,IconGuid);
    internal static bool TryParse(ReadOnlySpan<byte> bytes,out TrayCapturePacket packet)
    {
        packet=default;
        if(bytes.Length<32 || BitConverter.ToUInt32(bytes)!=0x34753423)return false;
        uint operation=BitConverter.ToUInt32(bytes[4..]),size=BitConverter.ToUInt32(bytes[8..]);
        if(operation>4 || size<24)return false;
        uint flags=BitConverter.ToUInt32(bytes[20..]);Guid guid=Guid.Empty;
        if((flags&0x20)!=0){if(bytes.Length<960)return false;guid=new Guid(bytes.Slice(944,16));}
        uint? version=null;
        if(operation==4){if(bytes.Length<812)return false;version=BitConverter.ToUInt32(bytes[808..]);}
        packet=new(operation,new IntPtr(unchecked((int)BitConverter.ToUInt32(bytes[12..]))),BitConverter.ToUInt32(bytes[16..]),flags,BitConverter.ToUInt32(bytes[24..]),version,guid);
        return packet.Owner!=IntPtr.Zero;
    }
}
internal readonly record struct TrayOwnerStamp(uint Pid,long Created,uint Thread=0,string ClassName="");
internal enum TrayWindowState { Unknown,Present,Missing }
internal readonly record struct TrayWindowObservation(TrayWindowState State,TrayOwnerStamp Process=default);
internal static class TrayCaptureLifetime
{
    // A failed query cannot prove destruction. Dispatch still needs a fresh,
    // exact match, but an uncertain probe must not erase irreplaceable evidence.
    internal static bool Changed(TrayOwnerStamp expected,TrayWindowObservation current)
        =>current.State==TrayWindowState.Missing||current.State==TrayWindowState.Present&&current.Process!=expected;
    internal static bool Matches(TrayOwnerStamp expected,TrayWindowObservation current)
        =>current.State==TrayWindowState.Present&&current.Process==expected;
}
internal readonly record struct TrayContextTarget(IntPtr Owner,uint Uid,uint Callback,uint Version,TrayOwnerStamp Process,long Generation,long Epoch);
internal enum TrayContextRejection:byte { None,InvalidSelection,ProtocolUnavailable,SelectedOwnerMismatch,DeadlineExpired }
internal sealed record TrayContextAttempt(string Identity,string Stage,uint OwnerPid,long Tick)
{
    // Diagnostic evidence only. Dispatch never reads these saved addresses.
    public long? OwnerHwnd {get;init;}
    public uint? Uid {get;init;}
    public uint? Callback {get;init;}
    public uint? Version {get;init;}
    public uint? OwnerThread {get;init;}
    public string? OwnerClass {get;init;}
    internal TrayContextAttempt WithTarget(TrayContextTarget target)=>this with
    {OwnerHwnd=target.Owner.ToInt64(),Uid=target.Uid,Callback=target.Callback,Version=target.Version,OwnerThread=target.Process.Thread,OwnerClass=target.Process.ClassName};
}
internal static class TrayContextForeground
{
    internal const string Queued="CallbackQueued",QueuedWithoutForeground="CallbackQueuedWithoutForeground";
    internal static bool IsQueued(string stage)=>stage is Queued or QueuedWithoutForeground;
    // Only a user-requested context dispatch may delegate foreground authority.
    // The pipe's exact server PID must have passed the installation/user checks.
    internal static bool GrantBroker(byte operation,uint pid,bool peerValidated,Func<uint,bool> grant)
        =>operation==2&&peerValidated&&pid is >0 and <uint.MaxValue&&grant(pid);
    internal static string Dispatch(TrayContextTarget target,int x,int y,Func<uint,bool> grant,Func<IntPtr,uint,IntPtr,IntPtr,bool> post,Func<bool>? current=null)
    {
        var messages=TrayContextProtocol.Messages(target.Version,target.Uid,x,y);
        if(target.Owner==IntPtr.Zero||target.Process.Pid is 0 or uint.MaxValue||target.Callback<0x400||target.Callback>0xffff||messages.Length==0||x<short.MinValue||x>short.MaxValue||y<short.MinValue||y>short.MaxValue)return "InvalidDispatchTarget";
        if(current!=null&&!current())return "DispatchExpiredOrRegistrationChanged";
        // Foreground permission is best effort. Windows drops a forwarded grant
        // as soon as the user moves the mouse, and the broker is a second hop
        // away from the click. Refusing to post here made every right-click on
        // an icon captured after MayBi started fail with "menu unavailable";
        // the app can still show its menu, it only may not get focus.
        bool granted=grant(target.Process.Pid);
        foreach(var message in messages)
        {
            if(current!=null&&!current())return "DispatchExpiredOrRegistrationChanged";
            if(!post(target.Owner,target.Callback,message.W,message.L))return "CallbackPostFailed";
        }
        // Queued is deliberately distinct from proof that the app showed a menu.
        return granted?Queued:QueuedWithoutForeground;
    }
}
internal static class TrayQtConvention
{
    internal const uint Callback=0x8000+101,Version=4;
    internal static bool IsTrayWindowClass(string className)=>
        className.StartsWith("Qt",StringComparison.Ordinal)&&className.EndsWith("TrayIconMessageWindowClass",StringComparison.Ordinal)&&
        className.Length>"QtTrayIconMessageWindowClass".Length&&className[2..^"TrayIconMessageWindowClass".Length].All(char.IsAsciiDigit);
}
internal static class TrayContextWait
{
    internal static async Task<bool> Complete(Task<bool> pending,long deadline,CancellationToken lifetime)
    {
        if(lifetime.IsCancellationRequested||Environment.TickCount64>=deadline)return false;
        try{return await pending.WaitAsync(TimeSpan.FromMilliseconds(Math.Max(1,deadline-Environment.TickCount64)),lifetime).ConfigureAwait(false);}
        catch(Exception error)when(error is TimeoutException or OperationCanceledException){return false;}
    }
}
internal static class TrayContextProtocol
{
    internal static (IntPtr W,IntPtr L)[] Messages(uint version,uint uid,int x,int y)
    {
        var legacyUid=new IntPtr((long)uid);
        if(version==0)return new[]{(legacyUid,new IntPtr(0x204)),(legacyUid,new IntPtr(0x205))};
        if(version==3)return new[]{(legacyUid,new IntPtr(0x204)),(legacyUid,new IntPtr(0x205)),(legacyUid,new IntPtr(0x7b))};
        if(version!=4 || uid>ushort.MaxValue)return Array.Empty<(IntPtr,IntPtr)>();
        // Like Explorer, version 4 still delivers the mouse messages before
        // WM_CONTEXTMENU: some apps (Phone Link) open their menu on RBUTTONUP.
        var anchor=new IntPtr(unchecked((ushort)x|((ushort)y<<16)));
        IntPtr Packed(uint message)=>new IntPtr(unchecked((int)((uid<<16)|message)));
        return new[]{(anchor,Packed(0x204)),(anchor,Packed(0x205)),(anchor,Packed(0x7b))};
    }
}

// This state machine is independent of windows and is exercised with synthetic
// packets. A rejected ADD never supplies a callback or resets a known version.
internal sealed class TrayCaptureCache
{
    private sealed record Entry(TrayCapturePacket Packet,TrayOwnerStamp Process,long Generation,long Epoch,bool HasCallback,bool HasVersion,uint Version,bool AwaitingOwnerVerification=false,bool InferredVersion=false)
    {
        // An icon that existed before the observer attached reveals its callback
        // only through a refused re-ADD; its negotiated version stays unknown
        // unless a SETVERSION follows. Version 3 delivers both the legacy
        // RBUTTONUP and WM_CONTEXTMENU, which covers apps of either kind.
        internal uint EffectiveVersion=>HasVersion||Version!=0?Version:3;
        internal bool Ready=>!AwaitingOwnerVerification&&HasCallback&&(HasVersion||InferredVersion)&&(EffectiveVersion<4||Packet.Uid<=ushort.MaxValue);
    }
    private readonly object gate=new();
    private readonly Dictionary<string,Entry> entries=new(StringComparer.OrdinalIgnoreCase);
    private readonly int capacity;
    private long generation,rejectedAdmissions;
    internal TrayCaptureCache(int capacity=8192){if(capacity<=0)throw new ArgumentOutOfRangeException(nameof(capacity));this.capacity=capacity;}
    internal long RejectedAdmissions{get{lock(gate)return rejectedAdmissions;}}
    internal void Clear(){lock(gate)entries.Clear();}
    internal void Remove(MayFinderTrayBackend.IconIdentity identity){lock(gate)entries.Remove(identity.Key);}
    // Whether any icon belongs to this window. Checked before the costly owner probe, so the
    // destruction of the many windows that own no tray icon costs a dictionary walk and nothing else.
    internal bool Tracks(IntPtr window){lock(gate)return entries.Values.Any(entry=>entry.Packet.Owner==window);}
    internal void RemoveWindow(IntPtr window)
    {lock(gate){foreach(string key in entries.Where(pair=>pair.Value.Packet.Owner==window).Select(pair=>pair.Key).ToArray())entries.Remove(key);}}
    internal int VerifyWindow(IntPtr window,TrayWindowObservation observation)
    {
        lock(gate)
        {
            var keys=entries.Where(pair=>pair.Value.Packet.Owner==window&&TrayCaptureLifetime.Changed(pair.Value.Process,observation)).Select(pair=>pair.Key).ToArray();
            foreach(string key in keys)entries.Remove(key);
            foreach(string key in entries.Where(pair=>pair.Value.Packet.Owner==window&&pair.Value.AwaitingOwnerVerification&&TrayCaptureLifetime.Matches(pair.Value.Process,observation)).Select(pair=>pair.Key).ToArray())
                entries[key]=entries[key] with{AwaitingOwnerVerification=false};
            return keys.Length;
        }
    }
    internal void Revalidate(MayFinderTrayBackend.IconIdentity identity,Func<IntPtr,TrayWindowObservation> observe)
    {
        IntPtr window;
        lock(gate){if(!entries.TryGetValue(identity.Key,out var entry)||!entry.AwaitingOwnerVerification)return;window=entry.Packet.Owner;}
        VerifyWindow(window,observe(window));
    }
    // Preserve only an already accepted lifetime. The capture-time PID, creation
    // time and thread must all match; no new registration is admitted here. Apply
    // accepted changes in order, then quarantine the result until a fresh exact
    // owner/class probe succeeds. It is never dispatch authority while unknown.
    internal bool ObservePending(TrayCapturePacket packet,TrayOwnerStamp captured,long epoch)
    {
        lock(gate)
        {
            if(!entries.TryGetValue(packet.Identity.Key,out var previous)||previous.Epoch!=epoch||previous.Packet.Owner!=packet.Owner||
                previous.Process.Pid!=captured.Pid||previous.Process.Created!=captured.Created||previous.Process.Thread!=captured.Thread||
                captured.Pid==0||captured.Created==0||captured.Thread==0||string.IsNullOrEmpty(previous.Process.ClassName))return false;
            Observe(packet,true,previous.Process,epoch);
            if(entries.TryGetValue(packet.Identity.Key,out var next))entries[packet.Identity.Key]=next with{AwaitingOwnerVerification=true};
            return true;
        }
    }
    internal int PendingOwnerVerification{get{lock(gate)return entries.Values.Count(entry=>entry.AwaitingOwnerVerification);}}
    internal void Observe(TrayCapturePacket packet,bool accepted,TrayOwnerStamp process,long epoch)
    {
        lock(gate)
        {
            string key=packet.Identity.Key;
            entries.TryGetValue(key,out var previous);
            if(packet.Operation==2)
            {
                // Conservatively invalidate this exact identity even if forwarding
                // is refused or its owner exits; never dispatch a possibly removed registration.
                // Distinct GUID icons may share the same owner and numeric UID.
                entries.Remove(key);
                return;
            }
            if(!accepted || packet.Operation==3 || process.Pid==0 || process.Created==0)return;
            if(previous!=null && (previous.Process!=process || previous.Epoch!=epoch))
            {RemoveAliases(previous);previous=null;}
            bool callbackValid=(packet.Flags&1)!=0 && packet.Callback>=0x400 && packet.Callback<=0xffff;
            Entry? next=previous;
            if(packet.Operation==0)
            {if(previous!=null)RemoveAliases(previous);next=new(packet,process,++generation,epoch,callbackValid,true,0);}
            else if(packet.Operation==1)
            {
                if(previous==null)next=new(packet,process,++generation,epoch,callbackValid,false,0);
                else if((packet.Flags&1)!=0)next=previous with{Packet=previous.Packet with{Callback=packet.Callback},HasCallback=callbackValid};
            }
            else if(packet.Operation==4 && packet.Version is 0 or 3 or 4)
                next=previous==null?new(packet,process,++generation,epoch,false,true,packet.Version.Value):previous with{HasVersion=true,Version=packet.Version.Value};
            else if(packet.Operation==4 && previous!=null)next=previous with{HasVersion=false,InferredVersion=false};
            if(next==null)return;
            // Exhausting admission capacity must not erase every long-lived
            // registration. Existing identities can still modify or delete.
            if(!entries.ContainsKey(key)&&entries.Count>=capacity){rejectedAdmissions++;return;}
            entries[key]=next with{AwaitingOwnerVerification=false};
        }
    }
    // Explorer refuses NIM_ADD for an icon it already holds. Apps re-add their
    // icons on TaskbarCreated, so a refused ADD from the verified owner of a
    // still-registered icon is the only way to learn the callback of an icon
    // registered before MayBi started. The caller verifies the registration.
    internal bool ObserveExisting(TrayCapturePacket packet,TrayOwnerStamp process,long epoch,uint? version=null)
    {
        if(version is not (null or 0 or 3 or 4))return false;
        if(packet.Operation!=0||process.Pid==0||process.Created==0)return false;
        if((packet.Flags&1)==0||packet.Callback<0x400||packet.Callback>0xffff)return false;
        lock(gate)
        {
            string key=packet.Identity.Key;
            entries.TryGetValue(key,out var previous);
            if(previous!=null&&(previous.Process!=process||previous.Epoch!=epoch)){RemoveAliases(previous);previous=null;}
            // A callback accepted by Explorer stays authoritative over a refused re-ADD.
            // A MODIFY seen before (Qt sends NIF_MESSAGE on every update) may have
            // supplied the same callback but no version; only the version is learned then.
            if(previous!=null&&previous.HasCallback)
            {
                if(version is not uint same||previous.HasVersion||previous.InferredVersion||previous.Packet.Callback!=packet.Callback)return false;
                entries[key]=previous with{Version=same,InferredVersion=true,AwaitingOwnerVerification=false};return true;
            }
            var next=previous==null
                ?new Entry(packet,process,++generation,epoch,true,false,0,InferredVersion:true)
                :previous with{Packet=previous.Packet with{Callback=packet.Callback},HasCallback=true,InferredVersion=previous.InferredVersion||!previous.HasVersion};
            if(version is uint known&&!next.HasVersion)next=next with{Version=known,InferredVersion=true};
            if(!entries.ContainsKey(key)&&entries.Count>=capacity){rejectedAdmissions++;return false;}
            entries[key]=next with{AwaitingOwnerVerification=false};
            return true;
        }
    }
    private void RemoveAliases(Entry entry)
    {foreach(string alias in entries.Where(pair=>ReferenceEquals(pair.Value,entry)).Select(pair=>pair.Key).ToArray())entries.Remove(alias);}
    internal bool TryGet(MayFinderTrayBackend.IconIdentity identity,out TrayContextTarget target)
    {
        lock(gate)
        {
            if(entries.TryGetValue(identity.Key,out var entry) && entry.Ready)
            {target=new(entry.Packet.Owner,entry.Packet.Uid,entry.Packet.Callback,entry.EffectiveVersion,entry.Process,entry.Generation,entry.Epoch);return true;}
        }
        target=default;return false;
    }
    internal (int Entries,int Ready) Counts
    {get{lock(gate){var unique=entries.Values.Distinct().ToArray();return(unique.Length,unique.Count(entry=>entry.Ready));}}}
    internal (MayFinderTrayBackend.IconIdentity Identity,TrayContextTarget Target)[] Export(long epoch)
    {
        // Only negotiated versions are handed off; an inferred one is re-learned.
        lock(gate)return entries.Values.Distinct().Where(entry=>entry.Ready&&entry.HasVersion&&entry.Epoch==epoch)
            .Select(entry=>(entry.Packet.Identity,new TrayContextTarget(entry.Packet.Owner,entry.Packet.Uid,entry.Packet.Callback,entry.Version,entry.Process,entry.Generation,entry.Epoch))).ToArray();
    }
    internal void ImportHint(TrayHandoffIcon icon,long epoch)
    {
        var packet=new TrayCapturePacket(0,new IntPtr(icon.Owner),icon.Uid,icon.IconGuid==Guid.Empty?1u:0x21u,icon.Callback,null,icon.IconGuid);
        var process=new TrayOwnerStamp(icon.Pid,icon.Created,icon.Thread,icon.ClassName);
        // Same owner/Explorer lifetime does not prove that its callback and
        // negotiated version stayed unchanged while MayBi was stopped. A handoff
        // is only an identity hint; both protocol fields require fresh acceptance.
        lock(gate){if(!entries.ContainsKey(packet.Identity.Key)){if(entries.Count>=capacity){rejectedAdmissions++;return;}entries[packet.Identity.Key]=new(packet,process,++generation,epoch,false,false,0);}}
    }
}

internal static class TrayCaptureHost
{
    private static readonly object lifetimeGate=new();
    private static Host? current;
    private static bool disabled=Environment.GetCommandLineArgs().Any(arg=>arg is "--self-test" or "--diagnostics" or "--isolated-diagnostics");
    internal static void Start(bool diagnostics)
    {
        if(diagnostics || Environment.GetCommandLineArgs().Any(arg=>arg is "--self-test" or "--diagnostics" or "--isolated-diagnostics")){disabled=true;return;}
        if(!TrayCaptureBroker.IsObserver)return;
        lock(lifetimeGate){current??=new Host();}
    }
    internal static void Stop(){Host? host;lock(lifetimeGate){host=current;current=null;}host?.Dispose();}
    internal static async Task StartReady(bool diagnostics)
    {
        Start(diagnostics);Host? host;lock(lifetimeGate)host=current;
        if(!disabled&&!TrayCaptureBroker.IsObserver){await TrayCaptureBroker.EnsureReady();return;}
        if(host!=null){try{await host.Ready.WaitAsync(TimeSpan.FromMilliseconds(750));}catch(TimeoutException){}}
    }
    internal static bool TryGet(MayFinderTrayBackend.IconIdentity identity,out TrayContextTarget target)
    {Host? host;lock(lifetimeGate)host=current;if(host!=null)return host.TryGet(identity,out target);if(!disabled&&!TrayCaptureBroker.IsObserver)return TrayCaptureBroker.TryGet(identity,out target);target=default;return false;}
    internal static Task<bool> Context(MayFinderTrayBackend.IconIdentity identity,long generation,int x,int y,long deadline=0)
    {Host? host;lock(lifetimeGate)host=current;return host?.Context(identity,generation,x,y,deadline)??(!disabled&&!TrayCaptureBroker.IsObserver?TrayCaptureBroker.Context(identity,generation,x,y,deadline):Task.FromResult(false));}
    internal static void ReportContextStage(MayFinderTrayBackend.IconIdentity identity,string stage,uint ownerPid=0)
    {Host? host;lock(lifetimeGate)host=current;host?.ReportContextStage(identity,stage,ownerPid);}
    internal static Task ReportContextRejection(MayFinderTrayBackend.IconIdentity identity,TrayContextRejection rejection)
        =>!disabled&&!TrayCaptureBroker.IsObserver?TrayCaptureBroker.ReportRejection(identity,rejection):Task.CompletedTask;
    internal static void ReportSnapshot(int items,int contexts)
    {Host? host;lock(lifetimeGate)host=current;if(host!=null)host.ReportSnapshot(items,contexts);else if(!disabled&&!TrayCaptureBroker.IsObserver)_=TrayCaptureBroker.ReportSnapshot(items,contexts);}
    internal static void ReportAccessibleMenu(TrayAccessibleMenuResult result)
    {Host? host;lock(lifetimeGate)host=current;if(host!=null)host.ReportAccessibleMenu(result);else if(!disabled&&!TrayCaptureBroker.IsObserver)_=TrayCaptureBroker.ReportAccessibleMenu(result);}
    internal static object GetSnapshot(){Host? host;lock(lifetimeGate)host=current;return host?.Snapshot()??(!disabled&&!TrayCaptureBroker.IsObserver?TrayCaptureBroker.Snapshot():new{Enabled=false});}

    private sealed class Host:IDisposable
    {
        private const uint Dispatch=0x8000+0x3a1,Resync=Dispatch+1,StopMessage=Dispatch+2,NativeDrain=Dispatch+3;
        private const string ControlClass="MayBi.TrayCapture.PassiveObserver";
        private const int ReannounceTimer=2;
        // Slow-starting apps register their icon late, so ask again twice more.
        private static readonly uint[] ReannounceDelays={750,8000,30000};
        private int reannounceRound;
        private readonly TrayCaptureCache cache=new();
        private readonly ConcurrentQueue<Request> requests=new();
        private readonly ConcurrentQueue<Lookup> lookups=new();
        private readonly TrayNativeInbox inbox=new();
        private readonly object stateGate=new(),reportGate=new();
        private readonly Thread thread;
        private readonly WndProc wndProc;
        private readonly WinEventProc events;
        private readonly string? reportPath;
        private readonly TaskCompletionSource<bool> ready=new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly CancellationTokenSource lifetime=new();
        private MayBi.NativeTrayCapture.NativeTrayCaptureClient? transport;
        private IntPtr control,explorer,hook,createHook;
        private uint createScope=uint.MaxValue;
        private TrayOwnerStamp shellStamp;
        private long epoch,attemptedEpoch,retryAfter,attachedAt;
        private long adds,modifies,sets,deletes,rejected,records,invalidOwners,ringGaps,staleBatches,lastReport,taskbarEvents,lastRecordMs;
        private long destroyHints,ignoredDestroyHints,confirmedOwnerInvalidations,shellProbeMisses,cacheResets,dispatches;
        private long deferredOwnerRecords,existingRecovered,reannounced,qtConventions;
        private string lastInvalidation="None",lastContextFailure="None";
        private TrayContextAttempt? lastContextAttempt;
        private readonly ConcurrentQueue<TrayContextAttempt> recentContextAttempts=new();
        private readonly ConcurrentDictionary<string,long> contextFailures=new(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<string,long> invalidations=new(StringComparer.Ordinal);
        private int loadedItems,loadedContexts,importedHandoff,savedHandoff;
        private TrayAccessibleMenuResult? lastAccessibleMenu;
        private long accessibleMenuReports;
        private readonly long[] acceptedOperations=new long[5],rejectedOperations=new long[5];
        private volatile bool stopped,drainingNative;
        private bool dirty=true;
        private string reason="Starting";
        private uint taskbarCreated;
        internal Task Ready=>ready.Task;
        private sealed record Request(MayFinderTrayBackend.IconIdentity Identity,long Generation,int X,int Y,long Deadline,TaskCompletionSource<bool> Completion);
        private sealed record Lookup(MayFinderTrayBackend.IconIdentity Identity,long Deadline,TaskCompletionSource<TrayContextTarget?> Completion);
        internal Host()
        {
            wndProc=WindowProc;events=WindowEvent;
            string[] args=Environment.GetCommandLineArgs();int at=Array.IndexOf(args,"--tray-capture-report");
            if(at>=0&&at+1<args.Length){try{reportPath=Path.GetFullPath(args[at+1]);}catch(ArgumentException){}}
            thread=new Thread(Run){IsBackground=true,Name="MayBi native tray observer"};thread.SetApartmentState(ApartmentState.STA);thread.Start();
        }
        private void Run()
        {
            IntPtr instance=GetModuleHandle(null);bool registered=false;
            try
            {
                taskbarCreated=RegisterWindowMessage("TaskbarCreated");
                var cls=new WindowClass{Procedure=wndProc,Instance=instance,ClassName=ControlClass};registered=RegisterClass(ref cls)!=0;
                if(!registered){SetReason("Native tray observer could not be registered");return;}
                control=CreateWindowEx(0x08000080,ControlClass,"MayBi notification observer",0x80000000,0,0,1,1,IntPtr.Zero,IntPtr.Zero,instance,IntPtr.Zero);
                if(control==IntPtr.Zero){SetReason("Native tray observer could not be created");return;}
                // Destruction is watched everywhere (any app can own an icon); creation only matters for
                // Explorer's taskbar, so that hook narrows to Explorer's process once it is known.
                hook=SetWinEventHook(0x8001,0x8001,IntPtr.Zero,events,0,0,2);
                ScopeCreateHook(0);
                SetTimer(control,new UIntPtr(1),1000,IntPtr.Zero);
                Synchronize();ImportHandoff();WriteReport();ready.TrySetResult(true);TrayCaptureHandoff.Warm();if(stopped)return;
                while(GetMessage(out var message,IntPtr.Zero,0,0)>0){TranslateMessage(ref message);DispatchMessage(ref message);}
            }
            catch(Exception ex)when(ex is InvalidOperationException or System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException or PlatformNotSupportedException)
            {SetReason("Native tray capture is unavailable: "+ex.GetType().Name);}
            finally
            {
                ready.TrySetResult(false);
                if(hook!=IntPtr.Zero)UnhookWinEvent(hook);
                if(createHook!=IntPtr.Zero){UnhookWinEvent(createHook);createHook=IntPtr.Zero;}
                bool couldSave=transport!=null;
                if(stopped&&couldSave)WriteHandoff();
                lock(stateGate)Detach("Observer stopped");
                if(control!=IntPtr.Zero){KillTimer(control,new UIntPtr(1));DestroyWindow(control);control=IntPtr.Zero;}
                if(registered)UnregisterClass(ControlClass,instance);
                while(requests.TryDequeue(out var request))request.Completion.TrySetResult(false);
                while(lookups.TryDequeue(out var lookup))lookup.Completion.TrySetResult(null);
                stopped=true;lifetime.Cancel();SetReason("Stopped");WriteReport(true);
            }
        }
        private void WindowEvent(IntPtr _,uint evt,IntPtr hwnd,int objectId,int childId,uint eventThread,uint time)
        {
            if(stopped||hwnd==IntPtr.Zero||objectId!=0||childId!=0)return;
            if(evt==0x8001)
            {
                Interlocked.Increment(ref destroyHints);
                if(hwnd==explorer&&control!=IntPtr.Zero){PostMessage(control,Resync,IntPtr.Zero,IntPtr.Zero);return;}
                if(!cache.Tracks(hwnd)){Interlocked.Increment(ref ignoredDestroyHints);return;}
                var observation=ObserveWindow(hwnd);
                int removed=cache.VerifyWindow(hwnd,observation);
                if(removed>0){Interlocked.Add(ref confirmedOwnerInvalidations,removed);dirty=true;}
                else Interlocked.Increment(ref ignoredDestroyHints);
            }
            if(evt==0x8001&&hwnd==explorer)
            {
                // Accessibility destroy notifications are hints, not proof that
                // the actual Shell_TrayWnd disappeared. Verify its HWND/PID/time
                // before discarding registrations, and cover delayed recreation.
                if(control!=IntPtr.Zero)PostMessage(control,Resync,IntPtr.Zero,IntPtr.Zero);
            }
            var cls=new StringBuilder(128);GetClassName(hwnd,cls,cls.Capacity);
            if(cls.ToString()=="Shell_TrayWnd"&&control!=IntPtr.Zero)PostMessage(control,Resync,IntPtr.Zero,IntPtr.Zero);
        }
        private void InvalidateAll(string cause)
        {cache.Clear();Interlocked.Increment(ref cacheResets);invalidations.AddOrUpdate(cause,1,(_,count)=>count+1);lastInvalidation=cause;dirty=true;}
        private void Detach(string cause)
        {
            inbox.Reset();InvalidateAll(cause);
            var previous=transport;transport=null;
            
            previous?.Dispose();
            dirty=true;
        }
        private void Synchronize()
        {
            SynchronizeCore();
            ScopeCreateHook(shellStamp.Pid);
        }
        // pid 0 watches every process, used only until Explorer is found again.
        private void ScopeCreateHook(uint pid)
        {
            if(stopped||(pid==createScope&&createHook!=IntPtr.Zero))return;
            var next=SetWinEventHook(0x8000,0x8000,IntPtr.Zero,events,pid,0,2);
            if(next==IntPtr.Zero)return;
            if(createHook!=IntPtr.Zero)UnhookWinEvent(createHook);
            createHook=next;createScope=pid;
        }
        private void SynchronizeCore()
        {
            var found=FindExplorer();
            lock(stateGate)
            {
                if(stopped)return;
                if(found.Handle==IntPtr.Zero)
                {
                    Interlocked.Increment(ref shellProbeMisses);
                    // GetShellWindow, enumeration and process queries can fail
                    // transiently. Only a positively ended/replaced known HWND
                    // authorizes losing the current native stream and cache.
                    if(explorer!=IntPtr.Zero&&TrayCaptureLifetime.Changed(shellStamp,ObserveWindow(explorer)))
                    {Detach("Explorer lifetime ended");explorer=IntPtr.Zero;shellStamp=default;}
                    SetReason("Explorer verification unavailable");return;
                }
                if(shellStamp!=found.Process||explorer!=found.Handle)
                {Detach("Explorer identity changed");shellStamp=found.Process;explorer=found.Handle;epoch++;dirty=true;}
                if(transport!=null){if(!inbox.Uncertain)SetReason("Ready");return;}
                if(attemptedEpoch==epoch&&Environment.TickCount64<retryAfter)return;
                attemptedEpoch=epoch;retryAfter=Environment.TickCount64+5000;
                try
                {
                    string library=TrayCaptureNativeLibrary.Extract();
                    long token=inbox.Token;
                    transport=MayBi.NativeTrayCapture.NativeTrayCaptureClient.Attach(explorer,library,(batch,gap)=>ReceiveNative(token,batch,gap));
                    attachedAt=Environment.TickCount64;
                    SetReason("Ready");
                    // Icons registered before this attach are unknown to the hook.
                    // Shortly after, ask apps to re-announce them (see Reannounce).
                    reannounceRound=0;if(control!=IntPtr.Zero)SetTimer(control,new UIntPtr(ReannounceTimer),ReannounceDelays[0],IntPtr.Zero);
                }
                catch(Exception ex)when(ex is InvalidOperationException or System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException or PlatformNotSupportedException or ArgumentException or BadImageFormatException)
                {SetReason("Native tray capture is unavailable: "+ex.GetType().Name);}
            }
        }
        private void ReceiveNative(long token,IReadOnlyList<MayBi.NativeTrayCapture.NativeTrayRecord> source,bool gap)
        {
            if(stopped||!inbox.Enqueue(token,source,gap))return;
            if(control!=IntPtr.Zero)PostMessage(control,NativeDrain,IntPtr.Zero,IntPtr.Zero);
        }
        // Broadcast the shell's own TaskbarCreated message, exactly as Explorer
        // does after it restarts. Apps answer by re-adding their icons; Explorer
        // refuses the duplicates, but the hook sees each owner's callback, which
        // makes icons that existed before MayBi started usable (ObserveExisting).
        private void Reannounce()
        {
            if(stopped||transport==null||taskbarCreated==0)return;
            if(PostMessage(new IntPtr(0xffff),taskbarCreated,IntPtr.Zero,IntPtr.Zero))Interlocked.Increment(ref reannounced);
            dirty=true;
        }
        private void DrainNative()
        {
            drainingNative=true;
            try
            {
            Synchronize();
            transport?.Poll();
            while(true)
            {
                if(!inbox.TryTake(out var batch))return;
                if(!inbox.IsCurrent(batch.Token)||transport==null){Interlocked.Increment(ref staleBatches);continue;}
                if(batch.Gap)
                {
                    InvalidateAll("Native record stream gap");inbox.CompleteGap(batch);Interlocked.Increment(ref ringGaps);SetReason("Native records were lost; waiting for fresh registrations");continue;
                }
                foreach(var record in batch.Records)
                {
                    Interlocked.Increment(ref records);lastRecordMs=Environment.TickCount64;
                    var identity=TrayNativeRecordValidation.Identity(record);
                    // DELETE is conservative even if Explorer refused it or the owner
                    // disappeared. No rejected registration can authorize a callback.
                    if(record.Operation==2)
                    {cache.Observe(new(2,identity.Window,identity.Uid,record.Flags,record.Callback,record.Version,identity.Guid),false,default,epoch);Interlocked.Increment(ref deletes);}
                    if(record.Operation>4){cache.Remove(identity);Interlocked.Increment(ref invalidOwners);continue;}
                    if(record.Result==0)
                    {
                        Interlocked.Increment(ref rejected);rejectedOperations[record.Operation]++;
                        if(record.Operation==0&&IsRegistered(identity))
                        {
                            var holder=ObserveWindow(identity.Window);
                            if(holder.State==TrayWindowState.Present&&TrayNativeRecordValidation.TryRefusedAdd(record,holder.Process,out var existing)&&cache.ObserveExisting(existing,holder.Process,epoch))
                                Interlocked.Increment(ref existingRecovered);
                        }
                        continue;
                    }
                    acceptedOperations[record.Operation]++;
                    if(record.Operation==2)continue;
                    var observation=ObserveWindow(identity.Window);
                    if(observation.State==TrayWindowState.Unknown&&TrayNativeRecordValidation.TryCapturedPacket(record,out var pending,out var captured)&&cache.ObservePending(pending,captured,epoch))
                        Interlocked.Increment(ref deferredOwnerRecords);
                    else
                    {
                        var owner=observation.Process;
                        if(!TrayNativeRecordValidation.TryPacket(record,owner,out var packet))
                        {cache.Remove(identity);Interlocked.Increment(ref invalidOwners);continue;}
                        cache.Observe(packet,true,owner,epoch);
                    }
                    if(record.Operation==0)Interlocked.Increment(ref adds);
                    if(record.Operation==1)Interlocked.Increment(ref modifies);
                    if(record.Operation==4)Interlocked.Increment(ref sets);
                }
                dirty=true;
            }
            }
            finally{drainingNative=false;}
        }
        private bool EpochValid()
        {
            if(stopped||transport==null||explorer==IntPtr.Zero||inbox.Uncertain||inbox.HasPending||drainingNative)return false;
            var found=FindExplorer();
            lock(stateGate)
            {
                if(transport==null)return false;
                if(found.Handle==IntPtr.Zero)
                {
                    Interlocked.Increment(ref shellProbeMisses);
                    if(TrayCaptureLifetime.Changed(shellStamp,ObserveWindow(explorer)))
                    {Detach("Explorer lifetime ended during context lookup");explorer=IntPtr.Zero;shellStamp=default;}
                    if(control!=IntPtr.Zero)PostMessage(control,Resync,IntPtr.Zero,IntPtr.Zero);return false;
                }
                if(found.Handle!=explorer||found.Process!=shellStamp)
                {Detach("Explorer identity changed during context lookup");if(control!=IntPtr.Zero)PostMessage(control,Resync,IntPtr.Zero,IntPtr.Zero);return false;}
                return true;
            }
        }
        private IntPtr WindowProc(IntPtr hwnd,uint message,IntPtr w,IntPtr l)
        {
            if(message==Dispatch){DispatchContexts();return IntPtr.Zero;}
            if(message==NativeDrain){DrainNative();return IntPtr.Zero;}
            if(message==Resync){Synchronize();dirty=true;return IntPtr.Zero;}
            if(message==taskbarCreated&&taskbarCreated!=0){Interlocked.Increment(ref taskbarEvents);Synchronize();dirty=true;return IntPtr.Zero;}
            if(message==StopMessage){PostQuitMessage(0);return IntPtr.Zero;}
            if(message==0x113&&w==new IntPtr(ReannounceTimer))
            {
                KillTimer(hwnd,new UIntPtr(ReannounceTimer));Reannounce();
                if(++reannounceRound<ReannounceDelays.Length&&transport!=null)SetTimer(hwnd,new UIntPtr(ReannounceTimer),ReannounceDelays[reannounceRound]-ReannounceDelays[reannounceRound-1],IntPtr.Zero);
                return IntPtr.Zero;
            }
            if(message==0x113){DrainNative();if(dirty)WriteReport();return IntPtr.Zero;}
            return DefWindowProc(hwnd,message,w,l);
        }
        internal bool TryGet(MayFinderTrayBackend.IconIdentity identity,out TrayContextTarget target)
        {
            if(Thread.CurrentThread==thread)return TryGetCore(identity,out target);
            target=default;
            if(stopped||control==IntPtr.Zero||lookups.Count>=64)return false;
            // Resolve on the observer thread, after its pending native changes.
            // A busy update stream should refresh the tuple rather than turn an
            // otherwise valid right-click into an intermittent failed lookup.
            long deadline=Environment.TickCount64+150;
            var completion=new TaskCompletionSource<TrayContextTarget?>(TaskCreationOptions.RunContinuationsAsynchronously);
            lookups.Enqueue(new(identity,deadline,completion));
            if(!PostMessage(control,Dispatch,IntPtr.Zero,IntPtr.Zero)){completion.TrySetResult(null);return false;}
            try
            {
                var resolved=completion.Task.WaitAsync(TimeSpan.FromMilliseconds(150),lifetime.Token).GetAwaiter().GetResult();
                if(resolved is not {} result)return false;target=result;return true;
            }
            catch(Exception error)when(error is TimeoutException or OperationCanceledException){return false;}
        }
        private bool TryGetCore(MayFinderTrayBackend.IconIdentity identity,out TrayContextTarget target)
        {
            target=default;
            if(!EpochValid())return ContextFailure("ExplorerOrStreamUnverified");
            cache.Revalidate(identity,ObserveWindow);
            if(!cache.TryGet(identity,out var candidate)&&!(AdoptQtConvention(identity)&&cache.TryGet(identity,out candidate)))return ContextFailure("AcceptedProtocolIncomplete");
            if(candidate.Epoch!=epoch)return ContextFailure("ExplorerEpochChanged");
            if(!TrayCaptureLifetime.Matches(candidate.Process,ObserveWindow(candidate.Owner)))return ContextFailure("OwnerUnverified");
            if(!IsRegistered(identity))return ContextFailure("RegistrationUnavailable");
            if(inbox.Uncertain||inbox.HasPending||drainingNative||!cache.TryGet(identity,out var confirmed)||confirmed!=candidate)return ContextFailure("PendingRegistrationChange");
            target=candidate;return true;
        }
        // Qt 6 ignores TaskbarCreated while its icon is still registered, so an
        // icon it added before MayBi started never reveals its callback. Every Qt
        // tray icon uses one fixed protocol: a "Qt<version>TrayIconMessageWindowClass"
        // owner, callback WM_APP+101 and NOTIFYICON_VERSION_4. Adopt it only for a
        // still-registered UID icon whose live owner window has exactly that class.
        private bool AdoptQtConvention(MayFinderTrayBackend.IconIdentity identity)
        {
            if(identity.Window==IntPtr.Zero||identity.Guid!=Guid.Empty||identity.Uid>ushort.MaxValue)return false;
            var owner=ObserveWindow(identity.Window);
            if(owner.State!=TrayWindowState.Present||!TrayQtConvention.IsTrayWindowClass(owner.Process.ClassName)||!IsRegistered(identity))return false;
            if(!cache.ObserveExisting(new(0,identity.Window,identity.Uid,1,TrayQtConvention.Callback,null,Guid.Empty),owner.Process,epoch,TrayQtConvention.Version))return false;
            Interlocked.Increment(ref qtConventions);dirty=true;return true;
        }
        private bool ContextFailure(string cause)
        {lastContextFailure=cause;contextFailures.AddOrUpdate(cause,1,(_,count)=>count+1);dirty=true;return false;}
        internal void ReportContextStage(MayFinderTrayBackend.IconIdentity identity,string stage,uint ownerPid=0,TrayContextTarget? target=null)
        {
            var attempt=new TrayContextAttempt(identity.Key,stage,ownerPid,Environment.TickCount64);
            if(target is {} evidence)attempt=attempt.WithTarget(evidence);
            Volatile.Write(ref lastContextAttempt,attempt);recentContextAttempts.Enqueue(attempt);
            while(recentContextAttempts.Count>32)recentContextAttempts.TryDequeue(out _);dirty=true;
        }
        internal Task<bool> Context(MayFinderTrayBackend.IconIdentity identity,long generation,int x,int y,long deadline=0)
        {
            if(stopped||control==IntPtr.Zero||requests.Count>=64||x<short.MinValue||x>short.MaxValue||y<short.MinValue||y>short.MaxValue){ReportContextStage(identity,"HostDispatchUnavailable");return Task.FromResult(false);}
            long now=Environment.TickCount64,expires=Math.Min(now+1500,deadline>0?deadline:long.MaxValue);if(now>=expires){ReportContextStage(identity,"HostDeadlineExpired");return Task.FromResult(false);}
            ReportContextStage(identity,"HostQueued");
            var completion=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);requests.Enqueue(new(identity,generation,x,y,expires,completion));
            if(!PostMessage(control,Dispatch,IntPtr.Zero,IntPtr.Zero))completion.TrySetResult(false);return TrayContextWait.Complete(completion.Task,expires,lifetime.Token);
        }
        private void DispatchContexts()
        {
            while(lookups.TryDequeue(out var lookup))
            {
                if(lookup.Completion.Task.IsCompleted)continue;
                DrainNative();
                lookup.Completion.TrySetResult(Environment.TickCount64<lookup.Deadline&&TryGetCore(lookup.Identity,out var current)&&Environment.TickCount64<lookup.Deadline?current:null);
            }
            while(requests.TryDequeue(out var request))
            {
                if(request.Completion.Task.IsCompleted)continue;
                DrainNative();
                if(Environment.TickCount64>=request.Deadline||!TryGet(request.Identity,out var target)||target.Generation!=request.Generation||Environment.TickCount64>=request.Deadline)
                {ReportContextStage(request.Identity,"DispatchExpiredOrRegistrationChanged");ContextFailure("DispatchExpiredOrRegistrationChanged");request.Completion.TrySetResult(false);continue;}
                string stage=TrayContextForeground.Dispatch(target,request.X,request.Y,AllowSetForegroundWindow,PostMessage,
                    ()=>Environment.TickCount64<request.Deadline&&!inbox.Uncertain&&!inbox.HasPending&&!drainingNative&&target.Epoch==epoch&&cache.TryGet(request.Identity,out var current)&&current==target);
                bool queued=TrayContextForeground.IsQueued(stage);ReportContextStage(request.Identity,stage,target.Process.Pid,target);
                if(queued)Interlocked.Increment(ref dispatches);else ContextFailure(stage);request.Completion.TrySetResult(queued);
            }
        }
        internal void ReportSnapshot(int items,int contexts){loadedItems=items;loadedContexts=contexts;dirty=true;WriteReport();}
        internal void ReportAccessibleMenu(TrayAccessibleMenuResult result){Volatile.Write(ref lastAccessibleMenu,result);Interlocked.Increment(ref accessibleMenuReports);dirty=true;}
        internal object Snapshot()
        {
            var count=cache.Counts;
            lock(stateGate)return new
            {
                Enabled=!stopped,ObserverPid=Environment.ProcessId,HostHwnd=0L,ControlHwnd=control.ToInt64(),OriginalExplorerHwnd=explorer.ToInt64(),OriginalExplorerPid=shellStamp.Pid,Epoch=epoch,
                NativeAttached=transport!=null,AttachedForMs=transport==null?0:Math.Max(0,Environment.TickCount64-attachedAt),Status=reason,
                NativeRecords=Interlocked.Read(ref records),AcceptedAdds=Interlocked.Read(ref adds),AcceptedModifies=Interlocked.Read(ref modifies),AcceptedSetVersions=Interlocked.Read(ref sets),Deletes=Interlocked.Read(ref deletes),RejectedRecords=Interlocked.Read(ref rejected),InvalidOwners=Interlocked.Read(ref invalidOwners),
                RingGaps=Interlocked.Read(ref ringGaps),ParentQueueGaps=inbox.Overflows,StaleBatches=Interlocked.Read(ref staleBatches),LastRecordMs=Interlocked.Read(ref lastRecordMs),AcceptedOperations=(long[])acceptedOperations.Clone(),RejectedOperations=(long[])rejectedOperations.Clone(),TaskbarCreatedEvents=Interlocked.Read(ref taskbarEvents),
                DestroyHints=Interlocked.Read(ref destroyHints),IgnoredDestroyHints=Interlocked.Read(ref ignoredDestroyHints),ConfirmedOwnerInvalidations=Interlocked.Read(ref confirmedOwnerInvalidations),ShellProbeMisses=Interlocked.Read(ref shellProbeMisses),CacheResets=Interlocked.Read(ref cacheResets),LastInvalidation=lastInvalidation,Invalidations=invalidations.ToDictionary(pair=>pair.Key,pair=>pair.Value,StringComparer.Ordinal),RejectedCacheAdmissions=cache.RejectedAdmissions,
                CachedEntries=count.Entries,ContextReady=count.Ready,ContextDispatches=Interlocked.Read(ref dispatches),LastContextAttempt=Volatile.Read(ref lastContextAttempt),RecentContextAttempts=recentContextAttempts.ToArray(),LastContextFailure=lastContextFailure,ContextFailures=contextFailures.ToDictionary(pair=>pair.Key,pair=>pair.Value,StringComparer.Ordinal),
                DeferredOwnerRecords=Interlocked.Read(ref deferredOwnerRecords),ExistingIconsRecovered=Interlocked.Read(ref existingRecovered),TaskbarReannouncements=Interlocked.Read(ref reannounced),QtConventionIcons=Interlocked.Read(ref qtConventions),PendingOwnerVerification=cache.PendingOwnerVerification,
                LoadedItems=loadedItems,LoadedContexts=loadedContexts,AccessibleMenuReports=Interlocked.Read(ref accessibleMenuReports),LastAccessibleMenu=Volatile.Read(ref lastAccessibleMenu),ImportedHandoffHints=importedHandoff,SavedHandoff=savedHandoff,CapturedUtc=DateTime.UtcNow
            };
        }
        private bool ValidHandoffOwner(TrayHandoffIcon icon)
        {
            var hwnd=new IntPtr(icon.Owner);uint tid=GetWindowThreadProcessId(hwnd,out uint pid);var cls=new StringBuilder(256);GetClassName(hwnd,cls,cls.Capacity);
            return tid==icon.Thread&&pid==icon.Pid&&OwnerStamp(hwnd)==new TrayOwnerStamp(icon.Pid,icon.Created,icon.Thread,icon.ClassName)&&cls.ToString()==icon.ClassName&&IsRegistered(new(hwnd,icon.Uid,icon.IconGuid));
        }
        private void ImportHandoff()
        {
            if(!EpochValid())return;
            foreach(var icon in TrayCaptureHandoff.Consume(TrayCaptureHandoff.ProfilePath,DateTime.UtcNow,shellStamp.Pid,shellStamp.Created,explorer.ToInt64(),ValidHandoffOwner))
            {cache.ImportHint(icon,epoch);importedHandoff++;}dirty=true;
        }
        private void WriteHandoff()
        {
            var actual=FindExplorer();if(actual.Handle!=explorer||actual.Process!=shellStamp||explorer==IntPtr.Zero)return;
            var icons=new List<TrayHandoffIcon>();foreach(var captured in cache.Export(epoch))
            {
                var target=captured.Target;uint tid=GetWindowThreadProcessId(target.Owner,out uint pid);var cls=new StringBuilder(256);GetClassName(target.Owner,cls,cls.Capacity);
                var icon=new TrayHandoffIcon(target.Owner.ToInt64(),target.Uid,captured.Identity.Guid,target.Callback,target.Version,pid,target.Process.Created,tid,cls.ToString());if(TrayCaptureHandoff.IconEligible(icon,ValidHandoffOwner))icons.Add(icon);
            }
            try{if(icons.Count>0){TrayCaptureHandoff.Write(TrayCaptureHandoff.ProfilePath,new(DateTime.UtcNow,Guid.NewGuid(),shellStamp.Pid,shellStamp.Created,explorer.ToInt64(),icons.ToArray()));savedHandoff=icons.Count;}}
            // The handoff is optional. This runs while the observer thread ends, where any escaping
            // error (such as a part missing after the exe was deleted) would crash the process.
            catch(Exception){}
        }
        private void SetReason(string value){lock(stateGate){reason=value;dirty=true;}}
        private void WriteReport(bool force=false)
        {
            if(reportPath==null)return;lock(reportGate)
            {
                long now=Environment.TickCount64;if(!force&&now-lastReport<1000)return;
                try{string? dir=Path.GetDirectoryName(reportPath);if(dir!=null)Directory.CreateDirectory(dir);File.WriteAllText(reportPath,JsonSerializer.Serialize(Snapshot(),new JsonSerializerOptions{WriteIndented=true}));lastReport=now;dirty=false;}
                catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException){}
            }
        }
        public void Dispose()
        {
            stopped=true;lifetime.Cancel();
            while(requests.TryDequeue(out var request))request.Completion.TrySetResult(false);
            while(lookups.TryDequeue(out var lookup))lookup.Completion.TrySetResult(null);
            if(control!=IntPtr.Zero)PostMessage(control,StopMessage,IntPtr.Zero,IntPtr.Zero);
            if(Thread.CurrentThread!=thread)thread.Join(1000);
        }
    }

    private static (IntPtr Handle,TrayOwnerStamp Process) FindExplorer()
    {
        GetWindowThreadProcessId(GetShellWindow(),out uint pid);if(pid==0)return default;
        var process=OpenProcess(0x1000,false,pid);if(process==IntPtr.Zero)return default;
        TrayOwnerStamp stamp;
        try
        {
            var path=new StringBuilder(4096);int size=path.Capacity;
            string expected=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
            if(!QueryFullProcessImageName(process,0,path,ref size) || !path.ToString().Equals(expected,StringComparison.OrdinalIgnoreCase) || !GetProcessTimes(process,out long created,out _,out _,out _))return default;
            if(!ProcessIdToSessionId(pid,out uint session) || !ProcessIdToSessionId((uint)Environment.ProcessId,out uint ownSession) || session!=ownSession)return default;
            stamp=new(pid,created);
        }
        finally{CloseHandle(process);}
        IntPtr result=IntPtr.Zero;
        EnumWindows((hwnd,_)=>{GetWindowThreadProcessId(hwnd,out uint owner);if(owner==pid){var cls=new StringBuilder(128);GetClassName(hwnd,cls,cls.Capacity);if(cls.ToString()=="Shell_TrayWnd"){result=hwnd;return false;}}return true;},IntPtr.Zero);
        var observed=ObserveWindow(result);
        return observed.State==TrayWindowState.Present&&observed.Process.Pid==stamp.Pid&&observed.Process.Created==stamp.Created?(result,observed.Process):default;
    }
    private static TrayOwnerStamp OwnerStamp(IntPtr window)
    {var observation=ObserveWindow(window);return observation.State==TrayWindowState.Present?observation.Process:default;}
    private static TrayWindowObservation ObserveWindow(IntPtr window)
    {
        if(window==IntPtr.Zero)return new(TrayWindowState.Missing);
        uint thread=GetWindowThreadProcessId(window,out uint pid);
        if(thread==0||pid==0)return new(IsWindow(window)?TrayWindowState.Unknown:TrayWindowState.Missing);
        var process=OpenProcess(0x1000|0x100000,false,pid);if(process==IntPtr.Zero)return new(TrayWindowState.Unknown);
        try
        {
            if(WaitForSingleObject(process,0)==0)return new(TrayWindowState.Missing);
            var cls=new StringBuilder(256);
            if(GetClassName(window,cls,cls.Capacity)==0||!GetProcessTimes(process,out long created,out _,out _,out _)||created==0)return new(TrayWindowState.Unknown);
            uint verifiedThread=GetWindowThreadProcessId(window,out uint verifiedPid);
            if(verifiedThread==0||verifiedPid==0)return new(IsWindow(window)?TrayWindowState.Unknown:TrayWindowState.Missing);
            if(verifiedThread!=thread||verifiedPid!=pid)return new(TrayWindowState.Unknown);
            return new(TrayWindowState.Present,new(pid,created,thread,cls.ToString()));
        }
        finally{CloseHandle(process);}
    }
    private static bool IsRegistered(MayFinderTrayBackend.IconIdentity identity)
    {var native=new IconIdentifier{Size=(uint)Marshal.SizeOf<IconIdentifier>(),Window=identity.Window,Uid=identity.Uid,Guid=identity.Guid};return Shell_NotifyIconGetRect(ref native,out _)==0;}
    [StructLayout(LayoutKind.Sequential)]private struct IconIdentifier{internal uint Size;internal IntPtr Window;internal uint Uid;internal Guid Guid;}
    [StructLayout(LayoutKind.Sequential)]private struct Rect{internal int Left,Top,Right,Bottom;}
    private delegate IntPtr WndProc(IntPtr window,uint message,IntPtr w,IntPtr l);
    private delegate bool EnumProc(IntPtr window,IntPtr parameter);
    private delegate void WinEventProc(IntPtr hook,uint evt,IntPtr window,int objectId,int childId,uint thread,uint time);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]private struct WindowClass{internal uint Style;internal WndProc Procedure;internal int ClassExtra,WindowExtra;internal IntPtr Instance,Icon,Cursor,Background;internal string? Menu;internal string ClassName;}
    [StructLayout(LayoutKind.Sequential)]private struct Message{internal IntPtr Window;internal uint Id;internal IntPtr W,L;internal uint Time;internal int X,Y;internal uint Reserved;}
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern ushort RegisterClass(ref WindowClass cls);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern bool UnregisterClass(string cls,IntPtr instance);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern IntPtr CreateWindowEx(uint extended,string cls,string title,uint style,int x,int y,int width,int height,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr parameter);
    [DllImport("user32.dll")]private static extern bool DestroyWindow(IntPtr window);
    [DllImport("user32.dll")]private static extern IntPtr DefWindowProc(IntPtr window,uint message,IntPtr w,IntPtr l);
    [DllImport("user32.dll")]private static extern int GetMessage(out Message message,IntPtr window,uint min,uint max);
    [DllImport("user32.dll")]private static extern bool TranslateMessage(ref Message message);
    [DllImport("user32.dll")]private static extern IntPtr DispatchMessage(ref Message message);
    [DllImport("user32.dll")]private static extern void PostQuitMessage(int code);
    [DllImport("user32.dll")]private static extern bool PostMessage(IntPtr window,uint message,IntPtr w,IntPtr l);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern uint RegisterWindowMessage(string text);
    [DllImport("user32.dll")]private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")]private static extern bool EnumWindows(EnumProc callback,IntPtr parameter);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetClassName(IntPtr window,StringBuilder text,int capacity);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    [DllImport("user32.dll")]private static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")]private static extern UIntPtr SetTimer(IntPtr window,UIntPtr id,uint ms,IntPtr callback);
    [DllImport("user32.dll")]private static extern bool KillTimer(IntPtr window,UIntPtr id);
    [DllImport("user32.dll")]private static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,WinEventProc callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll")]private static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")]private static extern bool AllowSetForegroundWindow(uint pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]private static extern IntPtr GetModuleHandle(string? name);
    [DllImport("kernel32.dll")]private static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll")]private static extern uint WaitForSingleObject(IntPtr handle,uint milliseconds);
    [DllImport("kernel32.dll")]private static extern bool GetProcessTimes(IntPtr process,out long created,out long exited,out long kernel,out long user);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]private static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder path,ref int length);
    [DllImport("kernel32.dll")]private static extern bool ProcessIdToSessionId(uint pid,out uint session);
    [DllImport("shell32.dll")]private static extern int Shell_NotifyIconGetRect(ref IconIdentifier icon,out Rect rect);
}
