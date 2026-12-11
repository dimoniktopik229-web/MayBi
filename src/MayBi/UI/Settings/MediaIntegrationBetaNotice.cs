using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace MayBi;

internal static class MediaIntegrationBetaNotice
{
    internal static void Append(TextBlock caption,bool light)
    {
        caption.Inlines.Add(new Run(" "));
        caption.Inlines.Add(new Run(Localization.Text("(Beta version, not recommended)"))
        {
            Foreground=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush(light?"#B42318":"#FF8585")
        });
    }
}
