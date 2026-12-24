using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

namespace MayBi;

internal enum VolumeKeyAction { Mute,Down,Up }

// This state machine is also usable in isolated tests without installing a hook
// or sending any keyboard input. A passed down always keeps its matching up.
internal sealed class VolumeKeyPolicy
{
    private readonly byte[] routes=new byte[3]; // 0: up, 1: owned, 2: passed
    internal bool Process(int key,bool down,Func<VolumeKeyAction,bool> tryAccept)
    {
        int index=key-0xAD;
        if((uint)index>=3)return false;
        if(!down)
        {
            bool owned=routes[index]==1;routes[index]=0;return owned;
        }
        // A gesture already handed to Windows stays with Windows, including
        // repeats. If MayBi loses availability during its gesture, the next
        // down and the final up pass through together.
        if(routes[index]==2)return false;
        bool accepted=false;
        try{accepted=tryAccept((VolumeKeyAction)index);}catch { }
        routes[index]=accepted?(byte)1:(byte)2;
        return accepted;
    }
}

/// <summary>
/// Opt-in interception of standard Windows volume virtual keys only.
/// The owner supplies a fast, thread-safe availability snapshot in canHandle;
/// it must never access COM, dispatch synchronously, or wait for UI work.
/// handle runs on the supplied dispatcher and returns true only when it applied
/// the audio operation. Returning false must mean no audio change was made.
/// </summary>
internal sealed class VolumeKeyHook:IDisposable
{
    private const int MaximumPending=32;
    private readonly Dispatcher dispatcher;
    private readonly Func<VolumeKeyAction,bool> canHandle,handle;
    private readonly bool diagnosticInput;
    private readonly Native.HookProc callback;
    private readonly Func<VolumeKeyAction,bool> tryAccept;
    private readonly VolumeKeyPolicy policy=new();
    private Dispatcher? inputDispatcher;
    private IntPtr hook;
    private int disposed,pending;
    // Set by the hook itself: proof that Windows still calls it. Both belong to the input thread.
    private bool heard;
    private uint lastInput;
    private static readonly UIntPtr FallbackTag=new(0x4D42564B);
    internal static readonly UIntPtr DiagnosticTag=new(0x4D425654);
    internal bool Installed=>Volatile.Read(ref hook)!=IntPtr.Zero&&Volatile.Read(ref disposed)==0;

    internal VolumeKeyHook(Dispatcher dispatcher,Func<VolumeKeyAction,bool> canHandle,
        Func<VolumeKeyAction,bool> handle,bool diagnosticInput=false)
    {
        this.dispatcher=dispatcher??throw new ArgumentNullException(nameof(dispatcher));
        this.canHandle=canHandle??throw new ArgumentNullException(nameof(canHandle));
        this.handle=handle??throw new ArgumentNullException(nameof(handle));
        this.diagnosticInput=diagnosticInput;callback=Handle;tryAccept=TryAccept;
        // A dedicated message loop keeps UI/COM work out of the low-level
        // callback and prevents rendering stalls from timing out the hook.
        var worker=new Thread(InputLoop){IsBackground=true,Name="MayBi volume keys"};
        worker.SetApartmentState(ApartmentState.STA);worker.Start();
    }

    private void InputLoop()
    {
        var loop=Dispatcher.CurrentDispatcher;Volatile.Write(ref inputDispatcher,loop);
        try
        {
            if(Volatile.Read(ref disposed)!=0)return;
            Install();
            // Windows silently removes a low-level hook that once answered too
            // slowly, and installation can fail at logon. Retry a missing hook,
            // and renew one that stayed silent while the person used the PC.
            var keeper=new DispatcherTimer(TimeSpan.FromSeconds(5),DispatcherPriority.Background,(_,_)=>
            {
                if(Volatile.Read(ref disposed)!=0)return;
                uint input=LastInput();bool used=input!=lastInput;lastInput=input;
                if(NeedsRenewal(heard,used))Remove();
                heard=false;Install();
            },loop);
            keeper.Start();
            Dispatcher.Run();
        }
        catch { /* Installation failure leaves the original Windows route. */ }
        finally
        {
            Remove();
            Volatile.Write(ref inputDispatcher,null);GC.KeepAlive(callback);
        }
    }
    // Mouse use alone also renews the hook: it is cheap, and the next key press must find a live one.
    // A held key repeats, so the hook hears it and is never replaced in the middle of a press.
    internal static bool NeedsRenewal(bool heard,bool used)=>used&&!heard;
    private void Install()
    {
        if(hook==IntPtr.Zero)Volatile.Write(ref hook,Native.SetWindowsHookEx(13,callback,Native.GetModuleHandle(null),0));
    }
    private void Remove()
    {
        var installed=Interlocked.Exchange(ref hook,IntPtr.Zero);
        if(installed!=IntPtr.Zero)Native.UnhookWindowsHookEx(installed);
    }
    private static uint LastInput(){var info=new LastInputInfo{Size=(uint)Marshal.SizeOf<LastInputInfo>()};return GetLastInputInfo(ref info)?info.Time:0;}

