using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace MayBi;

// Windows plays a video wallpaper with its own codecs and reports a missing one only as a number. The file itself
// says how it is packed, so the message can name what to install.
internal static class VideoCodecHint
{
    private const int Limit=4*1024*1024;

    internal static Exception Failure(string path,Exception? error,Func<string,bool>? installed=null)=>
        Extension(path) is {} missing&&!(installed??Installed)(missing.Codec)?new InvalidOperationException(Localization.Format("Windows can’t show this video ({0}). Install “{1}” from Microsoft Store and start the wallpaper again.",missing.Codec,missing.Name),error)
        :error??new InvalidOperationException(Localization.Text("Windows could not decode this video."));

    // The Microsoft Store extension this video needs, or null when Windows has the codec from the start or the file is unknown.
    internal static (string Codec,string Name)? Extension(string path)
    {
        try{using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);return Extension(file);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){return null;}
    }
    internal static (string Codec,string Name)? Extension(Stream file)
    {
        byte[] head=Read(file,0,16);
        if(head.Length<12)return null;
        // Matroska and WebM name the codec in plain text near the beginning.
        if(head[0]==0x1A&&head[1]==0x45&&head[2]==0xDF&&head[3]==0xA3)
        {
            var text=Read(file,0,Limit).AsSpan();
            return Has(text,"V_MPEGH/ISO/HEVC")?Hevc:Has(text,"V_AV1")?Av1:Has(text,"V_VP9")?Vp9:null;
        }
        // MP4 and MOV keep it in the sample description of a track inside "moov", which may stand at the very end.
        long at=0;
        for(int boxes=0;boxes<4096&&at+8<=file.Length;boxes++)
        {
            byte[] box=Read(file,at,16);if(box.Length<8)return null;
            long size=Number(box,0);string type=Encoding.ASCII.GetString(box,4,4);
            if(size==1&&box.Length==16)size=Number(box,8)<<32|Number(box,12);else if(size==0)size=file.Length-at;
            if(size<8)return null;
            if(type=="moov")return Description(Read(file,at,(int)Math.Min(size,Limit)));
            at+=size;
        }
        return null;
    }
    private static (string,string)? Description(ReadOnlySpan<byte> movie)
    {
        // "stsd", version, count, entry size, then four letters of the format.
        for(int from=0;movie[from..].IndexOf("stsd"u8) is var next and >=0;)
        {
            int format=from+next+16;if(format+4>movie.Length)return null;
            switch(Encoding.ASCII.GetString(movie.Slice(format,4)))
            {
                case "hvc1" or "hev1" or "dvh1" or "dvhe":return Hevc;
                case "av01":return Av1;
                case "vp09":return Vp9;
            }
            from+=next+4;
        }
        return null;
    }
    private static readonly (string,string)? Hevc=("H.265","HEVC Video Extensions"),Av1=("AV1","AV1 Video Extension"),Vp9=("VP9","VP9 Video Extensions");
    // Whether Windows has a decoder for it. When Windows doesn't say, it counts as missing: the file did not play.
    private static bool Installed(string codec)
    {
        // The format names of Media Foundation: HEVC, AV01, VP90.
        var format=new MediaType{Major=Format(0x73646976),Sub=Format(codec switch{"H.265"=>0x43564548u,"AV1"=>0x31305641u,_=>0x30395056u})};
        IntPtr found=IntPtr.Zero;
        try
        {
            if(MFTEnumEx(new("d6c02d4b-6833-45b4-971a-05a4b04bab91"),0x3F,ref format,IntPtr.Zero,out found,out int count)<0)return false;
            for(int i=0;i<count;i++)Marshal.Release(Marshal.ReadIntPtr(found,i*IntPtr.Size));
            return count>0;
        }
        catch(Exception ex) when(ex is DllNotFoundException or EntryPointNotFoundException){return false;}
        finally{Marshal.FreeCoTaskMem(found);}
    }
    private static Guid Format(uint code)=>new(code,0,0x10,0x80,0,0,0xAA,0,0x38,0x9B,0x71);
    [StructLayout(LayoutKind.Sequential)]private struct MediaType{internal Guid Major,Sub;}
    [DllImport("mfplat.dll")]private static extern int MFTEnumEx(Guid category,uint flags,ref MediaType input,IntPtr output,out IntPtr activates,out int count);
    private static bool Has(ReadOnlySpan<byte> text,string value)=>text.IndexOf(Encoding.ASCII.GetBytes(value))>=0;
    private static long Number(byte[] data,int at)=>(long)data[at]<<24|(long)data[at+1]<<16|(long)data[at+2]<<8|data[at+3];
    private static byte[] Read(Stream file,long at,int count)
    {
        file.Position=at;var data=new byte[Math.Max(0,Math.Min(count,file.Length-at))];
        return data[..file.ReadAtLeast(data,data.Length,false)];
    }
}
