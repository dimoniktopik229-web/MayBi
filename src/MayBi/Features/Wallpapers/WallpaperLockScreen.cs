using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Windows.Media.Editing;
using Windows.Storage;
using Windows.Storage.Streams;
using WindowsLockScreen=Windows.System.UserProfile.LockScreen;

namespace MayBi;

internal enum WallpaperLockScreenSourceKind { Image, GifFrame, VideoFrame }
internal sealed record WallpaperLockScreenSource(string Path,WallpaperLockScreenSourceKind Kind);

internal static class WallpaperLockScreen
{
    internal static WallpaperLockScreenSource? Source(WallpaperEntry? entry)
    {
        if(entry==null)return null;
        if(entry.Kind=="Image"&&WallpaperLibraryService.Kind(entry.Path)=="Image"&&File.Exists(entry.Path))
            return new(entry.Path,WallpaperLockScreenSourceKind.Image);
        if(entry.Kind=="Video"&&WallpaperLibraryService.Kind(entry.Path)=="Video"&&File.Exists(entry.Path))
            return new(entry.Path,WallpaperLockScreenSourceKind.VideoFrame);
        if(!WallpaperLibraryService.HasCover(entry))return null;
        return new(entry.PreviewPath,WallpaperLibraryService.IsAnimatedCover(entry.PreviewPath)?WallpaperLockScreenSourceKind.GifFrame:WallpaperLockScreenSourceKind.Image);
    }

    internal static async Task ApplyAsync(WallpaperLockScreenSource source,CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if(source.Kind==WallpaperLockScreenSourceKind.Image)
        {
            var file=await StorageFile.GetFileFromPathAsync(Path.GetFullPath(source.Path)).AsTask(cancellation);
            cancellation.ThrowIfCancellationRequested();
            await WindowsLockScreen.SetImageFileAsync(file);
            return;
        }

        using var frame=source.Kind==WallpaperLockScreenSourceKind.VideoFrame
            ? await VideoFrameAsync(source.Path,cancellation)
            : await Task.Run(()=>GifFrame(source.Path),cancellation);
        using var random=frame.AsRandomAccessStream();
        cancellation.ThrowIfCancellationRequested();
        await WindowsLockScreen.SetImageStreamAsync(random);
    }

    // Live lock screen: the frame the person was just looking at becomes the
    // Windows lock screen picture, so locking does not visibly change the scene.
    internal static async Task ApplyFrameAsync(BitmapSource frame,CancellationToken cancellation)
    {
        using var output=new MemoryStream();
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(frame));encoder.Save(output);output.Position=0;
        using var random=output.AsRandomAccessStream();
        cancellation.ThrowIfCancellationRequested();
        await WindowsLockScreen.SetImageStreamAsync(random);
    }

    internal static async Task ApplyVideoFrameAsync(string path,TimeSpan position,CancellationToken cancellation)
    {
        using var frame=await VideoFrameAsync(path,cancellation,position,2560,1440);
        using var random=frame.AsRandomAccessStream();
        cancellation.ThrowIfCancellationRequested();
        await WindowsLockScreen.SetImageStreamAsync(random);
    }

    internal static async Task<MemoryStream> VideoFrameAsync(string path,CancellationToken cancellation,TimeSpan? position=null,int width=1920,int height=1080)
    {
        var file=await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path)).AsTask(cancellation).ConfigureAwait(false);
        var clip=await MediaClip.CreateFromFileAsync(file).AsTask(cancellation).ConfigureAwait(false);
        var composition=new MediaComposition();composition.Clips.Add(clip);
        try
        {
            long duration=Math.Max(0,clip.OriginalDuration.Ticks-1);
            var offset=position is {} at?TimeSpan.FromTicks(duration==0?0:at.Ticks%duration):TimeSpan.FromTicks(Math.Min(TimeSpan.TicksPerSecond,clip.OriginalDuration.Ticks/2));
            using var thumbnail=await composition.GetThumbnailAsync(offset,width,height,VideoFramePrecision.NearestFrame).AsTask(cancellation).ConfigureAwait(false);
            using var stream=thumbnail.AsStreamForRead();
            return EncodeFirstFrame(stream);
        }
        finally{composition.Clips.Clear();}
    }

    private static MemoryStream GifFrame(string path)
    {
        using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(input.Length>32*1024*1024)throw InvalidFrame();
        return EncodeFirstFrame(input);
    }

    private static MemoryStream EncodeFirstFrame(Stream stream)
    {
        var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.OnDemand);
        if(decoder.Frames.Count==0)throw InvalidFrame();
        var frame=decoder.Frames[0];
        if(frame.PixelWidth<1||frame.PixelHeight<1||(long)frame.PixelWidth*frame.PixelHeight>40000000)throw InvalidFrame();
        var output=new MemoryStream();
        try
        {
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(frame));encoder.Save(output);
            output.Position=0;return output;
        }
        catch{output.Dispose();throw;}
    }

    private static InvalidDataException InvalidFrame()=>new(Localization.Text("Windows could not prepare a still frame for the lock screen."));
}
