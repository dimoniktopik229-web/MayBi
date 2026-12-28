using System;

namespace MayBi;

internal sealed class PetWindowReactionTracker
{
    private IntPtr foreground;
    private bool maximized;

    internal PetCue? Observe(VisibilitySnapshot snapshot, string petMonitor)
    {
        // The shared visibility rules can retain an app underneath menus and shell UI.
        // Only the actual foreground window can prompt a reaction.
        IntPtr current = snapshot.ExternalForeground;
        if (!snapshot.Eligible || current == IntPtr.Zero || current != snapshot.Foreground || snapshot.Frame.IsEmpty)
            return null;

        IntPtr previous = foreground;
        bool wasMaximized = maximized;
        foreground = current;
        maximized = snapshot.Maximized;

        if (previous == IntPtr.Zero || snapshot.Monitor != petMonitor || snapshot.Game || snapshot.FullscreenManaged)
            return null;
        if (previous != current)
            return PetCue.WindowFocus;
        if (wasMaximized == maximized)
            return null;
        return maximized ? PetCue.WindowMaximized : PetCue.WindowRestored;
    }
}
