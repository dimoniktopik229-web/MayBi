using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal enum PhoneDownloadState { Waiting, Sending, Completed, Interrupted }

// No URL ACL, elevation or firewall changes: the listener owns one ephemeral port on the home network
// only after the user clicks Share. A random capability grants access to one open file.
internal sealed class PhoneFileTransfer:IDisposable
{
    private readonly HomeNetworkListener listener;
    private readonly CancellationTokenSource stop=new();
    private readonly string token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
    private readonly FileStream file;
    private readonly SemaphoreSlim fileGate=new(1,1);
    private readonly Task loop;
    private readonly List<Task> requests=[];
    private readonly object gate=new();
    internal string Name {get;}
    internal long Length {get;}
    private long sent;
    private volatile PhoneDownloadState state;
    internal long Sent=>Interlocked.Read(ref sent);
    internal PhoneDownloadState State=>state;
    internal bool Completed=>State==PhoneDownloadState.Completed;
    internal bool IsActive=>Volatile.Read(ref disposed)==0&&!stop.IsCancellationRequested&&DateTimeOffset.UtcNow<Expires;
    internal DateTimeOffset Expires {get;}
    internal int Port {get;}
    internal string LoopbackUrl=>$"http://127.0.0.1:{Port}/{token}";
    internal string[] ReceiverUrls=>listener.Addresses.Where(ip=>!IPAddress.IsLoopback(IPAddress.Parse(ip))).Select(ip=>$"http://{ip}:{Port}/{token}").ToArray();
    internal event Action? Changed;
    internal PhoneFileTransfer(string path,TimeSpan expiry,bool loopbackOnly=false)
        : this(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.Asynchronous|FileOptions.SequentialScan),Path.GetFileName(path),expiry,loopbackOnly)
    { }
    internal PhoneFileTransfer(FileStream source,string name,TimeSpan expiry,bool loopbackOnly=false)
    {
        file=source;
        Name=name;Length=file.Length;Expires=DateTimeOffset.UtcNow+expiry;
        try{listener=HomeNetworkListener.Open(loopbackOnly);}catch{file.Dispose();stop.Dispose();throw;}
        Port=listener.Port;stop.CancelAfter(expiry);loop=Accept();
    }
    // A VPN has a private address too, so the address alone can't tell it from the home network. Wi-Fi counts always,
    // also as a hotspot of this PC; a cable needs a router behind it, which virtual network cards don't have.
    // A VPN that looks like a cable with a router of its own is not recognized.
    internal static bool HomeAdapter(NetworkInterfaceType type,bool gateway)=>type==NetworkInterfaceType.Wireless80211||
        gateway&&type is NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.Ethernet3Megabit or NetworkInterfaceType.FastEthernetT or NetworkInterfaceType.FastEthernetFx;
    private static bool HasGateway(NetworkInterface card)=>card.GetIPProperties().GatewayAddresses.Any(g=>g.Address.AddressFamily==AddressFamily.InterNetwork&&!g.Address.Equals(IPAddress.Any));
    internal static string[] Addresses()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&HomeAdapter(n.NetworkInterfaceType,HasGateway(n)))
                .SelectMany(n=>n.GetIPProperties().UnicastAddresses).Where(a=>a.Address.AddressFamily==AddressFamily.InterNetwork&&!IPAddress.IsLoopback(a.Address)&&!a.Address.ToString().StartsWith("169.254.",StringComparison.Ordinal))
                .Select(a=>a.Address.ToString()).Distinct().ToArray();
        }
        catch{return [];}
    }
    private async Task Accept()
    {
        try
        {
            while(!stop.IsCancellationRequested)
            {
                var client=await listener.Accept(stop.Token);
                if(client.Client.RemoteEndPoint is not IPEndPoint peer||!PhoneUploadSession.IsPrivateAddress(peer.Address.ToString())){client.Dispose();continue;}
                lock(gate)
                {
                    requests.RemoveAll(t=>t.IsCompleted);
                    if(requests.Count>=4){client.Dispose();continue;}
                    requests.Add(Handle(client));
                }
            }
        }
        catch(OperationCanceledException){}
        catch(ObjectDisposedException){}
        catch(SocketException){}
        finally{Dispose();Changed?.Invoke();}
    }
    private async Task Handle(TcpClient client)
    {
        using(client)
        using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
        {
            timeout.CancelAfter(TimeSpan.FromSeconds(30));var ct=timeout.Token;
            try
            {
                client.NoDelay=true;using var stream=client.GetStream();
                var bytes=new List<byte>();var one=new byte[1];
                while(bytes.Count<8192)
                {
                    int n=await stream.ReadAsync(one,ct);if(n==0)return;bytes.Add(one[0]);int c=bytes.Count;
                    if(c>=4&&bytes[c-4]==13&&bytes[c-3]==10&&bytes[c-2]==13&&bytes[c-1]==10)break;
                }
                string request=Encoding.ASCII.GetString(bytes.ToArray());string[] first=request.Split('\n')[0].Trim().Split(' ');
                if(first.Length!=3||first[0]!="GET"){await Reply(stream,"405 Method Not Allowed","Only GET is supported.",ct);return;}
                string route=first[1];bool download=route.EndsWith("/download",StringComparison.Ordinal);string supplied=download?route[..^9]:route;
                // Exact path comparison: no filesystem path is accepted from the network.
                if(supplied.Length!=65||!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(supplied[1..]),Encoding.ASCII.GetBytes(token)))
                {await Reply(stream,"404 Not Found","Link unavailable.",ct);return;}
                if(DateTimeOffset.UtcNow>=Expires||stop.IsCancellationRequested){await Reply(stream,"410 Gone","Link expired.",ct);return;}
                if(!download)
                {
                    string html=PhoneTransferPages.Download(Name,Length,$"/{token}/download",Expires);
                    await Reply(stream,"200 OK",html,ct,"text/html; charset=utf-8");return;
                }
                await fileGate.WaitAsync(ct);
                try
                {
                    Interlocked.Exchange(ref sent,0);state=PhoneDownloadState.Sending;Changed?.Invoke();file.Position=0;
                    string safe=new string(Name.Select(c=>c is >= ' ' and <= '~'&&c!='"'&&c!='\\'&&c!=';'?c:'_').ToArray());
                    string header=$"HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: {Length}\r\nContent-Disposition: attachment; filename=\"{safe}\"; filename*=UTF-8''{Uri.EscapeDataString(Name)}\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n";
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(header),ct);
                    var buffer=new byte[65536];int read;long report=Environment.TickCount64;
                    // Transfer timeout is renewed by progress, so large files remain supported.
                    while((read=await file.ReadAsync(buffer,ct))>0)
                    {await stream.WriteAsync(buffer.AsMemory(0,read),ct);Interlocked.Add(ref sent,read);timeout.CancelAfter(TimeSpan.FromSeconds(30));if(Environment.TickCount64-report>150){report=Environment.TickCount64;Changed?.Invoke();}}
                    await stream.FlushAsync(ct);ct.ThrowIfCancellationRequested();state=PhoneDownloadState.Completed;Changed?.Invoke();
                }
                finally
                {
                    // A disconnected or canceled browser must not leave a permanently running progress bar.
                    bool interrupted=state==PhoneDownloadState.Sending;
                    if(interrupted)state=PhoneDownloadState.Interrupted;
                    fileGate.Release();
                    if(interrupted)Changed?.Invoke();
                }
            }
            catch(OperationCanceledException){}
            catch(IOException){}
            catch(SocketException){}
            catch(ObjectDisposedException){}
        }
    }
    private static async Task Reply(NetworkStream stream,string status,string text,CancellationToken ct,string type="text/plain; charset=utf-8")
    {
        byte[] body=Encoding.UTF8.GetBytes(text);byte[] header=Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Type: {type}\r\nContent-Length: {body.Length}\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\nContent-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(header,ct);await stream.WriteAsync(body,ct);
    }
    private int disposed;
    public void Dispose()
    {
        if(Interlocked.Exchange(ref disposed,1)!=0)return;stop.Cancel();listener.Stop();
        // File handle closes after canceled readers leave; never block the UI thread on sockets.
        _=Cleanup();
    }
    private async Task Cleanup()
    {try{await loop;Task[] pending;lock(gate)pending=requests.ToArray();await Task.WhenAll(pending);}catch{}finally{file.Dispose();fileGate.Dispose();stop.Dispose();}}
}
