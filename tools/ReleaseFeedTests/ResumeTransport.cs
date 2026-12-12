using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
// Serves an installer like GitHub's asset host: honours Range, and can cut or stall the first answer.
sealed class ResumeTransport(byte[] bytes,int firstAnswerBytes=-1,bool stallFirst=false):HttpMessageHandler {
 public readonly List<long?> Ranges=new();
 protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token) {
  long? from=request.Headers.Range?.Ranges.First().From;Ranges.Add(from);
  if(Ranges.Count==1 && firstAnswerBytes>=0) {
   var cut=new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(new CutStream(bytes[..firstAnswerBytes],stallFirst))};
   cut.Content.Headers.ContentLength=bytes.Length;return Task.FromResult(cut);
  }
  if(from is long start && start>0) {
   var part=new HttpResponseMessage(HttpStatusCode.PartialContent){Content=new ByteArrayContent(bytes[(int)start..])};
   part.Content.Headers.ContentRange=new ContentRangeHeaderValue(start,bytes.Length-1,bytes.Length);return Task.FromResult(part);
  }
  return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(bytes)});
 }
 // Gives the first bytes, then either drops the connection or goes silent until cancelled.
 sealed class CutStream(byte[] head,bool stall):Stream {
  int position;
  public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;
  public override long Length=>throw new NotSupportedException();public override long Position{get=>position;set=>throw new NotSupportedException();}
  public override void Flush(){}public override long Seek(long o,SeekOrigin s)=>throw new NotSupportedException();public override void SetLength(long v)=>throw new NotSupportedException();public override void Write(byte[] b,int o,int c)=>throw new NotSupportedException();
  public override int Read(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
  public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken token=default) {
   if(position<head.Length){int n=Math.Min(buffer.Length,head.Length-position);head.AsMemory(position,n).CopyTo(buffer);position+=n;return n;}
   if(stall){await Task.Delay(Timeout.Infinite,token);return 0;}
   throw new IOException("Connection reset by peer");
  }
 }
}
sealed class FailingTransport(HttpStatusCode? status=null):HttpMessageHandler {
 public int Calls;
 protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token) {
  Calls++;if(status==null)throw new HttpRequestException("No such host is known.");
  return Task.FromResult(new HttpResponseMessage(status.Value));
 }
}
