using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Interop;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class Settings
{
    // Off until its row on the settings page exists.
    public bool SelectedTextEnabled {get;set;}
}

// Which mouse movements select text: a drag, a double or triple click, or a click with Shift.
internal sealed class SelectionGesture(int doubleClickMs)
{
    private const int Slack = 4;
    private Point down, up;
    private long upAt = long.MinValue / 2;
    private bool pressed, repeated, extended;

    internal void Down(Point point, long now, bool shift)
    {
        repeated = now - upAt <= doubleClickMs && Near(point, up);
        extended = shift; pressed = true; down = point;
    }

    // The area the pointer covered, or null when nothing could have been selected.
    internal Rectangle? Up(Point point, long now)
    {
        if (!pressed) return null;
        pressed = false; up = point; upAt = now;
        return repeated || extended || !Near(point, down)
            ? Rectangle.FromLTRB(Math.Min(down.X, point.X), Math.Min(down.Y, point.Y), Math.Max(down.X, point.X) + 1, Math.Max(down.Y, point.Y) + 1) : null;
    }

    internal void Cancel() => pressed = false;

    // Moving a window or a scroll bar is a drag too. It counts only next to the selected text.
    internal static bool Touches(Rectangle gesture, Rectangle text)
    {
        const int reach = 40;
        return text.IsEmpty || Rectangle.Inflate(text, reach, reach).IntersectsWith(gesture);
    }

    private static bool Near(Point a, Point b) => Math.Abs(a.X - b.X) <= Slack && Math.Abs(a.Y - b.Y) <= Slack;
}

// Notices text selected in other programs and does what the buttons over it ask for. It draws nothing.
// Selected text stays in memory only while it is selected: it is never logged, saved or sent. It leaves the
// PC only through Translate and FindOnWeb, and through May Ai after the person presses Send there.
// Everything here belongs to the UI thread; waiting for other programs happens on worker threads.
internal sealed class SelectedTextService : IDisposable
{
    private readonly App app;
    private readonly SelectionGesture gesture = new((int)GetDoubleClickTime());
    private readonly DispatcherTimer watch, keyboard;
    private readonly SemaphoreSlim reader = new(1, 1);
    private readonly WinEventProc selectionMoved;
    private IntPtr selectionHook;
    private HwndSource? clipboardOwner;
    private CancellationTokenSource? translation;
    private uint lastInput;
    private int version;
    private bool listening, replacing, disposed;

    // The text the buttons belong to, or null when they must not be visible.
    internal SelectedText? Current { get; private set; }

    // A selection is finished: show the buttons over it.
    internal event Action<SelectedText>? Selected;
    // The selection is gone, has moved or its window is no longer in front: hide the buttons.
    internal event Action? Dismissed;

    internal SelectedTextService(App app)
    {
        this.app = app;
        selectionMoved = KeyboardSelection;
        watch = new(DispatcherPriority.Background, app.Dispatcher) { Interval = TimeSpan.FromMilliseconds(400) };
        watch.Tick += (_, _) => _ = CheckCurrent();
        keyboard = new(DispatcherPriority.Background, app.Dispatcher) { Interval = TimeSpan.FromMilliseconds(300) };
        keyboard.Tick += (_, _) =>
        {
            if (Pressed(0x10) || Pressed(0x11)) return;
            keyboard.Stop(); _ = Notice(null, 0);
        };
        app.SettingsChanged += Configure;
        Configure();
    }

    private void Configure()
    {
        if (disposed || listening == app.Settings.SelectedTextEnabled) return;
        listening = app.Settings.SelectedTextEnabled;
        if (listening)
        {
            OutsideClick.MouseInput.Shared.Add(Observe);
            // Windows delivers this event later and without holding up the program; MayBi's own windows are left out.
            selectionHook = SetWinEventHook(0x8014, 0x8014, IntPtr.Zero, selectionMoved, 0, 0, 2);
        }
        else StopListening();
    }

