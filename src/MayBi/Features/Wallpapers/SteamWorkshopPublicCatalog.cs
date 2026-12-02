using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal sealed record SteamWorkshopPublicItem(string Id, string Title, string Type, string Tags, Uri? Preview)
{
    public string Display => Title + " · " + Localization.Text(Type) + " · " + Id;
}

// Public read-only catalog. No Steam session, API key, credentials, subscriptions,
// content downloads, HTML rendering or script execution. Browse markup supplies
// candidates only; documented public metadata validates every displayed item.
internal static class SteamWorkshopPublicCatalog
{
    private const int Limit = 12, MaxResponse = 2 * 1024 * 1024;
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        UseCookies = false, AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli
    }) { Timeout = TimeSpan.FromSeconds(20) };

    internal static async Task<IReadOnlyList<SteamWorkshopPublicItem>> SearchAsync(string input, CancellationToken cancellation)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellation, deadline.Token);
        cancellation = linked.Token; // Deadline covers headers AND bounded body reads.
        string query = input.Trim();
        if (query.Length is 0 or > 256) throw new ArgumentException("Enter a Workshop search phrase or item ID.");
        string? exact = WallpaperLibraryService.WorkshopId(query);
        IReadOnlyList<string> ids;
        if (exact != null && IsId(exact)) ids = new[] { exact };
        else
        {
            var uri = SteamWorkshopAcquisition.SearchUri(query);
            using var response = await Client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellation);
            response.EnsureSuccessStatusCode();
            string html = Encoding.UTF8.GetString(await ReadBoundedAsync(response, MaxResponse, cancellation));
            ids = ParseBrowseIds(html);
            if (ids.Count == 0) return Array.Empty<SteamWorkshopPublicItem>();
        }
        using var form = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("itemcount", ids.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)) }
            .Concat(ids.Select((id, index) => new KeyValuePair<string, string>("publishedfileids[" + index + "]", id))));
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/") { Content = form };
        using var metadata = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation);
        metadata.EnsureSuccessStatusCode();
        return ParseDetails(await ReadBoundedAsync(metadata, MaxResponse, cancellation), ids);
    }

    internal static IReadOnlyList<string> ParseBrowseIds(string html)
    {
        if (html.Length > MaxResponse) throw new InvalidDataException("Workshop catalog response exceeded its size limit.");
        // Accept only actual quoted href attributes on the known official origin.
        // IDs embedded in scripts, descriptions or unrelated URLs are not fetched.
        return Regex.Matches(html, "href=\"https://steamcommunity\\.com/sharedfiles/filedetails/\\?id=([1-9][0-9]{0,19})\"",
            RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250))
            .Select(match => match.Groups[1].Value).Where(IsId).Distinct(StringComparer.Ordinal).Take(Limit).ToArray();
    }

    internal static IReadOnlyList<SteamWorkshopPublicItem> ParseDetails(byte[] json, IReadOnlyList<string> requested)
    {
        if (json.Length > MaxResponse || requested.Count > Limit) throw new InvalidDataException("Workshop metadata exceeded its size limit.");
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 });
        if (!document.RootElement.TryGetProperty("response", out var response) ||
            !response.TryGetProperty("publishedfiledetails", out var details) || details.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("The public Workshop metadata response was not recognized.");
        var result = new Dictionary<string, SteamWorkshopPublicItem>(StringComparer.Ordinal);
        foreach (var item in details.EnumerateArray().Take(Limit))
        {
            string id = Text(item, "publishedfileid", 20), title = Text(item, "title", 512);
            if (!requested.Contains(id, StringComparer.Ordinal) || !IsId(id) || title.Length == 0 ||
                !Number(item, "result", 1) || !Number(item, "consumer_app_id", 431960) ||
                !Number(item, "visibility", 0) || !Number(item, "banned", 0)) continue;
            string[] tags = item.TryGetProperty("tags", out var array) && array.ValueKind == JsonValueKind.Array
                ? array.EnumerateArray().Take(32).Select(tag => Text(tag, "tag", 80)).Where(tag => tag.Length > 0).ToArray() : Array.Empty<string>();
            string type = tags.FirstOrDefault(tag => tag is "Scene" or "Video" or "Web" or "Application") ?? "Workshop";
            string preview = Text(item, "preview_url", 2048);
            Uri? image = Uri.TryCreate(preview, UriKind.Absolute, out var candidate) && IsPreviewUri(candidate) ? candidate : null;
            result.TryAdd(id, new(id, title, type, string.Join(" · ", tags.Take(8)), image));
        }
        return requested.Where(result.ContainsKey).Select(id => result[id]).ToArray();
    }

    internal static async Task<byte[]> PreviewAsync(Uri uri, CancellationToken cancellation)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellation, deadline.Token);
        cancellation = linked.Token;
        if (!IsPreviewUri(uri)) throw new InvalidDataException("Unsupported Workshop preview origin.");
        using var response = await Client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellation);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentType?.MediaType is not ("image/jpeg" or "image/png" or "image/gif" or "image/webp"))
            throw new InvalidDataException("The Workshop preview is not a supported image.");
        return await ReadBoundedAsync(response, MaxResponse, cancellation);
    }

    internal static bool IsPreviewUri(Uri uri) => uri.IsAbsoluteUri && uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
        uri.Host is "images.steamusercontent.com" or "steamuserimages-a.akamaihd.net" or "steamcommunity-a.akamaihd.net";
    private static bool IsId(string id) => id.Length is > 0 and <= 20 && id[0] != '0' && id.All(char.IsAsciiDigit) && ulong.TryParse(id, out _);
    private static bool Number(JsonElement item, string key, long expected) => item.ValueKind == JsonValueKind.Object && item.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out long number) && number == expected;
    private static string Text(JsonElement item, string key, int limit) => item.ValueKind == JsonValueKind.Object && item.TryGetProperty(key, out var value) &&
        value.ValueKind == JsonValueKind.String && value.GetString() is string text ? new string(text.Take(limit).Where(c => !char.IsControl(c)).ToArray()) : "";

    private static async Task<byte[]> ReadBoundedAsync(HttpResponseMessage response, int limit, CancellationToken cancellation)
    {
        if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException("Workshop response exceeded its size limit.");
        using var input = await response.Content.ReadAsStreamAsync(cancellation);
        using var output = new MemoryStream(); byte[] buffer = new byte[16384]; int read;
        while ((read = await input.ReadAsync(buffer.AsMemory(), cancellation)) > 0)
        {
            if (output.Length + read > limit) throw new InvalidDataException("Workshop response exceeded its size limit.");
            await output.WriteAsync(buffer.AsMemory(0, read), cancellation);
        }
        return output.ToArray();
    }
}
