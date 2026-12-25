using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MayBi;

// Reads, replaces and gives the clipboard back in real programs. It opens windows, presses keys and writes to
// the clipboard, so it runs only on a build server and never on somebody's own PC.
internal static class Program
{
    private const string Phrase = "Поедем в субботу к озеру?", Page = "The water is so still at dawn";
    private static int failed;

    [STAThread]
    private static int Main(string[] args)
    {
        if (Environment.GetEnvironmentVariable("CI") != "true") { Console.WriteLine("This check runs only in CI."); return 2; }
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        if (args.Length == 3 && args[0] == "--target") { Target(args[1], args[2]); return 0; }

        using var owner = new Form();
        IntPtr handle = owner.Handle;
        Clean("Text box: read, replace, clipboard returned", () => InTarget("edit", (window, file) =>
        {
            var selection = Ready(window);
            Check(selection.Text == Phrase, "text is " + selection.Text);
            Check(selection.CanReplace, "an editable place was called read-only");
            GetWindowRect(window, out var area);
            Check(!selection.Bounds.IsEmpty && Rectangle.FromLTRB(area.Left, area.Top, area.Right, area.Bottom).Contains(selection.Bounds), "place is " + selection.Bounds);
            Check(OnWorker(() => SelectedTextReader.Unchanged(selection, true)) == true, "an unchanged selection looks changed");
            var data = new DataObject();
            data.SetText("Owner's text"); data.SetData("MayBiCheckFormat", new MemoryStream([1, 2, 3])); data.SetImage(new Bitmap(40, 30));
            Clipboard.SetDataObject(data, true);
            uint before = 0, after = 0;
            var status = OnWorker(() => SelectedTextReplacement.Replace(selection, "Shall we go\nto the lake?", handle, (b, a) => { before = b; after = a; }));
            Check(status == SelectedTextReplaceStatus.Done, "replace: " + status);
            string text = File.ReadAllText(file);
            Check(text.ReplaceLineEndings("\n") == "Hi! Shall we go\nto the lake? Bye.", "text became " + text);
            Check(Clipboard.GetText() == "Owner's text" && Clipboard.ContainsImage(), "the clipboard lost its text or picture");
            Check(Clipboard.GetData("MayBiCheckFormat") is MemoryStream { Length: >= 3 }, "the clipboard lost its own format");
            Check(before != 0 && after != before && after == GetClipboardSequenceNumber(), "clipboard numbers are wrong");
            Check(OnWorker(() => SelectedTextReader.Unchanged(selection, false)) == false, "the replaced selection still looks selected");
            Check(OnWorker(() => SelectedTextReplacement.Replace(selection, "again", handle)) == SelectedTextReplaceStatus.SelectionChanged, "an old selection was replaced");
        }));
        Clean("Text box: a clipboard that cannot be returned is not touched", () => InTarget("edit", (window, file) =>
        {
            var selection = Ready(window);
            var data = new DataObject(); data.SetData("FileGroupDescriptorW", new MemoryStream([1, 0, 0, 0]));
            Clipboard.SetDataObject(data, true);
            uint number = GetClipboardSequenceNumber();
            var status = OnWorker(() => SelectedTextReplacement.Replace(selection, "no", handle));
            Check(status == SelectedTextReplaceStatus.ClipboardBusy && number == GetClipboardSequenceNumber(), "replace: " + status);
        }));
        Clean("Clipboard: something copied during the loan stays", () =>
        {
            Clipboard.SetText("old");
            var loan = OnWorker(() => ClipboardLoan.Take(handle, "loan"));
            Check(loan != null && Clipboard.GetText() == "loan", "the loan was not placed");
            Clipboard.SetText("newer");
            Check(!OnWorker(loan!.Return) && Clipboard.GetText() == "newer", "a newer copy was lost");
        });
        Clean("Read-only text box: text without replacing", () => InTarget("readonly", (window, _) =>
        {
            var selection = Ready(window);
            Check(selection.Text == Phrase && !selection.CanReplace, "read-only text can be replaced");
            Check(OnWorker(() => SelectedTextReplacement.Replace(selection, "no", handle)) == SelectedTextReplaceStatus.NotEditable, "read-only text was replaced");
        }));
        Clean("Password box: never read", () => InTarget("password", (window, _) => Status(window, SelectedTextStatus.Password)));
        Clean("Window without text: nothing to offer", () => InTarget("button", (window, _) => Status(window, SelectedTextStatus.NotProvided)));
        Clean("Edge, page text: read only", () => InEdge("<p id=t>" + Page + "</p>", window =>
        {
            var selection = Ready(window);
            Check(selection.Text.Trim() == Page && !selection.CanReplace && !selection.Bounds.IsEmpty, $"text \"{selection.Text}\", replace {selection.CanReplace}, place {selection.Bounds}");
        }));
        Clean("Edge, letter being written: read and replace", () => InEdge("<div id=t contenteditable oninput='document.title=\"now:\"+this.innerText'>" + Page + "</div>", window =>
        {
            var selection = Ready(window);
            Check(selection.Text.Trim() == Page && selection.CanReplace, $"text \"{selection.Text}\", replace {selection.CanReplace}");
            Clipboard.SetText("Owner's text");
            var status = OnWorker(() => SelectedTextReplacement.Replace(selection, "Вода", handle));
            Check(status == SelectedTextReplaceStatus.Done && Until(3000, () => Title(window).Contains("now:Вода")), $"replace: {status}, title {Title(window)}");
            Check(Clipboard.GetText() == "Owner's text", "the clipboard was not returned");
        }));
        Console.WriteLine(failed == 0 ? "RESULT: all passed" : $"RESULT: {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    private static void Target(string kind, string file)
    {
        var form = new Form { Text = "MayBi target", Size = new(640, 300), StartPosition = FormStartPosition.CenterScreen, TopMost = true };
        Control inside = kind switch
        {
            "button" => new Button { Text = "Button", Dock = DockStyle.Fill },
            "password" => new TextBox { Text = "secret", UseSystemPasswordChar = true, Dock = DockStyle.Top },
            _ => new TextBox { Text = "Hi! " + Phrase + " Bye.", Multiline = true, ReadOnly = kind == "readonly", Dock = DockStyle.Fill }
        };
        inside.TextChanged += (_, _) => File.WriteAllText(file, inside.Text);
        form.Controls.Add(inside);
        form.Shown += (_, _) =>
        {
            form.Activate(); inside.Focus();
            if (kind == "password") ((TextBox)inside).SelectAll(); else if (inside is TextBox box) box.Select(4, Phrase.Length);
        };
        Application.Run(form);
    }

    private static void InTarget(string kind, Action<IntPtr, string> check)
    {
        string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".txt");
        using var process = Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { ArgumentList = { "--target", kind, file }, UseShellExecute = false })!;
        try { check(Front(title => title == "MayBi target"), file); }
        finally { process.Kill(); process.WaitForExit(); File.Delete(file); }
    }

