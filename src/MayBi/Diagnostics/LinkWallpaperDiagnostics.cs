using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Wallpapers from a link in the real browser: a small site on this computer, a video file and, where the network allows, live pages.
internal static class LinkWallpaperDiagnostics
{
    private const string GreenVideo="GkXfo59ChoEBQveBAULygQRC84EIQoKEd2VibUKHgQJChYECGFOAZwEAAAAAAALUEU2bdLpNu4tTq4QVSalmU6yBoU27i1OrhBZUrmtTrIHYTbuMU6uEElTDZ1OsggEeTbuMU6uEHFO7a1OsggK+7AEAAAAAAABZAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAVSalmsirXsYMPQkBNgI1MYXZmNjAuMTYuMTAwV0GNTGF2ZjYwLjE2LjEwMESJiECPQAAAAAAAFlSua8GuAQAAAAAAADjXgQFzxYhNMILihke405yBACK1nIN1bmSIgQCGhVZfVlA4g4EBI+ODhAX14QDgibCBQLqBJJqBAhJUw2f8c3OgY8CAZ8iaRaOHRU5DT0RFUkSHjUxhdmY2MC4xNi4xMDBzc9ZjwItjxYhNMILihke402fIoUWjh0VOQ09ERVJEh5RMYXZjNjAuMzEuMTAyIGxpYnZweGfIoUWjiERVUkFUSU9ORIeTMDA6MDA6MDEuMDAwMDAwMDAwAB9DtnVBGeeBAKO9gQAAgBADAJ0BKkAAJAAARwiFhYiFhIgCAgJ1qgIG5jzCCmNnhYD+8FMf7ovtRVB//1y7/65d/9cu/9btAKOWgQBkANEBAAEQEAAYABhYL/QACIwAAKOWgQDIANEBAAEQEAAYABhYL/QACIwAAKOWgQEsANEBAAEQEAAYABhYL/QACIwAAKOWgQGQANEBAAEQEAAYABhYL/QACIwAAKOWgQH0ANEBAAEQEAAYABhYL/QACIwAAKOWgQJYANEBAAEQEAAYABhYL/QACIwAAKOVgQK8ALEBAAEQEBRgAGFgv9AAIjAAo5aBAyAA0QEAARAQABgAGFgv9AAIjAAAo5aBA4QA0QEAARAQABgAGFgv9AAIjAAAHFO7a5G7j7OBALeK94EB8YIBn/CBAw==";

    internal static async Task Run(OverlayWindow overlay,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Link wallpaper checks require isolated diagnostics.");
        overlay.Hide();Directory.CreateDirectory(directory);
        using var site=new Site();
        using var parent=new HwndSource(new HwndSourceParameters("MayBi isolated link check"){PositionX=-16000,PositionY=-16000,Width=480,Height=320,WindowStyle=unchecked((int)0x90000000),ExtendedWindowStyle=0x08000000|0x80});
        var monitor=new WallpaperMonitor("isolated-link","Synthetic link monitor",0,new System.Drawing.Rectangle(0,0,480,320),true);
        string profile=Path.Combine(directory,"link-profile");
        async Task<bool> Until(Func<bool> done,int milliseconds=12000)
        {
            for(var until=DateTime.UtcNow.AddMilliseconds(milliseconds);DateTime.UtcNow<until;await Task.Delay(50))if(done())return true;
            return done();
        }
        Func<Exception?>? problem=null;
        async Task<(DesktopWebWallpaper Page,Func<Exception?> Failure)> Open(string address)
        {
            Exception? failure=null;
            var page=DesktopWebWallpaper.CreatePreview(WallpaperLink.Parse(address),profile,monitor,parent.Handle,error=>failure=error);
            await Until(()=>page.Ready||failure!=null,50000);problem=()=>failure;
            return(page,()=>failure);
        }
        async Task<Color[]> Picture(DesktopWebWallpaper page,string name)
        {
            string file=Path.Combine(directory,name+".jpg");
            try{await page.CaptureAsync(file,default);}
            catch(Exception error){check("Link picture "+name+": "+error.Message+" "+problem?.Invoke(),false);return[default,default];}
            using var stream=File.OpenRead(file);
            var bitmap=new FormatConvertedBitmap(BitmapDecoder.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0],PixelFormats.Bgra32,null,0);
            // The middle and the top edge.
            return new[]{(X:.5,Y:.6),(X:.5,Y:.02)}.Select(at=>
            {
                var pixel=new byte[4];bitmap.CopyPixels(new((int)(bitmap.PixelWidth*at.X),(int)(bitmap.PixelHeight*at.Y),1,1),pixel,4,0);
                return Color.FromRgb(pixel[2],pixel[1],pixel[0]);
            }).ToArray();
        }
        static bool Near(Color color,int red,int green,int blue)=>Math.Abs(color.R-red)<14&&Math.Abs(color.G-green)<14&&Math.Abs(color.B-blue)<14;