    private void StopListening()
    {
        OutsideClick.MouseInput.Shared.Remove(Observe);
        if (selectionHook != IntPtr.Zero) UnhookWinEvent(selectionHook);
        selectionHook = IntPtr.Zero;
        keyboard.Stop(); gesture.Cancel(); Dismiss();
    }

    // Runs on the shared mouse thread, which Windows waits for: only pass the button on.
    private void Observe(int message, Native.Point position)
    {
        if (message == OutsideClick.MouseMove) return;
        long now = Environment.TickCount64;
        bool shift = Pressed(0x10);
        app.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => Button(message, new Point(position.X, position.Y), now, shift));
    }

    private void Button(int message, Point point, long now, bool shift)
    {
        if (!listening) return;
        if (message == OutsideClick.LeftUp)
        {
            // After a double click a third one may follow, and it selects more.
            if (gesture.Up(point, now) is { } area) _ = Notice(area, 150);
            return;
        }
        GetWindowThreadProcessId(WindowFromPoint(point), out uint process);
        // The buttons and the translation are MayBi's own windows: pressing them keeps the selection.
        if (process == Environment.ProcessId) { gesture.Cancel(); return; }
        if (message == OutsideClick.LeftDown) gesture.Down(point, now, shift); else gesture.Cancel();
        version++; Dismiss();
    }

    // Shift with an arrow, Home, End or Page, and Ctrl+A. Other changes, such as a page that selects by itself, do not count.
    private void KeyboardSelection(IntPtr hook, uint kind, IntPtr window, int item, int child, uint thread, uint time)
    {
        if (!listening || Pressed(0x01)) return;
        bool moving = false;
        for (int key = 0x21; key <= 0x28; key++) moving |= Pressed(key);
        if (Pressed(0x10) && moving || Pressed(0x11) && Pressed(0x41)) { keyboard.Stop(); keyboard.Start(); }
    }

    private async Task Notice(Rectangle? area, int delay)
    {
        int turn = ++version;
        if (delay > 0) await Task.Delay(delay);
        if (turn != version) return;
        try
        {
            var reading = await Read(area is { } a ? new Point(a.Right - 1, a.Bottom - 1) : null, () => turn == version);
            if (turn != version || !listening || replacing || reading.Selection is not { } selection) return;
            if (area is { } covered && !SelectionGesture.Touches(covered, selection.Bounds)) return;
            Dismiss();
            Current = selection; lastInput = LastInput(); watch.Start();
            Selected?.Invoke(selection);
        }
        catch (Exception error) { app.Store.Log(error); }
    }

    // What is selected in the program in front right now, with the reason when there is nothing to offer.
    internal Task<SelectedTextReading> Read() => Read(null, () => true);

    private async Task<SelectedTextReading> Read(Point? pointer, Func<bool> wanted)
    {
        IntPtr window = Native.ExternalForegroundWindow();
        // Games and full-screen films are left alone.
        if (window == IntPtr.Zero || app.GameForegroundPaused) return new(SelectedTextStatus.NotProvided);
        await reader.WaitAsync();
        try
        {
            return wanted() ? await Task.Run(() => SelectedTextReader.Read(window, pointer)) : new(SelectedTextStatus.Nothing);
        }
        finally { reader.Release(); }
    }

    // Only while the buttons are visible: typing, scrolling, Esc and switching windows end the selection.
    private async Task CheckCurrent()
    {
        if (Current is not { } selection || replacing) return;
        IntPtr front = Native.GetForegroundWindow();
        if (front != selection.Window)
        {
            GetWindowThreadProcessId(front, out uint process);
            if (process != Environment.ProcessId) Dismiss();
            return;
        }
        uint input = LastInput();
        if (input == lastInput || !reader.Wait(0)) return;
        lastInput = input;
        bool same;
        try { same = await Task.Run(() => SelectedTextReader.Unchanged(selection, place: true)) == true; }
        finally { reader.Release(); }
        if (!same && !replacing && ReferenceEquals(Current, selection)) Dismiss();
    }

    // Also for the interface, for example when Esc is pressed on the translation.
    internal void Dismiss()
    {
        translation?.Cancel(); translation = null;
        watch.Stop();
        if (Current == null) return;
        Current = null;
        Dismissed?.Invoke();
    }

    // For the selected text and for its translation. false: another program holds the clipboard.
    internal static bool Copy(string text)
    {
        try { System.Windows.Clipboard.SetText(ClipboardLoan.WindowsLines(text)); return true; }
        catch (ExternalException) { return false; }
    }

    // Searches with the engine and the browser chosen for Start. false: the browser did not open. The error is not
    // logged, because it quotes the address and with it the selected text.
    internal bool FindOnWeb(SelectedText selection)
    {
        try { StartWebSearch.Open(app.Settings, SearchQuery(selection.Text)); Dismiss(); return true; }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or System.IO.IOException or InvalidOperationException) { return false; }
    }

    internal static string SearchQuery(string text)
    {
        string query = Regex.Replace(text, @"\s+", " ").Trim();
        if (query.Length <= 300) return query;
        // Half of an emoji cannot be sent in an address.
        return query[..(char.IsHighSurrogate(query[299]) ? 299 : 300)];
    }

    // Sends exactly the selected text to the model chosen in May Ai. A new call or the end of the selection cancels it.
    internal async Task<SelectedTextTranslation> Translate(SelectedText selection)
    {
        translation?.Cancel();
        var mine = new CancellationTokenSource(); translation = mine;
        try
        {
            using var transport = new AssistantTransport();
            return await SelectedTextTranslator.Translate(selection.Text, app.Assistant.Options, app.Assistant.Keys.Read, Localization.Language, transport, mine.Token);
        }
        finally { if (ReferenceEquals(translation, mine)) translation = null; mine.Dispose(); }
    }

    // Puts the translation in place of the selection and gives the clipboard back.
    internal async Task<SelectedTextReplaceStatus> Replace(SelectedText selection, string text)
    {
        if (disposed || replacing) return SelectedTextReplaceStatus.Failed;
        replacing = true;
        try
        {
            clipboardOwner ??= new HwndSource(new HwndSourceParameters("MayBiSelectedText") { ParentWindow = new IntPtr(-3), WindowStyle = 0, Width = 0, Height = 0 });
            IntPtr owner = clipboardOwner.Handle;
            var status = await Task.Run(() => SelectedTextReplacement.Replace(selection, text, owner,
                (before, after) => app.Dispatcher.BeginInvoke(() => app.Productivity.ClipboardReturned(before, after))));
            if (status is SelectedTextReplaceStatus.Done or SelectedTextReplaceStatus.SelectionChanged && ReferenceEquals(Current, selection)) Dismiss();
            return status;
        }
        finally { replacing = false; }
    }

    // Opens May Ai with the text in the message field; the person adds the question and sends it. false: May Ai is off.
    internal async Task<bool> AskMayAi(SelectedText selection)
    {
        if (!app.Assistant.Options.Enabled) return false;
        Dismiss();
        return await app.DraftForAssistant(selection.Text);
    }

    public void Dispose()
    {
        if (disposed) return;
        app.SettingsChanged -= Configure;
        if (listening) StopListening();
        disposed = true; listening = false;
        translation?.Cancel();
        clipboardOwner?.Dispose();
    }

    private static uint LastInput()
    {
        var info = new InputInfo { Size = (uint)Marshal.SizeOf<InputInfo>() };
        return GetLastInputInfo(ref info) ? info.Time : 0;
    }

    private static bool Pressed(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;
    [StructLayout(LayoutKind.Sequential)] private struct InputInfo { public uint Size, Time; }
    private delegate void WinEventProc(IntPtr hook, uint kind, IntPtr window, int item, int child, uint thread, uint time);
    [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEventProc callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref InputInfo info);
    [DllImport("user32.dll")] private static extern uint GetDoubleClickTime();
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
}
