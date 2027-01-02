using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace MayBi;

// Open windows that move in the quick setup: into the cards of MayStage and back, and once more into place when the speed is chosen.
// Windows itself draws each one as a live picture on a clear window, on a thread of its own, so neither the page nor the panels wait
// for it. The windows of the person are never touched and nothing of them is copied.
internal sealed class SetupWindows
{
    internal readonly record struct Flight(IntPtr Window, Drawing.RectangleF From, Drawing.RectangleF To);

    private readonly Drawing.Rectangle bounds;
    private readonly object turn = new();
    private CancellationTokenSource? going;
    private volatile IReadOnlyList<Flight>? aimed;

    internal SetupWindows(Drawing.Rectangle bounds) => this.bounds = bounds;

    // The springs of the page: the pace of a movement and how much it swings.
    private struct Spring(double at, double to, double pace, double rest)
    {
        internal double At = at, To = to;
        private double speed;
        internal void Step(double time) { speed += (pace * pace * (To - At) - 2 * rest * pace * speed) * time; At += speed * time; }
        internal readonly bool Done => Math.Abs(At - To) < .4 && Math.Abs(speed) < 6;
    }

    // Each window leaves its place and comes to another. Landed is called on the thread of the movement, while the pictures still lie there.
    internal void Fly(IReadOnlyList<Flight> flights, double rate) => Run(stage => Move(stage, flights, rate, false), null);

    // Until the cards are known each window but the front one goes to where a card is likely to be; one that gets no card goes back.
    internal void Gather(double rate, bool right, Action landed)
    {
        aimed = null;
        Run(stage =>
        {
            float width = bounds.Width * .09f, height = width * .62f, step = height * 1.35f; var open = Open(bounds).Skip(1).Take(5).ToArray();
            Move(stage, open.Select((window, i) => new Flight(window.Handle, window.At, new(right ? bounds.Right - width * 1.15f : bounds.Left + width * .15f, bounds.Top + bounds.Height / 2f + (i - (open.Length - 1) / 2f) * step - height / 2, width, height))).ToArray(), rate, true);
        }, landed);
    }
    internal void Aim(IReadOnlyList<Flight> cards) => aimed = cards;

    private void Move(Stage stage, IReadOnlyList<Flight> flights, double rate, bool aim)
    {
        // They lie over each other as the windows do, so the ones in front of them are drawn too, where they stand.
        var open = Open(bounds); int lowest = open.FindLastIndex(window => flights.Any(flight => flight.Window == window.Handle));
        var all = open.Take(lowest + 1).Reverse().Select(window => flights.FirstOrDefault(flight => flight.Window == window.Handle) is { Window: not 0 } flight ? flight : new Flight(window.Handle, window.At, window.At))
            .Select(flight => (flight.Window, Picture: stage.Add(flight.Window), flight.From, X: new Spring(Middle(flight.From).X, Middle(flight.To).X, 8, .84), Y: new Spring(Middle(flight.From).Y, Middle(flight.To).Y, 8, .84),
            W: new Spring(flight.From.Width, flight.To.Width, 8, .88), H: new Spring(flight.From.Height, flight.To.Height, 8, .88))).ToArray();
        void Draw() { foreach (var one in all) Put(one.Picture, one.X.At, one.Y.At, one.W.At, one.H.At, 255); }
        Draw(); stage.Show();
        stage.Go((aim ? 4 : 1.6) / rate, time =>
        {
            bool rest = !aim;
            if (aim && aimed is { } cards)
            {
                aim = false;
                for (int i = 0; i < all.Length; i++)
                {
                    ref var one = ref all[i]; var window = one.Window; var to = cards.FirstOrDefault(card => card.Window == window) is { Window: not 0 } card ? card.To : one.From;
                    one.X.To = Middle(to).X; one.Y.To = Middle(to).Y; one.W.To = to.Width; one.H.To = to.Height;
                }
            }
            for (int i = 0; i < all.Length; i++) { ref var one = ref all[i]; one.X.Step(time * rate); one.Y.Step(time * rate); one.W.Step(time * rate); one.H.Step(time * rate); rest &= one.X.Done && one.Y.Done && one.W.Done && one.H.Done; }
            Draw(); return !rest;
        });
    }

    // The windows that are open come again: smaller and clear at first, over a picture of the desk as it is without them.
    internal void Again(double rate) => Run(stage =>
    {
        var open = Open(bounds); IntPtr desk = FindWindow("Progman", null);
        if (open.Count == 0 || desk == IntPtr.Zero || !Native.GetWindowRect(desk, out var whole)) return;
        IntPtr under = stage.Add(desk); if (under == IntPtr.Zero) return;
        void Under(byte clear) => Put(under, (whole.Left + whole.Right) / 2.0, (whole.Top + whole.Bottom) / 2.0, whole.Right - whole.Left, whole.Bottom - whole.Top, clear);
        // The lowest first, as they lie.
        open.Reverse(); var pictures = open.Select(window => stage.Add(window.Handle)).ToArray();
        var size = new Spring(.84, 1, 8, .88); var shown = new Spring(0, 255, 8, 1);
        void Draw(double clear) { for (int i = 0; i < pictures.Length; i++) { var at = open[i].At; var middle = Middle(at); Put(pictures[i], middle.X, middle.Y, at.Width * size.At, at.Height * size.At, (byte)Math.Clamp(shown.At * clear, 0, 255)); } }
        Under(255); Draw(1); stage.Show();
        stage.Go(1.2 / rate, time => { size.Step(time * rate); shown.Step(time * rate); Draw(1); return Math.Abs(size.At - 1) > .0004 || shown.At < 254.5; });
        // The pictures now lie exactly on the windows, so only the desk between them has to change over.
        double left = 1; size = new(1, 1, 8, 1); shown = new(255, 255, 8, 1); Draw(1);
        stage.Go(.14, time => { left -= time / .12; Under((byte)(255 * Math.Max(0, left))); return left > 0; });
    }, null);

