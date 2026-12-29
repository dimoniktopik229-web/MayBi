using System;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// What a scene may react to. Quiet is for the lock screen and games: the scene is told once to let go of
// the buttons and the song, then nothing at all.
internal readonly record struct SceneReactions(bool Mouse, bool Music, bool Quiet = false);

internal sealed record SceneSong(bool Playing, string Title, string Artist, string Album, string AlbumArtist, BitmapSource? Cover);

// Buttons are held right now, Pressed went down since the last look, even if already up again.
// 1 is left, 2 is right, 4 is middle. X and Y run from 0 to 1 over the scene's frame, At is the spot on the screen.
internal readonly record struct ScenePointer(double X, double Y, bool Inside, int Buttons, int Pressed, Point At = default)
{
    // Where a point of the display (in pixels from its corner) falls on the frame shown on it.
    internal static (double X, double Y, bool Inside) Map(Stretch stretch, Size display, Size frame, double scale, double x, double y)
    {
        double sx = display.Width / (double)frame.Width, sy = display.Height / (double)frame.Height;
        double width = stretch switch { Stretch.Fill => sx, Stretch.Uniform => Math.Min(sx, sy), Stretch.None => scale, _ => Math.Max(sx, sy) };
        double height = stretch == Stretch.Fill ? sy : width;
        double u = .5 + (x - display.Width / 2d) / (frame.Width * width), v = .5 + (y - display.Height / 2d) / (frame.Height * height);
        bool inside = x >= 0 && y >= 0 && x < display.Width && y < display.Height && u is >= 0 and <= 1 && v is >= 0 and <= 1;
        return (Math.Clamp(u, 0, 1), Math.Clamp(v, 0, 1), inside);
    }

    // Three small questions to Windows for each frame, so no mouse hook slows the whole system down.
    internal static ScenePointer? Read(Rectangle display, Stretch stretch, Size frame, double scale)
    {
        if (!GetCursorPos(out var point)) return null;
        var (x, y, inside) = Map(stretch, display.Size, frame, scale, point.X - display.X, point.Y - display.Y);
        int held = 0, pressed = 0;
        bool swapped = GetSystemMetrics(23) != 0;
        foreach (int key in (ReadOnlySpan<int>)[1, 2, 4])
        {
            int state = GetAsyncKeyState(key), button = swapped && key != 4 ? 3 - key : key;
            if ((state & 0x8000) != 0) held |= button;
            if ((state & 1) != 0) pressed |= button;
        }
        return new(x, y, inside, held, pressed, point);
    }

    // Asks the desktop itself, away from the frame loop: Explorer can take its time.
    internal static Task<bool> OnEmptyDesktop(ScenePointer press) => Task.Run(() => DesktopContextMenuHost.IsBlankDesktop(press.At.X, press.At.Y));

    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
}

// Tells one scene about the pointer, the song and the sound. Pump runs before each frame is read, so a
// paused scene gets nothing. A renderer that never said it takes these lines gets none of them.
internal sealed class SceneInput(Func<ScenePointer?> pointer, Func<ScenePointer, Task<bool>> emptyDesktop, Func<ISceneSound> listen, Func<long>? clock = null) : IDisposable
{
    // An answer later than this belongs to a moment that has passed.
    private const long PressLife = 250;
    private const string PointerAtRest = "mouse 0.5 0.5 0 0";
    private readonly object sync = new();
    private SceneReactions reactions;
    private SceneSong? song;
    private string cover = "cover none";
    // Everything below is used by the frame loop only.
    private string sentMouse = PointerAtRest, sentCover = "cover none";
    private SceneSong? sentSong;
    private (double X, double Y) last = (.5, .5);
    private int held, taken;
    private bool resumed = true;
    // The one press that waits for the desktop's answer: where it was made, its buttons and those still down.
    private Task<bool>? answer;
    private ScenePointer press;
    private int asked, kept;
    private long askedAt;
    private ISceneSound? sound;

    internal void React(SceneReactions value) { lock (sync) reactions = value; }

    internal void SetSong(SceneSong? value)
    {
        lock (sync)
        {
            if (value?.Cover != song?.Cover) cover = CoverLine(value?.Cover);
            song = value;
        }
    }

