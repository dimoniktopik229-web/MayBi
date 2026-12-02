using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal static class IslandSettingsPreviewDesktop
{
    internal static Border Create(FrameworkElement content)=>new()
    {
        MinHeight=224, Padding=new(10), CornerRadius=new(10), BorderThickness=new(1),
        BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.LineSoft,
        Background=Accessibility.HighContrast?SystemColors.WindowBrush:
            new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Bottom},
        Child=content
    };
}
