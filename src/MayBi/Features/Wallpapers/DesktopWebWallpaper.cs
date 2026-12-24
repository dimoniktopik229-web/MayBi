using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32.SafeHandles;
using MayBi.WallpaperWeb;

namespace MayBi;

internal sealed class DesktopWebWallpaper:IWebWallpaperSurface
{
    private const int MessageLimit=128*1024;
    private readonly DesktopWallpaperLayer layer;
    private readonly Dispatcher dispatcher=Dispatcher.CurrentDispatcher;
    private readonly Action<Exception> failed;
    private readonly CancellationTokenSource lifetime=new();
    private readonly SemaphoreSlim sendLock=new(1,1);
    private readonly NamedPipeServerStream pipe;
    private Process? child;
    private bool disposed,ready,paused,faulted;
    private double volume,brightness=1,blur;
    private string placement="Fill",properties;
    // The internet address of a site or a video; null for a project folder.
    private readonly Uri? link;
    private readonly TaskCompletionSource opened=new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TaskCompletionSource<string>? captured;
    internal bool Ready=>ready;
    internal long ServedResources {get;private set;}
    internal int Acknowledgements {get;private set;}
    internal int HelperProcessId=>child?.Id??0;
    public bool Alive=>!disposed&&!faulted&&layer.Alive&&(child==null||!child.HasExited);
    public bool IsOpened=>ready;
    public WallpaperVideoSnapshot Snapshot=>layer.Snapshot(ready,paused);

