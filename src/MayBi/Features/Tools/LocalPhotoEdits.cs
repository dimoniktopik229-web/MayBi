using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal readonly record struct LocalPhotoRegion(double X, double Y, double Width, double Height)
{
    internal static LocalPhotoRegion Full => new(0, 0, 1, 1);

    internal LocalPhotoRegion RotateClockwise() => new(1 - (Y + Height), X, Height, Width);

    internal LocalPhotoRegion Within(LocalPhotoRegion selection) => new(
        X + selection.X * Width, Y + selection.Y * Height, Width * selection.Width, Height * selection.Height);

    internal Int32Rect Bounds(int width, int height) => ScreenshotImage.CropBounds(
        new Point(Math.Round(X * width), Math.Round(Y * height)),
        new Point(Math.Round((X + Width) * width), Math.Round((Y + Height) * height)), width, height);
}

internal static class LocalPhotoEdits
{
    // What one saved copy may hold. The photo it is cut from may be larger: only the kept part is decoded.
    // 65,535 pixels on a side is the most a JPEG can store.
    private const int MaximumSide = 65535;
    private const long MaximumPixels = 64_000_000;
    internal sealed class SizeLimitException(string message) : Exception(message);

    // Null when the size can be saved, otherwise the reason to show.
    internal static string? SizeLimit(int width, int height) => width <= MaximumSide && height <= MaximumSide && (long)width * height <= MaximumPixels ? null
        : Localization.Format("The selected part is {0} × {1}. A copy can hold up to 64 megapixels and 65,535 pixels on a side. Select a smaller part.", width, height);

    internal static void WriteCopy(string source, string destination, int rotation, LocalPhotoRegion crop, double brightness, double contrast)
    {
        var part = ReadPart(source, (width, height) => SourceBounds(crop, rotation, width, height));
        ScreenshotImage.Save(Render(part, rotation, LocalPhotoRegion.Full, brightness, contrast), destination, overwrite: false);
    }

    // The pixels of the file that a crop chosen on the rotated photo keeps.
    internal static Int32Rect SourceBounds(LocalPhotoRegion crop, int rotation, int width, int height)
    {
        int turn = (rotation % 360 + 360) % 360;
        var kept = turn is 90 or 270 ? crop.Bounds(height, width) : crop.Bounds(width, height);
        return turn switch
        {
            90 => new(kept.Y, height - kept.X - kept.Width, kept.Height, kept.Width),
            180 => new(width - kept.X - kept.Width, height - kept.Y - kept.Height, kept.Width, kept.Height),
            270 => new(width - kept.Y - kept.Height, kept.X, kept.Height, kept.Width),
            _ => kept
        };
    }

    // The frame stays undecoded, and the copy asks the decoder for the rows and columns of the part alone.
    private static BitmapSource ReadPart(string path, Func<int, int, Int32Rect> choose)
    {
        using var stream = File.OpenRead(path);
        var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat | BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
        var part = choose(frame.PixelWidth, frame.PixelHeight);
        if (SizeLimit(part.Width, part.Height) is { } reason) throw new SizeLimitException(reason);
        var detached = new WriteableBitmap(part.Width == frame.PixelWidth && part.Height == frame.PixelHeight ? frame : new CroppedBitmap(frame, part));
        detached.Freeze();
        return detached;
    }

    internal static BitmapSource Render(BitmapSource source, int rotation, LocalPhotoRegion crop, double brightness, double contrast)
    {
        BitmapSource image = rotation == 0 ? source : new TransformedBitmap(source, new RotateTransform(rotation));
        if (crop != LocalPhotoRegion.Full) image = new CroppedBitmap(image, crop.Bounds(image.PixelWidth, image.PixelHeight));
        if (brightness != 0 || contrast != 0)
        {
            var converted = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
            int stride = checked(converted.PixelWidth * 4);
            var pixels = new byte[checked(stride * converted.PixelHeight)];
            converted.CopyPixels(pixels, stride, 0);

            double offset = Math.Clamp(brightness, -100, 100) * 2.55;
            double factor = Math.Pow(2, Math.Clamp(contrast, -100, 100) / 50);
            Span<byte> levels = stackalloc byte[256];
            for (int i = 0; i < levels.Length; i++)
                levels[i] = (byte)Math.Clamp(Math.Round((i - 127.5) * factor + 127.5 + offset), 0, 255);
            for (int i = 0; i < pixels.Length; i += 4)
            {
                pixels[i] = levels[pixels[i]];
                pixels[i + 1] = levels[pixels[i + 1]];
                pixels[i + 2] = levels[pixels[i + 2]];
            }
            image = BitmapSource.Create(converted.PixelWidth, converted.PixelHeight, converted.DpiX, converted.DpiY,
                PixelFormats.Bgra32, null, pixels, stride);
        }
        if (!image.IsFrozen) image.Freeze();
        return image;
    }
}
