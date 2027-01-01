using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using Forms = System.Windows.Forms;

static class Program
{
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, uint d, UIntPtr e);
    [DllImport("user32.dll")] static extern void keybd_event(byte k, byte s, uint f, UIntPtr e);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int s);
    delegate bool E(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(E e, IntPtr l);
    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, IN[] i, int s);
    [StructLayout(LayoutKind.Sequential)] struct R { public int L, T, Rr, B; }
    [StructLayout(LayoutKind.Explicit, Size = 40)] struct IN { [FieldOffset(0)] public int Type; [FieldOffset(8)] public ushort Vk; [FieldOffset(10)] public ushort Scan; [FieldOffset(12)] public uint Flags; }

    static Process app = null!;
    static string shots = "";
    static void Say(string s) => Console.WriteLine("LIVE " + s);
    static string Title(IntPtr h) { var s = new StringBuilder(300); GetWindowText(h, s, 300); return s.ToString(); }
    static string Class(IntPtr h) { var s = new StringBuilder(300); GetClassName(h, s, 300); return s.ToString(); }
    static List<IntPtr> All(Func<IntPtr, bool> ok) { var l = new List<IntPtr>(); EnumWindows((h, _) => { if (IsWindowVisible(h) && ok(h)) l.Add(h); return true; }, 0); return l; }
    static uint Pid(IntPtr h) { GetWindowThreadProcessId(h, out uint p); return p; }
    static List<IntPtr> Notes() => All(h => Class(h) == "Notepad");
    static double Until(Func<bool> ok, int ms = 4000) { var c = Stopwatch.StartNew(); while (c.ElapsedMilliseconds < ms) { if (ok()) return Math.Round(c.Elapsed.TotalMilliseconds); Thread.Sleep(2); } return -1; }
    static void Move(double x, double y) { Forms.Cursor.Position = new((int)x - 3, (int)y); Thread.Sleep(15); mouse_event(1, 3, 0, 0, 0); Thread.Sleep(25); SetCursorPos((int)x, (int)y); mouse_event(1, 0, 0, 0, 0); Thread.Sleep(40); }
    static void Press(string b) => mouse_event(b == "right" ? 8u : b == "middle" ? 0x20u : 2u, 0, 0, 0, 0);
    static void Release(string b) => mouse_event(b == "right" ? 0x10u : b == "middle" ? 0x40u : 4u, 0, 0, 0, 0);
    static void Click(System.Windows.Rect r, string b = "left", byte held = 0) { Move(r.X + r.Width / 2, r.Y + r.Height / 2); if (held != 0) keybd_event(held, 0, 0, 0); Thread.Sleep(20); Press(b); Thread.Sleep(40); Release(b); if (held != 0) { Thread.Sleep(60); keybd_event(held, 0, 2, 0); } }
    static void Key(byte k) { keybd_event(k, 0, 0, 0); Thread.Sleep(15); keybd_event(k, 0, 2, 0); }
    static void Type(string t, int gap = 35) { foreach (char c in t) { IN[] i = [new() { Type = 1, Scan = c, Flags = 4 }, new() { Type = 1, Scan = c, Flags = 6 }]; SendInput(2, i, 40); Thread.Sleep(gap); } }
    static void Shot(string name) { var b = Forms.Screen.PrimaryScreen!.Bounds; using var i = new System.Drawing.Bitmap(b.Width, b.Height); using (var g = System.Drawing.Graphics.FromImage(i)) g.CopyFromScreen(0, 0, 0, 0, i.Size); i.Save(Path.Combine(shots, name + ".png")); }
    static IEnumerable<AutomationElement> Mine() => AutomationElement.RootElement.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, app.Id)).Cast<AutomationElement>();
    static AutomationElement? Find(Func<AutomationElement.AutomationElementInformation, bool> ok)
    {
        foreach (var w in Mine()) try { foreach (AutomationElement e in w.FindAll(TreeScope.Descendants, Condition.TrueCondition)) { var c = e.Current; if (!c.BoundingRectangle.IsEmpty && c.BoundingRectangle.Width > 0 && ok(c)) return e; } } catch (ElementNotAvailableException) { }
        return null;
    }
    static void Dump(string what)
    {
        Say("--- " + what);
        foreach (var w in Mine()) try
            {
                var c = w.Current; Say($"window '{c.Name}' id {c.AutomationId} {c.BoundingRectangle}");
                foreach (AutomationElement e in w.FindAll(TreeScope.Descendants, new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button), new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit), new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.MenuItem))).Cast<AutomationElement>().Take(60))
                { var b = e.Current; Say($"    {b.ControlType.ProgrammaticName[12..]} '{b.Name}' id {b.AutomationId} {b.BoundingRectangle}"); }
            }
            catch (Exception ex) { Say("    " + ex.GetType().Name); }
    }
    static string Front() { var h = GetForegroundWindow(); return $"{Class(h)} '{Title(h)}'"; }

    [STAThread]
    static int Main(string[] args)
    {
        shots = Path.Combine(Environment.GetEnvironmentVariable("RUNNER_TEMP")!, "shots"); Directory.CreateDirectory(shots);
        foreach (var h in All(h => Title(h).Length > 0 && Class(h) is not ("Progman" or "Shell_TrayWnd" or "WorkerW"))) { Say($"away: {Class(h)} '{Title(h)[..Math.Min(40, Title(h).Length)]}'"); ShowWindow(h, 6); }
        string profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MayBi"); Directory.CreateDirectory(profile);
        File.WriteAllText(Path.Combine(profile, "settings.json"), File.ReadAllText("tools/probe-live/settings.json"));
        string exe = Directory.GetFiles(args[0], "MayBi.exe", SearchOption.AllDirectories)[0];
        app = Process.Start(new ProcessStartInfo(exe, "--background") { UseShellExecute = false })!;
        Thread.Sleep(25000); Shot("01-start"); Dump("after the start");
        try { Dock(); } catch (Exception ex) { Say("dock failed: " + ex); }
        try { Start(); } catch (Exception ex) { Say("start failed: " + ex); }
        Say("alive " + !app.HasExited);
        string log = Path.Combine(profile, "errors.log"); if (File.Exists(log)) foreach (string l in File.ReadLines(log).Take(60)) Say("log " + l);
        if (!app.HasExited) app.Kill(true);
        return 0;
    }

    static void Dock()
    {
        var tile = Find(c => c.ControlType == ControlType.Button && c.Name.Contains("Блокнот")); if (tile == null) { Say("no tile"); return; }
        System.Windows.Rect At() => Find(c => c.ControlType == ControlType.Button && c.Name.Contains("Блокнот"))?.Current.BoundingRectangle ?? System.Windows.Rect.Empty;
        Click(At()); Say($"dock: a click starts the program after {Until(() => Notes().Count == 1, 9000)} ms, in front {Until(() => Class(GetForegroundWindow()) == "Notepad")} ms");
        Thread.Sleep(1200); Shot("02-dock-one");
        var first = GetForegroundWindow();
        Click(At()); Say($"dock: a click on the front window puts it away after {Until(() => IsIconic(first))} ms"); Thread.Sleep(900);
        Click(At()); Say($"dock: and brings it back after {Until(() => !IsIconic(first) && GetForegroundWindow() == first)} ms"); Thread.Sleep(900);
        Click(At(), held: 0x10); Say($"dock: Shift + click makes one more after {Until(() => Notes().Count == 2, 9000)} ms"); Thread.Sleep(1200);
        Click(At(), "middle"); Say($"dock: the middle button makes one more after {Until(() => Notes().Count == 3, 9000)} ms"); Thread.Sleep(1200);
        for (int i = 0; i < 3; i++) { var was = GetForegroundWindow(); Click(At(), held: 0x11); Say($"dock: Ctrl + click takes another window after {Until(() => GetForegroundWindow() != was && Class(GetForegroundWindow()) == "Notepad", 2500)} ms, front {Front()}"); Thread.Sleep(800); }
        Move(At().X + At().Width / 2, At().Y + At().Height / 2); Thread.Sleep(1200); Shot("03-dock-hover");
        Click(At(), "right"); Thread.Sleep(1200); Shot("04-dock-menu"); Dump("dock menu"); Key(0x1B); Thread.Sleep(600);
        Move(500, 300); Thread.Sleep(500);
    }
    static void Start()
    {
        foreach (var h in Notes()) ShowWindow(h, 6);
        Thread.Sleep(800);
        var button = Find(c => c.ControlType == ControlType.Button && c.Name is "Пуск MayBi" or "MayBi Пуск" or "Пуск" or "Открыть Пуск"); Say("start button: " + (button?.Current.Name ?? "none") + " " + button?.Current.BoundingRectangle);
        if (button == null) return;
        int had = Notes().Count; Click(button.Current.BoundingRectangle); Type("блокнот", 30);
        Thread.Sleep(900); Shot("05-start-typed"); var box = Find(c => c.ControlType == ControlType.Edit && c.BoundingRectangle.Width > 60);
        string? text = box != null && box.TryGetCurrentPattern(ValuePattern.Pattern, out var v) ? ((ValuePattern)v).Current.Value : null; Say($"start: typed right after the click, the box holds '{text}'");
        Key(0x0D); Say($"start: Enter starts the program after {Until(() => Notes().Count == had + 1, 9000)} ms, in front {Until(() => Class(GetForegroundWindow()) == "Notepad" && !IsIconic(GetForegroundWindow()))} ms; front {Front()}");
        Thread.Sleep(1000); Shot("06-start-launched");
    }
}
