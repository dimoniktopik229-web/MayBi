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

/// <summary>STA/Dispatcher-owned, offline web wallpaper child. Contains no MayBi profile access.</summary>
public sealed class WebWallpaperHost:IDisposable
{
    private readonly HwndSource source;
    private readonly WebView2 view;
    private readonly LocalProjectPolicy policy;
    private readonly Uri entry;
    private readonly Dispatcher dispatcher;
    private bool disposed;
    private string? sessionDirectory;
    public event Action<string>? Error;
    public IntPtr Handle=>source.Handle;
    public string RuntimeVersion=>view.CoreWebView2.Environment.BrowserVersionString;
    public long ServedResources{get;private set;}
    public long BlockedResources{get;private set;}
    private WebWallpaperHost(IntPtr parentHwnd,LocalProjectPolicy project,Uri entryUri,int width,int height)
    {
        if(Thread.CurrentThread.GetApartmentState()!=ApartmentState.STA)throw new InvalidOperationException("Web wallpaper requires an STA dispatcher thread.");
        if(parentHwnd==IntPtr.Zero||!IsWindow(parentHwnd))throw new ArgumentException("A valid parent HWND is required.",nameof(parentHwnd));
        dispatcher=Dispatcher.CurrentDispatcher;policy=project;entry=entryUri;
        source=new HwndSource(new HwndSourceParameters("MayBi offline wallpaper"){ParentWindow=parentHwnd,WindowStyle=0x40000000|0x10000000,ExtendedWindowStyle=0x08000000|0x20,Width=Math.Max(1,width),Height=Math.Max(1,height)});
        source.AddHook(WindowProcedure);
        view=new WebView2{DefaultBackgroundColor=System.Drawing.Color.Black,Focusable=false};
        source.RootVisual=new System.Windows.Controls.Grid{Background=Brushes.Black,Children={view}};
    }
    /// <summary>Call on the helper's STA dispatcher. dataDirectory is a dedicated WebView2 profile, outside the project.</summary>
    public static async Task<WebWallpaperHost> StartAsync(IntPtr parentHwnd,string projectDirectory,string entryFile,string dataDirectory,int width=1920,int height=1080,CancellationToken cancellationToken=default)
    {
        var policy=new LocalProjectPolicy(projectDirectory);var entry=policy.EntryUri(entryFile);
        string profile=Path.GetFullPath(dataDirectory);
        if(profile.Equals(policy.ProjectDirectory,StringComparison.OrdinalIgnoreCase)||profile.StartsWith(policy.ProjectDirectory+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Browser profile must be outside the wallpaper project.",nameof(dataDirectory));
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
        // DNS is an additional guard; every project response is supplied by us.
        // No OS SSO, existing Edge profile, host objects or web message channel.
        var options=new CoreWebView2EnvironmentOptions("--disable-background-networking --disable-component-update --no-pings --host-resolver-rules=\"MAP * ~NOTFOUND\" --force-webrtc-ip-handling-policy=disable_non_proxied_udp"){AllowSingleSignOnUsingOSPrimaryAccount=false};
        var environment=await CoreWebView2Environment.CreateAsync(null,dataDirectory,options).WaitAsync(cancellationToken);
        var controllerOptions=environment.CreateCoreWebView2ControllerOptions();controllerOptions.IsInPrivateModeEnabled=true;controllerOptions.ProfileName="MayBiWallpaperOffline";
        await view.EnsureCoreWebView2Async(environment,controllerOptions).WaitAsync(cancellationToken);
        var core=view.CoreWebView2;core.IsMuted=true;var settings=core.Settings;
        settings.AreDefaultScriptDialogsEnabled=false;settings.AreHostObjectsAllowed=false;settings.IsWebMessageEnabled=false;settings.AreDevToolsEnabled=false;settings.AreDefaultContextMenusEnabled=false;settings.AreBrowserAcceleratorKeysEnabled=false;settings.IsStatusBarEnabled=false;settings.IsZoomControlEnabled=false;settings.IsBuiltInErrorPageEnabled=false;settings.IsPasswordAutosaveEnabled=false;settings.IsGeneralAutofillEnabled=false;
        core.Profile.IsPasswordAutosaveEnabled=false;core.Profile.IsGeneralAutofillEnabled=false;
        core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All,CoreWebView2WebResourceRequestSourceKinds.All);
        core.WebResourceRequested+=ResourceRequested;
        core.NavigationStarting+=(_,e)=>{if(!SameDocument(e.Uri))e.Cancel=true;};
        core.FrameNavigationStarting+=(_,e)=>e.Cancel=true;
        core.NewWindowRequested+=(_,e)=>e.Handled=true;
        core.DownloadStarting+=(_,e)=>{e.Cancel=true;e.Handled=true;};
        core.PermissionRequested+=(_,e)=>{e.State=CoreWebView2PermissionState.Deny;e.Handled=true;e.SavesInProfile=false;};
        core.LaunchingExternalUriScheme+=(_,e)=>e.Cancel=true;
        core.ServerCertificateErrorDetected+=(_,e)=>e.Action=CoreWebView2ServerCertificateErrorAction.Cancel;
        core.BasicAuthenticationRequested+=(_,e)=>e.Cancel=true;
        core.ProcessFailed+=(_,e)=>Error?.Invoke("Web wallpaper process failed: "+e.ProcessFailedKind);
        // All injected code is fixed application code; JSON properties are values,
        // never interpolated as executable JavaScript or given host capabilities.
        await core.AddScriptToExecuteOnDocumentCreatedAsync(ControlScript);
        var loaded=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Complete(object? sender,CoreWebView2NavigationCompletedEventArgs e){if(e.IsSuccess)loaded.TrySetResult();else loaded.TrySetException(new IOException("Web wallpaper navigation failed: "+e.WebErrorStatus));}
        core.NavigationCompleted+=Complete;
        try{core.Navigate(entry.AbsoluteUri);await loaded.Task.WaitAsync(TimeSpan.FromSeconds(25),cancellationToken);await SetVolumeAsync(0);}
        finally{core.NavigationCompleted-=Complete;}
    }
    private bool SameDocument(string uri)=>Uri.TryCreate(uri,UriKind.Absolute,out var candidate)&&policy.IsLocalUri(uri)&&candidate.GetLeftPart(UriPartial.Path)==entry.GetLeftPart(UriPartial.Path)&&candidate.Query==entry.Query;
    private void ResourceRequested(object? sender,CoreWebView2WebResourceRequestedEventArgs e)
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
    public Task SetPausedAsync(bool paused)=>ExecuteAsync("globalThis.__maybiWallpaperControl.pause("+(paused?"true":"false")+")");
    public Task SetVolumeAsync(double volume)
    {
        if(!double.IsFinite(volume))throw new ArgumentOutOfRangeException(nameof(volume));
        volume=Math.Clamp(volume,0,1);
        return dispatcher.InvokeAsync(async()=>
        {
            ObjectDisposedException.ThrowIf(disposed,this);
            view.CoreWebView2.IsMuted=volume==0;
            await view.CoreWebView2.ExecuteScriptAsync("globalThis.__maybiWallpaperControl.volume("+volume.ToString(System.Globalization.CultureInfo.InvariantCulture)+")");
        }).Task.Unwrap();
    }
    public Task ApplyPropertiesAsync(string json)
    {
        if(json.Length>262144)throw new ArgumentException("Properties exceed 256 KiB.",nameof(json));
        using var doc=JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=32});
        if(doc.RootElement.ValueKind!=JsonValueKind.Object)throw new ArgumentException("Properties must be a JSON object.",nameof(json));
        return ExecuteAsync("globalThis.__maybiWallpaperControl.properties(JSON.parse("+JsonSerializer.Serialize(doc.RootElement.GetRawText())+"))");
    }
    private Task ExecuteAsync(string script)=>dispatcher.InvokeAsync(async()=>{ObjectDisposedException.ThrowIf(disposed,this);await view.CoreWebView2.ExecuteScriptAsync(script);}).Task.Unwrap();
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
      let paused=false,volume=0;
      const media=()=>document.querySelectorAll('audio,video');
      const sync=()=>media().forEach(m=>{m.volume=volume;m.muted=volume===0;if(paused)m.pause();});
      const observer=new MutationObserver(sync);
      document.addEventListener('DOMContentLoaded',()=>{observer.observe(document.documentElement,{childList:true,subtree:true});sync();});
      const raf=window.requestAnimationFrame.bind(window),pending=new Map();let ticket=0;
      window.requestAnimationFrame=callback=>{const id=++ticket;const run=t=>{if(!pending.has(id))return;if(paused){pending.set(id,callback);return;}pending.delete(id);callback(t);};pending.set(id,callback);raf(run);return id;};
      window.cancelAnimationFrame=id=>pending.delete(id);
      Object.defineProperty(globalThis,'__maybiWallpaperControl',{value:Object.freeze({
        pause(value){paused=!!value;document.getAnimations().forEach(a=>{if(paused)a.pause();else a.play();});media().forEach(m=>{if(paused){m.dataset.maybiResume=String(!m.paused);m.pause();}else if(m.dataset.maybiResume==='true')m.play().catch(()=>{});});if(!paused){const jobs=[...pending];pending.clear();jobs.forEach(([id,cb])=>{pending.set(id,cb);raf(t=>{if(pending.delete(id))cb(t);});});}try{window.wallpaperPropertyListener?.setPaused?.(paused);}catch{};document.dispatchEvent(new CustomEvent('maybi-pause',{detail:paused}));},
        volume(value){volume=value;sync();try{window.wallpaperPropertyListener?.setVolume?.(value*100);}catch{};},
        properties(value){try{window.wallpaperPropertyListener?.applyUserProperties?.(value);}catch{};document.dispatchEvent(new CustomEvent('maybi-properties',{detail:value}));}
      }),writable:false,configurable:false});
      // Local WebGL remains available; network/peer transports are unavailable.
      for(const key of ['RTCPeerConnection','webkitRTCPeerConnection','WebTransport','Worker','SharedWorker'])try{Object.defineProperty(globalThis,key,{value:undefined,writable:false,configurable:false});}catch{}
    })();
    """;
}



