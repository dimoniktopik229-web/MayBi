using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using QRCoder;
using ZXing;

namespace MayBi;

internal static class CaptureQr
{
    internal const int MaximumBytes = 2000;
    internal const int MaximumScanSide = 2048;

    internal static BitmapSource Create(string content, int size)
    {
        if (string.IsNullOrWhiteSpace(content)) throw new ArgumentException("Enter text to create a QR code.");
        if (Encoding.UTF8.GetByteCount(content) > MaximumBytes) throw new ArgumentException("Use up to 2,000 bytes of text for a QR code.");
        if (size is < 4 or > 12) throw new ArgumentOutOfRangeException(nameof(size));
        using var data = QRCodeGenerator.GenerateQrCode(content, QRCodeGenerator.ECCLevel.M, forceUtf8: true, eciMode: QRCodeGenerator.EciMode.Utf8);
        using var png = new PngByteQRCode(data);
        using var stream = new MemoryStream(png.GetGraphic(size));
        var bitmap = new PngBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
        bitmap.Freeze();
        return bitmap;
    }

    internal static string? Read(BitmapSource source)
    {
        int longest = Math.Max(source.PixelWidth, source.PixelHeight);
        if (longest > MaximumScanSide)
        {
            double scale = (double)MaximumScanSide / longest;
            source = new TransformedBitmap(source, new ScaleTransform(scale, scale));
        }
        var converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int width = converted.PixelWidth, height = converted.PixelHeight, stride = width * 4;
        var pixels = new byte[stride * height];
        converted.CopyPixels(pixels, stride, 0);
        var reader = new BarcodeReaderGeneric
        {
            AutoRotate = true,
            Options = { PossibleFormats = [BarcodeFormat.QR_CODE], TryHarder = true, TryInverted = true }
        };
        return reader.Decode(pixels, width, height, RGBLuminanceSource.BitmapFormat.BGRA32)?.Text;
    }

    internal static Uri? WebLink(string value)
    {
        if (value.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format)) return null;
        string candidate = value.Trim();
        if (!(candidate.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || candidate.StartsWith("http://", StringComparison.OrdinalIgnoreCase))) return null;
        return Uri.TryCreate(candidate, UriKind.Absolute, out var uri) && uri.Host.Length > 0 && uri.UserInfo.Length == 0 ? uri : null;
    }
}

internal sealed class CaptureQrWindow : StableWindow
{
    internal CaptureQrWindow()
    {
        Title = Localization.Text("QR from text");
        Width = 565;
        Height = 625;
        MinWidth = 360;
        MinHeight = 470;
        Background = UI.Brush("#171719");
        var panel = new StackPanel { Margin = new(20) };
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        panel.Children.Add(UI.Caption("QR from text", 18));
        var description = UI.Caption("Enter text or a link. MayBi generates the QR code on this device.", 12, UI.Muted);
        description.TextWrapping = TextWrapping.Wrap;
        panel.Children.Add(description);

        var input = UI.Input("Text for QR code", "");
        input.AcceptsReturn = true;
        input.TextWrapping = TextWrapping.Wrap;
        input.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        input.MinHeight = 70;
        input.MaxHeight = 132;
        input.MaxLength = CaptureQr.MaximumBytes;
        panel.Children.Add(input);

        var sizes = new ComboBox { ItemsSource = new[] { "Small QR image", "Medium QR image", "Large QR image" }.Select(Localization.Text), SelectedIndex = 1, MinWidth = 140, Margin = new(0, 0, 8, 0) };
        UI.LocalizedName(sizes, "QR image size");
        var row = new WrapPanel { Margin = new(0, 8, 0, 6) };
        row.Children.Add(sizes);
        panel.Children.Add(row);

        var image = new System.Windows.Controls.Image { Stretch = Stretch.Uniform, MaxWidth = 248, MaxHeight = 248 };
        UI.LocalizedName(image, "Generated QR code");
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        var preview = new Border { Background = Brushes.White, Padding = new(8), Margin = new(0, 7, 0, 7), HorizontalAlignment = HorizontalAlignment.Center, Child = image, Visibility = Visibility.Collapsed };
        var status = UI.Caption("Enter text to create a QR code.", 12, UI.Muted);
        status.TextWrapping = TextWrapping.Wrap;

        var actions = new WrapPanel();
        var copy = UI.CaptionButton("Copy QR image", () =>
        {
            if (App.Current?.DiagnosticMode == true || image.Source is not BitmapSource bitmap) return;
            try { Clipboard.SetImage(bitmap); status.Text = Localization.Text("QR image copied."); }
            catch (Exception ex) { status.Text = Localization.Text(ex.Message); }
        });
        var save = UI.CaptionButton("Save QR as PNG…", () =>
        {
            if (App.Current?.DiagnosticMode == true || image.Source is not BitmapSource bitmap) return;
            var picker = new SaveFileDialog { Title = Localization.Text("Save QR as PNG…"), Filter = "PNG|*.png", DefaultExt = ".png", FileName = "MayBi-QR.png", OverwritePrompt = true };
            try
            {
                if (picker.ShowDialog(this) != true) return;
                ScreenshotImage.Save(bitmap, picker.FileName);
                status.Text = Localization.Text("Image saved.");
            }
            catch (Exception ex) { status.Text = Localization.Text(ex.Message); }
        });
        actions.Children.Add(copy);
        actions.Children.Add(save);
        void ClearPreview()
        {
            image.Source = null;
            preview.Visibility = Visibility.Collapsed;
            copy.IsEnabled = save.IsEnabled = false;
            status.Text = Localization.Text("Enter text to create a QR code.");
        }
        var generate = UI.CaptionButton("Create QR code", () =>
        {
            try
            {
                int pixelsPerModule = sizes.SelectedIndex switch { 0 => 4, 2 => 12, _ => 8 };
                var bitmap = CaptureQr.Create(input.Text, pixelsPerModule);
                image.Source = bitmap;
                preview.Visibility = Visibility.Visible;
                copy.IsEnabled = save.IsEnabled = true;
                status.Text = $"{bitmap.PixelWidth} × {bitmap.PixelHeight} · " + Localization.Text("QR code ready.");
            }
            catch (Exception ex) { ClearPreview(); status.Text = Localization.Text(ex.Message); }
        });
        row.Children.Add(generate);
        panel.Children.Add(status);
        panel.Children.Add(preview);
        panel.Children.Add(actions);
        input.TextChanged += (_, _) => { ClearPreview(); generate.IsEnabled = !string.IsNullOrWhiteSpace(input.Text); };
        sizes.SelectionChanged += (_, _) => ClearPreview();
        generate.IsEnabled = false;
        ClearPreview();
        MayFinderAppearance.Apply(panel);
        Closed += (_, _) => { image.Source = null; Content = null; };
    }
}

