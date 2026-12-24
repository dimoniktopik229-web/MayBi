using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace MayBi;

internal enum SelectedTextReplaceStatus
{
    Done,
    // The place is read-only.
    NotEditable,
    // Another window is in front, or something else is selected by now. Nothing was changed.
    SelectionChanged,
    // The clipboard is busy or holds something that could not be given back. Nothing was changed.
    ClipboardBusy,
    // The program did not take the text.
    Failed
}

// Puts a text in place of the selection with an ordinary paste, so the program keeps its own undo step.
internal static class SelectedTextReplacement
{
    private const ushort Control = 0x11, V = 0x56;

    // Waits for the other program: call it from a worker thread. owner is a window of this process.
    internal static SelectedTextReplaceStatus Replace(SelectedText selection, string text, IntPtr owner, Action<uint, uint>? clipboardReturned = null)
    {
        if (!selection.CanReplace) return SelectedTextReplaceStatus.NotEditable;
        text = KeepEdges(selection.Text, text);
        if (text == selection.Text) return SelectedTextReplaceStatus.Done;
        if (!InFront(selection.Window) || SelectedTextReader.Unchanged(selection, place: false) != true) return SelectedTextReplaceStatus.SelectionChanged;
        // A held Shift or Alt would turn the paste into another shortcut.
        if (!Wait(1000, () => !new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C }.Any(Pressed))) return SelectedTextReplaceStatus.Failed;
        if (ClipboardLoan.Take(owner, text) is not { } loan) return SelectedTextReplaceStatus.ClipboardBusy;
        try
        {
            if (GetForegroundWindow() != selection.Window) return SelectedTextReplaceStatus.SelectionChanged;
            var keys = new[] { Key(Control, false), Key(V, false), Key(V, true), Key(Control, true) };
            if (SendInput((uint)keys.Length, keys, Marshal.SizeOf<Input>()) != keys.Length)
            {
                // Never leave a key held down.
                SendInput(2, [Key(V, true), Key(Control, true)], Marshal.SizeOf<Input>());
                return SelectedTextReplaceStatus.Failed;
            }
            // A slow program must still find the new text on the clipboard: wait until the old one is no longer selected.
            bool taken = Wait(3000, () => SelectedTextReader.Unchanged(selection, place: false) == false);
            if (taken) Thread.Sleep(200);
            return taken ? SelectedTextReplaceStatus.Done : SelectedTextReplaceStatus.Failed;
        }
        finally { if (loan.Return()) clipboardReturned?.Invoke(loan.Before, loan.Sequence); }
    }

    // Double-clicking a word in Word also selects the space after it; a translation comes without it.
    internal static string KeepEdges(string original, string text)
    {
        string body = original.Trim();
        if (body.Length == 0 || string.IsNullOrWhiteSpace(text)) return original;
        int start = original.IndexOf(body, StringComparison.Ordinal);
        return original[..start] + text.Trim() + original[(start + body.Length)..];
    }

    private static bool InFront(IntPtr window)
    {
        IntPtr front = GetForegroundWindow();
        if (front == window) return true;
        // Only MayBi itself may step back; a window the person switched to stays in front.
        GetWindowThreadProcessId(front, out uint process);
        return process == Environment.ProcessId && SetForegroundWindow(window) && Wait(500, () => GetForegroundWindow() == window);
    }

    private static bool Wait(int milliseconds, Func<bool> ready)
    {
        var time = Stopwatch.StartNew();
        while (!ready())
        {
            if (time.ElapsedMilliseconds > milliseconds) return false;
            Thread.Sleep(50);
        }
        return true;
    }

    private static bool Pressed(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;
    private static Input Key(ushort key, bool up) => new() { Type = 1, Data = new Union { Keyboard = new() { Key = key, Scan = (ushort)MapVirtualKey(key, 0), Flags = up ? 2u : 0u } } };
    [StructLayout(LayoutKind.Sequential)] private struct KeyboardInput { public ushort Key, Scan; public uint Flags, Time; public UIntPtr Extra; }
    // Only here to give the union the size Windows expects.
    [StructLayout(LayoutKind.Sequential)] private struct MouseInput { public int X, Y; public uint Data, Flags, Time; public UIntPtr Extra; }
    [StructLayout(LayoutKind.Explicit)] private struct Union { [FieldOffset(0)] public KeyboardInput Keyboard; [FieldOffset(0)] public MouseInput Mouse; }
    [StructLayout(LayoutKind.Sequential)] private struct Input { public uint Type; public Union Data; }
    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, Input[] inputs, int size);
    [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint type);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
}
