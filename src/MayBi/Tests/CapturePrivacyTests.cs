using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class CapturePrivacyTests
{
    internal static void Run(Action<string, Action> test)
    {
        test("Redaction removes covered source pixels before resizing and persists opaque coverage in the PNG copy", () =>
        {
            const int size = 28;
            var region = new Int32Rect(9, 7, 11, 13);
            var crop = new Int32Rect(3, 4, 22, 21);
            var dark = Color.FromRgb(24, 30, 38);
            BitmapSource Source(byte secret)
            {
                var pixels = new byte[size * size * 4];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int i = (y * size + x) * 4;
                    pixels[i] = pixels[i + 1] = pixels[i + 2] = x >= 9 && x < 20 && y >= 7 && y < 20 ? secret : (byte)120;
                    pixels[i + 3] = 255;
                }
                return BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, pixels, size * 4);
            }
            var left = Source(7);
            var right = Source(250);
            ScreenshotRedaction[] masks = [new(region, dark)];
            byte[] Pixels(BitmapSource bitmap)
            {
                var converted = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
                var bytes = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
                converted.CopyPixels(bytes, bitmap.PixelWidth * 4, 0);
                return bytes;
            }
            var before = Pixels(left);
            var result = ScreenshotImage.Render(left, crop, 15, 13, [], masks);
            var alternate = ScreenshotImage.Render(right, crop, 15, 13, [], masks);
            if (!Pixels(result).SequenceEqual(Pixels(alternate))) throw new Exception("A covered source value leaked through resized output edges.");
            if (!before.SequenceEqual(Pixels(left))) throw new Exception("Redaction mutated the original image.");

            string path = Path.Combine(Path.GetTempPath(), "MayBi-redaction-test-" + Guid.NewGuid().ToString("N") + ".png");
            try
            {
                ScreenshotImage.Save(result, path, overwrite: false);
                byte[] exported = Pixels(ScreenshotImage.Open(path));
                int center = (6 * 15 + 8) * 4;
                if (!exported.AsSpan(center, 4).SequenceEqual(new byte[] { 38, 30, 24, 255 })) throw new Exception("Exported coverage is not an opaque replacement.");
                try { ScreenshotImage.Save(right, path, overwrite: false); throw new Exception("Save-copy overwrote an existing image."); }
                catch (IOException) { }
                if (!exported.SequenceEqual(Pixels(ScreenshotImage.Open(path)))) throw new Exception("Save-copy altered the existing file.");
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        });
        test("Local QR preserves Cyrillic and Unicode, honors size, and decodes only its selected image", () =>
        {
            const string content = "МайБи · пример 🧭\nСтрока 2";
            var small = CaptureQr.Create(content, 4);
            var large = CaptureQr.Create(content, 8);
            if (small.PixelWidth < 100 || large.PixelWidth != small.PixelWidth * 2 || CaptureQr.Read(large) != content)
                throw new Exception("QR creation/readback lost the content or requested size.");
            var blank = BitmapSource.Create(32, 32, 96, 96, PixelFormats.Gray8, null, Enumerable.Repeat((byte)255, 32 * 32).ToArray(), 32);
            if (CaptureQr.Read(blank) != null) throw new Exception("A blank image produced a fabricated QR result.");
        });
        test("QR result offers opening only for explicit HTTP or HTTPS links", () =>
        {
            if (CaptureQr.WebLink("https://example.test/maybi")?.Host != "example.test") throw new Exception("Valid QR web link is unavailable.");
            foreach (string unsafeText in new[] { "file:///C:/test", "ms-settings:privacy", "javascript:alert(1)", "https://demo@example.test/", "https://example.test/\nother", "https:\\example.test" })
                if (CaptureQr.WebLink(unsafeText) != null) throw new Exception("An unsupported QR action was exposed.");
        });
    }
}
