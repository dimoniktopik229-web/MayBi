using System.Windows;
using System.Windows.Media;

namespace MayBi;

public sealed partial class OverlayWindow
{
    internal DesktopPreviewLayer? DesktopPreviewOutline(Rect display)
    {
        if (!IsVisible || IsExpanded || IsPeeking || AssistantPeeking || IsAnimating || TuckMoving || Opacity <= 0)
            return null;
        var contour = VisibleContour;
        var local = contour.Bounds;
        if (local.IsEmpty || local.Width <= 0 || local.Height <= 0) return null;
        var screen = new Rect(PointToScreen(local.TopLeft), PointToScreen(local.BottomRight));
        if (!display.IntersectsWith(screen)) return null;

        // Reuse the painted shell geometry and material without rendering the
        // compact header, whose text can contain media or notification content.
        var fill = IslandMaterialActive || surface.Fill is not (SolidColorBrush or GradientBrush)
            ? SurfaceMaterial.GlassIsland : surface.Fill.CloneCurrentValue();
        var drawing = new DrawingGroup { Opacity = Opacity };
        using (var context = drawing.Open())
        {
            context.DrawGeometry(fill, null, contour);
            if (surface.GlassStyle && !Motion.SimplifyEffects) SurfaceMaterial.Edge(context, contour);
        }
        var image = new DrawingImage(drawing);
        image.Freeze();
        return new(screen, image);
    }
}
