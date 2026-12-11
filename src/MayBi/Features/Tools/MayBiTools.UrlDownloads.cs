using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace MayBi;

internal sealed partial class MayBiTools
{
    private void UrlDownloadChanged(UrlDownloadSnapshot snapshot)
    {
        if(IsDisposed)return;
        App.Dispatcher.BeginInvoke(()=>
        {
            if(IsDisposed)return;
            App.Progress?.UpdateMayBi(snapshot);
            if(snapshot.State=="completed"&&snapshot.Path is {} path)
            {
                DownloadHistory.Add(new[]{path},DateTimeOffset.UtcNow);RecordLocalActivity("download-arrived");
                App.PostNotice(new("downloads",Localization.Text("Download ready"),Localization.Text("MayBi download"),new[]{path}));
            }
            if(snapshot.State is "connecting" or "downloading")PublishActivity("maybi-url-download",Localization.Text("MayBi URL download"),"download",snapshot.Progress is double progress?$"{progress*100:0}%":SystemMonitor.Bytes(snapshot.Received),snapshot.Name,()=>OpenPage("tools-downloads"),UrlDownloads.Cancel,snapshot.Progress);
            else RemoveActivity("maybi-url-download");
        });
    }
    private FrameworkElement UrlDownloadControls(ToolPageNavigation? navigation)
    {
        var body=new StackPanel();body.Children.Add(DesktopCaption("Download a URL with MayBi",15));
        body.Children.Add(DesktopCaption("Only downloads started here show progress, average speed and remaining time. HTTP(S), up to 512 MiB. Files are never opened automatically.",11,true));
        var url=UI.Input("Download URL","");url.MaxLength=4096;body.Children.Add(url);
        string folder=Path.Combine(App.Store.DirectoryPath,"downloads");var destination=UI.Text(folder,11,MayFinderAppearance.Muted);destination.TextWrapping=TextWrapping.Wrap;
        var chooseFolder=DesktopButton("Choose download folder…",()=>
        {
            using var lease=navigation?.SuspendForPicker();var picker=new Microsoft.Win32.OpenFolderDialog{Title=Localization.Text("Choose download folder"),InitialDirectory=Directory.Exists(folder)?folder:App.Store.DirectoryPath};
            if(picker.ShowDialog()!=true||navigation?.IsCurrent==false)return;folder=picker.FolderName;destination.Text=folder;
        });body.Children.Add(SecondaryRow(navigation!=null,destination,chooseFolder));
        var status=DesktopCaption("Ready for an explicit URL download",11,true);body.Children.Add(status);
        var details=UI.Text("",11,MayFinderAppearance.Muted);body.Children.Add(details);
        var progressBar=new ProgressBar{Minimum=0,Maximum=1,Height=5,Margin=new(0,7,0,7)};body.Children.Add(progressBar);
        string inputError="";url.TextChanged+=(_,_)=>inputError="";
        var cancel=DesktopButton("Cancel URL download",UrlDownloads.Cancel);
        var open=DesktopButton("Show downloaded file",()=>{if(UrlDownloads.Snapshot.Path is {} path)OrganizationOpen(path,true);});
        Button? start=null;start=DesktopButton("Start URL download",()=>
        {
            try{inputError="";_=UrlDownloads.StartAsync(url.Text,folder);Update();}
            catch(Exception ex)when(ex is ArgumentException or InvalidOperationException or ObjectDisposedException or NotSupportedException or PathTooLongException or System.Security.SecurityException){inputError=ex is ObjectDisposedException?Localization.Text("Downloads are unavailable right now."):Localization.Text(ex.Message);status.Text=inputError;}
        });body.Children.Add(SecondaryRow(navigation!=null,3,108,start,cancel,open));
        void Update()
        {
            var value=UrlDownloads.Snapshot;start!.IsEnabled=!UrlDownloads.Running;cancel.IsEnabled=UrlDownloads.Running;open.IsEnabled=value.State=="completed"&&value.Path!=null;
            progressBar.IsIndeterminate=UrlDownloads.Running&&!value.Progress.HasValue;progressBar.Value=value.Progress??0;
            status.Text=inputError.Length>0?inputError:Localization.Text(value.State switch{"connecting"=>"Connecting…","downloading"=>"Downloading with MayBi","completed"=>"MayBi download completed","cancelled"=>"MayBi download cancelled","failed"=>value.Error,_=>"Ready for an explicit URL download"});
            string size=value.Total.HasValue?SystemMonitor.Bytes(value.Received)+" / "+SystemMonitor.Bytes(value.Total.Value):SystemMonitor.Bytes(value.Received)+" · "+Localization.Text("Total size unknown");
            string speed=value.BytesPerSecond>0?SystemMonitor.Bytes(value.BytesPerSecond)+"/s":Localization.Text("Measuring speed…");
            string eta=value.SecondsRemaining is double remaining?Localization.Format("Remaining: {0:0} s",remaining):Localization.Text("Remaining time unavailable");
            details.Text=value.State=="idle"?"":value.Name+"\n"+(value.Progress is double fraction?$"{fraction*100:0}% · ":"")+size+"\n"+speed+" · "+eta;
        }
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};timer.Tick+=(_,_)=>Update();body.Loaded+=(_,_)=>{Update();timer.Start();};body.Unloaded+=(_,_)=>timer.Stop();Update();return DesktopCard(body);
    }
}
