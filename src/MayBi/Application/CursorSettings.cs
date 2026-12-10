using System;
using System.Linq;

namespace MayBi;

// Mouse cursors drawn by MayBi: a shape and a palette, applied as a Windows cursor scheme.
// "Windows" means MayBi leaves the cursors alone and puts back the ones it found.
public sealed partial class Settings
{
    public string CursorStyle {get;set;}="Windows";
    public string CursorPalette {get;set;}="Glass";
    // Pixel size of the arrow at 100 % scale: 32, 48, 64, 96 or 128.
    public int CursorSize {get;set;}=32;
    public bool CursorShadow {get;set;}=true;

    internal static readonly int[] CursorSizes=[32,48,64,96,128];

    internal void NormalizeCursors()
    {
        if(CursorStyle!="Windows"&&!CursorArt.Shapes.Any(shape=>shape.Id==CursorStyle))CursorStyle="Windows";
        if(!CursorArt.Palettes.Any(palette=>palette.Id==CursorPalette))CursorPalette="Glass";
        CursorSize=CursorSizes.OrderBy(size=>Math.Abs(size-CursorSize)).First();
    }
}
