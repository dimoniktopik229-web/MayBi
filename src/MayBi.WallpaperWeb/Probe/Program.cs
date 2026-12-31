using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using MayBi.WallpaperWeb;
using Microsoft.Web.WebView2.Wpf;

internal static class Program
{
    [STAThread] static int Main(string[] args)
    {
        string output=Path.GetFullPath(args[0]);Directory.CreateDirectory(output);
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};int code=1;
        app.Startup+=async(_,_)=>{try{await Run(output);code=0;}catch(Exception e){File.WriteAllText(Path.Combine(output,"failure.txt"),e.ToString());Console.WriteLine(e);}finally{app.Shutdown();}};
        app.Run();return code;
    }
    static async Task Run(string output)
    {
        string project=Path.Combine(output,"fixture");Directory.CreateDirectory(project);
        File.WriteAllText(Path.Combine(output,"outside.txt"),"Synthetic data outside wallpaper project");
        File.WriteAllText(Path.Combine(project,"index.html"),"""
        <!doctype html><html><head><meta charset="utf-8"><script src="fixture.js"></script><link rel="stylesheet" href="fixture.css"></head><body><canvas id="gl"></canvas><div id="box"></div><img src="https://example.invalid/no-network.png"><iframe src="https://example.invalid"></iframe></body></html>
        """);
        File.WriteAllText(Path.Combine(project,"fixture.css"),"body{background:#123;margin:0}#box{width:80px;height:80px;background:#f90;animation:spin 1s infinite}@keyframes spin{to{transform:rotate(360deg)}}");
        File.WriteAllText(Path.Combine(project,"fixture.js"),"""
        window.fixture={properties:null,paused:null};window.wallpaperPropertyListener={applyUserProperties:v=>fixture.properties=v,setPaused:v=>fixture.paused=v};document.addEventListener('DOMContentLoaded',()=>{const gl=document.querySelector('#gl').getContext('webgl');fixture.webgl=!!gl;if(gl){gl.clearColor(0,.5,.8,1);gl.clear(gl.COLOR_BUFFER_BIT);}fetch('https://example.invalid/no-network.json').then(()=>fixture.remote='unexpected').catch(()=>fixture.remote='blocked');fetch('file:///D:/synthetic-outside-wallpaper.txt').then(()=>fixture.file='unexpected').catch(()=>fixture.file='blocked');try{new Worker('fixture.js');fixture.worker='unexpected';}catch{fixture.worker='blocked';}});
        """);
        var policy=new LocalProjectPolicy(project);int checks=0;
        void Check(bool value,string name){if(!value)throw new Exception("Check failed: "+name);checks++;Console.WriteLine("PASS "+name);}
        Check(policy.Read(new Uri(LocalProjectPolicy.Origin+"/fixture.js")).Data.Length>0,"local JS policy");
        foreach(string bad in new[]{"https://example.invalid/a.js","file:///D:/synthetic-outside-wallpaper.txt",LocalProjectPolicy.Origin+"/%2e%2e%5coutside.txt",LocalProjectPolicy.Origin+"/index.html:stream",LocalProjectPolicy.Origin+"/../outside.dll"}){bool denied=false;try{policy.Read(new Uri(bad));}catch(Exception e)when(e is IOException or UnauthorizedAccessException or ArgumentException){denied=true;}Check(denied,"deny "+bad);}
        if(Directory.Exists(Path.Combine(project,"linked"))){bool denied=false;try{policy.Read(new Uri(LocalProjectPolicy.Origin+"/linked/fixture/index.html"));}catch(UnauthorizedAccessException){denied=true;}Check(denied,"junction resource denied");}
        using(var oversized=File.Create(Path.Combine(project,"large.bin")))oversized.SetLength(LocalProjectPolicy.MaximumResourceBytes+1);
        bool sizeDenied=false;try{policy.Read(new Uri(LocalProjectPolicy.Origin+"/large.bin"));}catch(InvalidDataException){sizeDenied=true;}Check(sizeDenied,"oversized resource denied");
        using var parent=new HwndSource(new HwndSourceParameters("MayBi isolated web probe"){WindowStyle=unchecked((int)0x90000000),PositionX=-30000,PositionY=-30000,Width=640,Height=360});
        using var host=await WebWallpaperHost.StartAsync(parent.Handle,project,"index.html",Path.Combine(output,"browser-data"),640,360);
        var view=(WebView2)typeof(WebWallpaperHost).GetField("view",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(host)!;
        await host.ApplyPropertiesAsync("{\"accent\":{\"value\":\"#ffaa33\"}}");await host.SetVolumeAsync(.25);await host.SetPausedAsync(true);
        await Task.Delay(350);
        string snapshot=await view.CoreWebView2.ExecuteScriptAsync("JSON.stringify({fixture,animations:document.getAnimations().map(a=>a.playState),message:!!window.chrome?.webview?.postMessage,peer:typeof RTCPeerConnection})");
        string decoded=JsonSerializer.Deserialize<string>(snapshot)!;using var doc=JsonDocument.Parse(decoded);var data=doc.RootElement;var f=data.GetProperty("fixture");
        Check(f.GetProperty("webgl").GetBoolean(),"native WebGL context");Check(f.GetProperty("properties").GetProperty("accent").GetProperty("value").GetString()=="#ffaa33","WPE applyUserProperties");Check(f.GetProperty("paused").GetBoolean(),"WPE setPaused");Check(f.GetProperty("remote").GetString()=="blocked","remote fetch blocked");Check(f.GetProperty("file").GetString()=="blocked","file fetch blocked");Check(f.GetProperty("worker").GetString()=="blocked","workers unavailable");Check(!view.CoreWebView2.Settings.IsWebMessageEnabled&&!view.CoreWebView2.Settings.AreHostObjectsAllowed,"host bridges disabled");Check(data.GetProperty("peer").GetString()=="undefined","peer transport removed");Check(data.GetProperty("animations").EnumerateArray().All(a=>a.GetString()=="paused"),"CSS paused");Check(host.ServedResources>=3,"local HTML CSS JS served");
        string localFetch=await view.CoreWebView2.ExecuteScriptAsync("fetch('fixture.css').then(r=>r.ok)");
        // ExecuteScriptAsync does not await a returned Promise; a fixture flag does.
        await view.CoreWebView2.ExecuteScriptAsync("fetch('fixture.css').then(r=>fixture.localFetch=r.ok)");await Task.Delay(100);
        Check(await view.CoreWebView2.ExecuteScriptAsync("fixture.localFetch===true")=="true","local fetch for WebGL assets");
        await host.SetPausedAsync(false);host.Resize(800,450);
        string resumed=await view.CoreWebView2.ExecuteScriptAsync("fixture.paused===false && document.getAnimations().every(a=>a.playState==='running')");Check(resumed=="true","resume");
        // A pause may only touch what was moving, and only what the pause stopped may move again.
        async Task Motion(string expected,string name){string states=await view.CoreWebView2.ExecuteScriptAsync("Object.entries(motion).map(([name,a])=>name+' '+a.playState).join()");Check(states=="\""+expected+"\"",name+": "+states);}
        await view.CoreWebView2.ExecuteScriptAsync("""
        globalThis.begin=()=>document.querySelector('#box').animate([{opacity:1},{opacity:.5}],{duration:600000,fill:'forwards'});
        globalThis.motion={live:begin(),held:begin(),ended:begin(),dropped:begin()};motion.held.pause();motion.ended.finish();motion.dropped.cancel();
        """);
        await host.SetPausedAsync(false);await Motion("live running,held paused,ended finished,dropped idle","a start without a pause changes no animation");
        for(int round=1;round<3;round++)
        {
            await host.SetPausedAsync(true);await host.SetPausedAsync(true);await Motion("live paused,held paused,ended finished,dropped idle","pause "+round);
            await host.SetPausedAsync(false);await Motion("live running,held paused,ended finished,dropped idle","resume "+round);
        }
        await host.SetPausedAsync(true);await view.CoreWebView2.ExecuteScriptAsync("motion={live:motion.live,late:begin(),lateHeld:begin()};motion.lateHeld.pause();");
        await Motion("live paused,late paused,lateHeld paused","animations that begin during a pause wait");
        await host.SetPausedAsync(false);await Motion("live running,late running,lateHeld paused","resume of animations that began during a pause");
        using(var image=File.Create(Path.Combine(output,"webgl-preview.png")))await view.CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,image);
        File.WriteAllText(Path.Combine(output,"result.json"),JsonSerializer.Serialize(new{checks,runtime=host.RuntimeVersion,host.ServedResources,host.BlockedResources,snapshot=decoded},new JsonSerializerOptions{WriteIndented=true}));
    }
}

