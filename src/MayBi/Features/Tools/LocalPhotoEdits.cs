using System;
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
    internal static void WriteCopy(string source, string destination, int rotation, LocalPhotoRegion crop, double brightness, double contrast)
    {
        var original = ScreenshotImage.Open(source);
        ScreenshotImage.Save(Render(original, rotation, crop, brightness, contrast), destination, overwrite: false);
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
