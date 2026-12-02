using System.Globalization;

namespace MayBi;

internal static class DiskActivityText
{
    internal static string Percent(double? value)
    {
        if(MayFinderEdgeMetrics.Percent(value) is not double percent)return "—";
        return percent>0&&percent<.1?"<"+(0.1).ToString("0.#",CultureInfo.CurrentCulture)+"%":percent.ToString("0.#",CultureInfo.CurrentCulture)+"%";
    }
}
