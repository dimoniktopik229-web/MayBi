using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Every page of setup as in the approved mockups mk42-inst, mk56-inst and mk57-inst. Nothing is installed by the pictures.
// profile: --diagnostics <dir> --isolated-diagnostics --setup-look-only
internal static class SetupLookDiagnostics
{
    internal static async Task Run(string directory,Action<string,bool> check)
    {
        var back=UI.Brush("#2A2624");
        async Task Picture(string name,InstallerWindow.State state)
        {
            state.Language=Localization.Language;if(state.Folder.Length==0)state.Folder=@"C:\Program Files\MayBi";
            var window=InstallerWindow.Create(state);window.ShowActivated=false;window.WindowStartupLocation=WindowStartupLocation.Manual;window.Left=window.Top=10;window.Show();await Task.Delay(1100);
            try
            {
                var pane=(FrameworkElement)((Grid)window.Content).Children[1];
                foreach(var button in Diagnostics.Descendants(window).OfType<Button>().Where(button=>button.IsVisible))
                    check("Setup "+name+": \""+UI.Identity(button)+"\" is inside the window",pane.TransformToAncestor(window).TransformBounds(new Rect(pane.RenderSize)).Contains(button.TransformToAncestor(window).TransformBounds(new Rect(button.RenderSize))));
                foreach(var row in Diagnostics.Descendants(window).OfType<CheckBox>().Where(row=>row.IsVisible))
                {bool on=row.IsChecked==true;row.IsChecked=!on;string component=InstallPrerequisites.All.FirstOrDefault(item=>InstallPrerequisites.Name(item)==UI.Identity(row))??"";check("Setup "+name+": the switch \""+UI.Identity(row)+"\" changes the choice",component.Length>0?state.Chosen.Contains(component)!=on:state.Startup!=on);row.IsChecked=on;}
                await Task.Delay(60);StartVisualDiagnostics.Save(window,Path.Combine(directory,"setup-"+(Localization.Language=="en"?"":Localization.Language+"-")+name+".png"),2,back);
            }
            finally{window.Close();}
        }
        InstallerWindow.State Missing(params string[] names){var state=new InstallerWindow.State{Page=InstallerWindow.Page.Missing,Missing=names};state.Chosen.UnionWith(names);return state;}
        // Russian is longer than English, so every page is taken in both.
        string before=Localization.Language;
        foreach(string language in new[]{"en","ru"})
        {
            Localization.Configure(new Settings{UiLanguage=language});
            await Picture("1-choose",new(){Startup=true});
            await Picture("1-error",new(){Startup=true,Error=Localization.Text("Installation failed: ")+Localization.Text("Administrator approval is needed to install in this folder. Approve the Windows prompt, or choose another folder.")});
            await Picture("2-missing",Missing(InstallPrerequisites.All));
            await Picture("2-missing-one",Missing(InstallPrerequisites.Everything));
            await Picture("3-permission",new(){Page=InstallerWindow.Page.Permission});
            for(int step=1;step<=3;step++)await Picture("4-step-"+step,new(){Page=InstallerWindow.Page.Installing,Step=step});
            await Picture("5-done",new(){Page=InstallerWindow.Page.Done,OtherCopy=false});
            await Picture("5-done-notes",new(){Page=InstallerWindow.Page.Done,OtherCopy=true,Failed=[InstallPrerequisites.WebView2]});
        }
        Localization.Configure(new Settings{UiLanguage=before});

        // On the build machine only: the real download, signature and quiet setup.
        if(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true"||!InstallPaths.IsAdministrator)return;
        check("Everything is not on the build machine before",!InstallPrerequisites.Installed(InstallPrerequisites.Everything));
        var failed=await Task.Run(()=>InstallPrerequisites.Ensure([InstallPrerequisites.Everything]));
        check("Everything is downloaded, its signature accepted, and it is installed",failed.Length==0&&InstallPrerequisites.Installed(InstallPrerequisites.Everything));
    }
}
