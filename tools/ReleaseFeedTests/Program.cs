using MayBi;
using System.Text.Json;
static void Assert(bool value) { if(!value) throw new Exception("Release feed assertion failed"); }
Assert(MayBiReleaseIdentity.TryCreate("someone/MayBi")?.Endpoint.AbsoluteUri=="https://api.github.com/repos/someone/MayBi/releases/latest");
foreach(var invalid in new[]{"", "BillyNabil/nabyscape", "BILLYNABIL/NABYSCAPE", "https://github.com/a/b", "../MayBi", "a/b/c", "a/b?x"}) Assert(MayBiReleaseIdentity.TryCreate(invalid)==null);
var feed=MayBiReleaseIdentity.TryCreate("someone/MayBi")!;
string Release(string url="https://github.com/someone/MayBi/releases/tag/v3.0.0",bool prerelease=false,bool draft=false,string tag="v3.0.0")=>JsonSerializer.Serialize(new {tag_name=tag,html_url=url,prerelease,draft});
Assert(feed.Parse(Release(),new(2,0,0))?.Version==new Version(3,0,0));
Assert(feed.Parse(Release(),new(3,0,0))==null);
foreach(var json in new[]{Release("https://github.com/BillyNabil/nabyscape/releases/tag/v3.0.0"),Release("https://github.com/someone/MayBi/releases/tag/v3.0.0?x"),Release(prerelease:true),Release(draft:true),Release(tag:"v3.0.0-beta")}) {
try {feed.Parse(json,new(2,0,0));throw new Exception("Untrusted release accepted");}catch(System.IO.InvalidDataException){}
}
Console.WriteLine("PASS release identity, upstream rejection, stable version comparison and release-page validation");
string state=Path.Combine(Path.GetTempPath(),"MayBi-feed-test-"+Guid.NewGuid()+".json");
try {
 var transport=new ReleaseTransport();
 using(var disabled=new MayBiReleaseFeed(null,new(2,0,0),state,transport)) {await disabled.Check(true);Assert(transport.Calls==0 && !File.Exists(state));}
 transport=new ReleaseTransport();
 using(var active=new MayBiReleaseFeed(feed,new(2,0,0),state,transport)) {int notices=0;active.UpdateAvailable+=_=>notices++;await active.Check();await active.Check();Assert(transport.Calls==1 && notices==1 && active.Available?.Version==new Version(3,0,0));await active.Check(true);Assert(transport.Calls==2 && notices==1);}
 transport=new ReleaseTransport();
 using(var restarted=new MayBiReleaseFeed(feed,new(2,0,0),state,transport)) {await restarted.Check();Assert(transport.Calls==1 && restarted.Available!=null);}
 Console.WriteLine("PASS disabled network, one notice per version, manual checks and an immediate check after restart");
} finally {File.Delete(state);}

var goodHash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(new byte[]{1,2,3,4}));
string WithAsset(string url="https://github.com/someone/MayBi/releases/download/v3.0.0/MayBi-win-x64-Setup.exe",string? digest=null,string name="MayBi-win-x64-Setup.exe",long size=4)=>JsonSerializer.Serialize(new {tag_name="v3.0.0",html_url="https://github.com/someone/MayBi/releases/tag/v3.0.0",draft=false,prerelease=false,assets=new[]{new {name,browser_download_url=url,size,digest=digest??"sha256:"+goodHash}}});
Assert(feed.Parse(WithAsset(),new(2,0,0))?.Installer?.Size==4);
foreach(var json in new[]{WithAsset(url:"https://github.com/BillyNabil/nabyscape/releases/download/v3.0.0/MayBi-win-x64-Setup.exe"),WithAsset(digest:"sha256:bad"),WithAsset(name:"MayBi-win-arm64-Setup.exe"),WithAsset(size:1024L*1024*1024+1)}) Assert(feed.Parse(json,new(2,0,0))?.Installer==null);
Console.WriteLine("PASS installer exact asset identity, SHA256 digest and size bounds");
string folder=Path.Combine(Path.GetTempPath(),"MayBi-download-test-"+Guid.NewGuid());
try {
 void Verify(string path,string hash) {Assert(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)))==hash);}
 int inspected=0;
 var release=feed.Parse(WithAsset(),new(2,0,0))!;
 string file=await MayBiReleaseDownload.Download(feed,release,folder,Verify,(_,v)=>{Assert(v==new Version(3,0,0));inspected++;},new InstallerTransport(new byte[]{1,2,3,4}));
 Assert(File.ReadAllBytes(file).SequenceEqual(new byte[]{1,2,3,4}) && inspected==1 && !Directory.GetFiles(folder,"*.partial").Any());
 foreach(var bytes in new[]{new byte[]{4,3,2,1},new byte[]{1},new byte[]{1,2,3,4,5}}) {
 try {await MayBiReleaseDownload.Download(feed,release,folder,Verify,(_,_)=>{},new InstallerTransport(bytes));throw new InvalidOperationException("Invalid installer accepted");}catch(InvalidOperationException){throw;}catch{}
 Assert(!Directory.GetFiles(folder,"*.partial").Any());
 }
 Console.WriteLine("PASS verified installer download rejects wrong digest, truncated/oversized bytes and cleans partial files");
}finally{if(Directory.Exists(folder))Directory.Delete(folder,true);}
string rejectedFolder=Path.Combine(Path.GetTempPath(),"MayBi-download-reject-"+Guid.NewGuid());
try {
 var release=feed.Parse(WithAsset(),new(2,0,0))!;
 try {await MayBiReleaseDownload.Download(feed,release,rejectedFolder,(_,_)=>{},(_,_)=>{},new RedirectInstallerTransport("https://evil.example/setup.exe"));throw new InvalidOperationException("Untrusted redirect accepted");}catch(InvalidOperationException){throw;}catch(System.IO.InvalidDataException){}
 var forged=release with {Installer=new(new Uri("https://github.com/BillyNabil/nabyscape/releases/download/v3.0.0/MayBi-win-x64-Setup.exe"),4,goodHash)};
 var network=new InstallerTransport(new byte[]{1,2,3,4});
 try {await MayBiReleaseDownload.Download(feed,forged,rejectedFolder,(_,_)=>{},(_,_)=>{},network);throw new InvalidOperationException("Forged identity accepted");}catch(InvalidOperationException){throw;}catch(System.IO.InvalidDataException){}
 Assert(network.Calls==0);
 try {await MayBiReleaseDownload.Download(feed,release,rejectedFolder,(_,_)=>{},(_,_)=>throw new System.IO.InvalidDataException("Wrong installer identity"),new InstallerTransport(new byte[]{1,2,3,4}));throw new InvalidOperationException("Wrong executable accepted");}catch(InvalidOperationException){throw;}catch(System.IO.InvalidDataException){}
 Assert(!Directory.GetFiles(rejectedFolder).Any());
 Console.WriteLine("PASS untrusted redirect, forged upstream asset and executable inspection rejection without ready files");
}finally{if(Directory.Exists(rejectedFolder))Directory.Delete(rejectedFolder,true);}

