using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// The user's own cursors: .cur, .ani or .png files copied into MayBi's folder, so the originals may move.
// Settings.CursorOwnFiles says which file serves which role; a role without a file keeps the Windows cursor.
internal static class CursorOwn
{
    internal static readonly string[] Extensions=[".cur",".ani",".png"];
    private const long MaxBytes=8*1024*1024;
    private const int MaxPixels=1024;
    internal static string Folder(string directory)=>Path.Combine(directory,"own-cursors");
    internal static bool ValidName(string? name)=>!string.IsNullOrEmpty(name)&&name.Length<=120&&name==Path.GetFileName(name)&&Extensions.Contains(Path.GetExtension(name).ToLowerInvariant());

    // Copies a checked file and returns the name to put into CursorOwnFiles[role].
    internal static string Import(string directory,string source)
    {
        string extension=Path.GetExtension(source).ToLowerInvariant();
        if(!Extensions.Contains(extension))throw new InvalidDataException(Localization.Text("Choose a .cur, .ani or .png file."));
        var info=new FileInfo(source);
        if(!info.Exists||info.Length==0||info.Length>MaxBytes)throw new InvalidDataException(Localization.Text("This cursor file is empty or larger than 8 MB."));
        try{Preview(source,32);}
        catch(Exception ex) when(ex is not OutOfMemoryException){throw new InvalidDataException(Localization.Text("Windows cannot read this cursor file."),ex);}
        string folder=Folder(directory);Directory.CreateDirectory(folder);
        string name=Guid.NewGuid().ToString("N")[..12]+extension;
        File.Copy(source,Path.Combine(folder,name));return name;
    }

    internal static BitmapSource Preview(string file,int size)
    {
        if(Path.GetExtension(file).Equals(".png",StringComparison.OrdinalIgnoreCase))return Picture(Content(file),"Arrow",size,false).Image;
        IntPtr cursor=LoadImage(IntPtr.Zero,file,2,size,size,0x10);
        if(cursor==IntPtr.Zero)throw new InvalidDataException("LoadImage "+Marshal.GetLastWin32Error());
        try{var image=Imaging.CreateBitmapSourceFromHIcon(cursor,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());image.Freeze();return image;}
        finally{DestroyCursor(cursor);}
    }

    // What Windows reads for one role: the file itself, or a .cur made from a picture at the chosen size.
    internal static string? Serve(string directory,Settings settings,string role,string output)
    {
        if(!settings.CursorOwnFiles.TryGetValue(role,out var name)||!ValidName(name))return null;
        string file=Path.Combine(Folder(directory),name);
        if(!File.Exists(file))return null;
        if(!name.EndsWith(".png",StringComparison.OrdinalIgnoreCase))return file;
        string made=Path.Combine(output,role+".cur");
        if(!File.Exists(made))
        {
            var content=Content(file);
            var pictures=CursorArt.CursorFileSizes(settings.CursorSize).Select(size=>Picture(content,role,size,settings.CursorShadow)).ToArray();
            File.WriteAllBytes(made,CursorArt.Cursor(pictures.Select(picture=>picture.Image).ToList(),pictures[0].Hotspot));
        }
        return made;
    }

    // The picture without its empty border.
    private static BitmapSource Content(string file)
    {
        using var stream=File.OpenRead(file);
        var frame=BitmapDecoder.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames[0];
        if(frame.PixelWidth>MaxPixels||frame.PixelHeight>MaxPixels)throw new InvalidDataException("The picture is larger than 1024 pixels.");
        var image=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0);
        int width=image.PixelWidth,height=image.PixelHeight;var pixels=new byte[width*height*4];image.CopyPixels(pixels,width*4,0);
        int left=width,top=height,right=-1,bottom=-1;
        for(int y=0;y<height;y++)for(int x=0;x<width;x++)if(pixels[(y*width+x)*4+3]>8){left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);}
        if(right<0)throw new InvalidDataException("The picture is empty.");
        var cut=new CroppedBitmap(image,new Int32Rect(left,top,right-left+1,bottom-top+1));cut.Freeze();return cut;
    }
    // Arrows point with their top left corner, a hand with the middle of its top edge, the rest with the centre.
    private static (BitmapSource Image,Point Hotspot) Picture(BitmapSource content,string role,int size,bool shadow)
    {
        double scale=size*.8125/Math.Max(content.PixelWidth,content.PixelHeight),width=content.PixelWidth*scale,height=content.PixelHeight*scale,unit=size/32.0;
        bool corner=role is "Arrow" or "Help" or "AppStarting" or "Pin" or "Person";
        double x=corner?unit:(size-width)/2,y=corner||role is "Hand" or "UpArrow"?unit:(size-height)/2;
        var hotspot=corner?new Point(1,1):new Point(16,role is "Hand" or "UpArrow"?1:16);
        return(CursorSets.Scaled(content,new Rect(x,y,width,height),size,false,shadow),hotspot);
    }

    // Files nobody uses any more; a file just added on the settings page may not be saved yet.
    internal static void Clean(string directory,Settings settings)
    {
        string folder=Folder(directory);if(!Directory.Exists(folder))return;
        foreach(var file in Directory.GetFiles(folder))
            if(!settings.CursorOwnFiles.ContainsValue(Path.GetFileName(file))&&DateTime.UtcNow-File.GetCreationTimeUtc(file)>TimeSpan.FromDays(1))
                try{File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
    }

    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]private static extern IntPtr LoadImage(IntPtr instance,string name,uint type,int width,int height,uint load);
    [DllImport("user32.dll")]private static extern bool DestroyCursor(IntPtr cursor);
}
