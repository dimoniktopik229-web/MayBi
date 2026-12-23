using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// Mouse cursors applied as a Windows cursor scheme: a shape and a palette drawn by MayBi, one of the picture
// sets in CursorSets, "Random" (another set after every start) or "Own" (the files below).
// "Windows" means MayBi leaves the cursors alone and puts back the ones it found.
public sealed partial class Settings
{
    public string CursorStyle {get;set;}="Windows";
    public string CursorPalette {get;set;}="Glass";
    // Pixel size of the arrow at 100 % scale: 16 through 128.
    public int CursorSize {get;set;}=32;
    public bool CursorShadow {get;set;}=true;
    // Cursor role ("Arrow", "Hand", …) to a file name CursorOwn.Import returned.
    public Dictionary<string,string> CursorOwnFiles {get;set;}=new();

    internal const int MinCursorSize=16, MaxCursorSize=128;

    internal void NormalizeCursors()
    {
        if(CursorStyle is not ("Windows" or CursorSets.RandomStyle or CursorSets.OwnStyle)&&!CursorSets.Has(CursorStyle)&&!CursorArt.Shapes.Any(shape=>shape.Id==CursorStyle))CursorStyle="Windows";
        if(!CursorArt.Palettes.Any(palette=>palette.Id==CursorPalette))CursorPalette="Glass";
        CursorOwnFiles=(CursorOwnFiles??new()).Where(item=>CursorArt.Roles.Any(role=>role.Role==item.Key)&&CursorOwn.ValidName(item.Value)).ToDictionary(item=>item.Key,item=>item.Value);
        CursorSize=Math.Clamp(CursorSize,MinCursorSize,MaxCursorSize);
    }
}
