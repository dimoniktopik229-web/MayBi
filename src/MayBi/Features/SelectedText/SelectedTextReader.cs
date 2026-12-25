using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace MayBi;

internal enum SelectedTextStatus
{
    Ready,
    // The program shares its text, but nothing is selected now.
    Nothing,
    // The program does not share its text with Windows: there is nothing to work with.
    NotProvided,
    Password,
    TooLong
}

// Bounds, FirstLine and LastLine are physical pixels of the whole desktop and hold only the visible part.
// All three are empty when the program does not say where the text is.
internal sealed record SelectedText(string Text, Rectangle Bounds, Rectangle FirstLine, Rectangle LastLine, bool CanReplace, IntPtr Window)
{
    internal TextPattern? Source { get; init; }
}

internal sealed record SelectedTextReading(SelectedTextStatus Status, SelectedText? Selection = null);

// Reads the selection through Windows UI Automation, the way screen readers do: no key is pressed for the
// person, the clipboard is not touched and focus stays where it is. Every call waits for the other program,
// so call this only from a worker thread.
internal static class SelectedTextReader
{
    internal const int MaximumText = 200_000;
    private const int MaximumDepth = 24;

    internal static SelectedTextReading Read(IntPtr window, Point? pointer)
    {
        bool provided = false;
        // The focused control is the usual owner. A page or a document can hold a selection without having the focus.
        foreach (var find in new Func<AutomationElement?>[]
                 {
                     () => AutomationElement.FocusedElement,
                     () => pointer is { } p ? AutomationElement.FromPoint(new System.Windows.Point(p.X, p.Y)) : null
                 })
        {
            try
            {
                var element = find();
                for (int depth = 0; element != null && depth < MaximumDepth; depth++)
                {
                    var info = element.Current;
                    if (info.ProcessId == Environment.ProcessId) break;
                    if (info.IsPassword) return new(SelectedTextStatus.Password);
                    if (element.TryGetCurrentPattern(TextPattern.Pattern, out object found) && found is TextPattern pattern)
                    {
                        provided = true;
                        if (Describe(element, pattern, window) is { } reading) return reading;
                    }
                    if (info.NativeWindowHandle != 0 && new IntPtr(info.NativeWindowHandle) == window) break;
                    element = TreeWalker.RawViewWalker.GetParent(element);
                }
            }
            catch (Exception error) when (Expected(error)) { /* The control closed or refused: try the next place. */ }
        }
        return new(provided ? SelectedTextStatus.Nothing : SelectedTextStatus.NotProvided);
    }

    // The same text is still selected; with place it must not have moved either. null: the program did not answer.
    internal static bool? Unchanged(SelectedText selection, bool place)
    {
        try
        {
            if (selection.Source is not { } pattern) return null;
            var ranges = Selected(pattern);
            return Text(ranges) == selection.Text && (!place || Lines(ranges).Bounds == selection.Bounds);
        }
        catch (Exception error) when (Expected(error)) { return null; }
    }

    private static SelectedTextReading? Describe(AutomationElement element, TextPattern pattern, IntPtr window)
    {
        var ranges = Selected(pattern);
        string text = Text(ranges);
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (text.Length > MaximumText) return new(SelectedTextStatus.TooLong);
        var (bounds, first, last) = Lines(ranges);
        // A browser may know the words a moment before it knows where they are.
        for (int wait = 0; bounds.IsEmpty && wait < 3; wait++) { System.Threading.Thread.Sleep(50); (bounds, first, last) = Lines(ranges); }
        return new(SelectedTextStatus.Ready,
            new SelectedText(text, bounds, first, last, ranges.Length == 1 && Editable(element, ranges[0]), window) { Source = pattern });
    }

    private static TextPatternRange[] Selected(TextPattern pattern) =>
        pattern.GetSelection().Where(range => range.GetText(1).Length > 0).ToArray();

    // U+FFFC stands for a picture inside the text.
    private static string Text(TextPatternRange[] ranges) =>
        string.Join("\n", ranges.Select(range => range.GetText(MaximumText + 1))).Replace("\uFFFC", "");

    private static bool Editable(AutomationElement element, TextPatternRange range)
    {
        if (!element.Current.IsEnabled) return false;
        if (range.GetAttributeValue(TextPattern.IsReadOnlyAttribute) is bool readOnly) return !readOnly;
        return element.TryGetCurrentPattern(ValuePattern.Pattern, out object value) && !((ValuePattern)value).Current.IsReadOnly;
    }

    private static (Rectangle Bounds, Rectangle First, Rectangle Last) Lines(TextPatternRange[] ranges) =>
        Lines(ranges.SelectMany(range => range.GetBoundingRectangles()));

    // Programs give one rectangle per piece of a line. Pieces that share most of their height are one line.
    internal static (Rectangle Bounds, Rectangle First, Rectangle Last) Lines(IEnumerable<System.Windows.Rect> pieces)
    {
        var parts = pieces.Where(r => !r.IsEmpty && r.Width > 0 && r.Height > 0 && double.IsFinite(r.X + r.Y + r.Width + r.Height))
            .Select(r => Rectangle.FromLTRB((int)Math.Floor(r.Left), (int)Math.Floor(r.Top), (int)Math.Ceiling(r.Right), (int)Math.Ceiling(r.Bottom)))
            .ToArray();
        if (parts.Length == 0) return default;
        var bounds = parts.Aggregate(Rectangle.Union);
        Rectangle Line(Rectangle seed) => parts
            .Where(p => Math.Min(p.Bottom, seed.Bottom) - Math.Max(p.Top, seed.Top) > Math.Min(p.Height, seed.Height) / 2)
            .Aggregate(seed, Rectangle.Union);
        return (bounds, Line(parts.MinBy(p => p.Top)), Line(parts.MaxBy(p => p.Bottom)));
    }

    private static bool Expected(Exception error) => error is ElementNotAvailableException or ElementNotEnabledException
        or InvalidOperationException or ArgumentException or NotSupportedException or NotImplementedException
        or TimeoutException or UnauthorizedAccessException or System.Runtime.InteropServices.ExternalException;
}
