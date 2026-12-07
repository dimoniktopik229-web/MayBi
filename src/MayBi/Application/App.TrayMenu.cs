using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;
using Media = System.Windows.Media;
using Point = System.Drawing.Point;
using SystemColors = System.Drawing.SystemColors;

namespace MayBi;

public sealed partial class App
{
    private TrayContextMenu CreateTrayMenu()
    {
        var menu = new TrayContextMenu();
        Forms.ToolStripMenuItem Command(string title, string icon, Action run)
        {
            var item = menu.CreateItem(title, icon);
            item.Click += (_, _) => Dispatcher.Invoke(run);
            return item;
        }

        var wake = Command("Resume wake word", "mic", () => Assistant.ToggleWakeListening());
        void RefreshWake()
        {
            wake.Text = Localization.Text(Assistant.WakeArmed ? "Pause wake word" : "Resume wake word");
            wake.Enabled = Assistant.Options.Enabled && Assistant.Options.WakeWord.Enabled;
        }

        var companion = menu.CreateGroup("AI companion", "sparkles",
            Command("Open AI companion", "chat", ShowAssistant),
            wake,
            Command("Stop all microphones", "mic-off", () => Assistant.StopSession()));
        menu.Opening += (_, _) => RefreshWake();
        companion.DropDownOpening += (_, _) => RefreshWake();

        menu.Items.AddRange([
            Command("Settings", "windows-settings", ShowSettings),
            Command("Open island", "settings-capsule", () => overlay?.Reveal()),
            Command("MayBi Start", "nav-launch", OpenStartMenu),
            Command("MayBi Run", "settings-keyboard", OpenRunDialog),
            Command("File Explorer", "folder", () => OpenExplorer()),
            Command("Notifications", "bell", OpenNotifications),
            new Forms.ToolStripSeparator(),
            menu.CreateGroup("Island", "settings-edge",
                Command("Hide / show", "eye", () => overlay?.ToggleVisibility()),
                Command("Tuck / Return to automatic", "reset", () => overlay?.ToggleTuck()),
                Command("Move & resize island", "settings-capture", () => overlay?.ToggleDockEditing())),
            companion,
            menu.CreateGroup("Tools", "nav-tools",
                Command("Command bar", "settings-keyboard", () => overlay?.ShowCommands()),
                Command("MayDock settings", "dock-rail", () => ShowSettings("MayDock")),
                Command("Send test notification", "bell", SendTestNotification),
                Command("Live lock screen", "screen", () => LiveLock?.Show()),
                Command("Restore Windows taskbars", "screen", () => WindowsShell?.Restore())),
            new Forms.ToolStripSeparator(),
            Command("Quit", "power", Quit)
        ]);
        return menu;
    }
}

internal sealed class TrayContextMenu : Forms.ContextMenuStrip
{
    private readonly Dictionary<string, Bitmap> icons = new();

    internal TrayContextMenu()
    {
        AccessibleName = "MayBi";
        Renderer = new TrayMenuRenderer();
        ShowImageMargin = true;
    }

    internal Forms.ToolStripMenuItem CreateItem(string title, string icon)
    {
        if (!icons.TryGetValue(icon, out var bitmap))
        {
            bitmap = RasterizeIcon(icon);
            icons.Add(icon, bitmap);
        }
        return new Forms.ToolStripMenuItem(Localization.Text(title).Replace("&", "&&"), bitmap)
        {
            Padding = new Forms.Padding(4, 3, 8, 3)
        };
    }

    internal Forms.ToolStripMenuItem CreateGroup(string title, string icon, params Forms.ToolStripItem[] items)
    {
        var group = CreateItem(title, icon);
        group.DropDown.Renderer = Renderer;
        group.DropDownItems.AddRange(items);
        return group;
    }

    // Use the same line icons as MayBi settings. WinForms lays out the native
    // image gutter, and the renderer gives the icons the current state color.
    private static Bitmap RasterizeIcon(string name)
    {
        const int size = 16;
        var icon = Icons.Create(name, size, Media.Brushes.White);
        icon.Measure(new System.Windows.Size(size, size));
        icon.Arrange(new Rect(0, 0, size, size));
        var image = new RenderTargetBitmap(2 * size, 2 * size, 192, 192, Media.PixelFormats.Pbgra32);
        image.Render(icon);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using var stream = new MemoryStream();
        png.Save(stream);
        stream.Position = 0;
        using var bitmap = new Bitmap(stream);
        return new Bitmap(bitmap);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        foreach (var icon in icons.Values)
            icon.Dispose();
        icons.Clear();
    }
}

