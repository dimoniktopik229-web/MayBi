using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
namespace MayBi;
internal static class MayBiReleaseDownload
{
    // The installer is about 400 MB. A slow but working connection may need more than
    // ten minutes, so the download only stops when no bytes arrive for StallLimit,
    // or after TotalLimit in all.
    internal static readonly TimeSpan StallLimit=TimeSpan.FromMinutes(2),TotalLimit=TimeSpan.FromHours(2);
    // A dropped connection is tried again a few times, continuing from the bytes already saved.
    internal static readonly TimeSpan[] RetryDelays={TimeSpan.FromSeconds(2),TimeSpan.FromSeconds(5),TimeSpan.FromSeconds(15)};
    // Room left on the drive after the download: the update copies the installer once more before it runs.
    internal const long FreeSpaceMargin=64L*1024*1024;
    // The connection stopped before every byte arrived. The saved part stays, so the next try continues from it.
    internal sealed class InterruptedException(string message,Exception? inner=null):IOException(message,inner);
    internal sealed class NotEnoughSpaceException(long needed,long available):IOException("Not enough free disk space for the MayBi installer.")
    {
        internal long Needed=>needed;
        internal long Available=>available;
    }
    internal enum Problem {Cancelled,Offline,Interrupted,Server,NoSpace,Verification,Other}
    private static readonly Regex installerName=new(@"^v(\d+\.\d+\.\d+)-MayBi-win-(?:x64|arm64)-Setup\.exe$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
    private static readonly Regex partialName=new(@"^v(\d+\.\d+\.\d+)-[A-F0-9]{16}\.partial$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
    private static readonly Regex legacyPartialName=new(@"^[a-f0-9]{32}\.partial$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
    // One file per release and installer hash, so a later try can continue it and bytes of two builds never mix.
    internal static string PartialPath(string folder,Version version,string hash)=>Path.Combine(folder,"v"+version.ToString(3)+"-"+hash[..16]+".partial");
    internal static string InstallerPath(string folder,Version version)=>Path.Combine(folder,"v"+version.ToString(3)+"-"+RuntimePlatform.SetupAsset);
    private static string Agent=>"MayBi/"+(typeof(MayBiReleaseDownload).Assembly.GetName().Version?.ToString(3)??"0.0.0");
    internal static async Task<string> Download(MayBiReleaseIdentity identity,MayBiRelease release,string folder,Action<string,string> verify,Action<string,Version> inspect,HttpMessageHandler? transport=null,CancellationToken token=default,IProgress<int>? progress=null,TimeSpan? stall=null,TimeSpan[]? retryDelays=null)
    {
        var asset=release.Installer??throw new InvalidDataException("This release has no verified installer for this architecture.");
        string tag="v"+release.Version.ToString(3),root="https://github.com/"+identity.Repository;
        if(MayBiReleaseIdentity.TryCreate(identity.Repository)==null || release.Page.AbsoluteUri!=root+"/releases/tag/"+tag || asset.Url.AbsoluteUri!=root+"/releases/download/"+tag+"/"+RuntimePlatform.SetupAsset || asset.Size<=0 || asset.Size>MayBiReleaseIdentity.MaximumInstallerSize || !Regex.IsMatch(asset.Hash,"^[A-F0-9]{64}$"))throw new InvalidDataException("Invalid MayBi installer identity.");
        Directory.CreateDirectory(folder);
        string target=InstallerPath(folder,release.Version),partial=PartialPath(folder,release.Version,asset.Hash);
        if(File.Exists(partial) && new FileInfo(partial).Length>asset.Size)File.Delete(partial);
        EnsureSpace(folder,asset.Size-(File.Exists(partial)?new FileInfo(partial).Length:0));
        var stallLimit=stall??StallLimit;var delays=retryDelays??RetryDelays;
        using var lifetime=CancellationTokenSource.CreateLinkedTokenSource(token);lifetime.CancelAfter(TotalLimit);
        using var http=new HttpClient(transport??new HttpClientHandler{AllowAutoRedirect=false},transport==null){Timeout=Timeout.InfiniteTimeSpan};
        http.DefaultRequestHeaders.UserAgent.ParseAdd(Agent);
        bool keepPartial=false;
        try
        {
            for(int attempt=0;;attempt++)
            {
                try{await Fetch(http,asset,partial,stallLimit,progress,lifetime.Token);break;}
                catch(Exception error) when(Transient(error,lifetime.Token))
                {
                    if(attempt>=delays.Length)
                    {
                        keepPartial=true;
                        if(error is InterruptedException)throw;
                        throw new InterruptedException(error is OperationCanceledException?"The connection stopped sending data.":"The connection to GitHub was lost.",error);
                    }
                    await Task.Delay(delays[attempt],lifetime.Token);
                }
            }
            await Task.Run(()=>{verify(partial,asset.Hash);inspect(partial,release.Version);},lifetime.Token);
            lifetime.Token.ThrowIfCancellationRequested();
            if(OperatingSystem.IsWindows())File.WriteAllText(partial+":Zone.Identifier","[ZoneTransfer]\r\nZoneId=3\r\nHostUrl="+asset.Url.AbsoluteUri+"\r\n");
            File.Move(partial,target,true);
            try{Prune(folder,null,target);}catch(Exception){ /* Old files only cost space; the new installer is ready. */ }
            return target;
        }
        catch(OperationCanceledException) when(!token.IsCancellationRequested)
        {
            // The total limit ran out. What arrived so far is kept for the next try.
            keepPartial=true;
            throw new InterruptedException("The download took too long.");
        }
        catch(OperationCanceledException){keepPartial=true;throw;}   // Paused by the person: continue later.
        finally
        {
            // An empty part saves nothing for the next try.
            try{if(File.Exists(partial) && (!keepPartial || new FileInfo(partial).Length==0))File.Delete(partial);}
            catch(Exception error) when(keepPartial && error is IOException or UnauthorizedAccessException){}
        }
    }
    private static async Task Fetch(HttpClient http,MayBiInstaller asset,string partial,TimeSpan stallLimit,IProgress<int>? progress,CancellationToken token)
    {
        long have=File.Exists(partial)?new FileInfo(partial).Length:0;
        if(have==asset.Size){progress?.Report(100);return;}   // every byte is already here: verification decides
        using var idle=CancellationTokenSource.CreateLinkedTokenSource(token);idle.CancelAfter(stallLimit);
        HttpRequestMessage Request(Uri uri)
        {
            var request=new HttpRequestMessage(HttpMethod.Get,uri);
            if(have>0)request.Headers.Range=new System.Net.Http.Headers.RangeHeaderValue(have,null);
            return request;
        }
        HttpResponseMessage response;
        using(var first=Request(asset.Url))response=await http.SendAsync(first,HttpCompletionOption.ResponseHeadersRead,idle.Token);
        try
        {
            if(response.StatusCode is HttpStatusCode.Found or HttpStatusCode.TemporaryRedirect)
            {
                var next=response.Headers.Location;
                if(next==null || !next.IsAbsoluteUri || next.Scheme!="https" || next.Host!="release-assets.githubusercontent.com" || !next.IsDefaultPort || next.UserInfo!="")throw new InvalidDataException("Untrusted installer redirect.");
                response.Dispose();
                idle.CancelAfter(stallLimit);
                using var second=Request(next);
                response=await http.SendAsync(second,HttpCompletionOption.ResponseHeadersRead,idle.Token);
            }
            if(have>0 && response.StatusCode==HttpStatusCode.RequestedRangeNotSatisfiable)
            {
                // The saved part does not fit the file on the server any more: start again from the beginning.
                File.Delete(partial);
                throw new InterruptedException("The saved part of the download could not be continued.");
            }
            response.EnsureSuccessStatusCode();
            bool resumed=false;
            if(response.StatusCode==HttpStatusCode.PartialContent)
            {
                var range=response.Content.Headers.ContentRange;
                if(have==0 || range==null || range.From!=have || range.Length!=asset.Size || range.To is long to && to!=asset.Size-1)throw new InvalidDataException("Installer resume range does not match the release.");
                resumed=true;
            }
            else have=0;   // the server sent the whole file again
            if(response.Content.Headers.ContentLength is long length && length!=asset.Size-have)throw new InvalidDataException("Installer size differs from release metadata.");
            using var input=await response.Content.ReadAsStreamAsync(idle.Token);
            using var output=new FileStream(partial,resumed?FileMode.Append:FileMode.Create,FileAccess.Write,FileShare.None,81920,true);
            byte[] bytes=new byte[81920];long total=have;int count,previousPercent=(int)(total*100/asset.Size);
            progress?.Report(previousPercent);
            idle.CancelAfter(stallLimit);
            while((count=await input.ReadAsync(bytes,idle.Token))>0)
            {
                idle.CancelAfter(stallLimit);   // bytes arrived: the connection is alive
                total+=count;if(total>asset.Size)throw new InvalidDataException("Installer exceeds release size.");
                await output.WriteAsync(bytes.AsMemory(0,count),idle.Token);
                int percent=(int)(total*100/asset.Size);
                if(percent!=previousPercent){progress?.Report(percent);previousPercent=percent;}
            }
            if(total!=asset.Size)throw new InterruptedException("Installer download is incomplete.");
        }
        finally{response.Dispose();}
    }
    // Worth another try: the connection, not the file, was the problem.
    private static bool Transient(Exception error,CancellationToken lifetime)=>error switch
    {
        NotEnoughSpaceException=>false,
        InterruptedException=>true,
        OperationCanceledException=>!lifetime.IsCancellationRequested,
        HttpRequestException http=>http.StatusCode is null or HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests || (int?)http.StatusCode>=500,
        IOException io=>!DiskFull(io),
        _=>false
    };
    private static bool DiskFull(IOException error)=>(error.HResult&0xFFFF) is 0x27 or 0x70;
    internal static void EnsureSpace(string folder,long needed)
    {
        long available;
        try{available=new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))!).AvailableFreeSpace;}
        catch(Exception error) when(error is IOException or ArgumentException or UnauthorizedAccessException){return;}   // unknown drive: let the download itself find out
        if(available<needed+FreeSpaceMargin)throw new NotEnoughSpaceException(needed+FreeSpaceMargin,available);
    }
    // Removes installers and unfinished downloads this class made. With a version, only those at or below it
    // (they are not newer than the running app); without one, all of them except `keep`. Other files are never touched.
    internal static int Prune(string folder,Version? atOrBelow,string? keep=null)
    {
        if(!Directory.Exists(folder))return 0;
        int removed=0;
        foreach(string file in Directory.EnumerateFiles(folder))
        {
            if(keep!=null && string.Equals(Path.GetFullPath(file),Path.GetFullPath(keep),StringComparison.OrdinalIgnoreCase))continue;
            string name=Path.GetFileName(file);
            var match=installerName.Match(name);if(!match.Success)match=partialName.Match(name);
            bool remove=match.Success?atOrBelow==null || Version.TryParse(match.Groups[1].Value,out var version) && version<=atOrBelow:legacyPartialName.IsMatch(name);
            if(!remove)continue;
            try{File.Delete(file);removed++;}catch(Exception error) when(error is IOException or UnauthorizedAccessException){}
        }
        return removed;
    }
    internal static Problem Classify(Exception error)
    {
        for(var current=error;current!=null;current=current.InnerException)
            switch(current)
            {
                case NotEnoughSpaceException:return Problem.NoSpace;
                case IOException io when DiskFull(io):return Problem.NoSpace;
                case InvalidDataException:return Problem.Verification;
                case HttpRequestException http:return http.StatusCode==null?Problem.Offline:Problem.Server;
            }
        for(var current=error;current!=null;current=current.InnerException)
            switch(current)
            {
                case InterruptedException:return Problem.Interrupted;
                case OperationCanceledException:return Problem.Cancelled;
            }
        return Problem.Other;
    }
    // English source caption for the Updates page; the page localizes it.
    internal static string Describe(Exception error)=>Classify(error) switch
    {
        Problem.Cancelled=>"Download paused. Press Download again to continue from where it stopped.",
        Problem.Offline=>"No connection to GitHub. Check the internet and try again: the download continues from where it stopped.",
        Problem.Interrupted=>"The connection dropped during the download. Try again: it continues from where it stopped.",
        Problem.Server=>"GitHub did not send the installer right now. Try again a bit later.",
        Problem.NoSpace=>"Not enough free disk space for the update. Free up some space on the drive with MayBi and try again.",
        Problem.Verification=>"The downloaded installer did not pass the check and was deleted. Your app is unchanged.",
        _=>"Installer download or verification failed. Your app is unchanged."
    };
}
