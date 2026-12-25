using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace MayBi;

// Turns the frames of a running recording into a GIF while it is being made, so the finished file is
// there at once after "Stop". A frame that comes while the last ones are still being written is left out:
// the picture before it stays longer and the GIF keeps the real pace.
internal sealed class GifRecording:IDisposable
{
    private readonly record struct Frame(byte[] Pixels,TimeSpan At);
    private readonly BlockingCollection<Frame> frames=new(3);
    private readonly ConcurrentBag<byte[]> spare=new();
    private readonly Task work;
    // The size of the first frame; the recorder decides it.
    private int width,height;
    private readonly TimeSpan step;
    private TimeSpan next;
    private TimeSpan? end;
    internal string WritingPath {get;}
    internal int Written {get;private set;}

    internal GifRecording(string path,int fps)
    {
        step=TimeSpan.FromSeconds(1d/fps);WritingPath=path;
        var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read,1<<16);
        work=Task.Factory.StartNew(()=>Write(file),TaskCreationOptions.LongRunning);
    }
    // Called from the capture thread. The memory belongs to the recorder and is copied before returning.
    internal void Add(IntPtr data,int stride,int frameWidth,int frameHeight,TimeSpan at)
    {
        if(data==IntPtr.Zero||frameWidth<1||frameHeight<1||stride<frameWidth*4||frames.IsAddingCompleted)return;
        if(width==0){width=frameWidth;height=frameHeight;}
        else if(frameWidth!=width||frameHeight!=height)return;
        // Half a step of tolerance: the recorder's own clock is not exact.
        if(at<next-step/2)return;
        next=at+step;
        if(!spare.TryTake(out var pixels))pixels=new byte[width*height*4];
        if(stride==width*4)Marshal.Copy(data,pixels,0,pixels.Length);
        else for(int y=0;y<height;y++)Marshal.Copy(data+y*stride,pixels,y*width*4,width*4);
        try{if(frames.TryAdd(new(pixels,at)))return;}catch(InvalidOperationException){}
        spare.Add(pixels);
    }
    // Hundredths of a second, rounded from the start of the recording so that the error does not add up.
    internal static int Delay(TimeSpan from,TimeSpan to)=>Math.Max(0,(int)Math.Round(to.TotalSeconds*100)-(int)Math.Round(from.TotalSeconds*100));

    private void Write(FileStream file)
    {
        GifWriter? gif=null;Frame? held=null;
        try
        {
            foreach(var frame in frames.GetConsumingEnumerable())
            {
                gif??=new(file,width,height);
                if(held is {} last){gif.Add(last.Pixels,Delay(last.At,frame.At));spare.Add(last.Pixels);}
                held=frame;
            }
            if(held is {} final)gif!.Add(final.Pixels,Math.Max(Delay(TimeSpan.Zero,step),Delay(final.At,end??final.At)));
            Written=gif?.Frames??0;
        }
        finally{try{gif?.Dispose();}finally{file.Dispose();}}
    }
    // True when the file holds a picture.
    internal async Task<bool> Finish(TimeSpan at)
    {
        end??=at;if(!frames.IsAddingCompleted)frames.CompleteAdding();
        await work.ConfigureAwait(false);return Written>0;
    }
    public void Dispose(){if(!frames.IsAddingCompleted)frames.CompleteAdding();}
}