    internal void Pump(WorkshopSceneFrames.LivePropertyChannel? channel)
    {
        SceneReactions now;
        SceneSong? playing;
        string picture;
        lock (sync) (now, playing, picture) = (reactions, song, cover);
        if (channel == null) { Hold(); return; }
        bool mouse = now.Mouse && !now.Quiet, music = now.Music && !now.Quiet;
        if (channel.TakesMouse) SendMouse(channel, mouse);
        if (channel.TakesMedia) SendSong(channel, music ? playing : null, music ? picture : "cover none");
        if (music && channel.WantsSound)
        {
            sound ??= listen();
            if (sound.Next() is { } chunk) channel.TrySendInput("audio " + chunk);
        }
        else StopListening();
    }

    // The scene pauses. Clicks made until it goes on belong to something else.
    internal void Hold() { resumed = true; asked = 0; StopListening(); }

    private void StopListening() { sound?.Dispose(); sound = null; }

    private void SendMouse(WorkshopSceneFrames.LivePropertyChannel channel, bool wanted)
    {
        if (!wanted)
        {
            taken = asked = 0; resumed = true;
            if (sentMouse != PointerAtRest && channel.TrySendInput(PointerAtRest)) sentMouse = PointerAtRest;
            return;
        }
        if (pointer() is not { } now) return;
        int began = resumed ? 0 : (now.Pressed | now.Buttons) & ~held;
        if (resumed) taken = 0;
        resumed = false;
        held = now.Buttons;
        int before = taken;
        taken &= now.Buttons;
        kept &= now.Buttons & ~began;
        // Clicks on icons, windows and the taskbar are not for the wallpaper. The desktop is asked about one press
        // at a time, so a hung Explorer gets one question and not one for each click.
        if (began != 0 && now.Inside && answer == null)
        {
            (press, asked, kept, askedAt) = (now, began, began & now.Buttons, Now());
            answer = emptyDesktop(now);
        }
        if (answer is { IsCompleted: true } check)
        {
            answer = null;
            if (asked != 0 && Now() - askedAt <= PressLife && check.IsCompletedSuccessfully && check.Result)
            {
                // The press goes where it was made, even if the button is already up or the pointer has moved on.
                channel.TrySendInput(sentMouse = Line(press, taken | asked), always: true);
                before = taken | asked;
                taken |= kept;
            }
        }
        if (now.Inside || taken != 0) last = (now.X, now.Y);
        string line = Line(now with { X = last.X, Y = last.Y }, taken);
        if (line != sentMouse && channel.TrySendInput(line, always: taken != before)) sentMouse = line;
    }

    private long Now() => clock?.Invoke() ?? Environment.TickCount64;

    private static string Line(ScenePointer at, int buttons) => string.Create(CultureInfo.InvariantCulture,
        $"mouse {at.X:0.####} {at.Y:0.####} {(at.Inside ? 1 : 0)} {buttons}");

    private void SendSong(WorkshopSceneFrames.LivePropertyChannel channel, SceneSong? next, string picture)
    {
        if (next != sentSong && channel.TrySendInput("media " + JsonSerializer.Serialize(next == null ? new { state = "stopped" } : (object)new
            { state = next.Playing ? "playing" : "paused", title = next.Title, artist = next.Artist, album = next.Album, albumArtist = next.AlbumArtist })))
            sentSong = next;
        if (picture != sentCover && channel.TrySendInput(picture)) sentCover = picture;
    }

    // Pixels and not a file, 256 a side at most.
    internal static string CoverLine(BitmapSource? cover)
    {
        if (cover == null || cover.PixelWidth == 0 || cover.PixelHeight == 0) return "cover none";
        double scale = Math.Min(1, 256d / Math.Max(cover.PixelWidth, cover.PixelHeight));
        BitmapSource small = scale < 1 ? new TransformedBitmap(cover, new ScaleTransform(scale, scale)) : cover;
        if (small.Format != PixelFormats.Bgra32) small = new FormatConvertedBitmap(small, PixelFormats.Bgra32, null, 0);
        int width = Math.Min(256, small.PixelWidth), height = Math.Min(256, small.PixelHeight);
        if (width == 0 || height == 0) return "cover none";
        var pixels = new byte[width * height * 4];
        small.CopyPixels(new System.Windows.Int32Rect(0, 0, width, height), pixels, width * 4, 0);
        return string.Create(CultureInfo.InvariantCulture, $"cover {width} {height} ") + Convert.ToBase64String(pixels);
    }

    public void Dispose() => StopListening();
}