// Resume: a dropped or silent connection continues from the saved bytes instead of starting over.
string resumeFolder=Path.Combine(Path.GetTempPath(),"MayBi-download-resume-"+Guid.NewGuid());
try {
 byte[] payload=Enumerable.Range(0,1000).Select(i=>(byte)(i*7)).ToArray();
 string payloadHash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(payload));
 string Big()=>JsonSerializer.Serialize(new {tag_name="v3.0.0",html_url="https://github.com/someone/MayBi/releases/tag/v3.0.0",draft=false,prerelease=false,assets=new[]{new {name=MayBi.RuntimePlatform.SetupAsset,browser_download_url="https://github.com/someone/MayBi/releases/download/v3.0.0/"+MayBi.RuntimePlatform.SetupAsset,size=1000L,digest="sha256:"+payloadHash}}});
 var big=feed.Parse(Big(),new(2,0,0))!;
 void Check(string path,string hash){Assert(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)))==hash);}
 var none=new[]{TimeSpan.Zero,TimeSpan.Zero};
 var dropped=new ResumeTransport(payload,300);
 string done=await MayBiReleaseDownload.Download(feed,big,resumeFolder,(p,h)=>{if(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(p)))!=h)throw new System.IO.InvalidDataException("hash");},(_,_)=>{},dropped,retryDelays:none);
 Assert(File.ReadAllBytes(done).SequenceEqual(payload) && dropped.Ranges.SequenceEqual(new long?[]{null,300}) && !Directory.GetFiles(resumeFolder,"*.partial").Any());
 File.Delete(done);
 var silent=new ResumeTransport(payload,450,stallFirst:true);
 done=await MayBiReleaseDownload.Download(feed,big,resumeFolder,Check,(_,_)=>{},silent,stall:TimeSpan.FromMilliseconds(200),retryDelays:none);
 Assert(File.ReadAllBytes(done).SequenceEqual(payload) && silent.Ranges.SequenceEqual(new long?[]{null,450}));
 File.Delete(done);
 using(var pause=new CancellationTokenSource()) {
  var paused=new ResumeTransport(payload,600,stallFirst:true);
  var running=MayBiReleaseDownload.Download(feed,big,resumeFolder,Check,(_,_)=>{},paused,pause.Token,retryDelays:none);
  await Task.Delay(300);pause.Cancel();
  try {await running;throw new InvalidOperationException("Paused download completed");}catch(OperationCanceledException){}
  Assert(MayBiReleaseDownload.Classify(new OperationCanceledException())==MayBiReleaseDownload.Problem.Cancelled);
  string saved=MayBiReleaseDownload.PartialPath(resumeFolder,new(3,0,0),payloadHash);
  Assert(File.Exists(saved) && new FileInfo(saved).Length==600);
  var later=new ResumeTransport(payload);
  done=await MayBiReleaseDownload.Download(feed,big,resumeFolder,Check,(_,_)=>{},later,retryDelays:none);
  Assert(File.ReadAllBytes(done).SequenceEqual(payload) && later.Ranges.SequenceEqual(new long?[]{600}) && !File.Exists(saved));
 }
 var gone=new ResumeTransport(payload,100);
 try {await MayBiReleaseDownload.Download(feed,big,resumeFolder,Check,(_,_)=>{},gone,retryDelays:Array.Empty<TimeSpan>());throw new InvalidOperationException("Dropped download completed");}
 catch(MayBiReleaseDownload.InterruptedException error){Assert(MayBiReleaseDownload.Classify(error)==MayBiReleaseDownload.Problem.Interrupted);}
 Assert(new FileInfo(MayBiReleaseDownload.PartialPath(resumeFolder,new(3,0,0),payloadHash)).Length==100);
 Console.WriteLine("PASS installer download resumes after a drop, a stall and a pause, and keeps the saved part when it gives up");
}finally{if(Directory.Exists(resumeFolder))Directory.Delete(resumeFolder,true);}

