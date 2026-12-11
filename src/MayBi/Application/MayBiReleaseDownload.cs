using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
namespace MayBi;
internal static class MayBiReleaseDownload
{
    internal static async Task<string> Download(MayBiReleaseIdentity identity,MayBiRelease release,string folder,Action<string,string> verify,Action<string,Version> inspect,HttpMessageHandler? transport=null,CancellationToken token=default,IProgress<int>? progress=null)
    {
        var asset=release.Installer??throw new InvalidDataException("This release has no verified installer for this architecture.");
        string tag="v"+release.Version.ToString(3),root="https://github.com/"+identity.Repository;
        if(MayBiReleaseIdentity.TryCreate(identity.Repository)==null || release.Page.AbsoluteUri!=root+"/releases/tag/"+tag || asset.Url.AbsoluteUri!=root+"/releases/download/"+tag+"/"+RuntimePlatform.SetupAsset || asset.Size<=0 || asset.Size>MayBiReleaseIdentity.MaximumInstallerSize || !System.Text.RegularExpressions.Regex.IsMatch(asset.Hash,"^[A-F0-9]{64}$"))throw new InvalidDataException("Invalid MayBi installer identity.");
        Directory.CreateDirectory(folder);
        string target=Path.Combine(folder,tag+"-"+RuntimePlatform.SetupAsset),partial=Path.Combine(folder,Guid.NewGuid().ToString("N")+".partial");
        using var lifetime=CancellationTokenSource.CreateLinkedTokenSource(token);lifetime.CancelAfter(TimeSpan.FromMinutes(10));
        using var http=new HttpClient(transport??new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromMinutes(10)};
        http.DefaultRequestHeaders.UserAgent.ParseAdd("MayBi/"+release.Version);
        try
        {
            using var first=await http.GetAsync(asset.Url,HttpCompletionOption.ResponseHeadersRead,lifetime.Token);
            HttpResponseMessage response=first;
            if(first.StatusCode is HttpStatusCode.Found or HttpStatusCode.TemporaryRedirect)
            {
                var next=first.Headers.Location;
                if(next==null || !next.IsAbsoluteUri || next.Scheme!="https" || next.Host!="release-assets.githubusercontent.com" || !next.IsDefaultPort || next.UserInfo!="")throw new InvalidDataException("Untrusted installer redirect.");
                response=await http.GetAsync(next,HttpCompletionOption.ResponseHeadersRead,lifetime.Token);
            }
            using(response)
            {
                response.EnsureSuccessStatusCode();
                if(response.Content.Headers.ContentLength is long length && length!=asset.Size)throw new InvalidDataException("Installer size differs from release metadata.");
                using var input=await response.Content.ReadAsStreamAsync(lifetime.Token);
                using(var output=new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true))
                {
                    byte[] bytes=new byte[81920];long total=0;int count,previousPercent=-1;
                    while((count=await input.ReadAsync(bytes,lifetime.Token))>0)
                    {
                        total+=count;if(total>asset.Size)throw new InvalidDataException("Installer exceeds release size.");
                        await output.WriteAsync(bytes.AsMemory(0,count),lifetime.Token);
                        int percent=(int)(total*100/asset.Size);
                        if(percent!=previousPercent){progress?.Report(percent);previousPercent=percent;}
                    }
                    if(total!=asset.Size)throw new InvalidDataException("Installer download is incomplete.");
                }
            }
            await Task.Run(()=>{verify(partial,asset.Hash);inspect(partial,release.Version);},lifetime.Token);
            lifetime.Token.ThrowIfCancellationRequested();
            if(OperatingSystem.IsWindows())File.WriteAllText(partial+":Zone.Identifier","[ZoneTransfer]\r\nZoneId=3\r\nHostUrl="+asset.Url.AbsoluteUri+"\r\n");
            File.Move(partial,target,true);
            return target;
        }
        finally{if(File.Exists(partial))File.Delete(partial);}
    }
}
