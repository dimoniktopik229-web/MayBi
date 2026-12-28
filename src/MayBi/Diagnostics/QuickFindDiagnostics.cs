using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Draws the Start section of the dock and the search window for comparison with the approved prototype: diagnostics\find.
internal static class QuickFindDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        string folder=Path.Combine(directory,"find");Directory.CreateDirectory(folder);var s=app.Settings;var kept=PreferenceReset.CloneOf(s);
        var backdrop=new LinearGradientBrush(Color.FromRgb(0x2E,0x46,0x5E),Color.FromRgb(0x1B,0x26,0x36),90);backdrop.Freeze();
        void Save(FrameworkElement element,string name)=>StartVisualDiagnostics.Save(element,Path.Combine(folder,name+".png"),scale:2,backdrop:backdrop);
        var find=new QuickFindWindow(app,true);
        try
        {
            s.UiLanguage="ru";s.MayDockEnabled=true;s.MayStageEnabled=false;s.MayDockVisibility="Always";s.MayDockEdge="Bottom";s.MayDockHiddenUtilities=[];s.MayDockItemOrder=[];s.StartPlace="Dock";s.StartSearchBeside=true;s.StartMenuIconStyle="WindowsWhite";s.StartSearchWeb=true;s.StartSearchApps=true;s.StartSearchEverything=true;
            s.MayDockPins=new[]{"Проводник","Музыка","Почта","Код"}.Select((name,i)=>new Shortcut{Name=name,Target=$@"C:\Fixture\Find{i}.exe"}).ToList();
            Localization.Configure(s);
            using(var coordinator=new MayDockCoordinator(app,fixture:true))
            {
                coordinator.SetFixture([]);
                foreach(string style in new[]{"Glass","Dark","Light"})
                {
                    s.MayFinderStyle=style;Accessibility.Configure(s);app.ChangeSettings();await Task.Delay(700);
                    var dock=coordinator.Dock??throw new InvalidOperationException("Synthetic MayDock failed to initialize.");dock.UpdateLayout();Save((FrameworkElement)dock.Content,"dock-"+style.ToLowerInvariant());
                    var names=Diagnostics.Descendants(dock).OfType<Button>().Select(b=>b.Tag as string).Where(id=>id!=null).ToArray();
                    check(style+": Start and the search stand first in the dock",names.Take(2).SequenceEqual(new[]{DockLayoutPolicy.Start,DockLayoutPolicy.Search}));
                    coordinator.MarkFind(true);dock.UpdateLayout();if(style=="Glass")Save((FrameworkElement)dock.Content,"dock-open");coordinator.MarkFind(false);
                    check(style+": the search knows where it stands",dock.StartAnchor(DockLayoutPolicy.Search) is {Icon.IsEmpty:false} anchor&&anchor.Icon.X>dock.StartAnchor()!.Value.Icon.X);
                }
                s.StartSearchBeside=false;app.ChangeSettings();await Task.Delay(500);
                check("Switched off, the search leaves the dock",coordinator.Dock!.StartAnchor(DockLayoutPolicy.Search) is {Icon.IsEmpty:true});
            }
            s.StartSearchBeside=true;
            DockWindow Window(int id,string name,string title)=>new(new IntPtr(id),1,$@"C:\Fixture\{name}.exe",name,title,"",false);
            DockWindow[] open=[Window(1,"Фото","Северное сияние"),Window(2,"Чат","Покажешь вечером?"),Window(3,"Музыка","Тихая волна")];
            InstalledApp[] apps=[new("Фото",@"C:\Fixture\Фото.exe"),new("Фоторедактор",@"C:\Fixture\Edit.exe"),new("Звукозапись",@"C:\Fixture\Rec.exe")];
            string[] files=[@"C:\Synthetic\Изображения\Отпуск\Фото с моря.jpg",@"C:\Synthetic\Документы\Фотоархив.pdf"];
            foreach(string style in new[]{"Glass","Dark","Light"})
            {
                string prefix=style.ToLowerInvariant()+"-";s.MayFinderStyle=style;Accessibility.Configure(s);app.ChangeSettings();
                find.Open(null,false);find.Fixture(open,apps,files,"фото","звук","тёмный");find.FixtureClips(new(){Text="Встреча с дизайнером в 15:00",Timestamp=DateTimeOffset.UtcNow.AddMinutes(-3)},new(){Text="Цвет фона #F2A07C",Timestamp=DateTimeOffset.UtcNow.AddMinutes(-20)});
                if(style=="Glass"){await Task.Delay(120);Save((FrameworkElement)find.Content,prefix+"growing");}
                await Task.Delay(900);find.UpdateLayout();Save((FrameworkElement)find.Content,prefix+"home");
                check(style+": the empty search offers the open windows",find.Shown.Count(r=>r.Kind==FindKind.Window)==3);
                double low=find.Contour.Bounds.Height;
                find.FixtureType("фото");await Task.Delay(500);find.UpdateLayout();Save((FrameworkElement)find.Content,prefix+"photo");check(style+": the first answer is marked, whatever lies under a resting pointer",find.Chosen==0);
                check(style+": an open window comes before the programs, and the window grows with its answers",find.Shown.First().Kind==FindKind.Window&&find.Shown.Any(r=>r.Kind==FindKind.File)&&find.Contour.Bounds.Height>low);
                check(style+": every answer is shown whole",Whole(find));
                foreach(var (text,name) in new[]{("звук","volume"),("яркость","brightness"),("блютуз","bluetooth"),("тёмный","dark")})
                {
                    find.FixtureType(text);await Task.Delay(450);find.UpdateLayout();check(style+": new words begin at their own first answer ("+name+")",find.Chosen==(name is "volume" or "brightness"?1:0));if(style=="Glass"||name=="volume")Save((FrameworkElement)find.Content,prefix+name);
                    check($"{style}: {text} is answered at once",find.Shown.First().Kind==FindKind.Action);
                }
                if(style=="Glass")
                {
                    find.FixtureType("встреча");await Task.Delay(450);find.UpdateLayout();Save((FrameworkElement)find.Content,prefix+"copied");check("A copied text is found",find.Shown.First().Kind==FindKind.Clip);
                    find.FixtureType("как снять окно");await Task.Delay(450);find.UpdateLayout();Save((FrameworkElement)find.Content,prefix+"question");check("A question goes to May Ai first",find.Shown.First().Kind==FindKind.Ask);
                    find.FixtureAnswer("как снять окно",null);await Task.Delay(300);find.UpdateLayout();Save((FrameworkElement)find.Content,prefix+"thinking");
                    find.FixtureAnswer("как снять окно","Нажмите Win + Shift + S и выберите «Окно». Снимок сразу появится в острове, оттуда его можно перетащить в чат или папку.");await Task.Delay(450);find.UpdateLayout();Save((FrameworkElement)find.Content,prefix+"answer");
                }
                find.FixtureType("фото",QuickFind.Files);await Task.Delay(450);find.UpdateLayout();if(style=="Glass")Save((FrameworkElement)find.Content,prefix+"files");
                check(style+": a filter leaves only its own kind",find.Shown.All(r=>r.Kind==FindKind.File)&&find.Shown.Any());
                find.FixtureType("щщщ",QuickFind.Apps);await Task.Delay(450);find.UpdateLayout();if(style=="Glass")Save((FrameworkElement)find.Content,prefix+"none");
                find.Collapse(false);await Task.Delay(350);check(style+": closed, the search leaves the desktop free",!find.IsOpen&&!find.IsVisible);
            }
        }
        finally
        {
            find.DisposeWindow();foreach(var property in typeof(Settings).GetProperties().Where(p=>p.CanRead&&p.CanWrite))property.SetValue(s,property.GetValue(kept));
            Localization.Configure(s);Accessibility.Configure(s);app.ChangeSettings();
        }
    }
    private static bool Whole(QuickFindWindow find)=>Diagnostics.Descendants(find).OfType<ScrollViewer>().All(v=>v.ScrollableHeight<1);
}
