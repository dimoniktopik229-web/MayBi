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
