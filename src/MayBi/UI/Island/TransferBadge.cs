using System;
using System.IO;
using System.Windows.Media;

namespace MayBi;

// The coloured tile in front of a transfer: the kind of file it moves, readable before the name is.
internal static class TransferBadge
{
    private static readonly (string[] Extensions,string Icon,Brush Fill)[] kinds=
    [
        ([".zip",".rar",".7z",".tar",".gz",".xz",".iso",".cab"],"archive",Tile(0xD9,0x8B,0x2B)),
        ([".pdf"],"file-text",Tile(0xC8,0x43,0x4B)),
        ([".jpg",".jpeg",".png",".webp",".gif",".heic",".bmp",".svg",".psd",".raw"],"image",Tile(0x3E,0x9B,0x63)),
        ([".mp4",".mkv",".mov",".avi",".webm",".wmv"],"film",Tile(0x7A,0x5C,0xC9)),
        ([".mp3",".flac",".wav",".ogg",".m4a",".aac"],"music",Tile(0xC2,0x4E,0x8E)),
        ([".doc",".docx",".txt",".rtf",".odt",".md",".xls",".xlsx",".csv",".ppt",".pptx"],"file-text",Tile(0x3D,0x78,0xC6)),
        ([".exe",".msi",".msix",".appx",".apk"],"tiles",Tile(0x2E,0x8C,0x94))
    ];
    private static readonly Brush game=Tile(0x3B,0x5F,0x9E),other=Tile(0x5B,0x65,0x75);

    internal static (string Icon,Brush Fill) For(ProgressOperation operation)
    {
        if(operation.Source==ProgressSource.Steam)return("gamepad",game);
        string extension="";
        try{extension=Path.GetExtension(operation.Name);}catch(ArgumentException){}
        foreach(var kind in kinds)
            if(Array.Exists(kind.Extensions,e=>e.Equals(extension,StringComparison.OrdinalIgnoreCase)))return(kind.Icon,kind.Fill);
        return(operation.Icon,other);
    }

    private static Brush Tile(byte r,byte g,byte b){var brush=new SolidColorBrush(Color.FromRgb(r,g,b));brush.Freeze();return brush;}
}
