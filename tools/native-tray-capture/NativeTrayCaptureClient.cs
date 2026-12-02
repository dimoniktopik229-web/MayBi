// Standalone transport; deliberately independent of MayBi's UI and tray cache.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace MayBi.NativeTrayCapture;

internal readonly record struct NativeTrayRecord(long Sequence, long Result, long Owner, uint Operation,
    uint Uid, uint Flags, uint Callback, uint? Version, Guid IconGuid,
    uint OwnerPid, uint OwnerTid, long OwnerCreated, bool OwnerValid);

internal sealed unsafe class NativeTrayCaptureClient : IDisposable
{
    internal const int HeaderSize = 128, RecordSize = 96, Capacity = 256, MappingSize = HeaderSize + RecordSize * Capacity;
    private readonly object gate = new();
    private nint mapping, view, module, hook;
    private EventWaitHandle? wake;
    private RegisteredWaitHandle? wait;
    private RegisteredWaitHandle? targetWait;
    private WaitHandle? targetSignal;
    private SafeProcessHandle? target;
    private long next = 1;
    private bool disposed;
    private bool targetLost;
    private readonly Action<IReadOnlyList<NativeTrayRecord>, bool> receive;
    internal string ChannelName { get; private set; } = "";
    internal uint TargetPid { get; private set; }
    internal uint TargetTid { get; private set; }

    [StructLayout(LayoutKind.Explicit, Size = HeaderSize)]
    internal struct Header
    {
        [FieldOffset(0)] internal uint Magic;
        [FieldOffset(4)] internal uint Version;
        [FieldOffset(8)] internal uint HeaderBytes;
        [FieldOffset(12)] internal uint RecordBytes;
        [FieldOffset(16)] internal uint RecordCount;
        [FieldOffset(24)] internal uint ParentPid;
        [FieldOffset(28)] internal uint TargetPid;
        [FieldOffset(32)] internal uint TargetTid;
        [FieldOffset(40)] internal ulong TargetHwnd;
        [FieldOffset(48)] internal ulong ParentCreated;
        [FieldOffset(56)] internal ulong TargetCreated;
        [FieldOffset(64)] internal long WriteSequence;
        [FieldOffset(72)] internal int Active;
    }
    [StructLayout(LayoutKind.Explicit, Size = RecordSize)]
    internal struct Record
    {
        [FieldOffset(0)] internal long Sequence;
        [FieldOffset(8)] internal long Result;
        [FieldOffset(16)] internal long Owner;
        [FieldOffset(24)] internal uint Operation;
        [FieldOffset(28)] internal uint Uid;
        [FieldOffset(32)] internal uint Flags;
        [FieldOffset(36)] internal uint Callback;
        [FieldOffset(40)] internal uint Version;
        [FieldOffset(44)] internal uint HasVersion;
        [FieldOffset(48)] internal Guid IconGuid;
        [FieldOffset(64)] internal uint OwnerPid;
        [FieldOffset(68)] internal uint OwnerTid;
        [FieldOffset(72)] internal long OwnerCreated;
        [FieldOffset(80)] internal uint OwnerValid;
    }

    internal static NativeTrayCaptureClient Attach(nint window, string libraryPath,
        Action<IReadOnlyList<NativeTrayRecord>, bool> receive) => new(window, libraryPath, receive);

