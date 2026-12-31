using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal static class MayBiUrlDownloadTests
{
    internal static async Task Exercise(string root,Action<string,bool> check)
    {
        Directory.CreateDirectory(root);
        byte[] payload=Enumerable.Range(0,131072).Select(i=>(byte)(i%251)).ToArray();
        async Task Run(string test,bool known,bool cancel,long cap)
        {
            string destination=Path.Combine(root,test);Directory.CreateDirectory(destination);string original=Path.Combine(destination,"fixture.bin");File.WriteAllText(original,"Keep original");
            using var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(8));int port=((IPEndPoint)listener.LocalEndpoint).Port;
            var server=Task.Run(async()=>
            {
                try
                {
                    using var connection=await listener.AcceptTcpClientAsync(deadline.Token);using var stream=connection.GetStream();using var reader=new StreamReader(stream,Encoding.ASCII,false,4096,true);
                    for(int count=0;count<50;count++){string? line=await reader.ReadLineAsync(deadline.Token);if(string.IsNullOrEmpty(line))break;}
                    string header="HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Type: application/octet-stream\r\nContent-Disposition: attachment; filename=\"../../fixture.bin\"\r\n"+(known?"Content-Length: "+payload.Length+"\r\n":"")+"\r\n";
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(header),deadline.Token);
                    for(int offset=0;offset<payload.Length;offset+=8192){await stream.WriteAsync(payload.AsMemory(offset,Math.Min(8192,payload.Length-offset)),deadline.Token);await Task.Delay(30,deadline.Token);}
                }
                catch(Exception error)when(error is IOException or OperationCanceledException or SocketException or ObjectDisposedException){}
            });
            using var service=new MayBiUrlDownload(cap);var observations=new List<UrlDownloadSnapshot>();service.Changed+=value=>observations.Add(value);
            var downloading=service.StartAsync("http://127.0.0.1:"+port+"/synthetic",destination);
            if(cancel){while(service.Snapshot.Received==0&&!downloading.IsCompleted){await Task.Delay(10,deadline.Token);}service.Cancel();}
            await downloading.WaitAsync(deadline.Token);await server.WaitAsync(deadline.Token);
            check("URL download publishes exactly one terminal state: "+test,observations.Count(e=>e.State is "completed" or "cancelled" or "failed")==1&&!service.Running);
            check("URL download keeps an existing original: "+test,File.ReadAllText(original)=="Keep original");
            check("URL download cleans partial files: "+test,!Directory.EnumerateFiles(destination,"*.part").Any());
            if(cancel)check("URL download cancellation never publishes an incomplete file",service.Snapshot.State=="cancelled"&&Directory.EnumerateFiles(destination).Count()==1);
            else if(cap<payload.Length)check("URL download enforces the streamed size limit",service.Snapshot.State=="failed"&&Directory.EnumerateFiles(destination).Count()==1);
            else
            {
                check("URL download publishes exact loopback bytes without overwriting: "+test,service.Snapshot is {State:"completed",Path:not null}&&File.ReadAllBytes(service.Snapshot.Path).SequenceEqual(payload)&&service.Snapshot.Path!=original);
                check("URL download reports actual byte rate: "+test,observations.Any(e=>e.State=="downloading"&&e.Received>0&&e.BytesPerSecond>0));
                check("URL download total and ETA remain honest: "+test,known?observations.Any(e=>e.State=="downloading"&&e.Total==payload.Length&&e.Progress.HasValue&&e.SecondsRemaining.HasValue):observations.Where(e=>e.State=="downloading").All(e=>e.Total==null&&e.Progress==null&&e.SecondsRemaining==null));
            }
        }
        await Run("known-length",true,false,1024*1024);await Run("unknown-length",false,false,1024*1024);await Run("cancelled",true,true,1024*1024);await Run("bounded",false,false,16384);
        // MayBi never asks for a range: a part of a file is an error whatever its own length says.
        async Task Part(string test,string status,int from,int count,bool accepted,string? range=null,int? declared=null)
        {
            string destination=Path.Combine(root,test);Directory.CreateDirectory(destination);
            using var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(8));int port=((IPEndPoint)listener.LocalEndpoint).Port;bool askedRange=false;
            var server=Task.Run(async()=>
            {
                try
                {
                    using var connection=await listener.AcceptTcpClientAsync(deadline.Token);using var stream=connection.GetStream();using var reader=new StreamReader(stream,Encoding.ASCII,false,4096,true);
                    for(int line=0;line<50;line++){string? text=await reader.ReadLineAsync(deadline.Token);if(string.IsNullOrEmpty(text))break;askedRange|=text.StartsWith("Range:",StringComparison.OrdinalIgnoreCase);}
                    string header="HTTP/1.1 "+status+"\r\nConnection: close\r\nContent-Type: application/octet-stream\r\n"+(range==null?"":"Content-Range: "+range+"\r\n")+"Content-Length: "+(declared??count)+"\r\n\r\n";
                    await stream.WriteAsync(Encoding.ASCII.GetBytes(header),deadline.Token);await stream.WriteAsync(payload.AsMemory(from,count),deadline.Token);
                }
                catch(Exception error)when(error is IOException or OperationCanceledException or SocketException or ObjectDisposedException){}
            });
            using var service=new MayBiUrlDownload();await service.StartAsync("http://127.0.0.1:"+port+"/part.bin",destination).WaitAsync(deadline.Token);await server.WaitAsync(deadline.Token);
            var files=Directory.GetFiles(destination);
            check("URL download never publishes a part of a file as the whole: "+test,!askedRange&&(accepted
                ?service.Snapshot is {State:"completed",Path:{} saved}&&File.ReadAllBytes(saved).SequenceEqual(payload[..count])
                :service.Snapshot is {State:"failed",Path:null}&&service.Snapshot.Error.Length>0&&files.Length==0));
        }
        await Part("part-beginning","206 Partial Content",0,10,false,"bytes 0-9/100");await Part("part-middle","206 Partial Content",40,10,false,"bytes 40-49/100");
        await Part("part-end","206 Partial Content",90,10,false,"bytes 90-99/100");await Part("part-unnamed","206 Partial Content",0,10,false);
        await Part("part-as-whole","200 OK",0,10,false,"bytes 0-9/100");await Part("whole-with-range","200 OK",0,100,true,"bytes 0-99/100");
        await Part("whole","200 OK",0,100,true);await Part("cut-short","200 OK",0,10,false,declared:100);
        check("URL download rejects executable protocols and embedded credentials",!MayBiUrlDownload.ValidUrl("file:///C:/private",out _)&&!MayBiUrlDownload.ValidUrl("https://user:password@example.invalid/file",out _));
        check("URL download avoids reserved Windows device names even before multiple extensions",MayBiUrlDownload.SafeName("CON.tar.gz")=="download-CON.tar.gz"&&MayBiUrlDownload.SafeName("LPT².txt")=="download-LPT².txt"&&MayBiUrlDownload.SafeName("normal.tar.gz")=="normal.tar.gz");
    }
}
