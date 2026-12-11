using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Editing;
using Windows.Storage;
using Windows.Storage.Streams;
using WindowsLockScreen=Windows.System.UserProfile.LockScreen;

namespace MayBi;

internal enum WallpaperLockScreenSourceKind { Image, GifFrame, VideoFrame, SceneFrame }
internal sealed record WallpaperLockScreenSource(string Path,WallpaperLockScreenSourceKind Kind);
internal sealed record LockScreenAppearance(string Placement,double Brightness,double Blur)
{
    internal static readonly LockScreenAppearance Default=new("Fill",1,0);
    internal Stretch ImageStretch=>Placement switch{"Fit"=>Stretch.Uniform,"Stretch"=>Stretch.Fill,_=>Stretch.UniformToFill};
}

internal static class WallpaperLockScreen
{
    private static readonly SemaphoreSlim VideoDecoders=new(2);
    private static readonly SemaphoreSlim SceneCaptures=new(1);

    internal static WallpaperLockScreenSource? Source(WallpaperEntry? entry,string? scenePackagePath=null)
    {
        if(entry==null)return null;
        if(entry.Kind=="Image"&&WallpaperLibraryService.Kind(entry.Path)=="Image"&&File.Exists(entry.Path))
            return new(entry.Path,WallpaperLockScreenSourceKind.Image);
        if(entry.Kind=="Video"&&WallpaperLibraryService.Kind(entry.Path)=="Video"&&File.Exists(entry.Path))
            return new(entry.Path,WallpaperLockScreenSourceKind.VideoFrame);
        if(entry.Kind=="Engine")
        {
            string package=scenePackagePath??WallpaperLibraryService.PackagePath(entry);
            if(package.Length>0)return new(package,WallpaperLockScreenSourceKind.SceneFrame);
        }
        if(!WallpaperLibraryService.HasCover(entry))return null;
        return new(entry.PreviewPath,WallpaperLibraryService.IsAnimatedCover(entry.PreviewPath)?WallpaperLockScreenSourceKind.GifFrame:WallpaperLockScreenSourceKind.Image);
    }