    private IntPtr Handle(int code,IntPtr message,IntPtr pointer)
    {
        heard=true;
        try
        {
            if(code>=0&&Volatile.Read(ref disposed)==0&&message.ToInt32() is 0x100 or 0x101 or 0x104 or 0x105)
            {
                // Read only the virtual key for ordinary input. No modifier
                // polling, allocation, scheduling, or text retention occurs.
                int key=Marshal.ReadInt32(pointer);
                if(key is >=0xAD and <=0xAF)
                {
                    var data=Marshal.PtrToStructure<KeyData>(pointer);
                    bool injected=(data.Flags&0x10)!=0;
                    // Production ignores all injected input, including our
                    // fallback. Diagnostics never take a physical user's key.
                    if(diagnosticInput?injected&&data.Extra==DiagnosticTag:!injected)
                    {
                        bool down=message.ToInt32() is 0x100 or 0x104;
                        if(policy.Process(key,down,tryAccept))return new(1);
                    }
                }
            }
        }
        catch { /* A failing owner must never block unrelated keyboard input. */ }
        return Native.CallNextHookEx(hook,code,message,pointer);
    }

    private bool TryAccept(VolumeKeyAction action)
    {
        if(Volatile.Read(ref disposed)!=0||dispatcher.HasShutdownStarted||dispatcher.HasShutdownFinished||!canHandle(action))return false;
        if(Interlocked.Increment(ref pending)>MaximumPending){Interlocked.Decrement(ref pending);return false;}
        var press=new PendingPress(this,action);
        try
        {
            var operation=dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(press.Execute));
            operation.Aborted+=(_,_)=>press.Abort();
            // Shutdown may abort before the event handler was attached.
            if(operation.Status==DispatcherOperationStatus.Aborted)press.Abort();
            return true;
        }
        catch{Interlocked.Decrement(ref pending);return false;}
    }

    private sealed class PendingPress
    {
        private readonly VolumeKeyHook owner;
        private readonly VolumeKeyAction action;
        private int completed;
        internal PendingPress(VolumeKeyHook owner,VolumeKeyAction action){this.owner=owner;this.action=action;}
        internal void Execute()
        {
            if(Interlocked.Exchange(ref completed,1)!=0)return;
            bool handled=false;
            try
            {
                if(Volatile.Read(ref owner.disposed)==0&&owner.canHandle(action))handled=owner.handle(action);
            }
            catch { /* Restore the native route if the audio service failed. */ }
            finally
            {
                Interlocked.Decrement(ref owner.pending);
                if(!handled)owner.Fallback(action);
            }
        }
        internal void Abort()
        {
            if(Interlocked.Exchange(ref completed,1)!=0)return;
            Interlocked.Decrement(ref owner.pending);
            // BeginInvoke can already be aborted when called from the hook.
            // Keep native fallback work outside that callback as well.
            ThreadPool.QueueUserWorkItem(_=>owner.Fallback(action));
        }
    }

    private void Fallback(VolumeKeyAction action)
    {
        // An already swallowed down cannot be returned to the old hook call.
        // Replay exactly one tagged native press; its physical up remains owned.
        // SendInput can be blocked by UIPI, so this late fallback is best effort.
        // Diagnostic failure must never change the real machine's volume.
        if(diagnosticInput)return;
        try
        {
            ushort key=(ushort)(0xAD+(int)action);
            var inputs=new[]{Key(key,false),Key(key,true)};
            SendInput(2,inputs,Marshal.SizeOf<Input>());
        }
        catch { /* No shell changes or retry loop when native input is blocked. */ }
    }

    private static Input Key(ushort key,bool up)=>new(){Type=1,Data=new Union{Keyboard=new(){Key=key,Flags=up?2u:0u,Extra=FallbackTag}}};

    public void Dispose()
    {
        if(Interlocked.Exchange(ref disposed,1)!=0)return;
        var loop=Volatile.Read(ref inputDispatcher);
        try{if(loop!=null&&!loop.HasShutdownStarted)loop.BeginInvokeShutdown(DispatcherPriority.Send);}
        catch { /* The input loop may already be shutting down. */ }
    }

    [StructLayout(LayoutKind.Sequential)]private struct KeyData{public uint Key,Scan,Flags,Time;public UIntPtr Extra;}
    [StructLayout(LayoutKind.Sequential)]private struct KeyboardInput{public ushort Key,Scan;public uint Flags,Time;public UIntPtr Extra;}
    [StructLayout(LayoutKind.Sequential)]private struct MouseInput{public int X,Y;public uint Data,Flags,Time;public UIntPtr Extra;}
    [StructLayout(LayoutKind.Explicit)]private struct Union{[FieldOffset(0)]public KeyboardInput Keyboard;[FieldOffset(0)]public MouseInput Mouse;}
    [StructLayout(LayoutKind.Sequential)]private struct Input{public uint Type;public Union Data;}
    [StructLayout(LayoutKind.Sequential)]private struct LastInputInfo{public uint Size,Time;}
    [DllImport("user32.dll")]private static extern bool GetLastInputInfo(ref LastInputInfo info);
    [DllImport("user32.dll",SetLastError=true)]private static extern uint SendInput(uint count,Input[] inputs,int size);
}
