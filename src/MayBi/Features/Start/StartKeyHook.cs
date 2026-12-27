using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

namespace MayBi;

internal enum StartKeyAction { Pass,MayBi,Windows }
// No text is retained. Win chords pass through untouched; only a bare release is replaced.
internal sealed class StartKeyPolicy
{
    private bool left,right,used,control;
    internal bool Tracking=>left||right;
    internal void Reset()=>left=right=used=control=false;
    internal void TakeChord(){if(Tracking)used=true;}
    internal static bool SuspendFor(VisibilitySnapshot snapshot)=>snapshot.Eligible&&(snapshot.Game||snapshot.FullscreenManaged);
    internal StartKeyAction Process(int key,bool down,Func<int,bool> pressed)
    {
        // Most input must not query modifier state, schedule work, or do
        // anything other than pass through. Only a Win gesture needs it.
        if(key is not (0x5B or 0x5C))return Tracking?Process(key,down,false,false,false):StartKeyAction.Pass;
        // The release of Win is not seen on the lock screen (Win + L), so a new press checks a remembered one against the keyboard.
        if(down){if(left&&!pressed(0x5B))left=false;if(right&&!pressed(0x5C))right=false;}
        return Process(key,down,pressed(0x11),down&&pressed(0x12),down&&pressed(0x10));
    }
    internal StartKeyAction Process(int key,bool down,bool ctrl,bool alt,bool shift)
    {
        bool win=key is 0x5B or 0x5C;
        if(!win){if(left || right){if(key is 0x11 or 0xA2 or 0xA3)control|=down;else if(down)used=true;}return StartKeyAction.Pass;}
        if(down)
        {
            if(key==0x5B?left:right)return StartKeyAction.Pass;
            if(!left && !right){used=alt || shift;control=ctrl;}else used=true;
            if(key==0x5B)left=true;else right=true;
            return StartKeyAction.Pass;
        }
        bool wasDown=key==0x5B?left:right;if(key==0x5B)left=false;else right=false;
        if(!wasDown || left || right)return StartKeyAction.Pass;
        var result=used?StartKeyAction.Pass:control || ctrl?StartKeyAction.Windows:StartKeyAction.MayBi;used=control=false;return result;
    }
}
internal sealed class StartKeyHook:IDisposable
{
    private readonly Native.HookProc callback;
    private readonly Dispatcher dispatcher;
    private readonly Action toggle,windowsStart;
    private readonly bool diagnosticInput;
    private static readonly UIntPtr TestTag=new(0x4D425445);
    private readonly StartKeyPolicy policy=new();
    private static readonly Func<int,bool> ReadModifier=Pressed;
    private Dispatcher? inputDispatcher;
    private IntPtr hook;
    // The low bit indicates suspension; the remaining bits identify the
    // gesture generation. Every pause/resume invalidates a queued action.
    private int mode,policyMode=-1,disposed;
    // Set by the hook itself: proof that Windows still calls it.
    private bool heard;
    private uint lastInput;
    private const int CheckSeconds=5,TicksUntilRenewal=60;
    private static readonly UIntPtr Tag=new(0x4D425354);
    private static int chord;
    // Another MayBi hook kept a key of a Win combination, so this one never sees it.
    internal static void NoteChord()=>Volatile.Write(ref chord,1);
    internal bool Active=>Volatile.Read(ref hook)!=IntPtr.Zero&&Volatile.Read(ref disposed)==0&&(Volatile.Read(ref mode)&1)==0;
    internal bool Installed=>Volatile.Read(ref hook)!=IntPtr.Zero;
    internal StartKeyHook(Dispatcher dispatcher,Action toggle,Action? windowsStart=null,bool diagnosticInput=false,bool initiallySuspended=false)
    {
        this.dispatcher=dispatcher;this.toggle=toggle;this.windowsStart=windowsStart??OpenWindowsStart;this.diagnosticInput=diagnosticInput;callback=Handle;
        mode=initiallySuspended?1:0;
        // WH_KEYBOARD_LL runs on the installing thread. The normal WPF
        // dispatcher may be busy rendering or making a native shell call.
        // Run the hook on a dedicated message loop instead, with no waits
        // for the UI from the input callback or from foreground changes.
        var worker=new Thread(InputLoop){IsBackground=true,Name="MayBi Start input"};
        worker.SetApartmentState(ApartmentState.STA);worker.Start();
    }
    internal void SetSuspended(bool suspended)
    {
        int before,after,bit=suspended?1:0;
        do
        {
            before=Volatile.Read(ref mode);if((before&1)==bit||Volatile.Read(ref disposed)!=0)return;
            after=unchecked(((before+2)&~1)|bit);
        }while(Interlocked.CompareExchange(ref mode,after,before)!=before);
        var loop=Volatile.Read(ref inputDispatcher);
        if(loop!=null&&!loop.HasShutdownStarted)loop.BeginInvoke(DispatcherPriority.Send,new Action(Reconcile));
    }
    private void InputLoop()
    {
        var loop=Dispatcher.CurrentDispatcher;Volatile.Write(ref inputDispatcher,loop);
        try
        {
            if(Volatile.Read(ref disposed)!=0)return;
            Reconcile();
            // Windows silently removes a low-level hook that once answered too
            // slowly, and installation can fail at logon. Retry a missing hook,
            // and renew one that stayed silent while the person used the PC.
            int ticks=0;
            var keeper=new DispatcherTimer(TimeSpan.FromSeconds(CheckSeconds),DispatcherPriority.Background,(_,_)=>
            {
                try
                {
                    if(Volatile.Read(ref disposed)!=0||(Volatile.Read(ref mode)&1)!=0)return;
                    uint input=LastInput();bool used=input!=lastInput;lastInput=input;
                    if(NeedsRenewal(heard,used,policy.Tracking,++ticks))RemoveHook();
                    heard=false;Reconcile();
                }
                catch{}
            },loop);
            keeper.Start();
            Dispatcher.Run();
        }
        catch { /* If installation fails, leave Windows input untouched. */ }
        finally{RemoveHook();Volatile.Write(ref inputDispatcher,null);}
    }
    // Mouse use alone also renews the hook: it is cheap, and the next press of Win must find a live one.
    internal static bool NeedsRenewal(bool heard,bool used,bool tracking,int ticks)=>!tracking&&(used&&!heard||ticks%TicksUntilRenewal==0);
    private static uint LastInput(){var info=new LastInputInfo{Size=(uint)Marshal.SizeOf<LastInputInfo>()};return GetLastInputInfo(ref info)?info.Time:0;}
    private void Reconcile()
    {
        int current=Volatile.Read(ref mode);
        if(policyMode!=current){policy.Reset();policyMode=current;}
        if(Volatile.Read(ref disposed)!=0||(current&1)!=0){RemoveHook();return;}
        if(hook==IntPtr.Zero)Volatile.Write(ref hook,Native.SetWindowsHookEx(13,callback,Native.GetModuleHandle(null),0));
    }
    private void RemoveHook()
    {
        var handle=Interlocked.Exchange(ref hook,IntPtr.Zero);
        if(handle!=IntPtr.Zero)Native.UnhookWindowsHookEx(handle);
        GC.KeepAlive(callback);
    }
    private IntPtr Handle(int code,IntPtr message,IntPtr pointer)
    {
        heard=true;
        try
        {
            int current=Volatile.Read(ref mode);
            if(Volatile.Read(ref disposed)==0&&(current&1)==0&&code>=0 && message.ToInt32() is 0x100 or 0x101 or 0x104 or 0x105)
            {
                if(policyMode!=current){policy.Reset();policyMode=current;}
                var key=Marshal.PtrToStructure<KeyData>(pointer);
                // An isolated hook is never allowed to replace a physical
                // user's key. Production also ignores injected input.
                bool injected=(key.Flags&0x10)!=0;
                if(diagnosticInput?injected&&key.Extra==TestTag:!injected)
                {
                    bool down=message.ToInt32() is 0x100 or 0x104;
                    if(Interlocked.Exchange(ref chord,0)!=0)policy.TakeChord();
                    var action=policy.Process((int)key.Key,down,ReadModifier);
                    if(action!=StartKeyAction.Pass&&current==Volatile.Read(ref mode)&&Volatile.Read(ref disposed)==0)
                    {
                        // The physical Win-down was delivered. Mask the shell
                        // menu and deliver its matching up, never other keys.
                        var events=new[]{Mask(false),Mask(true),Key((ushort)key.Key,true)};
                        if(SendInput((uint)events.Length,events,Marshal.SizeOf<Input>())!=(uint)events.Length)
                            return Native.CallNextHookEx(hook,code,message,pointer);
                        dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>
                        {
                            if(Volatile.Read(ref disposed)!=0||current!=Volatile.Read(ref mode))return;
                            if(action==StartKeyAction.MayBi)toggle();else windowsStart();
                        }));
                        return new(1);
                    }
                }
            }
        }
        catch { /* Never block keyboard input if the launcher is shutting down. */ }
        return Native.CallNextHookEx(hook,code,message,pointer);
    }
    internal static void InjectForDiagnostic(params (ushort Key,bool Up)[] keys)
    {
        var inputs=new Input[keys.Length];for(int i=0;i<keys.Length;i++){inputs[i]=Key(keys[i].Key,keys[i].Up);inputs[i].Data.Keyboard.Extra=TestTag;}
        if(SendInput((uint)inputs.Length,inputs,Marshal.SizeOf<Input>())!=(uint)inputs.Length)throw new InvalidOperationException("Diagnostic input could not be inserted.");
    }
    private static bool Pressed(int key)=>(GetAsyncKeyState(key)&0x8000)!=0;
    internal static bool LastWindowsRequestSucceeded {get;private set;}
    internal static string LastWindowsRoute {get;private set;}="";
    internal static async void OpenWindowsStart()
    {
        try
        {
            LastWindowsRequestSucceeded=await WindowsStartShell.Show();
            LastWindowsRoute="Immersive Start view";
        }
        catch{LastWindowsRequestSucceeded=false;}
        // Only fall back when the shell call itself failed: if Start opened but
        // was slow to report visibility, Ctrl+Esc would close it again.
        if(LastWindowsRequestSucceeded||WindowsStartShell.LastError>=0)return;
        // The shell interface is undocumented and can change between Windows
        // builds. Ctrl+Esc is the documented Start shortcut; tagged input is
        // ignored by this hook, so it reaches the shell unchanged.
        try
        {
            var events=new[]{Key(0x11,false),Key(0x1B,false),Key(0x1B,true),Key(0x11,true)};
            LastWindowsRequestSucceeded=SendInput((uint)events.Length,events,Marshal.SizeOf<Input>())==(uint)events.Length;
            LastWindowsRoute="Ctrl+Esc fallback";
        }
        catch{}
    }
    private static Input Key(ushort key,bool up)=>new(){Type=1,Data=new Union{Keyboard=new(){Scan=(ushort)MapVirtualKey(key,0),Flags=8u|(up?2u:0u)|(key is 0x5B or 0x5C?1u:0u),Extra=Tag}}};
    // Use an unassigned virtual key, without translating it into a hardware scan code or a system shortcut.
    private static Input Mask(bool up)=>new(){Type=1,Data=new Union{Keyboard=new(){Key=0xE8,Flags=up?2u:0u,Extra=Tag}}};
    public void Dispose()
    {
        if(Interlocked.Exchange(ref disposed,1)!=0)return;
        var loop=Volatile.Read(ref inputDispatcher);
        if(loop!=null&&!loop.HasShutdownStarted)loop.BeginInvokeShutdown(DispatcherPriority.Send);
    }
    [StructLayout(LayoutKind.Sequential)]private struct KeyData{public uint Key,Scan,Flags,Time;public UIntPtr Extra;}
    [StructLayout(LayoutKind.Sequential)]private struct KeyboardInput{public ushort Key,Scan;public uint Flags,Time;public UIntPtr Extra;}
    [StructLayout(LayoutKind.Sequential)]private struct MouseInput{public int X,Y;public uint Data,Flags,Time;public UIntPtr Extra;}
    [StructLayout(LayoutKind.Explicit)]private struct Union{[FieldOffset(0)]public KeyboardInput Keyboard;[FieldOffset(0)]public MouseInput Mouse;}
    [StructLayout(LayoutKind.Sequential)]private struct Input{public uint Type;public Union Data;}
    [StructLayout(LayoutKind.Sequential)]private struct LastInputInfo{public uint Size,Time;}
    [DllImport("user32.dll")]private static extern bool GetLastInputInfo(ref LastInputInfo info);
    [DllImport("user32.dll")]private static extern uint MapVirtualKey(uint code,uint type);
    [DllImport("user32.dll")]private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll",SetLastError=true)]private static extern uint SendInput(uint count,Input[] inputs,int size);
}
