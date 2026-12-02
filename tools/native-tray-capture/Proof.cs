using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using MayBi.NativeTrayCapture;

if (!args.Contains("--isolated-diagnostics")) throw new InvalidOperationException("Only --isolated-diagnostics with synthetic windows is permitted.");
if (args.Contains("--receiver")) { SyntheticReceiver.Run(); return; }
int dllArgument = Array.IndexOf(args, "--dll");
if (dllArgument < 0 || dllArgument + 1 >= args.Length) throw new ArgumentException("--dll <absolute x64 hook path> is required.");
await Proof.Run(Path.GetFullPath(args[dllArgument + 1]));

internal static class Proof
{
    private static int checks;
    private static uint ownerWire;
    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException("FAIL: " + label);
        checks++; Console.WriteLine("PASS " + label);
    }
    internal static async Task Run(string library)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        if (string.Equals(Path.GetFileNameWithoutExtension(Environment.ProcessPath), "dotnet", StringComparison.OrdinalIgnoreCase)) start.ArgumentList.Add(typeof(Proof).Assembly.Location);
        start.ArgumentList.Add("--isolated-diagnostics"); start.ArgumentList.Add("--receiver");
        using var receiver = Process.Start(start) ?? throw new InvalidOperationException("Cannot start synthetic receiver.");
        try
        {
            string ready = await receiver.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10)) ?? throw new InvalidOperationException("Receiver did not start: " + await receiver.StandardError.ReadToEndAsync());
            using var json = JsonDocument.Parse(ready);
            nint window = (nint)json.RootElement.GetProperty("Window").GetInt64();
            nint unrelated = (nint)json.RootElement.GetProperty("Unrelated").GetInt64();
            ownerWire = unchecked((uint)window.ToInt64());
            var records = new ConcurrentQueue<NativeTrayRecord>();
            int losses = 0;
            using var received = new AutoResetEvent(false);
            using var entered = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim(true);
            bool block = false;
            var capture = NativeTrayCaptureClient.Attach(window, library, (batch, gap) =>
            {
                foreach (var item in batch) records.Enqueue(item);
                if (gap) Interlocked.Increment(ref losses);
                received.Set();
                if (Volatile.Read(ref block)) { entered.Set(); release.Wait(TimeSpan.FromSeconds(15)); }
            });
            try
            {
                Check(capture.TargetPid == receiver.Id && capture.TargetTid != 0, "exact synthetic process/thread target");
                Check(Marshal.SizeOf<NativeTrayCaptureClient.Header>() == 128 && Marshal.SizeOf<NativeTrayCaptureClient.Record>() == 96, "managed/native ABI sizes");
                string channel = capture.ChannelName;
                bool collision = false;
                try { using var duplicate = NativeTrayCaptureClient.Attach(window, library, (_, _) => { }); }
                catch (Win32Exception error) when (error.NativeErrorCode == 183) { collision = true; }
                Check(collision, "existing mapping collision fails closed");
                // No real tray classes, app callbacks, shell broadcasts or taskbar state.
                foreach (uint operation in new uint[] { 0, 1, 4, 2 })
                {
                    foreach (long result in new long[] { 1, 0 })
                    {
                        int before = records.Count;
                        Check(Send(window, Packet(operation), result) == result, $"WndProc result unchanged operation={operation} result={result}");
                        await Until(() => records.Count > before, received);
                        var record = records.Last();
                        Check(record.Result == result && record.Operation == operation && record.Owner == unchecked((int)ownerWire) && record.Uid == 37 && record.Callback == 0x8123,
                            $"native actual accepted/rejected capture operation={operation} result={result}");
                        Check(record.OwnerValid && record.OwnerPid == receiver.Id && record.OwnerTid == capture.TargetTid && record.OwnerCreated == receiver.StartTime.ToFileTimeUtc(),
                            $"capture-time owner process/thread/lifetime operation={operation} result={result}");
                        if (operation == 4) Check(record.Version == 4, $"SETVERSION 4 result={result}");
                    }
                }
                Check(receiver.Modules.Cast<ProcessModule>().Any(module => module.ModuleName == "MayBi.TrayCapture.Native.dll"), "actual native DLL loaded in synthetic receiver");
                var guid = Guid.NewGuid();
                var guidPacket = Packet(1); BitConverter.GetBytes(0x21u).CopyTo(guidPacket, 20); guid.ToByteArray().CopyTo(guidPacket, 944);
                int guidBefore = records.Count; Send(window, guidPacket, 0x1234);
                await Until(() => records.Count > guidBefore, received);
                Check(records.Last().IconGuid == guid && records.Last().Flags == 0x21 && records.Last().Result == 0x1234, "bounded GUID and exact non-Boolean LRESULT");
                var signedOwner = Packet(0); BitConverter.GetBytes(0xff123456u).CopyTo(signedOwner, 12);
                int signedBefore = records.Count; Send(window, signedOwner, 1);
                await Until(() => records.Count > signedBefore, received);
                Check(records.Last().Owner == unchecked((int)0xff123456), "32-bit wire HWND sign extension matches managed parser");
                Check(!records.Last().OwnerValid && records.Last().OwnerPid == 0 && records.Last().OwnerTid == 0 && records.Last().OwnerCreated == 0, "unavailable owner produces invalid lifetime stamp for cache invalidation");

                async Task Ignored(string label, nint target, byte[] packet, nuint kind = 1, uint? declaredSize = null)
                {
                    int before = records.Count;
                    Check(Send(target, packet, 0x7654, kind, declaredSize) == 0x7654, label + " original result");
                    // A following valid marker synchronizes with the same receiver thread;
                    // all earlier hook callbacks have returned before its record arrives.
                    Send(window, Packet(1, 0xabc), 1);
                    await Until(() => records.Any(item => item.Uid == 0xabc && item.Sequence > before), received);
                    await Task.Delay(30);
                    Check(records.Count == before + 1, label + " ignored");
                }
                await Ignored("unrelated HWND on same target thread", unrelated, Packet(0));
                await Ignored("unrelated COPYDATA kind", window, Packet(0), 2);
                var badMagic = Packet(0); badMagic[0] = 0;
                await Ignored("wrong wire magic", window, badMagic);
                await Ignored("packet shorter than numeric prefix", window, new byte[31]);
                await Ignored("packet larger than 1 MiB", window, new byte[1024 * 1024 + 1]);
                var invalidOperation = Packet(5);
                await Ignored("unsupported operation", window, invalidOperation);
                var invalidSize = Packet(0); BitConverter.GetBytes(23u).CopyTo(invalidSize, 8);
                await Ignored("undersized NOTIFYICONDATA", window, invalidSize);
                var zeroOwner = Packet(0); Array.Clear(zeroOwner, 12, 4);
                await Ignored("zero owner HWND", window, zeroOwner);
                var shortVersion = Packet(4)[..811];
                await Ignored("truncated SETVERSION field", window, shortVersion);
                var shortGuid = guidPacket[..959];
                await Ignored("truncated GUID field", window, shortGuid);
                var minimum = Packet(0)[..32]; int minimumBefore = records.Count;
                Send(window, minimum, 1); await Until(() => records.Count > minimumBefore, received);
                Check(records.Last().Uid == 37, "minimum 32-byte numeric packet accepted");
                var maximum = new byte[1024 * 1024]; Packet(0).CopyTo(maximum, 0);
                int maximumBefore = records.Count;
                Check(Send(window, maximum, -77) == -77, "maximum-sized packet original negative LRESULT unchanged");
                await Until(() => records.Count > maximumBefore, received);
                Check(records.Last().Result == -77, "1 MiB boundary accepted with exact negative LRESULT");

                using (var mapping = System.IO.MemoryMappedFiles.MemoryMappedFile.OpenExisting(channel))
                using (var header = mapping.CreateViewAccessor(0, 128))
                {
                    foreach ((long offset, long invalid, int size, string label) in new[] {
                        (4L, 999L, 4, "protocol version"), (28L, 0L, 4, "target PID"), (32L, 0L, 4, "target thread"),
                        (40L, 0L, 8, "expected HWND"), (48L, 0L, 8, "parent creation time"), (56L, 0L, 8, "target creation time"), (72L, 0L, 4, "inactive channel") })
                    {
                        long old = size == 8 ? header.ReadInt64(offset) : header.ReadUInt32(offset);
                        int before = records.Count;
                        if (size == 8) header.Write(offset, invalid); else header.Write(offset, (uint)invalid);
                        Send(window, Packet(0), 1);
                        if (size == 8) header.Write(offset, old); else header.Write(offset, (uint)old);
                        Send(window, Packet(1, 0xabc), 1);
                        await Until(() => records.Count > before, received);
                        Check(records.Count == before + 1, "header " + label + " mismatch fails closed");
                    }
                }
                Check(Volatile.Read(ref losses) == 0, "no sequence gaps under normal traffic");
                // Block the consumer after one delivered record, then deterministically
                // overwrite more than a ring while the target receiver stays responsive.
                release.Reset(); Volatile.Write(ref block, true);
                Send(window, Packet(1), 1);
                Check(entered.Wait(TimeSpan.FromSeconds(5)), "event-driven consumer reached overflow barrier");
                for (int i = 0; i < 513; i++) Send(window, Packet(1), 1);
                Volatile.Write(ref block, false); release.Set();
                await Until(() => Volatile.Read(ref losses) != 0, received);
                Check(Volatile.Read(ref losses) == 1, "ring overflow reports cache-invalidating loss");
                int afterLoss = records.Count; Send(window, Packet(0), 1);
                await Until(() => records.Count > afterLoss, received);
                Check(records.Last().Operation == 0, "fresh records resume after loss");
                capture.Dispose();
                int stoppedCount = records.Count;
                Check(Send(window, Packet(0), 1) == 1, "receiver continues after unhook");
                await Task.Delay(100);
                Check(records.Count == stoppedCount, "no records after unhook/dispose");
                bool removed = false;
                try { using var mapping = System.IO.MemoryMappedFiles.MemoryMappedFile.OpenExisting(channel); }
                catch (FileNotFoundException) { removed = true; }
                Check(removed, "mapping handles fully released");
                bool eventRemoved = false;
                try { using var existing = EventWaitHandle.OpenExisting(channel + ".Wake"); }
                catch (WaitHandleCannotBeOpenedException) { eventRemoved = true; }
                Check(eventRemoved, "wake event handles fully released");
                using (var again = NativeTrayCaptureClient.Attach(window, library, (batch, gap) => { foreach (var record in batch) records.Enqueue(record); received.Set(); }))
                {
                    int before = records.Count; Send(window, Packet(0), 1);
                    await Until(() => records.Count > before, received);
                    Check(records.Last().Sequence == 1, "immediate reattach creates clean channel");
                }
                using (var death = NativeTrayCaptureClient.Attach(window, library, (_, gap) => { if (gap) Interlocked.Increment(ref losses); received.Set(); }))
                {
                    receiver.Kill(); await receiver.WaitForExitAsync();
                    await Until(() => Volatile.Read(ref losses) == 2, received);
                    Check(Volatile.Read(ref losses) == 2, "target process exit wakes consumer and invalidates cache without polling");
                }
            }
            finally { Volatile.Write(ref block, false); release.Set(); capture.Dispose(); }
            Console.WriteLine(JsonSerializer.Serialize(new { Passed = checks, Architecture = RuntimeInformation.ProcessArchitecture.ToString(), SyntheticPid = receiver.Id,
                Dll = library, Sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(library))), RealShellTouched = false }));
        }
        finally
        {
            if (!receiver.HasExited) { receiver.Kill(); await receiver.WaitForExitAsync(); }
        }
    }
    private static async Task Until(Func<bool> condition, WaitHandle signal)
    {
        long deadline = Environment.TickCount64 + 5000;
        while (!condition())
        {
            if (Environment.TickCount64 >= deadline) throw new TimeoutException("Native event/record did not arrive.");
            await Task.Run(() => signal.WaitOne(100));
        }
    }
    private static byte[] Packet(uint operation, uint uid = 37)
    {
        var bytes = new byte[960];
        foreach (var (offset, value) in new[] { (0, 0x34753423u), (4, operation), (8, 952u), (12, ownerWire), (16, uid), (20, 1u), (24, 0x8123u), (808, 4u) })
            BitConverter.GetBytes(value).CopyTo(bytes, offset);
        return bytes;
    }
    private static nint Send(nint window, byte[] packet, long result, nuint kind = 1, uint? declaredSize = null)
    {
        var pinned = GCHandle.Alloc(packet, GCHandleType.Pinned);
        try
        {
            var copy = new CopyData { Kind = kind, Size = declaredSize ?? (uint)packet.Length, Data = pinned.AddrOfPinnedObject() };
            if (SendMessageTimeoutW(window, 0x4a, (nint)result, ref copy, 2, 5000, out nint actual) == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
            return actual;
        }
        finally { pinned.Free(); }
    }
    [StructLayout(LayoutKind.Sequential)] private struct CopyData { internal nuint Kind; internal uint Size; internal nint Data; }
    [DllImport("user32", SetLastError = true)] private static extern nint SendMessageTimeoutW(nint window, uint message, nint wParam, ref CopyData copy, uint flags, uint timeout, out nint result);
}

