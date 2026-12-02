using System;
using System.Linq;
using System.Text;

namespace MayBi;

internal static class SteamWorkshopPublicCatalogTests
{
    internal static void Run(Action<string, Action> test)
    {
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
