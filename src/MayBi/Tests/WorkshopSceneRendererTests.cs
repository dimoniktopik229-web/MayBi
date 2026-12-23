using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace MayBi;

internal static class WorkshopSceneRendererTests
{
    internal static void Run(Action<string, Action> test)
    {
        test("Native scene properties preserve author data and reject structured or unbounded pipe input", () =>
        {
            var properties = new Dictionary<string, JsonElement> { ["rain"] = JsonSerializer.SerializeToElement(false),
                ["label"] = JsonSerializer.SerializeToElement("Автор\n<small>hello</small>") };
            string input = WorkshopSceneFrames.SerializeProperties(properties);
            using var parsed = JsonDocument.Parse(input);
            if (input.Contains('\n') || parsed.RootElement.GetProperty("rain").GetBoolean() ||
                parsed.RootElement.GetProperty("label").GetString() != "Автор\n<small>hello</small>")
                throw new InvalidOperationException("Author values were changed or escaped the single-line pipe boundary.");
            foreach (JsonElement invalid in new[] { JsonSerializer.SerializeToElement(new { path = "C:/test" }),
                JsonSerializer.SerializeToElement(new[] { 1 }), JsonSerializer.SerializeToElement(new string('x', 4097)) })
            {
                properties["invalid"] = invalid;
                try { WorkshopSceneFrames.SerializeProperties(properties); }
                catch (InvalidDataException) { continue; }
                throw new InvalidOperationException("Unsupported scene property crossed the native boundary.");
            }
        });
        test("Author property ordering and groups survive unsupported descriptors before useful controls", () =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "MayBi-author-metadata-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var descriptors = new Dictionary<string, object>();
                for (int i = 0; i < 140; i++) descriptors["unsupported" + i] = new { type = "usershortcut", value = "", order = i };
                descriptors["environment"] = new { type = "group", text = "Environement", order = 150 };
                descriptors["rain"] = new { type = "bool", text = "Rain", value = true, order = 152 };
                descriptors["watermark"] = new { type = "bool", text = "WaterMark", value = true, order = 151 };
                string path = Path.Combine(folder, "project.json");
                File.WriteAllText(path, JsonSerializer.Serialize(new { general = new { properties = descriptors } }));
                var properties = WallpaperEngineClient.ReadProperties(path);
                if (properties.Count != 2 || properties[0].Key != "watermark" || properties[1].Key != "rain" ||
                    properties[0].Group != "Environement" || properties[0].Caption != "WaterMark")
                    throw new InvalidOperationException("Author controls were truncated, reordered, renamed or lost their group.");
            }
            finally { Directory.Delete(folder, true); }
        });
        test("A playing scene takes changed properties without restarting, and reopens only when asked to", () =>
        {
            static void Assert(bool value, string reason) { if (!value) throw new InvalidOperationException(reason); }
            using var files = new WallpaperTests.Fixture();
            string executable = files.File("MayBi.SceneHost.exe");
            files.File("scene.pkg");
            var entry = WallpaperLibraryService.Import(files.File("project.json",
                "{\"type\":\"scene\",\"file\":\"scene.json\",\"general\":{\"properties\":{" +
                "\"rain\":{\"type\":\"bool\",\"value\":true},\"speed\":{\"type\":\"slider\",\"value\":1,\"min\":0,\"max\":5}}}}"));
            var desktop = new WallpaperTests.FakeDesktop();
            var settings = new Settings { WallpaperLibrary = [entry] };
            using var manager = new WallpaperController(settings, _ => { }, desktop);
            var screen = new[] { desktop.Displays[0] };
            manager.ApplyNativeScene(entry, screen, "Fit", executable, files.Directory);
            manager.Tick();
            var first = desktop.Scenes.Single().Surface;
            first.LiveProperties = true;
            manager.ApplySelectedProperties(entry, screen, new Dictionary<string, JsonElement> { ["rain"] = JsonSerializer.SerializeToElement(false) });
            Assert(desktop.Scenes.Count == 1 && !first.Disposed && first.Updates.Single().Keys.Single() == "rain" &&
                !settings.WallpaperAssignments.Single().Properties["rain"].GetBoolean(), "A live change restarted the scene or was not saved.");
            manager.ApplySelectedProperties(entry, screen, new Dictionary<string, JsonElement> { ["speed"] = JsonSerializer.SerializeToElement(3) });
            var changed = first.Updates.Last();
            Assert(changed.Count == 2 && changed["rain"].GetBoolean() && changed["speed"].GetInt32() == 3,
                "A property returned to the author's value was not sent to the renderer.");
            first.Reload!();
            Assert(desktop.Scenes.Count == 2, "A change the renderer could not show did not reopen the scene.");
            first.Reload!();
            Assert(desktop.Scenes.Count == 2, "An answer for a replaced scene reopened it again.");
        });
        test("Renderer answers are taken out of diagnostics and reload is reported once", () =>
        {
            static void Assert(bool value, string reason) { if (!value) throw new InvalidOperationException(reason); }
            using var sent = new MemoryStream();
            var channel = new WorkshopSceneFrames.LivePropertyChannel(new StreamWriter(sent) { AutoFlush = true });
            int reloads = 0;
            Assert(!channel.TrySend("{}", () => reloads++), "A change was sent to a renderer that never offered to take it.");
            channel.SendFirstAsync("{}").GetAwaiter().GetResult();
            Assert(channel.Read("warning: texture\nMayBi live: prop") == "warning: texture\n" && channel.Read("erties 1\r\n") == "",
                "The renderer's greeting was not recognised across two reads.");
            Assert(channel.TrySend("{\"a\":1}", () => reloads++) && channel.TrySend("{\"b\":2}", () => reloads++), "A change was refused.");
            string rest = channel.Read("MayBi live: applied 1\nMayBi live: reload 2\nMayBi live: reload 2\nMayBi live: renderer failed\n");
            Assert(reloads == 1 && rest == "MayBi live: renderer failed\n", "Answers were miscounted or an error line was hidden.");
        });
        test("Workshop scene receipt rejects truncated frames and script errors", () =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "MayBi-scene-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string frames = Path.Combine(folder, "frames.rgba"), receipt = Path.Combine(folder, "result.json");
                File.WriteAllBytes(frames, new byte[16]);
                void Write(int scripts = 0, string status = "complete", int width = 2) => File.WriteAllText(receipt,
                    JsonSerializer.Serialize(new { status, written_frames = 1, renderer_error_count = 0,
                        source_script_error_count = scripts, pixel_format = "rgba8", readback_width = width, readback_height = 2 }));
                void Reject()
                {
                    try { WorkshopSceneRenderer.ValidateReceipt(receipt, frames, 1, 16, 2, 2); }
                    catch (InvalidDataException) { return; }
                    throw new InvalidOperationException("The invalid scene receipt was accepted.");
                }
                Write(); WorkshopSceneRenderer.ValidateReceipt(receipt, frames, 1, 16, 2, 2);
                Write(scripts: 1); Reject();
                Write(status: "failed"); Reject();
                Write(width: 1); Reject();
                Write(); File.WriteAllBytes(frames, new byte[15]); Reject();
            }
            finally { Directory.Delete(folder, true); }
        });
        test("Workshop scene invalid requests and cancellation create no capture directory", () =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "MayBi-scene-missing-" + Guid.NewGuid().ToString("N"));
            var request = new WorkshopSceneRenderRequest("missing.exe", "missing-assets", "missing-source", folder,
                Width: 3840, Height: 2160, Fps: 60, Seconds: 30);
            try { WorkshopSceneRenderer.RenderAsync(request).GetAwaiter().GetResult(); throw new InvalidOperationException("Unbounded request accepted."); }
            catch (InvalidDataException) { }
            using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
            try { WorkshopSceneRenderer.RenderAsync(request, cancelled.Token).GetAwaiter().GetResult(); throw new InvalidOperationException("Cancelled request accepted."); }
            catch (OperationCanceledException) { }
            if (Directory.Exists(folder)) throw new InvalidOperationException("Validation created an output directory.");
        });
        test("Workshop scene refuses output inside the source before starting external tools", () =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "MayBi-scene-source-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string renderer = Path.Combine(folder, "wpe-render.exe"), source = Path.Combine(folder, "scene.json");
                File.WriteAllText(renderer, "not executable"); File.WriteAllText(source, "{}");
                string output = Path.Combine(folder, "capture");
                try
                {
                    WorkshopSceneRenderer.RenderAsync(new(renderer, "", source, output)).GetAwaiter().GetResult();
                    throw new InvalidOperationException("Source output was allowed.");
                }
                catch (InvalidDataException) { }
                if (Directory.Exists(output) || File.ReadAllText(source) != "{}")
                    throw new InvalidOperationException("Rejected capture modified its source folder.");
            }
            finally { Directory.Delete(folder, true); }
        });
    }
}
