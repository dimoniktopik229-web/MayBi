using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using Windows.Storage;

namespace MayBi;

internal readonly record struct LocalAudioMetadata(string Title, string Artist, string Album, uint Bitrate)
{
    internal static async Task<LocalAudioMetadata> ReadAsync(string path, CancellationToken cancellation)
    {
        LocalAudioMetadata metadata = new("", "", "", 0);
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(path).AsTask(cancellation).ConfigureAwait(false);
            var info = await file.Properties.GetMusicPropertiesAsync().AsTask(cancellation).ConfigureAwait(false);
            metadata = new(info.Title, info.Artist, info.Album, info.Bitrate);
        }
        catch (Exception ex) when (ex is COMException or NotSupportedException) { }

        cancellation.ThrowIfCancellationRequested();
        string extension = Path.GetExtension(path);
        if (metadata.Bitrate == 0 && string.Equals(extension, ".wav", StringComparison.OrdinalIgnoreCase))
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var pcm = new WaveFileReader(stream);
            metadata = metadata with { Bitrate = checked((uint)pcm.WaveFormat.AverageBytesPerSecond * 8) };
        }
        if (string.Equals(extension, ".m4a", StringComparison.OrdinalIgnoreCase) &&
            (string.IsNullOrWhiteSpace(metadata.Title) || string.IsNullOrWhiteSpace(metadata.Artist) || string.IsNullOrWhiteSpace(metadata.Album)))
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var tags = Mpeg4AudioTags.Read(stream);
            metadata = metadata with
            {
                Title = string.IsNullOrWhiteSpace(metadata.Title) ? tags.Title : metadata.Title,
                Artist = string.IsNullOrWhiteSpace(metadata.Artist) ? tags.Artist : metadata.Artist,
                Album = string.IsNullOrWhiteSpace(metadata.Album) ? tags.Album : metadata.Album
            };
        }
        return metadata;
    }
}
