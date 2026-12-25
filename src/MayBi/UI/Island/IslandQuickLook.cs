using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace MayBi;

// Space over a file of the shelf or an entry of the clipboard shows it large.
public sealed partial class OverlayWindow
{
    // The island stays open behind the quick look and takes the keyboard back afterwards.
    private Action HoldForQuickLook()
    {
        quickAccessPickerDepth++;
        return () =>
        {
            quickAccessPickerDepth = Math.Max(0, quickAccessPickerDepth - 1);
            if (!app.Quitting && expanded && IsVisible) Activate();
        };
    }

    private void LookAtShelf(string path) =>
        app.LookAtFiles(app.Productivity.Shelf.Where(file => QuickLook.FileOf(file.Path) != null).Select(file => file.Path), path, HoldForQuickLook());

    private void LookAtClip(ClipItem clip)
    {
        var rows = VisibleClipRows().Select(row => row.Item).ToArray();
        app.LookAt(rows.Select(ClipLook).ToArray(), Math.Max(0, Array.FindIndex(rows, row => row.Id == clip.Id)), HoldForQuickLook());
    }

    private QuickLookItem ClipLook(ClipItem clip)
    {
        var p = app.Productivity;
        if (clip.Kind != "image")
        {
            if (!clip.Text.Contains('\n') && QuickLook.FileOf(clip.Text) is { } path) return QuickLook.File(path);
            string line = clip.Label.Trim();
            return new(line.Length > 80 ? line[..80] + "…" : line, () => Task.FromResult(new QuickLookView(null, clip.Text, Localization.Format("{0} characters", clip.Text.Length))),
                _ => Task.FromResult<System.Windows.Media.Imaging.BitmapSource?>(null), "Copy", () => p.TryCopyClip(clip));
        }
        return new(Localization.Text("Picture from the clipboard"), () =>
        {
            var image = p.LoadClipImage(clip);
            string detail = p.GetClipImageInfo(clip) is { } info ? ProgressText.Bytes(info.Bytes) + ", " + info.Width + " × " + info.Height : "";
            return Task.FromResult(new QuickLookView(image, null, detail));
        }, pixels => Task.FromResult(p.LoadClipImage(clip, pixels)), "Copy", () => p.TryCopyClip(clip));
    }
}