    internal static async Task<byte[]> PrepareAsync(WallpaperLockScreenSource source,double position,CancellationToken cancellation,
        string sceneExecutable="",string sceneAssets="",IReadOnlyDictionary<string,JsonElement>? properties=null,
        int displayWidth=1920,int displayHeight=1080)
    {
        var size=DisplayFrameSize(displayWidth,displayHeight);
        if(source.Kind==WallpaperLockScreenSourceKind.SceneFrame)
            return await Task.Run(()=>SceneFrameAsync(source.Path,sceneExecutable,sceneAssets,properties,size,cancellation),cancellation)
                .ConfigureAwait(false);
        if(source.Kind==WallpaperLockScreenSourceKind.VideoFrame)
            return await VideoFrameAsync(source.Path,position,cancellation,Math.Max(size.Width,size.Height)).ConfigureAwait(false);
        return await Task.Run(()=>
        {
            cancellation.ThrowIfCancellationRequested();
            using var input=new FileStream(source.Path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(input.Length>64*1024*1024)throw InvalidFrame();
            return EncodeFirstFrame(input);
        },cancellation).ConfigureAwait(false);
    }

    internal static async Task ApplyAsync(byte[] png,CancellationToken cancellation)
    {
        using var frame=new MemoryStream(png,writable:false);
        using var random=frame.AsRandomAccessStream();
        cancellation.ThrowIfCancellationRequested();
        await WindowsLockScreen.SetImageStreamAsync(random);
    }

    internal static async Task<byte[]> ReadCurrentAsync(CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        using var image=WindowsLockScreen.GetImageStream();
        if(image.Size==0||image.Size>64*1024*1024)throw InvalidFrame();
        using var source=image.AsStreamForRead();
        using var output=new MemoryStream((int)image.Size);
        await source.CopyToAsync(output,cancellation).ConfigureAwait(false);
        return output.ToArray();
    }

    internal static Task<byte[]> ComposeAsync(byte[] png,LockScreenAppearance appearance,int displayWidth,int displayHeight,CancellationToken cancellation)
    {
        var completion=new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        // WPF effects and render targets need an STA. Only compose on Apply so
        // moving the preview sliders never repeats the full-resolution encode.
        var worker=new Thread(()=>
        {
            try
            {
                cancellation.ThrowIfCancellationRequested();
                var size=DisplayFrameSize(displayWidth,displayHeight);
                int width=size.Width,height=size.Height;
                var decoded=DecodePreview(png);
                if(appearance==LockScreenAppearance.Default&&Math.Abs((double)decoded.PixelWidth/decoded.PixelHeight-(double)width/height)<.002)
                {
                    // Preserve a full-quality source when it already fits this screen.
                    completion.TrySetResult(png);
                    return;
                }
                var image=new Image{Source=decoded,Stretch=appearance.ImageStretch,SnapsToDevicePixels=true};
                RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
                WallpaperAppearance.Configure(image,appearance.Brightness,appearance.Blur);
                var root=new Border{Width=width,Height=height,Background=Brushes.Black,Child=image,ClipToBounds=true};
                root.Measure(new Size(width,height));
                root.Arrange(new Rect(0,0,width,height));
                root.UpdateLayout();
                var output=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                output.Render(root);
                var imageBytes=EncodePng(output);
                cancellation.ThrowIfCancellationRequested();
                completion.TrySetResult(imageBytes);
            }
            catch(OperationCanceledException){completion.TrySetCanceled(cancellation);}
            catch(Exception error){completion.TrySetException(error);}
        }){IsBackground=true,Name="MayBi lock screen image"};
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        return completion.Task;
    }

    internal static async Task PlayScenePreviewAsync(string executable, string package, string assets,
        IReadOnlyDictionary<string, JsonElement>? properties, int displayWidth, int displayHeight,
        Func<byte[], int, int, Task> present, CancellationToken token, bool displayResolution=false)
    {
        var options=WallpaperRenderOptions.Create("High",15,displayWidth,displayHeight,displayResolution?"Display":"720");
        int width=Math.Max(16,options.Width),height=Math.Max(16,options.Height);
        // Await each presentation. At most one frame is in flight even when
        // settings are busy or the UI dispatcher misses a frame.
        await Task.Run(async () =>
        {
            var pixels = new byte[width * height * 4];
            using var renderer = new WorkshopSceneFrames(executable, package, assets, width, height, 15, properties);
            while (!token.IsCancellationRequested)
            {
                await renderer.ReadAsync(pixels, TimeSpan.FromSeconds(20), token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                await present(pixels, width, height).ConfigureAwait(false);
            }
        }, token).ConfigureAwait(false);
    }

    internal static BitmapSource DecodePreview(byte[] image,int width=0)
    {
        using var stream=new MemoryStream(image,writable:false);
        var bitmap=new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption=BitmapCacheOption.OnLoad;
        if(width>0)bitmap.DecodePixelWidth=width;
        bitmap.StreamSource=stream;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    private static WallpaperRenderOptions DisplayFrameSize(int width,int height)=>
        WallpaperRenderOptions.Create("High",30,width,height,"Display");

    private static async Task<byte[]> SceneFrameAsync(string package,string executable,string assets,
        IReadOnlyDictionary<string,JsonElement>? properties,WallpaperRenderOptions size,CancellationToken cancellation)
    {
        if(!File.Exists(executable))
            throw new FileNotFoundException(Localization.Text("Choose MayBi.SceneHost.exe first."));
        if(assets.Length>0&&!Directory.Exists(assets))
            throw new DirectoryNotFoundException(Localization.Text("The scene assets folder was not found."));
        if(!File.Exists(package))
            throw new FileNotFoundException(Localization.Text("Wallpaper file was not found."),package);
        // The native renderer has a 16-pixel minimum on both axes.
        int width=Math.Max(16,size.Width),height=Math.Max(16,size.Height),stride=width*4;
        await SceneCaptures.WaitAsync(cancellation).ConfigureAwait(false);
        try
        {
            cancellation.ThrowIfCancellationRequested();
            var frame=new byte[stride*height];
            using(var renderer=new WorkshopSceneFrames(executable,package,assets,width,height,size.Fps,properties))
                await renderer.ReadAsync(frame,TimeSpan.FromSeconds(45),cancellation).ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
            // Scene backgrounds are opaque. Ignore the engine's scratch alpha
            // channel so Windows and the preview use the same rendered colours.
            var bitmap=BitmapSource.Create(width,height,96,96,PixelFormats.Bgr32,null,frame,stride);
            var png=EncodePng(bitmap);
            cancellation.ThrowIfCancellationRequested();
            return png;
        }
        finally{SceneCaptures.Release();}
    }

    internal static async Task<BitmapSource?> VideoPreviewAsync(string path,int limit,CancellationToken cancellation)
    {
        try
        {
            var png=await VideoFrameAsync(path,.25,cancellation,limit).ConfigureAwait(false);
            // A BitmapFrame can retain a decoder owned by this worker even
            // after Freeze. An eagerly loaded BitmapImage can cross to the UI.
            return DecodePreview(png);
        }
        catch(Exception ex)when(ex is IOException or ArgumentException or InvalidOperationException or NotSupportedException or
            UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            return null;
        }
    }

    private static async Task<byte[]> VideoFrameAsync(string path,double position,CancellationToken cancellation,int limit=1920)
    {
        await VideoDecoders.WaitAsync(cancellation).ConfigureAwait(false);
        try{return await DecodeVideoFrameAsync(path,position,limit,cancellation).ConfigureAwait(false);}
        finally{VideoDecoders.Release();}
    }

    private static async Task<byte[]> DecodeVideoFrameAsync(string path,double position,int limit,CancellationToken cancellation)
    {
        var file=await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path)).AsTask(cancellation).ConfigureAwait(false);
        var clip=await MediaClip.CreateFromFileAsync(file).AsTask(cancellation).ConfigureAwait(false);
        var composition=new MediaComposition();composition.Clips.Add(clip);
        try
        {
            var duration=clip.OriginalDuration.Ticks;
            var offset=TimeSpan.FromTicks(Math.Min(Math.Max(0,duration-1),(long)(duration*Math.Clamp(position,0,1))));
            var video=clip.GetVideoEncodingProperties();
            int width=limit,height=limit;
            if(video.Width>0&&video.Height>0)
            {
                double scale=Math.Min(1,limit/(double)Math.Max(video.Width,video.Height));
                var size=DisplayFrameSize((int)Math.Round(video.Width*scale),(int)Math.Round(video.Height*scale));
                width=size.Width;
                height=size.Height;
            }
            using var thumbnail=await composition.GetThumbnailAsync(offset,width,height,VideoFramePrecision.NearestFrame).AsTask(cancellation).ConfigureAwait(false);
            using var stream=thumbnail.AsStreamForRead();
            return EncodeFirstFrame(stream);
        }
        finally{composition.Clips.Clear();}
    }

    private static byte[] EncodeFirstFrame(Stream stream)
    {
        var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.OnDemand);
        if(decoder.Frames.Count==0)throw InvalidFrame();
        BitmapSource frame=decoder.Frames[0];
        if(frame.PixelWidth<1||frame.PixelHeight<1||(long)frame.PixelWidth*frame.PixelHeight>40000000)throw InvalidFrame();
        int largestSide=Math.Max(frame.PixelWidth,frame.PixelHeight);
        if(largestSide>WallpaperRenderOptions.MaxFrameSide)
        {
            double scale=WallpaperRenderOptions.MaxFrameSide/(double)largestSide;
            frame=new TransformedBitmap(frame,new ScaleTransform(scale,scale));
        }
        return EncodePng(frame);
    }

    private static byte[] EncodePng(BitmapSource frame)
    {
        using var output=new MemoryStream();
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(frame));
        encoder.Save(output);
        return output.ToArray();
    }

    private static InvalidDataException InvalidFrame()=>new(Localization.Text("Windows could not prepare a still frame for the lock screen."));
}
