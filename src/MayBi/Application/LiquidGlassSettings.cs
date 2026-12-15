using System;

namespace MayBi;

// Liquid glass: the wallpaper behind a panel stays sharp and bends at the panel's rim like a thick lens,
// with colour fringes and a bright edge, instead of the usual soft blur. One switch turns it on for
// everything; each surface can then be left out on its own.
public sealed partial class Settings
{
    public bool LiquidGlass {get;set;}
    public bool LiquidGlassDock {get;set;}=true;
    public bool LiquidGlassIsland {get;set;}=true;
    public bool LiquidGlassCapsules {get;set;}=true;
    public bool LiquidGlassFinder {get;set;}=true;
    // How far the rim bends the picture behind it, 10–100 %.
    public int LiquidGlassStrength {get;set;}=60;
    // How much of the usual tint stays over the glass so text keeps its contrast, 0–60 %.
    public int LiquidGlassTint {get;set;}=22;

    internal static readonly string[] LiquidGlassSurfaces=["Dock","Island","Capsules","Finder"];

    internal bool LiquidGlassOn(string surface)=>LiquidGlass&&surface switch
    {
        "Dock"=>LiquidGlassDock,"Island"=>LiquidGlassIsland,"Capsules"=>LiquidGlassCapsules,"Finder"=>LiquidGlassFinder,_=>false
    };

    internal void NormalizeLiquidGlass()
    {
        LiquidGlassStrength=Math.Clamp(LiquidGlassStrength,10,100);
        LiquidGlassTint=Math.Clamp(LiquidGlassTint,0,60);
    }
}
