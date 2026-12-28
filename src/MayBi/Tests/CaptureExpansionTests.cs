using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace MayBi;

internal static class CaptureExpansionTests
{
    internal static void Run(Action<string, Action> test)
    {
        CapturePrivacyTests.Run(test);
        CaptureSpaceTests.Run(test);
        RecordingMicrophoneProbeTests.Run(test);
        test("The native recorder keeps its verified component in a path the mixed-mode loader can open", () =>
        {
            var digest = new string('a', 64);
            var root = Path.Combine(Path.GetPathRoot(AppContext.BaseDirectory)!, "CaptureFixture");
            var temporary = Path.Combine(root, "Temp");
            var medium = Path.Combine(root, new string('d', 120));
            var deep = Path.Combine(root, new string('d', 180));
            var regularPath = CaptureNativeBootstrap.ComponentPath(root, digest, temporary);
            var compactPath = CaptureNativeBootstrap.ComponentPath(medium, digest, temporary);
            var fallbackPath = CaptureNativeBootstrap.ComponentPath(deep, digest, temporary);
            if (!regularPath.StartsWith(Path.Combine(root, "Components") + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                compactPath != Path.Combine(medium, "Capture", digest, "ScreenRecorderLib.dll") ||
                fallbackPath != Path.Combine(temporary, "MayBiCapture", digest, "ScreenRecorderLib.dll") ||
                new[] { regularPath, compactPath, fallbackPath }.Any(path => path.Length > CaptureNativeBootstrap.MaximumLoadPathLength))
                throw new Exception("The recorder extraction path did not shorten without losing the full content hash.");
        });
        test("The native recorder goes to the temporary folder when the data folder refuses new files", () =>
        {
            var root = Path.Combine(Path.GetTempPath(), "MayBiExtract-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                byte[] bytes = [1, 2, 3], checksum = System.Security.Cryptography.SHA256.HashData(bytes);
                string data = Path.Combine(root, "Data"), temporary = Path.Combine(root, "Temp"), digest = Convert.ToHexString(checksum);
                var places = CaptureNativeBootstrap.ComponentPaths(data, digest, temporary);
                if (CaptureNativeBootstrap.Extract(places, bytes, checksum) != places[0] || !File.ReadAllBytes(places[0]).SequenceEqual(bytes)) throw new Exception("The data folder was passed over.");
                Directory.Delete(data, true);
                File.WriteAllText(data, "a file where the folder belongs");
                if (places.Length != 2 || CaptureNativeBootstrap.Extract(places, bytes, checksum) != places[1] || !File.ReadAllBytes(places[1]).SequenceEqual(bytes)) throw new Exception("The recorder found no other place.");
                try { CaptureNativeBootstrap.Extract([places[0]], bytes, checksum); }
                catch (IOException error) when (error.InnerException != null) { return; }
                throw new Exception("A refusal everywhere was not reported.");
            }
            finally { Directory.Delete(root, true); }
        });
        test("Selected shelf files travel in one local ZIP and the temporary archive is removed on cancellation", () =>
            Task.Run(PhonePackageTests.RoundTrip).GetAwaiter().GetResult());
        test("Capture expansion clamps settings without granting audio consent", () =>
        {
            var s = new Settings { CaptureQuality = -1, CaptureBitrateMbps = 1000, CaptureCodec = "AV1", CaptureMaximumHeight = -2 };
            s.NormalizeCaptureExpansion();
            if (s.CaptureQuality != 30 || s.CaptureBitrateMbps != 50 || s.CaptureCodec != "H264" || s.CaptureMaximumHeight != 0 || s.CaptureRecordingMicrophone || s.CaptureRecordingSystemAudio) throw new Exception("Capture normalization changed consent or invalid limits survived.");
        });
        test("Recording explicit bitrate quality profile and resolution reach native options", () =>
        {
            var source = new CaptureSource("Fixture", "fixture-display", IntPtr.Zero, new System.Drawing.Rectangle(0, 0, 3840, 2160));
            var options = ScreenRecordingService.CreateOptions(source, new(false, 30, false, false, 95, 12, "H264Main", "", "", 1080), false);
            var encoder = (ScreenRecorderLib.H264VideoEncoder)options.VideoEncoderOptions.Encoder;
            if (options.VideoEncoderOptions.Quality != 95 || options.VideoEncoderOptions.Bitrate != 12_000_000 || encoder.BitrateMode != ScreenRecorderLib.H264BitrateControlMode.CBR || encoder.EncoderProfile != ScreenRecorderLib.H264Profile.Main || options.OutputOptions.OutputFrameSize.Height != 1080 || options.AudioOptions.IsAudioEnabled == true) throw new Exception("Expanded recording options were ignored.");
        });
        test("The dashed line appears only for a recorded area and stays outside of it", () =>
        {
            var area = new System.Drawing.Rectangle(-300, 40, 640, 360);
            if (!RecordingFrame.Wanted(new("Area", null, IntPtr.Zero, area)) || RecordingFrame.Wanted(new("Display", "display", IntPtr.Zero, area)) || RecordingFrame.Wanted(new("Window", null, new IntPtr(5), area)))
                throw new Exception("The line follows the wrong source.");
            if (RecordingFrame.Place(area, 1) != new System.Drawing.Rectangle(-302, 38, 644, 364) || RecordingFrame.Place(area, 1.5) != new System.Drawing.Rectangle(-303, 37, 646, 366))
                throw new Exception("The line covers the recorded area.");
        });
        test("Recording countdown keeps its seconds and H.265 reaches the encoder", () =>
        {
            foreach (var (stored, expected) in new[] { (0, 0), (3, 3), (5, 5), (10, 10), (-4, 0), (600, 10) })
            {
                var s = new Settings { CaptureRecordingCountdown = stored, CaptureCodec = "H265" }; s.Normalize();
                if (s.CaptureRecordingCountdown != expected || s.CaptureCodec != "H265") throw new Exception("The countdown or the codec was replaced.");
            }
            var source = new CaptureSource("Fixture", "fixture-display", IntPtr.Zero, new System.Drawing.Rectangle(0, 0, 1920, 1080));
            var encoder = ScreenRecordingService.CreateOptions(source, new(false, 30, false, false, 95, 12, "H265"), true).VideoEncoderOptions.Encoder;
            if (encoder is not ScreenRecorderLib.H265VideoEncoder { BitrateMode: ScreenRecorderLib.H265BitrateControlMode.CBR }) throw new Exception("H.265 did not reach the recorder.");
        });
        test("Quitting waits for a recording to be saved and gives up at the deadline", () =>
        {
            var service = new ScreenRecordingService(); var saved = service.FinishBeforeExit(Task.CompletedTask, TimeSpan.FromSeconds(30));
            if (!saved.Wait(5000)) throw new Exception("A saved recording still held the exit.");
            if (!service.FinishBeforeExit(new TaskCompletionSource().Task, TimeSpan.FromMilliseconds(50)).Wait(5000)) throw new Exception("A stuck recorder held the exit.");
            service.Dispose();
        });
        test("Phone transfer uses Wi-Fi and a cable with a router, not a VPN", () =>
        {
            var wifi = System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211; var cable = System.Net.NetworkInformation.NetworkInterfaceType.Ethernet;
            if (!PhoneFileTransfer.HomeAdapter(wifi, true) || !PhoneFileTransfer.HomeAdapter(wifi, false) || !PhoneFileTransfer.HomeAdapter(cable, true)) throw new Exception("A home connection was left out.");
            // Hyper-V and most VPN cards look like a cable without a router; WireGuard reports type 53.
            if (PhoneFileTransfer.HomeAdapter(cable, false) || PhoneFileTransfer.HomeAdapter(System.Net.NetworkInformation.NetworkInterfaceType.Ppp, true) || PhoneFileTransfer.HomeAdapter((System.Net.NetworkInformation.NetworkInterfaceType)53, true)) throw new Exception("A VPN counts as home.");
        });
        test("Phone transfer listens only on the addresses it was given", () => Task.Run(async () =>
        {
            var first = System.Net.IPAddress.Loopback; var second = System.Net.IPAddress.Parse("127.0.0.2"); var third = System.Net.IPAddress.Parse("127.0.0.3");
            var listener = new HomeNetworkListener(new[] { first, second });
            if (!listener.Addresses.SequenceEqual(new[] { "127.0.0.1", "127.0.0.2" })) throw new Exception("An address is missing.");
            foreach (var address in new[] { first, second })
            {
                using var client = new System.Net.Sockets.TcpClient(); await client.ConnectAsync(address, listener.Port);
                using var accepted = await listener.Accept(default).WaitAsync(TimeSpan.FromSeconds(5));
            }
            async Task<bool> Reachable(System.Net.IPAddress address)
            {
                using var client = new System.Net.Sockets.TcpClient();
                try { await client.ConnectAsync(address, listener.Port); return true; } catch (System.Net.Sockets.SocketException) { return false; }
            }
            if (await Reachable(third)) throw new Exception("The transfer answers on another address.");
            listener.Stop();
            if (await Reachable(first)) throw new Exception("The transfer stayed open.");
        }).GetAwaiter().GetResult());
        test("Workspace preview bounds stale and maximized geometry without screenshots", () =>
        {
            var r = MayBiTools.WorkspacePreviewBounds(new WorkspaceApp { X = -12, Y = 22, Width = 99, Height = .5 });
            if (r.X < 0 || r.Y < 0 || r.Right > 1 || r.Bottom > 1) throw new Exception("Preview escaped its monitor.");
            if (MayBiTools.WorkspacePreviewBounds(new WorkspaceApp { Maximized = true }) != new System.Windows.Rect(0, 0, 1, 1)) throw new Exception("Maximized preview is inaccurate.");
            var screen=new DesktopScreen("portrait","Synthetic",new(-800,0,800,1400),new(-800,0,800,1440),2);
            var app=new WorkspaceApp{X=.98,Y=.98,Width=.005,Height=.003};
            var actual=WorkspaceLayout.Restore(app,screen);var preview=MayBiTools.WorkspacePreviewBounds(app,screen);
            if(Math.Abs(preview.Width*screen.Work.Width-actual.Width)>.001||Math.Abs(preview.Height*screen.Work.Height-actual.Height)>.001||Math.Abs(preview.X*screen.Work.Width+screen.Work.X-actual.X)>.001||Math.Abs(preview.Y*screen.Work.Height+screen.Work.Y-actual.Y)>.001)throw new Exception("Preview diverges from physical restore bounds.");
        });
        test("Phone upload names strip traversal controls and reserved Windows device names", () =>
        {
            if (PhoneUploadSession.SafeName("../../folder\\photo.jpg") != "photo.jpg" || PhoneUploadSession.SafeName("CON.txt") == "CON.txt" || PhoneUploadSession.SafeName("file\r\n.exe").Any(char.IsControl) || PhoneUploadSession.SafeName("....").Length == 0) throw new Exception("Unsafe upload name survived.");
            if (!PhoneUploadSession.IsPrivateAddress("192.168.1.2") || PhoneUploadSession.IsPrivateAddress("8.8.8.8") || PhoneUploadSession.IsPrivateAddress("172.32.0.1")) throw new Exception("Upload receiver accepted public addresses.");
        });
        test("Screenshot editing exports exact synthetic dimensions in all supported formats",()=>
        {
            var pixels=new byte[16*12*4];for(int i=0;i<pixels.Length;i+=4){pixels[i]=50;pixels[i+1]=100;pixels[i+2]=150;pixels[i+3]=255;}
            var image=System.Windows.Media.Imaging.BitmapSource.Create(16,12,96,96,System.Windows.Media.PixelFormats.Bgra32,null,pixels,64);
            var crop=ScreenshotImage.CropBounds(new(14,10),new(2,3),16,12);
            if(crop.Width!=12||crop.Height!=7)throw new Exception("Invalid crop.");
            var result=ScreenshotImage.Render(image,crop,24,14,Array.Empty<System.Windows.Point[]>());
            var sample=new byte[4];result.CopyPixels(new System.Windows.Int32Rect(12,7,1,1),sample,4,0);if(sample[3]!=255||Math.Abs(sample[0]-50)>2||Math.Abs(sample[1]-100)>2||Math.Abs(sample[2]-150)>2)throw new Exception("Cropped screenshot lost its pixels.");
            foreach(string ext in new[]{".png",".jpg",".bmp",".tiff",".gif"})
            {
                string path=Path.Combine(Path.GetTempPath(),"MayBi-screenshot-"+Guid.NewGuid().ToString("N")+ext);
                try{ScreenshotImage.Save(result,path);using var stream=File.OpenRead(path);var frame=System.Windows.Media.Imaging.BitmapDecoder.Create(stream,System.Windows.Media.Imaging.BitmapCreateOptions.None,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames[0];if(frame.PixelWidth!=24||frame.PixelHeight!=14)throw new Exception("Wrong output dimensions.");}
                finally{if(File.Exists(path))File.Delete(path);}
            }
        });
        test("A window still is a small picture of the visible frame only",()=>
        {
            using var full=new System.Drawing.Bitmap(400,300,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
            using(var g=System.Drawing.Graphics.FromImage(full)){g.Clear(System.Drawing.Color.Red);g.FillRectangle(System.Drawing.Brushes.Lime,8,4,384,288);}
            var small=ScreenshotImage.Shrink(full,new(8,4,384,288),96)??throw new Exception("No picture.");
            if(small.PixelWidth!=96||small.PixelHeight!=72||!small.IsFrozen)throw new Exception("Wrong still size.");
            var pixels=new byte[96*72*4];small.CopyPixels(pixels,96*4,0);
            for(int i=0;i<pixels.Length;i+=4)if(pixels[i]>2||pixels[i+1]<253||pixels[i+2]>2)throw new Exception("The still took pixels from outside the frame.");
            if(ScreenshotImage.Shrink(full,new(500,0,10,10),96)!=null)throw new Exception("A frame outside the window gave a picture.");
        });
        test("Recording bookmarks round trip in timestamp order",()=>
        {
            string path=Path.Combine(Path.GetTempPath(),"MayBi-bookmarks-"+Guid.NewGuid().ToString("N")+".mp4");
            try{RecordingBookmarks.Save(path,new RecordingBookmark[]{new(800,"Second"),new(100," First "),new(-1,"Invalid")});var marks=RecordingBookmarks.Read(path);if(marks.Length!=2||marks[0].Milliseconds!=100||marks[0].Label!="First"||marks[1].Label!="Second")throw new Exception("Bookmark round trip failed.");}
            finally{if(File.Exists(RecordingBookmarks.Sidecar(path)))File.Delete(RecordingBookmarks.Sidecar(path));}
        });
        test("Mini player rejects network paths and non-file URIs", () =>
        {
            if (LocalMiniPlayerWindow.IsLocalFile("https://example.org/movie.mp4") || LocalMiniPlayerWindow.IsLocalFile("\\\\server\\movie.mp4")) throw new Exception("Player accepted a network source.");
        });
        test("Mini player timeline supports subsecond videos and hours beyond one day", () =>
        {
            var duration=TimeSpan.FromMilliseconds(420);
            if(LocalMiniPlayerWindow.SeekPosition(1,duration)!=duration||LocalMiniPlayerWindow.SeekPosition(-1,duration)!=TimeSpan.Zero||LocalMiniPlayerWindow.SeekPosition(double.NaN,duration)!=TimeSpan.Zero)throw new Exception("Seek outside the available media duration.");
            if(LocalMiniPlayerWindow.PositionText(new TimeSpan(1,2,3,4))!="26:03:04")throw new Exception("Video duration wrapped after 24 hours.");
        });
        test("Media player repeat range requires ordered, distinct points within the source", () =>
        {
            var start=TimeSpan.FromMilliseconds(200);var finish=TimeSpan.FromMilliseconds(600);var duration=TimeSpan.FromSeconds(1);
            if(!LocalMiniPlayerWindow.IsRepeatRange(start,finish,duration)||LocalMiniPlayerWindow.IsRepeatRange(finish,start,duration)
                ||LocalMiniPlayerWindow.IsRepeatRange(start,start,duration)||LocalMiniPlayerWindow.IsRepeatRange(start,duration+start,duration)
                ||LocalMiniPlayerWindow.IsRepeatRange(TimeSpan.FromSeconds(-1),finish,duration))throw new Exception("Invalid repeat range accepted or a usable range rejected.");
        });
        test("Pinned snapshot initial fit considers portrait and wide bitmap sizes", () =>
        {
            if(Math.Abs(PinnedSnapshotWindow.FitZoom(1000,2000,600,400)-.2)>.0001||Math.Abs(PinnedSnapshotWindow.FitZoom(2000,1000,600,400)-.3)>.0001||PinnedSnapshotWindow.FitZoom(200,100,600,400)!=1)throw new Exception("Snapshot fit cannot show the entire bitmap.");
        });
        test("Phone upload loopback rejects secrets and sizes and publishes complete files without overwrite", () => Task.Run(Loopback).GetAwaiter().GetResult());
    }
    private static async Task Loopback()
    {
        // The phone pages follow the UI language; these assertions check the Russian page.
        Localization.Configure(new Settings{UiLanguage="ru"});
        try{await LoopbackCore();}
        finally{Localization.Configure(new Settings());}
    }
    private static async Task LoopbackCore()
    {
        string folder = Path.Combine(Path.GetTempPath(), "MayBi-upload-fixture-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
        try
        {
            using var session = new PhoneUploadSession(folder, TimeSpan.FromMinutes(1), true);
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            using var missing = await client.GetAsync($"http://127.0.0.1:{session.Port}/incorrect");
            if (missing.StatusCode != HttpStatusCode.NotFound) throw new Exception("Invalid capability granted upload access.");
            using var pageResponse = await client.GetAsync(session.LoopbackUrl);
            string page = await pageResponse.Content.ReadAsStringAsync();
            if (pageResponse.Content.Headers.ContentType?.MediaType != "text/html" || !page.Contains("data-max-bytes=\"67108864\"", StringComparison.Ordinal) || !page.Contains("256 МБ", StringComparison.Ordinal) || !page.Contains("20 файлов", StringComparison.Ordinal) || !page.Contains("xhr.upload.onprogress", StringComparison.Ordinal) || !page.Contains("xhr.status===201", StringComparison.Ordinal) || !page.Contains("name.textContent=file?file.name", StringComparison.Ordinal) || page.Contains("innerHTML", StringComparison.Ordinal) || !pageResponse.Headers.TryGetValues("Content-Security-Policy", out var policy) || !policy.Any(p=>p.Contains("connect-src 'self'", StringComparison.Ordinal))) throw new Exception("Phone upload page lost local limits, measurable progress, confirmed success or safe text rendering.");
            byte[] payload = Encoding.UTF8.GetBytes("Synthetic local upload fixture.");
            async Task Upload()
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, session.LoopbackUrl) { Content = new ByteArrayContent(payload) };
                request.Headers.Add("X-File-Name", Uri.EscapeDataString("../../fixture.txt"));
                using var response = await client.SendAsync(request);
                if (response.StatusCode != HttpStatusCode.Created) throw new Exception("Fixture upload failed: " + response.StatusCode);
            }
            await Upload(); await Upload();
            if (!session.IsActive || session.ReceivedCount != 2 || !File.ReadAllBytes(Path.Combine(folder, "fixture.txt")).SequenceEqual(payload) || !File.ReadAllBytes(Path.Combine(folder, "fixture (1).txt")).SequenceEqual(payload)) throw new Exception("Upload overwrote or corrupted a completed file.");
            using (var raw = new TcpClient())
            {
                await raw.ConnectAsync(IPAddress.Loopback, session.Port); using var stream = raw.GetStream();
                string path = new Uri(session.LoopbackUrl).AbsolutePath;
                await stream.WriteAsync(Encoding.ASCII.GetBytes($"POST {path} HTTP/1.1\r\nHost: localhost\r\nX-File-Name: too-large.bin\r\nContent-Length: {PhoneUploadSession.MaximumFileBytes + 1}\r\nConnection: close\r\n\r\n"));
                using var reader = new StreamReader(stream); string response = await reader.ReadToEndAsync().WaitAsync(TimeSpan.FromSeconds(5));
                if (!response.StartsWith("HTTP/1.1 413", StringComparison.Ordinal)) throw new Exception("Oversized upload was accepted.");
            }
            if (Directory.GetFiles(folder).Length != 2 || Directory.GetFiles(folder, "*.partial").Length != 0) throw new Exception("Rejected upload left staged content.");
            using (var interrupted = new TcpClient())
            {
                await interrupted.ConnectAsync(IPAddress.Loopback, session.Port); using var stream = interrupted.GetStream();
                string path = new Uri(session.LoopbackUrl).AbsolutePath;
                await stream.WriteAsync(Encoding.ASCII.GetBytes($"POST {path} HTTP/1.1\r\nHost: localhost\r\nX-File-Name: incomplete.bin\r\nContent-Length: 100\r\nConnection: close\r\n\r\nshort"));
            }
            // This request is accepted after the sequential receiver has cleaned the interrupted writer.
            using var ready = await client.GetAsync(session.LoopbackUrl);
            if (ready.StatusCode != HttpStatusCode.OK || Directory.GetFiles(folder).Length != 2 || session.ReceivedCount != 2) throw new Exception("Interrupted upload was published or retained.");
            using var stalled = new TcpClient(); await stalled.ConnectAsync(IPAddress.Loopback, session.Port);
            var stalledStream = stalled.GetStream(); string stalledPath = new Uri(session.LoopbackUrl).AbsolutePath;
            await stalledStream.WriteAsync(Encoding.ASCII.GetBytes($"POST {stalledPath} HTTP/1.1\r\nHost: localhost\r\nX-File-Name: canceled.bin\r\nContent-Length: 100\r\nConnection: close\r\n\r\nshort"));
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
            while (Directory.GetFiles(folder, "*.partial").Length == 0 && DateTime.UtcNow < deadline) await Task.Delay(20);
            if (Directory.GetFiles(folder, "*.partial").Length == 0) throw new Exception("Active upload cancellation fixture never started.");
            var stopped = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            session.Changed += () => stopped.TrySetResult(true);
            session.Dispose(); await stopped.Task.WaitAsync(TimeSpan.FromSeconds(5));
            if (session.IsActive || Directory.GetFiles(folder).Length != 2 || session.ReceivedCount != 2) throw new Exception("Stopping an active upload published or retained incomplete content.");
        }
        finally { Directory.Delete(folder, true); }
    }
}
