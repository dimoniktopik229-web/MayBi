using System;
using System.Linq;

namespace MayBi;

// Soft windows: after you drag a window and let go, it springs, wobbles, lands, glides on or clicks
// to a nearby edge. MayBi only moves the window the way Windows itself would (nothing is injected
// into the app), so the window's app keeps working exactly as before. Off by default.
public sealed partial class Settings
{
    public bool WindowMotionEnabled {get;set;}
    // One of WindowMotionStyles.All.
    public string WindowMotionStyle {get;set;}="Spring";
    // How far the window travels, 25–200 %.
    public int WindowMotionStrength {get;set;}=100;
    // How many times it swings before it rests, 0–100 %.
    public int WindowMotionBounce {get;set;}=50;
    // Throw: bounce back from the screen edges instead of stopping at them.
    public bool WindowMotionEdgeBounce {get;set;}=true;
    public bool WindowMotionPauseGames {get;set;}=true;
    public bool WindowMotionPauseFullscreen {get;set;}=true;
    public bool WindowMotionPauseBattery {get;set;}

    internal void NormalizeWindowMotion()
    {
        if(!WindowMotionStyles.All.Any(style=>style.Id==WindowMotionStyle))WindowMotionStyle="Spring";
        WindowMotionStrength=Math.Clamp(WindowMotionStrength,25,200);
        WindowMotionBounce=Math.Clamp(WindowMotionBounce,0,100);
    }
}