    internal void Stop() { lock (turn) going?.Cancel(); }

    private void Run(Action<Stage> work, Action? after)
    {
        CancellationTokenSource mine = new();
        lock (turn) { going?.Cancel(); going = mine; }
        var thread = new Thread(() =>
        {
            try { using var stage = new Stage(bounds, mine.Token); work(stage); after?.Invoke(); if (after != null) Thread.Sleep(60); }
            catch (System.ComponentModel.Win32Exception) { after?.Invoke(); }
        }) { IsBackground = true, Name = "MayBi setup windows", Priority = ThreadPriority.AboveNormal };
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
    }

    private static Drawing.PointF Middle(Drawing.RectangleF at) => new(at.X + at.Width / 2, at.Y + at.Height / 2);

    private void Put(IntPtr picture, double x, double y, double width, double height, byte clear)
    {
        if (picture == IntPtr.Zero) return;
        var properties = new Properties { Flags = 1 | 4 | 8, Visible = clear > 0, Opacity = clear, Destination = new() { Left = (int)Math.Round(x - width / 2 - bounds.Left), Top = (int)Math.Round(y - height / 2 - bounds.Top), Right = (int)Math.Round(x + width / 2 - bounds.Left), Bottom = (int)Math.Round(y + height / 2 - bounds.Top) } };
        DwmUpdateThumbnailProperties(picture, ref properties);
    }

    // What a person sees as an open window, the front one first.
    internal static List<(IntPtr Handle, Drawing.RectangleF At)> Open(Drawing.Rectangle bounds)
    {
        var found = new List<(IntPtr, Drawing.RectangleF)>();
        EnumWindows((window, _) =>
        {
            if (!IsWindowVisible(window) || Native.IsIconic(window) || (Native.GetWindowLong(window, -20) & (0x80 | 0x8)) != 0 || !Native.IsExternalWindow(window)) return true;
            if (DwmGetWindowAttribute(window, 14, out int hidden, sizeof(int)) == 0 && hidden != 0) return true;
            var at = Frame(window); if (at.Width > 60 && at.Height > 60 && at.IntersectsWith(bounds)) found.Add((window, at));
            return found.Count < 12;
        }, IntPtr.Zero);
        return found;
    }

    // The window as it is seen, without the clear border around it.
    internal static Drawing.RectangleF Frame(IntPtr window)
    {
        if (DwmGetWindowRect(window, 9, out var at, Marshal.SizeOf<Native.Rect>()) != 0 && !Native.GetWindowRect(window, out at)) return default;
        return Drawing.RectangleF.FromLTRB(at.Left, at.Top, at.Right, at.Bottom);
    }

    // A clear window over the open ones and under everything that stays on top. The mouse goes through it.
    private sealed class Stage : Forms.NativeWindow, IDisposable
    {
        private readonly List<IntPtr> pictures = [];
        private readonly CancellationToken stop;

        internal Stage(Drawing.Rectangle at, CancellationToken stop)
        {
            this.stop = stop;
            CreateHandle(new Forms.CreateParams { Caption = "MayBi windows", X = at.X, Y = at.Y, Width = at.Width, Height = at.Height, Style = unchecked((int)0x80000000), ExStyle = 0x200000 | 0x80000 | 0x80 | 0x20 | 0x8000000 });
            SetLayeredWindowAttributes(Handle, 0, 255, 2);
        }

        internal IntPtr Add(IntPtr window)
        {
            if (DwmRegisterThumbnail(Handle, window, out var picture) != 0) return IntPtr.Zero;
            pictures.Add(picture); return picture;
        }

        internal void Show() { Native.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x40); DwmFlush(); }

        // One step for each picture of the screen, until the movement is over.
        internal void Go(double longest, Func<double, bool> step)
        {
            var clock = Stopwatch.StartNew(); double last = 0;
            while (!stop.IsCancellationRequested && last < longest)
            {
                Forms.Application.DoEvents(); DwmFlush();
                double now = clock.Elapsed.TotalSeconds, time = Math.Min(.05, now - last); last = now;
                // Small steps keep the springs calm on a slow screen.
                int parts = Math.Max(1, (int)Math.Ceiling(time / .009)); bool more = true;
                for (int i = 0; i < parts; i++) more = step(time / parts);
                if (!more) return;
            }
        }

        public void Dispose() { foreach (IntPtr picture in pictures) DwmUnregisterThumbnail(picture); DestroyHandle(); }
    }

    private delegate bool Each(IntPtr window, IntPtr data);
    [StructLayout(LayoutKind.Sequential)]
    private struct Properties
    {
        public uint Flags; public Native.Rect Destination, Source; public byte Opacity;
        [MarshalAs(UnmanagedType.Bool)] public bool Visible;
        [MarshalAs(UnmanagedType.Bool)] public bool ClientOnly;
    }
    [DllImport("dwmapi.dll")] private static extern int DwmRegisterThumbnail(IntPtr target, IntPtr source, out IntPtr picture);
    [DllImport("dwmapi.dll")] private static extern int DwmUnregisterThumbnail(IntPtr picture);
    [DllImport("dwmapi.dll")] private static extern int DwmUpdateThumbnailProperties(IntPtr picture, ref Properties properties);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] private static extern int DwmGetWindowRect(IntPtr window, int attribute, out Native.Rect value, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
    [DllImport("user32.dll")] private static extern bool EnumWindows(Each each, IntPtr data);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr window, uint key, byte alpha, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "FindWindowW")] private static extern IntPtr FindWindow(string kind, string? name);
}
