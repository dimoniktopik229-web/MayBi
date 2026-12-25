using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace MayBi;

/// <summary>Tooltips on glass (approved mockup mk63-tip): larger, bent and softened over what lies behind, with a gentle entrance.
/// A tooltip with a background of its own, such as a folder preview of the dock, keeps its look.</summary>
internal static class GlassTip
{
    internal const double Radius = 12, TextSize = 13, MaxText = 340;
    // Room around the card for its shadow; the tooltip is shifted back by it, so the card stands where the tooltip used to.
    private static readonly Thickness Room = new(18, 14, 18, 24);
    private const double Lens = .6, Softness = 4.5;
    internal const double Rise = 4.5;
    internal const int EnterMs = 200;
    private const int Pad = 16;
    private static readonly ConditionalWeakTable<ToolTip, Offsets> dressed = new();
    private sealed record Offsets(double X, double Y);
    private static bool registered;

    internal static void Register()
    {
        if (registered) return;
        registered = true;
        EventManager.RegisterClassHandler(typeof(ToolTip), ToolTip.OpenedEvent, new RoutedEventHandler((sender, _) => Opened((ToolTip)sender)), true);
        EventManager.RegisterClassHandler(typeof(ToolTip), ToolTip.ClosedEvent, new RoutedEventHandler((sender, _) => Closed((ToolTip)sender)), true);
        // The entrance below replaces the system's own fade; leaving keeps it.
        if (Application.Current is { } app) app.Resources[SystemParameters.ToolTipPopupAnimationKey] = PopupAnimation.None;
    }

    private static void Opened(ToolTip tip)
    {
        if (Accessibility.HighContrast || tip.ReadLocalValue(Control.BackgroundProperty) != DependencyProperty.UnsetValue) return;
        tip.ApplyTemplate();
        if (tip.Template?.FindName("TipRoot", tip) is not Grid root || tip.Template.FindName("TipCard", tip) is not Border card || tip.Template.FindName("TipShade", tip) is not Border shade) return;
        bool light = tip.PlacementTarget is { } target && ThemeInk.GetTone(target) is Tone.Light or Tone.Dark
            ? ThemeInk.GetTone(tip.PlacementTarget) == Tone.Light : MayFinderAppearance.Light;
        root.BeginAnimation(UIElement.OpacityProperty, null);
        root.Opacity = 0;
        Dress(tip, root, card, light);
        // The new size and place are settled first. Until then nothing is visible, so the picture taken of the
        // screen shows what lies behind the tooltip and not the tooltip itself.
        tip.Dispatcher.BeginInvoke(() =>
        {
            if (!tip.IsOpen) return;
            Paint(card, shade, light);
            Enter(root);
            if (tip.Parent is Popup popup) popup.PopupAnimation = Motion.Enabled ? PopupAnimation.Fade : PopupAnimation.None;
        }, DispatcherPriority.Loaded);
    }
    private static void Closed(ToolTip tip)
    {
        if (tip.Parent is Popup popup) popup.PopupAnimation = PopupAnimation.None;
        if (tip.Template?.FindName("TipCard", tip) is Border { Background: ImageBrush } card) card.Background = null;
    }

    private static void Dress(ToolTip tip, Grid root, Border card, bool light)
    {
        if (!dressed.TryGetValue(tip, out var own)) dressed.Add(tip, own = new(tip.HorizontalOffset, tip.VerticalOffset));
        void Set(DependencyProperty property, object value)
        {
            if (tip.ReadLocalValue(property) == DependencyProperty.UnsetValue || DependencyPropertyHelper.GetValueSource(tip, property).IsCurrent) tip.SetCurrentValue(property, value);
        }
        Set(Control.FontFamilyProperty, IslandMockupStyle.Font);
        Set(Control.FontWeightProperty, FontWeights.Medium);
        Set(Control.FontSizeProperty, TextSize * Accessibility.TextScale);
        Set(Control.PaddingProperty, new Thickness(14, 9, 14, 9));
        Set(Control.ForegroundProperty, Ink(light));
        Set(FrameworkElement.MaxWidthProperty, MaxText + Room.Left + Room.Right);
        TextOptions.SetTextFormattingMode(tip, TextFormattingMode.Ideal);
        ThemeInk.SetTone(tip, light ? Tone.Light : Tone.Dark);
        root.Margin = Room;
        card.BorderThickness = new(0);
        card.CornerRadius = new(Radius);
        var place = tip.Placement;
        double x = place == PlacementMode.Left ? Room.Right : place == PlacementMode.Center ? 0 : -Room.Left;
        double y = place == PlacementMode.Top ? Room.Bottom : place == PlacementMode.Center ? (Room.Bottom - Room.Top) / 2 : -Room.Top;
        tip.SetCurrentValue(ToolTip.HorizontalOffsetProperty, own.X + x);
        tip.SetCurrentValue(ToolTip.VerticalOffsetProperty, own.Y + y);
    }
    internal static Brush Ink(bool light) => UI.Brush(light ? "#1F1D1B" : "#FAF7F3");
    private static Color Veil(bool light) => light ? Color.FromRgb(250, 248, 245) : Color.FromRgb(24, 22, 21);