        var (page,failed)=await Open(site.Address+"page");
        using(page)
        {
            check("Link wallpaper opens a site"+(failed()==null?"":": "+failed()),page.Ready);
            if(page.Ready)
            {
                var colors=await Picture(page,"link-1-site");
                check("Link wallpaper shows the page's own colour "+colors[0],Near(colors[0],64,128,192));
                await Task.Delay(1500);
                check("Link wallpaper keeps the page away from this computer",site.Count("/secret")==0);
                check("Link wallpaper opens no extra windows and reads no files",site.Count("/popup")==0&&site.Count("/file")==0);
                page.ConfigureAppearance(.5,0);await Task.Delay(500);
                colors=await Picture(page,"link-2-dimmed");
                check("Link wallpaper brightness darkens the page "+colors[0],Near(colors[0],32,64,96));
                page.ConfigureAppearance(1,8);await Task.Delay(500);
                colors=await Picture(page,"link-3-blurred");
                check("Link wallpaper blur keeps the colour up to the edge "+colors[1],Near(colors[1],64,128,192));
                page.ConfigureAppearance(.5,0);
                int acknowledged=page.Acknowledgements;page.SetPaused(true);await Until(()=>page.Acknowledgements>acknowledged+1);await Task.Delay(700);
                int beats=site.Count("/beat"),inner=site.Count("/inner");await Task.Delay(2000);
                int pausedBeats=site.Count("/beat")-beats,pausedInner=site.Count("/inner")-inner;
                check($"Link wallpaper pause stops the page's timers ({pausedBeats}, embedded {pausedInner})",pausedBeats<=1&&pausedInner<=1);
                colors=await Picture(page,"link-4-paused");
                check("Link wallpaper keeps its picture while paused "+colors[0],Near(colors[0],32,64,96));
                await Task.Delay(4000);page.SetPaused(false);await Task.Delay(500);beats=site.Count("/beat");inner=site.Count("/inner");
                check("Link wallpaper goes on after the pause and stays on its site",await Until(()=>site.Count("/beat")>beats+5&&site.Count("/inner")>inner+5));
                int moving=site.Count("/moving");
                check("Link wallpaper starts again only the animations its pause had stopped",await Until(()=>site.Count("/moving")>moving+3)&&site.Count("/woken")==0);
                int loads=site.Count("/page");site.Reload=true;await Until(()=>site.Count("/page")>loads);site.Reload=false;await Task.Delay(1500);
                colors=await Picture(page,"link-5-reloaded");
                check("Link wallpaper keeps its look when the page reloads itself "+colors[0],Near(colors[0],32,64,96));
                site.Down=true;site.Reload=true;
                check("Link wallpaper notices that the site is gone",await Until(()=>failed() is WallpaperLinkException{Temporary:true}));
                site.Down=site.Reload=false;
            }
        }
        (page,failed)=await Open(site.Address+"nothing");
        using(page)check("Link wallpaper reports a missing page: "+(failed() as WallpaperLinkException)?.Reason,failed() is WallpaperLinkException{Reason:"HTTP 404"});
        int closed;using(var free=new TcpListener(IPAddress.Loopback,0)){free.Start();closed=((IPEndPoint)free.LocalEndpoint).Port;free.Stop();}
        (page,failed)=await Open("http://localhost:"+closed+"/");
        using(page)check("Link wallpaper waits for a site that does not answer: "+(failed() as WallpaperLinkException)?.Reason,failed() is WallpaperLinkException{Temporary:true});
        (page,failed)=await Open(site.Address+"broken.webm");
        using(page)check("Link wallpaper refuses a damaged video: "+(failed()?.ToString()??"opened "+page.Ready),failed() is WallpaperLinkException{Reason:"Video"});
        (page,failed)=await Open(site.Address+"sea.webm");
        using(page)
        {
            check("Link wallpaper opens a video file"+(failed()==null?"":": "+failed()),page.Ready);
            if(page.Ready)
            {
                await Task.Delay(1500);
                var colors=await Picture(page,"link-6-video-fill");
                check("Link video fills the screen "+colors[0]+" "+colors[1],Near(colors[0],32,160,96)&&Near(colors[1],32,160,96));
                page.Configure("Fit",0);await Task.Delay(500);
                colors=await Picture(page,"link-7-video-fit");
                check("Link video fits with black bars "+colors[1],Near(colors[0],32,160,96)&&Near(colors[1],0,0,0));
            }
        }
        // Live pages depend on the machine's network, so they only leave pictures and a note.
        var notes=new StringBuilder();
        foreach(var (name,address) in new[]{("live-1-site","example.com"),("live-2-youtube","https://www.youtube.com/watch?v=aqz-KE-bpKQ")})
        {
            try
            {
                var preview=await WallpaperLinkPreview.OpenAsync(WallpaperLink.Parse(address),Path.Combine(directory,"links"),profile,new(2560,1440));
                File.Copy(preview.PicturePath,Path.Combine(directory,name+".jpg"),true);
                notes.AppendLine(name+": "+preview.Title+", video "+preview.Video);
            }
            catch(Exception error){notes.AppendLine(name+": "+error.Message+" "+(error as WallpaperLinkException)?.Reason);}
        }
        File.WriteAllText(Path.Combine(directory,"link-live-notes.txt"),notes.ToString());
    }

    // A few pages on a free port of this computer. It counts what was asked for.
    private sealed class Site:IDisposable
    {
        private readonly TcpListener listener=new(IPAddress.Loopback,0);
        private readonly ConcurrentDictionary<string,int> asked=new();
        internal volatile bool Reload,Down;
        private int Port=>((IPEndPoint)listener.LocalEndpoint).Port;
        internal string Address=>"http://localhost:"+Port+"/";
        internal int Count(string path)=>asked.TryGetValue(path,out int count)?count:0;
        internal Site(){listener.Start();_=Task.Run(Accept);}
        private async Task Accept()
        {
            try{while(true){var client=await listener.AcceptTcpClientAsync();_=Task.Run(()=>Answer(client));}}
            catch(Exception error) when(error is SocketException or ObjectDisposedException or InvalidOperationException){}
        }
        private async Task Answer(TcpClient client)
        {
            using(client)
            try
            {
                using var stream=client.GetStream();using var reader=new StreamReader(stream,Encoding.ASCII,false,4096,true);
                string path=((await reader.ReadLineAsync())??"").Split(' ').ElementAtOrDefault(1)??"";
                while(await reader.ReadLineAsync() is {Length:>0}){}
                asked.AddOrUpdate(path,1,(_,count)=>count+1);
                var (type,body)=path switch
                {
                    "/page"=>("text/html",Encoding.UTF8.GetBytes(Page.Replace("PORT",Port.ToString()))),
                    "/frame"=>("text/html",Encoding.UTF8.GetBytes("<body style='background:#4080c0'><script>setInterval(()=>fetch('/inner'),100)</script>")),
                    "/beat"=>("text/plain",Encoding.UTF8.GetBytes(Reload?"reload":"ok")),
                    "/inner"=>("text/plain",Encoding.UTF8.GetBytes("ok")),
                    "/sea.webm"=>("video/webm",Convert.FromBase64String(GreenVideo)),
                    "/broken.webm"=>("video/webm",new byte[5000]),
                    _=>("",Array.Empty<byte>())
                };
                string status=type.Length==0?"404 Not Found":Down&&path=="/page"?"503 Service Unavailable":"200 OK";
                await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 "+status+"\r\nContent-Type: "+type+"\r\nContent-Length: "+body.Length+"\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n"));
                await stream.WriteAsync(body);
            }
            catch(Exception error) when(error is IOException or SocketException or ObjectDisposedException){}
        }
        public void Dispose()=>listener.Stop();
        // It tries what a hostile page would: this computer by address, a new window, a dialog, another site.
        private const string Page="""
            <!doctype html><meta charset="utf-8"><title>Synthetic site</title>
            <body style="margin:0;background:#4080c0"><iframe src="/frame" style="border:0;width:60px;height:40px"></iframe>
            <script>
            setInterval(()=>fetch('/beat').then(r=>r.text()).then(t=>{if(t==='reload')location.reload();}).catch(()=>{}),100);
            fetch('http://127.0.0.1:PORT/secret',{mode:'no-cors'}).catch(()=>{});
            try{new WebSocket('ws://127.0.0.1:PORT/secret');}catch{}
            const move=()=>document.body.animate([{opacity:1},{opacity:1}],{duration:600000}),live=move(),held=move();held.pause();
            setInterval(()=>{if(live.playState==='running')fetch('/moving');if(held.playState!=='paused')fetch('/woken');},200);
            const image=new Image();image.src='http://127.0.0.1:PORT/secret';
            fetch('file:///C:/Windows/win.ini').then(()=>fetch('/file')).catch(()=>{});
            setTimeout(()=>{window.open('/popup');alert('stop');},300);
            setTimeout(()=>{location.href='https://other.example/';},7000);
            </script>
            """;
    }
}
