using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Drawing = System.Drawing;

namespace MayBi;

// One selected preview owns one decoder or scene pipe. It never changes a
// desktop assignment, subscribes to Workshop, or opens a project as a program.
internal sealed class WallpaperInlinePreview : IDisposable
{
    private readonly Action<ImageSource> present;
    private readonly Action<Exception> failed;
    private readonly Dispatcher dispatcher;
    private readonly DispatcherTimer timer;
    private CancellationTokenSource? request;
    private MediaPlayer? video;
    private VideoDrawing? videoDrawing;
    private WallpaperPreviewFrames? animation;
    private int frame;
    internal bool Playing => request != null || video != null || timer.IsEnabled;

    internal WallpaperInlinePreview(Action<ImageSource> present, Action<Exception> failed)
    {
        this.present=present;this.failed=failed;dispatcher=Dispatcher.CurrentDispatcher;
        timer=new DispatcherTimer(DispatcherPriority.Background,dispatcher);
        timer.Tick+=(_,_)=>
        {
            if(animation==null)return;
            frame=(frame+1)%animation.Frames.Length;
            present(animation.Frames[frame]);timer.Interval=animation.Delays[frame];
        };
    }

    internal async Task<bool> ShowImageAsync(byte[] bytes,CancellationToken token,bool animate=true)
    {
        Stop();
        using var loading=CancellationTokenSource.CreateLinkedTokenSource(token);request=loading;
        try
        {
            var decoded=await Task.Run(()=>WallpaperPreviewFrames.Decode(bytes,loading.Token,animate),loading.Token);
            if(!ReferenceEquals(request,loading)||loading.IsCancellationRequested)return false;
            present(decoded.Frames[0]);
            if(animate&&decoded.Frames.Length>1)
            {
                animation=decoded;frame=0;timer.Interval=decoded.Delays[0];timer.Start();
            }
            return timer.IsEnabled;
        }
        finally{if(ReferenceEquals(request,loading))request=null;}
    }

    internal void PlayVideo(string path,double speed=1)
    {
        Stop();
        if(!Path.IsPathFullyQualified(path)||!File.Exists(path)||WallpaperLibraryService.Kind(path)!="Video")
            throw new InvalidDataException("Choose a supported installed video preview.");
        var player=new MediaPlayer{IsMuted=true,Volume=0,SpeedRatio=WallpaperRenderOptions.Speed(speed)};
        video=player;var drawing=new VideoDrawing{Player=player,Rect=new(0,0,16,9)};videoDrawing=drawing;
        player.MediaOpened+=(_,_)=>
        {
            if(video!=player)return;
            drawing.Rect=new(0,0,Math.Max(1,player.NaturalVideoWidth),Math.Max(1,player.NaturalVideoHeight));
            present(new DrawingImage(drawing));player.Play();
        };
        player.MediaEnded+=(_,_)=>{if(video==player){player.Position=TimeSpan.Zero;player.Play();}};
        player.MediaFailed+=(_,e)=>{if(video==player){Stop();failed(e.ErrorException??new InvalidDataException("Windows could not decode this video."));}};
        try{player.Open(new Uri(Path.GetFullPath(path)));player.Play();}catch{Stop();throw;}
    }

    internal void SetSpeed(double speed){if(video!=null)video.SpeedRatio=WallpaperRenderOptions.Speed(speed);}

    // Calling this method requires a prior explicit scene-play or preview action.
    internal async Task PlaySceneAsync(string executable,string package,string assets,
        IReadOnlyDictionary<string,JsonElement>? properties,int width,int height,CancellationToken token,bool displayResolution=false)
    {
        Stop();
        using var loading=CancellationTokenSource.CreateLinkedTokenSource(token);request=loading;
        WriteableBitmap? bitmap=null;
        try
        {
            await WallpaperLockScreen.PlayScenePreviewAsync(executable,package,assets,properties,width,height,
                (pixels,w,h)=>dispatcher.InvokeAsync(()=>
                {
                    if(loading.IsCancellationRequested||!ReferenceEquals(request,loading))return;
                    if(bitmap==null){bitmap=new(w,h,96,96,PixelFormats.Bgr32,null);present(bitmap);}
                    bitmap.WritePixels(new Int32Rect(0,0,w,h),pixels,w*4,0);
                },DispatcherPriority.Background,loading.Token).Task,loading.Token,displayResolution);
        }
        catch(OperationCanceledException)when(loading.IsCancellationRequested){}
        catch(Exception error){if(!loading.IsCancellationRequested&&ReferenceEquals(request,loading))failed(error);}
        finally{if(ReferenceEquals(request,loading))request=null;}
    }

    internal void Stop()
    {
        request?.Cancel();request=null;timer.Stop();animation=null;frame=0;
        var closing=video;video=null;
        if(videoDrawing!=null)videoDrawing.Player=null;
        videoDrawing=null;closing?.Close();
    }
    public void Dispose()=>Stop();
}