// Pruning removes only this updater's old installers and unfinished downloads.
string pruneFolder=Path.Combine(Path.GetTempPath(),"MayBi-download-prune-"+Guid.NewGuid());
try {
 Directory.CreateDirectory(pruneFolder);
 string[] names={"v2.26.7-MayBi-win-x64-Setup.exe","v2.26.8-MayBi-win-x64-Setup.exe","v2.26.9-MayBi-win-x64-Setup.exe","v2.26.7-0123456789ABCDEF.partial","v2.26.9-0123456789ABCDEF.partial",Guid.NewGuid().ToString("N")+".partial","notes.txt","MayBi-Setup.exe"};
 foreach(var name in names)File.WriteAllText(Path.Combine(pruneFolder,name),"x");
 Assert(MayBiReleaseDownload.Prune(pruneFolder,new(2,26,8))==4);
 Assert(Directory.GetFiles(pruneFolder).Select(Path.GetFileName).OrderBy(x=>x).SequenceEqual(new[]{"MayBi-Setup.exe","notes.txt","v2.26.9-0123456789ABCDEF.partial","v2.26.9-MayBi-win-x64-Setup.exe"}));
 Assert(MayBiReleaseDownload.Prune(pruneFolder,null,Path.Combine(pruneFolder,"v2.26.9-MayBi-win-x64-Setup.exe"))==1);
 Assert(Directory.GetFiles(pruneFolder).Length==3 && MayBiReleaseDownload.Prune(Path.Combine(pruneFolder,"missing"),null)==0);
 Console.WriteLine("PASS pruning keeps other files, newer downloads and the ready installer");
}finally{if(Directory.Exists(pruneFolder))Directory.Delete(pruneFolder,true);}

Assert(MayBiReleaseDownload.Classify(new MayBiReleaseDownload.NotEnoughSpaceException(10,1))==MayBiReleaseDownload.Problem.NoSpace);
Assert(MayBiReleaseDownload.Classify(new MayBiReleaseDownload.InterruptedException("lost",new HttpRequestException("offline")))==MayBiReleaseDownload.Problem.Offline);
Assert(MayBiReleaseDownload.Classify(new HttpRequestException("busy",null,System.Net.HttpStatusCode.ServiceUnavailable))==MayBiReleaseDownload.Problem.Server);
Assert(MayBiReleaseDownload.Classify(new System.IO.InvalidDataException("hash"))==MayBiReleaseDownload.Problem.Verification);
Assert(MayBiReleaseDownload.Describe(new Exception("?"))=="Installer download or verification failed. Your app is unchanged.");
try {MayBiReleaseDownload.EnsureSpace(Path.GetTempPath(),long.MaxValue/2);throw new InvalidOperationException("Impossible space accepted");}catch(MayBiReleaseDownload.NotEnoughSpaceException){}
MayBiReleaseDownload.EnsureSpace(Path.GetTempPath(),1);
Console.WriteLine("PASS download problems map to clear messages and free space is checked first");

// Offline or rate-limited background checks back off instead of asking every minute.
string backoffState=Path.Combine(Path.GetTempPath(),"MayBi-feed-backoff-"+Guid.NewGuid()+".json");
try {
 foreach(var (status,text) in new (System.Net.HttpStatusCode?,string)[]{(null,"No internet connection. MayBi will check again later."),(System.Net.HttpStatusCode.Forbidden,"GitHub is limiting checks right now. MayBi will try again later."),(System.Net.HttpStatusCode.BadGateway,"Could not check MayBi releases. Try again later.")}) {
  var failing=new FailingTransport(status);
  using var offline=new MayBiReleaseFeed(feed,new(2,0,0),backoffState,failing);
  await offline.Check();await offline.Check();
  Assert(failing.Calls==1 && offline.Status==text && offline.LastChecked==null && offline.Available==null);
  await offline.Check(true);Assert(failing.Calls==2);
 }
 var working=new ReleaseTransport();
 using(var online=new MayBiReleaseFeed(feed,new(2,0,0),backoffState,working)){await online.Check();Assert(online.LastChecked is {} at && DateTimeOffset.UtcNow-at<TimeSpan.FromMinutes(1));}
 Console.WriteLine("PASS failed background checks wait before trying again and manual checks still run");
}finally{File.Delete(backoffState);}
