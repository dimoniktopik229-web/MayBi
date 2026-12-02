using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal static class ModeFeaturesDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Mode feature screenshots require isolated diagnostics.");
        Directory.CreateDirectory(directory);var s=app.Settings;
        s.LocalModeRules.Add(new(){Name="Synthetic evening rule",ForegroundPath=@"C:\Synthetic\Player.exe",StartTime="20:00",EndTime="23:00",Target="Rest"});
        s.LocalAudioProfiles.Add(new(){Name="Synthetic audio",OutputName="Synthetic speakers",Apps=[new(){Path=@"C:\Synthetic\Player.exe",Volume=.35}]});
        s.PetBodyColor="#687B83";s.PetEditorHat=true;s.PetEditorMood="Happy";s.NormalizeModeFeatures();
        var host=new ContentControl{Width=360};var window=new Window{Title="MayBi synthetic mode features",Width=400,Height=640,Content=UI.Scroll(host),ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterScreen};
        window.Show();
        try
        {
            foreach(var entry in MayBiTools.ModeFeatureEntries)
            {
                var page=app.Tools.ModeFeaturesPage(entry.Id);host.Content=page;MayBiTools.ApplyInlineAppearance(page!);await Task.Delay(50);window.UpdateLayout();
                check("Mode feature page renders at compact island width: "+entry.Id,page!=null&&page.ActualWidth>0&&double.IsFinite(page.DesiredSize.Height));
                StartVisualDiagnostics.Save(window,Path.Combine(directory,entry.Id+".png"));
            }
            check("Synthetic mode diagnostics do not enable production rules or video hiding",!s.LocalRulesEnabled&&!s.VideoModeEnabled);
        }
        finally{window.Close();}
    }
}
