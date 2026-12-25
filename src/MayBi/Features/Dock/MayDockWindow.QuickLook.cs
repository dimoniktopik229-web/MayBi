using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace MayBi;

internal sealed partial class MayDockWindow
{
    // A file among the icons is shown large by Space: under the pointer, or when the arrow keys stand on it.
    private void WireLook(FrameworkElement tile, Func<Shortcut> shortcut, IReadOnlyList<Shortcut>? row = null, Action? before = null)
    {
        if (coordinator.Fixture) return;
        void Look()
        {
            if (QuickLook.FileOf(shortcut()) is not { } path) return;
            before?.Invoke();
            HideName(true);
            var files = (row ?? app.Settings.MayDockPins).Select(QuickLook.FileOf).OfType<string>();
            app.LookAtFiles(files, path);
        }
        bool Wanted() => !Dragging && QuickLook.FileOf(shortcut()) != null;
        QuickLookKey.Shared.Watch(tile, Wanted, Look);
        tile.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Space || Keyboard.Modifiers != ModifierKeys.None || !Wanted()) return;
            e.Handled = true;
            Look();
        };
    }
}