    internal DesktopWebWallpaper(string projectDirectory,string entryFile,string dataDirectory,WallpaperMonitor monitor,double volume,IReadOnlyDictionary<string,JsonElement> properties,Action<Exception> failed)
        :this(projectDirectory,entryFile,dataDirectory,monitor,volume,properties,failed,IntPtr.Zero){}
    internal DesktopWebWallpaper(Uri link,string dataDirectory,WallpaperMonitor monitor,string placement,double volume,Action<Exception> failed,IntPtr parent=default)
        :this("","",dataDirectory,monitor,volume,new Dictionary<string,JsonElement>(),failed,parent,link){this.placement=placement;}
    // A page in MayBi's own window outside the screens, to show how a link will look.
    internal static DesktopWebWallpaper CreatePreview(Uri link,string dataDirectory,WallpaperMonitor monitor,IntPtr parent,Action<Exception> failed)=>
        parent!=IntPtr.Zero?new(link,dataDirectory,monitor,"Fill",0,failed,parent):throw new ArgumentException("A preview needs its own window.",nameof(parent));
    private DesktopWebWallpaper(string projectDirectory,string entryFile,string dataDirectory,WallpaperMonitor monitor,double volume,IReadOnlyDictionary<string,JsonElement> properties,Action<Exception> failed,IntPtr syntheticParent,Uri? link=null)
    {
        this.link=link;this.failed=failed;this.volume=Math.Clamp(volume,0,1);this.properties=EncodeProperties(properties);
        if(Encoding.UTF8.GetByteCount(this.properties)>MessageLimit/2)throw new InvalidDataException("Wallpaper properties are too large.");
        layer=new DesktopWallpaperLayer(monitor,syntheticParent);
        string name="MayBi.Wallpaper."+Guid.NewGuid().ToString("N");
        try{pipe=new NamedPipeServerStream(name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);}
        catch{layer.Dispose();throw;}
        _=Start(name,projectDirectory,entryFile,dataDirectory);
    }
    internal static DesktopWebWallpaper CreateIsolated(string projectDirectory,string entryFile,string dataDirectory,WallpaperMonitor monitor,IntPtr parent,Action<Exception> failed)
    {
        if(!System.Linq.Enumerable.Contains(Environment.GetCommandLineArgs(),"--isolated-diagnostics")||!DesktopWallpaperLayer.OwnedBy(parent,Environment.ProcessId))throw new InvalidOperationException("An owned isolated parent is required.");
        return new(projectDirectory,entryFile,dataDirectory,monitor,0,new Dictionary<string,JsonElement>(),failed,parent);
    }
    private async Task Start(string pipeName,string projectDirectory,string entryFile,string dataDirectory)
    {
        try
        {
            string exe=Environment.ProcessPath??throw new InvalidOperationException("MayBi executable was not found.");
            var start=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
            if(Path.GetFileNameWithoutExtension(exe).Equals("dotnet",StringComparison.OrdinalIgnoreCase))
                start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory,"MayBi.dll"));
            foreach(string arg in new[]{"--wallpaper-web-host","--pipe",pipeName,"--parent",Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture)})start.ArgumentList.Add(arg);
            child=Process.Start(start)??throw new InvalidOperationException("The web wallpaper helper did not start.");
            using var startup=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);startup.CancelAfter(TimeSpan.FromSeconds(45));
            await pipe.WaitForConnectionAsync(startup.Token);
            if(!GetNamedPipeClientProcessId(pipe.SafePipeHandle,out uint pid)||pid!=(uint)child.Id)throw new InvalidDataException("Unexpected web wallpaper helper.");
            await Send(new{type="init",handle=layer.Handle.ToInt64(),projectDirectory,entryFile,dataDirectory,link=link?.AbsoluteUri},startup.Token);
            using var reader=new StreamReader(pipe,new UTF8Encoding(false,true),false,4096,true);
            using(var response=await Read(reader,startup.Token))
            {
                if(response.RootElement.GetProperty("type").GetString()!="ready")throw WallpaperLinkException.From(response.RootElement.TryGetProperty("message",out var error)?error.GetString():"Web wallpaper failed to initialize.");
                ServedResources=response.RootElement.GetProperty("servedResources").GetInt64();
            }
            if(disposed)return;
            // Keep a read pending before writing controls. The helper may write an
            // acknowledgement before reading our next message; sequential startup
            // writes followed by reads can deadlock with small native pipe buffers.
            Task responses=ReadResponses(reader);
            ready=true;
            if(link!=null||brightness!=1||blur!=0)await Send(Look(),startup.Token);
            await Send(new{type="pause",value=paused},startup.Token);
            await Send(new{type="volume",value=volume},startup.Token);
            await Send(new{type="properties",value=properties},startup.Token);
            layer.Show();opened.TrySetResult();
            await responses;
        }
        catch(OperationCanceledException) when(disposed){}
        // A busy computer, for example right after signing in: a site is simply tried again.
        catch(OperationCanceledException) when(link!=null&&!ready){Fail(new WallpaperLinkException("Timeout"));}
        catch(Exception ex){Fail(ex);}
    }
    private async Task ReadResponses(StreamReader reader)
    {
        while(!lifetime.IsCancellationRequested)
        {
            using var response=await Read(reader,lifetime.Token);
            if(response.RootElement.GetProperty("type").GetString()=="ack")Acknowledgements++;
            if(response.RootElement.GetProperty("type").GetString()=="error")throw WallpaperLinkException.From(response.RootElement.GetProperty("message").GetString());
            if(response.RootElement.GetProperty("type").GetString()=="captured")captured?.TrySetResult(response.RootElement.GetProperty("title").GetString()??"");
        }
    }
    private void Fail(Exception error)
    {
        if(!dispatcher.CheckAccess()){_=dispatcher.InvokeAsync(()=>Fail(error));return;}
        if(disposed||faulted)return;faulted=true;layer.Hide();StopChild();failed(error);
    }
    public void Configure(string placement,double value)
    {
        if(this.placement!=placement){this.placement=placement;if(link!=null)Queue(Look());}
        value=Math.Clamp(value,0,1);if(volume==value)return;
        volume=value;Queue(new{type="volume",value});
    }
    public void ConfigureAppearance(double newBrightness,double newBlur,double speed=1)
    {
        newBrightness=WallpaperRenderOptions.Brightness(newBrightness);newBlur=WallpaperRenderOptions.Blur(newBlur);
        if(brightness==newBrightness&&blur==newBlur)return;
        brightness=newBrightness;blur=newBlur;Queue(Look());
    }
    private object Look()=>new{type="look",brightness,blur,placement};
    // Completes once the page is on its surface.
    internal Task Opened=>opened.Task;
    // Saves the page's picture and returns its title.
    internal async Task<string> CaptureAsync(string file,CancellationToken cancellation)
    {
        captured=new(TaskCreationOptions.RunContinuationsAsynchronously);
        await Send(new{type="capture",value=file},cancellation);
        return await captured.Task.WaitAsync(TimeSpan.FromSeconds(15),cancellation);
    }
    public void SetPaused(bool value){if(paused==value)return;paused=value;Queue(new{type="pause",value});}
    public void SetProperties(IReadOnlyDictionary<string,JsonElement> values)
    {
        string json=EncodeProperties(values);if(Encoding.UTF8.GetByteCount(json)>MessageLimit/2)throw new InvalidDataException("Wallpaper properties are too large.");
        properties=json;Queue(new{type="properties",value=properties});
    }
    private static string EncodeProperties(IReadOnlyDictionary<string,JsonElement> values)
    {
        var wrapped=new Dictionary<string,object>(StringComparer.Ordinal);
        foreach(var (key,value) in values)wrapped.Add(key,new {value});
        return JsonSerializer.Serialize(wrapped);
    }
    private void Queue(object message){if(ready&&!disposed&&!faulted)_=SendUpdate(message);}
    private async Task SendUpdate(object message){try{using var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);timeout.CancelAfter(TimeSpan.FromSeconds(10));await Send(message,timeout.Token);}catch(OperationCanceledException) when(disposed){}catch(Exception ex){Fail(ex);}}
    private async Task Send(object message,CancellationToken cancellation)
    {
        byte[] bytes=Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message)+"\n");if(bytes.Length>MessageLimit)throw new InvalidDataException("Wallpaper message is too large.");
        await sendLock.WaitAsync(cancellation);try{await pipe.WriteAsync(bytes,cancellation);await pipe.FlushAsync(cancellation);}finally{sendLock.Release();}
    }
    private static async Task<JsonDocument> Read(StreamReader reader,CancellationToken cancellation)
    {
        var text=new StringBuilder();char[] one=new char[1];
        while(true)
        {
            if(await reader.ReadAsync(one.AsMemory(),cancellation)==0)throw new EndOfStreamException("Web wallpaper helper disconnected.");
            if(one[0]=='\n')break;text.Append(one[0]);if(text.Length>MessageLimit)throw new InvalidDataException("Wallpaper message is too large.");
        }
        return JsonDocument.Parse(text.ToString(),new JsonDocumentOptions{MaxDepth=32});
    }
    private void StopChild()
    {
        lifetime.Cancel();pipe.Dispose();var process=child;child=null;
        if(process!=null)_=Task.Run(async()=>{try{if(!process.HasExited){using var timeout=new CancellationTokenSource(2000);try{await process.WaitForExitAsync(timeout.Token);}catch(OperationCanceledException){if(!process.HasExited)process.Kill(true);}}}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}finally{process.Dispose();}});
    }
    public void Dispose()
    {
        if(disposed)return;disposed=true;ready=false;layer.Dispose();_=Shutdown();
    }
    private async Task Shutdown()
    {
        try{if(pipe.IsConnected){using var timeout=new CancellationTokenSource(500);await Send(new{type="shutdown"},timeout.Token);}}catch{}
        finally{StopChild();}
    }

    // Main can synchronously await this task: the helper owns its own STA pump.
    internal static Task<int> RunChild(string pipeName,int parentPid)
    {
        var completion=new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread=new Thread(()=>
        {
            var childDispatcher=Dispatcher.CurrentDispatcher;SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(childDispatcher));
            _=childDispatcher.InvokeAsync(async()=>
            {
                int result;try{result=await ChildSession(pipeName,parentPid);}catch{result=1;}
                completion.TrySetResult(result);childDispatcher.BeginInvokeShutdown(DispatcherPriority.Send);
            });
            Dispatcher.Run();
        }){IsBackground=false,Name="MayBi web wallpaper"};thread.SetApartmentState(ApartmentState.STA);thread.Start();return completion.Task;
    }
    private static async Task<int> ChildSession(string pipeName,int parentPid)
    {
        if(parentPid<=0||pipeName.Length!=48||!pipeName.StartsWith("MayBi.Wallpaper.",StringComparison.Ordinal)||!Guid.TryParseExact(pipeName[16..],"N",out _))return 2;
        using var lifetime=new CancellationTokenSource();
        using var parent=Process.GetProcessById(parentPid);
        using var pipe=new NamedPipeClientStream(".",pipeName,PipeDirection.InOut,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
        using var startup=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);startup.CancelAfter(TimeSpan.FromSeconds(45));
        await pipe.ConnectAsync(startup.Token);
        if(!GetNamedPipeServerProcessId(pipe.SafePipeHandle,out uint serverPid)||serverPid!=(uint)parentPid)return 2;
        using var reader=new StreamReader(pipe,new UTF8Encoding(false,true),false,4096,true);
        var writerLock=new SemaphoreSlim(1,1);
        async Task Reply(object value)
        {
            byte[] bytes=Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value)+"\n");if(bytes.Length>MessageLimit)throw new InvalidDataException();
            await writerLock.WaitAsync(lifetime.Token);try{await pipe.WriteAsync(bytes,lifetime.Token);await pipe.FlushAsync(lifetime.Token);}finally{writerLock.Release();}
        }
        WebWallpaperHost? renderer=null;IntPtr handle=IntPtr.Zero;
        var watchdog=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
        watchdog.Tick+=(_,_)=>{if(parent.HasExited||(handle!=IntPtr.Zero&&!DesktopWallpaperLayer.OwnedBy(handle,parentPid))){renderer?.Dispose();renderer=null;lifetime.Cancel();pipe.Dispose();}};
        watchdog.Start();
        try
        {
            using var init=await Read(reader,startup.Token);var data=init.RootElement;
            if(data.GetProperty("type").GetString()!="init")return 2;
            handle=new IntPtr(data.GetProperty("handle").GetInt64());
            if(!DesktopWallpaperLayer.OwnedBy(handle,parentPid)||parent.HasExited)return 2;
            var size=DesktopWallpaperLayer.ClientSize(handle);
            renderer=data.TryGetProperty("link",out var address)&&address.ValueKind==JsonValueKind.String
                ?await WebWallpaperHost.StartLinkAsync(handle,LinkPolicy.Parse(address.GetString())??throw new InvalidDataException("Invalid address."),data.GetProperty("dataDirectory").GetString()!,size.Width,size.Height,startup.Token)
                :await WebWallpaperHost.StartAsync(handle,data.GetProperty("projectDirectory").GetString()!,data.GetProperty("entryFile").GetString()!,data.GetProperty("dataDirectory").GetString()!,size.Width,size.Height,startup.Token);
            renderer.Error+=message=>{_=ReportFailure(message);};
            async Task ReportFailure(string message){try{await Reply(new{type="error",message=message.Length>4096?message[..4096]:message});}catch{}finally{renderer?.Dispose();renderer=null;lifetime.Cancel();pipe.Dispose();}}
            await Reply(new{type="ready",servedResources=renderer.ServedResources});
            while(!lifetime.IsCancellationRequested)
            {
                using var command=await Read(reader,lifetime.Token);var value=command.RootElement;
                if(!DesktopWallpaperLayer.OwnedBy(handle,parentPid)||parent.HasExited)return 2;
                if(renderer==null)return 1;
                switch(value.GetProperty("type").GetString())
                {
                    case "pause":await renderer.SetPausedAsync(value.GetProperty("value").GetBoolean()).WaitAsync(TimeSpan.FromSeconds(10),lifetime.Token);break;
                    case "volume":double volume=value.GetProperty("value").GetDouble();if(!double.IsFinite(volume)||volume<0||volume>1)throw new InvalidDataException();await renderer.SetVolumeAsync(volume).WaitAsync(TimeSpan.FromSeconds(10),lifetime.Token);break;
                    case "look":await renderer.SetLookAsync(value.GetProperty("brightness").GetDouble(),value.GetProperty("blur").GetDouble(),value.GetProperty("placement").GetString()!).WaitAsync(TimeSpan.FromSeconds(10),lifetime.Token);break;
                    case "capture":await renderer.CaptureAsync(value.GetProperty("value").GetString()!).WaitAsync(TimeSpan.FromSeconds(10),lifetime.Token);await Reply(new{type="captured",title=await renderer.TitleAsync()});continue;
                    case "properties":await renderer.ApplyPropertiesAsync(value.GetProperty("value").GetString()!).WaitAsync(TimeSpan.FromSeconds(10),lifetime.Token);break;
                    case "resize":var bounds=DesktopWallpaperLayer.ClientSize(handle);renderer.Resize(bounds.Width,bounds.Height);break;
                    case "shutdown":return 0;
                    default:throw new InvalidDataException("Unknown wallpaper command.");
                }
                await Reply(new{type="ack"});
            }
            return 0;
        }
        catch(Exception ex)
        {
            try{await Reply(new{type="error",message=ex.Message.Length>4096?ex.Message[..4096]:ex.Message});}catch{}return 1;
        }
        finally{watchdog.Stop();renderer?.Dispose();}
    }
    [DllImport("kernel32.dll",SetLastError=true)]private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe,out uint processId);
    [DllImport("kernel32.dll",SetLastError=true)]private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe,out uint processId);
}
