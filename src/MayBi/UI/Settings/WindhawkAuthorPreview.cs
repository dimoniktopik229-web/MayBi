using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// Author media stays remote and is never included in the installer or diagnostic captures.
internal static class WindhawkAuthorPreview
{
    private static readonly HttpClient client=new(new HttpClientHandler{AllowAutoRedirect=false})
    {Timeout=TimeSpan.FromSeconds(15)};

    internal static FrameworkElement Create(WindhawkCatalogEntry entry,bool diagnostics,FrameworkElement? meanwhile=null)=>new Surface(entry,diagnostics,meanwhile);

    private sealed class Surface : Border
    {
        private readonly WindhawkCatalogEntry entry;
        private readonly bool diagnostics;
        private readonly Image image=new(){Stretch=Stretch.Uniform,MaxHeight=240};
        private readonly TextBlock status=UI.Caption("Loading author preview…",12,SettingsTheme.Quiet);
        private readonly DispatcherTimer timer;
        private CancellationTokenSource? request;
        private WallpaperPreviewFrames? frames;
        private int frame;
        private bool attempted;
        private readonly FrameworkElement? meanwhile;
        private readonly UIElement heading;

        internal Surface(WindhawkCatalogEntry entry,bool diagnostics,FrameworkElement? meanwhile)
        {
            this.meanwhile=meanwhile;
            this.entry=entry;this.diagnostics=diagnostics;
            BorderBrush=SettingsTheme.Line;BorderThickness=new(1);CornerRadius=new(12);Padding=new(12);
            Background=SettingsTheme.Card;
            AutomationProperties.SetAutomationId(this,"windhawk-author-preview:"+entry.ModId);
            AutomationProperties.SetName(this,Localization.Text("Author preview")+": "+entry.Title);
            var body=new StackPanel();
            // A drawing of our own is not the author's picture and is not called one.
            var title=UI.Caption("Author preview",12,SettingsTheme.Bone);if(meanwhile!=null)title.Visibility=Visibility.Collapsed;
            heading=title;body.Children.Add(title);
            var stage=new Grid{MinHeight=120,MaxHeight=meanwhile==null?240:340,Margin=new(0,10,0,10)};
            if(meanwhile!=null)stage.Children.Add(meanwhile);stage.Children.Add(image);stage.Children.Add(status);body.Children.Add(stage);
            status.HorizontalAlignment=HorizontalAlignment.Center;status.VerticalAlignment=VerticalAlignment.Center;
            body.Children.Add(UI.Text(Localization.Text("Author: {author}").Replace("{author}",entry.Author,StringComparison.Ordinal),11,SettingsTheme.Quiet));
            var links=new WrapPanel{Margin=new(0,8,0,0)};
            AddLink(links,"Open author page",entry.PageUrl);
            AddLink(links,"Open original preview",entry.PreviewUrl);
            body.Children.Add(links);Child=body;
            timer=new DispatcherTimer(DispatcherPriority.Background,Dispatcher);
            timer.Tick+=(_,_)=>
            {
                if(frames==null||!IsLoaded||!IsVisible){timer.Stop();return;}
                frame=(frame+1)%frames.Frames.Length;image.Source=frames.Frames[frame];timer.Interval=frames.Delays[frame];
            };
            Loaded+=(_,_)=>Start();
            IsVisibleChanged+=(_,_)=>{if(IsVisible)Start();else Stop();};
            Unloaded+=(_,_)=>Stop();
            if(diagnostics)SetStatus("Author preview is skipped in diagnostics.");
        }

        private void AddLink(Panel parent,string caption,string url)
        {
            var button=UI.CaptionButton(caption,()=>
            {
                if(diagnostics||!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!=Uri.UriSchemeHttps)return;
                try{Process.Start(new ProcessStartInfo(uri.AbsoluteUri){UseShellExecute=true});}
                catch(Exception){SetStatus("Author preview unavailable. Open the source to view it.");}
            });
            button.IsEnabled=!diagnostics;button.Margin=new(0,0,8,4);parent.Children.Add(button);
        }

        private async void Start()
        {
            if(diagnostics||!IsLoaded||!IsVisible||request!=null||attempted)return;
            attempted=true;
            var loading=new CancellationTokenSource(TimeSpan.FromSeconds(20));request=loading;
            try
            {
                SetStatus("Loading author preview…");
                var bytes=await DownloadAsync(entry.PreviewUrl,loading.Token);
                bool animate=entry.Animated&&Motion.Enabled&&SystemParameters.ClientAreaAnimation;
                var decoded=await Task.Run(()=>WallpaperPreviewFrames.Decode(bytes,loading.Token,animate),loading.Token);
                if(loading.IsCancellationRequested||!ReferenceEquals(request,loading)||!IsLoaded||!IsVisible)return;
                frames=decoded;frame=0;image.Source=decoded.Frames[0];status.Visibility=Visibility.Collapsed;
                if(meanwhile!=null){meanwhile.Visibility=Visibility.Collapsed;heading.Visibility=Visibility.Visible;}
                if(animate&&decoded.Frames.Length>1){timer.Interval=decoded.Delays[0];timer.Start();}
            }
            catch(OperationCanceledException)
            {
                if(ReferenceEquals(request,loading)&&IsLoaded&&IsVisible)SetStatus("Author preview unavailable. Open the source to view it.");
            }
            catch(Exception)
            {
                if(ReferenceEquals(request,loading))SetStatus("Author preview unavailable. Open the source to view it.");
            }
            finally
            {
                if(ReferenceEquals(request,loading))request=null;
                loading.Dispose();
            }
        }

        // A drawn stand-in says enough by itself; the reason stays available to a screen reader.
        private void SetStatus(string caption){status.Text=Localization.Text(caption);status.Visibility=meanwhile==null?Visibility.Visible:Visibility.Collapsed;AutomationProperties.SetHelpText(this,status.Text);}

        private void Stop()
        {
            var loading=request;request=null;loading?.Cancel();
            timer.Stop();frames=null;image.Source=null;attempted=false;
        }

        protected override AutomationPeer OnCreateAutomationPeer()=>new PreviewPeer(this);
        private sealed class PreviewPeer(Surface owner):FrameworkElementAutomationPeer(owner)
        {
            protected override string GetClassNameCore()=>"WindhawkAuthorPreview";
            protected override AutomationControlType GetAutomationControlTypeCore()=>AutomationControlType.Group;
        }
    }

    private static async Task<byte[]> DownloadAsync(string url,CancellationToken token)
    {
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!=Uri.UriSchemeHttps||
            (uri.Host!="raw.githubusercontent.com"&&uri.Host!="i.imgur.com"))
            throw new InvalidDataException("Unsupported author preview URL.");
        using var response=await client.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,token);
        response.EnsureSuccessStatusCode();
        var type=response.Content.Headers.ContentType?.MediaType;
        if(type!="image/png"&&type!="image/gif")throw new InvalidDataException("Unsupported author preview type.");
        if(response.Content.Headers.ContentLength>WallpaperPreviewFrames.MaximumBytes)
            throw new InvalidDataException("Author preview exceeded its size limit.");
        using var stream=await response.Content.ReadAsStreamAsync(token);
        using var output=new MemoryStream();var buffer=new byte[64*1024];
        while(true)
        {
            int read=await stream.ReadAsync(buffer,token);if(read==0)break;
            if(output.Length+read>WallpaperPreviewFrames.MaximumBytes)throw new InvalidDataException("Author preview exceeded its size limit.");
            output.Write(buffer,0,read);
        }
        return output.ToArray();
    }
}
