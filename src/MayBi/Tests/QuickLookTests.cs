using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

internal static class QuickLookTests
{
    internal static void Run(Action<string, Action> test)
    {
        static void Check(bool result, string message) { if (!result) throw new InvalidOperationException(message); }

        test("Quick look takes files and leaves programs, folders and links to a click", () =>
        {
            Check(QuickLook.FileOf(new Shortcut { Target = @"C:\Synthetic\Фото.jpg" }) == @"C:\Synthetic\Фото.jpg", "A picture is not taken.");
            Check(QuickLook.FileOf("\"C:\\Synthetic\\План.pdf\"") == @"C:\Synthetic\План.pdf", "A quoted path is not taken.");
            foreach (string other in new[] { @"C:\Synthetic\app.exe", @"C:\Synthetic\App.lnk", @"C:\Synthetic", "ms-settings:", "https://example.com/a.png", @"\\server\share\a.png", "a.png", "" })
                Check(QuickLook.FileOf(other) == null, "Taken by mistake: " + other);
            Check(QuickLook.FileOf(new Shortcut { Target = @"C:\Synthetic\Фото.jpg", AppId = "Synthetic.App" }) == null, "A Store program was taken for a file.");
        });
        test("Quick look leafs through the given files, or through the folder of a single one", () =>
        {
            var folder = Directory.CreateTempSubdirectory("maybi-look-");
            try
            {
                foreach (string name in new[] { "b.jpg", "a.png", "c.txt", "d.exe", "e.webp" }) File.WriteAllText(Path.Combine(folder.FullName, name), "x");
                string At(string name) => Path.Combine(folder.FullName, name);
                var (paths, index) = QuickLook.Row([At("b.jpg")], At("b.jpg"));
                Check(paths.Select(Path.GetFileName).SequenceEqual(["a.png", "b.jpg", "e.webp"]) && index == 1, "A picture is not beside the other pictures.");
                (paths, index) = QuickLook.Row([At("c.txt")], At("c.txt"));
                Check(paths.Length == 4 && paths[index] == At("c.txt") && !paths.Contains(At("d.exe")), "The neighbours of a text are wrong.");
                (paths, index) = QuickLook.Row([At("e.webp"), At("c.txt")], At("c.txt"));
                Check(paths.Length == 2 && index == 1, "The given row was not kept.");
                (paths, index) = QuickLook.Row([At(@"gone\x.png")], At(@"gone\x.png"));
                Check(paths.Length == 1 && index == 0, "A missing folder breaks the quick look.");
                File.WriteAllText(At("long.txt"), new string('я', QuickLook.TextLimit + 10));
                Check(QuickLook.Head(At("long.txt")).Length == QuickLook.TextLimit + 2, "A long text is not shortened.");
            }
            finally { folder.Delete(true); }
        });
        test("Quick look never shows or opens the file before under the name of a slow one", () =>
        {
            var before = System.Threading.SynchronizationContext.Current;
            System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
            try
            {
                var slow = new Queue<TaskCompletionSource<QuickLookView>>();
                string done = "";
                QuickLookItem Item(string name, Func<Task<QuickLookView>> read) => new(name, read, _ => Task.FromResult<System.Windows.Media.Imaging.BitmapSource?>(null), "Open", () => done += name);
                QuickLookItem[] items = [Item("A", () => Task.FromResult(new QuickLookView(null, "text of A", "1 KB"))),
                    Item("B", () => { slow.Enqueue(new()); return slow.Last().Task; }), Item("C", () => throw new IOException("gone"))];
                QuickLookWindow Open() => new(items, 0, live: true);
                var window = Open();
                T Find<T>(string id) where T : DependencyObject => Diagnostics.LogicalDescendants(window).OfType<T>().Single(item => AutomationProperties.GetAutomationId(item) == id);
                void Click(string id) => Find<Button>(id).RaiseEvent(new(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                bool Shows(string text) => Diagnostics.LogicalDescendants(window).OfType<TextBlock>().Any(block => block.Text == text);
                void Pump(Func<bool> until, string message)
                {
                    var frame = new System.Windows.Threading.DispatcherFrame(); long deadline = Environment.TickCount64 + 5000;
                    var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
                    timer.Tick += (_, _) => { if (until() || Environment.TickCount64 > deadline) frame.Continue = false; };
                    timer.Start(); System.Windows.Threading.Dispatcher.PushFrame(frame); timer.Stop();
                    Check(until(), message);
                }
                Check(Shows("A") && Shows("text of A"), "The first file is not shown.");
                Click("quick-look-next");
                // For a moment the whole of A stays, and nothing can be opened by mistake.
                Check(Shows("A") == Shows("text of A"), "The name and the content belong to different files.");
                Click("Open"); Check(done == "", "A file was opened while another one was asked for.");
                Pump(() => !Shows("text of A"), "The file before stays while a slow one loads.");
                Check(Shows("B") && Shows(Localization.Text("Loading…")), "The slow file is not announced.");
                Click("Open"); Check(done == "", "A file that is not shown was opened.");
                // Back to A and once more to B: the late first answer of B is dropped.
                Click("quick-look-previous"); Check(Shows("A") && Shows("text of A"), "The way back does not show the file.");
                Click("quick-look-next"); var late = slow.Dequeue(); late.SetResult(new(null, "old text of B", ""));
                Pump(() => Shows("B"), "The second visit is not announced."); Check(!Shows("old text of B"), "A late answer was shown.");
                slow.Dequeue().SetResult(new(null, "text of B", ""));
                Pump(() => Shows("text of B"), "The slow file is never shown.");
                Click("quick-look-next");
                Check(Shows("C") && !Shows("text of B") && Shows(Localization.Text("No preview for this file")), "A failed file keeps the one before.");
                Click("Open"); Check(done == "C", "The shown file was not opened.");
                // Closed while loading: the answer changes nothing.
                window = Open(); Click("quick-look-next"); window.Close(); slow.Dequeue().SetResult(new(null, "text of B", ""));
                Pump(() => true, ""); Check(!Shows("text of B") && done == "C", "A closed window still answers.");
            }
            finally { System.Threading.SynchronizationContext.SetSynchronizationContext(before); }
        });
        test("Quick look keeps the current file in the visible part of the row", () =>
        {
            Check(QuickLookWindow.First(0, 9) == 0 && QuickLookWindow.First(4, 9) == 2 && QuickLookWindow.First(8, 9) == 4 && QuickLookWindow.First(2, 3) == 0, "The row is scrolled wrong.");
            Check(QuickLookWindow.Fills(1920, 1080) && !QuickLookWindow.Fills(1080, 1920) && !QuickLookWindow.Fills(1000, 1000) && !QuickLookWindow.Fills(10, 0), "The wrong pictures are cropped.");
            Check(QuickLookWindow.Position(0, 1, "4 KB") == "4 KB" && QuickLookWindow.Position(1, 5, "4 KB").EndsWith(", 4 KB", StringComparison.Ordinal), "The place in the row is written wrong.");
        });
    }
}
