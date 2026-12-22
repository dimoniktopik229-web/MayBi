using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

internal sealed partial class MayBiTools
{
    private PhoneUploadSession? phoneUpload;
    private string phoneUploadFolder = "", phoneUploadStatus = "";
    private int phoneUploadReportedCount;
    internal static Rect WorkspacePreviewBounds(WorkspaceApp entry, DesktopScreen? screen = null)
    {
        if (entry.Maximized) return new(0, 0, 1, 1);
        if (screen != null && !screen.Work.IsEmpty && screen.Work.Width > 0 && screen.Work.Height > 0)
        {
            var work = screen.Work; var restored = WorkspaceLayout.Restore(entry, screen);
            return new((restored.X - work.X) / work.Width, (restored.Y - work.Y) / work.Height, restored.Width / work.Width, restored.Height / work.Height);
        }
        if (!WorkspaceLayout.Finite(entry)) return new(.1, .1, .6, .7);
        double width = Math.Clamp(entry.Width, .04, 1), height = Math.Clamp(entry.Height, .04, 1);
        return new(Math.Clamp(entry.X, 0, 1 - width), Math.Clamp(entry.Y, 0, 1 - height), width, height);
    }
    private FrameworkElement WorkspacePreview(SavedWorkspace workspace)
    {
        var p = new StackPanel(); p.Children.Add(DesktopCaption("Saved window layout", 12));
        p.Children.Add(DesktopCaption("Schematic only. Restoring reopens apps and positions windows; documents and tabs are not restored.", 11, true));
        var screens = App.DiagnosticMode ? Array.Empty<DesktopScreen>() : WorkspaceService.Screens().ToArray(); int number = 0;
        foreach (var group in workspace.Apps.Take(WorkspaceService.MaximumApps).GroupBy(a => a.Monitor))
        {
            number++; var screen = screens.FirstOrDefault(s => s.Id == group.Key);
            string suffix = App.DiagnosticMode ? "" : screen == null ? " · " + Localization.Text("Display disconnected · primary fallback") : "";
            p.Children.Add(UI.Text(Localization.Text("Display") + " " + number + suffix, 11, MayFinderAppearance.Muted));
            var target = screens.Length > 0 ? WorkspaceLayout.Target(group.Key, screens) : null;
            // Preserve the work area's aspect ratio, including rotated displays.
            double ratio = target != null && target.Work.Width > 0 && target.Work.Height > 0 ? target.Work.Width / target.Work.Height : 16d / 9;
            double width = Math.Min(320, 200 * ratio), height = width / ratio;
            // Keep the established 320 × 180 synthetic fixture.
            var canvas = new Canvas { Width = width, Height = height, Background = UI.Brush("#151A21"), ClipToBounds = true };
            int index = 0;
            foreach (var entry in group)
            {
                var r = WorkspacePreviewBounds(entry, target); bool unavailable = !App.DiagnosticMode && Path.IsPathFullyQualified(entry.Path) && !entry.Path.StartsWith("\\\\", StringComparison.Ordinal) && !File.Exists(entry.Path);
                var window = new Border { Width = r.Width * width, Height = r.Height * height, CornerRadius = new(3), BorderThickness = new(1), BorderBrush = unavailable ? UI.Brush("#F6B978") : UI.Brush("#A0D9D0"), Background = UI.Brush(index++ % 2 == 0 ? "#29413F" : "#303B50"), Padding = new(4), ToolTip = entry.Title };
                var caption = new TextBlock { Text = Path.GetFileNameWithoutExtension(entry.Path) + (unavailable ? " · " + Localization.Text("Unavailable") : ""), Foreground = Brushes.White, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap };
                // EnumWindows captures the foremost windows first. Draw those above the later windows.
                window.Child = caption; Canvas.SetLeft(window, r.X * width); Canvas.SetTop(window, r.Y * height); Panel.SetZIndex(window, -index); canvas.Children.Add(window);
            }
            p.Children.Add(new Viewbox { Child = canvas, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Stretch, MaxHeight = 200, Margin = new(0, 5, 0, 8) });
        }
        return p;
    }
    private FrameworkElement PhoneUploadPanel(ToolPageNavigation? navigation)
    {
        var body = new StackPanel();
        body.Children.Add(PhoneSelection("folder", "Choose folder…", phoneUploadFolder.Length > 0 ? phoneUploadFolder : Localization.Text("No receive folder selected"), phoneUploadFolder, () =>
        {
            using var suspension = navigation?.SuspendForPicker();
            var dialog = new Microsoft.Win32.OpenFolderDialog { Title = Localization.Text("Choose receive folder") };
            if (dialog.ShowDialog() != true || navigation?.IsCurrent == false) return;
            ClosePhoneUpload(); phoneUploadFolder = dialog.FolderName; phoneUploadStatus = ""; Navigate(navigation, "tools-phone");
        }));
        var state = UI.Text("", 12, MayFinderAppearance.Muted); state.Margin = new(0, 4, 0, 4);
        var start = DesktopButton("Start receiving", () =>
        {
            if (App.DiagnosticMode) { phoneUploadStatus = Localization.Text("Network sharing requires an explicit live user action."); state.Text = phoneUploadStatus; state.Visibility = Visibility.Visible; return; }
            if (phoneUploadFolder.Length == 0) return;
            try
            {
                ClosePhoneUpload(); phoneUploadReportedCount = 0;
                phoneUpload = new(phoneUploadFolder, TimeSpan.FromMinutes(Math.Clamp(App.Settings.PhoneTransferExpiryMinutes, 1, 60)));
                phoneUpload.Changed += PhoneUploadChanged; phoneUploadStatus = ""; Navigate(navigation, "tools-phone");
            }
            catch (Exception ex) { phoneUploadStatus = ex.Message; state.Text = phoneUploadStatus; state.Visibility = Visibility.Visible; }
        });
        body.Children.Add(start); body.Children.Add(state);
        var links = new StackPanel(); body.Children.Add(links);
        if (phoneUpload is { IsActive: true } session)
            links.Children.Add(PhoneConnection(session.Urls, session.Expires, "No private Wi-Fi address found. Connect both devices to a trusted local network."));
        var stop = DesktopButton("Stop receiving", () =>
        {
            ClosePhoneUpload(); phoneUploadStatus = Localization.Text("Receiver stopped"); Navigate(navigation, "tools-phone");
        });
        body.Children.Add(stop);
        body.Children.Add(PhoneTransferDetails("Choose a folder and explicitly start a temporary receiver. Up to 64 MB per file, 20 files and 256 MB per session. Incoming files are never opened or overwritten.",
            "Anyone with this secret link can upload within the limits until it expires. HTTP does not encrypt file contents. No internet forwarding or firewall changes are made."));
        void Refresh()
        {
            var upload = phoneUpload; bool active = upload?.IsActive == true;
            start.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
            start.IsEnabled = phoneUploadFolder.Length > 0 && !active;
            stop.Visibility = links.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
            if (upload == null) state.Text = phoneUploadStatus;
            else
            {
                string count = Localization.Format("Received files: {0}", upload.ReceivedCount) + (upload.LastName.Length > 0 ? " · " + upload.LastName : "");
                state.Text = active ? count : Localization.Text(DateTimeOffset.UtcNow >= upload.Expires ? "Sharing link expired" : "Receiver stopped") + (upload.ReceivedCount > 0 ? "\n" + count : "");
            }
            state.Visibility = state.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; timer.Tick += (_, _) => Refresh();
        body.Loaded += (_, _) => { desktopPhoneRefresh -= Refresh; desktopPhoneRefresh += Refresh; timer.Start(); Refresh(); };
        body.Unloaded += (_, _) => { desktopPhoneRefresh -= Refresh; timer.Stop(); };
        Refresh(); return body;
    }
    private void PhoneUploadChanged()
    {
        if (IsDisposed) return;
        if (!App.Dispatcher.CheckAccess()) { App.Dispatcher.BeginInvoke(PhoneUploadChanged); return; }
        desktopPhoneRefresh?.Invoke();
        while (phoneUpload != null && phoneUpload.Arrivals.TryDequeue(out var arrived)) AddDownload("Phone", arrived);
        if (phoneUpload != null && phoneUpload.ReceivedCount > phoneUploadReportedCount)
        { phoneUploadReportedCount = phoneUpload.ReceivedCount; RecordLocalActivity("phone-received"); }
    }
    private void ClosePhoneUpload()
    {
        if (phoneUpload == null) return;
        phoneUpload.Changed -= PhoneUploadChanged; phoneUpload.Dispose(); phoneUpload = null;
    }
}
