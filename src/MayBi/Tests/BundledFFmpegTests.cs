using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal static class BundledFFmpegTests
{
    internal static void Run(Action<string, Action> test)
    {
        test("Bundled FFmpeg extracts the exact package into a content-versioned isolated cache", () => Fixture(root =>
        {
            byte[] archive = Archive(("ffmpeg.exe", "synthetic encoder"), ("licenses/NOTICE.txt", "synthetic notice"));
            string path = Prepare(archive, root);
            if (File.ReadAllText(path) != "synthetic encoder" ||
                File.ReadAllText(Path.Combine(Path.GetDirectoryName(path)!, "licenses", "NOTICE.txt")) != "synthetic notice" ||
                Path.GetFileName(Path.GetDirectoryName(path)) != Convert.ToHexString(SHA256.HashData(archive)))
                throw new Exception("The extracted package did not preserve its content or version.");
            if (Prepare(archive, root) != path) throw new Exception("Repeated requests changed the verified package path.");
            string newer = Prepare(Archive(("ffmpeg.exe", "new synthetic encoder")), root);
            if (newer == path || File.ReadAllText(path) != "synthetic encoder")
                throw new Exception("A new package overwrote an older version.");
        }));

        test("Bundled FFmpeg rejects traversal, alternate streams, reserved names and duplicate paths", () => Fixture(root =>
        {
            foreach (string name in new[] { "../escape.txt", "nested/../../escape.txt", "C:\\escape.txt", "/escape.txt", "file.txt:stream", "nested/CON.txt", "trailing./bad.dll", "trailing /bad.dll" })
                Reject(() => Prepare(Archive(("ffmpeg.exe", "encoder"), (name, "unsafe")), root));
            Reject(() => Prepare(Archive(("ffmpeg.exe", "encoder"), ("FFMPEG.EXE", "duplicate")), root));
            Reject(() => Prepare(Archive(("nested/ffmpeg.exe", "wrong location")), root));
            using var buffer = new MemoryStream();
            using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
            {
                Write(zip.CreateEntry("ffmpeg.exe"), "encoder");
                var link = zip.CreateEntry("unsafe.dll");
                link.ExternalAttributes = unchecked((int)0xA1FF0000);
                Write(link, "outside.dll");
            }
            Reject(() => Prepare(buffer.ToArray(), root));
            if (Directory.Exists(root) && Directory.EnumerateDirectories(root).Any())
                throw new Exception("An invalid archive left an extracted directory.");
        }));

        test("Bundled FFmpeg rejects corrupted or unexpected existing cache files", () => Fixture(root =>
        {
            byte[] archive = Archive(("ffmpeg.exe", "trusted encoder"), ("codec.dll", "trusted codec"));
            string path = Prepare(archive, root);
            BundledFFmpeg.ReleaseForTests(root);
            File.WriteAllText(path, "changed encoder");
            Reject(() => Prepare(archive, root));
            File.WriteAllText(path, "trusted encoder");
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(path)!, "extra.dll"), "unexpected module");
            Reject(() => Prepare(archive, root));
        }));

        test("Bundled FFmpeg holds verified runtime files against in-process tampering", () => Fixture(root =>
        {
            string path = Prepare(Archive(("ffmpeg.exe", "encoder"), ("codec.dll", "codec")), root);
            bool blocked = false;
            try { File.WriteAllText(path, "changed"); }
            catch (IOException) { blocked = true; }
            if (!blocked) throw new Exception("A verified runtime file remained writable.");
            blocked = false;
            string directory = Path.GetDirectoryName(path)!;
            try { Directory.Move(directory, directory + "-moved"); }
            catch (IOException) { blocked = true; }
            if (!blocked) throw new Exception("The verified runtime directory could be replaced while its files were leased.");
        }));

        test("Bundled FFmpeg publishes one complete directory for concurrent requests", () => Fixture(root =>
        {
            byte[] archive = Archive(("ffmpeg.exe", "encoder"), ("codec.dll", "codec"));
            var requests = Enumerable.Range(0, 6).Select(_ => BundledFFmpeg.PrepareForTestsAsync(archive, root, CancellationToken.None)).ToArray();
            Task.WhenAll(requests).GetAwaiter().GetResult();
            if (requests.Select(request => request.Result).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 1 ||
                Directory.EnumerateDirectories(root).Count() != 1)
                throw new Exception("Concurrent extraction published duplicate or unfinished directories.");
        }));

        test("Bundled FFmpeg cancellation leaves an unstarted cache untouched", () => Fixture(root =>
        {
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            Cancelled(() => BundledFFmpeg.PrepareForTestsAsync(Archive(("ffmpeg.exe", "encoder")), root, cancellation.Token).GetAwaiter().GetResult());
            if (Directory.Exists(root)) throw new Exception("Cancelled extraction created a cache.");
        }));

        test("Bundled FFmpeg cancellation interrupts waiting for another process extraction lock", () => Fixture(root =>
        {
            byte[] archive = Archive(("ffmpeg.exe", "encoder"));
            Directory.CreateDirectory(root);
            string digest = Convert.ToHexString(SHA256.HashData(archive));
            using var extractionLock = new FileStream(Path.Combine(root, "." + digest + ".lock"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
            using var cancellation = new CancellationTokenSource(150);
            Cancelled(() => BundledFFmpeg.PrepareForTestsAsync(archive, root, cancellation.Token).GetAwaiter().GetResult());
            if (Directory.EnumerateDirectories(root).Any()) throw new Exception("Cancellation published an unfinished package.");
        }));
    }

    private static string Prepare(byte[] archive, string root) =>
        BundledFFmpeg.PrepareForTestsAsync(archive, root, CancellationToken.None).GetAwaiter().GetResult();

    private static byte[] Archive(params (string Name, string Content)[] entries)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
            foreach (var entry in entries) Write(zip.CreateEntry(entry.Name), entry.Content);
        return buffer.ToArray();
    }

    private static void Write(ZipArchiveEntry entry, string content)
    {
        using var stream = entry.Open();
        stream.Write(Encoding.UTF8.GetBytes(content));
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new Exception("Unsafe package or cache content was accepted.");
    }

    private static void Cancelled(Action action)
    {
        try { action(); }
        catch (OperationCanceledException) { return; }
        throw new Exception("Cancellation was ignored.");
    }

    private static void Fixture(Action<string> check)
    {
        string fixture = Path.Combine(Path.GetTempPath(), "MayBi-ffmpeg-test-" + Guid.NewGuid().ToString("N"));
        string root = Path.Combine(fixture, "cache");
        try { Directory.CreateDirectory(fixture); check(root); }
        finally
        {
            BundledFFmpeg.ReleaseForTests(root);
            if (Directory.Exists(fixture)) Directory.Delete(fixture, true);
        }
    }
}
