using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class SceneInputTests
{
    private static void Assert(bool value, string reason) { if (!value) throw new InvalidOperationException(reason); }

    private sealed class Sound(Action closed) : ISceneSound
    {
        public string? Next() => "AAAA";
        public void Dispose() => closed();
    }

    // A renderer that takes what "greeting" says, and a pointer and a sound that the test moves itself.
    private sealed class Bench
    {
        private readonly Pipe sent = new();
        internal readonly WorkshopSceneFrames.LivePropertyChannel Channel;
        internal readonly SceneInput Input;
        internal ScenePointer Pointer = new(.5, .5, true, 0, 0);
        internal bool Empty = true;
        // The desktop's answer when it does not come at once, how often it was asked, and the time in milliseconds.
        internal TaskCompletionSource<bool>? Later;
        internal int Asked;
        internal long Time;
        internal int Listening, Opened;

        internal Bench(string greeting)
        {
            Channel = new(new StreamWriter(sent, new UTF8Encoding(false)) { AutoFlush = true });
            Channel.Read(greeting);
            Input = new(() => Pointer, _ => { Asked++; return Later?.Task ?? Task.FromResult(Empty); },
                () => { Listening++; Opened++; return new Sound(() => Listening--); }, () => Time);
            Input.React(new(true, true));
        }

        // What one frame sends.
        internal string[] Frame()
        {
            sent.SetLength(0);
            Input.Pump(Channel);
            return Encoding.UTF8.GetString(sent.ToArray()).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        }

        // A renderer that stops reading: four lines wait, and no more are taken.
        internal void Block()
        {
            sent.Open = new();
            for (int i = 0; i < 4; i++) Channel.TrySendInput("audio AAAA");
        }

        internal void Unblock()
        {
            sent.Open!.SetResult(); sent.Open = null;
            Assert(SpinWait.SpinUntil(() => Channel.TrySendInput("audio AAAA"), 5000), "The renderer never caught up.");
        }

        private sealed class Pipe : MemoryStream
        {
            internal TaskCompletionSource? Open;
            public override async ValueTask WriteAsync(ReadOnlyMemory<byte> data, CancellationToken cancellation = default)
            {
                if (Open is { } open) await open.Task.ConfigureAwait(false);
                Write(data.Span);
            }
        }
    }

    private const string New = "MayBi live: properties 1\nMayBi live: mouse 1\nMayBi live: media 1\n";

    internal static void Run(Action<string, Action> test)
    {
        test("A scene renderer from before mouse and music is told nothing and no sound is captured", () =>
        {
            foreach (string greeting in new[] { "", "MayBi live: properties 1\n" })
            {
                var bench = new Bench(greeting);
                bench.Frame();
                bench.Pointer = new(.1, .2, true, 1, 1);
                bench.Input.SetSong(new(true, "Song", "", "", "", null));
                Assert(bench.Frame().Length == 0 && bench.Opened == 0, "An older renderer got lines it does not know.");
            }
        });
        test("A scene follows the pointer and gets each click on the empty desktop once", () =>
        {
            var bench = new Bench(New);
            Assert(bench.Frame().Length == 1 && bench.Frame().Length == 0, "A pointer at rest was sent again.");
            bench.Pointer = new(.25, .75, true, 0, 0);
            Assert(bench.Frame().SequenceEqual(["mouse 0.25 0.75 1 0"]), "The pointer did not move.");
            bench.Pointer = new(.25, .75, true, 1, 1);
            Assert(bench.Frame().SequenceEqual(["mouse 0.25 0.75 1 1"]) && bench.Frame().Length == 0, "A press was lost or repeated.");
            bench.Pointer = new(.25, .75, true, 0, 0);
            Assert(bench.Frame().SequenceEqual(["mouse 0.25 0.75 1 0"]), "A release was lost.");
            bench.Pointer = new(.25, .75, true, 0, 2);
            Assert(bench.Frame().SequenceEqual(["mouse 0.25 0.75 1 2", "mouse 0.25 0.75 1 0"]), "A click between two frames was lost.");
            bench.Pointer = new(1, .3, false, 0, 0);
            Assert(bench.Frame().SequenceEqual(["mouse 0.25 0.75 0 0"]), "Leaving the display was not sent.");
            bench.Pointer = new(1, .4, false, 0, 0);
            Assert(bench.Frame().Length == 0, "The pointer of another display kept the scene busy.");
        });
        test("Clicks on icons and windows, and clicks made while a scene was paused, stay out of it", () =>
        {
            var bench = new Bench(New) { Empty = false };
            bench.Frame();
            bench.Pointer = new(.5, .5, true, 1, 1);
            Assert(bench.Frame().Length == 0, "A click on an icon reached the scene.");
            bench.Empty = true;
            Assert(bench.Frame().Length == 0, "A drag that began on an icon became a click.");
            bench.Pointer = new(.5, .5, true, 0, 0); bench.Frame();
            bench.Input.Hold();
            bench.Pointer = new(.5, .5, true, 4, 7);
            Assert(bench.Frame().Length == 0, "Clicks from the pause reached the scene.");
            bench.Pointer = new(.5, .5, true, 0, 0); bench.Frame();
            bench.Pointer = new(.5, .5, true, 1, 1);
            Assert(bench.Frame().SequenceEqual(["mouse 0.5 0.5 1 1"]), "Clicks did not come back after the pause.");
            bench.Input.React(new(false, true));
            Assert(bench.Frame().SequenceEqual(["mouse 0.5 0.5 0 0"]) && bench.Frame().Length == 0, "Turning clicks off left a button down.");
        });
        test("A slow desktop answer holds no frame back and the click still lands where it was made", () =>
        {
            foreach (bool released in new[] { true, false })
            {
                var bench = new Bench(New) { Later = new() };
                bench.Frame();
                bench.Pointer = new(.2, .3, true, 1, 1);
                Assert(bench.Frame().SequenceEqual(["mouse 0.2 0.3 1 0"]), "A press was sent before the desktop answered.");
                bench.Time = 60; bench.Pointer = new(.4, .3, true, released ? 0 : 1, 0);
                Assert(bench.Frame().SequenceEqual(["mouse 0.4 0.3 1 0"]) && bench.Frame().Length == 0, "The scene stood still while the desktop thought.");
                bench.Time = 200; bench.Later.SetResult(true);
                Assert(bench.Frame().SequenceEqual(["mouse 0.2 0.3 1 1", released ? "mouse 0.4 0.3 1 0" : "mouse 0.4 0.3 1 1"]) && bench.Frame().Length == 0,
                    "The press moved, was lost or stayed down.");
                Assert(bench.Asked == 1, "One press asked the desktop more than once.");
            }
        });
        test("Presses are dropped when the desktop says no, answers too late or the scene has moved on", () =>
        {
            foreach (string why in new[] { "icon", "late", "failed", "paused", "quiet", "off" })
            {
                var bench = new Bench(New) { Later = new() };
                bench.Frame();
                bench.Pointer = new(.2, .3, true, 1, 1); bench.Frame();
                if (why == "paused") bench.Input.Hold();
                if (why is "quiet" or "off") { bench.Input.React(new(why == "quiet", true, Quiet: why == "quiet")); bench.Frame(); bench.Input.React(new(true, true)); }
                bench.Time = why == "late" ? 300 : 100;
                if (why == "failed") bench.Later.SetException(new InvalidOperationException("Explorer is gone")); else bench.Later.SetResult(why != "icon");
                _ = bench.Later.Task.Exception;
                Assert(bench.Frame().Concat(bench.Frame()).All(line => line.EndsWith(" 0", StringComparison.Ordinal)), "The scene got a press: " + why);
                bench.Later = null; bench.Pointer = new(.2, .3, true, 0, 0); bench.Frame();
                bench.Pointer = new(.2, .3, true, 1, 1);
                Assert(bench.Frame().SequenceEqual(["mouse 0.2 0.3 1 1"]), "The next press did not come through: " + why);
            }
        });
        test("Clicks made while Explorer hangs ask it once and never arrive afterwards", () =>
        {
            var bench = new Bench(New) { Later = new() };
            bench.Frame();
            for (int i = 0; i < 20; i++)
            {
                bench.Time += 50; bench.Pointer = new(.5, .5, true, 1, 1); bench.Frame();
                bench.Time += 50; bench.Pointer = new(.5, .5, true, 0, 0);
                Assert(bench.Frame().Length == 0, "A click went through without an answer.");
            }
            Assert(bench.Asked == 1, "Each click left another check waiting for Explorer.");
            bench.Later.SetResult(true);
            Assert(bench.Frame().Length == 0, "An old click arrived when Explorer came back.");
        });
        test("Going quiet lets go of the button, the song and the cover once, also behind a busy renderer", () =>
        {
            string[] rest = ["mouse 0.5 0.5 0 0", "media {\"state\":\"stopped\"}", "cover none"];
            foreach (bool busy in new[] { false, true })
            {
                var bench = new Bench(New);
                var cover = BitmapSource.Create(2, 2, 96, 96, PixelFormats.Bgra32, null, new byte[16], 8); cover.Freeze();
                var song = new SceneSong(true, "Private song", "", "", "", cover);
                bench.Input.SetSong(song); bench.Frame();
                bench.Pointer = new(.2, .3, true, 1, 1);
                Assert(bench.Frame().SequenceEqual(["mouse 0.2 0.3 1 1"]), "The press did not reach the scene.");
                if (busy) bench.Block();
                bench.Input.React(new(true, true, Quiet: true));
                bench.Input.SetSong(song with { Title = "Another private song" });
                if (busy) { Assert(bench.Frame().Length == 0, "A busy renderer got more lines."); bench.Unblock(); }
                Assert(bench.Frame().SequenceEqual(rest), "The scene kept the button or the song in a game.");
                bench.Pointer = new(.6, .3, true, 0, 0);
                Assert(bench.Frame().Length == 0 && bench.Frame().Length == 0, "A quiet scene was told more.");
                bench.Input.React(new(true, true));
                var fresh = bench.Frame();
                Assert(fresh.Length == 3 && fresh[0] == "mouse 0.6 0.3 1 0" && fresh[1].Contains("Another private song") && fresh[2].StartsWith("cover 2 2 "), "The scene did not catch up after the game.");
            }
        });
        test("A scene gets the song and its cover once and forgets them when music is off", () =>
        {
            var bench = new Bench(New); bench.Input.React(new(false, true));
            var cover = BitmapSource.Create(400, 200, 96, 96, PixelFormats.Bgr24, null, new byte[400 * 200 * 3], 1200); cover.Freeze();
            var song = new SceneSong(true, "Песня \"1\"\n", "Группа", "Альбом", "Все", cover);
            bench.Input.SetSong(song);
            var lines = bench.Frame();
            using var media = JsonDocument.Parse(lines[0]["media ".Length..]);
            Assert(lines.Length == 2 && media.RootElement.GetProperty("state").GetString() == "playing" &&
                media.RootElement.GetProperty("title").GetString() == "Песня \"1\"\n" && media.RootElement.GetProperty("albumArtist").GetString() == "Все",
                "The song was changed on its way.");
            var parts = lines[1].Split(' ');
            Assert(parts[0] == "cover" && parts[1] == "256" && parts[2] == "128" && Convert.FromBase64String(parts[3]).Length == 256 * 128 * 4,
                "The cover is not 256 pixels wide BGRA.");
            Assert(bench.Frame().Length == 0, "The song was sent again.");
            bench.Input.SetSong(song with { Playing = false });
            Assert(bench.Frame().Single().Contains("\"paused\""), "A pause sent the cover again or nothing.");
            bench.Input.React(new(false, false));
            Assert(bench.Frame().SequenceEqual(["media {\"state\":\"stopped\"}", "cover none"]), "The song stayed after music was turned off.");
        });
        test("Sound is captured only while a playing scene asks for it", () =>
        {
            var bench = new Bench(New); bench.Input.React(new(false, true));
            Assert(bench.Frame().Length == 0 && bench.Opened == 0, "Sound was captured for a scene that does not listen.");
            Assert(bench.Channel.Read("MayBi live: audio 1\n") == "", "The request for sound went to the diagnostics.");
            Assert(bench.Frame().SequenceEqual(["audio AAAA"]) && bench.Listening == 1, "The scene got no sound.");
            bench.Input.Hold(); Assert(bench.Listening == 0, "A paused scene kept the capture.");
            bench.Frame(); bench.Input.React(new(true, true, Quiet: true));
            Assert(bench.Frame().Length == 0 && bench.Listening == 0, "Something was sent under the lock screen or in a game.");
            bench.Input.React(new(false, true)); bench.Frame(); bench.Input.React(new(false, false)); bench.Frame();
            Assert(bench.Listening == 0, "The capture went on with music turned off.");
            bench.Input.React(new(false, true)); bench.Frame(); bench.Channel.Read("MayBi live: audio 0\n"); bench.Frame();
            Assert(bench.Listening == 0 && bench.Opened == 4, "The capture outlived the scene's interest.");
            bench.Channel.Read("MayBi live: audio 1\n"); bench.Frame(); bench.Input.Dispose();
            Assert(bench.Listening == 0, "A closed scene kept the capture.");
        });
        test("The pointer finds the same spot of a scene in every placement", () =>
        {
            static (double, double, bool) At(Stretch stretch, double x, double y, double scale = 1)
            {
                var (u, v, inside) = ScenePointer.Map(stretch, new(2000, 1000), new(1000, 1000), scale, x, y);
                return (Math.Round(u, 3), Math.Round(v, 3), inside);
            }
            Assert(At(Stretch.Fill, 500, 250) == (.25, .25, true), "Stretch is off.");
            Assert(At(Stretch.UniformToFill, 500, 0) == (.25, .25, true), "The cropped part was not counted.");
            Assert(At(Stretch.Uniform, 750, 250) == (.25, .25, true) && At(Stretch.Uniform, 100, 500) == (0, .5, false), "The bars beside the scene count as scene.");
            Assert(At(Stretch.None, 1200, 500, 1.5) == (.633, .5, true), "Center ignored the display scale.");
            Assert(!At(Stretch.Fill, -1, 5).Item3 && !At(Stretch.Fill, 2000, 5).Item3, "Another display counts as this one.");
        });
        test("Scene sound becomes 48 kHz stereo, keeps left and right apart and is null in silence", () =>
        {
            var buffer = new SceneSoundBuffer(); long position = 0;
            Assert(buffer.Read(ref position) == null, "An empty buffer sent something.");
            var loud = new float[4410 * 2]; for (int i = 0; i < loud.Length; i++) loud[i] = i % 2 == 0 ? .5f : -.25f;
            // In uneven pieces, as Windows delivers them.
            var bytes = MemoryMarshal.AsBytes<float>(loud).ToArray();
            for (int at = 0; at < bytes.Length; at += 8 * 441) buffer.Add(bytes.AsSpan(at, 8 * 441), 44100, 2, 4, true);
            var samples = MemoryMarshal.Cast<byte, short>(Convert.FromBase64String(buffer.Read(ref position)!)).ToArray();
            Assert(Math.Abs(position - 4800) <= 1, "100 ms at 44.1 kHz did not become 100 ms at 48 kHz.");
            Assert(samples.Length == SceneSoundBuffer.Window * 2 && samples.Skip(2).Where((_, i) => i % 2 == 0).All(value => value == 16383) &&
                samples.Skip(2).Where((_, i) => i % 2 == 1).All(value => value == -8191), "The channels or the level changed.");
            Assert(buffer.Read(ref position) == null, "The same sound was sent twice.");
            buffer.Add(new byte[4 * 4800], 48000, 2, 2, false);
            Assert(buffer.Read(ref position) == null, "Silence was sent.");
            buffer.Add([0xff, 0x3f, 0xff, 0x3f], 48000, 1, 2, false);
            var mono = MemoryMarshal.Cast<byte, short>(Convert.FromBase64String(buffer.Read(ref position)!)).ToArray();
            Assert(mono.Length == 4 && mono[2] == mono[3] && mono[2] > 16000, "Mono is not on both sides.");
        });
        test("The two scene switches are saved, shared, reset and restored", () =>
            SettingPathTests.Follow(("WallpaperSceneMusic", false), ("WallpaperSceneMouse", false)));
        test("Scenes follow their two switches, the lock screen, games and the song", () =>
        {
            using var files = new WallpaperTests.Fixture();
            string executable = files.File("MayBi.SceneHost.exe"); files.File("scene.pkg");
            var entry = WallpaperLibraryService.Import(files.File("project.json", "{\"type\":\"scene\",\"file\":\"scene.json\"}"));
            var desktop = new WallpaperTests.FakeDesktop();
            var settings = new Settings { WallpaperLibrary = [entry], WallpaperPauseLocked = false, WallpaperPauseGames = false };
            Assert(settings.WallpaperSceneMouse && settings.WallpaperSceneMusic && JsonSerializer.Deserialize<Settings>("{}")!.WallpaperSceneMusic,
                "The switches are not on by default.");
            using var manager = new WallpaperController(settings, _ => { }, desktop);
            var song = new SceneSong(true, "Song", "", "", "", null);
            manager.SetSong(song);
            manager.ApplyNativeScene(entry, [desktop.Displays[0]], "Fill", executable, files.Directory);
            var scene = desktop.Scenes.Single().Surface;
            Assert(scene.Reactions == new SceneReactions(true, true) && scene.Song == song, "A new scene did not get the switches or the song.");
            scene.Opened = true; manager.Tick();
            settings.WallpaperSceneMusic = false; manager.SettingsChanged();
            Assert(scene.Reactions == new SceneReactions(true, false), "The music switch did not reach the scene.");
            settings.WallpaperSceneMusic = true; settings.WallpaperSceneMouse = false; manager.SettingsChanged();
            Assert(scene.Reactions == new SceneReactions(false, true), "The click switch did not reach the scene.");
            manager.HandleSessionChange(Microsoft.Win32.SessionSwitchReason.SessionLock);
            Assert(!scene.Paused && scene.Reactions.Quiet, "A scene playing under the lock screen still hears the desktop.");
            manager.HandleSessionChange(Microsoft.Win32.SessionSwitchReason.SessionUnlock);
            Assert(!scene.Reactions.Quiet, "The scene stayed quiet after the unlock.");
            manager.GameScreen = () => desktop.Displays[1].Bounds; manager.Tick();
            Assert(!scene.Paused && scene.Reactions.Quiet, "A scene beside a game still listens.");
            manager.SetSong(null); Assert(scene.Song == null, "The end of the music did not reach the scene.");
        });
    }
}
