using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace MayBi;

// One port on chosen addresses of this PC. A phone transfer listens only where its link points: on the
// private addresses of Wi-Fi and cable (PhoneFileTransfer.HomeAdapter), not on tunnels, modems or public addresses.
internal sealed class HomeNetworkListener
{
    private readonly List<TcpListener> listeners=[];
    private readonly CancellationTokenSource stop=new();
    private readonly Channel<TcpClient> clients=Channel.CreateBounded<TcpClient>(4);
    internal int Port {get;}
    internal string[] Addresses {get;}

    internal static HomeNetworkListener Open(bool loopbackOnly)
    {
        var home=loopbackOnly?[]:PhoneFileTransfer.Addresses().Where(PhoneUploadSession.IsPrivateAddress).Select(IPAddress.Parse).ToArray();
        // Without a home network there is no link to show; the session still opens and expires as usual.
        return new(home.Length>0?home:[IPAddress.Loopback]);
    }
    internal HomeNetworkListener(IReadOnlyList<IPAddress> addresses)
    {
        SocketException? failure=null;var bound=new List<string>();
        foreach(var address in addresses)
        {
            var listener=new TcpListener(address,Port);
            // An adapter can disappear, or have this port taken: the other addresses still work.
            try{listener.Start(4);}catch(SocketException ex){failure=ex;listener.Stop();continue;}
            if(Port==0)Port=((IPEndPoint)listener.LocalEndpoint).Port;
            listeners.Add(listener);bound.Add(address.ToString());
        }
        Addresses=bound.ToArray();
        if(listeners.Count==0)throw failure??new SocketException((int)SocketError.AddressNotAvailable);
        _=Pump();
    }
    private async Task Pump()
    {
        await Task.WhenAll(listeners.Select(Take)).ConfigureAwait(false);
        clients.Writer.TryComplete();
    }
    private async Task Take(TcpListener listener)
    {
        try
        {
            while(true)
            {
                var client=await listener.AcceptTcpClientAsync(stop.Token).ConfigureAwait(false);
                try{await clients.Writer.WriteAsync(client,stop.Token).ConfigureAwait(false);}
                catch{client.Dispose();throw;}
            }
        }
        catch(Exception ex) when(ex is OperationCanceledException or ObjectDisposedException or SocketException or InvalidOperationException){}
    }
    internal async Task<TcpClient> Accept(CancellationToken token)
    {
        try{return await clients.Reader.ReadAsync(token);}
        catch(ChannelClosedException){throw new OperationCanceledException();}
    }
    internal void Stop()
    {
        stop.Cancel();foreach(var listener in listeners)listener.Stop();
        clients.Writer.TryComplete();while(clients.Reader.TryRead(out var waiting))waiting.Dispose();
    }
}
