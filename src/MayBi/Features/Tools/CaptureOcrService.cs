using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace MayBi;

internal sealed record CaptureOcrLanguage(string Tag, string Title)
{
    public override string ToString() => Title;
}
internal static class CaptureOcrService
{
    internal static CaptureOcrLanguage[] Languages() => OcrEngine.AvailableRecognizerLanguages
        .OrderBy(l => l.LanguageTag.StartsWith("ru", StringComparison.OrdinalIgnoreCase) ? 0 : l.LanguageTag.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? 1 : 2)
        .Select(l => new CaptureOcrLanguage(l.LanguageTag, l.NativeName)).ToArray();
    internal static async Task<string> CaptureAndRecognize(Rectangle area, string language, CancellationToken token)
    {
        ValidateArea(area);
        // No desktop screenshot, preview, image history or temporary image file is
        // created before confirmation. Only this bounded rectangle enters memory.
        return await Task.Run(async () =>
        {
            token.ThrowIfCancellationRequested();
            using var bitmap = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(bitmap)) graphics.CopyFromScreen(area.Location, Point.Empty, area.Size, CopyPixelOperation.SourceCopy);
            return await Recognize(bitmap, language, token);
        }, token);
    }
    internal static void ValidateArea(Rectangle area)
    {
        if (area.Width < 4 || area.Height < 4 || area.Width > 16384 || area.Height > 16384 || (long)area.Width * area.Height > 32_000_000)
            throw new InvalidOperationException("The area is too large. Select a smaller text block.");
    }
    internal static async Task<string> Recognize(Bitmap image, string language, CancellationToken token)
    {
        OcrEngine? engine = language == "auto" ? OcrEngine.TryCreateFromUserProfileLanguages() : OcrEngine.TryCreateFromLanguage(new Language(language));
        engine ??= Languages().Select(l => OcrEngine.TryCreateFromLanguage(new Language(l.Tag))).FirstOrDefault(e => e != null);
        if (engine == null) throw new InvalidOperationException("No OCR languages are installed. Add Russian or English in Windows language settings.");
        token.ThrowIfCancellationRequested();
        double scale = Math.Min(1, (double)OcrEngine.MaxImageDimension / Math.Max(image.Width, image.Height));
        using var resized = scale < 1 ? new Bitmap(image, Math.Max(1, (int)(image.Width * scale)), Math.Max(1, (int)(image.Height * scale))) : null;
        using var memory = new MemoryStream(); (resized ?? image).Save(memory, ImageFormat.Png); memory.Position = 0;
        using var stream = memory.AsRandomAccessStream();
        var decoder = await BitmapDecoder.CreateAsync(stream).AsTask(token);
        using var software = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore).AsTask(token);
        var result = await engine.RecognizeAsync(software).AsTask(token);
        return string.Join(Environment.NewLine, result.Lines.Select(l => l.Text));
    }
}
