using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal static class SteamWorkshopPublicCatalogTests
{
    internal static void Run(Action<string, Action> test)
    {
        test("Workshop response rejects partial, truncated and empty HTTP bodies",()=>
        {
            foreach(var (status,bytes,declared) in new[]
            {
                (HttpStatusCode.PartialContent,new byte[]{1,2},2),
                (HttpStatusCode.OK,new byte[]{1,2},3),
                (HttpStatusCode.OK,Array.Empty<byte>(),0)
            })
            {
                using var response=new HttpResponseMessage(status){Content=new ByteArrayContent(bytes)};
                response.Content.Headers.ContentLength=declared;
                try{SteamWorkshopPublicCatalog.ReadBoundedAsync(response,16,default).GetAwaiter().GetResult();}
                catch(InvalidDataException){continue;}
                throw new InvalidOperationException("An incomplete Workshop response was accepted.");
            }
            using var complete=new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent([1,2,3])};
            if(SteamWorkshopPublicCatalog.ReadBoundedAsync(complete,16,default).GetAwaiter().GetResult().Length!=3)
                throw new InvalidOperationException("A complete response was rejected.");
        });
        test("Workshop preview cache retries corrupt artwork and never publishes canceled bytes",()=>
        {
            var cache=new WorkshopArtworkCache();
            var uri=new Uri("https://images.steamusercontent.com/fixture.png");
            int fetches=0;
            Task<byte[]> Fetch(Uri _,CancellationToken __)=>Task.FromResult(new byte[]{(byte)++fetches});
            Task Decode(byte[] bytes)=>bytes[0]==1?Task.FromException(new InvalidDataException("Corrupt artwork")):Task.CompletedTask;
            bool rejected=false;
            try{cache.Load(uri,Fetch,Decode,default).GetAwaiter().GetResult();}
            catch(InvalidDataException){rejected=true;}
            if(!rejected||cache.TryGet(uri,out _))throw new InvalidOperationException("Corrupt artwork reached the cache.");
            using var stopped=new CancellationTokenSource();
            rejected=false;
            try{cache.Load(uri,Fetch,_=>{stopped.Cancel();return Task.CompletedTask;},stopped.Token).GetAwaiter().GetResult();}
            catch(OperationCanceledException){rejected=true;}
            if(!rejected||cache.TryGet(uri,out _))throw new InvalidOperationException("Canceled artwork reached the cache.");
            cache.Load(uri,Fetch,Decode,default).GetAwaiter().GetResult();
            cache.Load(uri,Fetch,Decode,default).GetAwaiter().GetResult();
            if(fetches!=3||!cache.TryGet(uri,out var saved)||saved?[0]!=3)
                throw new InvalidOperationException("Successful retry was not cached.");
        });
        test("Several Workshop choices in one group exclude the rest of that group", () =>
        {
            var one = SteamWorkshopPublicCatalog.AnyOf(SteamWorkshopPublicCatalog.Types, new[] { "Video" });
            var two = SteamWorkshopPublicCatalog.AnyOf(SteamWorkshopPublicCatalog.Types, new[] { "Scene", "Video" });
            string single = SteamWorkshopPublicCatalog.BrowseRequestUri(new("") { Required = one.Required, Excluded = one.Excluded }).AbsoluteUri;
            string several = SteamWorkshopPublicCatalog.BrowseRequestUri(new("") { Required = two.Required, Excluded = two.Excluded }).AbsoluteUri;
            if (!single.Contains("&requiredtags%5B%5D=Video", StringComparison.Ordinal) || single.Contains("excludedtags", StringComparison.Ordinal) ||
                several.Contains("requiredtags", StringComparison.Ordinal) ||
                !several.EndsWith("&excludedtags%5B%5D=Web&excludedtags%5B%5D=Application", StringComparison.Ordinal))
                throw new InvalidOperationException("Workshop choices were not turned into tags: " + several);
            bool refused = false;
            try { SteamWorkshopPublicCatalog.BrowseRequestUri(new("") { Excluded = new[] { "Anything" } }); }
            catch (ArgumentException) { refused = true; }
            if (!refused) throw new InvalidOperationException("An unknown Workshop tag was sent.");
        });
        test("Workshop browsing uses the search, page and wallpaper type chosen by the user", () =>
        {
            var method = typeof(SteamWorkshopPublicCatalog).GetMethod("BrowseUri", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            if (method == null) throw new InvalidOperationException("Workshop browsing is not implemented.");
            var uri = (Uri)method.Invoke(null, new object[] { "blue sky", "Scene", 2 })!;
            string url = uri.AbsoluteUri;
            if (!url.Contains("appid=431960") || !url.Contains("searchtext=blue%20sky") || !url.Contains("p=2") || !url.Contains("requiredtags%5B%5D=Scene"))
                throw new InvalidOperationException("Workshop request does not include the selected search, page, and type.");
        });
        test("Workshop request uses canonical Steam filters and subscriber sorting", () =>
        {
            var options = new SteamWorkshopBrowseOptions("blue sky", "Scene", 2, SteamWorkshopSort.MostSubscribed,
                "Nature", "3840 x 2160", "Audio responsive");
            var url = SteamWorkshopPublicCatalog.BrowseRequestUri(options).AbsoluteUri;
            foreach (var expected in new[] { "browsesort=totaluniquesubscribers", "searchtext=blue%20sky", "p=2",
                "requiredtags%5B%5D=Scene", "requiredtags%5B%5D=Nature", "requiredtags%5B%5D=3840%20x%202160",
                "requiredtags%5B%5D=Audio%20responsive" })
            {
                if (!url.Contains(expected, StringComparison.Ordinal))
                    throw new InvalidOperationException("Missing Steam filter: " + expected);
            }
        });
        test("Workshop descriptions remain plain text and omitted counters stay unknown", () =>
        {
            byte[] json = Encoding.UTF8.GetBytes("""
                {"response":{"publishedfiledetails":[{"publishedfileid":"10","result":1,"title":"Title",
                "consumer_app_id":431960,"visibility":0,"banned":0,"creator":"76561197960287930",
                "description":"[b]Landscape[/b]\r\n<a href='https://invalid.test'>Details</a>\u202e\u0000",
                "subscriptions":1024,"favorited":-10,"time_updated":1796247275}]}}
                """);
            var item = SteamWorkshopPublicCatalog.ParseDetails(json, new[] { "10" }).Single();
            if (item.Description != "Landscape\nDetails" || item.CreatorId != "76561197960287930" ||
                item.Subscriptions != 1024 || item.Favorites != null ||
                item.UpdatedAt != DateTimeOffset.FromUnixTimeSeconds(1796247275))
                throw new InvalidOperationException("Unexpected public metadata.");
        });
        test("Workshop totals and screen sizes are read without guessing", () =>
        {
            if (SteamWorkshopPublicCatalog.ParseTotal("{\\\"total_count\\\":6111,") != 6111 ||
                SteamWorkshopPublicCatalog.ParseTotal("nothing here") != null)
                throw new InvalidOperationException("Unexpected Workshop total.");
            if (!SteamWorkshopPublicCatalog.ForScreen(1920, 1080).Contains("1920 x 1080") ||
                SteamWorkshopPublicCatalog.ForScreen(1080, 1900).Any(size => !size.StartsWith("Portrait", StringComparison.Ordinal)) ||
                SteamWorkshopPublicCatalog.ForScreen(5000, 1400).Any(size => !size.StartsWith("Ultrawide", StringComparison.Ordinal)))
                throw new InvalidOperationException("Unexpected Workshop screen size.");
        });
        test("Public Workshop catalog accepts only bounded official result links", () =>
        {
            string html = "href=\"https://evil.test/sharedfiles/filedetails/?id=1\" href=\"http://steamcommunity.com/sharedfiles/filedetails/?id=2\" " +
                "href=\"https://steamcommunity.com/sharedfiles/filedetails/?id=0\" href=\"https://steamcommunity.com/sharedfiles/filedetails/?id=18446744073709551616\" " +
                "href=\"https://steamcommunity.com/sharedfiles/filedetails/?id=10\" href=\"https://steamcommunity.com/sharedfiles/filedetails/?id=10\" " +
                string.Join(" ", Enumerable.Range(10, 30).Select(id => "href=\"https://steamcommunity.com/sharedfiles/filedetails/?id=" + id + "\""));
            var ids = SteamWorkshopPublicCatalog.ParseBrowseIds(html);
            if (ids.Count != 12 || ids[0] != "10" || ids[^1] != "21") throw new InvalidOperationException("Unexpected Workshop result link accepted.");
        });
        test("Public Workshop metadata filters app visibility bans unsolicited IDs and preview origins", () =>
        {
            string Item(int id, int app = 431960, int visibility = 0, int banned = 0, string preview = "https://images.steamusercontent.com/ugc/test/") =>
                "{\"publishedfileid\":\"" + id + "\",\"result\":1,\"title\":\"Title\",\"consumer_app_id\":" + app + ",\"visibility\":" + visibility + ",\"banned\":" + banned + ",\"preview_url\":\"" + preview + "\",\"tags\":[{\"tag\":\"Scene\"}]}";
            byte[] json = Encoding.UTF8.GetBytes("{\"response\":{\"publishedfiledetails\":[" + string.Join(",",new[] {
                Item(10), Item(11,app:570), Item(12,visibility:2), Item(13,banned:1), Item(14), Item(15,preview:"https://evil.test/image.png") }) + "]}}");
            var items = SteamWorkshopPublicCatalog.ParseDetails(json, new[] { "15", "10", "11", "12", "13" });
            if (items.Count != 2 || items[0].Id != "15" || items[0].Preview != null || items[1].Id != "10" || items[1].Type != "Scene")
                throw new InvalidOperationException("Untrusted Workshop metadata was accepted or result ordering changed.");
            foreach (string url in new[] { "http://images.steamusercontent.com/x", "https://images.steamusercontent.com.evil.test/x", "https://user@images.steamusercontent.com/x", "https://images.steamusercontent.com:444/x" })
                if (SteamWorkshopPublicCatalog.IsPreviewUri(new Uri(url))) throw new InvalidOperationException("Unsafe preview URL accepted.");
        });
    }
}
