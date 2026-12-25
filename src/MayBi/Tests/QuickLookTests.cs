using System;
using System.IO;
using System.Linq;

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
        test("Quick look keeps the current file in the visible part of the row", () =>
        {
            Check(QuickLookWindow.First(0, 9) == 0 && QuickLookWindow.First(4, 9) == 2 && QuickLookWindow.First(8, 9) == 4 && QuickLookWindow.First(2, 3) == 0, "The row is scrolled wrong.");
            Check(QuickLookWindow.Fills(1920, 1080) && !QuickLookWindow.Fills(1080, 1920) && !QuickLookWindow.Fills(1000, 1000) && !QuickLookWindow.Fills(10, 0), "The wrong pictures are cropped.");
            Check(QuickLookWindow.Position(0, 1, "4 KB") == "4 KB" && QuickLookWindow.Position(1, 5, "4 KB").EndsWith(", 4 KB", StringComparison.Ordinal), "The place in the row is written wrong.");
        });
    }
}
