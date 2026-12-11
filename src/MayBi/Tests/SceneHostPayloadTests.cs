using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace MayBi;

internal static class SceneHostPayloadTests
{
    private static readonly string[] Required = { "avcodec-62.dll", "avformat-62.dll", "avutil-60.dll", "libc++.dll",
        "libunwind.dll", "swresample-6.dll", "swscale-9.dll", "LICENSE-GPL.txt", "THIRD-PARTY-NOTICES.md" };

    internal static void Run(Action<string, Action> test)
    {
        RunRenderer(test);
        static void Assert(bool value, string reason) { if (!value) throw new Exception(reason); }
        test("Bundled SceneHost installs beside the app, stays on a repeat and replaces only its own older copy", () =>
        {
            using var files = new Fixture();
            string app = files.Folder("app");
            using (var payload = Payload("first"))
                Assert(WallpaperSceneHost.InstallBundled(payload, app), "The bundled companion was not installed.");
            string component = Path.Combine(app, WallpaperSceneHost.DirectoryName);
            string executable = Path.Combine(component, WallpaperSceneHost.Executable);
            Assert(WallpaperSceneHost.Resolve("", app) == executable && File.ReadAllText(Path.Combine(component, "LICENSE-GPL.txt")) == "first",
                "MayBi did not find the companion installed from the setup.");
            using (var same = Payload("first")) WallpaperSceneHost.InstallBundled(same, app);
            using (var newer = Payload("second")) WallpaperSceneHost.InstallBundled(newer, app);
            Assert(File.ReadAllText(Path.Combine(component, "LICENSE-GPL.txt")) == "second" &&
                Directory.EnumerateDirectories(app).Select(Path.GetFileName).SequenceEqual(new[] { WallpaperSceneHost.DirectoryName }),
                "An update did not replace the companion MayBi installed, or left its old copy behind.");
            Assert(WallpaperSceneHost.IsRetired(Path.Combine(app, "SceneHost." + Guid.NewGuid().ToString("N") + ".old")) &&
                !WallpaperSceneHost.IsRetired(component) && !WallpaperSceneHost.IsRetired(Path.Combine(app, "SceneHost.backup.old")),
                "Cleanup would match the installed companion or a folder it did not create.");
            Assert(WallpaperSceneHost.InstallBundled(null, app) == false && File.Exists(executable), "A setup without a companion changed the installed one.");

            string manual = files.Folder("manual");
            string manualComponent = Path.Combine(manual, WallpaperSceneHost.DirectoryName);
            Directory.CreateDirectory(manualComponent);
            File.WriteAllText(Path.Combine(manualComponent, WallpaperSceneHost.Executable), "placed by the user");
            try
            {
                using var payload = Payload("third");
                WallpaperSceneHost.InstallBundled(payload, manual);
                throw new InvalidOperationException("A companion that MayBi did not install was replaced.");
            }
            catch (IOException) { }
            Assert(File.ReadAllText(Path.Combine(manualComponent, WallpaperSceneHost.Executable)) == "placed by the user",
                "A companion that MayBi did not install was changed.");
        });
        test("Bundled SceneHost payload rejects unsafe or incomplete archives", () =>
        {
            using var files = new Fixture();
            foreach (string name in new[] { "../outside.dll", "/rooted.dll", "C:/drive.dll", "nested/../../up.dll" })
            {
                using var archive = new MemoryStream();
                using (var zip = new ZipArchive(archive, ZipArchiveMode.Create, leaveOpen: true))
                using (var writer = new StreamWriter(zip.CreateEntry(name).Open())) writer.Write("unsafe");
                archive.Position = 0;
                string target = Path.Combine(files.Root, "extract-" + Guid.NewGuid().ToString("N"));
                try
                {
                    WallpaperSceneHost.ExtractPayload(archive, target);
                    throw new InvalidOperationException("An unsafe SceneHost entry was extracted: " + name);
                }
                catch (InvalidDataException) { }
                Assert(!File.Exists(Path.Combine(files.Root, "outside.dll")) && !File.Exists(Path.Combine(files.Root, "up.dll")),
                    "An unsafe SceneHost entry was written outside its folder.");
            }
            string app = files.Folder("incomplete");
            using var incomplete = Payload("partial", skip: "avcodec-62.dll");
            try
            {
                WallpaperSceneHost.InstallBundled(incomplete, app);
                throw new InvalidOperationException("An incomplete SceneHost payload was installed.");
            }
            catch (IOException error) { Assert(error.Message.Contains("avcodec-62.dll", StringComparison.Ordinal), "The missing companion file was not named."); }
            Assert(!Directory.Exists(Path.Combine(app, WallpaperSceneHost.DirectoryName)), "An incomplete companion left files behind.");
        });
    }

    internal static void RunRenderer(Action<string, Action> test)
    {
        test("Scene renderers join a job that Windows closes with MayBi", () =>
        {
            var start = new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c ping -n 30 127.0.0.1 >nul") { CreateNoWindow = true, UseShellExecute = false };
            using var child = System.Diagnostics.Process.Start(start)!;
            try
            {
                if (!WorkshopSceneFrames.RendererJob.Attach(child)) throw new Exception("A scene renderer was not attached to the cleanup job.");
            }
            finally { try { child.Kill(entireProcessTree: true); child.WaitForExit(5000); } catch (InvalidOperationException) { } }
        });
    }

    private static MemoryStream Payload(string marker, string? skip = null)
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var exe = zip.CreateEntry(WallpaperSceneHost.Executable).Open()) exe.Write(Image());
            foreach (string name in Required.Where(name => name != skip))
                using (var writer = new StreamWriter(zip.CreateEntry(name).Open())) writer.Write(marker);
        }
        stream.Position = 0;
        return stream;
    }

    // Smallest PE header the companion check reads, for the architecture this test runs on.
    private static byte[] Image()
    {
        byte[] image = new byte[512];
        BinaryPrimitives.WriteUInt16LittleEndian(image, 0x5a4d);
        BinaryPrimitives.WriteInt32LittleEndian(image.AsSpan(0x3c), 0x80);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x80), 0x4550);
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x84), RuntimePlatform.PeMachine);
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x94), 240);
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x96), 0x0022);
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(0x98), 0x20b);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(0x98 + 108), 16);
        return image;
    }

    private sealed class Fixture : IDisposable
    {
        internal string Root { get; } = Path.Combine(Path.GetTempPath(), "MayBi-scenehost-tests-" + Guid.NewGuid().ToString("N"));
        internal Fixture() => Directory.CreateDirectory(Root);
        internal string Folder(string name) { string path = Path.Combine(Root, name); Directory.CreateDirectory(path); return path; }
        public void Dispose()
        {
            string path = Path.GetFullPath(Root);
            if (!path.StartsWith(Path.GetFullPath(Path.GetTempPath()) + "MayBi-scenehost-tests-", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Unexpected test directory.");
            Directory.Delete(path, true);
        }
    }
}