internal sealed record WallpaperPreviewFrames(BitmapSource[] Frames,TimeSpan[] Delays)
{
    internal const int MaximumBytes=8*1024*1024,MaximumDecodedBytes=24*1024*1024,MaximumFrames=240;
    internal static bool CanAnimateGif(BitmapDecoder decoder,long bytes)=>
        bytes<=MaximumBytes&&decoder is GifBitmapDecoder&&decoder.Frames.Count is >1 and <=MaximumFrames;

    internal static async Task<byte[]> ReadGifAsync(string path,CancellationToken token)
    {
        await using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,8192,true);
        if(input.Length is <1 or >MaximumBytes)throw new InvalidDataException("Wallpaper preview exceeded its size limit.");
        var bytes=new byte[(int)input.Length];
        await input.ReadExactlyAsync(bytes,token);
        return bytes;
    }

    internal static string MotionPath(WallpaperEntry entry)
    {
        if(entry.Kind=="Video"&&WallpaperLibraryService.Kind(entry.Path)=="Video"&&File.Exists(entry.Path))return entry.Path;
        string path=entry.PreviewPath;
        try{return WallpaperLibraryService.IsAnimatedCover(path)&&new FileInfo(path).Length<=MaximumBytes?path:"";}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){return "";}
    }

    internal static WallpaperPreviewFrames Decode(byte[] bytes,CancellationToken token=default,bool animate=true)
    {
        if(bytes.Length==0||bytes.Length>MaximumBytes)throw new InvalidDataException("Wallpaper preview exceeded its size limit.");
        token.ThrowIfCancellationRequested();
        using var input=new MemoryStream(bytes,false);
        bool gif=bytes.Length>=6&&bytes[0]=='G'&&bytes[1]=='I'&&bytes[2]=='F';
        if(!gif)
        {
            var metadata=BitmapDecoder.Create(input,BitmapCreateOptions.DelayCreation,BitmapCacheOption.OnDemand);
            var frame=metadata.Frames[0];
            if(frame.PixelWidth<1||frame.PixelHeight<1||(long)frame.PixelWidth*frame.PixelHeight>16_000_000)
                throw new InvalidDataException("Unsupported wallpaper preview dimensions.");
            input.Position=0;var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
            if(frame.PixelWidth>=frame.PixelHeight)bitmap.DecodePixelWidth=Math.Min(frame.PixelWidth,1080);
            else bitmap.DecodePixelHeight=Math.Min(frame.PixelHeight,1080);
            bitmap.StreamSource=input;bitmap.EndInit();bitmap.Freeze();return new([bitmap],[TimeSpan.FromSeconds(1)]);
        }
        if(bytes.Length<10||(long)BitConverter.ToUInt16(bytes,6)*BitConverter.ToUInt16(bytes,8)>16_000_000)
            throw new InvalidDataException("Unsupported animated wallpaper preview dimensions.");
        using var source=Drawing.Image.FromStream(input,false,true);
        int count=source.GetFrameCount(Drawing.Imaging.FrameDimension.Time);
        if(count<1||count>MaximumFrames||source.Width<1||source.Height<1||(long)source.Width*source.Height>16_000_000)
            throw new InvalidDataException("Unsupported animated wallpaper preview dimensions or frame count.");
        if(!animate)count=1;
        double scale=Math.Min(1,Math.Min(640d/Math.Max(source.Width,source.Height),
            Math.Sqrt(MaximumDecodedBytes/((double)count*4*source.Width*source.Height))));
        int width=Math.Max(1,(int)(source.Width*scale)),height=Math.Max(1,(int)(source.Height*scale));
        byte[]? delays=null;
        try{delays=source.GetPropertyItem(0x5100)?.Value;}catch(ArgumentException){}
        var frames=new BitmapSource[count];var durations=new TimeSpan[count];var pixels=new byte[width*height*4];
        using var canvas=new Drawing.Bitmap(width,height,Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using var graphics=Drawing.Graphics.FromImage(canvas);
        graphics.CompositingMode=Drawing.Drawing2D.CompositingMode.SourceCopy;
        for(int i=0;i<count;i++)
        {
            token.ThrowIfCancellationRequested();source.SelectActiveFrame(Drawing.Imaging.FrameDimension.Time,i);
            graphics.DrawImage(source,new Drawing.Rectangle(0,0,width,height));graphics.Flush();
            var data=canvas.LockBits(new Drawing.Rectangle(0,0,width,height),Drawing.Imaging.ImageLockMode.ReadOnly,Drawing.Imaging.PixelFormat.Format32bppPArgb);
            try{for(int row=0;row<height;row++)Marshal.Copy(data.Scan0+row*data.Stride,pixels,row*width*4,width*4);}
            finally{canvas.UnlockBits(data);}
            frames[i]=BitmapSource.Create(width,height,96,96,PixelFormats.Pbgra32,null,pixels,width*4);frames[i].Freeze();
            uint delay=delays!=null&&delays.Length>=(i+1)*4?BitConverter.ToUInt32(delays,i*4):10;
            durations[i]=TimeSpan.FromMilliseconds(Math.Clamp((double)delay*10,30,10000));
        }
        return new(frames,durations);
    }
}
