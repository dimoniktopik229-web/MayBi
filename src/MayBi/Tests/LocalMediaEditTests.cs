using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PixelRect = System.Drawing.Rectangle;

namespace MayBi;

internal static class LocalMediaEditTests
{
    // The brightness of a black and white picture, one byte a pixel.
    private static byte[] Pixels(BitmapSource image)
    {
        var converted = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0); var pixels = new byte[converted.PixelWidth * converted.PixelHeight * 4];
        converted.CopyPixels(pixels, converted.PixelWidth * 4, 0); return pixels.Where((_, index) => index % 4 == 0).ToArray();
    }

    private static void SavesPart(int turn)
    {
        var folder = Directory.CreateTempSubdirectory("maybi-photo-");
        try
        {
            foreach (var (width, height) in new[] { (1000, 1000), (9000, 8000), (17000, 200) })
            {
                string path = Path.Combine(folder.FullName, width + ".png");
                // One bit per pixel; a pixel is white where its 50-pixel cells make a chessboard with a shift per row.
                static bool White(int x, int y) => (x / 50 * 3 + y / 50) % 5 < 2;
                int stride = (width + 7) / 8; var bits = new byte[stride * height];
                for (int y = 0; y < height; y++) for (int x = 0; x < width; x++) if (White(x, y)) bits[y * stride + x / 8] |= (byte)(128 >> x % 8);
                var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(width, height, 96, 96, PixelFormats.BlackWhite, null, bits, stride)));
                using (var stream = File.Create(path)) encoder.Save(stream);
                byte[] before = File.ReadAllBytes(path);
                int shownWidth = turn == 0 ? width : height, shownHeight = turn == 0 ? height : width;
                int left = shownWidth / 2 / 8 * 8, top = shownHeight / 2 / 8 * 8, wide = Math.Min(1000, shownWidth - left), high = Math.Min(1000, shownHeight - top);
                string copy = Path.Combine(folder.FullName, width + "-" + turn + ".png");
                LocalPhotoEdits.WriteCopy(path, copy, turn, new((double)left / shownWidth, (double)top / shownHeight, (double)wide / shownWidth, (double)high / shownHeight), 0, 0);
                var saved = ScreenshotImage.Open(copy);
                if (saved.PixelWidth != wide || saved.PixelHeight != high) throw new Exception($"{width} × {height}, turn {turn}: saved as {saved.PixelWidth} × {saved.PixelHeight}.");
                var pixels = Pixels(saved);
                for (int y = 0; y < high; y += 7) for (int x = 0; x < wide; x += 7)
                    if (pixels[y * wide + x] > 127 != (turn == 0 ? White(left + x, top + y) : White(top + y, height - 1 - left - x))) throw new Exception($"{width} × {height}, turn {turn}: wrong pixel at {x}, {y}.");
                if (!before.SequenceEqual(File.ReadAllBytes(path))) throw new Exception("The original changed.");
            }
            // Saving all of a 72-megapixel photo still is not possible, and the reason names its size.
            string whole = Path.Combine(folder.FullName, "whole.png");
            try { LocalPhotoEdits.WriteCopy(Path.Combine(folder.FullName, "9000.png"), whole, 0, LocalPhotoRegion.Full, 0, 0); throw new Exception("Too large a copy was written."); }
            catch (LocalPhotoEdits.SizeLimitException error) { if (!error.Message.Contains("9000 × 8000") || File.Exists(whole)) throw new Exception("The reason is not exact: " + error.Message); }
            if (LocalPhotoEdits.SizeLimit(17000, 200) != null || LocalPhotoEdits.SizeLimit(8000, 8000) != null || LocalPhotoEdits.SizeLimit(70000, 10) == null) throw new Exception("The limit belongs to the copy, not to the photo.");
        }
        finally { folder.Delete(true); }
    }

    internal static void Run(Action<string, Action> test)
    {
        test("Local media grows below the preview and restores the same bounds on collapse", () =>
        {
            var screen = new PixelRect(-1600, -900, 1600, 860);
            var normal = new PixelRect(-1450, -490, 950, 420);
            var expanded = LocalMediaDisclosure.GrowWithinWorkArea(normal, screen, 200);
            if (expanded != new PixelRect(-1450, -660, 950, 620) || !screen.Contains(expanded))
                throw new Exception("Tools did not grow into the available space above and below the window.");
            if (LocalMediaDisclosure.RestoreWithinWorkArea(expanded, screen, 200, 170, 290) != normal)
                throw new Exception("Closing tools changed the original height or position.");
            expanded.Offset(36, -32);
            normal.Offset(36, -32);
            if (LocalMediaDisclosure.RestoreWithinWorkArea(expanded, screen, 200, 170, 290) != normal)
                throw new Exception("Closing tools discarded a manual move.");
        });

        test("Local media limits the scrolled tools when the display has no room to grow", () =>
        {
            var screen = new PixelRect(0, 0, 1440, 900);
            var window = new PixelRect(200, 0, 1000, 850);
            if (LocalMediaDisclosure.GrowWithinWorkArea(window, screen, 250).Height != 900 ||
                LocalMediaDisclosure.ToolHeightLimit(460, 37) != 141 ||
                LocalMediaDisclosure.ToolHeightLimit(1400, 37) != 320)
                throw new Exception("Tools exceeded their available share of the client area.");
            if (LocalMediaDisclosure.RestoreWithinWorkArea(window, screen, 700, 0, 290).Height != 290)
                throw new Exception("Collapsing tools undid the window's minimum height.");
        });

        test("Local media manual video resizing preserves the frame aspect and dragged edge", () =>
        {
            const double aspect = 16d / 9;
            const int footer = 56;
            var horizontal = new Native.Rect { Left = 100, Right = 1060, Top = 90, Bottom = 480 };
            var resized = LocalMiniPlayerWindow.ConstrainVideoSize(horizontal, LocalMiniPlayerWindow.SizingEdge.Right, aspect, footer,
                325, 290, 1920, 1040);
            if (resized.Left != horizontal.Left || resized.Right != horizontal.Right || resized.Bottom - resized.Top != 540 + footer)
                throw new Exception("A horizontal drag did not preserve the opposite edge and 16:9 picture.");

            var corner = new Native.Rect { Left = 400, Right = 1000, Top = 300, Bottom = 700 };
            resized = LocalMiniPlayerWindow.ConstrainVideoSize(corner, LocalMiniPlayerWindow.SizingEdge.TopLeft, aspect, footer,
                325, 290, 1920, 1040);
            if (resized.Right != corner.Right || resized.Bottom != corner.Bottom ||
                Math.Abs(resized.Right - resized.Left - (resized.Bottom - resized.Top - footer) * aspect) > 2)
                throw new Exception("A corner drag lost the opposite corner or changed the picture aspect ratio.");
        });

        test("Local media photo crop survives rotation and keeps source transparency", () =>
        {
            var bitmap = BitmapSource.Create(4, 2, 96, 96, PixelFormats.Bgra32, null, new byte[]
            {
                0, 0, 100, 64, 0, 0, 120, 128, 0, 0, 130, 200, 0, 0, 140, 250,
                0, 0, 150, 65, 0, 0, 160, 129, 0, 0, 170, 201, 0, 0, 180, 251,
            }, 16);
            var crop = new LocalPhotoRegion(0, 0, .5, 1).RotateClockwise();
            var result = LocalPhotoEdits.Render(bitmap, 90, crop, 20, 0);
            if (result.PixelWidth != 2 || result.PixelHeight != 2) throw new Exception("Wrong rotated crop size.");
            byte[] pixels = new byte[16];
            result.CopyPixels(pixels, 8, 0);
            if (pixels[3] != 65 || pixels[7] != 64 || pixels[2] <= 150 || pixels[6] <= 100)
                throw new Exception("Rotation, brightness, or alpha in the output differs.");
        });

        test("Local media photo crop maps every turn back to the pixels of the file", () =>
        {
            const int width = 7, height = 5;
            foreach (int turn in new[] { 0, 90, 180, 270 })
                foreach (var crop in new[] { LocalPhotoRegion.Full, new(0, 0, .4, .3), new(.5, .2, .25, .6), new(.8, .8, .2, .2) })
                {
                    // The pixel of the file under a point of a picture turned clockwise.
                    static (int X, int Y) Under(int turn, int x, int y, int width, int height) =>
                        turn switch { 90 => (y, height - 1 - x), 180 => (width - 1 - x, height - 1 - y), 270 => (width - 1 - y, x), _ => (x, y) };
                    var shown = turn % 180 == 0 ? crop.Bounds(width, height) : crop.Bounds(height, width);
                    var part = LocalPhotoEdits.SourceBounds(crop, turn, width, height);
                    if ((turn % 180 == 0 ? (part.Width, part.Height) : (part.Height, part.Width)) != (shown.Width, shown.Height)) throw new Exception($"Turn {turn}, crop {crop}: another size.");
                    for (int y = 0; y < shown.Height; y++) for (int x = 0; x < shown.Width; x++)
                    {
                        var (px, py) = Under(turn, x, y, part.Width, part.Height);
                        if ((part.X + px, part.Y + py) != Under(turn, shown.X + x, shown.Y + y, width, height)) throw new Exception($"Turn {turn}, crop {crop}: another part of the file.");
                    }
                }
            if (LocalPhotoEdits.SourceBounds(new(0, 0, .5, .1), 90, 17000, 200) != new Int32Rect(0, 100, 1700, 100))
                throw new Exception("The turned panorama is cut in the wrong place.");
        });
        test("Local media saves a small part of a turned photo too large to save whole", () => SavesPart(90));
        test("Local media saves a small part of a photo too large to save whole", () => SavesPart(0));

        test("Local media viewport crop is composed with the current crop", () =>
        {
            var initial = new LocalPhotoRegion(.25, .125, .5, .75);
            var crop = initial.Within(new LocalPhotoRegion(.5, .5, .5, .5));
            if (crop.Bounds(1600, 800) != new Int32Rect(800, 400, 400, 300))
                throw new Exception("Second crop uses the wrong coordinate space.");
        });

        test("Local media audio queue preserves current item on reorder and chooses its successor on removal", () =>
        {
            string home = AppContext.BaseDirectory;
            string a = Path.Combine(home, "a.mp3"), b = Path.Combine(home, "b.wav"), c = Path.Combine(home, "c.m4a");
            var queue = new LocalAudioQueue(a);
            queue.Append([b, c, b, Path.Combine(home, "d.mp4")]);
            if (queue.Paths.Count != 3 || !queue.Select(1) || queue.Current != b)
                throw new Exception("Queue order, deduplication, or format filtering failed.");
            queue.Move(1, -1);
            if (queue.Index != 0 || queue.Current != b || queue.Paths[1] != a)
                throw new Exception("Moving a track changed the current item.");
            queue.Remove(0);
            if (queue.Current != a || !queue.Select(queue.Index + 1) || queue.Current != c || queue.Select(queue.Index + 1))
                throw new Exception("Removal or queue end incorrectly selected a track.");
        });

        test("Local media video trim clamps a rounded seek duration and rejects an empty range", () =>
        {
            var start = TimeSpan.FromSeconds(1);
            var duration = TimeSpan.FromSeconds(2.98);
            if (LocalVideoExport.TrimOffsets(start, TimeSpan.FromSeconds(3), duration) != (start, TimeSpan.Zero))
                throw new Exception("The end marker should clamp to the true media duration.");
            try { LocalVideoExport.TrimOffsets(start, start, duration); }
            catch (ArgumentException) { return; }
            throw new Exception("An empty export range was accepted.");
        });
    }
}
