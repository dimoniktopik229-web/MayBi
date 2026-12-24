using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

// Created only by the Receive button. No discovery, firewall changes, shell execution or overwrite.
internal sealed class PhoneUploadSession : IDisposable
{
    internal const long MaximumFileBytes = 64 * 1024 * 1024;
    private const long MaximumSessionBytes = 256 * 1024 * 1024;
    private const int MaximumSessionFiles = 20;
    private readonly HomeNetworkListener listener;
    private readonly CancellationTokenSource stop = new();
    private readonly string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
    private readonly string folder;
    private readonly Task worker;
    private long acceptedBytes;
    internal int ReceivedCount { get; private set; }
    internal string LastName { get; private set; } = "";
    // Files saved since the page last looked.
    internal System.Collections.Concurrent.ConcurrentQueue<string> Arrivals { get; } = new();
    internal DateTimeOffset Expires { get; }
    private int ended;
    internal bool IsActive => Volatile.Read(ref disposed) == 0 && Volatile.Read(ref ended) == 0 && !stop.IsCancellationRequested && DateTimeOffset.UtcNow < Expires;
    internal int Port { get; }
    internal string LoopbackUrl => $"http://127.0.0.1:{Port}/{token}";
    internal string[] Urls => listener.Addresses.Where(ip => !IPAddress.IsLoopback(IPAddress.Parse(ip))).Select(ip => $"http://{ip}:{Port}/{token}").ToArray();
    internal event Action? Changed;
    internal static string CreateLandingPage(DateTimeOffset expires) => PhoneTransferPages.Upload(expires, MaximumFileBytes, MaximumSessionBytes, MaximumSessionFiles);
    internal PhoneUploadSession(string folder, TimeSpan duration, bool loopbackOnly = false)
    {
        if (duration <= TimeSpan.Zero || duration > TimeSpan.FromMinutes(60)) throw new ArgumentOutOfRangeException(nameof(duration));
        this.folder = Path.GetFullPath(folder); Directory.CreateDirectory(this.folder);
        Expires = DateTimeOffset.UtcNow + duration;
        listener = HomeNetworkListener.Open(loopbackOnly); Port = listener.Port;
        stop.CancelAfter(duration); worker = Run();
    }
    internal static bool IsPrivateAddress(string ip) => IPAddress.TryParse(ip, out var address) && IsPrivate(address);
    private static bool IsPrivate(IPAddress address)
    {
        var b = address.GetAddressBytes();
        return IPAddress.IsLoopback(address) || b.Length == 4 && (b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] <= 31);
    }
    internal static string SafeName(string supplied)
    {
        string leaf = supplied.Replace('\\', '/').Split('/').LastOrDefault() ?? "";
        string name = new(leaf.Normalize().Select(c => char.IsControl(c) || Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
        name = name.Trim().TrimEnd('.', ' ');
        if (name.Length > 160) name = name[..160].TrimEnd('.', ' ');
        string stem = name.Split('.')[0].ToUpperInvariant();
        if (name.Length == 0 || stem is "CON" or "PRN" or "AUX" or "NUL" || Enumerable.Range(1, 9).Any(i => stem == "COM" + i || stem == "LPT" + i)) name = "received-" + name;
        return name;
    }
    private async Task Run()
    {
        try
        {
            // Sequential processing bounds file handles, disk use and request concurrency.
            while (!stop.IsCancellationRequested)
            {
                using var client = await listener.Accept(stop.Token);
                if (client.Client.RemoteEndPoint is not IPEndPoint peer || !IsPrivate(peer.Address)) continue;
                try { await Handle(client); }
                catch (Exception ex) when (ex is not OperationCanceledException) { /* One failed request must not end the receive session. */ }
            }
        }
        catch (OperationCanceledException) { }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
        finally { listener.Stop(); Volatile.Write(ref ended, 1); Changed?.Invoke(); }
    }
    private async Task Handle(TcpClient client)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        // Browsers open spare connections and send nothing on them; such a one must not hold up the next request.
        timeout.CancelAfter(TimeSpan.FromSeconds(3)); var ct = timeout.Token;
        string? staging = null;
        try
        {
            using var stream = client.GetStream(); var bytes = new List<byte>(); var one = new byte[1]; bool ended = false;
            while (bytes.Count < 8192)
            {
                if (await stream.ReadAsync(one, ct) == 0) return;
                bytes.Add(one[0]); int n = bytes.Count;
                if (n >= 4 && bytes[n - 4] == 13 && bytes[n - 3] == 10 && bytes[n - 2] == 13 && bytes[n - 1] == 10) { ended = true; break; }
            }
            if (!ended) { await Reply(stream, "431 Request Header Fields Too Large", "Header too large.", ct); return; }
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            string[] lines = Encoding.ASCII.GetString(bytes.ToArray()).Split("\r\n"); string[] first = lines[0].Split(' ');
            if (first.Length != 3 || first[1].Length != token.Length + 1 || first[1][0] != '/' || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(first[1][1..]), Encoding.ASCII.GetBytes(token)))
            { await Reply(stream, "404 Not Found", "Link unavailable.", ct); return; }
            if (DateTimeOffset.UtcNow >= Expires) { await Reply(stream, "410 Gone", "Expired.", ct); return; }
            if (first[0] == "GET")
            {
                string html = CreateLandingPage(Expires);
                await Reply(stream, "200 OK", html, ct, "text/html; charset=utf-8"); return;
            }
            if (first[0] != "POST") { await Reply(stream, "405 Method Not Allowed", "GET or POST required.", ct); return; }
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in lines.Skip(1).Where(l => l.Length > 0))
            { int colon = line.IndexOf(':'); if (colon <= 0 || !headers.TryAdd(line[..colon].Trim(), line[(colon + 1)..].Trim())) { await Reply(stream, "400 Bad Request", "Invalid header.", ct); return; } }
            if (headers.ContainsKey("Transfer-Encoding") || !headers.TryGetValue("Content-Length", out var lengthText) || !long.TryParse(lengthText, out long length) || length < 0 || length > MaximumFileBytes || ReceivedCount >= MaximumSessionFiles || length > MaximumSessionBytes - acceptedBytes)
            { await Reply(stream, "413 Content Too Large", "Session or file limit reached.", ct); return; }
            if (!headers.TryGetValue("X-File-Name", out string? encoded)) { await Reply(stream, "400 Bad Request", "File name required.", ct); return; }
            string name;
            try { name = SafeName(Uri.UnescapeDataString(encoded)); }
            catch (Exception ex) when (ex is ArgumentException or UriFormatException or InvalidOperationException) { await Reply(stream, "400 Bad Request", "Invalid file name.", ct); return; }
            staging = Path.Combine(folder, ".maybi-" + Guid.NewGuid().ToString("N") + ".partial");
            await using (var output = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, FileOptions.Asynchronous))
            {
                var buffer = new byte[65536]; long remaining = length;
                while (remaining > 0)
                {
                    int read = await stream.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, remaining)), ct);
                    if (read == 0) throw new IOException("Incomplete upload.");
                    await output.WriteAsync(buffer.AsMemory(0, read), ct); remaining -= read; timeout.CancelAfter(TimeSpan.FromSeconds(30));
                }
                await output.FlushAsync(ct);
            }
            // Create-only publication; collisions receive a new name rather than replacing a user's file.
            string destination = Path.Combine(folder, name);
            for (int suffix = 1; ; suffix++)
            {
                ct.ThrowIfCancellationRequested();
                try { File.Move(staging, destination, false); break; }
                catch (IOException) when (File.Exists(destination) && suffix <= 1000)
                { destination = Path.Combine(folder, Path.GetFileNameWithoutExtension(name) + " (" + suffix + ")" + Path.GetExtension(name)); }
            }
            staging = null; acceptedBytes += length; ReceivedCount++; LastName = Path.GetFileName(destination); Arrivals.Enqueue(destination); Changed?.Invoke();
            await Reply(stream, "201 Created", "Файл принят / File received: " + LastName, ct);
        }
        catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException or ObjectDisposedException or ArgumentException) { }
        finally { if (staging != null) try { File.Delete(staging); } catch { } }
    }
    private static async Task Reply(NetworkStream stream, string status, string body, CancellationToken ct, string contentType = "text/plain; charset=utf-8")
    {
        byte[] data = Encoding.UTF8.GetBytes(body);
        string header = $"HTTP/1.1 {status}\r\nContent-Type: {contentType}\r\nContent-Length: {data.Length}\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\nContent-Security-Policy: default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; connect-src 'self'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(header), ct); await stream.WriteAsync(data, ct);
    }
    private int disposed;
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        stop.Cancel(); listener.Stop(); _ = worker.ContinueWith(_ => stop.Dispose(), TaskScheduler.Default);
    }
}
