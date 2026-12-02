using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal sealed partial class MayBiTools
{
    private PhonePackageSelection? desktopPhonePackage;
    private CancellationTokenSource? desktopPackageBuild;
    private int phonePackageReviewRevision;
    private string phonePackageName = "MayBi-Files";
    private int phonePackageExpiryMinutes;
    private long phonePackageLimit = 256 * PhoneFilePackage.Mebibyte;
    private static readonly int[] PhonePackageLimits = [64, 256, 512];

    internal async Task ReviewShelfPhonePackage(IEnumerable<string> paths)
    {
        if (desktopTransfer?.IsActive == true || desktopPackageBuild != null)
        {
            App.Notify(Localization.Text("Phone transfer"), Localization.Text("Finish or cancel the current transfer first."));
            OpenPage("tools-phone");
            return;
        }
        int revision = ++phonePackageReviewRevision;
        string[] selected = paths.ToArray();
        try
        {
            var package = await Task.Run(() => PhoneFilePackage.Inspect(selected));
            if (IsDisposed || revision != phonePackageReviewRevision || desktopTransfer?.IsActive == true || desktopPackageBuild != null) return;
            if (desktopTransfer != null) DesktopCancelTransfer();
            desktopPhonePackage = package;
            phonePackageName = "MayBi-" + DateTime.Now.ToString("yyyyMMdd-HHmm");
            phonePackageExpiryMinutes = Math.Clamp(App.Settings.PhoneTransferExpiryMinutes, 1, 30);
            phonePackageLimit = (package.TotalBytes < 256 * PhoneFilePackage.Mebibyte ? 256 : 512) * PhoneFilePackage.Mebibyte;
            desktopPhoneStatus = "";
            phoneReceiveSelected = false;
            OpenPage("tools-phone");
        }
        catch (Exception ex)
        {
            if (!IsDisposed && revision == phonePackageReviewRevision) App.Notify(Localization.Text("Phone package"), CaptureError(ex));
        }
    }

    private FrameworkElement PhonePackageReview(PhonePackageSelection selection)
    {
        var panel = new StackPanel();
        panel.Children.Add(DesktopCaption("Phone package", 15));
        panel.Children.Add(DesktopCaption("Review the ZIP contents, then start sharing on your local network.", 11, true));
        var files = new StackPanel { Margin = new(0, 5, 0, 5) };
        foreach (var item in selection.Items)
        {
            var line = new DockPanel { Margin = new(0, 2, 0, 2) };
            var size = UI.Text(FormatPhonePackageBytes(item.Bytes), 11, MayFinderAppearance.Muted);
            size.Margin = new(8, 0, 0, 0);
            DockPanel.SetDock(size, Dock.Right);
            line.Children.Add(size);
            line.Children.Add(new TextBlock { Text = item.EntryName, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap, ToolTip = item.EntryName, Foreground = MayFinderAppearance.Ink });
            files.Children.Add(line);
        }
        var scroll = new ScrollViewer { Content = files, MaxHeight = 143, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        UI.LocalizedName(scroll, "Files reviewed for this ZIP");
        panel.Children.Add(scroll);
        panel.Children.Add(UI.Text(Localization.Format("{0} files · {1} before compression", selection.Items.Length, FormatPhonePackageBytes(selection.TotalBytes)), 12, MayFinderAppearance.Ink));
        var name = UI.Input("Archive file name", phonePackageName);
        name.MaxLength = 100;
        name.Margin = new(0, 3, 0, 6);
        panel.Children.Add(DesktopCaption("Archive file name", 11, true));
        panel.Children.Add(name);
        var minutes = new ComboBox { ItemsSource = Enumerable.Range(1, 30).Select(v => Localization.Format("{0} min", v)).ToArray(), SelectedIndex = phonePackageExpiryMinutes - 1, MinHeight = 30 };
        UI.LocalizedName(minutes, "Phone package link lifetime");
        var limits = new ComboBox { ItemsSource = PhonePackageLimits.Select(v => Localization.Format("{0} MiB", v)).ToArray(), SelectedIndex = Array.IndexOf(PhonePackageLimits, (int)(phonePackageLimit / PhoneFilePackage.Mebibyte)), MinHeight = 30 };
        UI.LocalizedName(limits, "Phone package size limit");
        panel.Children.Add(SecondaryRow(true, SecondaryField("Phone package link lifetime", minutes), SecondaryField("Phone package size limit", limits)));
        name.TextChanged += (_, _) => phonePackageName = name.Text;
        minutes.SelectionChanged += (_, _) => { if (minutes.SelectedIndex >= 0) phonePackageExpiryMinutes = minutes.SelectedIndex + 1; };
        limits.SelectionChanged += (_, _) => { if (limits.SelectedIndex >= 0) phonePackageLimit = PhonePackageLimits[limits.SelectedIndex] * PhoneFilePackage.Mebibyte; };
        return DesktopCard(panel);
    }

    private static string FormatPhonePackageBytes(long bytes) => bytes < PhoneFilePackage.Mebibyte
        ? Localization.Format("{0:N0} bytes", bytes)
        : Localization.Format("{0:0.##} MiB", (double)bytes / PhoneFilePackage.Mebibyte);

    private void ClearPhonePackage()
    {
        phonePackageReviewRevision++;
        desktopPhonePackage = null;
        desktopPackageBuild?.Cancel();
    }

    private async Task DesktopStartPackageTransfer(PhonePackageSelection selection)
    {
        if (desktopPackageBuild != null || desktopTransfer?.IsActive == true || !ReferenceEquals(selection, desktopPhonePackage)) return;
        if (App.DiagnosticMode)
        {
            desktopPhoneStatus = Localization.Text("Network sharing requires an explicit live user action.");
            return;
        }
        if (!PhoneFilePackage.TryName(phonePackageName, out string? name))
        {
            desktopPhoneStatus = Localization.Text("Enter a valid archive file name.");
            return;
        }
        if (desktopTransfer != null) DesktopCancelTransfer();
        long limit = phonePackageLimit;
        int minutes = phonePackageExpiryMinutes;
        using var cancellation = new CancellationTokenSource();
        desktopPackageBuild = cancellation;
        desktopPhoneStatus = Localization.Text("Preparing ZIP archive…");
        desktopPhoneRefresh?.Invoke();
        FileStream? package = null;
        try
        {
            package = await Task.Run(() => PhoneFilePackage.Create(selection, limit, cancellation.Token), cancellation.Token);
            if (IsDisposed || cancellation.IsCancellationRequested || !ReferenceEquals(selection, desktopPhonePackage)) return;
            desktopPhoneCompletionReported = false;
            desktopTransfer = new PhoneFileTransfer(package, name!, TimeSpan.FromMinutes(minutes));
            package = null;
            desktopTransfer.Changed += DesktopTransferChanged;
            desktopPhoneStatus = Localization.Text("Waiting for your phone");
            DesktopTransferChanged();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { if (!IsDisposed) desktopPhoneStatus = CaptureError(ex); }
        finally
        {
            package?.Dispose();
            desktopPackageBuild = null;
            if (!IsDisposed) desktopPhoneRefresh?.Invoke();
        }
    }
}
