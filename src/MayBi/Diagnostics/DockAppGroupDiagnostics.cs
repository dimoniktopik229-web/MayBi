using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class DockAppGroupDiagnostics
{
    // The caller owns the report. This fixture never starts a process, opens
    // the installed-app picker, or reads any real catalog or personal files.
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("App group fixtures require isolated diagnostics.");
        Directory.CreateDirectory(directory);
        var settings=app.Settings;
        var oldPins=settings.MayDockPins;var oldApps=settings.MayDockLibraryApps;var oldCatalog=settings.MayDockLibraryCatalog;
        var oldIcons=settings.MayDockCustomIcons;var oldNames=settings.MayDockCustomNames;
        var groups=settings.MayDockAppGroups;bool hover=settings.MayDockFolderHoverPreview,dockEnabled=settings.MayDockEnabled,stageEnabled=settings.MayStageEnabled;
        string dockVisibility=settings.MayDockVisibility;
        Window? editorWindow=null,artworkWindow=null;
        try
        {
            var apps=Enumerable.Range(1,6).Select(i=>new Shortcut{Name=$"Synthetic application {i}",Target=$@"C:\Fixture\GroupApplication{i}.exe"}).ToList();
            settings.MayDockPins=apps.Take(2).ToList();settings.MayDockLibraryApps=apps.Skip(2).Take(2).ToList();settings.MayDockLibraryCatalog=apps;
            settings.MayDockCustomNames=new(StringComparer.OrdinalIgnoreCase);settings.MayDockCustomIcons=new(StringComparer.OrdinalIgnoreCase);
            for(int i=0;i<apps.Count;i++)
            {
                var visual=new DrawingVisual();
                using(var drawing=visual.RenderOpen())
                {
                    var color=Color.FromRgb((byte)(60+i*24),(byte)(190-i*17),(byte)(120+i*18));
                    drawing.DrawRoundedRectangle(new SolidColorBrush(color),null,new Rect(8,8,80,80),18,18);
                    drawing.DrawRectangle(Brushes.White,null,new Rect(27,28,14,40));drawing.DrawRectangle(Brushes.White,null,new Rect(48,28,20,12));
                }
                var image=new RenderTargetBitmap(96,96,96,96,PixelFormats.Pbgra32);image.Render(visual);image.Freeze();
                settings.MayDockCustomIcons[DockPinPolicy.Identity(apps[i])]=DockPersonalization.SaveIcon(directory,image);
            }
            var draft=new MayDockAppGroup{Name="Synthetic work folder",Kind=MayDockAppGroupKind.Folder,Items=apps.Take(4).Select(DockAppGroupPolicy.Copy).ToList()};
            var owner=new Window();
            var editor=new MayDockAppGroupEditor(app,owner,draft);editorWindow=editor.DiagnosticWindow;editorWindow.ShowActivated=false;editorWindow.Show();
            await Task.Delay(500);
            check("Group editor renders four synthetic member apps with their actual supplied icons",editor.DiagnosticMemberCount==4&&Images(editorWindow.Content as DependencyObject)>=4);
            StartVisualDiagnostics.Save(editorWindow,Path.Combine(directory,"group-editor.png"));editorWindow.Hide();

            var row=new StackPanel{Margin=new(24),HorizontalAlignment=HorizontalAlignment.Center};
            var artwork=DockAppGroupArtwork.Create(app,draft,112);row.Children.Add(artwork);row.Children.Add(UI.Text(draft.Name,15,MayFinderAppearance.Ink));
            artworkWindow=new Window{Title="MayBi synthetic group artwork",Width=320,Height=220,ShowActivated=false,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=MayFinderAppearance.Surface,Content=row};
            artworkWindow.Show();await Task.Delay(350);
            check("Group tile preserves all four synthetic app icons instead of a fake launch shortcut",Images(artwork)==4&&!DockPinPolicy.Valid(new(){Name=draft.Name,Target=DockAppGroupPolicy.Identity(draft)}));
            StartVisualDiagnostics.Save(artworkWindow,Path.Combine(directory,"group-artwork.png"));
            settings.MayDockAppGroups=[draft];settings.MayDockFolderHoverPreview=true;settings.MayDockEnabled=true;settings.MayStageEnabled=false;settings.MayDockVisibility="Always";
            using var fixture=new MayDockCoordinator(app,fixture:true);
            fixture.SetFixture([]);await Task.Delay(160);
            var groupButton=fixture.Dock is {} dock?Diagnostics.Descendants(dock).OfType<Button>().FirstOrDefault(b=>UI.Identity(b)==draft.Name):null;
            if(groupButton?.ToolTip is ToolTip preview)
            {
                preview.IsOpen=true;await Task.Delay(220);
                var content=preview.Content as DependencyObject;
                var members=content==null?[]:Diagnostics.Descendants(content).OfType<TextBlock>().Select(t=>t.Text).ToArray();
                check("Dock app folder hover shows its actual ordered member names and supplied icons",preview.IsOpen&&draft.Items.Select(item=>item.Name).SequenceEqual(members.Where(name=>name.StartsWith("Synthetic application ",StringComparison.Ordinal)))&&Images(content)==4);
                settings.MayDockFolderHoverPreview=false;app.ChangeSettings();await Task.Delay(60);
                bool cleared=!preview.IsOpen&&preview.Content is string;
                preview.IsOpen=true;await Task.Delay(160);
                check("Disabling folder hover leaves only the normal folder tooltip",cleared&&preview.IsOpen&&preview.Content is string summary&&summary.StartsWith(draft.Name,StringComparison.Ordinal));
                preview.IsOpen=false;
            }
            else check("Dock app folder has a non-interactive hover preview",false);
            check("Rendering the group editor does not mutate its saved source apps",settings.MayDockPins.Count==2&&settings.MayDockLibraryApps.Count==2&&draft.Items.Count==4);
        }
        finally
        {
            editorWindow?.Close();artworkWindow?.Close();
            settings.MayDockPins=oldPins;settings.MayDockLibraryApps=oldApps;settings.MayDockLibraryCatalog=oldCatalog;settings.MayDockCustomIcons=oldIcons;settings.MayDockCustomNames=oldNames;
            settings.MayDockAppGroups=groups;settings.MayDockFolderHoverPreview=hover;settings.MayDockEnabled=dockEnabled;settings.MayStageEnabled=stageEnabled;settings.MayDockVisibility=dockVisibility;
        }
    }
    private static int Images(DependencyObject? root)
    {
        if(root==null)return 0;
        int total=root is Image{Source:not null}?1:0;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)total+=Images(VisualTreeHelper.GetChild(root,i));
        return total;
    }
}
