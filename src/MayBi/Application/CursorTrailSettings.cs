using System;
using System.Linq;

namespace MayBi;

// A glowing trail behind the mouse pointer, drawn on a click-through layer above every window.
// Off by default. A preset gives the look; the color, length, size, density and click effect
// can be changed on top of it. It pauses on its own in games and full-screen apps.
public sealed partial class Settings
{
    public bool CursorTrailEnabled {get;set;}
    // One of CursorTrailPresets.All.
    public string CursorTrailPreset {get;set;}="Neon";
    // "" keeps the preset's own colors, "Accent" follows the MayBi accent, or "#RRGGBB".
    public string CursorTrailColor {get;set;}="";
    // How long the trail lingers, 25–300 % of the preset.
    public int CursorTrailLength {get;set;}=100;
    // Thickness and particle size, 50–250 %.
    public int CursorTrailSize {get;set;}=100;
    // 20–100 %.
    public int CursorTrailOpacity {get;set;}=90;
    // How many particles the particle presets leave behind, 25–200 %.
    public int CursorTrailDensity {get;set;}=100;
    // "Preset" (what the preset does), "Ring", "Ripple", "Burst", "Pulse" or "None".
    public string CursorTrailClick {get;set;}="Preset";
    // Frames a second while the mouse moves: 30, 60 or 120. Nothing is drawn while it stands still.
    public int CursorTrailFrameRate {get;set;}=60;
    public bool CursorTrailPauseGames {get;set;}=true;
    public bool CursorTrailPauseFullscreen {get;set;}=true;
    public bool CursorTrailPauseBattery {get;set;}
    // Keeps the trail out of screenshots and screen recordings.
    public bool CursorTrailHideFromCapture {get;set;}

    internal static readonly string[] CursorTrailClicks=["Preset","Ring","Ripple","Burst","Pulse","None"];
    internal static readonly int[] CursorTrailFrameRates=[30,60,120];

    internal void NormalizeCursorTrail()
    {
        if(!CursorTrailPresets.All.Any(preset=>preset.Id==CursorTrailPreset))CursorTrailPreset="Neon";
        CursorTrailColor=CursorTrailColor?.Trim()??"";
        if(CursorTrailColor.Length>0&&CursorTrailColor!="Accent"&&CursorTrailPresets.ParseColor(CursorTrailColor)==null)CursorTrailColor="";
        CursorTrailLength=Math.Clamp(CursorTrailLength,25,300);
        CursorTrailSize=Math.Clamp(CursorTrailSize,50,250);
        CursorTrailOpacity=Math.Clamp(CursorTrailOpacity,20,100);
        CursorTrailDensity=Math.Clamp(CursorTrailDensity,25,200);
        if(Array.IndexOf(CursorTrailClicks,CursorTrailClick)<0)CursorTrailClick="Preset";
        CursorTrailFrameRate=CursorTrailFrameRates.OrderBy(rate=>Math.Abs(rate-CursorTrailFrameRate)).First();
    }
}
