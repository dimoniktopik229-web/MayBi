using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal static class PhonePackageTests
{
    internal static async Task RoundTrip()
    {
        string folder = Path.Combine(Path.GetTempPath(), "MayBi-package-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "nested"));
            string first = Path.Combine(folder, "пример.txt"), second = Path.Combine(folder, "nested", "пример.txt");
            await File.WriteAllTextAsync(first, "First fixture");
            await File.WriteAllTextAsync(second, "Second fixture");
            var draft = PhoneFilePackage.Inspect([first, second, first]);
            if (draft.TotalBytes != 27 || !draft.Items.Select(item => item.EntryName).SequenceEqual(new[] { "пример.txt", "пример (2).txt" }))
                throw new Exception("The preview does not match the expected unique ZIP entries and total bytes.");
            if (PhoneFilePackage.TryName("../escape", out _) || !PhoneFilePackage.TryName("My package.zip", out var name) || name != "My package.zip")
                throw new Exception("The package filename can escape or acquired a duplicate extension.");
            using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try
            {
                await using var rejected = await PhoneFilePackage.Create(draft, 20, cancellation.Token);
                throw new Exception("An oversized package was created.");
            }
            catch (InvalidOperationException ex) when (ex.Message == "The selected files exceed the package limit.") { }

            var package = await PhoneFilePackage.Create(draft, 1024, cancellation.Token);
            string temporary = package.Name;
            using (var transfer = new PhoneFileTransfer(package, name!, TimeSpan.FromSeconds(30), loopbackOnly: true))
            using (var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) })
            {
                using var response = await client.GetAsync(transfer.LoopbackUrl + "/download", cancellation.Token);
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentDisposition?.FileNameStar != "My package.zip") throw new Exception("The receiver lost the chosen ZIP name.");
                using var received = new MemoryStream(await response.Content.ReadAsByteArrayAsync(cancellation.Token));
                using var zip = new ZipArchive(received, ZipArchiveMode.Read);
                foreach (var expected in new[] { ("пример.txt", "First fixture"), ("пример (2).txt", "Second fixture") })
                {
                    using var reader = new StreamReader(zip.GetEntry(expected.Item1)?.Open() ?? throw new Exception("A reviewed ZIP entry is missing."));
                    if (await reader.ReadToEndAsync(cancellation.Token) != expected.Item2) throw new Exception("A reviewed ZIP entry changed content.");
                }
                if (zip.Entries.Count != 2) throw new Exception("The transfer exposed an unselected file.");
            }
            for (int i = 0; i < 30 && File.Exists(temporary); i++) await Task.Delay(100, cancellation.Token);
            if (File.Exists(temporary)) throw new Exception("The canceled package's temporary ZIP remained on disk.");
            if (await File.ReadAllTextAsync(first, cancellation.Token) != "First fixture" || await File.ReadAllTextAsync(second, cancellation.Token) != "Second fixture")
                throw new Exception("Packaging changed the original files.");
            await File.WriteAllTextAsync(first, "A larger fixture after review", cancellation.Token);
            try
            {
                await using var changed = await PhoneFilePackage.Create(draft, 1024, cancellation.Token);
                throw new Exception("A file changed after review was silently packaged.");
            }
            catch (InvalidOperationException ex) when (ex.Message == "A selected file changed. Review the selection again.") { }
        }
        finally { Directory.Delete(folder, recursive: true); }
    }
}
