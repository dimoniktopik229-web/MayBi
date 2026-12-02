using System.Net;
using System.Net.Http;
sealed class ReleaseTransport : HttpMessageHandler {
 public int Calls;
 protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token) {
 Calls++;if(request.RequestUri!.AbsoluteUri!="https://api.github.com/repos/someone/MayBi/releases/latest")throw new Exception("Wrong endpoint");
 return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("{\"tag_name\":\"v3.0.0\",\"html_url\":\"https://github.com/someone/MayBi/releases/tag/v3.0.0\",\"draft\":false,\"prerelease\":false}")});
 }
}
