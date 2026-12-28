using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

// Windows owns the lock screen. Remember the exact submitted still, so a
// resume never has to restart a scene renderer or decode the source project.
internal sealed class WallpaperLockFrameRecovery
{
    private const int HashSize = 32;
    private const int MaximumFrame = 64 * 1024 * 1024;
    private static ReadOnlySpan<byte> Signature => "MayBi-Lock-1"u8;
    private readonly string path;
    private readonly Func<byte[], CancellationToken, Task> set;
    private readonly Func<CancellationToken, Task<byte[]>> read;
    private readonly SemaphoreSlim gate = new(1, 1);

    internal WallpaperLockFrameRecovery(string directory, Func<byte[], CancellationToken, Task>? writeFrame = null,
        Func<CancellationToken, Task<byte[]>>? readFrame = null)
    {
        path = Path.Combine(directory, "lock-screen-frame.dat");
        set = writeFrame ?? WallpaperLockScreen.ApplyAsync;
        read = readFrame ?? WallpaperLockScreen.ReadCurrentAsync;
    }

    internal async Task ApplyAsync(byte[] png, CancellationToken token)
    {
        if (png.Length is < 16 or > MaximumFrame) throw new InvalidDataException();
        await gate.WaitAsync(token);
        try
        {
            // The old frame is kept only when Windows rejects the new selection.
            await set(png, token);
            File.Delete(path);
            // The Windows setting has already changed, even if its page closed.
            await RememberAsync(png, CancellationToken.None);
        }
        finally { gate.Release(); }
    }

    internal bool HasSelection => File.Exists(path);

    internal async Task InitializeSelectionAsync(byte[] png, CancellationToken token)
    {
        if (png.Length is < 16 or > MaximumFrame) return;
        await gate.WaitAsync(token);
        try
        {
            if (HasSelection) return;
            // An explicit Apply while the old project was rendering wins.
            await set(png, token);
            await RememberAsync(png, CancellationToken.None);
        }
        finally { gate.Release(); }
    }

    internal async Task<bool> RestoreAsync(CancellationToken token)
    {
        await gate.WaitAsync(token);
        try
        {
            if (!File.Exists(path)) return false;
            byte[] saved;
            await using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous))
            {
                int headerSize = Signature.Length + HashSize * 2;
                if (file.Length <= headerSize || file.Length > MaximumFrame + headerSize) return false;
                saved = new byte[(int)file.Length];
                await file.ReadExactlyAsync(saved, token);
            }
            if (!saved.AsSpan(0, Signature.Length).SequenceEqual(Signature)) return false;
            int imageStart = Signature.Length + HashSize * 2;
            var frame = saved[imageStart..];
            if (!SHA256.HashData(frame).AsSpan().SequenceEqual(saved.AsSpan(Signature.Length + HashSize, HashSize))) return false;
            var current = await read(token);
            var hash = SHA256.HashData(current);
            if (hash.AsSpan().SequenceEqual(saved.AsSpan(Signature.Length, HashSize)) ||
                hash.AsSpan().SequenceEqual(saved.AsSpan(Signature.Length + HashSize, HashSize))) return false;
            await set(frame, token);
            await RememberAsync(frame, token);
            return true;
        }
        finally { gate.Release(); }
    }

    private async Task RememberAsync(byte[] frame, CancellationToken token)
    {
        // Windows can re-encode the installed image. Use its observed bytes to
        // recognize an already applied background without writing again.
        byte[] fingerprint;
        try { fingerprint = SHA256.HashData(await read(token)); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or System.Runtime.InteropServices.COMException)
        { fingerprint = SHA256.HashData(frame); }
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.Asynchronous))
            {
                await file.WriteAsync(Signature.ToArray(), token);
                await file.WriteAsync(fingerprint, token);
                await file.WriteAsync(SHA256.HashData(frame), token);
                await file.WriteAsync(frame, token);
            }
            File.Move(temporary, path, true);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }
}
