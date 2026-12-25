using System;
using System.Collections.Generic;
using System.IO;

namespace MayBi;

// Writes an animated GIF frame by frame, holding only two frames in memory. Every frame has its own
// 255 colours, stores only the rectangle that changed and leaves the pixels that stayed see-through,
// which keeps a recording of a mostly still screen small.
internal sealed class GifWriter:IDisposable
{
    private const int Clear=255;
    private readonly Stream output;
    private readonly int width,height;
    private readonly byte[] shown,indices;
    private readonly int[] counts=new int[32768],reds=new int[32768],greens=new int[32768],blues=new int[32768];
    private readonly byte[] nearest=new byte[32768];
    private byte[]? waiting;
    private int waitingX,waitingY,waitingWidth,waitingHeight,waitingDelay;
    private bool started,ended;
    internal int Frames {get;private set;}

    internal GifWriter(Stream output,int width,int height)
    {
        if(width is <1 or >65535||height is <1 or >65535)throw new ArgumentOutOfRangeException(nameof(width));
        this.output=output;this.width=width;this.height=height;shown=new byte[width*height*4];indices=new byte[width*height];
        output.Write("GIF89a"u8);Short(width);Short(height);output.Write([0x70,0,0]);
        // Repeat for ever.
        output.Write([0x21,0xFF,11]);output.Write("NETSCAPE2.0"u8);output.Write([3,1,0,0,0]);
    }

    // Pixels are blue, green, red and an unused byte, row after row. The delay is in hundredths of a second.
    internal void Add(ReadOnlySpan<byte> pixels,int delay)
    {
        ObjectDisposedException.ThrowIf(ended,this);
        if(pixels.Length<shown.Length)throw new ArgumentException("The frame is too small.",nameof(pixels));
        int left=width,top=height,right=-1,bottom=-1;
        for(int y=0;y<height;y++)
        {
            int row=y*width*4;
            if(started&&pixels.Slice(row,width*4).SequenceEqual(shown.AsSpan(row,width*4)))continue;
            for(int x=0;x<width;x++)
            {
                if(started&&Same(pixels,row+x*4))continue;
                if(x<left)left=x;if(x>right)right=x;if(y<top)top=y;bottom=y;
            }
        }
        // Nothing moved: the frame before simply stays longer.
        if(right<0){waitingDelay+=delay;return;}
        Flush();Encode(pixels,left,top,right-left+1,bottom-top+1);waitingDelay=delay;
        pixels[..shown.Length].CopyTo(shown);started=true;Frames++;
    }
    private bool Same(ReadOnlySpan<byte> pixels,int at)=>pixels[at]==shown[at]&&pixels[at+1]==shown[at+1]&&pixels[at+2]==shown[at+2];

    private void Encode(ReadOnlySpan<byte> pixels,int left,int top,int w,int h)
    {
        Array.Clear(counts);Array.Clear(reds);Array.Clear(greens);Array.Clear(blues);
        for(int y=top;y<top+h;y++)for(int x=left,at=(y*width+left)*4;x<left+w;x++,at+=4)
        {
            if(started&&Same(pixels,at))continue;
            int key=Key(pixels,at);counts[key]++;blues[key]+=pixels[at];greens[key]+=pixels[at+1];reds[key]+=pixels[at+2];
        }
        var palette=Palette();int next=0;
        for(int y=top;y<top+h;y++)for(int x=left,at=(y*width+left)*4;x<left+w;x++,at+=4)
            indices[next++]=started&&Same(pixels,at)?(byte)Clear:nearest[Key(pixels,at)];
        using var body=new MemoryStream();body.Write(palette);Compress(body,indices.AsSpan(0,next));
        waiting=body.ToArray();waitingX=left;waitingY=top;waitingWidth=w;waitingHeight=h;
    }
    private static int Key(ReadOnlySpan<byte> pixels,int at)=>pixels[at+2]>>3<<10|pixels[at+1]>>3<<5|pixels[at]>>3;

