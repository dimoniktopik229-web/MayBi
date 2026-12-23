using System;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace MayBi;
internal sealed record MayBiInstaller(Uri Url,long Size,string Hash);
internal sealed record MayBiRelease(Version Version, Uri Page)
{
    internal MayBiInstaller? Installer {get;init;}
    internal string Notes {get;init;}="";
}
internal sealed record MayBiReleaseNotes(Version Version,Uri Page,string Notes,DateTimeOffset? Published);
internal sealed record MayBiReleaseIdentity(string Repository)
{
    internal const string DefaultRepository="dimoniktopik229-web/MayBi-Releases";
    // Installed copies enforce this with their own code: raise it a release before it is needed.
    internal const long MaximumInstallerSize=1024L*1024*1024;
    internal Uri Endpoint=>new("https://api.github.com/repos/"+Repository+"/releases/latest");
    internal Uri HistoryEndpoint=>new("https://api.github.com/repos/"+Repository+"/releases?per_page=20");
    internal Uri LatestPage=>new("https://github.com/"+Repository+"/releases/latest");
    internal static MayBiReleaseIdentity? TryCreate(string? repository)
    {
        if(repository==null || !Regex.IsMatch(repository,@"^[A-Za-z0-9](?:[A-Za-z0-9-]{0,38})/[A-Za-z0-9][A-Za-z0-9._-]{0,99}$") || repository.Equals("BillyNabil/nabyscape",StringComparison.OrdinalIgnoreCase))return null;
        return new(repository);
    }
    internal MayBiRelease? Parse(string json,Version installed,bool trial=false)
    {
        using var document=JsonDocument.Parse(json);return Parse(document.RootElement,installed,trial);
    }
    // The newest release of the list, trial ones included.
    internal MayBiRelease? ParseNewest(string json,Version installed)
    {
        using var document=JsonDocument.Parse(json);
        if(document.RootElement.ValueKind!=JsonValueKind.Array)return null;
        JsonElement? newest=null;Version? best=null;
        foreach(var item in document.RootElement.EnumerateArray())
        {
            string tagName=item.TryGetProperty("tag_name",out var t)?t.GetString()??"":"";
            if(!Regex.IsMatch(tagName,@"^v\d+\.\d+\.\d+$") || !Version.TryParse(tagName[1..],out var found) || !item.TryGetProperty("draft",out var draft) || draft.GetBoolean())continue;
            if(best==null || found>best){best=found;newest=item;}
        }
        return newest is {} release?Parse(release,installed,true):null;
    }
    private MayBiRelease? Parse(JsonElement root,Version installed,bool trial)
    {
        string tag=root.GetProperty("tag_name").GetString()??"";
        if(!Regex.IsMatch(tag,@"^v\d+\.\d+\.\d+$") || !Version.TryParse(tag[1..],out var version) || root.GetProperty("draft").GetBoolean() || !trial && root.GetProperty("prerelease").GetBoolean())throw new InvalidDataException("Expected a stable MayBi release.");
        if(root.GetProperty("html_url").GetString()!=LatestPage.GetLeftPart(UriPartial.Authority)+"/"+Repository+"/releases/tag/"+tag)throw new InvalidDataException("Release does not belong to the configured MayBi repository.");
        MayBiInstaller? installer=null;
        if(root.TryGetProperty("assets",out var assets) && assets.ValueKind==JsonValueKind.Array)
        {
            int matches=0;
            foreach(var asset in assets.EnumerateArray())
            {
                if(!asset.TryGetProperty("name",out var name) || name.GetString()!=RuntimePlatform.SetupAsset)continue;
                matches++;
                string expected="https://github.com/"+Repository+"/releases/download/"+tag+"/"+RuntimePlatform.SetupAsset;
                if(asset.TryGetProperty("browser_download_url",out var url) && url.GetString()==expected && asset.TryGetProperty("size",out var size) && size.TryGetInt64(out long length) && length>0 && length<=MaximumInstallerSize && asset.TryGetProperty("digest",out var digest) && digest.ValueKind==JsonValueKind.String && Regex.IsMatch(digest.GetString()??"",@"^sha256:[a-fA-F0-9]{64}$"))
                    installer=new(new Uri(expected),length,digest.GetString()![7..].ToUpperInvariant());
            }
            if(matches!=1)installer=null;
        }
        string notes=root.TryGetProperty("body",out var body) && body.ValueKind==JsonValueKind.String
            ? body.GetString()?.Trim()??"" : "";
        return version>installed?new(version,new Uri("https://github.com/"+Repository+"/releases/tag/"+tag))
        {Installer=installer,Notes=notes.Length>24000?notes[..24000]:notes}:null;
    }
    // Published stable releases, newest first. Anything that does not belong to this repository is skipped.
    internal System.Collections.Generic.List<MayBiReleaseNotes> ParseHistory(string json,bool trial=false)
    {
        var result=new System.Collections.Generic.List<MayBiReleaseNotes>();
        using var document=JsonDocument.Parse(json);
        if(document.RootElement.ValueKind!=JsonValueKind.Array)return result;
        foreach(var root in document.RootElement.EnumerateArray())
        {
            try
            {
                string tag=root.GetProperty("tag_name").GetString()??"";
                if(!Regex.IsMatch(tag,@"^v\d+\.\d+\.\d+$") || !Version.TryParse(tag[1..],out var version) || root.GetProperty("draft").GetBoolean() || !trial && root.GetProperty("prerelease").GetBoolean())continue;
                if(root.GetProperty("html_url").GetString()!=LatestPage.GetLeftPart(UriPartial.Authority)+"/"+Repository+"/releases/tag/"+tag)continue;
                string notes=root.TryGetProperty("body",out var body) && body.ValueKind==JsonValueKind.String?body.GetString()?.Trim()??"":"";
                DateTimeOffset? published=root.TryGetProperty("published_at",out var date) && date.ValueKind==JsonValueKind.String && DateTimeOffset.TryParse(date.GetString(),System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AssumeUniversal,out var parsed)?parsed:null;
                result.Add(new(version,new Uri("https://github.com/"+Repository+"/releases/tag/"+tag),notes.Length>8000?notes[..8000]:notes,published));
            }
            catch(System.Collections.Generic.KeyNotFoundException){}
            catch(InvalidOperationException){}
        }
        result.Sort((a,b)=>b.Version.CompareTo(a.Version));
        return result;
    }
}
