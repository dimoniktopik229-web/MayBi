using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace MayBi;

// Puts a text on the clipboard for one paste and then gives the clipboard back as it was. When its content
// could not be brought back, nothing is taken at all. Waits for other programs: call it from a worker thread.
internal sealed class ClipboardLoan
{
    private const uint UnicodeText = 13, FileList = 15;
    private const long MaximumBytes = 256L * 1024 * 1024;
    // Both Windows and MayBi keep content with these marks out of their clipboard history.
    private static readonly (string Name, uint Value)[] PrivateMarks =
        [("ExcludeClipboardContentFromMonitorProcessing", 1), ("CanIncludeInClipboardHistory", 0), ("CanUploadToCloudClipboard", 0)];

    private readonly IntPtr owner;
    private readonly List<(uint Format, byte[] Bytes)> saved;

    // Clipboard numbers before the loan and after the return.
    internal uint Before { get; }
    internal uint After { get; private set; }

    private ClipboardLoan(IntPtr owner, List<(uint, byte[])> saved, uint before) { this.owner = owner; this.saved = saved; Before = before; }

    // owner: a window of this process. null: the clipboard is busy or its content cannot be kept.
    internal static ClipboardLoan? Take(IntPtr owner, string text)
    {
        if (!Open(owner)) return null;
        try
        {
            uint before = GetClipboardSequenceNumber();
            if (Save() is not { } saved) return null;
            var loan = new ClipboardLoan(owner, saved, before);
            if (!EmptyClipboard()) return null;
            bool placed = Put(UnicodeText, Encoding.Unicode.GetBytes(WindowsLines(text) + "\0"));
            if (placed) MarkPrivate(); else { EmptyClipboard(); loan.PutBack(); }
            return placed ? loan : null;
        }
        finally { CloseClipboard(); }
    }

    // false: something newer is on the clipboard and stays there, or the clipboard stayed busy.
    internal bool Return()
    {
        if (!Open(owner)) return false;
        try
        {
            // Whoever copies next becomes the owner. The number cannot tell: Windows also raises it when the clipboard closes.
            if (GetClipboardOwner() != owner || !EmptyClipboard()) return false;
            PutBack();
            if (saved.Count > 0) MarkPrivate();
        }
        finally { CloseClipboard(); }
        After = GetClipboardSequenceNumber();
        return true;
    }

    internal static string WindowsLines(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "\r\n");

    // Handles that are not plain memory, and OLE's own bookkeeping, which is valid only for the program that wrote it.
    internal static bool PlainMemory(uint format, string name) =>
        format is not (2 or 3 or 9 or 14) and not (>= 0x80 and <= 0x8E) and not (>= 0x200 and <= 0x3FF) && name is not ("DataObject" or "Ole Private Data");

    // Files that exist only inside another program (a mail attachment, a remote desktop) cannot be copied for later.
    internal static bool CanKeep(IReadOnlyCollection<uint> present, IReadOnlyCollection<string> names, int kept) =>
        present.Count == 0 || kept > 0 && (present.Contains(FileList) || !names.Contains("FileGroupDescriptorW") && !names.Contains("FileGroupDescriptor"));

    private static List<(uint, byte[])>? Save()
    {
        var present = new List<uint>();
        for (uint format = EnumClipboardFormats(0); format != 0; format = EnumClipboardFormats(format)) present.Add(format);
        var names = present.ToDictionary(format => format, Name);
        var saved = new List<(uint, byte[])>();
        long total = 0;
        foreach (uint format in present.Where(format => PlainMemory(format, names[format])))
        {
            IntPtr handle = GetClipboardData(format);
            if (handle == IntPtr.Zero) continue;
            long size = (long)GlobalSize(handle);
            if (size == 0) continue;
            if ((total += size) > MaximumBytes) return null;
            IntPtr source = GlobalLock(handle);
            if (source == IntPtr.Zero) continue;
            try { var bytes = new byte[size]; Marshal.Copy(source, bytes, 0, bytes.Length); saved.Add((format, bytes)); }
            finally { GlobalUnlock(handle); }
        }
        return CanKeep(present, names.Values, saved.Count) ? saved : null;
    }

    private void PutBack() { foreach (var (format, bytes) in saved) Put(format, bytes); }

    private static void MarkPrivate()
    {
        foreach (var (name, value) in PrivateMarks) Put(RegisterClipboardFormat(name), BitConverter.GetBytes(value));
    }

    private static bool Put(uint format, byte[] bytes)
    {
        IntPtr memory = GlobalAlloc(2, (nuint)bytes.Length);
        if (memory == IntPtr.Zero) return false;
        IntPtr target = GlobalLock(memory);
        if (target != IntPtr.Zero)
        {
            Marshal.Copy(bytes, 0, target, bytes.Length);
            GlobalUnlock(memory);
            // Windows owns the memory from here on.
            if (SetClipboardData(format, memory) != IntPtr.Zero) return true;
        }
        GlobalFree(memory);
        return false;
    }

    private static bool Open(IntPtr owner)
    {
        for (int attempt = 0; attempt < 20; attempt++)
        {
            if (OpenClipboard(owner)) return true;
            Thread.Sleep(30);
        }
        return false;
    }

    private static string Name(uint format)
    {
        if (format < 0xC000) return "";
        var name = new StringBuilder(256);
        return GetClipboardFormatName(format, name, name.Capacity) > 0 ? name.ToString() : "";
    }

    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool CloseClipboard();
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool EmptyClipboard();
    [DllImport("user32.dll")] private static extern uint EnumClipboardFormats(uint format);
    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] private static extern IntPtr GetClipboardOwner();
    [DllImport("user32.dll")] private static extern IntPtr GetClipboardData(uint format);
    [DllImport("user32.dll")] private static extern IntPtr SetClipboardData(uint format, IntPtr memory);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterClipboardFormat(string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClipboardFormatName(uint format, StringBuilder name, int length);
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalAlloc(uint flags, nuint size);
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalFree(IntPtr memory);
    [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr memory);
    [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GlobalUnlock(IntPtr memory);
    [DllImport("kernel32.dll")] private static extern nuint GlobalSize(IntPtr memory);
}
