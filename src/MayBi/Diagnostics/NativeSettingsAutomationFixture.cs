using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Explicitly opted-in UI Automation session. It publishes only the HWNDs
// created in this isolated process, so the driver never searches user windows.
internal static class NativeSettingsAutomationFixture
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!MayFinderGlass.Measure||!Array.Exists(Environment.GetCommandLineArgs(),arg=>arg=="--isolated-diagnostics"))
            throw new InvalidOperationException("UI Automation fixture requires isolated diagnostics.");
        var arguments=Environment.GetCommandLineArgs();
        bool general=Array.Exists(arguments,arg=>arg is "--settings-uia-general-tall" or "--settings-uia-general-narrow");
        bool appearance=Array.Exists(arguments,arg=>arg is "--settings-uia-appearance-tall" or "--settings-uia-appearance-narrow");
        bool ambience=Array.Exists(arguments,arg=>arg is "--settings-uia-ambience-tall" or "--settings-uia-ambience-narrow");
        bool motion=Array.Exists(arguments,arg=>arg is "--settings-uia-motion-tall" or "--settings-uia-motion-narrow");
        bool layout=Array.Exists(arguments,arg=>arg is "--settings-uia-layout-tall" or "--settings-uia-layout-narrow");
        string? desktopCategory=null;
        bool desktopNarrow=false;
        string? requestedCategory=Array.Find(arguments,arg=>arg.StartsWith("--settings-uia-category=",StringComparison.Ordinal));
        if(requestedCategory!=null)
        {
            string id=requestedCategory["--settings-uia-category=".Length..];
            if(!Array.Exists(SettingsWindow.AuditCategories,category=>category.Id==id))throw new ArgumentException("Unknown settings fixture category.");
            desktopCategory=id;
            desktopNarrow=Array.Exists(arguments,arg=>arg=="--settings-uia-narrow");
        }
        foreach(var (flag,category) in new[]{("dock","MayDock"),("stage","MayStage"),("finder","MayFinder"),("start","StartMenu")})
        {
            string prefix="--settings-uia-"+flag+"-";
            string? selected=Array.Find(arguments,arg=>arg==prefix+"tall"||arg==prefix+"narrow");
            if(selected==null)continue;
            desktopCategory=category;
            desktopNarrow=selected.EndsWith("narrow",StringComparison.Ordinal);
            break;
        }
        bool desktop=desktopCategory!=null;
        bool volume=arguments.Contains("--settings-uia-volume")&&desktopCategory is "Audio" or "WindowsIntegration";
        bool illustrated=Array.Exists(arguments,arg=>arg is "--settings-uia-illustrated-tall" or "--settings-uia-illustrated-narrow");
        app.Settings.ReduceMotion=Array.Exists(arguments,arg=>arg=="--settings-uia-reduced")||
            !general&&!illustrated&&!appearance&&!ambience&&!motion&&!layout&&!desktop&&!Array.Exists(arguments,arg=>arg=="--settings-uia-motion");
        if(general||illustrated||appearance||ambience||motion||layout||desktop)
        {
            app.Settings.SettingsShowAll=true;
            app.Settings.AccessibilityHighContrast=false;
            app.Settings.AccessibilityTextScale=Array.Exists(arguments,arg=>arg=="--settings-uia-scale-125")?1.25:1;
        }
        if(motion||layout||desktop)
        {
            app.Settings.UiLanguage="ru";
            Localization.Configure(app.Settings);
        }
        if(illustrated)
        {
            app.Settings.NotificationDelivery="Both";
            app.Settings.NotifyTimer=true;
            app.Settings.ExternalNotifications=false;
            app.Settings.EcoMode=false;
            app.Settings.InterfaceRenderMode="Automatic";
        }
        // Captures of the presets page: two sample presets in the isolated store, one per look.
        if(arguments.Contains("--settings-uia-sample-presets"))
        {
            var presets=new SettingsPresetLibrary();
            var night=SettingsPresetPolicy.Read(SettingsPresetPolicy.Capture(app.Settings))!;night.EcoMode=true;night.GameBoostEnabled=true;night.Width+=60;
            SettingsPresetPolicy.Save(presets,"Игры вечером",night,DateTime.UtcNow.AddDays(-1));
            var work=SettingsPresetPolicy.Read(SettingsPresetPolicy.Capture(app.Settings))!;work.StartBackgroundDim=70;
            SettingsPresetPolicy.Save(presets,"Работа",work,DateTime.UtcNow.AddDays(-3));
            app.Store.Save(SettingsPresetPolicy.Document,presets);
        }
        if(desktopCategory=="MayDock"&&arguments.Contains("--settings-uia-library-samples"))
            SeedLibrary(app.Settings,directory);
        // Captures for the owner: their pet and their real desktop picture.
        if(Array.Find(arguments,a=>a.StartsWith("--preview-pet=",StringComparison.Ordinal)) is {} pet)app.Settings.SelectPetCharacter(pet["--preview-pet=".Length..]);
        if(PreviewArtwork.RealWallpaperInDiagnostics)
        {
            WallpaperTint.Refresh();
            for(int wait=0;wait<40&&WallpaperTint.Image==null;wait++)await Task.Delay(100);
        }
        app.ChangeSettings();
        // Captures of the wallpaper manager: a read-only copy of the owner's real library,
        // shown through a fake desktop so nothing is applied to the real screens.
        WallpaperController? ownerWallpapers=null;
        if(desktopCategory=="Wallpapers"&&arguments.Contains("--settings-uia-owner-wallpapers"))
            ownerWallpapers=OwnerWallpapers(app);
        var settings=new SettingsWindow(app){Title="MayBi · Synthetic settings",ShowActivated=general||illustrated||appearance||ambience||motion||layout||desktop};
        if(ownerWallpapers!=null)
        {
            settings.UseWallpaperDiagnostics(ownerWallpapers);
            // The public catalog is read-only (no Steam session or key), so captures show real results.
            settings.UseWorkshopCatalogDiagnostics((SteamWorkshopBrowseOptions options,System.Threading.CancellationToken token)=>SteamWorkshopPublicCatalog.BrowseAsync(options,token),SteamWorkshopPublicCatalog.PreviewAsync);
        }
        var anchor=UI.CaptionButton("Open sample menu",()=>{});
        UI.LocalizedName(anchor,"FixtureMenuAnchor");
        anchor.Margin=new(20);
        var menu=new ContextMenu{PlacementTarget=anchor,Placement=PlacementMode.Bottom};
        var branch=new MenuItem{Header="Вид миниатюры"};
        UI.LocalizedName(branch,"FixturePreviewPlacement");
        var item=new MenuItem{Header="Два окна рядом",IsCheckable=true};
        UI.LocalizedName(item,"FixturePlacementAdjacent");
        var alternative=new MenuItem{Header="Компактная стопка",IsCheckable=true};
        UI.LocalizedName(alternative,"FixturePlacementStack");
        branch.Items.Add(item);
        branch.Items.Add(alternative);
        menu.Items.Add(branch);
        var open=new MenuItem{Header="Открыть окно"};
        menu.Items.Insert(0,open);
        anchor.ContextMenu=menu;
        anchor.Click+=(_,_)=>menu.IsOpen=true;
        menu.Opened+=(_,_)=>Publish(menu,"uia-parent-popup.txt");
        branch.SubmenuOpened+=(_,_)=>branch.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,
            () => Publish(branch.Template.FindName("PART_Popup",branch) is Popup popup?popup.Child:null,"uia-child-popup.txt"));
        var context=new Window
        {
            Title="MayBi · Synthetic context menu",Width=370,Height=180,
            Content=anchor,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.CenterScreen
        };
        try
        {
            bool home=Array.Exists(arguments,arg=>arg is "--settings-uia-home-tall" or "--settings-uia-home-narrow");
            settings.Show();
            if(home||general||illustrated||appearance||ambience||motion||layout||desktop)
            {
                bool narrow=desktopNarrow||Array.Exists(arguments,arg=>arg is "--settings-uia-home-narrow" or "--settings-uia-general-narrow" or "--settings-uia-illustrated-narrow" or "--settings-uia-appearance-narrow" or "--settings-uia-ambience-narrow" or "--settings-uia-motion-narrow" or "--settings-uia-layout-narrow");
                var hwnd=new WindowInteropHelper(settings).Handle;
                var screen=System.Windows.Forms.Screen.FromHandle(hwnd);
                double scale=Native.Scale(screen);
                var work=screen.WorkingArea;
                settings.Width=Math.Min(narrow?760:1230,work.Width/scale-24);
                settings.Height=Math.Min(narrow?820:home?1297:900,work.Height/scale-24);
                settings.Left=(work.Left+(work.Width-settings.Width*scale)/2)/scale;
                settings.Top=(work.Top+(work.Height-settings.Height*scale)/2)/scale;
            }
            Diagnostics.NavigateSettings(settings,desktopCategory??(motion?"Motion":layout?"Layout":ambience?"Ambience":appearance?"Appearance":illustrated?"Notifications":general?"Application":home?"Home":"MayStage"));
            if(volume)
            {
                settings.OpenSettingsSearchResult(desktopCategory=="Audio"
                    ? new("Volume indicator style","Audio","Live feedback","Volume indicator style","")
                    : new("Volume keys","Audio","Live feedback","Use MayBi for standard volume keys",""));
                await settings.Dispatcher.InvokeAsync(settings.UpdateLayout,System.Windows.Threading.DispatcherPriority.Loaded);
            }
            if(!arguments.Contains("--settings-uia-hold"))context.Show();
            // A hands-on session shows Settings alone: the synthetic island and MayFinder windows
            // of this test copy would otherwise sit over it and swallow real clicks.
            else foreach(var other in Application.Current.Windows.OfType<Window>().Where(window=>window!=settings).ToArray())other.Hide();
            if(general||illustrated||appearance||ambience||motion||layout||desktop)settings.Activate();
            if(arguments.Contains("--settings-uia-header-matrix")&&desktopCategory!=null)
            {
                foreach(var category in SettingsWindow.AuditCategories)
                {
                    Diagnostics.NavigateSettings(settings,category.Id);
                    await settings.Dispatcher.InvokeAsync(settings.UpdateLayout,System.Windows.Threading.DispatcherPriority.Loaded);
                    var sections=Diagnostics.Descendants(settings).OfType<Expander>()
                        .Where(section=>section.IsVisible&&SettingsWindow.GetSectionHeaderHeight(section)>0)
                        .Distinct().ToArray();
                    check(category.Id+" section headers use the left arrow and common height",
                        sections.Length>0&&sections.All(section=>
                        {
                            section.ApplyTemplate();
                            if(section.Template.FindName("HeaderSite",section) is not ToggleButton header)return false;
                            header.ApplyTemplate();
                            return header.ActualHeight+1>=SettingsWindow.GetSectionHeaderHeight(section)&&
                                header.Template.FindName("Arrow",header) is FrameworkElement arrow&&
                                DockPanel.GetDock(arrow)==Dock.Left&&arrow.TranslatePoint(new Point(),header).X<35;
                        }));
                }
                Diagnostics.NavigateSettings(settings,desktopCategory);
                await settings.Dispatcher.InvokeAsync(settings.UpdateLayout,System.Windows.Threading.DispatcherPriority.Loaded);
            }
            if(arguments.Contains("--settings-uia-capture-art")&&desktopCategory is ("Controls" or "Content" or "Visibility"))
            {
                await settings.Dispatcher.InvokeAsync(settings.UpdateLayout,System.Windows.Threading.DispatcherPriority.Loaded);
                const string artPrefix="island-card-art:";
                var artwork=Diagnostics.Descendants(settings).OfType<Border>()
                    .Where(card=>AutomationProperties.GetAutomationId(card).StartsWith(artPrefix,StringComparison.Ordinal))
                    .ToArray();
                check("Every native section has a pixel-aligned rounded illustration",artwork.Length==(desktopCategory=="Visibility"?5:7)&&
                    artwork.All(card=>card.ActualWidth>0&&card.ActualHeight==card.ActualWidth&&
                        card.Background is ImageBrush {Stretch:Stretch.Uniform}&&card.UseLayoutRounding&&card.SnapsToDevicePixels&&
                        RenderOptions.GetBitmapScalingMode(card)==BitmapScalingMode.HighQuality));
                foreach(var card in artwork)
                {
                    string id=AutomationProperties.GetAutomationId(card)[artPrefix.Length..];
                    foreach(int percent in new[]{100,125,150})
                        StartVisualDiagnostics.Save(card,Path.Combine(directory,$"art-{id}-{percent}.png"),percent/100.0);
                }
            }
            var handles=new
            {
                ProcessId=Environment.ProcessId,
                Settings=new WindowInteropHelper(settings).Handle.ToInt64(),
                ContextMenu=new WindowInteropHelper(context).Handle.ToInt64(),
            };
            check("UI Automation fixture has two synthetic windows",handles.Settings!=0&&handles.ContextMenu!=0);
            File.WriteAllText(Path.Combine(directory,"uia-windows.json"),JsonSerializer.Serialize(handles));
            await WaitForDriver(directory,check);
            if(volume)
            {
                settings.UpdateLayout();
                var volumeChoices=Diagnostics.Descendants(settings).OfType<StackPanel>().FirstOrDefault(
                    panel=>AutomationProperties.GetAutomationId(panel)=="volume-indicator-choices");
                volumeChoices?.BringIntoView();
                await settings.Dispatcher.InvokeAsync(settings.UpdateLayout,System.Windows.Threading.DispatcherPriority.Loaded);
                StartVisualDiagnostics.Save(settings,Path.Combine(directory,"volume-settings.png"));
                File.WriteAllText(Path.Combine(directory,"volume-settings-applied.json"),JsonSerializer.Serialize(new
                {
                    app.Settings.VolumeIndicatorStyle, app.Settings.ReplaceSystemVolumeKeys, app.SettingsSaveSucceeded,
                    Category=Diagnostics.CurrentSettingsCategory(settings)
                }));
            }
        }
        finally
        {
            menu.IsOpen=false;
            context.Close();
            settings.Close();
        }
        void Publish(System.Windows.Media.Visual? visual,string file)
        {
            if(visual!=null&&PresentationSource.FromVisual(visual) is HwndSource source)
                File.WriteAllText(Path.Combine(directory,file),source.Handle.ToInt64().ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    private static void SeedLibrary(Settings settings,string directory)
    {
        (string Id,string Name,string Glyph,string Fill)[] examples=
        [
            ("editor","Редактор","file-text","#4F6DA7"),
            ("documents","Документы","folder","#916024"),
            ("browser","Браузер","search","#347465"),
            ("music","Музыка","music","#A04D71"),
            ("calendar","Календарь","clock","#755899"),
            ("photos","Картинки","image","#337F8C"),
            ("notes","Заметки","notes","#84663F"),
            ("archive","Архив","downloads","#5F6878"),
            ("tools","Инструменты","nav-settings","#81544E"),
            ("weather","Погода","weather","#4D659D"),
        ];
        settings.MayDockLibraryPersonalInitialized=true;
        settings.MayDockLibraryMode="Mine";
        settings.MayDockLibraryCatalog=examples.Select(example=>
        {
            var shortcut=new Shortcut
            {
                Name=example.Name,Target=Path.Combine(directory,"synthetic-apps",example.Id+".exe")
            };
            var icon=new Border
            {
                Width=64,Height=64,Background=UI.Brush(example.Fill),CornerRadius=new(14),
                Child=Icons.Create(example.Glyph,32,Brushes.White)
            };
            icon.Measure(new(64,64));
            icon.Arrange(new(0,0,64,64));
            var bitmap=new RenderTargetBitmap(64,64,96,96,PixelFormats.Pbgra32);
            bitmap.Render(icon);
            settings.MayDockCustomIcons[DockPinPolicy.Identity(shortcut)]=DockPersonalization.SaveIcon(directory,bitmap);
            return shortcut;
        }).ToList();
        settings.MayDockLibraryApps=settings.MayDockLibraryCatalog.Take(8).ToList();
    }

    internal static async Task RunLibrary(App app,string directory,Action<string,bool> check)
    {
        if(!MayFinderGlass.Measure||!Array.Exists(Environment.GetCommandLineArgs(),arg=>arg=="--isolated-diagnostics"))
            throw new InvalidOperationException("UI Automation fixture requires isolated diagnostics.");
        app.Settings.ReduceMotion=true;
        app.ChangeSettings();
        using var coordinator=new MayDockCoordinator(app,fixture:true,headless:true);
        var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];
        var library=new MayDockLibraryWindow(coordinator,app,screen.DeviceName){Title="MayBi · Synthetic widget catalogue"};
        try
        {
            library.Show();
            library.Present();
            if(!Array.Exists(Environment.GetCommandLineArgs(),arg=>arg=="--library-home"))library.DiagnosticOpenWidgetPicker();
            long handle=new WindowInteropHelper(library).Handle.ToInt64();
            check("UI Automation fixture has a synthetic Library window",handle!=0);
            File.WriteAllText(Path.Combine(directory,"uia-windows.json"),JsonSerializer.Serialize(new{ProcessId=Environment.ProcessId,Library=handle}));
            await WaitForDriver(directory,check);
        }
        finally{library.Close();}
    }

    internal static async Task WaitForDriver(string directory,Action<string,bool> check)
    {
        var elapsed=Stopwatch.StartNew();
        var done=Path.Combine(directory,"uia-finished");
        // --settings-uia-hold keeps a hands-on session open until its Settings window is closed.
        bool hold=Environment.GetCommandLineArgs().Contains("--settings-uia-hold");
        bool Open()=>System.Windows.Application.Current.Windows.OfType<SettingsWindow>().Any(window=>window.IsVisible);
        while(!File.Exists(done)&&(hold?Open():elapsed.Elapsed<TimeSpan.FromMinutes(3)))await Task.Delay(180);
        check("UI Automation fixture received completion",File.Exists(done));
    }
    private static WallpaperController OwnerWallpapers(App app)
    {
        string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MayBi","settings.json");
        if(File.Exists(path))
        {
            using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            var owner=JsonSerializer.Deserialize<Settings>(stream);
            if(owner!=null)
            {
                app.Settings.WallpaperLibrary=owner.WallpaperLibrary;
                app.Settings.WallpaperAssignments=owner.WallpaperAssignments;
                app.Settings.WallpaperProfiles=owner.WallpaperProfiles;
                app.Settings.WallpaperShowTypeBadges=owner.WallpaperShowTypeBadges;
                // The scene renderer finds its assets beside the installed engine.
                app.Settings.WallpaperEnginePath=owner.WallpaperEnginePath;
            }
        }
        app.Settings.WallpaperEnabled=false;
        var desktop=new WallpaperTests.FakeDesktop();
        var screens=System.Windows.Forms.Screen.AllScreens;
        for(int i=0;i<Math.Min(screens.Length,desktop.Displays.Length);i++)
            desktop.Displays[i]=desktop.Displays[i] with {Name=(screens[i].Primary?"Основной":"Экран "+(i+1))+" · "+screens[i].Bounds.Width+" × "+screens[i].Bounds.Height,
                Bounds=new(screens[i].Bounds.X,screens[i].Bounds.Y,screens[i].Bounds.Width,screens[i].Bounds.Height),Primary=screens[i].Primary};
        desktop.Visible=Math.Min(screens.Length,desktop.Displays.Length);
        return new WallpaperController(app.Settings,app.Store.Log,desktop,new WallpaperEngineClient(_=>{},_=>false));
    }
}