    // Median cut: the box with the most varied pixels is split until every colour of the palette is used.
    private byte[] Palette()
    {
        var colors=new List<int>();for(int key=0;key<counts.Length;key++)if(counts[key]>0)colors.Add(key);
        var all=colors.ToArray();var boxes=new List<Box>{Measure(all,0,all.Length)};
        while(boxes.Count<Clear)
        {
            int best=-1;double weight=0;
            for(int i=0;i<boxes.Count;i++)if(boxes[i].Range>0&&boxes[i].Weight>weight){best=i;weight=boxes[i].Weight;}
            if(best<0)break;
            var box=boxes[best];int shift=box.Shift;Array.Sort(all,box.Start,box.Count,Comparer<int>.Create((a,b)=>{int by=(a>>shift&31)-(b>>shift&31);return by!=0?by:a-b;}));
            long half=0;int cut=box.Start;for(;cut<box.Start+box.Count-1;cut++){half+=counts[all[cut]];if(half*2>=box.Pixels){cut++;break;}}
            cut=Math.Clamp(cut,box.Start+1,box.Start+box.Count-1);
            boxes[best]=Measure(all,box.Start,cut-box.Start);boxes.Add(Measure(all,cut,box.Start+box.Count-cut));
        }
        var palette=new byte[768];
        for(int i=0;i<boxes.Count;i++)
        {
            long r=0,g=0,b=0,n=0;var box=boxes[i];
            for(int j=box.Start;j<box.Start+box.Count;j++){int key=all[j];nearest[key]=(byte)i;n+=counts[key];r+=reds[key];g+=greens[key];b+=blues[key];}
            if(n>0){palette[i*3]=(byte)(r/n);palette[i*3+1]=(byte)(g/n);palette[i*3+2]=(byte)(b/n);}
        }
        return palette;
    }
    private readonly record struct Box(int Start,int Count,long Pixels,int Range,int Shift)
    {
        // Wide boxes with few pixels still get a colour, or small coloured signs on the screen would turn grey.
        internal double Weight=>Range*Range*Math.Sqrt(Pixels);
    }
    private Box Measure(int[] colors,int start,int count)
    {
        long pixels=0;int range=0,shift=0;for(int j=start;j<start+count;j++)pixels+=counts[colors[j]];
        foreach(int channel in (ReadOnlySpan<int>)[5,10,0])
        {
            int low=31,high=0;for(int j=start;j<start+count;j++){int value=colors[j]>>channel&31;if(value<low)low=value;if(value>high)high=value;}
            if(high-low>range){range=high-low;shift=channel;}
        }
        return new(start,count,pixels,range,shift);
    }

    // The LZW of GIF: codes of 9 to 12 bits in blocks of at most 255 bytes.
    private static void Compress(Stream target,ReadOnlySpan<byte> data)
    {
        const int reset=256,end=257;target.WriteByte(8);
        var block=new byte[255];int filled=0,bits=0;uint held=0;int size=9,nextCode=258;
        var table=new int[8192];var codes=new short[8192];Array.Fill(table,-1);
        void Emit(int code)
        {
            held|=(uint)code<<bits;bits+=size;
            while(bits>=8){block[filled++]=(byte)held;held>>=8;bits-=8;if(filled==255){target.WriteByte(255);target.Write(block);filled=0;}}
        }
        Emit(reset);int current=data[0];
        for(int i=1;i<data.Length;i++)
        {
            int pair=current<<8|data[i],slot=(int)((uint)pair*2654435761u>>19);
            while(table[slot]!=-1&&table[slot]!=pair)slot=slot+1&8191;
            if(table[slot]==pair){current=codes[slot];continue;}
            Emit(current);
            if(nextCode<4096){table[slot]=pair;codes[slot]=(short)nextCode;if(nextCode++==1<<size&&size<12)size++;}
            else{Emit(reset);Array.Fill(table,-1);nextCode=258;size=9;}
            current=data[i];
        }
        Emit(current);if(nextCode==1<<size&&size<12)size++;Emit(end);if(bits>0){block[filled++]=(byte)held;}
        if(filled>0){target.WriteByte((byte)filled);target.Write(block,0,filled);}
        target.WriteByte(0);
    }

    private void Flush()
    {
        if(waiting==null)return;
        // Keep the picture under the next frame; colour 255 is see-through. Players slow down delays under 2.
        int delay=Math.Clamp(waitingDelay,2,65535);
        output.Write([0x21,0xF9,4,5]);Short(delay);output.Write([Clear,0,0x2C]);Short(waitingX);Short(waitingY);Short(waitingWidth);Short(waitingHeight);output.WriteByte(0x87);
        output.Write(waiting);waiting=null;waitingDelay=0;
    }
    private void Short(int value){output.WriteByte((byte)value);output.WriteByte((byte)(value>>8));}
    public void Dispose(){if(ended)return;ended=true;Flush();output.WriteByte(0x3B);output.Flush();}
}
