using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace MayBi.WallpaperWeb;

/// <summary>STA/Dispatcher-owned web wallpaper child: an offline project folder or, through StartLinkAsync, a page from the internet. Contains no MayBi profile access.</summary>
public sealed class WebWallpaperHost:IDisposable
{
    private readonly HwndSource source;
    private readonly WebView2 view;
    // Null for a page opened from a link.
    private readonly LocalProjectPolicy? policy;
    private readonly Uri entry;
    private readonly Dispatcher dispatcher;
    // Pages embedded in a linked page, such as a video player.
    private readonly List<CoreWebView2Frame> frames=new();
    // Settled: the page has had its chance to send the visitor on, for example to its language version.
    private bool disposed,opened,settled,paused;
    private double volume,brightness=1,blur;
    private string placement="Fill";
    private string? sessionDirectory;
    public event Action<string>? Error;
    public IntPtr Handle=>source.Handle;
    public string RuntimeVersion=>view.CoreWebView2.Environment.BrowserVersionString;
    public long ServedResources{get;private set;}
    public long BlockedResources{get;private set;}
    private WebWallpaperHost(IntPtr parentHwnd,LocalProjectPolicy? project,Uri entryUri,int width,int height)
    {
        if(Thread.CurrentThread.GetApartmentState()!=ApartmentState.STA)throw new InvalidOperationException("Web wallpaper requires an STA dispatcher thread.");
        if(parentHwnd==IntPtr.Zero||!IsWindow(parentHwnd))throw new ArgumentException("A valid parent HWND is required.",nameof(parentHwnd));
        dispatcher=Dispatcher.CurrentDispatcher;policy=project;entry=entryUri;
        source=new HwndSource(new HwndSourceParameters(project==null?"MayBi web wallpaper":"MayBi offline wallpaper"){ParentWindow=parentHwnd,WindowStyle=0x40000000|0x10000000,ExtendedWindowStyle=0x08000000|0x20,Width=Math.Max(1,width),Height=Math.Max(1,height)});
        source.AddHook(WindowProcedure);
        // Sites that name no background expect white paper, as in any browser.
        view=new WebView2{DefaultBackgroundColor=project==null?System.Drawing.Color.White:System.Drawing.Color.Black,Focusable=false,AllowExternalDrop=false};
        source.RootVisual=new System.Windows.Controls.Grid{Background=Brushes.Black,Children={view}};
    }
    /// <summary>Call on the helper's STA dispatcher. dataDirectory is a dedicated WebView2 profile, outside the project.</summary>
    public static async Task<WebWallpaperHost> StartAsync(IntPtr parentHwnd,string projectDirectory,string entryFile,string dataDirectory,int width=1920,int height=1080,CancellationToken cancellationToken=default)
    {
        var policy=new LocalProjectPolicy(projectDirectory);var entry=policy.EntryUri(entryFile);
        string profile=Path.GetFullPath(dataDirectory);
        if(profile.Equals(policy.ProjectDirectory,StringComparison.OrdinalIgnoreCase)||profile.StartsWith(policy.ProjectDirectory+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Browser profile must be outside the wallpaper project.",nameof(dataDirectory));
        return await StartAsync(parentHwnd,policy,entry,profile,width,height,cancellationToken);
    }
    /// <summary>Opens a page or a video from the internet. The caller has checked the address with LinkPolicy.Parse.</summary>
    public static Task<WebWallpaperHost> StartLinkAsync(IntPtr parentHwnd,Uri link,string dataDirectory,int width=1920,int height=1080,CancellationToken cancellationToken=default)
    {
        if(link.Scheme is not ("https" or "http"))throw new ArgumentException("Only web addresses can be opened.",nameof(link));
        return StartAsync(parentHwnd,null,link,Path.GetFullPath(dataDirectory),width,height,cancellationToken);
    }
    private static async Task<WebWallpaperHost> StartAsync(IntPtr parentHwnd,LocalProjectPolicy? policy,Uri entry,string profile,int width,int height,CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(profile);LocalProjectPolicy.RejectReparse(profile);
        CleanStaleSessions(profile);
        profile=Path.Combine(profile,"session-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(profile);
        try{using var own=System.Diagnostics.Process.GetCurrentProcess();File.WriteAllText(Path.Combine(profile,OwnerMarker),own.Id+"|"+own.StartTime.ToUniversalTime().Ticks);}catch(Exception error)when(error is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception){}
        var host=new WebWallpaperHost(parentHwnd,policy,entry,width,height){sessionDirectory=profile};
        try{await host.InitializeAsync(profile,cancellationToken);return host;}catch{host.Dispose();throw;}
    }
    private const string OwnerMarker="maybi-owner.txt";
    // Every start creates a fresh session-<guid> profile; remove those left by helpers that crashed or were killed.
    private static void CleanStaleSessions(string parent)
    {
        try
        {
            foreach(string directory in Directory.EnumerateDirectories(parent,"session-*"))
            {
                try
                {
                    var info=new DirectoryInfo(directory);if((info.Attributes&FileAttributes.ReparsePoint)!=0)continue;
                    string marker=Path.Combine(directory,OwnerMarker);bool alive=false;
                    if(File.Exists(marker))
                    {
                        string[] parts=File.ReadAllText(marker).Split('|');
                        if(parts.Length==2&&int.TryParse(parts[0],out int id)&&long.TryParse(parts[1],out long started))
                        {
                            try{using var owner=System.Diagnostics.Process.GetProcessById(id);alive=!owner.HasExited&&owner.StartTime.ToUniversalTime().Ticks==started;}
                            catch(ArgumentException){alive=false;}
                        }
                    }
                    else alive=DateTime.UtcNow-info.LastWriteTimeUtc<TimeSpan.FromMinutes(10);
                    if(!alive)Directory.Delete(directory,true);
                }
                catch(Exception error)when(error is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception or FormatException){}
            }
        }
        catch(Exception error)when(error is IOException or UnauthorizedAccessException){}
    }
    private static void DeleteSession(string? directory)
    {
        if(directory==null)return;
        try{if(Directory.Exists(directory))Directory.Delete(directory,true);}
        catch(Exception error)when(error is IOException or UnauthorizedAccessException){/* Browser processes may still hold files; the next start removes the leftovers. */}
    }
    private async Task InitializeAsync(string dataDirectory,CancellationToken cancellationToken)
    {
        // DNS is an additional guard; every project response is supplied by us. A linked page
        // reaches the internet, but not this computer or the home network.
        // No OS SSO, existing Edge profile, host objects or web message channel.
        var options=new CoreWebView2EnvironmentOptions("--disable-background-networking --disable-component-update --no-pings --host-resolver-rules=\""+(policy==null?LinkPolicy.ResolverRules(entry):"MAP * ~NOTFOUND")+"\" --force-webrtc-ip-handling-policy=disable_non_proxied_udp"+(policy==null?" --autoplay-policy=no-user-gesture-required":"")){AllowSingleSignOnUsingOSPrimaryAccount=false};
        var environment=await CoreWebView2Environment.CreateAsync(null,dataDirectory,options).WaitAsync(cancellationToken);
        var controllerOptions=environment.CreateCoreWebView2ControllerOptions();controllerOptions.IsInPrivateModeEnabled=true;controllerOptions.ProfileName=policy==null?"MayBiWallpaperLink":"MayBiWallpaperOffline";
        await view.EnsureCoreWebView2Async(environment,controllerOptions).WaitAsync(cancellationToken);
        var core=view.CoreWebView2;core.IsMuted=true;var settings=core.Settings;
        settings.AreDefaultScriptDialogsEnabled=false;settings.AreHostObjectsAllowed=false;settings.IsWebMessageEnabled=false;settings.AreDevToolsEnabled=false;settings.AreDefaultContextMenusEnabled=false;settings.AreBrowserAcceleratorKeysEnabled=false;settings.IsStatusBarEnabled=false;settings.IsZoomControlEnabled=false;settings.IsBuiltInErrorPageEnabled=false;settings.IsPasswordAutosaveEnabled=false;settings.IsGeneralAutofillEnabled=false;
        core.Profile.IsPasswordAutosaveEnabled=false;core.Profile.IsGeneralAutofillEnabled=false;
        if(policy!=null)
        {
            core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All,CoreWebView2WebResourceRequestSourceKinds.All);
            core.WebResourceRequested+=(_,e)=>ResourceRequested(policy,e);
            core.NavigationStarting+=(_,e)=>{if(!SameDocument(policy,e.Uri))e.Cancel=true;};
            core.FrameNavigationStarting+=(_,e)=>e.Cancel=true;
        }
        else PrepareLink(core);
        core.NewWindowRequested+=(_,e)=>e.Handled=true;
        core.DownloadStarting+=(_,e)=>{e.Cancel=true;e.Handled=true;};
        core.PermissionRequested+=(_,e)=>{e.State=CoreWebView2PermissionState.Deny;e.Handled=true;e.SavesInProfile=false;};
        core.LaunchingExternalUriScheme+=(_,e)=>e.Cancel=true;
        core.ServerCertificateErrorDetected+=(_,e)=>e.Action=CoreWebView2ServerCertificateErrorAction.Cancel;
        core.BasicAuthenticationRequested+=(_,e)=>e.Cancel=true;
        // The browser replaces its graphics, sound and network helpers by itself; the page goes on.
        core.ProcessFailed+=(_,e)=>
        {
            if(e.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited or CoreWebView2ProcessFailedKind.RenderProcessUnresponsive)
                Error?.Invoke("Web wallpaper process failed: "+e.ProcessFailedKind);
        };
        // All injected code is fixed application code; JSON properties are values,
        // never interpolated as executable JavaScript or given host capabilities.
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ControlScript);
        if(policy==null){await OpenLinkAsync(core,cancellationToken);return;}
        await core.AddScriptToExecuteOnDocumentCreatedAsync(OfflineScript);
        var loaded=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Complete(object? sender,CoreWebView2NavigationCompletedEventArgs e){if(e.IsSuccess)loaded.TrySetResult();else loaded.TrySetException(new IOException("Web wallpaper navigation failed: "+e.WebErrorStatus));}
        core.NavigationCompleted+=Complete;
        try{core.Navigate(entry.AbsoluteUri);await loaded.Task.WaitAsync(TimeSpan.FromSeconds(25),cancellationToken);await SetVolumeAsync(0);}
        finally{core.NavigationCompleted-=Complete;}
    }
    private bool SameDocument(LocalProjectPolicy policy,string uri)=>Uri.TryCreate(uri,UriKind.Absolute,out var candidate)&&policy.IsLocalUri(uri)&&candidate.GetLeftPart(UriPartial.Path)==entry.GetLeftPart(UriPartial.Path)&&candidate.Query==entry.Query;
    private void PrepareLink(CoreWebView2 core)
    {
        core.NavigationStarting+=(_,e)=>{if(!LinkPolicy.MayNavigate(e.Uri,settled&&!e.IsRedirected?new Uri(core.Source):null))e.Cancel=true;};
        core.FrameCreated+=(_,e)=>Track(e.Frame);
        // A page that reloads itself starts without the pause, sound and look chosen for it.
        core.DOMContentLoaded+=(_,_)=>{if(opened)_=Quietly(()=>core.ExecuteScriptAsync(StateScript(true)));};
        core.NavigationCompleted+=(_,e)=>
        {
            if(opened&&!e.IsSuccess&&!Interrupted(e.WebErrorStatus))Error?.Invoke(LinkPolicy.FailurePrefix+Reason(e));
        };
        if(LinkPolicy.YouTubeId(entry) is not {} video)return;
        core.AddWebResourceRequestedFilter(LocalProjectPolicy.Origin+"/*",CoreWebView2WebResourceContext.All);
        core.WebResourceRequested+=(_,e)=>
        {
            if(!e.Request.Uri.StartsWith(LocalProjectPolicy.Origin+"/",StringComparison.OrdinalIgnoreCase))return;
            e.Response=core.Environment.CreateWebResourceResponse(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(LinkPolicy.PlayerPage(video))),200,"OK",
                "Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store\r\nReferrer-Policy: strict-origin-when-cross-origin\r\n");
            ServedResources++;
        };
    }
    private async Task OpenLinkAsync(CoreWebView2 core,CancellationToken cancellationToken)
    {
        var loaded=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);bool parsed=false;
        void Fail(string reason)=>loaded.TrySetException(new IOException(LinkPolicy.FailurePrefix+reason));
        void Complete(object? sender,CoreWebView2NavigationCompletedEventArgs e){if(e.IsSuccess)loaded.TrySetResult();else if(!Interrupted(e.WebErrorStatus))Fail(Reason(e));}
        // Live pages can keep loading for minutes; a few seconds after their text is there they are good to show.
        async void Parsed(object? sender,CoreWebView2DOMContentLoadedEventArgs e){parsed=true;await Task.Delay(5000);loaded.TrySetResult();}
        void Download(object? sender,CoreWebView2DownloadStartingEventArgs e){if(!parsed)Fail("Download");}
        core.NavigationCompleted+=Complete;core.DOMContentLoaded+=Parsed;core.DownloadStarting+=Download;
        try
        {
            core.Navigate(LinkPolicy.YouTubeId(entry)==null?entry.AbsoluteUri:LocalProjectPolicy.Origin+"/player");
            await loaded.Task.WaitAsync(TimeSpan.FromSeconds(25),cancellationToken);opened=true;
            if(!await PlayableAsync(core,cancellationToken))throw new IOException(LinkPolicy.FailurePrefix+"Video");
        }
        catch(TimeoutException){throw new IOException(LinkPolicy.FailurePrefix+"Timeout");}
        finally{core.NavigationCompleted-=Complete;core.DOMContentLoaded-=Parsed;core.DownloadStarting-=Download;}
        await EverywhereAsync(StateScript);
        _=Task.Delay(5000,CancellationToken.None).ContinueWith(_=>settled=true,TaskScheduler.FromCurrentSynchronizationContext());
    }
    // A damaged or unknown video file opens as an empty black page and says so only in its player.
    private static async Task<bool> PlayableAsync(CoreWebView2 core,CancellationToken cancellationToken)
    {
        for(int i=0;i<40;i++)
        {
            string state=await core.ExecuteScriptAsync("document.contentType.startsWith('video/')?(v=>!v||v.error||v.networkState===3?'broken':v.readyState>1?'ready':'loading')(document.querySelector('video')):'page'");
            if(state!="\"loading\"")return state!="\"broken\"";
            await Task.Delay(250,cancellationToken);
        }
        return true;
    }
    // The page moved on or stopped its own loading; what it shows stays.
    private static bool Interrupted(CoreWebView2WebErrorStatus status)=>status is CoreWebView2WebErrorStatus.OperationCanceled or CoreWebView2WebErrorStatus.ConnectionAborted;
    private static string Reason(CoreWebView2NavigationCompletedEventArgs e)=>e.HttpStatusCode>=400?"HTTP "+e.HttpStatusCode:e.WebErrorStatus.ToString();
    private void Track(CoreWebView2Frame frame)
    {
        frames.Add(frame);
        frame.Destroyed+=(_,_)=>frames.Remove(frame);
        frame.FrameCreated+=(_,e)=>Track(e.Frame);
        frame.DOMContentLoaded+=(_,_)=>_=Quietly(()=>frame.ExecuteScriptAsync(StateScript(false)));
    }
    // An embedded page can disappear at any moment, also between two lines here.
    private static async Task Quietly(Func<Task> action)
    {
        try{await action();}catch(Exception error)when(error is COMException or InvalidOperationException or ObjectDisposedException){}
    }
    private static string Number(double value)=>value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    private static string PauseScript(bool value)=>"globalThis.__maybiWallpaperControl?.pause("+(value?"true":"false")+");";
    private static string VolumeScript(double value)=>"globalThis.__maybiWallpaperControl?.volume("+Number(value)+");";
    // Only the outer page is dimmed and blurred: that covers everything embedded in it.
    private string LookScript(bool outer)=>outer?"globalThis.__maybiWallpaperControl?.look("+Number(brightness)+","+Number(blur)+","+JsonSerializer.Serialize(placement)+");":"";
    private string StateScript(bool outer)=>VolumeScript(volume)+PauseScript(paused)+LookScript(outer);
    private async Task EverywhereAsync(Func<bool,string> script)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        await view.CoreWebView2.ExecuteScriptAsync(script(true));
        foreach(var frame in frames.ToArray())if(script(false) is {Length:>0} inner)await Quietly(()=>frame.ExecuteScriptAsync(inner));
    }
    // Stops the timers and scripts of a linked page as well; its last picture stays on the screen.
    private Task FreezeAsync(bool frozen)=>policy!=null?Task.CompletedTask:
        Quietly(()=>view.CoreWebView2.CallDevToolsProtocolMethodAsync("Page.setWebLifecycleState","{\"state\":\""+(frozen?"frozen":"active")+"\"}"));
    // A frozen page answers no script, so it wakes for the moment of the change.
    private async Task ChangeAsync(Func<bool,string> script)
    {
        if(paused)await FreezeAsync(false);
        try{await EverywhereAsync(script);}
        finally{if(paused&&!disposed)await FreezeAsync(true);}
    }
    private Task OnDispatcher(Func<Task> action)=>dispatcher.InvokeAsync(async()=>{ObjectDisposedException.ThrowIf(disposed,this);await action();}).Task.Unwrap();
    private void ResourceRequested(LocalProjectPolicy policy,CoreWebView2WebResourceRequestedEventArgs e)
    {
        string headers="Cache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nContent-Security-Policy: "+LocalProjectPolicy.ContentSecurityPolicy+"\r\nPermissions-Policy: camera=(), microphone=(), geolocation=(), display-capture=(), usb=(), serial=(), bluetooth=(), payment=()\r\n";
        try
        {
            if(e.Request.Method!="GET"||!policy.IsLocalUri(e.Request.Uri))throw new UnauthorizedAccessException();
            var resource=policy.Read(new Uri(e.Request.Uri));
            e.Response=view.CoreWebView2.Environment.CreateWebResourceResponse(new MemoryStream(resource.Data,false),200,"OK",headers+"Content-Type: "+resource.Mime+"\r\nContent-Length: "+resource.Data.Length);ServedResources++;
        }
        catch(Exception error) when(error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or InvalidDataException or UriFormatException)
        {
            e.Response=view.CoreWebView2.Environment.CreateWebResourceResponse(new MemoryStream(),403,"Blocked",headers+"Content-Type: text/plain");BlockedResources++;
        }
    }
    public Task SetPausedAsync(bool value)=>OnDispatcher(async()=>
    {
        if(paused)await FreezeAsync(false);
        paused=value;
        view.CoreWebView2.IsMuted=paused||volume==0;
        await EverywhereAsync(_=>PauseScript(value));
        if(value)await FreezeAsync(true);
    });
    public Task SetVolumeAsync(double value)
    {
        if(!double.IsFinite(value))throw new ArgumentOutOfRangeException(nameof(value));
        return OnDispatcher(async()=>
        {
            volume=Math.Clamp(value,0,1);
            view.CoreWebView2.IsMuted=paused||volume==0;
            await ChangeAsync(_=>VolumeScript(volume));
        });
    }
    /// <summary>brightness 0..1, blur in pixels; placement (Fill, Fit, Stretch, Center) matters only to an address that is a video file.</summary>
    public Task SetLookAsync(double newBrightness,double newBlur,string newPlacement)
    {
        if(!double.IsFinite(newBrightness)||!double.IsFinite(newBlur))throw new ArgumentOutOfRangeException(nameof(newBrightness));
        return OnDispatcher(async()=>
        {
            brightness=Math.Clamp(newBrightness,0,1);blur=Math.Clamp(newBlur,0,100);placement=newPlacement;
            await ChangeAsync(LookScript);
        });
    }
    /// <summary>The page's name; for YouTube the name of the video, which only its player knows.</summary>
    public async Task<string> TitleAsync()
    {
        string title=view.CoreWebView2.DocumentTitle;
        if(policy==null&&LinkPolicy.YouTubeId(entry)!=null)
        {
            title="YouTube";
            if(frames.FirstOrDefault() is {} player)
                await Quietly(async()=>{if(JsonSerializer.Deserialize<string?>(await player.ExecuteScriptAsync("document.title")) is {Length:>0} name)title=name;});
            if(title.EndsWith(" - YouTube",StringComparison.Ordinal))title=title[..^10];
        }
        return title;
    }
    /// <summary>Saves what the page shows now as a JPEG.</summary>
    public Task CaptureAsync(string file)=>OnDispatcher(async()=>
    {
        using var output=new FileStream(file,FileMode.Create,FileAccess.Write,FileShare.None);
        await view.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg,output);
    });
    public Task ApplyPropertiesAsync(string json)
    {
        if(json.Length>262144)throw new ArgumentException("Properties exceed 256 KiB.",nameof(json));
        using var doc=JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=32});
        if(doc.RootElement.ValueKind!=JsonValueKind.Object)throw new ArgumentException("Properties must be a JSON object.",nameof(json));
        string script="globalThis.__maybiWallpaperControl.properties(JSON.parse("+JsonSerializer.Serialize(doc.RootElement.GetRawText())+"))";
        return OnDispatcher(()=>view.CoreWebView2.ExecuteScriptAsync(script));
    }
    public void Resize(int width,int height)
    {
        dispatcher.VerifyAccess();ObjectDisposedException.ThrowIf(disposed,this);
        if(width<1||height<1||width>32768||height>32768)throw new ArgumentOutOfRangeException(nameof(width));
        SetWindowPos(source.Handle,IntPtr.Zero,0,0,width,height,0x0004|0x0010);
    }
    public void Dispose()
    {
        dispatcher.VerifyAccess();if(disposed)return;disposed=true;view.Dispose();source.Dispose();DeleteSession(sessionDirectory);
    }
    private static IntPtr WindowProcedure(IntPtr hwnd,int message,IntPtr wparam,IntPtr lparam,ref bool handled)
    {
        if(message==0x0021){handled=true;return new IntPtr(3);} // MA_NOACTIVATE
        if(message==0x0084){handled=true;return new IntPtr(-1);} // HTTRANSPARENT
        return IntPtr.Zero;
    }
    [DllImport("user32.dll")]private static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")]private static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
    private const string ControlScript="""
    (()=>{
      let paused=false,volume=0,veil=null;
      const media=()=>document.querySelectorAll('audio,video');
      // The page's animations that MayBi stopped. Those its author paused, ended or cancelled are not ours to start.
      const stopped=new Set(),still=()=>{if(paused)document.getAnimations().forEach(a=>{if(a.playState==='running'){a.pause();stopped.add(a);}});};
      const sync=()=>{media().forEach(m=>{m.volume=volume;m.muted=volume===0;if(paused)m.pause();});still();};
      const observer=new MutationObserver(sync);
      document.addEventListener('DOMContentLoaded',()=>{observer.observe(document.documentElement,{childList:true,subtree:true});sync();});
      // Animations that begin during a pause. The page's own script goes first: it may pause its new animation itself.
      for(const begun of ['animationstart','transitionrun'])document.addEventListener(begun,still,true);
      const animate=Element.prototype.animate;
      Element.prototype.animate=function(...options){const animation=animate.apply(this,options);if(paused)queueMicrotask(still);return animation;};
      const raf=window.requestAnimationFrame.bind(window),pending=new Map();let ticket=0;
      window.requestAnimationFrame=callback=>{const id=++ticket;const run=t=>{if(!pending.has(id))return;if(paused){pending.set(id,callback);return;}pending.delete(id);callback(t);};pending.set(id,callback);raf(run);return id;};
      window.cancelAnimationFrame=id=>pending.delete(id);
      Object.defineProperty(globalThis,'__maybiWallpaperControl',{value:Object.freeze({
        pause(value){const before=paused;paused=!!value;if(paused)still();else{stopped.forEach(a=>{if(a.playState==='paused')a.play();});stopped.clear();}media().forEach(m=>{if(paused){if(!before)m.dataset.maybiResume=String(!m.paused);m.pause();}else if(before&&m.dataset.maybiResume==='true')m.play().catch(()=>{});});if(!paused){const jobs=[...pending];pending.clear();jobs.forEach(([id,cb])=>{pending.set(id,cb);raf(t=>{if(pending.delete(id))cb(t);});});}try{window.wallpaperPropertyListener?.setPaused?.(paused);}catch{};document.dispatchEvent(new CustomEvent('maybi-pause',{detail:paused}));},
        volume(value){volume=value;sync();try{window.wallpaperPropertyListener?.setVolume?.(value*100);}catch{};},
        // A sheet over the page, so neither its own styles nor its content policy get in the way.
        look(brightness,blur,placement){
          if(brightness<1||blur>0){
            veil??=document.createElement('div');
            veil.style.cssText='all:initial!important;position:fixed!important;inset:0!important;z-index:2147483647!important;pointer-events:none!important;background:rgba(0,0,0,'+(1-brightness)+')!important;backdrop-filter:'+(blur>0?'blur('+blur+'px)':'none')+'!important';
            if(!veil.isConnected)document.documentElement.append(veil);
          }else veil?.remove();
          if(!document.contentType.startsWith('video/'))return;
          const video=document.querySelector('video');if(!video)return;
          video.controls=false;video.loop=true;
          video.style.cssText='position:fixed;inset:0;width:100%;height:100%;max-width:none;max-height:none;margin:0;background:#000;object-fit:'+({Fit:'contain',Stretch:'fill',Center:'none'}[placement]??'cover');
        },
        properties(value){try{window.wallpaperPropertyListener?.applyUserProperties?.(value);}catch{};document.dispatchEvent(new CustomEvent('maybi-properties',{detail:value}));}
      }),writable:false,configurable:false});
    })();
    """;
    private const string OfflineScript="""
    (()=>{
      // Local WebGL remains available; network/peer transports are unavailable.
      for(const key of ['RTCPeerConnection','webkitRTCPeerConnection','WebTransport','Worker','SharedWorker'])try{Object.defineProperty(globalThis,key,{value:undefined,writable:false,configurable:false});}catch{}
    })();
    """;
}



