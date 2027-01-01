using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace MayBi;

// Draws the whole application library (Mine, All, a search, the list and the
// layout panel) to diagnostics\library-look, to compare it with its mockup.
internal static class LibraryLookDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        string folder=Path.Combine(directory,"library-look");Directory.CreateDirectory(folder);
        var s=app.Settings;s.UiLanguage="ru";s.ReduceMotion=true;s.MayDockEnabled=s.MayDockLibraryEnabled=true;s.MayStageEnabled=false;s.MayDockVisibility="Always";s.MayDockEdge="Bottom";
        s.MayDockLibraryInitialized=s.MayDockLibraryPersonalInitialized=true;s.MayDockLibraryView="Grid";
        s.MayDockLibraryIconSize=69;s.MayDockLibraryAllIconSize=74;
        s.MayDockLibraryHorizontalSpacing=s.MayDockLibraryAllHorizontalSpacing=88;s.MayDockLibraryVerticalSpacing=s.MayDockLibraryAllVerticalSpacing=28;
        string[] names=["Discord","Steam","Firefox","Проводник","Блокнот","Калькулятор","Cyberpunk 2077","The Sims 4","OBS Studio","Терминал","Paint","Windows PowerShell"];
        s.MayDockLibraryCatalog=Enumerable.Range(0,120).Select(i=>new Shortcut{Name=i<names.Length?names[i]:$"Приложение {i+1}",Target=$@"C:\Fixture\Look{i:000}.exe"}).ToList();
        s.MayDockCustomIcons=new(StringComparer.OrdinalIgnoreCase);
        for(int i=0;i<s.MayDockLibraryCatalog.Count;i++)s.MayDockCustomIcons[DockPinPolicy.Identity(s.MayDockLibraryCatalog[i])]=DockPersonalization.SaveIcon(directory,DockCardsDiagnostics.Icon(i%6));
        s.MayDockLibraryApps=s.MayDockLibraryCatalog.Take(5).ToList();s.MayDockPins=s.MayDockLibraryCatalog.Take(4).ToList();
        Localization.Configure(s);app.ChangeSettings();Motion.Configure(s);
        using var coordinator=new MayDockCoordinator(app,fixture:true);coordinator.SetFixture([]);await Task.Delay(600);
        async Task Shot(string name,bool all,string label,Action<MayDockLibraryWindow>? change=null)
        {
            s.MayDockLibraryMode=all?"All":"Mine";s.MayDockLibraryLabelMode=label;
            coordinator.OpenLibrary();var window=coordinator.Library??throw new InvalidOperationException("The library did not open.");
            await Task.Delay(700);change?.Invoke(window);await Task.Delay(700);window.UpdateLayout();
            StartVisualDiagnostics.Save((FrameworkElement)window.Content,Path.Combine(folder,name+".png"));
            check($"Library look {name}: {window.ActualWidth:0}x{window.ActualHeight:0}, {window.VisibleAppCount} apps on the page, {window.PageCount} pages",window.VisibleAppCount>0);
            window.Close();await Task.Delay(200);
        }
        await Shot("mine",false,"Hover");
        await Shot("all",true,"Hover");
        await Shot("all-names",true,"Always");
        await Shot("search",true,"Always",w=>w.DiagnosticSearch("о"));
        await Shot("layout",true,"Always",w=>w.DiagnosticSettings());
        s.MayDockLibraryView="List";await Shot("list",true,"Always");
    }
}
