using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace MayBi;

// After the quick setup: "point at the island", then "open Start", on the real desk. Each tip leaves when it is followed, or by itself.
internal sealed class SetupTip : StableWindow
{
    private const double Tall = 36, Radius = 17;
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);
    private readonly Border root = MayFinderAppearance.Card(new Grid(), Radius, false);
    private readonly ScaleTransform grow = new(1, 1);

    // The places come from the page: it stood its own tips by the same rules.
    private sealed record Tip(string Text, double X, double Y, double Fx, double Fy);

    internal static async void Show(App app, JsonElement finish)
    {
        try
        {
            var tips = finish.GetProperty("tips").Deserialize<Tip[]>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
            if (tips.Length != 2) return;
            await System.Threading.Tasks.Task.Delay(1500);
            if (!await new SetupTip(tips[0]).Until(() => app.Island?.IsMouseOver == true)) return;
            while (app.Island?.IsMouseOver == true) await System.Threading.Tasks.Task.Delay(200);
            await System.Threading.Tasks.Task.Delay(500);
            if (app.StartMenu?.IsOpen != true) await new SetupTip(tips[1]).Until(() => app.StartMenu?.IsOpen == true || WindowProcess.Executable(Native.GetForegroundWindow()).EndsWith("StartMenuExperienceHost.exe", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException) { app.Store.Log(error); }
    }

    private SetupTip(Tip tip)
    {
        Title = "MayBi"; ShowActivated = false; ShowInTaskbar = false; Topmost = true; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual; AllowsTransparency = true; Background = Brushes.Transparent; Focusable = false; IsHitTestVisible = false;
        var text = new TextBlock { Text = tip.Text, FontFamily = MayDockMenuLook.CardFont, FontSize = 13.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        text.SetValue(TextBlock.ForegroundProperty, MayFinderAppearance.Ink);
        root.Child = text; root.Padding = new(18, 0, 18, 0); root.Height = Tall; root.Background = MayFinderAppearance.Capsule; root.RenderTransform = grow;
        Content = root;
        var screen = Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0]; double scale = Native.Scale(screen);
        root.Measure(new Size(double.PositiveInfinity, Tall));
        Width = Math.Ceiling(root.DesiredSize.Width); Height = Tall;
        // It grows out of the thing it speaks about.
        double Toward(double from, double at, double size, double length) => Math.Clamp(.5 + (from - at) * length / scale / size, -.5, 1.5);
        root.RenderTransformOrigin = new(Toward(tip.Fx, tip.X, Width, screen.Bounds.Width), Toward(tip.Fy, tip.Y, Height, screen.Bounds.Height));
        MayFinderGlass.Attach(this, Radius, () => new RectangleGeometry(new Rect(0, 0, Width, Height), Radius, Radius));
        SourceInitialized += (_, _) =>
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;
            Native.SetWindowLong(handle, -20, Native.GetWindowLong(handle, -20) | 0x080000A0);
            int width = (int)Math.Ceiling(Width * scale), height = (int)Math.Ceiling(Height * scale);
            Native.SetWindowPos(handle, new IntPtr(-1), (int)(screen.Bounds.Left + tip.X * screen.Bounds.Width - width / 2.0),
                (int)(screen.Bounds.Top + tip.Y * screen.Bounds.Height - height / 2.0), width, height, 0x10);
        };
    }

    // True when the person did what the tip says.
    private async System.Threading.Tasks.Task<bool> Until(Func<bool> done)
    {
        Show(); Move(.3, 1, 420, new BackEase { Amplitude = .35, EasingMode = EasingMode.EaseOut });
        var clock = System.Diagnostics.Stopwatch.StartNew(); bool followed = false;
        while (!followed && clock.Elapsed < Patience && IsLoaded) { await System.Threading.Tasks.Task.Delay(120); followed = done(); }
        if (!IsLoaded) return false;
        Move(1, .3, 200, new CubicEase { EasingMode = EasingMode.EaseIn });
        await System.Threading.Tasks.Task.Delay(Motion.Enabled ? 210 : 0);
        Close();
        return followed;
    }

    private void Move(double from, double to, int ms, IEasingFunction ease)
    {
        if (!Motion.Enabled) return;
        var size = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease };
        grow.BeginAnimation(ScaleTransform.ScaleXProperty, size); grow.BeginAnimation(ScaleTransform.ScaleYProperty, size);
        root.BeginAnimation(OpacityProperty, new DoubleAnimation(to < from ? 1 : 0, to < from ? 0 : 1, TimeSpan.FromMilliseconds(Math.Min(ms, 200))));
    }
}
