using System;
using System.Buffers.Binary;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace MayBi;

internal static class WorkshopSceneMediaTests
{
    internal static void Run(Action<string, Action> test)
    {
        static void Assert(bool pass, string reason) { if (!pass) throw new InvalidOperationException(reason); }
        static bool Reject(Action action)
        { try { action(); return false; } catch (InvalidDataException) { return true; } catch (EndOfStreamException) { return true; } }
        test("Workshop media lists explicit native and embedded assets without creating cache or changing source", () =>
        {
            using var files = new Fixture();
            byte[] image = ImageBytes(false), jpeg = ImageBytes(true), video = Movie();
            string package = files.Package(("pictures/direct.png", image), ("pictures/photo.jpg", jpeg),
                ("movies/clip.mp4", video), ("textures/embedded.tex", Texture(image, 3)),
                ("textures/video.tex", Texture(video, 4)), ("scene.json", Encoding.UTF8.GetBytes("{}")));
            byte[] original = File.ReadAllBytes(package);
            var options = WorkshopSceneMedia.List(package);
            Assert(options.Count == 5 && options.Count(item => item.Embedded) == 2 && options.Count(item => item.Kind == "Video") == 2, "Media options did not preserve individual assets.");
            Assert(options.Any(item => item.Name == "textures/embedded.tex#image-1"), "Embedded asset has no explicit stable name.");
            Assert(original.SequenceEqual(File.ReadAllBytes(package)) && !Directory.Exists(files.Cache), "Listing wrote cache or source data.");
        });
        test("Workshop extraction is byte-exact atomic and stable across repeated explicit imports", () =>
        {
            using var files = new Fixture(); byte[] image = ImageBytes(false);
            string package = files.Package(("textures/caption.tex", Texture(image, 3)));
            string output = WorkshopSceneMedia.Extract(package, "textures/caption.tex#image-1", files.Cache);
            string repeated = WorkshopSceneMedia.Extract(package, "textures/caption.tex#image-1", files.Cache);
            Assert(output == repeated && Path.GetExtension(output) == ".png" && File.ReadAllBytes(output).SequenceEqual(image), "Extraction changed image bytes or stable output identity.");
            Assert(Directory.GetFiles(files.Cache).Length == 1 && File.Exists(package), "Extraction left partials or touched source.");
            byte[] corrupt = new byte[image.Length]; File.WriteAllBytes(output, corrupt);
            Assert(Reject(() => WorkshopSceneMedia.Extract(package, "textures/caption.tex#image-1", files.Cache)) && File.ReadAllBytes(output).SequenceEqual(corrupt), "A corrupt existing output was trusted or overwritten.");
        });
        test("Workshop GIF cover imports a static PNG and recognizes packaged scene.json metadata",()=>
        {
            using var files=new Fixture();
            string gif=Path.Combine(files.Source,"preview.gif"),manifest=Path.Combine(files.Source,"project.json");
            using(var frame=new Bitmap(16,10))frame.Save(gif,ImageFormat.Gif);
            byte[] before=File.ReadAllBytes(gif);
            string package=Path.Combine(files.Source,"scene.pkg");
            File.Move(files.Package(("image.png",ImageBytes(false))),package);
            File.WriteAllText(manifest,"{\"type\":\"scene\",\"file\":\"scene.json\",\"preview\":\"preview.gif\"}");
            var source=WallpaperLibraryService.Import(manifest);
            var cover=WallpaperLibraryService.AsCover(source,files.Cache);
            Assert(WallpaperLibraryService.PackagePath(source)==package&&cover.Kind=="Image"&&cover.WorkshopSource=="Cover"&&
                Path.GetExtension(cover.Path)==".png"&&File.ReadAllBytes(gif).SequenceEqual(before),"GIF cover or packaged scene handling modified the project or lost its type.");
            Assert(WallpaperLibraryService.AsCover(source,files.Cache).Path==cover.Path&&Directory.GetFiles(files.Cache).Length==1,
                "Repeated GIF extraction did not reuse its static cover.");
        });
        test("Workshop extraction rejects package paths duplicate names and invalid directory bounds", () =>
        {
            using var files = new Fixture(); byte[] image = ImageBytes(false);
            foreach (string unsafeName in new[] { "../outside.png", "C:/outside.png", "pictures/../outside.png", "asset.png#image-1" })
                Assert(Reject(() => WorkshopSceneMedia.List(files.Package((unsafeName, image)))), "Unsafe package name accepted: " + unsafeName);
            Assert(Reject(() => WorkshopSceneMedia.List(files.Package(("A.png", image), ("a.png", image)))), "Ambiguous case-folded names accepted.");
            string broken = files.Package(("image.png", image));
            byte[] bytes = File.ReadAllBytes(broken);
            int offsetField = 4 + 8 + 4 + 4 + Encoding.UTF8.GetByteCount("image.png");
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(offsetField, 4), uint.MaxValue);
            File.WriteAllBytes(broken, bytes);
            Assert(Reject(() => WorkshopSceneMedia.List(broken)), "An out-of-bounds package offset was accepted.");
            Assert(!Directory.Exists(files.Cache), "Rejected listing created cache files.");
        });
        test("Workshop media ignores unsupported compression corrupt headers oversized dimensions and audio-only MP4", () =>
        {
            using var files = new Fixture(); byte[] image = ImageBytes(false), huge = (byte[])image.Clone();
            BinaryPrimitives.WriteUInt32BigEndian(huge.AsSpan(16, 4), 20000);
            string package = files.Package(("compressed.tex", Texture(image, 3, compressed: true)),
                ("unknown.tex", Encoding.ASCII.GetBytes("TEXV0005 arbitrary PNG bytes are not a mip table")),
                ("huge.png", huge), ("audio.mp4", Movie(video: false)), ("false.mp4", Encoding.ASCII.GetBytes("ordinary text")));
            Assert(WorkshopSceneMedia.List(package).Count == 0, "An unsupported/invalid payload was offered as media.");
        });
        test("Workshop MP4 texture uses its known V4 conditional header and is extracted without execution", () =>
        {
            using var files = new Fixture(); byte[] video = Movie();
            string package = files.Package(("textures/movie.tex", Texture(video, 4)));
            var choice = WorkshopSceneMedia.List(package).Single();
            string output = WorkshopSceneMedia.Extract(package, choice.Name, files.Cache);
            Assert(choice.Kind == "Video" && choice.Embedded && output.EndsWith(".mp4", StringComparison.Ordinal) && File.ReadAllBytes(output).SequenceEqual(video), "Known V4 MP4 payload was changed or misidentified.");
        });
        test("Workshop extraction requires a named option and a cache outside the source folder", () =>
        {
            using var files = new Fixture(); string package = files.Package(("image.png", ImageBytes(false)));
            Assert(Reject(() => WorkshopSceneMedia.Extract(package, "../outside.png", files.Cache)), "Unlisted name reached extraction.");
            Assert(Reject(() => WorkshopSceneMedia.Extract(package, "image.png", files.Source)), "Source directory accepted as cache.");
            using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
            bool cancellation = false;
            try { WorkshopSceneMedia.Extract(package, "image.png", files.Cache, cancelled.Token); }
            catch (OperationCanceledException) { cancellation = true; }
            Assert(cancellation && !Directory.Exists(files.Cache), "Cancellation created output files.");
        });
        test("Workshop cache publish failure preserves the source and removes its partial file",()=>
        {
            using var files=new Fixture();
            string package=files.Package(("movie.mp4",Movie()));
            byte[] original=File.ReadAllBytes(package);
            string target=WorkshopSceneMedia.Extract(package,"movie.mp4",files.Cache);
            File.Delete(target);
            Directory.CreateDirectory(target);
            bool failed=false;
            try { WorkshopSceneMedia.Extract(package,"movie.mp4",files.Cache); }
            catch(IOException) { failed=true; }
            catch(UnauthorizedAccessException) { failed=true; }
            Assert(failed&&Directory.Exists(target)&&!Directory.EnumerateFiles(files.Cache).Any()&&
                File.ReadAllBytes(package).SequenceEqual(original),"A failed publish left a partial or altered the source.");
            // Cleanup on an inaccessible path must not replace an original error or cancellation.
            WorkshopSceneMedia.DeletePartial(target);
            Assert(Directory.Exists(target),"Partial cleanup modified the blocked cache destination.");
        });
    }

    private static byte[] ImageBytes(bool jpeg)
    {
        using var image = new Bitmap(16, 10);
        using (Graphics paint = Graphics.FromImage(image)) paint.Clear(Color.CornflowerBlue);
        using var output = new MemoryStream(); image.Save(output, jpeg ? ImageFormat.Jpeg : ImageFormat.Png); return output.ToArray();
    }
    private static byte[] Texture(byte[] media, int version, bool compressed = false)
    {
        using var output = new MemoryStream(); using var writer = new BinaryWriter(output, Encoding.UTF8, true);
        void Stamp(string value) { writer.Write(Encoding.ASCII.GetBytes(value)); writer.Write((byte)0); }
        Stamp("TEXV0005"); Stamp("TEXI0001");
        foreach (int field in new[] { 0, 0, 16, 10, 16, 10, 0 }) writer.Write(field);
        Stamp("TEXB000" + version); writer.Write(1); // One independent image.
        if (version >= 3) writer.Write(-1);
        if (version == 4) writer.Write(1); // MP4 marker.
        writer.Write(1); // One mip.
        if (version == 4)
        { writer.Write(1); writer.Write(2); writer.Write((byte)0); writer.Write(1); }
        writer.Write(16); writer.Write(10);
        if (version >= 2) { writer.Write(compressed ? 1 : 0); writer.Write(0); }
        writer.Write(media.Length); writer.Write(media); return output.ToArray();
    }
    private static byte[] Movie(bool video = true)
    {
        // Structural ISO BMFF fixture, intentionally not a playable codec stream.
        // It verifies type/bounds detection without opening a decoder or desktop.
        byte[] handler = new byte[12]; Encoding.ASCII.GetBytes(video ? "vide" : "soun").CopyTo(handler, 8);
        return Box("ftyp", Encoding.ASCII.GetBytes("isom\0\0\0\0isom"))
            .Concat(Box("moov", Box("trak", Box("mdia", Box("hdlr", handler)))))
            .Concat(Box("mdat", new byte[] { 1, 2, 3, 4 })).ToArray();
    }
    private static byte[] Box(string type, byte[] content)
    {
        byte[] result = new byte[8 + content.Length]; BinaryPrimitives.WriteUInt32BigEndian(result, (uint)result.Length);
        Encoding.ASCII.GetBytes(type).CopyTo(result, 4); content.CopyTo(result, 8); return result;
    }
    private sealed class Fixture : IDisposable
    {
        private static readonly string Parent = Path.TrimEndingDirectorySeparator(Path.GetTempPath());
        private readonly string root = Path.Combine(Parent, "scene-media-tests-" + Guid.NewGuid().ToString("N"));
        internal string Source => Path.Combine(root, "source");
        internal string Cache => Path.Combine(root, "cache");
        internal Fixture() => Directory.CreateDirectory(Source);
        internal string Package(params (string Name, byte[] Bytes)[] entries)
        {
            string path = Path.Combine(Source, "fixture-" + Guid.NewGuid().ToString("N") + ".pkg");
            using var output = File.Create(path); using var writer = new BinaryWriter(output, Encoding.UTF8, true);
            byte[] magic = Encoding.ASCII.GetBytes("PKGV0023"); writer.Write(magic.Length); writer.Write(magic); writer.Write(entries.Length);
            uint offset = 0;
            foreach (var entry in entries)
            {
                byte[] name = Encoding.UTF8.GetBytes(entry.Name); writer.Write(name.Length); writer.Write(name);
                writer.Write(offset); writer.Write((uint)entry.Bytes.Length); offset += (uint)entry.Bytes.Length;
            }
            foreach (var entry in entries) writer.Write(entry.Bytes);
            return path;
        }
        public void Dispose()
        {
            string resolved = Path.GetFullPath(root), allowed = Path.GetFullPath(Parent) + Path.DirectorySeparatorChar + "scene-media-tests-";
            if (!resolved.StartsWith(allowed, StringComparison.OrdinalIgnoreCase) || Path.GetDirectoryName(resolved) != Path.GetFullPath(Parent))
                throw new InvalidOperationException("Unexpected test fixture directory.");
            Directory.Delete(resolved, recursive: true);
        }
    }
}
