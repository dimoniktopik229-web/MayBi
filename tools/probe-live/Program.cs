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
        app = Process.Start(new ProcessStartInfo(exe, "--background --stage-click-trace") { UseShellExecute = false })!;
        Thread.Sleep(25000); Shot("01-start"); Dump("after the start");
        foreach (var step in new (string Name, Action Do)[] { ("dock", Dock), ("drag", Drag), ("library", Library), ("start", Start), ("seek", Seek), ("smooth", Smooth), ("run", Run), ("shell", Shell), ("scale", Scale), ("scales", Scales), ("habits", Habits), ("links", Links), ("folders", Folders), ("runapp", RunApp), ("layout", Layout), ("open", Open), ("corner", Corner), ("holes", Holes), ("trace", Trace), ("focus", Focus), ("finder", Finder), ("island", Island), ("stage", Stage) }.Where(one => File.ReadAllText("tools/probe-live/steps.txt").Split(' ', StringSplitOptions.TrimEntries).Contains(one.Name)))
            try { Say("=== " + step.Name); step.Do(); } catch (Exception ex) { Say(step.Name + " failed: " + ex.ToString().Replace('\n', ' ')); }
        Say("alive " + !app.HasExited);
        string log = Path.Combine(profile, "errors.log"); if (File.Exists(log)) foreach (string l in File.ReadLines(log).Where(l => !l.Contains("NAudio") && !l.Contains("AudioService") && !l.Contains("ThrowExceptionForHR") && !l.Contains("0x80070490")).Take(60)) Say("log " + l);
        if (!app.HasExited) app.Kill(true);
        return 0;
    }

    static System.Windows.Rect Tile(string name) => Find(c => c.ControlType == ControlType.Button && c.Name == name)?.Current.BoundingRectangle ?? System.Windows.Rect.Empty;
    static string Windows() => string.Join(" | ", All(h => Pid(h) == app.Id).Select(h => { GetWindowRect(h, out var r); return $"{Title(h)} {r.L},{r.T} {r.Rr - r.L}x{r.B - r.T}"; }));
    static HashSet<IntPtr> Own() => All(h => Pid(h) == app.Id).ToHashSet();
    static void CloseNotes() { foreach (var h in Notes()) PostMessage(h, 0x10, 0, 0); Until(() => Notes().Count == 0); }
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, nint w, nint l);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

    static void Dock()
    {
        System.Windows.Rect At() => Tile("Блокнот");
        Click(At()); Say($"a click starts the program after {Until(() => Notes().Count == 1, 9000)} ms, in front {Until(() => Class(GetForegroundWindow()) == "Notepad")} ms");
        Thread.Sleep(1500);
        Click(At(), held: 0x10); Say($"Shift + click makes one more: {Until(() => Notes().Count == 2, 9000)} ms"); Thread.Sleep(1500);
        for (int i = 0; i < 3; i++) { var was = GetForegroundWindow(); Click(At(), held: 0x11); Say($"Ctrl + click takes another window: {Until(() => GetForegroundWindow() != was && Class(GetForegroundWindow()) == "Notepad", 2500)} ms, front {Front()} {GetForegroundWindow()}"); Thread.Sleep(800); }
        var own = Own(); Click(At()); Say($"a click on an icon with two windows shows them: {Until(() => Own().Except(own).Any(), 2500)} ms"); Thread.Sleep(900); Shot("10-dock-windows"); Dump("windows of the icon");
        Key(0x1B); Thread.Sleep(500); Move(500, 250); Thread.Sleep(700);
    }
    static void Drag()
    {
        foreach (var h in Notes()) ShowWindow(h, 6); Thread.Sleep(900);
        using var form = new Forms.Form { Text = "Probe", Left = 60, Top = 420, Width = 180, Height = 140, StartPosition = Forms.FormStartPosition.Manual, TopMost = true };
        string file = Path.Combine(Path.GetTempPath(), "probe.txt"); File.WriteAllText(file, "probe");
        form.MouseDown += (_, _) => form.DoDragDrop(new Forms.DataObject(Forms.DataFormats.FileDrop, new[] { file }), Forms.DragDropEffects.Copy);
        form.Show(); Forms.Application.DoEvents();
        double raised = -1; bool done = false;
        var hand = new Thread(() =>
        {
            Move(150, 500); Press("left"); Thread.Sleep(80); var t = Tile("Блокнот");
            for (int i = 1; i <= 20; i++) { SetCursorPos((int)(150 + (t.X + 25 - 150) * i / 20), (int)(500 + (t.Y + 30 - 500) * i / 20)); mouse_event(1, 0, 0, 0, 0); Thread.Sleep(12); }
            var c = Stopwatch.StartNew(); while (c.ElapsedMilliseconds < 3000) { mouse_event(1, 1, 0, 0, 0); Thread.Sleep(30); mouse_event(1, -1, 0, 0, 0); Thread.Sleep(30); if (Notes().Any(h => !IsIconic(h))) { raised = c.Elapsed.TotalMilliseconds; break; } }
            Shot("11-drag"); SetCursorPos(150, 500); mouse_event(1, 0, 0, 0, 0); Thread.Sleep(100); Release("left"); done = true;
        }); hand.Start();
        var all = Stopwatch.StartNew(); while (!done && all.ElapsedMilliseconds < 9000) { Forms.Application.DoEvents(); Thread.Sleep(5); }
        Say($"a file held over the icon raises the window: {raised:0} ms"); form.Close(); Thread.Sleep(500);
    }
    static void Library()
    {
        var own = Own(); Click(Tile("Библиотека приложений")); Say($"opens: {Until(() => Own().Except(own).Any(), 3000)} ms"); Thread.Sleep(1500); Shot("12-library");
        Type("note"); Thread.Sleep(900); Shot("13-library-search"); Key(0x1B); Thread.Sleep(300); Key(0x1B); Say($"closes: {Until(() => !Own().Except(own).Any(), 3000)} ms"); Thread.Sleep(700);
    }
    static AutomationElement? Box() => Find(c => c.ControlType == ControlType.Edit && c.BoundingRectangle.Width > 60);
    static string? Text(AutomationElement? box) => box != null && box.TryGetCurrentPattern(ValuePattern.Pattern, out var v) ? ((ValuePattern)v).Current.Value : null;
    static void Start()
    {
        CloseNotes(); Thread.Sleep(700);
        Click(Tile("Блокнот")); Until(() => Class(GetForegroundWindow()) == "Notepad", 9000); Thread.Sleep(900); var note = GetForegroundWindow();
        Click(Tile("Пуск MayBi")); Thread.Sleep(700); Shot("14-start"); Key(0x1B); Say($"Esc gives the focus back to the window before: {Until(() => GetForegroundWindow() == note, 2000)} ms, front {Front()}"); Thread.Sleep(600);
        foreach (string word in new[] { "notepad", "bluetooth", "12*7", "control", "выполнить", "paint" })
        { Click(Tile("Пуск MayBi")); Type(word, 25); Thread.Sleep(900); Say($"typed right after the click '{word}', the box holds '{Text(Box())}'"); Shot("15-start-" + word.Replace("*", "x")); Key(0x1B); Thread.Sleep(250); Key(0x1B); Thread.Sleep(600); }
        int had = Notes().Count; Click(Tile("Пуск MayBi")); Type("notepad", 25); Thread.Sleep(150); Key(0x0D);
        Say($"Enter starts the program: {Until(() => Notes().Count == had + 1, 9000)} ms, in front {Until(() => GetForegroundWindow() != note && Class(GetForegroundWindow()) == "Notepad")} ms; front {Front()}"); Thread.Sleep(900);
    }
    // Start finds the settings of Windows and, without Everything, files of the index.
    static void Seek()
    {
        foreach (var h in Notes()) ShowWindow(h, 6); Thread.Sleep(500);
        foreach (string word in new[] { "bluetooth", "uninstall", "device manager", "wifi", "environment", "maybi probe", "startup", ",k.nep", "идгуещщ", "ьфниш зкщиу" })
        {
            Click(Tile("Пуск MayBi")); Type(word, 25); Thread.Sleep(2200); Say($"'{word}': " + string.Join(" | ", Rows())); Shot("23-seek-" + word.Replace(" ", "-")); Key(0x1B); Thread.Sleep(250); Key(0x1B); Thread.Sleep(500);
        }
        foreach (string word in new[] { "bluetooth", "maybi probe" })
        {
            Click(Tile("Поиск")); Thread.Sleep(300); Type(word, 25); Thread.Sleep(2200); Say($"beside Start '{word}': " + string.Join(" | ", Rows())); Shot("24-beside-" + word.Replace(" ", "-")); Key(0x1B); Thread.Sleep(250); Key(0x1B); Thread.Sleep(500);
        }
        var before = All(h => Title(h).Length > 0).ToHashSet();
        foreach (string word in new[] { "bluetooth", "environment" })
        { Click(Tile("Пуск MayBi")); Type(word, 25); Thread.Sleep(900); Key(0x0D); double at = Until(() => All(h => Title(h).Length > 0 && Pid(h) != app.Id).Any(h => !before.Contains(h)), 9000); Say($"Enter on '{word}' opens after {at} ms: " + string.Join(", ", All(h => Title(h).Length > 0 && !before.Contains(h)).Select(Title))); Thread.Sleep(1500); Shot("25-open-" + word); foreach (var h in All(h => Title(h).Length > 0 && !before.Contains(h) && Pid(h) != app.Id)) PostMessage(h, 0x10, 0, 0); Thread.Sleep(700); }
    }
    static IEnumerable<string> Rows()
    {
        foreach (var w in Mine()) foreach (AutomationElement e in w.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)))
            { string? row = null; try { var c = e.Current; if (c.BoundingRectangle.Width > 250 && c.HelpText.Length > 0) row = c.Name + " [" + c.HelpText + "]"; } catch (ElementNotAvailableException) { } if (row != null) yield return row; }
    }
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, nint w, nint l, uint f, uint ms, out nint r);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, uint f);
    // How long the interface of MayBi keeps silent during ordinary work: every pause is a picture that came late.
    static void Smooth()
    {
        var dock = All(h => Pid(h) == app.Id && Title(h) == "MayDock").First(); var clock = Stopwatch.StartNew(); var pauses = new List<(double At, double Long)>(); bool end = false;
        var meter = new Thread(() => { while (!end) { double at = clock.Elapsed.TotalMilliseconds; SendMessageTimeout(dock, 0, 0, 0, 0, 4000, out _); double took = clock.Elapsed.TotalMilliseconds - at; if (took > 20) lock (pauses) pauses.Add((at, took)); Thread.Sleep(3); } }) { Priority = ThreadPriority.Highest }; meter.Start();
        void Part(string name, Action act, int rest = 1500)
        {
            lock (pauses) pauses.Clear(); double from = clock.Elapsed.TotalMilliseconds; act(); Thread.Sleep(rest); double all = clock.Elapsed.TotalMilliseconds - from;
            lock (pauses) Say($"pauses {name}: over 20 ms {pauses.Count}, over 50 ms {pauses.Count(p => p.Long > 50)}, longest {(pauses.Count == 0 ? 0 : pauses.Max(p => p.Long)):0}, together {pauses.Sum(p => p.Long):0} of {all:0} ms; " + string.Join(" ", pauses.OrderByDescending(p => p.Long).Take(7).OrderBy(p => p.At).Select(p => $"{p.At - from:0}:{p.Long:0}")));
        }
        CloseNotes(); Thread.Sleep(3000); Process? a = null, b = null;
        Part("idle", () => { }, 15000);
        for (int i = 0; i < 2; i++)
        {
            Part("a program starts", () => a = Process.Start("notepad.exe"), 3000); Part("its second window", () => b = Process.Start("notepad.exe"), 3000);
            var two = Notes(); if (two.Count < 2) return;
            Part("switching ten times", () => { for (int k = 0; k < 10; k++) { SetForegroundWindow(two[k % 2]); Thread.Sleep(250); } });
            Part("a window moves", () => { for (int k = 0; k < 150; k++) { SetWindowPos(two[0], 0, 100 + k * 2, 100 + k, 0, 0, 0x15); Thread.Sleep(15); } });
            Part("minimize and back", () => { ShowWindow(two[0], 6); Thread.Sleep(900); ShowWindow(two[0], 9); Thread.Sleep(900); });
            Part("maximize and back", () => { ShowWindow(two[0], 3); Thread.Sleep(1200); ShowWindow(two[0], 9); Thread.Sleep(900); });
            Part("pointer over the dock", () => { var r = Tile("Пуск MayBi"); for (int k = 0; k < 160; k++) { SetCursorPos((int)r.X + k * 3, (int)(r.Y + 20)); mouse_event(1, 0, 0, 0, 0); Thread.Sleep(15); } Move(500, 300); });
            Part("Start opens and closes", () => { Click(Tile("Пуск MayBi")); Thread.Sleep(1200); Key(0x1B); });
            Part("letters in Start", () => { Click(Tile("Пуск MayBi")); Thread.Sleep(900); Type("bluetooth", 120); Thread.Sleep(900); Key(0x1B); Thread.Sleep(200); Key(0x1B); });
            Part("control centre", () => { Click(Tile("Центр управления")); Thread.Sleep(1200); Move(300, 300); Press("left"); Release("left"); });
            Part("menu of a dock icon", () => { Click(Tile("Блокнот"), "right"); Thread.Sleep(1000); Key(0x1B); });
            Part("pointer over the island", () => { for (int k = 0; k < 90; k++) { SetCursorPos(430 + k, 14); mouse_event(1, 0, 0, 0, 0); Thread.Sleep(15); } Thread.Sleep(1200); Move(500, 400); });
            Part("copying five times", () => { for (int k = 0; k < 5; k++) { Forms.Clipboard.SetText("probe " + k); Thread.Sleep(400); } });
            Part("volume keys", () => { for (int k = 0; k < 4; k++) { Key(0xAF); Thread.Sleep(200); } });
            Part("windows close", CloseNotes, 2500);
        }
        end = true; meter.Join();
    }
    // What people type into the Start of Windows by habit.
    static void Habits()
    {
        foreach (string word in new[] { "cmd", "powershell", "regedit", "msconfig", "services", "services.msc", "devmgmt.msc", "calc", "mspaint", "notepad", "winver", "control", "%temp%", "C:\\Windows", "\\\\localhost", "ms-settings:", "github.com", "2+2", "сьв", "купувше", "блокнот", "диспетчер", "taskmgr", "explorer", "word", "chrome", "edge" })
        {
            Click(Tile("Пуск MayBi")); Type(word, 20); Thread.Sleep(900); Say($"'{word}': " + string.Join(" | ", Rows().Take(4))); if (word is "cmd" or "C:\\Windows" or "regedit") Shot("55-rows-" + new string(word.Where(char.IsLetterOrDigit).ToArray())); Key(0x1B); Thread.Sleep(150); Key(0x1B); Thread.Sleep(300);
        }
        foreach (string word in new[] { "cmd", "%temp%", "C:\\Windows\\Sys", "regedit", "2+2", "D:" })
        {
            Click(Tile("Поиск")); Thread.Sleep(300); Type(word, 20); Thread.Sleep(900); Say($"beside Start '{word}': " + string.Join(" | ", Rows().Take(4))); Shot("54-beside-" + new string(word.Where(char.IsLetterOrDigit).ToArray())); Key(0x1B); Thread.Sleep(150); Key(0x1B); Thread.Sleep(400);
        }
        foreach (string word in new[] { "cmd", "regedit", "%temp%", "C:\\Windows", "services.msc", "winver", "ncpa.cpl", "сьв" })
        {
            var was = All(h => Title(h).Length > 0).ToHashSet(); Click(Tile("Пуск MayBi")); Type(word, 20); var clock = Stopwatch.StartNew(); Key(0x0D);
            double at = Until(() => All(h => Title(h).Length > 0 && Pid(h) != app.Id).Any(h => !was.Contains(h)), 9000); Thread.Sleep(900);
            var fresh = All(h => Title(h).Length > 0 && !was.Contains(h)).ToArray(); Say($"'{word}' and Enter at once, {at} ms: " + string.Join(", ", fresh.Select(h => $"{Title(h)} ({Class(h)})")) + ", front " + Who()); Shot("53-habit-" + new string(word.Where(char.IsLetterOrDigit).ToArray()));
            foreach (var h in fresh) PostMessage(h, 0x10, 0, 0); Key(0x1B); Thread.Sleep(700);
        }
    }
    // Folders opened one after another, each window closed before the next one.
    static void Folders()
    {
        foreach (var (word, wait, rest) in new[] { ("C:\\Windows", 20, 700), ("C:\\Windows", 20, 3000), ("%temp%", 20, 700), ("C:\\Windows", 20, 3000), ("C:\\Users", 900, 700), ("C:\\Windows\\System32", 900, 3000), ("D:", 900, 700) })
        {
            var was = All(h => Title(h).Length > 0).ToHashSet(); Click(Tile("Пуск MayBi")); Type(word, 20); Thread.Sleep(wait); string rows = string.Join(" | ", Rows().Take(3)); Key(0x0D);
            double at = Until(() => Class(GetForegroundWindow()) == "CabinetWClass", 6000); Thread.Sleep(1200);
            var fresh = All(h => Title(h).Length > 0 && !was.Contains(h)).ToArray(); Say($"'{word}' [{rows}], {at} ms: " + string.Join(", ", fresh.Select(h => $"{Title(h)} ({Class(h)})")) + ", front " + Who()); Shot("56-place-" + rest + new string(word.Where(char.IsLetterOrDigit).ToArray()));
            foreach (var h in All(h => Class(h) == "CabinetWClass")) PostMessage(h, 0x10, 0, 0); Key(0x1B); Thread.Sleep(rest);
        }
        foreach (string log in Directory.GetFiles(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "*.log", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).Where(f => f.Contains("MayBi"))) { Say("log " + Path.GetFileName(log)); foreach (string line in File.ReadAllLines(log).TakeLast(12)) Say("    " + line[..Math.Min(line.Length, 300)]); }
    }
    static void Links()
    {
        dynamic shell = Activator.CreateInstance(System.Type.GetTypeFromProgID("WScript.Shell")!)!;
        foreach (var place in new[] { Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.CommonStartMenu, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory })
            foreach (string file in Directory.GetFiles(Environment.GetFolderPath(place), "*.lnk", new EnumerationOptions { RecurseSubdirectories = place is Environment.SpecialFolder.StartMenu or Environment.SpecialFolder.CommonStartMenu, IgnoreInaccessible = true }))
            { dynamic link = shell.CreateShortcut(file); if (file.Contains("Chrome") || file.Contains("Edge") || file.Contains("Firefox")) Say($"{file} -> {link.TargetPath} [{link.Arguments}]"); }
    }
    // The app "Run" of Windows, found in Start.
    static void RunApp()
    {
        foreach (string word in new[] { "run", "file explorer", "task manager" })
        {
            var was = All(h => Title(h).Length > 0).ToHashSet(); Click(Tile("Пуск MayBi")); Type(word, 25); Thread.Sleep(1500); Say($"'{word}': " + string.Join(" | ", Rows().Take(5))); Shot("51-app-" + word.Replace(" ", "-")); Key(0x0D);
            Until(() => All(h => Title(h).Length > 0).Any(h => !was.Contains(h)), 6000); Thread.Sleep(900); Say("    Enter opens: " + string.Join(", ", All(h => Title(h).Length > 0 && !was.Contains(h)).Select(h => $"{Title(h)} ({Class(h)}, {(Pid(h) == app.Id ? "MayBi" : "other")})")) + ", front " + Who()); Shot("52-app-" + word.Replace(" ", "-")); Key(0x1B); Thread.Sleep(500);
        }
    }
    // Words of a Russian hand on the English layout and the other way round, in the Run window.
    static void Layout()
    {
        foreach (string word in new[] { "сьв", "тщеузфв", "ылщз", "зфште", "ls" })
        {
            Click(Tile("Пуск MayBi")); Type("run", 25); Thread.Sleep(500); Key(0x0D); if (Until(() => All(h => Pid(h) == app.Id && Title(h) == "Выполнить").Count > 0, 3000) < 0) { Say("no Run window"); return; }
            Thread.Sleep(400); Type(word, 25); Thread.Sleep(500); var list = Find(c => c.ControlType == ControlType.List && c.BoundingRectangle.Width > 100);
            Say($"«Выполнить» '{word}': " + (list == null ? "nothing" : string.Join(" | ", list.FindAll(TreeScope.Children, Condition.TrueCondition).Cast<AutomationElement>().Select(e => e.Current.Name + (e.TryGetCurrentPattern(SelectionItemPattern.Pattern, out object v) && ((SelectionItemPattern)v).Current.IsSelected ? " *" : ""))))); Shot("50-layout-" + word);
            if (word == "сьв") { var was = All(h => Title(h).Length > 0).ToHashSet(); Key(0x0D); Until(() => All(h => Title(h).Length > 0).Any(h => !was.Contains(h) && Pid(h) != app.Id), 5000); Say("    Enter opens: " + string.Join(", ", All(h => Title(h).Length > 0 && !was.Contains(h) && Pid(h) != app.Id).Select(Title))); }
            Key(0x1B); Thread.Sleep(300); Key(0x1B); Thread.Sleep(700);
        }
    }
    static void Run()
    {
        for (int i = 0; i < 3; i++)
        {
            var own = Own(); Click(Tile("Пуск MayBi")); Type("run", 25); Thread.Sleep(500); Key(0x0D);
            double shown = Until(() => All(h => Pid(h) == app.Id && Title(h) == "Выполнить").Count > 0, 3000); Say($"the Run window {i + 1}: {shown} ms, in front {Until(() => Title(GetForegroundWindow()) == "Выполнить", 1500)} ms");
            if (shown < 0) { Shot("16-run-none"); return; }
            Thread.Sleep(400); Say($"the box holds '{Text(Find(c => c.AutomationId == "run-dialog-command"))}'"); Shot("16-run-" + i);
            if (i == 2) { Key(0x1B); Say($"Esc closes it: {Until(() => All(h => Pid(h) == app.Id && Title(h) == "Выполнить").Count == 0, 2000)} ms"); return; }
            int had = Notes().Count; Type(i == 0 ? "notepad" : "notepad.exe", 20); Thread.Sleep(200); Key(0x0D);
            Say($"Enter starts the program: {Until(() => Notes().Count == had + 1, 9000)} ms, in front {Until(() => Class(GetForegroundWindow()) == "Notepad")} ms, front {Front()}"); Thread.Sleep(900);
        }
    }
    delegate void WinEvent(IntPtr hook, uint kind, IntPtr window, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEvent callback, uint process, uint thread, uint flags);
    // Every change of the window in front, also those that last a moment.
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(System.Drawing.Point p);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    static string Under() { var h = WindowFromPoint(Forms.Cursor.Position); uint t = GetWindowThreadProcessId(h, out int pid); GetWindowRect(h, out var r); return $"{h:X} {Class(h)[..Math.Min(20, Class(h).Length)]} '{Title(h)}' pid {pid} thread {t} {r.L},{r.T},{r.Rr},{r.B}"; }
    static string Who() { var h = GetForegroundWindow(); return $"{h:X} {(h == 0 ? "none" : Class(h)[..Math.Min(12, Class(h).Length)])} '{Title(h)}'"; }
    static void Trace()
    {
        if (Notes().Count == 0) { Click(Tile("Блокнот")); Until(() => Notes().Count > 0, 9000); Thread.Sleep(900); }
        string marker = Path.Combine(Path.GetTempPath(), "MayBi-stage-click-trace.enable"); File.WriteAllText(marker, "");
        var note = Notes()[0]; var clock = Stopwatch.StartNew(); var seen = new List<string>(); void Mark(string what) { lock (seen) seen.Add($"{clock.Elapsed.TotalMilliseconds:0}:{what}"); }
        WinEvent keep = (_, _, h, _, _, _, _) => Mark($"-> {Class(h)[..Math.Min(12, Class(h).Length)]} '{Title(h)}'");
        var loop = new Thread(() => { SetWinEventHook(3, 3, 0, keep, 0, 0, 0); Forms.Application.Run(); }) { IsBackground = true }; loop.SetApartmentState(ApartmentState.STA); loop.Start(); Thread.Sleep(300);
        foreach (string name in new[] { "Поиск", "Поиск", "Пуск MayBi", "Поиск", "Библиотека приложений", "Поиск", "Пуск MayBi" })
        {
            ShowWindow(note, 9); SetForegroundWindow(note); GetWindowRect(note, out var at); Move((at.L + at.Rr) / 2, at.T + 120); Press("left"); Release("left"); Thread.Sleep(600); var r = Tile(name); lock (seen) seen.Clear(); Mark($"before {Who()} at {r.X:0},{r.Y:0}");
            Move(r.X + r.Width / 2, r.Y + r.Height / 2); Mark("under " + Under()); Shot("30-trace-" + name.Replace(" ", "-")); Mark("press"); Press("left"); Thread.Sleep(60); Mark("held " + Who()); Release("left"); Thread.Sleep(1300); Mark("open " + Who());
            Mark("esc"); Key(0x1B); Thread.Sleep(900); Mark("closed " + Who()); lock (seen) Say($"trace {name}: " + string.Join("; ", seen)); Move(40, 400); Press("left"); Release("left"); Thread.Sleep(600);
        }
        GC.KeepAlive(keep);
        Say($"note {note:X}, windows of MayBi: " + string.Join(", ", All(h => Pid(h) == app.Id).Select(h => $"{h:X} {Title(h)}")));
        string own = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "maybi-trace.txt"); if (File.Exists(own)) foreach (string l in File.ReadLines(own).Take(400)) Say("own " + l);
        foreach (string folder in new[] { Path.GetTempPath(), @"C:\Windows\Temp", @"C:\Windows\SystemTemp", @"C:\Temp", "." })
            try { foreach (string f in Directory.GetFiles(folder, "MayBi*.log")) { Say("file " + f); if (f.Contains("click")) foreach (string l in File.ReadAllLines(f)) Say("click " + l); } } catch (Exception ex) { Say(folder + " " + ex.Message); }
        string errors = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MayBi", "errors.log"); if (File.Exists(errors)) foreach (string l in File.ReadLines(errors).Take(12)) Say("error " + l);
    }
    // The same with everything open: whole windows are looked through, and the buttons that lose presses are named.
    static void Open()
    {
        foreach (string name in new[] { "", "Пуск MayBi", "Поиск", "Библиотека приложений", "Язык клавиатуры", "Системный трей", "Уведомления", "Центр управления", "Открытый или закрытый остров" })
        {
            if (name.Length > 0) { Click(Tile(name)); Thread.Sleep(1800); } int seen = 0, bad = 0;
            foreach (var w in Mine()) foreach (AutomationElement e in w.FindAll(TreeScope.Descendants, new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button), new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.CheckBox), new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Slider))))
                try
                {
                    var r = e.Current.BoundingRectangle; if (r.IsEmpty || r.Width < 8 || r.Height < 8 || e.Current.IsOffscreen) continue; int lost = 0; seen++;
                    for (int i = 1; i < 8; i++) for (int k = 1; k < 8; k++) { var h = WindowFromPoint(new System.Drawing.Point((int)(r.X + r.Width * i / 8), (int)(r.Y + r.Height * k / 8))); if (Title(h).Contains("backdrop")) lost++; }
                    if (lost > 0) { bad++; Say($"    loses {lost} of 49: '{e.Current.Name}' {r.X:0},{r.Y:0} {r.Width:0}x{r.Height:0}"); }
                }
                catch (ElementNotAvailableException) { }
            Say($"open '{name}': {bad} of {seen} buttons lose presses"); if (name.Length > 0) { Key(0x1B); Thread.Sleep(200); Key(0x1B); Thread.Sleep(300); Move(40, 560); Press("left"); Release("left"); Thread.Sleep(900); }
        }
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Mode { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; public short Spec, Driver, Size, Extra; public int Fields, X, Y, Turn, Fixed; public short Color, Duplex, YRes, TT, Collate; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form; public short Log; public int Bits, Width, Height, Flags, Hz, a, b, c, d, e, f, g, h; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string? d, int n, ref Mode m);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettings(ref Mode m, int f);
    static string Places() => string.Join(" | ", All(h => Pid(h) == app.Id && Title(h) is "MayDock" or "MayFinder controls" or "MayFinder traffic" or "MayBi" or "MayStage").Where(h => Pid(h) == app.Id).Select(h => { GetWindowRect(h, out var r); return $"{Title(h)} {r.L},{r.T},{r.Rr},{r.B}"; }));
    static void Press3(string when)
    {
        var tile = Tile("Пуск MayBi"); if (tile.IsEmpty) { Say(when + ": no Start icon"); return; }
        Click(tile); double at = Until(() => Title(GetForegroundWindow()) == "Пуск MayBi", 3000); Type("note", 25); Thread.Sleep(700); Key(0x0D); int n = Notes().Count; double prog = Until(() => Notes().Count > n, 6000);
        Say($"{when}: Start in front after {at} ms, a program starts after {prog} ms, icons of the tray {Mine().Count()} windows, places {Places()}"); foreach (var h in Notes()) PostMessage(h, 0x10, 0, 0); Thread.Sleep(900);
    }
    // The taskbar process of Windows falls and comes back, the screen changes its size: MayBi has to follow.
    static void Shell()
    {
        Press3("before"); Shot("40-before");
        foreach (var e in Process.GetProcessesByName("explorer")) e.Kill(); Thread.Sleep(1200); if (Process.GetProcessesByName("explorer").Length == 0) Process.Start("explorer.exe");
        double back = Until(() => All(h => Class(h) == "Shell_TrayWnd").Any(), 30000); Say($"the taskbar is back after {back} ms"); Thread.Sleep(6000); Shot("41-explorer"); Press3("after Explorer came back"); Dump("after Explorer");
        var mode = new Mode { Size = (short)Marshal.SizeOf<Mode>() }; EnumDisplaySettings(null, -1, ref mode); Say($"screen {mode.Width}x{mode.Height}"); int w = mode.Width, t = mode.Height;
        foreach (var (x, y) in new[] { (1280, 1024), (1920, 1080), (w, t) })
        {
            mode.Width = x; mode.Height = y; mode.Fields = 0x180000; int r = ChangeDisplaySettings(ref mode, 0); Thread.Sleep(3500); Say($"screen {x}x{y}: {r}, now {Forms.Screen.PrimaryScreen!.Bounds}"); Press3($"at {x}x{y}"); Shot($"42-screen-{x}");
        }
    }
    static void Part(string name, int x, int y, int w, int t) { using var i = new System.Drawing.Bitmap(w, t); using (var g = System.Drawing.Graphics.FromImage(i)) g.CopyFromScreen(x, y, 0, 0, i.Size); using var half = new System.Drawing.Bitmap(i, w / 2, t / 2); half.Save(Path.Combine(shots, name + ".png"), System.Drawing.Imaging.ImageFormat.Png); }
    static void Scales()
    {
        var mode = new Mode { Size = (short)Marshal.SizeOf<Mode>() }; EnumDisplaySettings(null, -1, ref mode); mode.Width = 1920; mode.Height = 1080; mode.Fields = 0x180000; ChangeDisplaySettings(ref mode, 0); Thread.Sleep(3500);
        foreach (int step in new[] { 0, 2, 1, 0 })
        {
            SetScale(0x9F, step, 0, 1); Thread.Sleep(4000); Click(Tile("Открытый или закрытый остров")); Thread.Sleep(1500); Say($"step {step}: {Windows()}"); Part($"63-island-{step}", 320, 0, 1280, 620);
            foreach (string name in new[] { "Поиск", "Уведомления", "Системный трей", "Язык клавиатуры" }) { Key(0x1B); Move(300, 700); Press("left"); Release("left"); Thread.Sleep(700); var tile = Tile(name); if (tile.IsEmpty) { Say("no " + name); continue; } Click(tile); Thread.Sleep(1200); Part($"64-{step}-{name.Length}", 480, name == "Поиск" ? 400 : 0, 1280, 680); }
            Key(0x1B); Move(300, 700); Press("left"); Release("left"); Thread.Sleep(700);
        }
    }
    // The scale of Windows changes while MayBi runs: everything has to stand, catch the mouse and open as before.
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool SetScale(uint action, int step, IntPtr none, uint save);
    static void Scale()
    {
        var mode = new Mode { Size = (short)Marshal.SizeOf<Mode>() }; EnumDisplaySettings(null, -1, ref mode); int w = mode.Width, t = mode.Height; mode.Width = 1920; mode.Height = 1080; mode.Fields = 0x180000; Say($"screen: {ChangeDisplaySettings(ref mode, 0)}"); Thread.Sleep(3500);
        foreach (int step in new[] { 0, 1, 2, 0 })
        {
            Say($"scale step {step}: {SetScale(0x9F, step, 0, 1)}"); Thread.Sleep(4000); Press3($"scale step {step}"); Shot($"60-scale-{step}"); Holes(); Shot($"61-scale-{step}");
            foreach (string name in new[] { "Поиск", "Центр управления", "Библиотека приложений" }) { var tile = Tile(name); if (tile.IsEmpty) { Say(name + ": no such button"); continue; } var own = Own(); Click(tile); Thread.Sleep(1200); Say($"{name}: new windows {Own().Except(own).Count()}, front {Front()}"); Shot($"62-scale-{step}-" + name.Length); Key(0x1B); Thread.Sleep(300); Key(0x1B); Thread.Sleep(500); }
        }
        mode.Width = w; mode.Height = t; ChangeDisplaySettings(ref mode, 0);
    }
    // Start from its own corner: pressed while a program is in front, typed into at once, left with Esc.
    static void Corner()
    {
        if (Notes().Count == 0) { Process.Start("notepad.exe"); Until(() => Notes().Count > 0, 9000); Thread.Sleep(900); }
        var note = Notes()[0]; (int X, int Y)[] places = [(995, 692), (985, 690), (1008, 704), (1021, 717)];
        for (int x = 960; x < 1024; x += 9) Say($"    row {x}: " + string.Concat(Enumerable.Range(0, 8).Select(k => { var h = WindowFromPoint(new System.Drawing.Point(x, 654 + k * 9)); GetWindowThreadProcessId(h, out int pid); return pid != app.Id ? "." : Title(h).Contains("backdrop") ? "b" : "S"; })));
        for (int i = 0; i < 4; i++)
        {
            ShowWindow(note, 9); SetForegroundWindow(note); Thread.Sleep(600); Move(places[i].X, places[i].Y); Thread.Sleep(20); Say("under " + Under()); var clock = Stopwatch.StartNew(); Press("left"); Thread.Sleep(30); Release("left");
            Type("note", 25); Thread.Sleep(900); var box = Mine().SelectMany(w => w.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit)).Cast<AutomationElement>()).Select(e => e.TryGetCurrentPattern(ValuePattern.Pattern, out object v) ? ((ValuePattern)v).Current.Value : "").Where(t => t.Length > 0);
            Say($"pressed and typed 'note' at once: the box holds '{string.Join("|", box)}', front {Who()}"); Shot("32-corner-" + i);
            Key(0x1B); Thread.Sleep(150); Key(0x1B); double back = Until(() => GetForegroundWindow() == note, 1500); Say($"    Esc: the program is back after {back} ms, front {Who()}"); Move(500, 300); Thread.Sleep(900);
        }
        foreach (string word in new[] { "run", "notepad" })
        {
            var was = All(h => Title(h).Length > 0).ToHashSet(); Move(995, 692); Press("left"); Thread.Sleep(30); Release("left"); Type(word, 25); Thread.Sleep(900); Key(0x0D);
            Until(() => All(h => Title(h).Length > 0).Any(h => !was.Contains(h)), 6000); Thread.Sleep(700); Say($"'{word}' and Enter: " + string.Join(", ", All(h => Title(h).Length > 0 && !was.Contains(h)).Select(h => $"{Title(h)} ({Class(h)}, {(Pid(h) == app.Id ? "MayBi" : "other")})")) + ", front " + Who()); Shot("33-corner-" + word); Key(0x1B); Thread.Sleep(500);
        }
    }
    // Every button of MayBi has to catch the mouse over its whole face, also while its panel is faded or fully clear.
    static void Holes()
    {
        Move(500, 250); Thread.Sleep(1500); Shot("31-holes");
        foreach (var w in Mine()) foreach (AutomationElement e in w.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)))
            try
            {
                var r = e.Current.BoundingRectangle; if (r.IsEmpty || r.Width < 8 || r.Height < 8 || e.Current.IsOffscreen) continue; var lost = new List<string>(); int all = 0;
                for (int i = 1; i < 8; i++) for (int k = 1; k < 8; k++) { var h = WindowFromPoint(new System.Drawing.Point((int)(r.X + r.Width * i / 8), (int)(r.Y + r.Height * k / 8))); GetWindowThreadProcessId(h, out int pid); all++; if (pid != app.Id || Title(h).Contains("backdrop")) lost.Add(pid == app.Id ? "backdrop" : Class(h)); }
                Say($"holes '{e.Current.Name}' {r.X:0},{r.Y:0} {r.Width:0}x{r.Height:0}: {lost.Count} of {all} {string.Join(" ", lost.GroupBy(x => x).Select(g => g.Key + " " + g.Count()))}");
            }
            catch (ElementNotAvailableException) { }
    }
    // Esc gives the keyboard back to the program in front, whatever was opened from the dock or from MayFinder.
    static void Focus()
    {
        if (Notes().Count == 0) { Click(Tile("Блокнот")); Until(() => Notes().Count > 0, 9000); Thread.Sleep(900); }
        var note = Notes()[0]; ShowWindow(note, 9); SetForegroundWindow(note); Thread.Sleep(500); Say("before: " + Front());
        foreach (string name in new[] { "Пуск MayBi", "Поиск", "Библиотека приложений", "Центр управления", "Системный трей", "Уведомления" })
        {
            var tile = Tile(name); if (tile.IsEmpty) { Say(name + ": no such button"); continue; }
            var own = Own(); Click(tile); Thread.Sleep(1500); Say($"{name}: in front {Front()}"); Shot("22-focus-" + Array.IndexOf(new[] { "Пуск MayBi", "Поиск", "Библиотека приложений", "Центр управления", "Системный трей", "Уведомления" }, name));
            Key(0x1B); double back = Until(() => GetForegroundWindow() == note, 1500); Say($"    Esc: the program is in front again {back} ms, still open {Own().Except(own).Count()}, front {Front()}"); Thread.Sleep(400);
            Move(40, 400); Press("left"); Release("left"); Thread.Sleep(500); SetForegroundWindow(note); Thread.Sleep(400);
        }
    }
    static void Finder()
    {
        foreach (string name in new[] { "Язык клавиатуры", "Системный трей", "Уведомления", "Центр управления" })
        {
            var own = Own(); Click(Tile(name)); Say($"{name}: {Until(() => Own().Except(own).Any(), 3000)} ms"); Thread.Sleep(1200); Shot("17-finder-" + Array.IndexOf(new[] { "Язык клавиатуры", "Системный трей", "Уведомления", "Центр управления" }, name));
            Move(300, 300); Press("left"); Release("left"); Say($"    a click outside closes it: {Until(() => !Own().Except(own).Any(), 2500)} ms"); Thread.Sleep(600);
        }
    }
    static void Island()
    {
        Click(Tile("Открытый или закрытый остров")); Thread.Sleep(1200); Shot("18-island"); Dump("island"); Move(300, 400); Press("left"); Release("left"); Thread.Sleep(900); Shot("19-island-closed");
    }
    static void Stage()
    {
        foreach (var h in Notes()) ShowWindow(h, 6); Thread.Sleep(1800); Shot("20-stage");
        var card = Find(c => c.ControlType == ControlType.Button && c.Name.Contains("Notepad") && c.BoundingRectangle.X > 600); Say("card: " + card?.Current.Name + " " + card?.Current.BoundingRectangle);
        if (card == null) return; Click(card.Current.BoundingRectangle); Say($"a click on the card brings the window back: {Until(() => Notes().Any(h => !IsIconic(h)) && Class(GetForegroundWindow()) == "Notepad", 2500)} ms"); Thread.Sleep(900); Shot("21-stage-after");
    }
}