    private static void Paint(Border card, Border shade, bool light)
    {
        shade.Visibility = Visibility.Visible;
        shade.Effect ??= new DropShadowEffect { BlurRadius = 20, ShadowDepth = 4, Direction = 270, Opacity = .34 };
        ImageSource? glass = null;
        if (!Motion.SimplifyEffects && card.ActualWidth > 1 && card.ActualHeight > 1 && PresentationSource.FromVisual(card) != null)
        {
            Point a = card.PointToScreen(new(0, 0)), b = card.PointToScreen(new(card.ActualWidth, card.ActualHeight));
            double scale = (b.X - a.X) / card.ActualWidth;
            if (scale > 0 && Behind(new Rect(a, b), (int)Math.Ceiling(Pad * scale)) is { } still) glass = Bend(still.Picture, still.Card, scale, light);
        }
        card.Background = glass != null ? new ImageBrush(glass) { Stretch = Stretch.Fill } : UI.Brush(light ? "#FBFAF9" : "#262523");
    }
    private static void Enter(Grid root)
    {
        if (!Motion.Enabled) { root.RenderTransform = Transform.Identity; root.Opacity = 1; return; }
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var move = new TranslateTransform();
        root.RenderTransform = move;
        root.Opacity = 1;
        root.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(EnterMs)) { EasingFunction = ease, FillBehavior = FillBehavior.Stop });
        move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(Rise, 0, TimeSpan.FromMilliseconds(EnterMs)) { EasingFunction = ease, FillBehavior = FillBehavior.Stop });
    }

    // One small picture of the screen where the tooltip is about to appear, kept in memory only while it is open.
    private static (BitmapSource Picture, Rect Card)? Behind(Rect card, int pad)
    {
        var area = Drawing.Rectangle.FromLTRB((int)Math.Floor(card.Left) - pad, (int)Math.Floor(card.Top) - pad, (int)Math.Ceiling(card.Right) + pad, (int)Math.Ceiling(card.Bottom) + pad);
        area.Intersect(Forms.SystemInformation.VirtualScreen);
        if (area.Width < 4 || area.Height < 4) return null;
        try
        {
            using var bitmap = new Drawing.Bitmap(area.Width, area.Height, Drawing.Imaging.PixelFormat.Format32bppRgb);
            using (var graphics = Drawing.Graphics.FromImage(bitmap)) graphics.CopyFromScreen(area.Location, Drawing.Point.Empty, area.Size);
            var data = bitmap.LockBits(new(0, 0, area.Width, area.Height), Drawing.Imaging.ImageLockMode.ReadOnly, Drawing.Imaging.PixelFormat.Format32bppRgb);
            try
            {
                var picture = BitmapSource.Create(area.Width, area.Height, 96, 96, PixelFormats.Bgr32, null, data.Scan0, data.Stride * area.Height, data.Stride);
                picture.Freeze();
                return (picture, new Rect(card.X - area.X, card.Y - area.Y, card.Width, card.Height));
            }
            finally { bitmap.UnlockBits(data); }
        }
        // A locked or remote desktop gives no picture: the tooltip is plain then.
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or ExternalException or ArgumentException) { return null; }
    }

    // The mockup's glass: the softened picture through MayBi's lens, a veil of the theme and a thin line of light at the edge.
    internal static BitmapSource Bend(BitmapSource behind, Rect card, double scale, bool light)
    {
        var bent = new FormatConvertedBitmap(LiquidGlass.PreviewBend(Soften(behind, Softness * scale), card, Radius * scale, Lens), PixelFormats.Bgr32, null, 0);
        int width = bent.PixelWidth, height = bent.PixelHeight;
        var pixels = new byte[width * height * 4];
        bent.CopyPixels(pixels, width * 4, 0);
        double red = 0, green = 0, blue = 0;
        for (int i = 0; i < pixels.Length; i += 4) { blue += pixels[i]; green += pixels[i + 1]; red += pixels[i + 2]; }
        double count = width * height;
        var tint = Veil(light);
        double veil = Strength(Color.FromRgb((byte)(red / count), (byte)(green / count), (byte)(blue / count)), light);
        double toCard = card.Width / width, radius = Math.Min(Radius * scale, Math.Min(card.Width, card.Height) / 2);
        for (int row = 0; row < height; row++)
            for (int column = 0; column < width; column++)
            {
                double inside = -LiquidGlass.Distance((column + .5) * toCard - card.Width / 2, (row + .5) * toCard - card.Height / 2, card.Width / 2, card.Height / 2, radius, out double nx, out double ny);
                // The mockup is drawn at double size: its line lies 0.65 of a unit from the edge.
                double depth = (inside * 2 / scale - 1.3) / 1.1, lit = Math.Clamp(-nx * .4 - ny * .9, -1, 1);
                double line = depth > 4 ? 0 : Math.Exp(-depth * depth) * (.16 + .42 * Math.Max(0, lit) + .12 * Math.Max(0, -lit));
                int at = (row * width + column) * 4;
                byte Mix(byte value, byte over) { double seen = value * (1 - veil) + over * veil; return (byte)Math.Clamp(seen + (255 - seen) * line, 0, 255); }
                pixels[at] = Mix(pixels[at], tint.B);
                pixels[at + 1] = Mix(pixels[at + 1], tint.G);
                pixels[at + 2] = Mix(pixels[at + 2], tint.R);
            }
        var picture = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, pixels, width * 4);
        picture.Freeze();
        return picture;
    }
    // The approved veil, thicker only where the words would be hard to read: dark glass over a white page and the reverse.
    internal static double Strength(Color behind, bool light)
    {
        var tint = Veil(light);
        var ink = ((SolidColorBrush)Ink(light)).Color;
        double veil = light ? .56 : .38;
        byte Mix(byte value, byte over) => (byte)(value * (1 - veil) + over * veil);
        while (veil < .9 && ThemeInk.Contrast(ink, Color.FromRgb(Mix(behind.R, tint.R), Mix(behind.G, tint.G), Mix(behind.B, tint.B))) < 4.5) veil += .04;
        return veil;
    }
    // Three box passes are as smooth as a real blur and cost a millisecond on a picture this small.
    private static BitmapSource Soften(BitmapSource picture, double sigma)
    {
        int width = picture.PixelWidth, height = picture.PixelHeight, reach = Math.Max(1, (int)Math.Round((Math.Sqrt(4 * sigma * sigma + 1) - 1) / 2));
        var from = new byte[width * height * 4];
        var to = new byte[from.Length];
        picture.CopyPixels(from, width * 4, 0);
        for (int pass = 0; pass < 3; pass++)
        {
            for (int row = 0; row < height; row++) Line(from, to, row * width * 4, 4, width);
            for (int column = 0; column < width; column++) Line(to, from, column * 4, width * 4, height);
        }
        var soft = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, from, width * 4);
        soft.Freeze();
        return soft;

        void Line(byte[] source, byte[] target, int start, int step, int length)
        {
            for (int channel = 0; channel < 3; channel++)
            {
                int At(int index) => source[start + channel + Math.Clamp(index, 0, length - 1) * step];
                int sum = 0, size = reach * 2 + 1;
                for (int i = -reach; i <= reach; i++) sum += At(i);
                for (int i = 0; i < length; i++)
                {
                    target[start + channel + i * step] = (byte)((sum + size / 2) / size);
                    sum += At(i + reach + 1) - At(i - reach);
                }
            }
        }
    }
}
