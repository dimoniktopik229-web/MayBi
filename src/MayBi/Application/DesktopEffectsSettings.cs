using System;

namespace MayBi;

// Effects over the wallpaper: snow, rain or sakura petals drawn on a click-through layer above the
// desktop and below every window. Off by default; it pauses on its own when it would cost something.
public sealed partial class Settings
{
    // "None", one effect ("Snow", "Rain", "Sakura", "Leaves", "Fireflies", "Stars", "Fog"),
    // "Seasons" (the effect of the season) or "Weather" (what is falling outside right now).
    public string DesktopEffect {get;set;}="None";
    // How many particles, 10–100 %.
    public int DesktopEffectIntensity {get;set;}=50;
    // Fall speed, 25–200 %.
    public int DesktopEffectSpeed {get;set;}=100;
    // Particle size, 50–200 %.
    public int DesktopEffectSize {get;set;}=100;
    // Sideways drift, -100 (to the left) … 100 (to the right).
    public int DesktopEffectWind {get;set;}
    // How snow and rain look: "Classic" (dots and straight lines), "Soft" or "Depth" (haze and blurred flakes up close).
    public string DesktopEffectParticleStyle {get;set;}="Soft";
    // Snow gathers on the tops of windows and the dock; raindrops break on them.
    public bool DesktopEffectSettle {get;set;}
    // The one switch older versions had for both pauses below. Setting it sets both, so an old settings
    // file, profile or page keeps working. It has to stay above them: the file is read from top to bottom.
    public bool DesktopEffectPauseCovered
    {
        get=>DesktopEffectPauseFullscreen||DesktopEffectPauseMaximized;
        set=>DesktopEffectPauseFullscreen=DesktopEffectPauseMaximized=value;
    }
    // Hidden on a display while a program runs there in full screen, so nobody draws what can't be seen.
    public bool DesktopEffectPauseFullscreen {get;set;}=true;
    // The same for a maximized window.
    public bool DesktopEffectPauseMaximized {get;set;}=true;
    public bool DesktopEffectPauseBattery {get;set;}=true;
    // Hidden while a game is in front or the Gaming mode is on.
    public bool DesktopEffectPauseGames {get;set;}=true;

    internal static readonly string[] DesktopEffectKinds=["None","Snow","Rain","Sakura","Leaves","Fireflies","Stars","Fog","Seasons","Weather"];

    internal static readonly string[] DesktopEffectParticleStyles=["Classic","Soft","Depth"];

    internal void NormalizeDesktopEffects()
    {
        if(Array.IndexOf(DesktopEffectParticleStyles,DesktopEffectParticleStyle)<0)DesktopEffectParticleStyle="Soft";
        if(Array.IndexOf(DesktopEffectKinds,DesktopEffect)<0)DesktopEffect="None";
        DesktopEffectIntensity=Math.Clamp(DesktopEffectIntensity,10,100);
        DesktopEffectSpeed=Math.Clamp(DesktopEffectSpeed,25,200);
        DesktopEffectSize=Math.Clamp(DesktopEffectSize,50,200);
        DesktopEffectWind=Math.Clamp(DesktopEffectWind,-100,100);
    }
}