internal sealed class CaptureQrResultWindow : StableWindow
{
    internal CaptureQrResultWindow(string result)
    {
        Title = Localization.Text("QR from screenshot");
        Width = 500;
        Height = 315;
        MinWidth = 345;
        MinHeight = 255;
        Background = UI.Brush("#171719");
        var panel = new StackPanel { Margin = new(20) };
        var link = CaptureQr.WebLink(result);
        panel.Children.Add(UI.Caption(link == null ? "QR content · Text" : "QR content · Web link", 17));
        var resultBox = UI.Input("Recognized QR content", result);
        resultBox.IsReadOnly = true;
        resultBox.AcceptsReturn = true;
        resultBox.TextWrapping = TextWrapping.Wrap;
        resultBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        resultBox.MinHeight = 92;
        resultBox.MaxHeight = 160;
        panel.Children.Add(resultBox);
        var status = UI.Caption("", 12, UI.Muted);
        status.TextWrapping = TextWrapping.Wrap;
        var actions = new WrapPanel { Margin = new(0, 8, 0, 0) };
        actions.Children.Add(UI.CaptionButton("Copy QR content", () =>
        {
            if (App.Current?.DiagnosticMode == true) return;
            try { Clipboard.SetText(result); status.Text = Localization.Text("QR content copied."); }
            catch (Exception ex) { status.Text = Localization.Text(ex.Message); }
        }));
        // A MayBi setup QR opens its preview in Presets; nothing is applied from here.
        if (SetupShareLink.TryExtract(result, out var setupLink))
            actions.Children.Add(UI.CaptionButton("Open shared setup", () =>
            {
                if (App.Current?.DiagnosticMode == true) return;
                App.Current?.OpenSetupLink(setupLink);
            }, true));
        if (link != null)
        {
            actions.Children.Add(UI.CaptionButton("Open QR link…", () =>
            {
                if (App.Current?.DiagnosticMode == true) return;
                var answer = MessageBox.Show(this, Localization.Text("Open this QR link in your browser?") + "\n\n" + link.AbsoluteUri,
                    Localization.Text("Confirm QR link"), MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
                if (answer != MessageBoxResult.Yes) return;
                try { Process.Start(new ProcessStartInfo(link.AbsoluteUri) { UseShellExecute = true }); }
                catch (Exception ex) { status.Text = Localization.Text(ex.Message); }
            }));
        }
        panel.Children.Add(actions);
        panel.Children.Add(status);
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        MayFinderAppearance.Apply(panel);
    }
}