internal static class SyntheticReceiver
{
    private delegate nint WindowProc(nint hwnd, uint message, nint wParam, nint lParam);
    private static readonly WindowProc Callback = WndProc;
    internal static void Run()
    {
        const string name = "MayBi.TraySyntheticReceiver";
        var type = new WindowClass { Size = (uint)Marshal.SizeOf<WindowClass>(), WndProc = Marshal.GetFunctionPointerForDelegate(Callback), Instance = GetModuleHandleW(null), ClassName = name };
        if (RegisterClassExW(ref type) == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
        nint first = CreateWindowExW(0, name, "Synthetic tray numeric receiver", 0, 0, 0, 1, 1, 0, 0, type.Instance, 0);
        nint second = CreateWindowExW(0, name, "Unrelated synthetic receiver", 0, 0, 0, 1, 1, 0, 0, type.Instance, 0);
        if (first == 0 || second == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
        Console.WriteLine(JsonSerializer.Serialize(new { Window = first.ToInt64(), Unrelated = second.ToInt64() })); Console.Out.Flush();
        while (GetMessageW(out Message message, 0, 0, 0) > 0) DispatchMessageW(ref message);
    }
    private static nint WndProc(nint hwnd, uint message, nint wParam, nint lParam) => message == 0x4a ? wParam : DefWindowProcW(hwnd, message, wParam, lParam);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct WindowClass
    { internal uint Size, Style; internal nint WndProc; internal int ClassExtra, WindowExtra; internal nint Instance, Icon, Cursor, Background; internal string? MenuName, ClassName; internal nint SmallIcon; }
    [StructLayout(LayoutKind.Sequential)] private struct Message
    { internal nint Hwnd; internal uint Id; internal nuint WParam; internal nint LParam; internal uint Time; internal int X, Y; internal uint Private; }
    [DllImport("kernel32", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandleW(string? name);
    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)] private static extern ushort RegisterClassExW(ref WindowClass type);
    [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)] private static extern nint CreateWindowExW(uint extendedStyle, string className, string title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);
    [DllImport("user32")] private static extern int GetMessageW(out Message message, nint hwnd, uint min, uint max);
    [DllImport("user32")] private static extern nint DispatchMessageW(ref Message message);
    [DllImport("user32")] private static extern nint DefWindowProcW(nint hwnd, uint message, nint wParam, nint lParam);
}
