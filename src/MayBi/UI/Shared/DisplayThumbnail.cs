using System.IO;
using System.Windows.Media.Imaging;
namespace MayBi;

internal static class DisplayThumbnail
{
    // BitmapImage.StreamSource can keep the encoded source and its buffers alive
    // even after OnLoad and disposing the stream. A frozen pixel copy holds only
    // the display bitmap, not the decoder, backing stream or compressed data.
    internal static BitmapSource Detach(BitmapSource source)
    {
        int stride=checked((source.PixelWidth*source.Format.BitsPerPixel+7)/8);
        var pixels=new byte[checked(stride*source.PixelHeight)];source.CopyPixels(pixels,stride,0);
        var detached=BitmapSource.Create(source.PixelWidth,source.PixelHeight,source.DpiX,source.DpiY,source.Format,source.Palette,pixels,stride);
        detached.Freeze();return detached;
    }
    // Bound the long edge: decoding a thin portrait by width can otherwise
    // upscale its height by orders of magnitude. Screen previews opt out of
    // upscaling so their pixel-density gate can inspect the native dimensions.
    // Original Copy/Save never uses this helper.
    internal static BitmapSource Decode(Stream stream,int pixels,bool allowUpscale=true)
    {
        long start=stream.Position;
        var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
        int width=decoder.Frames[0].PixelWidth,height=decoder.Frames[0].PixelHeight;
        bool portrait=height>width;
        bool resize=allowUpscale||System.Math.Max(width,height)>pixels;
        stream.Position=start;
        var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
        if(resize){if(portrait)image.DecodePixelHeight=pixels;else image.DecodePixelWidth=pixels;}
        image.StreamSource=stream;image.EndInit();return Detach(image);
    }
}
