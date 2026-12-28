using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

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

        // The optional Workshop probe uses the supplied package and an owned test window.
        string real = Argument("--scene-probe-source");
        if (real.Length == 0) return;
        string realExecutable = Argument("--scene-probe-host");
        if (realExecutable.Length == 0) realExecutable = executable;
        if (!File.Exists(realExecutable)) throw new FileNotFoundException("The real scene probe host was not found.", realExecutable);
        bool native=args.Contains("--scene-probe-native");
        var options=native?WallpaperRenderOptions.Create("Balanced",60,2560,1440,"Display"):new WallpaperRenderOptions(640,360,15);
        int width=options.Width,height=options.Height,fps=options.Fps;
        const int count = 24;
        using var renderer = new WorkshopSceneFrames(realExecutable, real, Argument("--scene-probe-assets"), width, height, fps);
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
        renderer.Dispose();
        // Saving supplied Workshop artwork and testing its author settings are
        // explicit diagnostics options; no desktop/profile assignment is made.
        if (!args.Contains("--scene-probe-author")) return;
        string metadata = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(real))!, "project.json");
        var available = WallpaperEngineClient.ReadProperties(metadata);
        var values = new Dictionary<string, JsonElement>();
        foreach (string key in new[] { "watermark", "vignette" })
            if (available.Any(p => p.Key == key && p.Type == "bool" && p.Value.ValueKind == JsonValueKind.True))
                values.Add(key, JsonSerializer.SerializeToElement(false));
        if (values.Count == 0) throw new InvalidDataException("The supplied scene has no supported watermark or vignette author switch for this probe.");
        var validated = WallpaperEngineClient.Validate(values, available);
        async Task<byte[]> FirstFrame(IReadOnlyDictionary<string, JsonElement>? properties,int frameWidth,int frameHeight)
        {
            using var probe = new WorkshopSceneFrames(realExecutable, real, Argument("--scene-probe-assets"), frameWidth, frameHeight, fps,
                properties, diagnosticEpochMilliseconds: 1806883200000);
            byte[] frame = new byte[frameWidth * frameHeight * 4];
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(55));
            await probe.ReadAsync(frame, TimeSpan.FromSeconds(50), timeout.Token);
            return frame;
        }
        byte[] baseline = await FirstFrame(null,width,height);
        byte[] repeated = await FirstFrame(null,width,height);
        byte[] changed = await FirstFrame(validated,width,height);
        string Fingerprint(byte[] frame) => Convert.ToHexString(SHA256.HashData(frame));
        bool deterministic = baseline.AsSpan().SequenceEqual(repeated);
        check("The native author-property probe reproduces its baseline at a fixed scene clock", deterministic);
        check("Changing real scene author switches changes the native rendered pixels without Wallpaper Engine",
            deterministic && !baseline.AsSpan().SequenceEqual(changed));
        if (args.Contains("--scene-probe-save-frame"))
        {
            void Save(byte[] frame,int frameWidth,int frameHeight,string name)
            {
                var bitmap = BitmapSource.Create(frameWidth,frameHeight,96,96,PixelFormats.Bgra32,null,frame,frameWidth*4);
                var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var file = File.Create(Path.Combine(directory, name)); encoder.Save(file);
            }
            Save(baseline,width,height,"workshop-scene-frame.png");
            Save(changed,width,height,"workshop-scene-author-frame.png");
            if(native)Save(await FirstFrame(null,960,540),960,540,"workshop-scene-previous-540p.png");
        }
        File.WriteAllText(Path.Combine(directory, "workshop-scene-author-evidence.json"), JsonSerializer.Serialize(new
        {
            Properties = validated, Baseline = Fingerprint(baseline), Repeated = Fingerprint(repeated), Changed = Fingerprint(changed),
            Deterministic = deterministic, Width = width, Height = height, Fps = fps, FixedEpochMilliseconds = 1806883200000,
            UsesWallpaperEngine = false
        }, new JsonSerializerOptions { WriteIndented = true }));
        using var realParent=new HwndSource(new HwndSourceParameters("MayBi Workshop playback acceptance")
        {
            PositionX=-16000,PositionY=-16000,Width=width,Height=height,
            WindowStyle=unchecked((int)0x90000000),ExtendedWindowStyle=0x08000080
        });
        var realMonitor=new WallpaperMonitor("workshop-acceptance","Workshop acceptance",0,new(0,0,width,height),true);
        Exception? realFailure=null;
        using var realSurface=DesktopSceneWallpaper.CreateIsolated(realExecutable,real,Argument("--scene-probe-assets"),
            realMonitor,realParent.Handle,error=>realFailure=error,options,validated,"Fill");
        var watch=Stopwatch.StartNew();
        while(realSurface.Snapshot.PositionSeconds<3d/fps&&realFailure==null&&watch.Elapsed<TimeSpan.FromSeconds(20))
            await Task.Delay(45);
        if(realFailure!=null)throw realFailure;
        var realSnapshot=realSurface.Snapshot;
        check("MayBi presents the actual Workshop scene with author values on its owned wallpaper surface",
            realSnapshot.Opened&&realSnapshot.PositionSeconds>=3d/fps&&realSnapshot.ParentHandle==realParent.Handle.ToInt64()&&
            !realSnapshot.AttachedToDesktop&&realSnapshot.VideoWidth==width&&realSnapshot.VideoHeight==height);
        if(native)
        {
            check("Native scene pixels and both fill surfaces cover the entire 2560x1440 monitor",
                (width,height)==(2560,1440)&&(realSnapshot.Width,realSnapshot.Height)==(2560,1440)&&realSurface.PaintSize==(2560,1440));
            File.WriteAllText(Path.Combine(directory,"scene-fill-evidence.json"),JsonSerializer.Serialize(new
            {
                FrameWidth=realSnapshot.VideoWidth,FrameHeight=realSnapshot.VideoHeight,
                LayerWidth=realSnapshot.Width,LayerHeight=realSnapshot.Height,
                ClientWidth=realSurface.PaintSize.Width,ClientHeight=realSurface.PaintSize.Height
            }));
        }
        realSurface.SetPaused(true);
        double pausedAt=realSurface.Snapshot.PositionSeconds;
        await Task.Delay(350);
        check("MayBi pauses the actual Workshop scene without changing its displayed frame",
            realSurface.Snapshot.Paused&&realSurface.Snapshot.PositionSeconds==pausedAt);
        if(args.Contains("--scene-probe-save-frame")&&realSurface.SharedImage is BitmapSource liveFrame)
        {
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(liveFrame));
            using var file=File.Create(Path.Combine(directory,"workshop-scene-maybi-surface.png"));
            encoder.Save(file);
        }
    }
}
