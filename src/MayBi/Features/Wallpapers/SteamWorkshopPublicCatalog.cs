using System;
using System.Collections.Generic;
using System.Globalization;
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
    public string Description { get; init; } = "";
    public string CreatorId { get; init; } = "";
    public long? Subscriptions { get; init; }
    public long? Favorites { get; init; }
    public DateTimeOffset? UpdatedAt { get; init; }

    public string Display => Title + " · " + Localization.Text(Type) + " · " + Id;
}

internal enum SteamWorkshopSort { Relevance, Popular, Recent, MostSubscribed }

internal sealed record SteamWorkshopBrowseOptions(string Query, string Type = "", int Page = 1,
    SteamWorkshopSort Sort = SteamWorkshopSort.Relevance, string Genre = "", string Resolution = "", string Feature = "");

// Public read-only catalog. No Steam session, API key, credentials, subscriptions,
// content downloads, HTML rendering or script execution. Browse markup supplies
// candidates only; documented public metadata validates every displayed item.
internal static class SteamWorkshopPublicCatalog
{
    private const int Limit = 12, MaxResponse = 2 * 1024 * 1024;

    // Steam sends these exact names in the public Workshop filter metadata.
    internal static IReadOnlyList<string> Genres { get; } = Array.AsReadOnly(new[]
    {
        "Abstract", "Animal", "Anime", "Cartoon", "CGI", "Cyberpunk", "Fantasy", "Game", "Girls", "Guys",
        "Landscape", "Medieval", "Memes", "MMD", "Music", "Nature", "Pixel art", "Relaxing", "Retro",
        "Sci-Fi", "Sports", "Technology", "Television", "Vehicle", "Unspecified"
    });

    internal static IReadOnlyList<string> Resolutions { get; } = Array.AsReadOnly(new[]
    {
        "Standard Definition", "1280 x 720", "1366 x 768", "1920 x 1080", "2560 x 1440", "3840 x 2160",
        "Ultrawide Standard Definition", "Ultrawide 2560 x 1080", "Ultrawide 3440 x 1440",
        "Dual Standard Definition", "Dual 3840 x 1080", "Dual 5120 x 1440", "Dual 7680 x 2160",
        "Triple Standard Definition", "Triple 4096 x 768", "Triple 5760 x 1080", "Triple 7680 x 1440",
        "Triple 11520 x 2160", "Portrait Standard Definition", "Portrait 720 x 1280", "Portrait 1080 x 1920",
        "Portrait 1440 x 2560", "Portrait 2160 x 3840", "Other resolution", "Dynamic resolution"
    });

    internal static IReadOnlyList<string> Features { get; } = Array.AsReadOnly(new[]
    {
        "Approved", "Audio responsive", "3D", "Customizable", "Puppet Warp", "HDR",
        "Media Integration", "User Shortcut", "Video Texture", "Asset Pack"
    });

