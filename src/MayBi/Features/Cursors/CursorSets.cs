using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace MayBi;

// Cursor sets made of pictures: open themes packed into Assets/cursor-sets.zip by tools/cursor-sets/build.py.
// Their licences travel inside the archive and in licenses/CURSOR-SETS-LICENSES.txt.
// A set is chosen by putting its Id into Settings.CursorStyle, next to the shapes MayBi draws itself.
internal static class CursorSets
{
    internal sealed record Set(string Id,string Title,string Group);
    private sealed record Picture(double x,double y,int frames,int ms);
    private sealed record Sheet(int cell,bool pixel,bool shadow,Dictionary<string,Picture> roles);

    // "Random" is a new set after every start of MayBi, "Own" the user's own files.
    internal const string RandomStyle="Random",OwnStyle="Own";
    internal static readonly string[] Groups=["Popular","Classic and glass","Fun"];
    internal static readonly Set[] All=
    [
        new("BibataClassic","Bibata","Popular"),new("BibataAmber","Bibata Amber","Popular"),new("BibataIce","Bibata Ice","Popular"),
        new("PhingerLight","Phinger","Popular"),new("PhingerDark","Phinger dark","Popular"),new("Breeze","Breeze","Popular"),
        new("BreezeSnow","Breeze Snow","Classic and glass"),new("DmzWhite","DMZ","Classic and glass"),new("DmzBlack","DMZ black","Classic and glass"),
        new("WhiteGlass","White glass","Classic and glass"),new("RedGlass","Red glass","Classic and glass"),new("BibataSharp","Bibata sharp","Classic and glass"),
        new("ComixWhite","Comix","Fun"),new("ComixBlue","Comix blue","Fun"),new("ComixGreen","Comix green","Fun"),
        new("ComixOrange","Comix orange","Fun"),new("ComixRed","Comix red","Fun"),new("Handheld","Pocket","Fun"),
    ];
    internal static bool Has(string id)=>All.Any(set=>set.Id==id);
    internal static Set Find(string id)=>All.First(set=>set.Id==id);

    private static string session="";
    // The set "Random" stands for now. Shuffle picks another one.
    internal static string Session=>session.Length>0?session:Shuffle();
    internal static string Shuffle()
    {
        var others=All.Where(set=>set.Id!=session).ToArray();
        return session=others[Random.Shared.Next(others.Length)].Id;
    }

    private static readonly Lazy<Dictionary<string,Sheet>> Sheets=new(()=>JsonSerializer.Deserialize<Dictionary<string,Sheet>>(Read("sets.json"))!);
    private static byte[] Read(string name)
    {
        using var packed=typeof(CursorSets).Assembly.GetManifestResourceStream("MayBi.CursorSets")??throw new InvalidDataException("The cursor sets are missing.");
        using var archive=new ZipArchive(packed,ZipArchiveMode.Read);
        using var entry=(archive.GetEntry(name)??throw new InvalidDataException("The cursor sets have no "+name)).Open();
        using var body=new MemoryStream();entry.CopyTo(body);return body.ToArray();
    }
    // Windows has two roles the themes do not draw.
    private static string Drawn(string role)=>role is "Pin" or "Person"?"Arrow":role;
    private static BitmapSource Strip(string id,string role)
    {
        using var body=new MemoryStream(Read(id+"/"+Drawn(role)+".png"));
        var frame=BitmapDecoder.Create(body,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames[0];frame.Freeze();return frame;
    }

    // One picture of a set for a preview or a cursor file.
    internal static BitmapSource Render(string id,string role,int size,bool shadow)=>Render(Sheets.Value[id],Strip(id,role),0,size,shadow);
    private static BitmapSource Render(Sheet sheet,BitmapSource strip,int frame,int size,bool shadow)
    {
        var cell=new CroppedBitmap(strip,new Int32Rect(frame*sheet.cell,0,sheet.cell,sheet.cell));cell.Freeze();
        return Scaled(cell,new Rect(0,0,size,size),size,sheet.pixel,shadow&&!sheet.shadow);
    }
    internal static BitmapSource Scaled(BitmapSource picture,Rect place,int size,bool pixel,bool shadow)
    {
        var image=new DrawingGroup();RenderOptions.SetBitmapScalingMode(image,pixel?BitmapScalingMode.NearestNeighbor:BitmapScalingMode.HighQuality);
        image.Children.Add(new ImageDrawing(picture,place));
        var drawing=new DrawingVisual();
        using(var dc=drawing.RenderOpen())dc.DrawDrawing(image);
        if(shadow)drawing.Effect=new DropShadowEffect{Color=Colors.Black,BlurRadius=3*size/32.0,ShadowDepth=1.4*size/32.0,Direction=300,Opacity=.42};
        var root=new ContainerVisual();root.Children.Add(drawing);
        var bitmap=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);bitmap.Render(root);bitmap.Freeze();return bitmap;
    }

    // The file Windows gets: a .cur, or an .ani when the theme moves this cursor.
    internal static (string Extension,byte[] Data) CursorFile(string id,string role,int size,bool shadow)
    {
        var sheet=Sheets.Value[id];var picture=sheet.roles[Drawn(role)];var strip=Strip(id,role);
        var hotspot=new Point(picture.x*32,picture.y*32);
        byte[] Still(int frame,int[] wanted)=>CursorArt.Cursor(wanted.Select(pixels=>Render(sheet,strip,frame,pixels,shadow)).ToList(),hotspot);
        if(picture.frames<2)return(".cur",Still(0,CursorArt.CursorFileSizes(size)));
        var sizes=AnimatedSizes(size);
        return(".ani",Animation(Enumerable.Range(0,picture.frames).Select(frame=>Still(frame,sizes)).ToArray(),picture.ms));
    }
    // Every frame repeats every size, so an animation carries fewer of them to stay a few megabytes.
    internal static int[] AnimatedSizes(int size)=>new[]{1,1.25,1.5,2}.Select(factor=>(int)Math.Round(size*factor)).Where(pixels=>pixels<=Math.Max(size,128)).Distinct().ToArray();

    // An animated cursor: a RIFF file with a header and one .cur per frame.
    internal static byte[] Animation(IReadOnlyList<byte[]> frames,int milliseconds)
    {
        using var stream=new MemoryStream();using var writer=new BinaryWriter(stream);
        void Tag(string text)=>writer.Write(System.Text.Encoding.ASCII.GetBytes(text));
        int list=4+frames.Sum(frame=>8+frame.Length+frame.Length%2);
        Tag("RIFF");writer.Write(4+8+36+8+list);Tag("ACON");
        Tag("anih");writer.Write(36);writer.Write(36);writer.Write(frames.Count);writer.Write(frames.Count);
        writer.Write(0);writer.Write(0);writer.Write(0);writer.Write(0);
        // Time is counted in sixtieths of a second; the last flag says the frames are cursors, not raw pixels.
        writer.Write(Math.Max(1,(int)Math.Round(milliseconds*60/1000.0)));writer.Write(1);
        Tag("LIST");writer.Write(list);Tag("fram");
        foreach(var frame in frames){Tag("icon");writer.Write(frame.Length);writer.Write(frame);if(frame.Length%2==1)writer.Write((byte)0);}
        writer.Flush();return stream.ToArray();
    }
}