    private static void InEdge(string body, Action<IntPtr> check)
    {
        string folder = Path.Combine(Path.GetTempPath(), "maybi-edge-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string page = Path.Combine(folder, "page.html");
        File.WriteAllText(page, "<!doctype html><meta charset=utf-8><title>MayBi page</title><body style='font-size:24px'>" + body +
            "<script>onload=()=>{t.focus();getSelection().selectAllChildren(t)}</script>", Encoding.UTF8);
        string edge = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "Edge", "Application", "msedge.exe");
        using var process = Process.Start(new ProcessStartInfo(edge)
        { ArgumentList = { "--app=" + new Uri(page).AbsoluteUri, "--user-data-dir=" + Path.Combine(folder, "profile"), "--no-first-run", "--no-default-browser-check", "--disable-sync" }, UseShellExecute = false })!;
        try { check(Front(title => title.Contains("MayBi page"))); }
        finally { try { process.Kill(true); process.WaitForExit(); } catch (InvalidOperationException) { } }
    }

    private static IntPtr Front(Func<string, bool> wanted)
    {
        IntPtr window = IntPtr.Zero;
        Check(Until(30000, () =>
        {
            window = GetForegroundWindow();
            if (wanted(Title(window))) return true;
            EnumWindows((candidate, _) => { if (IsWindowVisible(candidate) && wanted(Title(candidate))) SetForegroundWindow(candidate); return true; }, IntPtr.Zero);
            return false;
        }), "the window did not come to the front, in front: " + Title(window));
        return window;
    }

    // A program that has just started, Edge above all, needs a moment to share its text.
    private static SelectedText Ready(IntPtr window)
    {
        SelectedTextReading reading = new(SelectedTextStatus.NotProvided);
        Check(Until(15000, () => (reading = OnWorker(() => SelectedTextReader.Read(window, null))).Status == SelectedTextStatus.Ready), "reading: " + reading.Status);
        // The words can come before the page is laid out; the checks themselves say whether a place is needed.
        Until(3000, () => !reading.Selection!.Bounds.IsEmpty || (OnWorker(() => SelectedTextReader.Read(window, null)) is { Status: SelectedTextStatus.Ready } again && !(reading = again).Selection!.Bounds.IsEmpty));
        return reading.Selection!;
    }

    private static void Status(IntPtr window, SelectedTextStatus expected)
    {
        Thread.Sleep(500);
        var reading = OnWorker(() => SelectedTextReader.Read(window, null));
        Check(reading.Status == expected && reading.Selection == null, "reading: " + reading.Status);
    }

    // Like in MayBi: the window thread keeps answering while a worker waits for the other program.
    private static T OnWorker<T>(Func<T> work)
    {
        var task = Task.Run(work);
        while (!task.IsCompleted) { Application.DoEvents(); Thread.Sleep(5); }
        return task.GetAwaiter().GetResult();
    }

    private static bool Until(int milliseconds, Func<bool> ready)
    {
        var time = Stopwatch.StartNew();
        while (!ready()) { if (time.ElapsedMilliseconds > milliseconds) return false; Thread.Sleep(100); }
        return true;
    }

    private static void Clean(string name, Action check)
    {
        try { check(); Console.WriteLine("PASS  " + name); }
        catch (Exception error) { failed++; Console.WriteLine("FAIL  " + name + " | " + error.Message); }
    }

    private static void Check(bool value, string reason) { if (!value) throw new InvalidOperationException(reason); }
    private static string Title(IntPtr window) { var text = new StringBuilder(512); GetWindowText(window, text, text.Capacity); return text.ToString(); }

    [StructLayout(LayoutKind.Sequential)] private struct Area { public int Left, Top, Right, Bottom; }
    private delegate bool WindowCallback(IntPtr window, IntPtr data);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowCallback callback, IntPtr data);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Area area);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder text, int length);
    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
}
