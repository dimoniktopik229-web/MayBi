using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// A soft ambient glow along the top edge of the screen that flows around the island and, if wanted,
// around the MayFinder capsules. Off by default. A preset gives the look; colors, brightness, size,
// speed and the parts it outlines can be changed on top of it. It steps aside in games.
public sealed partial class Settings
{
    public bool FrameGlowEnabled {get;set;}
    // One of FrameGlowPresets.All.
    public string FrameGlowPreset {get;set;}="Aurora";
    // How the light looks: Aura (a thin line with a soft halo), Silk (drifting veils), Dawn (soft rays from the edge), Lights (drifting pools).
    public string FrameGlowForm {get;set;}="Aura";
    // "Preset" keeps the preset's own colors, "Accent" follows the MayBi accent (and "Colors from music"),
    // "Music" takes the colors of the album cover, "Custom" uses the two colors below.
    public string FrameGlowColorSource {get;set;}="Preset";
    public string FrameGlowColor1 {get;set;}="#7C5CFF";
    public string FrameGlowColor2 {get;set;}="#22D3EE";
    // Which parts glow.
    public bool FrameGlowEdge {get;set;}=true;
    public bool FrameGlowIsland {get;set;}=true;
    public bool FrameGlowLeftCapsule {get;set;}
    public bool FrameGlowRightCapsule {get;set;}
    public bool FrameGlowActivities {get;set;}
    // How much of the top edge glows, 20–100 % of the screen width, centered on the island.
    public int FrameGlowEdgeSpan {get;set;}=100;
    // 20–100 %.
    public int FrameGlowBrightness {get;set;}=80;
    // How far the light spreads, 50–250 %.
    public int FrameGlowSize {get;set;}=100;
    // The bright line right at the edge, 0–200 % (0 leaves only the soft light).
    public int FrameGlowLine {get;set;}=100;
    // Animation speed, 25–300 %.
    public int FrameGlowSpeed {get;set;}=100;
    // The glow breathes with the music while something plays.
    public bool FrameGlowMusic {get;set;}=true;
    // Frames a second while the glow moves: 30 or 60.
    public int FrameGlowFrameRate {get;set;}=30;
    public bool FrameGlowPauseGames {get;set;}=true;
    public bool FrameGlowPauseFullscreen {get;set;}=true;
    // The glow is hidden while one of these programs is in front: a path or a file name such as "vlc.exe".
    public List<string> FrameGlowExcludedApps {get;set;}=new();
    // On battery the glow stays but stops moving.
    public bool FrameGlowStillOnBattery {get;set;}=true;
    // Keeps the glow out of screenshots and screen recordings.
    public bool FrameGlowHideFromCapture {get;set;}

    internal static readonly string[] FrameGlowColorSources=["Preset","Accent","Music","Custom"];
    internal static readonly int[] FrameGlowFrameRates=[30,60];
    internal static readonly string[] FrameGlowForms=["Aura","Silk","Dawn","Lights"];

    internal void NormalizeFrameGlow()
    {
        if(!FrameGlowPresets.All.Any(preset=>preset.Id==FrameGlowPreset))FrameGlowPreset="Aurora";
        if(Array.IndexOf(FrameGlowForms,FrameGlowForm)<0)FrameGlowForm="Aura";
        if(Array.IndexOf(FrameGlowColorSources,FrameGlowColorSource)<0)FrameGlowColorSource="Preset";
        FrameGlowColor1=FrameGlowPresets.ParseColor(FrameGlowColor1?.Trim())!=null?FrameGlowColor1!.Trim():"#7C5CFF";
        FrameGlowColor2=FrameGlowPresets.ParseColor(FrameGlowColor2?.Trim())!=null?FrameGlowColor2!.Trim():"#22D3EE";
        FrameGlowEdgeSpan=Math.Clamp(FrameGlowEdgeSpan,20,100);
        FrameGlowBrightness=Math.Clamp(FrameGlowBrightness,20,100);
        FrameGlowSize=Math.Clamp(FrameGlowSize,50,250);
        FrameGlowLine=Math.Clamp(FrameGlowLine,0,200);
        FrameGlowSpeed=Math.Clamp(FrameGlowSpeed,25,300);
        FrameGlowFrameRate=FrameGlowFrameRate>=45?60:30;
        FrameGlowExcludedApps=ForcedHidePolicy.CleanApps(FrameGlowExcludedApps);
    }
}
