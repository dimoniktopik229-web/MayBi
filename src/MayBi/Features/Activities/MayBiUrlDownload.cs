using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal sealed record UrlDownloadSnapshot(string State,string Name,long Received,long? Total,double BytesPerSecond,double? SecondsRemaining,string? Path=null,string Error="")
{
    internal double? Progress=>Total is >0?Math.Clamp((double)Received/Total.Value,0,1):State=="completed"?1:null;
}

// Only explicit MayBi requests are measured. Partial files are never published or opened.
internal sealed class MayBiUrlDownload : IDisposable
{
    internal const long DefaultLimit=512L*1024*1024;
    private readonly HttpClient client=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromMinutes(30)};
    private readonly object gate=new();
    private readonly long limit;
    private CancellationTokenSource? active;
    private bool disposed;
    internal event Action<UrlDownloadSnapshot>? Changed;
    private UrlDownloadSnapshot snapshot=new("idle","",0,null,0,null);
    internal UrlDownloadSnapshot Snapshot=>Volatile.Read(ref snapshot);
    internal bool Running {get{lock(gate)return active!=null;}}
    internal Task Pending {get;private set;}=Task.CompletedTask;
    internal MayBiUrlDownload(long limit=DefaultLimit)=>this.limit=limit;
    internal static bool ValidUrl(string text,out Uri? uri)=>Uri.TryCreate(text.Trim(),UriKind.Absolute,out uri)&&uri.Scheme is "http" or "https"&&uri.UserInfo.Length==0;
    internal static string SafeName(string candidate)
    {
        string name=candidate.Trim('"').Replace('\\','/').Split('/').LastOrDefault()??"";
        name=new string(name.Select(c=>char.IsControl(c)||Path.GetInvalidFileNameChars().Contains(c)?'_':c).ToArray()).Trim(' ','.');
        if(name.Length==0)name="download.bin";if(name.Length>120)name=name[..120].TrimEnd(' ','.');
        // Windows reserves these device names even when followed by multiple extensions.
        string stem=name.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
        if(stem is "CON" or "PRN" or "AUX" or "NUL"||"123456789¹²³".Any(i=>stem=="COM"+i||stem=="LPT"+i))name="download-"+name;
        return name;
    }
    internal Task StartAsync(string url,string folder)
    {
        lock(gate)
        {
            ObjectDisposedException.ThrowIf(disposed,this);if(active!=null)throw new InvalidOperationException("A MayBi download is already running.");
            if(!ValidUrl(url,out var uri))throw new ArgumentException("Enter an HTTP or HTTPS URL without embedded credentials.");
            string destination=Path.GetFullPath(folder);active=new();var stop=active;
            Volatile.Write(ref snapshot,new("connecting",SafeName(Uri.UnescapeDataString(uri!.AbsolutePath)),0,null,0,null));
            Pending=Task.Run(()=>Download(uri,destination,stop));return Pending;
        }
    }
    private void Publish(UrlDownloadSnapshot value)
    {
        Volatile.Write(ref snapshot,value);try{Changed?.Invoke(value);}catch{/* UI observers cannot interrupt writing/cleanup. */}
    }
    private async Task<HttpResponseMessage> Response(Uri uri,CancellationToken token)
    {
        for(int redirects=0;;redirects++)
        {
            var response=await client.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
            if((int)response.StatusCode is >=300 and <400&&response.Headers.Location is {} location)
            {
                var next=location.IsAbsoluteUri?location:new Uri(uri,location);response.Dispose();
                if(redirects>=5||!ValidUrl(next.AbsoluteUri,out _)||uri.Scheme==Uri.UriSchemeHttps&&next.Scheme!=Uri.UriSchemeHttps)throw new HttpRequestException();uri=next;continue;
            }
            try{response.EnsureSuccessStatusCode();return response;}catch{response.Dispose();throw;}
        }
    }
    private async Task Download(Uri uri,string folder,CancellationTokenSource stop)
    {
        string? partial=null;long received=0;long? total=null;string name=Snapshot.Name;var elapsed=Stopwatch.StartNew();UrlDownloadSnapshot? terminal=null;
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);deadline.CancelAfter(TimeSpan.FromMinutes(30));var token=deadline.Token;
        try
        {
            Publish(Snapshot);using var response=await Response(uri,token).ConfigureAwait(false);
            // MayBi asks for whole files only, so an answer that calls itself a part is never the file, even when its own length adds up.
            var range=response.Content.Headers.ContentRange;
            if(response.StatusCode==HttpStatusCode.PartialContent||range!=null&&(range.From!=0||range.Length is not {} whole||range.To!=whole-1))throw new HttpRequestException();
            total=response.Content.Headers.ContentLength;if(total>limit)throw new DownloadLimitException();
            name=SafeName(response.Content.Headers.ContentDisposition?.FileNameStar??response.Content.Headers.ContentDisposition?.FileName??name);
            Directory.CreateDirectory(folder);partial=Path.Combine(folder,".maybi-download-"+Guid.NewGuid().ToString("N")+".part");
            elapsed.Restart();double reported=-1;
            using(var output=new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true))
            using(var input=await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false))
            {
                byte[] buffer=new byte[65536];int read;
                while((read=await input.ReadAsync(buffer,token).ConfigureAwait(false))>0)
                {
                    if(received>limit-read)throw new DownloadLimitException();await output.WriteAsync(buffer.AsMemory(0,read),token).ConfigureAwait(false);received+=read;
                    double seconds=elapsed.Elapsed.TotalSeconds,speed=seconds>0?received/seconds:0;
                    if(seconds-reported>=.2){reported=seconds;Publish(new("downloading",name,received,total,speed,total.HasValue&&speed>0?Math.Max(0,(total.Value-received)/speed):null));}
                }
                if(total.HasValue&&received!=total.Value)throw new IOException();await output.FlushAsync(token).ConfigureAwait(false);
            }
            token.ThrowIfCancellationRequested();
            string final=PublishPath(partial,folder,name);partial=null;MarkOfTheWeb(final,uri,response.RequestMessage?.RequestUri);
            terminal=new("completed",Path.GetFileName(final),received,total,elapsed.Elapsed.TotalSeconds>0?received/elapsed.Elapsed.TotalSeconds:0,0,final);
        }
        catch(OperationCanceledException){terminal=new(stop.IsCancellationRequested?"cancelled":"failed",name,received,total,0,null,Error:stop.IsCancellationRequested?"":"The download timed out.");}
        catch(DownloadLimitException){terminal=new("failed",name,received,total,0,null,Error:"The download exceeds the 512 MiB size limit.");}
        catch{terminal=new("failed",name,received,total,0,null,Error:"Could not download the file. Check the URL, connection and destination folder.");}
        finally
        {
            if(partial!=null)try{File.Delete(partial);}catch{}
            // Notify once, after cleanup and before another request can replace the snapshot.
            if(terminal!=null)Publish(terminal);
            lock(gate){if(ReferenceEquals(active,stop))active=null;}stop.Dispose();
        }
    }
    // Mark of the Web: SmartScreen and Office Protected View treat the file as downloaded from the internet.
    private static void MarkOfTheWeb(string path,Uri referrer,Uri? host)
    {
        try
        {
            var text="[ZoneTransfer]\r\nZoneId=3\r\nReferrerUrl="+referrer.AbsoluteUri+"\r\nHostUrl="+(host??referrer).AbsoluteUri+"\r\n";
            File.WriteAllText(path+":Zone.Identifier",text);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException){/* Non-NTFS destinations cannot hold alternate data streams. */}
    }
    private static string PublishPath(string partial,string folder,string name)
    {
        string extension=Path.GetExtension(name),stem=Path.GetFileNameWithoutExtension(name);
        for(int suffix=0;suffix<1000;suffix++)
        {
            string target=Path.Combine(folder,suffix==0?name:stem+" ("+suffix+")"+extension);
            try{File.Move(partial,target,false);return target;}catch(IOException)when(File.Exists(target)||Directory.Exists(target)){}
        }
        throw new IOException();
    }
    internal void Cancel(){lock(gate)active?.Cancel();}
    public void Dispose(){lock(gate){if(disposed)return;disposed=true;active?.Cancel();}client.Dispose();}
    private sealed class DownloadLimitException : Exception {}
}
