using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

internal static class WebWallpaperDiagnostics
{
    internal static async Task Run(App app,OverlayWindow overlay,string directory,Action<string,bool> check)
    {
        if(!System.Linq.Enumerable.Contains(Environment.GetCommandLineArgs(),"--isolated-diagnostics"))throw new InvalidOperationException("Web wallpaper checks require isolated diagnostics.");
        overlay.Hide();Directory.CreateDirectory(directory);
        string project=Path.Combine(directory,"web-project"),profile=Path.Combine(directory,"web-profile");Directory.CreateDirectory(project);
        File.WriteAllText(Path.Combine(project,"index.html"),"<!doctype html><html><head><meta charset='utf-8'><link rel='stylesheet' href='style.css'></head><body><h1>MayBi · Синтетические веб-обои</h1><div id='light'></div><script src='app.js'></script></body></html>");
        File.WriteAllText(Path.Combine(project,"style.css"),"body{background:#142127;color:#dafa8a;font:24px Segoe UI;margin:32px}#light{width:80px;height:80px;border-radius:50%;background:#bbec63;animation:pulse 1s infinite alternate}@keyframes pulse{to{transform:translateX(100px)}}");
        File.WriteAllText(Path.Combine(project,"app.js"),"window.wallpaperPropertyListener={applyUserProperties:p=>document.body.dataset.properties=JSON.stringify(p),setPaused:p=>document.body.dataset.paused=String(p)};");
        using var parent=new HwndSource(new HwndSourceParameters("MayBi isolated web IPC check"){PositionX=-16000,PositionY=-16000,Width=480,Height=320,WindowStyle=unchecked((int)0x90000000),ExtendedWindowStyle=0x08000000|0x80});
        parent.CompositionTarget.BackgroundColor=Colors.Black;
        var monitor=new WallpaperMonitor("isolated-web","Synthetic web monitor",0,new System.Drawing.Rectangle(0,0,480,320),true);
        Exception? failure=null;DesktopWebWallpaper? surface=null;int helperPid=0;bool released=false;long served=0;int acknowledgements=0;
        async Task<bool> Until(Func<bool> predicate,int milliseconds=12000)
        {
            var deadline=DateTime.UtcNow.AddMilliseconds(milliseconds);while(DateTime.UtcNow<deadline){if(predicate())return true;if(failure!=null)return false;await Task.Delay(50);}return predicate();
        }
        try
        {
            surface=DesktopWebWallpaper.CreateIsolated(project,"index.html",profile,monitor,parent.Handle,error=>failure=error);
            bool ready=await Until(()=>surface.Ready,50000);helperPid=surface.HelperProcessId;served=surface.ServedResources;
            check("Web wallpaper bundled helper starts with real private IPC",ready&&helperPid>0&&surface.Alive&&failure==null);
            check("Web wallpaper helper serves local HTML CSS and JavaScript",ready&&served>=3);
            var snapshot=surface.Snapshot;
            check("Web wallpaper isolated surface is a child of our synthetic window",snapshot.Alive&&snapshot.WindowHandle!=0&&snapshot.ParentHandle==parent.Handle.ToInt64()&&!snapshot.AttachedToDesktop);
            if(!ready)throw failure??new InvalidOperationException("The bundled web wallpaper helper did not become ready.");
            await Until(()=>surface.Acknowledgements>=3);
            int before=surface.Acknowledgements;surface.SetPaused(true);
            check("Web wallpaper pause is acknowledged by the independent helper",await Until(()=>surface.Acknowledgements>before)&&surface.Snapshot.Paused);
            before=surface.Acknowledgements;surface.SetPaused(false);
            check("Web wallpaper resume is acknowledged by the independent helper",await Until(()=>surface.Acknowledgements>before)&&!surface.Snapshot.Paused);
            before=surface.Acknowledgements;surface.SetProperties(new Dictionary<string,JsonElement>{{"accent",JsonSerializer.SerializeToElement("0.7 0.9 0.4")}});
            check("Web wallpaper author properties cross the bounded pipe",await Until(()=>surface.Acknowledgements>before));
            acknowledgements=surface.Acknowledgements;
        }
        finally
        {
            surface?.Dispose();
            if(helperPid>0)
            {
                using var timeout=new System.Threading.CancellationTokenSource(7000);
                try{using var child=Process.GetProcessById(helperPid);await child.WaitForExitAsync(timeout.Token);released=child.HasExited;}
                catch(ArgumentException){released=true;}
                catch(OperationCanceledException){}
            }
            check("Web wallpaper Stop releases the helper process and native child",released&&surface?.Alive==false);
            File.WriteAllText(Path.Combine(directory,"web-wallpaper-ipc-evidence.json"),JsonSerializer.Serialize(new{Isolated=true,RealWallpaperChanges=0,HelperProcessId=helperPid,ServedResources=served,Acknowledgements=acknowledgements,HelperReleased=released,Failure=failure?.ToString()},new JsonSerializerOptions{WriteIndented=true}));
            File.WriteAllText(Path.Combine(directory,"WEB-WALLPAPER-IPC-RU.md"),"# Изолированная проверка веб-обоев\n\nЗапускался отдельный процесс этого же MayBi.exe через настоящий приватный named pipe. Использованы только синтетические HTML/CSS/JS и собственное окно вне экрана; Explorer и текущие обои не изменялись.\n\nГотовность, число отданных локальных ресурсов, подтверждения паузы, продолжения и свойств, а также завершение процесса записаны в web-wallpaper-ipc-evidence.json. Визуальное содержание страницы и WebGL проверяются отдельным WebView2 probe; данный тест подтверждает процессную интеграцию.\n");
        }
    }
}