    private NativeTrayCaptureClient(nint window, string libraryPath, Action<IReadOnlyList<NativeTrayRecord>, bool> receive)
    {
        this.receive = receive ?? throw new ArgumentNullException(nameof(receive));
        if (!Environment.Is64BitProcess) throw new PlatformNotSupportedException("The capture DLL is x64 only.");
        if (!Path.IsPathFullyQualified(libraryPath) || !File.Exists(libraryPath)) throw new ArgumentException("An existing absolute DLL path is required.");
        try
        {
            TargetTid = Native.GetWindowThreadProcessId(window, out uint pid);
            TargetPid = pid;
            if (TargetTid == 0 || pid == 0) throw new Win32Exception("The exact target window must exist.");
            target = Native.OpenProcess(0x100000 | 0x1000, false, pid);
            if (target.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
            RequireUnelevated(Native.GetCurrentProcess());
            RequireUnelevated(target.DangerousGetHandle());
            if (!Native.IsWow64Process2(target, out ushort processMachine, out ushort nativeMachine) ||
                nativeMachine != 0x8664 || processMachine != 0) throw new PlatformNotSupportedException("The target must be native Windows x64.");
            ulong created = Created(target.DangerousGetHandle());
            if (Native.WaitForSingleObject(target.DangerousGetHandle(), 0) != 258) throw new InvalidOperationException("Target has exited.");
            ChannelName = $"Local\\MayBi.TrayCapture.{pid}.{TargetTid}";
            string sid = WindowsIdentity.GetCurrent().User?.Value ?? throw new InvalidOperationException("No user SID.");
            if (!Native.ConvertStringSecurityDescriptorToSecurityDescriptorW($"D:P(A;;GA;;;SY)(A;;GA;;;{sid})", 1, out nint descriptor, out _))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                var security = new SecurityAttributes { Length = Marshal.SizeOf<SecurityAttributes>(), Descriptor = descriptor };
                mapping = Native.CreateFileMappingW(new nint(-1), ref security, 4, 0, MappingSize, ChannelName);
                int error = Marshal.GetLastWin32Error();
                if (mapping == 0 || error == 183) throw new Win32Exception(error, "Capture mapping must be newly created; collisions fail closed.");
                nint eventHandle = Native.CreateEventW(ref security, false, false, ChannelName + ".Wake");
                error = Marshal.GetLastWin32Error();
                if (eventHandle == 0) throw new Win32Exception(error);
                var safeEvent = new SafeWaitHandle(eventHandle, true);
                if (error == 183) { safeEvent.Dispose(); throw new Win32Exception(error, "Capture wake event collision."); }
                wake = new EventWaitHandle(false, EventResetMode.AutoReset);
                wake.SafeWaitHandle = safeEvent;
            }
            finally { Native.LocalFree(descriptor); }
            view = Native.MapViewOfFile(mapping, 6, 0, 0, (nuint)MappingSize);
            if (view == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
            new Span<byte>((void*)view, MappingSize).Clear();
            *(Header*)view = new Header { Magic = 0x4D425443, Version = 2, HeaderBytes = HeaderSize, RecordBytes = RecordSize,
                RecordCount = Capacity, ParentPid = (uint)Environment.ProcessId, TargetPid = pid, TargetTid = TargetTid,
                TargetHwnd = (ulong)(nuint)window, ParentCreated = Created(Native.GetCurrentProcess()), TargetCreated = created, Active = 1 };
            // Resolve only this explicit library, with dependencies restricted to its
            // directory and System32. The DLL has a static CRT and no plugin loading.
            module = Native.LoadLibraryExW(libraryPath, 0, 0x100 | 0x800);
            if (module == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
            nint entry = Native.GetProcAddress(module, "MayBiTrayReturnHook");
            if (entry == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
            wait = ThreadPool.RegisterWaitForSingleObject(wake, (_, timedOut) => { if (!timedOut) Drain(); }, null, Timeout.Infinite, false);
            hook = Native.SetWindowsHookExW(12, entry, module, TargetTid);
            if (hook == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
            if (!Native.DuplicateHandle(Native.GetCurrentProcess(), target.DangerousGetHandle(), Native.GetCurrentProcess(), out nint processSignal, 0x100000, false, 0))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            targetSignal = new KernelWaitHandle(processSignal);
            targetWait = ThreadPool.RegisterWaitForSingleObject(targetSignal, (_, _) => TargetExited(), null, Timeout.Infinite, true);
        }
        catch { Dispose(); throw; }
    }

    private static ulong Created(nint process)
    {
        if (!Native.GetProcessTimes(process, out long created, out _, out _, out _) || created == 0)
            throw new Win32Exception(Marshal.GetLastWin32Error());
        return unchecked((ulong)created);
    }
    private static void RequireUnelevated(nint process)
    {
        if (!Native.OpenProcessToken(process, 8, out nint token)) throw new Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            if (!Native.GetTokenInformation(token, 20, out int elevated, 4, out _)) throw new Win32Exception(Marshal.GetLastWin32Error());
            if (elevated != 0) throw new InvalidOperationException("Native tray capture is restricted to ordinary unelevated desktop processes.");
        }
        finally { Native.CloseHandle(token); }
    }

    // A dispatch-time read closes the interval between the target publishing a
    // registration change and the ThreadPool servicing the wake notification.
    // It uses the same serialized reader and never sends to the target window.
    internal void Poll() => Drain();

    private void Drain()
    {
        lock (gate)
        {
            if (disposed || targetLost || view == 0) return;
            Header* header = (Header*)view;
            long published = Interlocked.Read(ref header->WriteSequence);
            if (published < 0 || published == long.MaxValue)
            {
                Interlocked.Exchange(ref header->Active, 0);
                receive(Array.Empty<NativeTrayRecord>(), true);
                return;
            }
            var batch = new List<NativeTrayRecord>();
            bool gap = published < next - 1 || published - next >= Capacity;
            while (!gap && next <= published)
            {
                Record* slot = (Record*)((byte*)view + HeaderSize + ((next - 1) % Capacity) * RecordSize);
                long before = Interlocked.Read(ref slot->Sequence);
                Record copy = *slot;
                Thread.MemoryBarrier();
                long after = Interlocked.Read(ref slot->Sequence);
                if (before != next || after != next) { gap = true; break; }
                batch.Add(new(copy.Sequence, copy.Result, copy.Owner, copy.Operation, copy.Uid, copy.Flags, copy.Callback,
                    copy.HasVersion == 1 ? copy.Version : null, copy.IconGuid,
                    copy.OwnerPid, copy.OwnerTid, copy.OwnerCreated, copy.OwnerValid == 1));
                next++;
            }
            if (gap)
            {
                // All identities become uncertain after loss. The consumer must
                // clear its cache and wait for fresh registrations; no partial batch.
                batch.Clear(); next = Interlocked.Read(ref header->WriteSequence) + 1;
            }
            if (gap || batch.Count != 0) receive(batch, gap);
        }
    }

    private void TargetExited()
    {
        lock (gate)
        {
            if (disposed || view == 0) return;
            targetLost = true;
            Interlocked.Exchange(ref ((Header*)view)->Active, 0);
            receive(Array.Empty<NativeTrayRecord>(), true);
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            if (view != 0) Interlocked.Exchange(ref ((Header*)view)->Active, 0);
            if (hook != 0) { Native.UnhookWindowsHookEx(hook); hook = 0; }
            wait?.Unregister(null); wait = null;
            targetWait?.Unregister(null); targetWait = null;
            targetSignal?.Dispose(); targetSignal = null;
            if (view != 0) { Native.UnmapViewOfFile(view); view = 0; }
            if (mapping != 0) { Native.CloseHandle(mapping); mapping = 0; }
            wake?.Dispose(); wake = null;
            // Windows can finish an already-running hook callback after unhook;
            // the remote process retains its own module reference until then.
            if (module != 0) { Native.FreeLibrary(module); module = 0; }
            target?.Dispose(); target = null;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SecurityAttributes { internal int Length; internal nint Descriptor; [MarshalAs(UnmanagedType.Bool)] internal bool Inherit; }
    private sealed class KernelWaitHandle : WaitHandle
    {
        internal KernelWaitHandle(nint handle) { SafeWaitHandle = new SafeWaitHandle(handle, true); }
    }
    private static class Native
    {
        [DllImport("kernel32", SetLastError = true)] internal static extern SafeProcessHandle OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32")] internal static extern nint GetCurrentProcess();
        [DllImport("kernel32", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool GetProcessTimes(nint process, out long created, out long exited, out long kernel, out long user);
        [DllImport("kernel32", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool IsWow64Process2(SafeProcessHandle process, out ushort processMachine, out ushort nativeMachine);
        [DllImport("advapi32", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool OpenProcessToken(nint process, uint access, out nint token);
        [DllImport("advapi32", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool GetTokenInformation(nint token, int kind, out int value, int size, out int returned);
        [DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool ConvertStringSecurityDescriptorToSecurityDescriptorW(string text, uint revision, out nint descriptor, out uint size);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] internal static extern nint CreateFileMappingW(nint file, ref SecurityAttributes security, uint protection, uint high, uint low, string name);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] internal static extern nint CreateEventW(ref SecurityAttributes security, bool manualReset, bool initialState, string name);
        [DllImport("kernel32", SetLastError = true)] internal static extern nint MapViewOfFile(nint mapping, uint access, uint high, uint low, nuint bytes);
        [DllImport("kernel32")] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool UnmapViewOfFile(nint view);
        [DllImport("kernel32")] internal static extern nint LocalFree(nint memory);
        [DllImport("kernel32")] internal static extern uint WaitForSingleObject(nint handle, uint milliseconds);
        [DllImport("kernel32", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool DuplicateHandle(nint sourceProcess, nint source, nint targetProcess, out nint duplicate, uint access, bool inherit, uint options);
        [DllImport("kernel32")] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool CloseHandle(nint handle);
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] internal static extern nint LoadLibraryExW(string path, nint file, uint flags);
        [DllImport("kernel32", CharSet = CharSet.Ansi, SetLastError = true)] internal static extern nint GetProcAddress(nint module, string name);
        [DllImport("kernel32")] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool FreeLibrary(nint module);
        [DllImport("user32", SetLastError = true)] internal static extern uint GetWindowThreadProcessId(nint window, out uint pid);
        [DllImport("user32", SetLastError = true)] internal static extern nint SetWindowsHookExW(int type, nint callback, nint module, uint thread);
        [DllImport("user32", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool UnhookWindowsHookEx(nint hook);
    }
}
