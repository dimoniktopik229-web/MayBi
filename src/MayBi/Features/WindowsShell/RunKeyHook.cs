using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

namespace MayBi;

// Which key presses belong to Win + R. Nothing typed is kept; any other combination goes on untouched.
internal sealed class RunKeyPolicy
{
    private bool left, right, owned;
    internal enum Result { Pass, Swallow, Open }
    internal bool Tracking => left || right || owned;
    internal Result Process(int key, bool down, Func<int, bool> pressed, bool ready)
    {
        if (key is 0x5B or 0x5C) { if (key == 0x5B) left = down; else right = down; return Result.Pass; }
        if (key != 0x52) return Result.Pass;
        if (!down) { bool mine = owned; owned = false; return mine ? Result.Swallow : Result.Pass; }
        if (owned) return Result.Swallow;
        // The release of Win is not seen on the lock screen (Win + L), so a remembered Win is checked against the keyboard.
        if ((left || right) && !pressed(0x5B) && !pressed(0x5C)) left = right = false;
        if (!left && !right || !ready || pressed(0x10) || pressed(0x11) || pressed(0x12)) return Result.Pass;
        owned = true;
        return Result.Open;
    }
}

// Opens MayBi's Run window in place of the Windows one. Lives only while that window is chosen in the settings.
internal sealed class RunKeyHook : IDisposable
{
    private readonly Dispatcher dispatcher;
    private readonly Func<bool> ready;
    private readonly Action open;
    private readonly Native.HookProc callback;
    private readonly RunKeyPolicy policy = new();
    private Dispatcher? loop;
    private IntPtr hook;
    private int disposed;
    private bool heard;
    private uint lastInput;
    private static readonly UIntPtr Tag = new(0x4D425255);

    // ready answers on the hook's own thread and must not wait for anything.
    internal RunKeyHook(Dispatcher dispatcher, Func<bool> ready, Action open)
    {
        this.dispatcher = dispatcher; this.ready = ready; this.open = open; callback = Handle;
        var worker = new Thread(InputLoop) { IsBackground = true, Name = "MayBi Run key" };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
    }

    private void InputLoop()
    {
        var mine = Dispatcher.CurrentDispatcher;
        Volatile.Write(ref loop, mine);
        try
        {
            if (Volatile.Read(ref disposed) != 0) return;
            Install();
            // Windows silently removes a hook that once answered too slowly: renew one that stayed silent while the PC was in use.
            var keeper = new DispatcherTimer(TimeSpan.FromSeconds(5), DispatcherPriority.Background, (_, _) =>
            {
                if (Volatile.Read(ref disposed) != 0) return;
                var info = new LastInputInfo { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
                uint input = GetLastInputInfo(ref info) ? info.Time : 0;
                if (input != lastInput && !heard && !policy.Tracking) Remove();
                lastInput = input; heard = false;
                Install();
            }, mine);
            keeper.Start();
            Dispatcher.Run();
        }
        catch { /* Without the hook Windows opens its own dialog. */ }
        finally { Remove(); Volatile.Write(ref loop, null); GC.KeepAlive(callback); }
    }

    private void Install() { if (hook == IntPtr.Zero) hook = Native.SetWindowsHookEx(13, callback, Native.GetModuleHandle(null), 0); }
    private void Remove() { var installed = hook; hook = IntPtr.Zero; if (installed != IntPtr.Zero) Native.UnhookWindowsHookEx(installed); }

    private IntPtr Handle(int code, IntPtr message, IntPtr pointer)
    {
        heard = true;
        try
        {
            if (code >= 0 && Volatile.Read(ref disposed) == 0)
            {
                int key = Marshal.ReadInt32(pointer);
                if (key is 0x52 or 0x5B or 0x5C && (Marshal.ReadInt32(pointer, 8) & 0x10) == 0)
                {
                    var result = policy.Process(key, message.ToInt32() is 0x100 or 0x104, held => (GetAsyncKeyState(held) & 0x8000) != 0, ready());
                    if (result == RunKeyPolicy.Result.Open)
                    {
                        // Without R Windows would see a lone Win and open Start when it is released. MayBi's own Start is told directly.
                        StartKeyHook.NoteChord();
                        Mask();
                        dispatcher.BeginInvoke(DispatcherPriority.Input, open);
                    }
                    if (result != RunKeyPolicy.Result.Pass) return new(1);
                }
            }
        }
        catch { /* Never block the keyboard. */ }
        return Native.CallNextHookEx(hook, code, message, pointer);
    }

    // An unassigned key: programs ignore it, and Windows then lets MayBi take the foreground.
    private static void Mask()
    {
        var events = new[] { Press(0), Press(2) };
        SendInput(2, events, Marshal.SizeOf<Input>());
        static Input Press(uint flags) => new() { Type = 1, Data = new Union { Keyboard = new() { Key = 0xE8, Flags = flags, Extra = Tag } } };
    }
    internal static void BringForward(IntPtr window) { Mask(); SetForegroundWindow(window); }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        var running = Volatile.Read(ref loop);
        try { if (running is { HasShutdownStarted: false }) running.BeginInvokeShutdown(DispatcherPriority.Send); }
        catch (InvalidOperationException) { }
    }

    [StructLayout(LayoutKind.Sequential)] private struct KeyboardInput { public ushort Key, Scan; public uint Flags, Time; public UIntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] private struct MouseInput { public int X, Y; public uint Data, Flags, Time; public UIntPtr Extra; }
    [StructLayout(LayoutKind.Explicit)] private struct Union { [FieldOffset(0)] public KeyboardInput Keyboard; [FieldOffset(0)] public MouseInput Mouse; }
    [StructLayout(LayoutKind.Sequential)] private struct Input { public uint Type; public Union Data; }
    [StructLayout(LayoutKind.Sequential)] private struct LastInputInfo { public uint Size, Time; }
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInputInfo info);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, Input[] inputs, int size);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
}
