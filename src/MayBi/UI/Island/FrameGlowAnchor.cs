using System;
using System.Windows;

namespace MayBi;

// What the frame glow needs from the island: when its outline moves and whether it is on screen.
public sealed partial class OverlayWindow
{
    internal event Action? FrameGlowContourChanged{add=>surface.ContourChanged+=value;remove=>surface.ContourChanged-=value;}
    internal event EventHandler? FrameGlowTuckChanged{add=>tuckSlide.Changed+=value;remove=>tuckSlide.Changed-=value;}
    internal bool FrameGlowVisible=>IsVisible&&IsLoaded&&!userHidden&&!gameSuppressed&&WindowState!=WindowState.Minimized;
}
