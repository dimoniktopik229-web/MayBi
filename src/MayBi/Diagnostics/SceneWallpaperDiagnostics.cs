using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Interop;

namespace MayBi;

internal static class SceneWallpaperDiagnostics
{
    internal static async Task Run(OverlayWindow overlay, string directory, Action<string, bool> check)
    {
        string[] args = Environment.GetCommandLineArgs();
        if (!args.Contains("--isolated-diagnostics")) throw new InvalidOperationException("Isolated diagnostics are required.");
        string Argument(string key)
        {
            int index = Array.IndexOf(args, key);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : "";
        }

        overlay.Hide();
        string executable = Argument("--scene-host"), fixture = Argument("--scene-fixture");
        if (!File.Exists(executable) || !File.Exists(fixture)) throw new ArgumentException("Provide a scene host and a synthetic scene fixture.");
        using (var parent = new HwndSource(new HwndSourceParameters("MayBi isolated scene playback")
        {
            PositionX = -16000, PositionY = -16000, Width = 480, Height = 320,
            WindowStyle = unchecked((int)0x90000000), ExtendedWindowStyle = 0x08000080
        }))
        {
            var monitor = new WallpaperMonitor("isolated-scene", "Synthetic scene monitor", 0, new(0, 0, 480, 320), true);
            Exception? error = null;
            using var surface = DesktopSceneWallpaper.CreateIsolated(executable, fixture, "", monitor, parent.Handle, ex => error = ex);
            async Task<bool> Until(Func<bool> state, TimeSpan timeout)
            {
                var watch = Stopwatch.StartNew();
                while (!state() && error == null && watch.Elapsed < timeout) await Task.Delay(50);
                if (error != null) throw error;
                return state();
            }
            await Until(() => surface.Snapshot.Opened, TimeSpan.FromSeconds(47));
            var first = surface.Snapshot;
            check("MayBi receives a valid scene frame on its own synthetic desktop layer",
                first.Opened && first.ParentHandle == parent.Handle.ToInt64() && !first.AttachedToDesktop && surface.SharedImage != null);
            if (!first.Opened) throw new TimeoutException("The isolated MayBi scene did not open.");
            check("MayBi presents successive frames from the live renderer",
                await Until(() => surface.Snapshot.PositionSeconds > first.PositionSeconds, TimeSpan.FromSeconds(5)));
            surface.SetPaused(true);
            double paused = surface.Snapshot.PositionSeconds;
            await Task.Delay(350);
            check("Pausing a scene holds its frame", surface.Snapshot.Paused && surface.Snapshot.PositionSeconds == paused);
            surface.SetPaused(false);
            check("Resuming a scene continues from the held frame",
                await Until(() => !surface.Snapshot.Paused && surface.Snapshot.PositionSeconds > paused, TimeSpan.FromSeconds(5)));
            int pid = surface.HelperProcessId;
            using var helper = Process.GetProcessById(pid);
            surface.Dispose();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(6));
            await helper.WaitForExitAsync(timeout.Token);
            check("Stopping a scene destroys the isolated surface and releases its renderer", !surface.Alive && helper.HasExited);
        }

        // A real Workshop file can be checked without displaying or capturing
        // its artwork. Only frame fingerprints are persisted.
        string real = Argument("--scene-probe-source");
        if (real.Length == 0) return;
        const int width = 640, height = 360, fps = 15, count = 24;
        using var renderer = new WorkshopSceneFrames(executable, real, Argument("--scene-probe-assets"), width, height, fps);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(75));
        var pixels = new byte[width * height * 4];
        var hashes = new System.Collections.Generic.HashSet<string>();
        for (int i = 0; i < count; i++)
        {
            await renderer.ReadAsync(pixels, TimeSpan.FromSeconds(i == 0 ? 45 : 10), limit.Token);
            hashes.Add(Convert.ToHexString(SHA256.HashData(pixels)));
        }
        check("The original Workshop package streams distinct live frames through MayBi's scene reader", hashes.Count > 1);
        File.WriteAllText(Path.Combine(directory, "workshop-scene-evidence.json"),
            JsonSerializer.Serialize(new { Frames = count, DistinctFrames = hashes.Count, Width = width, Height = height, Fps = fps }));
    }
}