    private static readonly Regex DescriptionMarkup = new(
        @"</?[a-z][^<>\n]{0,512}>|\[/?(?:b|i|u|strike|spoiler|noparse|h[1-6]|url|img|code|quote|list|olist|\*|table|tr|th|td|hr|previewyoutube|workshopitem)(?:=[^\]\n]{0,512})?\]",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        UseCookies = false, AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli
    }) { Timeout = TimeSpan.FromSeconds(20) };

    internal static Task<IReadOnlyList<SteamWorkshopPublicItem>> SearchAsync(string input, CancellationToken cancellation) =>
        BrowseAsync(input, "", 1, cancellation);

    internal static Uri BrowseUri(string query, string type, int page) =>
        BrowseRequestUri(new(query, type, page));

    internal static Uri BrowseRequestUri(SteamWorkshopBrowseOptions options)
    {
        if (options.Query.Length > 256 || options.Page is < 1 or > 1000 ||
            options.Type is not ("" or "Scene" or "Video" or "Web" or "Application") ||
            !IsKnownFilter(options.Genre, Genres) || !IsKnownFilter(options.Resolution, Resolutions) ||
            !IsKnownFilter(options.Feature, Features))
            throw new ArgumentException("Invalid Workshop browse options.");

        string query = options.Query.Trim();
        string sort = options.Sort switch
        {
            SteamWorkshopSort.Relevance when query.Length > 0 => "textsearch",
            SteamWorkshopSort.Relevance or SteamWorkshopSort.Popular => "trend",
            SteamWorkshopSort.Recent => "mostrecent",
            SteamWorkshopSort.MostSubscribed => "totaluniquesubscribers",
            _ => throw new ArgumentException("Invalid Workshop sort order.")
        };
        string tags = string.Concat(new[] { options.Type, options.Genre, options.Resolution, options.Feature }
            .Where(tag => tag.Length > 0).Select(tag => "&requiredtags%5B%5D=" + Uri.EscapeDataString(tag)));
        return new Uri("https://steamcommunity.com/workshop/browse/?appid=431960&section=readytouseitems&browsesort=" + sort +
            "&numperpage=12&p=" + options.Page.ToString(CultureInfo.InvariantCulture) +
            "&searchtext=" + Uri.EscapeDataString(query) + tags);
    }

    private static bool IsKnownFilter(string value, IReadOnlyList<string> possibleValues) =>
        value.Length == 0 || possibleValues.Contains(value, StringComparer.Ordinal);

    internal static Task<IReadOnlyList<SteamWorkshopPublicItem>> BrowseAsync(string input, string type, int page, CancellationToken cancellation) =>
        BrowseAsync(new SteamWorkshopBrowseOptions(input, type, page), cancellation);

    internal static async Task<IReadOnlyList<SteamWorkshopPublicItem>> BrowseAsync(SteamWorkshopBrowseOptions options, CancellationToken cancellation)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellation, deadline.Token);
        cancellation = linked.Token; // Deadline covers headers AND bounded body reads.
        string query = options.Query.Trim();
        Uri browse = BrowseRequestUri(options);
        string? exact = WallpaperLibraryService.WorkshopId(query);
        IReadOnlyList<string> ids;
        if (exact != null && IsId(exact)) ids = options.Page == 1 ? new[] { exact } : Array.Empty<string>();
        else
        {
            using var response = await Client.GetAsync(browse, HttpCompletionOption.ResponseHeadersRead, cancellation);
            response.EnsureSuccessStatusCode();
            string html = Encoding.UTF8.GetString(await ReadBoundedAsync(response, MaxResponse, cancellation));
            ids = ParseBrowseIds(html);
            if (ids.Count == 0) return Array.Empty<SteamWorkshopPublicItem>();
        }
        if (ids.Count == 0) return Array.Empty<SteamWorkshopPublicItem>();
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
            string creator = Text(item, "creator", 20);
            long? updated = Count(item, "time_updated");
            result.TryAdd(id, new(id, title, type, string.Join(" · ", tags.Take(8)), image)
            {
                Description = ReadDescription(item),
                CreatorId = IsId(creator) ? creator : "",
                Subscriptions = Count(item, "subscriptions"),
                Favorites = Count(item, "favorited"),
                UpdatedAt = updated is > 0 and <= 253402300799 ? DateTimeOffset.FromUnixTimeSeconds(updated.Value) : null
            });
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

    private static long? Count(JsonElement item, string key) =>
        item.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt64(out long number) && number >= 0 ? number : null;

    private static string ReadDescription(JsonElement item)
    {
        if (!item.TryGetProperty("description", out var value) || value.ValueKind != JsonValueKind.String ||
            value.GetString() is not string text) return "";

        const int inputLimit = 8192;
        if (text.Length > inputLimit) text = text[..inputLimit];
        text = WebUtility.HtmlDecode(text).Replace("\r\n", "\n").Replace('\r', '\n');
        text = DescriptionMarkup.Replace(text, "");
        return new string(text.Where(c => (c == '\n' || !char.IsControl(c)) &&
            c is not (>= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069')).Take(4096).ToArray()).Trim();
    }

    internal static async Task<byte[]> ReadBoundedAsync(HttpResponseMessage response, int limit, CancellationToken cancellation)
    {
        long? expected=response.Content.Headers.ContentLength;
        if (expected > limit) throw new InvalidDataException("Workshop response exceeded its size limit.");
        if(response.StatusCode==HttpStatusCode.PartialContent)throw new InvalidDataException(Localization.Text("Workshop response was incomplete."));
        using var input = await response.Content.ReadAsStreamAsync(cancellation);
        using var output = new MemoryStream(); byte[] buffer = new byte[16384]; int read;
        while ((read = await input.ReadAsync(buffer.AsMemory(), cancellation)) > 0)
        {
            if (output.Length + read > limit) throw new InvalidDataException("Workshop response exceeded its size limit.");
            await output.WriteAsync(buffer.AsMemory(0, read), cancellation);
        }
        cancellation.ThrowIfCancellationRequested();
        if(output.Length==0||(expected.HasValue&&output.Length!=expected.Value))
            throw new InvalidDataException(Localization.Text("Workshop response was incomplete."));
        return output.ToArray();
    }
}

// Only retain artwork after the caller successfully decodes it.
internal sealed class WorkshopArtworkCache
{
    private const int MaxBytes=32*1024*1024;
    private readonly Dictionary<Uri,byte[]> entries=new();
    private int bytesUsed;

    internal bool TryGet(Uri uri,out byte[]? bytes)=>entries.TryGetValue(uri,out bytes);

    internal async Task Load(Uri uri,Func<Uri,CancellationToken,Task<byte[]>> fetch,Func<byte[],Task> decode,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if(!entries.TryGetValue(uri,out var bytes))bytes=await fetch(uri,token);
        token.ThrowIfCancellationRequested();
        await decode(bytes);
        token.ThrowIfCancellationRequested();
        if(bytes.Length>MaxBytes||entries.ContainsKey(uri))return;
        if(bytesUsed+bytes.Length>MaxBytes)Clear();
        entries.Add(uri,bytes);
        bytesUsed+=bytes.Length;
    }

    internal void Clear(){entries.Clear();bytesUsed=0;}
}
