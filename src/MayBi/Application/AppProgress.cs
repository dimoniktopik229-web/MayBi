using System;

namespace MayBi;

// Running transfers (Steam, browser, Explorer copies, MayBi URL downloads) for the island.
public partial class App
{
    internal ProgressActivities? Progress {get;private set;}
    private void InitializeProgress()
    {
        Progress=new(Dispatcher);
        Progress.Changed+=()=>overlay?.RefreshProgress();
        Progress.Completed+=ProgressCompleted;
        Progress.FileArrived+=path=>Tools?.AddDownload("Browser",path);
        SettingsChanged+=ConfigureProgress;ConfigureProgress();
    }
    private void ConfigureProgress()
    {
        if(Progress==null)return;
        if(diagnosticMode){Progress.Configure(false,false,false,"",false);return;}
        string folder="";
        if(Settings.ProgressBrowser)try{folder=DownloadsLocation.KnownFolder();}catch(Exception ex)when(ex is System.IO.IOException or System.Runtime.InteropServices.COMException or ArgumentException){folder="";}
        Progress.Eco=Settings.EcoMode;
        Progress.Configure(Settings.ProgressSteam,Settings.ProgressBrowser&&System.IO.Directory.Exists(folder),Settings.ProgressCopy,folder,GameForegroundPaused);
    }
    private void ProgressCompleted(ProgressOperation operation)
    {
        if(operation.Source==ProgressSource.Steam)Tools?.AddDownload("Steam",operation.Name,operation.Total??operation.Done,"");
        string title=operation.Source switch
        {
            ProgressSource.Steam=>operation.Verb=="Installing"?"Game installed":"Game downloaded",
            ProgressSource.Copy=>operation.Verb switch{"Moving"=>"Files moved","Deleting"=>"Files deleted",_=>"Files copied"},
            _=>"Download ready"
        };
        string detail=operation.Source==ProgressSource.Steam?"Steam · "+operation.Name:operation.Name;
        PostNotice(new("downloads",Localization.Text(title),detail,null,operation.Source==ProgressSource.Steam?"Steam":null));
    }
}
