using System;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class CompactWidgetStyleTests
{
    internal static void Run(Action<string, Action> test)
    {
        static void Assert(bool value, string message) { if (!value) throw new Exception(message); }
        test("Old widget profiles retain the standard card and invalid styles recover safely", () =>
        {
            foreach (string json in new[] { "{}", "{\"Style\":\"unknown\"}", "{\"Style\":null}" })
            {
                var widget = JsonSerializer.Deserialize<CustomWidgetDefinition>(json)!;
                var settings = new Settings { CustomIslandWidgets = [widget] };
                settings.Normalize();
                Assert(ReadStyle(widget) == "Standard", "Existing or invalid style must keep the original card.");
            }
            foreach (string style in new[] { "Segmented", "Minimal" })
            {
                var widget = WithStyle(style);
                var settings = new Settings { CustomIslandWidgets = [widget] }; settings.Normalize();
                var restored = JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!; restored.Normalize();
                Assert(ReadStyle(restored.CustomIslandWidgets.Single()) == style, "Profile persistence lost the chosen style.");
            }
        });
        test("Compact cards fit supported widths and keep semantic icons with every meter choice", () =>
        {
            foreach (string style in new[] { "Segmented", "Minimal" })
            foreach (int width in new[] { 160, 180, 220, 340 })
            foreach (string meter in new[] { "Fill", "Ring", "Numbers" })
            {
                var widget = WithStyle(style); widget.Width = width; widget.Presentation = meter;
                var card = new CustomWidgetCard(widget, MayFinderAppearance.For(new Settings()));
                card.UpdateValues(_ => "100%", _ => 100, false);
                card.Body.Measure(new(width, double.PositiveInfinity));
                card.Body.Arrange(new Rect(0, 0, width, card.Body.DesiredSize.Height));
                var nodes = Descendants(card.Body).OfType<FrameworkElement>().ToArray();
                Assert(nodes.Count(node => AutomationProperties.GetAutomationId(node).StartsWith("custom-widget-icon:", StringComparison.Ordinal)) == 4,
                    "A meter replaced a semantic icon.");
                Assert(nodes.Where(node => AutomationProperties.GetAutomationId(node).StartsWith("custom-widget-tile:", StringComparison.Ordinal))
                    .All(tile => tile.ActualWidth >= 60 && tile.ActualWidth <= 100 && tile.ActualHeight == tile.ActualWidth), "Compact blocks must remain readable squares.");
                Assert(card.Body.DesiredSize.Width <= width, "Compact blocks overflow their saved width.");
                Assert(nodes.OfType<WidgetVectorMeter>().Count() == (meter == "Ring" ? 4 : 0), "Ring selection was ignored.");
            }
        });
        test("Compact fills reject missing and invalid samples and distinguish empty from full", () =>
        {
            foreach (string style in new[] { "Segmented", "Minimal" })
            {
                var widget = WithStyle(style); widget.Blocks = ["cpu"];
                var card = new CustomWidgetCard(widget, MayFinderAppearance.For(new Settings()));
                var fill = Descendants(card.Body).OfType<FrameworkElement>()
                    .Single(node => AutomationProperties.GetAutomationId(node) == "custom-widget-fill:cpu");
                card.UpdateValues(_ => "0%", _ => 0, false); var empty = Pixels(fill);
                card.UpdateValues(_ => "100%", _ => 100, false); var full = Pixels(fill);
                Assert(!empty.SequenceEqual(full), "Empty and full meters render identically.");
                foreach (double? sample in new double?[] { null, double.NaN, double.PositiveInfinity })
                {
                    card.UpdateValues(_ => "—", _ => sample, false);
                    Assert(fill.Visibility == Visibility.Collapsed, "An unavailable sample left a misleading fill.");
                }
                card.UpdateValues(_ => "100%", _ => 1000, false);
                Assert(Pixels(fill).SequenceEqual(full), "Out-of-range readings must clamp to the full meter.");
                card.UpdateValues(_ => "0%", _ => -10, false);
                Assert(Pixels(fill).SequenceEqual(empty), "Negative readings must clamp to an empty meter.");
            }
        });
        test("High contrast meters retain a visible difference between empty and full", () =>
        {
            foreach(bool segmented in new[]{true,false})
                Assert(!HighContrastPixels(typeof(WidgetCompactFill),segmented,0).SequenceEqual(HighContrastPixels(typeof(WidgetCompactFill),segmented,100)),
                    "High contrast fill lost its readable level.");
            Assert(!HighContrastPixels(typeof(WidgetVectorMeter),true,0).SequenceEqual(HighContrastPixels(typeof(WidgetVectorMeter),true,100)),
                "High contrast ring lost its readable level.");
        });
    }

    private static string? ReadStyle(CustomWidgetDefinition widget) =>
        (string?)(typeof(CustomWidgetDefinition).GetProperty("Style")?.GetValue(widget)
            ?? throw new Exception("Widget styles have not been implemented."));

    private static CustomWidgetDefinition WithStyle(string style) => JsonSerializer.Deserialize<CustomWidgetDefinition>(
        "{\"Style\":\"" + style + "\",\"Blocks\":[\"cpu\",\"ram\",\"disk\",\"disk-activity\"],\"MetricFill\":true}")!;

    private static byte[] Pixels(FrameworkElement element)
    {
        element.Measure(new(80, 80)); element.Arrange(new Rect(0, 0, 80, 80)); element.UpdateLayout();
        var bitmap = new RenderTargetBitmap(80, 80, 96, 96, PixelFormats.Pbgra32); bitmap.Render(element);
        var pixels = new byte[80 * 80 * 4]; bitmap.CopyPixels(pixels, 80 * 4, 0); return pixels;
    }

    private static byte[] HighContrastPixels(Type renderer,bool mode,double value)
    {
        var draw=renderer.GetMethod("Draw",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)
            ??throw new Exception("An explicit high contrast meter renderer is required.");
        var visual=new DrawingVisual();
        using(var context=visual.RenderOpen())draw.Invoke(null,[context,new Size(80,80),value,Brushes.White,mode,true]);
        var bitmap=new RenderTargetBitmap(80,80,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);
        var pixels=new byte[80*80*4];bitmap.CopyPixels(pixels,80*4,0);return pixels;
    }

    internal static System.Collections.Generic.IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        yield return root;
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            foreach (var child in Descendants(VisualTreeHelper.GetChild(root, index))) yield return child;
    }
}
