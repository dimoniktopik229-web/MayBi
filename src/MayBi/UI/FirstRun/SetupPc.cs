using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace MayBi;

// What the quick setup knows about this PC: its parts, its desk and its apps. Everything is only read.
internal static class SetupPc
{
    internal const int Beauty = 0, Even = 1, Fast = 2;

    // Which of the three ways to draw suits this PC.
    internal static int Advice(int threads, double memoryGb, bool battery, IReadOnlyList<string> graphics, bool accelerated)
    {
        // Windows reports a little less than the installed memory: 4 GB reads as 3.8.
        if (threads <= 4 || memoryGb <= 4.1 || !accelerated) return Fast;
        return battery || memoryGb <= 8.1 || graphics.Count > 0 && graphics.All(Integrated) ? Even : Beauty;
    }

    internal static bool Integrated(string graphics)
    {
        bool Has(string part) => graphics.Contains(part, StringComparison.OrdinalIgnoreCase);
        if (Has("Intel")) return !Has("Arc") || Has("Arc(TM) Graphics") || Has("Arc Graphics");
        // A processor with graphics is called "AMD Radeon(TM) Graphics" or "Radeon Vega 8 Graphics"; a card always has RX, Pro or R9 in its name.
        return Has("Radeon") && Has("Graphics") && !Has("RX") && !Has("Pro") || Has("Basic Display") || Has("Adreno");
    }

    internal static string Describe(int cores, double memoryGb, IReadOnlyList<string> graphics)
    {
        var parts = new List<string>();
        if (cores > 0) parts.Add(cores + " " + Plural(cores, "ядро", "ядра", "ядер"));
        if (memoryGb > 0) parts.Add(Math.Round(memoryGb) + " ГБ памяти");
        string card = graphics.FirstOrDefault(name => !Integrated(name)) ?? graphics.FirstOrDefault() ?? "";
        card = card.Replace("(TM)", "").Replace("(R)", "").Replace("NVIDIA ", "").Trim();
        if (card.Length > 0) parts.Add(card);
        return string.Join(", ", parts);
    }

    internal static string Plural(int n, string one, string few, string many)
        => n % 10 == 1 && n % 100 != 11 ? one : n % 10 is >= 2 and <= 4 && n % 100 is < 12 or > 14 ? few : many;

    internal static async Task<(string Text, int Best)> Read()
    {
        // The first answer of the monitor can take a moment: it asks Windows in the background.
        var hardware = HardwareMonitor.Capture(HardwareReadDetail.Cpu | HardwareReadDetail.Models);
        for (int i = 0; i < 20 && (hardware.Cpus.Count == 0 || hardware.GpuModels.Count == 0); i++)
        {
            await Task.Delay(100);
            hardware = HardwareMonitor.Capture(HardwareReadDetail.Cpu | HardwareReadDetail.Models);
        }
        double memory = Native.SystemUsage().total;
        int threads = hardware.Cpus.Sum(cpu => cpu.Threads ?? 0);
        bool battery = (Forms.SystemInformation.PowerStatus.BatteryChargeStatus & Forms.BatteryChargeStatus.NoSystemBattery) == 0;
        return (Describe(hardware.Cpus.Sum(cpu => cpu.Cores ?? 0), memory, hardware.GpuModels),
            Advice(threads > 0 ? threads : Environment.ProcessorCount, memory, battery, hardware.GpuModels, RenderCapability.Tier >> 16 > 0));
    }

