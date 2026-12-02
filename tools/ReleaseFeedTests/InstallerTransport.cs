using System.Net;
using System.Net.Http;
sealed class InstallerTransport(byte[] bytes):HttpMessageHandler {
 public int Calls;
 protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token) {Calls++;return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(bytes)});}
}
