using System.Net;
using System.Net.Http;
sealed class RedirectInstallerTransport(string target):HttpMessageHandler {
 protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token) {var response=new HttpResponseMessage(HttpStatusCode.Found);response.Headers.Location=new Uri(target);return Task.FromResult(response);}
}