    // The programs pinned to the Windows taskbar, in its order, then the open ones. Call it on the shell thread: it reads links.
    internal static DockEntry[] Apps()
    {
        var pins = new List<Shortcut>();
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
        try
        {
            if (Directory.Exists(folder))
            {
                // The registry keeps the order as a list of links; the place of a name inside it is enough to sort by.
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband");
                byte[] order = key?.GetValue("Favorites") as byte[] ?? [];
                pins.AddRange(Directory.EnumerateFiles(folder, "*.lnk")
                    .OrderBy(file => (uint)order.AsSpan().IndexOf(Encoding.Unicode.GetBytes(Path.GetFileName(file))))
                    .Select(file => new Shortcut { Name = DisplayName(file), Target = file }));
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        // A fresh Windows has Explorer on its taskbar.
        if (!pins.Any(pin => Path.GetFileName(pin.Target).Contains("Explorer", StringComparison.OrdinalIgnoreCase)))
            pins.Insert(0, new() { Name = "Проводник", Target = "explorer.exe" });
        pins.Add(new() { Name = "Параметры", Target = "ms-settings:" });
        var matches = new Dictionary<string, string>();
        foreach (var pin in pins) if (DockPinPolicy.MatchKey(pin) is {} match) matches[DockPinPolicy.Identity(pin)] = match;
        var all = new DockProjection().Build(pins, matches, DockWindowCatalog.Read(), true);
        // Settings fill a short list; they do not push out what the person has pinned or opened.
        return all.OrderBy(app => app.Shortcut.Target == "ms-settings:").DistinctBy(app => app.Shortcut.Name, StringComparer.CurrentCultureIgnoreCase).Take(12).ToArray();
    }

    internal static bool WallpaperEngine()
    {
        try
        {
            return WallpaperLibraryService.SteamLibraries(WallpaperLibraryService.InstalledSteamRoots()).Any(root =>
                new[] { "wallpaper64.exe", "wallpaper32.exe" }.Any(exe => File.Exists(Path.Combine(root, "steamapps", "common", "wallpaper_engine", exe))));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return false; }
    }

    private static string DisplayName(string link)
    {
        var info = new FileInfoNative { Type = "", Name = "" };
        return SHGetFileInfo(link, 0, ref info, (uint)Marshal.SizeOf<FileInfoNative>(), 0x200) != IntPtr.Zero && info.Name.Length > 0
            ? Path.GetExtension(info.Name).Equals(".lnk", StringComparison.OrdinalIgnoreCase) ? Path.GetFileNameWithoutExtension(info.Name) : info.Name
            : Path.GetFileNameWithoutExtension(link);
    }

    // The desk as it looks now under all windows: wallpaper and icons. Null when Windows gives no picture.
    internal static byte[]? Desk(Drawing.Rectangle screen)
    {
        try
        {
            IntPtr desk = Native.GetShellWindow();
            if (desk == IntPtr.Zero || !Native.GetWindowRect(desk, out var at)) return null;
            using var all = ScreenshotImage.PrintWindowBitmap(desk);
            var area = new Drawing.Rectangle(screen.Left - at.Left, screen.Top - at.Top, screen.Width, screen.Height);
            if (!new Drawing.Rectangle(0, 0, all.Width, all.Height).Contains(area)) return null;
            using var part = all.Clone(area, Drawing.Imaging.PixelFormat.Format24bppRgb);
            return Blank(part) ? null : Save(part);
        }
        catch (Exception error) when (error is InvalidOperationException or ExternalException or ArgumentException or OutOfMemoryException) { return null; }
    }

    // The wallpaper file as Windows would show it on this screen, without icons.
    internal static byte[]? Wallpaper(Drawing.Rectangle screen)
    {
        var path = new StringBuilder(520);
        if (!SystemParametersInfo(0x73, (uint)path.Capacity, path, 0) || !File.Exists(path.ToString())) return null;
        try
        {
            using var source = Drawing.Image.FromFile(path.ToString());
            using var fitted = new Drawing.Bitmap(screen.Width, screen.Height, Drawing.Imaging.PixelFormat.Format24bppRgb);
            double scale = Math.Max(screen.Width / (double)source.Width, screen.Height / (double)source.Height);
            int w = (int)Math.Ceiling(source.Width * scale), h = (int)Math.Ceiling(source.Height * scale);
            using (var graphics = Drawing.Graphics.FromImage(fitted))
            {
                graphics.InterpolationMode = Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(source, (screen.Width - w) / 2, (screen.Height - h) / 2, w, h);
            }
            return Save(fitted);
        }
        catch (Exception error) when (error is IOException or ExternalException or ArgumentException or OutOfMemoryException) { return null; }
    }

    // One colour over the whole picture means that Windows drew nothing.
    private static bool Blank(Drawing.Bitmap picture)
    {
        int first = picture.GetPixel(0, 0).ToArgb();
        for (int y = 0; y < 12; y++) for (int x = 0; x < 20; x++)
            if (picture.GetPixel(x * (picture.Width - 1) / 19, y * (picture.Height - 1) / 11).ToArgb() != first) return false;
        return true;
    }

    internal static byte[] Save(Drawing.Bitmap picture)
    {
        // Not packed: packing a 4K picture takes longer than everything else at the start.
        using var file = new MemoryStream(); picture.Save(file, Drawing.Imaging.ImageFormat.Bmp); return file.ToArray();
    }

    internal static byte[] Png(BitmapSource icon)
    {
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(icon));
        using var file = new MemoryStream(); encoder.Save(file); return file.ToArray();
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FileInfoNative
    {
        public IntPtr Icon; public int Index; public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string Type;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHGetFileInfoW")]
    private static extern IntPtr SHGetFileInfo(string path, uint attributes, ref FileInfoNative info, uint size, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SystemParametersInfoW")]
    private static extern bool SystemParametersInfo(uint action, uint size, StringBuilder value, uint flags);
}
