using System;
using System.IO;
using System.Text.Json;
using System.Threading;

namespace MayBi;

internal static class WorkshopSceneRendererTests
{
    internal static void Run(Action<string, Action> test)
    {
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
