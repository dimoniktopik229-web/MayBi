using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace MayBi;

// Invoked by an isolated Settings catalogue audit. The existing
// --settings-accessibility-check flag supplies high contrast and 150% text.
internal static class SettingsEditorLayoutDiagnostics
{
    internal static async Task Run(SettingsWindow window,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Settings editor fixtures require an isolated profile.");
        const BindingFlags hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        var type=typeof(SettingsWindow);
        var preferred=type.GetField("preferredWorkspaceEditorWidth",hidden)!;
        var fitting=type.GetField("fittingBounds",hidden)!;
        var refresh=(Action)type.GetField("refreshSettingsLayout",hidden)!.GetValue(window)!;
        var page=(Panel)type.GetField("page",hidden)!.GetValue(window)!;
        string originalCategory=(string)type.GetField("current",hidden)!.GetValue(window)!;
        double originalWidth=window.Width,originalHeight=window.Height;
        object? originalPreferred=preferred.GetValue(window);
        bool originalFitting=(bool)fitting.GetValue(window)!;
        fitting.SetValue(window,true);
        try
        {
            window.OpenCategory("MayDock");
            await Settle(window);
            var tile=SettingsWindow.SettingTree(page).OfType<Expander>()
                .Single(item=>UI.Identity(item)=="section:MayDock");
            tile.IsExpanded=true;
            await Settle(window);
            var editor=Diagnostics.Descendants(window).OfType<Border>()
                .Single(item=>UI.Identity(item)=="settings-editor");
            var viewport=Diagnostics.Descendants(editor).OfType<ScrollViewer>()
                .Single(item=>UI.Identity(item)=="settings-editor-viewport");
            var splitter=Diagnostics.Descendants(window).OfType<GridSplitter>()
                .Single(item=>UI.Identity(item)=="settings-editor-resize");
            check("Settings editor exposes an accessible keyboard and pointer splitter",
                splitter.IsVisible&&splitter.Focusable&&splitter.KeyboardIncrement>0&&
                splitter.ResizeDirection==GridResizeDirection.Columns&&
                AutomationProperties.GetName(splitter).Length>0);
            foreach(double width in new[]{660d,1600d})
            {
                window.Width=width;window.Height=760;
                preferred.SetValue(window,width==660?260d:1060d);
                refresh();await Settle(window);
                // The mockups keep one setting per row at every width.
                var rows=Diagnostics.Descendants(editor).OfType<ComboBox>()
                    .Where(box=>box.IsVisible&&UI.Identity(box) is "Dock icon style" or "Dock icon color")
                    .Select(box=>box.TranslatePoint(new Point(),editor).Y).ToArray();
                check($"Settings editor keeps one setting per row at {width:0}px",
                    rows.Length==2&&Math.Abs(rows[0]-rows[1])>20);
                var overflows=Diagnostics.Descendants(viewport).OfType<Control>()
                    .Where(item=>item.IsVisible&&item.ActualWidth>0&&item is CheckBox or ComboBox or Slider or TextBox)
                    .Where(item=>
                    {
                        Point origin=item.TranslatePoint(new Point(),viewport);
                        return origin.X<-.5 || origin.X+item.ActualWidth>viewport.ActualWidth+.5;
                    }).Select(UI.Identity).ToArray();
                check($"Settings editor controls fit horizontally at {width:0}px, text {Accessibility.TextScale:0.0}×: "+
                    string.Join(", ",overflows),overflows.Length==0&&viewport.ScrollableWidth==0);
                var toggle=Diagnostics.Descendants(editor).OfType<CheckBox>()
                    .First(item=>UI.Identity(item)=="Enable MayDock");
                bool? before=toggle.IsChecked;
                var preview=Diagnostics.Descendants(editor).OfType<Button>()
                    .Single(item=>UI.Identity(item)=="preview:MayDockEnabled");
                preview.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Settle(window);
                check("Preview selection preserves the setting value and reports selection, without disclosure state",
                    toggle.IsChecked==before&&AutomationProperties.GetItemStatus(preview)==Localization.Text("Selected"));
                StartVisualDiagnostics.Save(window,Path.Combine(directory,$"settings-editor-{width:0}-text-{Accessibility.TextScale:0.0}.png"),1);
            }
            double beforeKeyboard=editor.ActualWidth;
            splitter.Focus();
            splitter.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(splitter)!,
                Environment.TickCount,Key.Left){RoutedEvent=Keyboard.KeyDownEvent});
            await Settle(window);
            splitter.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(splitter)!,
                Environment.TickCount,Key.Left){RoutedEvent=Keyboard.KeyUpEvent});
            await Settle(window);
            check("Settings editor responds to arrow keys and remembers the resized width",
                editor.ActualWidth>beforeKeyboard&&(double?)preferred.GetValue(window)>1060d);
            // A temporary narrow size must clamp, then restore the chosen width.
            preferred.SetValue(window,800d);refresh();await Settle(window);
            double chosen=editor.ActualWidth;
            window.Width=660;await Settle(window);
            window.Width=1600;await Settle(window);
            check("Settings editor retains the chosen width across temporary narrow sizing",
                Math.Abs(chosen-editor.ActualWidth)<1&&(double?)preferred.GetValue(window)==800d);
            window.OpenCategory("MayStage");window.OpenCategory("MayDock");await Settle(window);
            check("Settings editor width survives category changes",(double?)preferred.GetValue(window)==800d);
        }
        finally
        {
            preferred.SetValue(window,originalPreferred);
            window.Width=originalWidth;window.Height=originalHeight;
            window.OpenCategory(originalCategory);refresh();await Settle(window);
            fitting.SetValue(window,originalFitting);
        }
    }

    private static async Task Settle(Window window)
    {
        await window.Dispatcher.InvokeAsync(window.UpdateLayout,DispatcherPriority.ApplicationIdle);
        await window.Dispatcher.InvokeAsync(window.UpdateLayout,DispatcherPriority.ApplicationIdle);
    }
}
