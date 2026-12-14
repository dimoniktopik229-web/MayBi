using System.Windows;
using System.Windows.Media;

namespace MayBi;

// What the frame glow needs from the capsules: their outline as drawn now, smart-hide slide included.
internal sealed partial class MayFinderWindow
{
    internal static Geometry FrameGlowContour(Window window)=>SmartContour(window);
    internal static double FrameGlowSlide(Window window)=>window.Content is SurfaceBorder border&&border.RenderTransform is TranslateTransform slide?slide.Y:0;
}