internal sealed class TrayMenuRenderer : Forms.ToolStripProfessionalRenderer
{
    private static bool Glass=>!Accessibility.HighContrast&&App.Current?.Settings?.ContextMenuStyle=="Glass";
    private readonly record struct Colors(
        Color Surface, Color Border, Color Separator, Color Selection,
        Color Text, Color SelectedText, Color DisabledText, Color Icon)
    {
        internal static Colors Current => Accessibility.HighContrast
            ? new(SystemColors.Menu, SystemColors.MenuText, SystemColors.MenuText, SystemColors.Highlight,
                SystemColors.MenuText, SystemColors.HighlightText, SystemColors.GrayText, SystemColors.MenuText)
            : Glass ? GlassColors : ThemeInk.IsLight ? Light : Dark;

        // ToolStrip has no WPF backdrop. Keep its surface opaque and inherit the
        // effective MayBi palette, rather than depending on undocumented DWM flags.
        private static Colors GlassColors
        {
            get
            {
                var fallback=ThemeInk.IsLight?Light:Dark;
                Color surface=Paint(MayFinderAppearance.Surface,fallback.Surface);
                Color text=Paint(UI.ContrastText($"#{surface.R:X2}{surface.G:X2}{surface.B:X2}"),fallback.Text);
                Color selection=Paint(MayFinderAppearance.Tile,fallback.Selection);
                Color selectedText=Paint(UI.ContrastText($"#{selection.R:X2}{selection.G:X2}{selection.B:X2}"),fallback.SelectedText);
                return new(surface,Paint(MayFinderAppearance.Line,fallback.Border),fallback.Separator,selection,
                    text,selectedText,Paint(MayFinderAppearance.Muted,fallback.DisabledText),text);
            }
        }
        private static Color Paint(Media.Brush brush,Color fallback)
        {
            Media.Color? value=brush is Media.SolidColorBrush solid?solid.Color:
                brush is Media.GradientBrush gradient&&gradient.GradientStops.Count>0?gradient.GradientStops[gradient.GradientStops.Count/2].Color:null;
            return value is {} color?Color.FromArgb(color.R,color.G,color.B):fallback;
        }

        private static readonly Colors Dark = new(
            Color.FromArgb(32, 34, 38), Color.FromArgb(70, 74, 81),
            Color.FromArgb(56, 60, 66), Color.FromArgb(52, 58, 67),
            Color.FromArgb(242, 244, 248), Color.White,
            Color.FromArgb(136, 143, 153), Color.FromArgb(188, 197, 209));

        private static readonly Colors Light = new(
            Color.FromArgb(247, 248, 250), Color.FromArgb(183, 189, 198),
            Color.FromArgb(213, 218, 225), Color.FromArgb(224, 232, 244),
            Color.FromArgb(30, 34, 41), Color.FromArgb(17, 30, 49),
            Color.FromArgb(101, 109, 122), Color.FromArgb(69, 83, 104));
    }

    protected override void OnRenderToolStripBackground(Forms.ToolStripRenderEventArgs e)
    {
        if(Glass&&e.AffectedBounds.Width>0&&e.AffectedBounds.Height>0)
        {
            Color color=Colors.Current.Surface;
            using var gradient=new LinearGradientBrush(e.AffectedBounds,
                Color.FromArgb(Math.Min(255,color.R+9),Math.Min(255,color.G+9),Math.Min(255,color.B+9)),color,90);
            e.Graphics.FillRectangle(gradient,e.AffectedBounds);return;
        }
        using var brush = new SolidBrush(Colors.Current.Surface);
        e.Graphics.FillRectangle(brush, e.AffectedBounds);
    }

    protected override void OnRenderImageMargin(Forms.ToolStripRenderEventArgs e) { }

    protected override void OnRenderToolStripBorder(Forms.ToolStripRenderEventArgs e)
    {
        var bounds = e.ToolStrip.ClientRectangle;
        if (bounds.Width == 0 || bounds.Height == 0) return;
        using var pen = new Pen(Colors.Current.Border);
        e.Graphics.DrawRectangle(pen, bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
    }

    protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
    {
        if (!(e.Item.Selected || e.Item.Pressed) || !e.Item.Enabled) return;
        var bounds = new Rectangle(Point.Empty, e.Item.Size);
        var strip = e.ToolStrip;
        bounds.Inflate(-(strip?.LogicalToDeviceUnits(3) ?? 3), -1);
        using var brush = new SolidBrush(Colors.Current.Selection);
        int radius = strip?.LogicalToDeviceUnits(Glass?9:4) ?? (Glass?9:4);
        var state = e.Graphics.Save();
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.FillRoundedRectangle(brush, bounds, new System.Drawing.Size(radius, radius));
        e.Graphics.Restore(state);
    }

    protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e)
    {
        int inset = e.ToolStrip?.LogicalToDeviceUnits(10) ?? 10;
        int y = e.Item.Height / 2;
        using var pen = new Pen(Colors.Current.Separator);
        e.Graphics.DrawLine(pen, inset, y, e.Item.Width - inset, y);
    }

    protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = ItemColor(e.Item, icon: false);
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(Forms.ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = ItemColor(e.Item, icon: true);
        base.OnRenderArrow(e);
    }

    protected override void OnRenderItemImage(Forms.ToolStripItemImageRenderEventArgs e)
    {
        if (e.Image == null) return;
        var color = ItemColor(e.Item, icon: true);
        using var attributes = new ImageAttributes();
        attributes.SetColorMatrix(new ColorMatrix
        {
            Matrix00 = color.R / 255f,
            Matrix11 = color.G / 255f,
            Matrix22 = color.B / 255f
        });
        e.Graphics.DrawImage(e.Image, e.ImageRectangle, 0, 0, e.Image.Width, e.Image.Height,
            GraphicsUnit.Pixel, attributes);
    }

    private static Color ItemColor(Forms.ToolStripItem? item, bool icon)
    {
        var colors = Colors.Current;
        if (item is { Enabled: false }) return colors.DisabledText;
        if (item is { Selected: true } or { Pressed: true }) return colors.SelectedText;
        return icon ? colors.Icon : colors.Text;
    }
}
