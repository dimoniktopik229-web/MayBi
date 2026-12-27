using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Page 14 on a made-up library: every tab, the filters, putting wallpapers on screens and on the lock screen,
// the Workshop with ready answers, then discard, apply and undo. No real wallpaper, Steam or network is touched.
internal sealed class WallpaperPageScenario:IDisposable
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    private readonly WallpaperTests.FakeDesktop desktop=new();
    private readonly WallpaperController manager;
    private readonly List<SteamWorkshopBrowseOptions> asked=[];
    private readonly List<WallpaperLockScreenSource> locked=[];
    private readonly byte[][] covers;

    internal WallpaperPageScenario(App app,SettingsWindow window,string directory)
    {
        string folder=Path.Combine(directory,"wallpaper-library");Directory.CreateDirectory(folder);
        var names=new[]{"Гора на закате","Озеро после заката","Ночной хребет","Каменный берег","Фьорд","Млечный путь","Лесная тропа","Поле на закате","Осенние холмы","Весенний берег","Туманное утро","Зимняя бухта"};
        covers=names.Select((_,index)=>Landscape(index)).ToArray();
        var library=new List<WallpaperEntry>();
        for(int i=0;i<names.Length;i++)
        {
            string cover=Path.Combine(folder,$"view-{i}.png");File.WriteAllBytes(cover,covers[i]);
            string own=Path.Combine(folder,"project-"+i);
            WallpaperEntry entry;
            if(i is 0 or 5)
            {
                Directory.CreateDirectory(own);File.Copy(cover,Path.Combine(own,"preview.png"),true);
                File.WriteAllText(Path.Combine(own,"scene.pkg"),"Made-up scene.");
                File.WriteAllText(Path.Combine(own,"project.json"),"{\"type\":\"scene\",\"file\":\"scene.json\",\"title\":\"Scene\",\"preview\":\"preview.png\",\"general\":{\"properties\":{\"snow\":{\"text\":\"Снег на картинке\",\"type\":\"bool\",\"value\":true,\"order\":1},\"music\":{\"text\":\"Реагировать на музыку\",\"type\":\"bool\",\"value\":false,\"order\":2},\"rain\":{\"text\":\"Дождь\",\"type\":\"bool\",\"value\":false,\"order\":3},\"birds\":{\"text\":\"Птицы\",\"type\":\"bool\",\"value\":true,\"order\":4}}}}");
                entry=WallpaperLibraryService.Import(Path.Combine(own,"project.json"));
                entry.WorkshopId=(100+i).ToString();
            }
            else if(i is 1 or 4 or 9)
            {
                string video=Path.Combine(folder,$"clip-{i}.avi");WallpaperDiagnostics.SyntheticVideo(video);
                entry=WallpaperLibraryService.Import(video);entry.PreviewPath=cover;
            }
            else entry=WallpaperLibraryService.Import(cover);
            entry.Name=names[i];entry.Favorite=i is 0 or 2 or 5;entry.AddedAt=new DateTime(2026,12,20,12,0,0,DateTimeKind.Utc).AddMinutes(-i);
            library.Add(entry);
        }
        app.Settings.WallpaperLibrary=library;
        app.Settings.WallpaperEnabled=false;
        desktop.Displays[1]=desktop.Displays[1] with {Bounds=new(1920,0,1080,1920)};
        app.Settings.WallpaperAssignments=[new(){Monitor=desktop.Displays[0].Id,EntryId=library[1].Id},new(){Monitor=desktop.Displays[1].Id,EntryId=library[3].Id}];
        app.Settings.WallpaperLockProfiles=[new(){EntryId=library[5].Id}];
        manager=new(app.Settings,app.Store.Log,desktop,new WallpaperEngineClient(_=>{},_=>false));
        app.ChangeSettings();
        window.UseWallpaperDiagnostics(manager);
        window.UseWallpaperLockScreenDiagnostics((source,_,_)=>{locked.Add(source);return Task.CompletedTask;},_=>Task.FromResult(covers[3]));
        window.UseWallpaperFrameDiagnostics((request,_)=>Task.FromResult(File.ReadAllBytes(CoverOf(app,request.Source.Path))));
        window.UseWorkshopCatalogDiagnostics((options,_)=>
        {
            asked.Add(options);options.Found?.Invoke(12480);
            return Task.FromResult<IReadOnlyList<SteamWorkshopPublicItem>>(options.Page>2?[]:Enumerable.Range(0,12).Select(i=>
                new SteamWorkshopPublicItem(i==1&&options.Page==1?"105":(options.Page*1000+i).ToString(),names[(i+2)%12],i%3==1?"Video":"Scene","Nature",new Uri($"https://images.steamusercontent.com/{(i+2)%12}.png"))
                    {Subscriptions=84_000/(i+1),FileSize=(112L-i*7)*1048576}).ToArray());
        },(uri,_)=>Task.FromResult(covers[int.Parse(Path.GetFileNameWithoutExtension(uri.AbsolutePath))]));
    }

    private static string CoverOf(App app,string path)
    {
        var entry=app.Settings.WallpaperLibrary.FirstOrDefault(e=>e.Path==path||Path.GetDirectoryName(e.Path)==Path.GetDirectoryName(path)&&e.Kind=="Engine");
        return entry is {PreviewPath.Length:>0}?entry.PreviewPath:entry?.Path??app.Settings.WallpaperLibrary[2].Path;
    }

    internal async Task Run(App app,SettingsWindow window,string directory,Action<string,bool> check)
    {
        var scroll=(ScrollViewer)typeof(SettingsWindow).GetField("settingsScroll",Hidden)!.GetValue(window)!;
        Settings Draft()=>(Settings)typeof(SettingsWindow).GetProperty("Draft",Hidden)!.GetValue(window)!;
        void Call(string method)=>typeof(SettingsWindow).GetMethod(method,Hidden)!.Invoke(window,null);
        async Task Settle(int wait=500){await Task.Delay(wait);window.UpdateLayout();}
        void Shot(string name)=>SettingsControlsAudit.Shot(window,Path.Combine(directory,"Wallpapers-"+name+".png"));
        T Part<T>(string id) where T:FrameworkElement=>SettingsWindow.SettingTree(window).OfType<T>().FirstOrDefault(part=>AutomationProperties.GetAutomationId(part)==id||UI.Identity(part)==id)
            ??throw new InvalidOperationException("The Wallpapers page has no "+id);
        void Press(Button button)=>button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        async Task Tab(string id){Press(Part<Button>("wallpaper-tab:"+id));scroll.ScrollToVerticalOffset(0);await Settle();}
        async Task Long(string name)
        {
            Shot(name);
            for(int step=1;step<=5;step++)
            {
                double next=Math.Min(scroll.ScrollableHeight,scroll.VerticalOffset+scroll.ViewportHeight*.85);
                if(next-scroll.VerticalOffset<16)break;
                scroll.ScrollToVerticalOffset(next);await Settle(250);Shot(name+"-s"+step);
            }
        }
        void Safe(string what,Func<bool> test)
        {
            bool pass=false;
            try{pass=test();}catch(Exception error){check("INFO "+what+": "+error.Message,true);}
            check("Wallpapers: "+what,pass);
        }

        var tabs=new[]{"collection","workshop","rotation","pause","lock","settings"};
        window.OpenCategory("Wallpapers");await Settle(1200);
        Safe("six tabs, one open",()=>tabs.All(id=>Part<FrameworkElement>("wallpaper-view:"+id).IsVisible==(id=="collection")));
        var library=Part<ListBox>("Wallpaper library");
        // Putting a wallpaper moves it to the front of the library, so the scene is remembered by its id.
        string scene=app.Settings.WallpaperLibrary[0].Id;
        await Long("library");
        Safe("the library shows every wallpaper",()=>library.Items.Count==12);

        // Filters: within a group any choice fits, between groups all of them must.
        var video=Part<CheckBox>("wallpaper-gallery:filters:kind:video");video.IsChecked=true;await Settle(200);
        Safe("the Video tick leaves only videos",()=>library.Items.Count==3&&library.Items.OfType<WallpaperEntry>().All(entry=>entry.Kind=="Video"));
        Press(Part<Button>("wallpaper-gallery:filters:clear"));await Settle(200);
        Safe("Clear brings the library back",()=>library.Items.Count==12&&video.IsChecked==false);

        // Putting a picture on both screens and on the lock screen.
        library.SelectedItem=app.Settings.WallpaperLibrary[6];await Settle(700);
        var screens=SettingsWindow.SettingTree(window).OfType<Button>().Where(button=>UI.Identity(button) is {} name&&(name==Localization.Format("Display {0}",1)||name==Localization.Format("Display {0}",2))).ToArray();
        Safe("one tile for each screen",()=>screens.Length==2);
        int applied=desktop.Images.Count,onLock=locked.Count;
        if(screens.Length==2){Press(screens[1]);await Settle(600);}
        Safe("a second screen is ticked beside the first",()=>SettingsWindow.SettingTree(window).OfType<Button>().Count(button=>AutomationProperties.GetItemStatus(button)==Localization.Text("On")&&UI.Identity(button)?.StartsWith(Localization.Format("Display {0}","").Trim(),StringComparison.Ordinal)==true)==2);
        Shot("both-screens");
        Press(SettingsWindow.SettingTree(window).OfType<Button>().First(button=>button.IsVisible&&button.Content as string==Localization.Text("Put¦wallpaper")));await Settle(900);
        Safe("Put sends the picture to both screens",()=>desktop.Images.Count==applied+2&&desktop.Images.TakeLast(2).Select(image=>image.Monitor).Distinct().Count()==2);
        Safe("the lock screen follows its own tick",()=>locked.Count>=onLock);
        bool same=ReferenceEquals(library,Part<ListBox>("Wallpaper library"));library=Part<ListBox>("Wallpaper library");
        library.SelectedItem=library.Items.OfType<WallpaperEntry>().First(entry=>entry.Id==scene);await Settle(900);Shot("scene");
        check($"INFO scene: same list {same}, selected {(library.SelectedItem as WallpaperEntry)?.Name}",true);
        Safe("a scene shows its own settings at once",()=>Part<CheckBox>("wallpaper-author:snow").IsVisible);
        Part<CheckBox>("wallpaper-author:snow").BringIntoView();await Settle(400);Shot("scene-author");

        await Tab("workshop");await Settle(900);
        var cards=Part<UniformGrid>("workshop-catalog-cards");
        Safe("the Workshop opens with a page of cards for everyone",()=>cards.Children.Count==12&&asked[^1].Required.SequenceEqual(new[]{"Everyone"})&&asked[^1].Days==30);
        await Long("workshop");
        Part<CheckBox>("workshop-filters:type:Scene").IsChecked=true;Part<CheckBox>("workshop-filters:type:Video").IsChecked=true;Part<CheckBox>("workshop-filters:genre:Nature").IsChecked=true;
        int before=asked.Count;await Settle(900);
        Safe("three quick ticks make one request",()=>asked.Count==before+1&&asked[^1].Excluded.Contains("Web")&&asked[^1].Excluded.Contains("Application")&&asked[^1].Required.Contains("Nature"));
        Press(Part<Button>("workshop-more"));await Settle(700);
        Safe("Show more adds the next page under the first",()=>cards.Children.Count==24&&asked[^1].Page==2);
        scroll.ScrollToVerticalOffset(0);await Settle(300);Shot("workshop-filtered");
        Press(SettingsWindow.SettingTree(cards).OfType<Button>().First());await Settle(700);Shot("workshop-open");
        Safe("a picture opens its details",()=>Part<FrameworkElement>("workshop-selection-preview").IsVisible);

        await Tab("rotation");await Long("rotation");
        bool rotate=app.Settings.WallpaperRotate;
        Press(SettingsWindow.SettingTree(Part<FrameworkElement>("wallpaper-view:rotation")).OfType<Button>().First(button=>AutomationProperties.GetName(button).StartsWith(Localization.Text("On a schedule¦wallpaper"),StringComparison.Ordinal)));await Settle(300);
        Safe("the schedule is only a draft until Apply",()=>Draft().WallpaperRotate&&app.Settings.WallpaperRotate==rotate);
        Shot("rotation-on");
        Call("DiscardSettingsDraft");await Settle();
        Safe("cancel returns the old choice and keeps the tab",()=>Draft().WallpaperRotate==rotate&&Part<FrameworkElement>("wallpaper-view:rotation").IsVisible);

        // Parts of the day and a playlist of one's own.
        Button Mode(string label)=>SettingsWindow.SettingTree(Part<FrameworkElement>("wallpaper-view:rotation")).OfType<Button>().First(button=>AutomationProperties.GetName(button).StartsWith(Localization.Text(label),StringComparison.Ordinal));
        string evening=app.Settings.WallpaperLibrary[3].Id;
        Press(Mode("By the time of day¦wallpaper"));Press(Part<Button>("wallpaper-daypart:2"));await Settle(200);Press(Part<Button>("wallpaper-daypick:"+evening));await Settle(500);
        Safe("a part of the day gets its own wallpaper",()=>Draft().WallpaperRotateMode=="DayParts"&&Draft().WallpaperEvening==evening&&app.Settings.WallpaperEvening.Length==0);
        await Long("rotation-day");
        Press(Mode("On a schedule¦wallpaper"));Press(Part<Button>("wallpaper-playlist-new"));await Settle(200);
        foreach(var entry in app.Settings.WallpaperLibrary.Take(3)){Press(Part<Button>("wallpaper-playlist-pick:"+entry.Id));await Settle(150);}
        Safe("a new playlist takes the ticked wallpapers",()=>Draft().WallpaperPlaylists.Count==1&&Draft().WallpaperPlaylists[0].EntryIds.Count==3&&Draft().WallpaperPlaylist==Draft().WallpaperPlaylists[0].Id);
        await Long("rotation-lists");
        Call("CommitSettings");await Settle(400);
        Safe("apply saves the playlist",()=>app.Settings.WallpaperPlaylists.Count==1&&app.Settings.WallpaperRotate);
        Call("UndoSettings");Call("CommitSettings");await Settle(400);
        Safe("undo after apply takes the playlist away",()=>app.Settings.WallpaperPlaylists.Count==0&&app.Settings.WallpaperRotate==rotate);

        await Tab("pause");await Long("pause");
        await Tab("lock");await Settle(700);await Long("lock");
        Safe("own lock screen wallpapers offer the library",()=>SettingsWindow.SettingTree(window).OfType<Button>().Count(button=>AutomationProperties.GetAutomationId(button).StartsWith("wallpaper-lock:",StringComparison.Ordinal))==7);
        scroll.ScrollToVerticalOffset(0);
        var tile=SettingsWindow.SettingTree(window).OfType<Button>().Last(button=>AutomationProperties.GetAutomationId(button).StartsWith("wallpaper-lock:",StringComparison.Ordinal));
        Press(tile);await Settle(900);Shot("lock-picked");
        // Mockup mk45-clock: a pressed tile chooses the look, and the change is only staged.
        // With MayBi's own lock screen on, the tiles are alive and the big preview wears the chosen clock.
        var owned=(Settings)typeof(SettingsWindow).GetProperty("Draft",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(window)!;
        foreach(var rare in SettingsWindow.SettingTree(Part<FrameworkElement>("wallpaper-view:lock")).OfType<Expander>())rare.IsExpanded=true;
        await Settle(400);
        SettingsWindow.SettingTree(window).OfType<CheckBox>().First(box=>UI.Identity(box)=="Live lock screen").IsChecked=true;
        await Settle(600);
        var clock=Part<Button>("lock-clock:Side");clock.BringIntoView();await Settle(400);Shot("lock-clock");
        Press(clock);await Settle(500);
        Safe("a pressed tile chooses the lock clock",()=>((Settings)typeof(SettingsWindow).GetProperty("Draft",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(window)!).WallpaperLiveLockClock=="Side");
        Press(Part<Button>("lock-clock:Capsule"));await Settle(500);Part<Button>("lock-clock:Capsule").BringIntoView();await Settle(400);Shot("lock-clock-capsule");
        scroll.ScrollToVerticalOffset(0);await Settle(500);Shot("lock-own-preview");
        Call("DiscardSettingsDraft");await Settle();await Tab("lock");
        onLock=locked.Count;
        Press(Part<Button>("Set lock screen background"));await Settle(900);
        Safe("the picked picture goes to the lock screen",()=>locked.Count==onLock+1);
        int slider=SettingsWindow.SettingTree(Part<FrameworkElement>("wallpaper-view:lock")).OfType<Slider>().Count(part=>part.IsVisible);
        check($"INFO Wallpapers: {slider} sliders on the lock tab",true);

        await Tab("settings");await Long("settings");
        int fps=app.Settings.WallpaperFps;
        var set=SettingsWindow.SettingTree(window).OfType<ComboBox>().First(box=>UI.Identity(box)=="Wallpaper quality");
        set.SelectedIndex=0;await Settle(300);
        Safe("a set changes the rows below it",()=>Draft().WallpaperFps==15&&Draft().WallpaperSceneResolution=="720"&&app.Settings.WallpaperFps==fps);
        Shot("settings-set");
        Call("CommitSettings");await Settle();
        Safe("apply saves the set",()=>app.Settings.WallpaperFps==15&&app.Store.Load<Settings>("settings").WallpaperFps==15);
        Call("UndoSettings");Call("CommitSettings");await Settle();
        Safe("undo after apply returns the old frames",()=>app.Settings.WallpaperFps==fps);
        CheckBox Reaction(string name)=>SettingsWindow.SettingTree(window).OfType<CheckBox>().First(part=>UI.Identity(part)==name);
        foreach(var (name,read) in new (string,Func<Settings,bool>)[]{("Move wallpapers with music",s=>s.WallpaperSceneMusic),("Clicks on wallpapers",s=>s.WallpaperSceneMouse)})
        {
            Reaction(name).IsChecked=false;await Settle(300);
            Safe(name+" changes the draft only",()=>!read(Draft())&&read(app.Settings));
            Call("DiscardSettingsDraft");await Settle();
            Safe(name+" comes back after cancel",()=>Reaction(name).IsChecked==true);
            Reaction(name).IsChecked=false;await Settle(300);Call("CommitSettings");await Settle();
            Safe(name+" is saved by apply",()=>!read(app.Settings)&&!read(app.Store.Load<Settings>("settings")));
            Call("UndoSettings");Call("CommitSettings");await Settle();
            Safe(name+" comes back after undo",()=>read(app.Settings));
        }
        foreach(var rare in SettingsWindow.SettingTree(Part<FrameworkElement>("wallpaper-view:settings")).OfType<Expander>())rare.IsExpanded=true;
        await Settle();scroll.ScrollToVerticalOffset(scroll.ScrollableHeight);await Settle(300);Shot("settings-rare");
        await Tab("lock");
        foreach(var rare in SettingsWindow.SettingTree(Part<FrameworkElement>("wallpaper-view:lock")).OfType<Expander>())rare.IsExpanded=true;
        await Settle();scroll.ScrollToVerticalOffset(scroll.ScrollableHeight);await Settle(300);Shot("lock-rare");
        await Tab("collection");
        foreach(double width in new[]{900d,700d})
        {
            window.Width=width;await Settle(500);Shot("library-"+width);
            check($"Wallpapers: nothing runs past the edge at {width:0} px",((FrameworkElement)Part<FrameworkElement>("wallpaper-view:collection")).ActualWidth<=scroll.ViewportWidth+1);
        }
        window.Width=1230;await Settle();
    }

    // A quiet drawn landscape: sky, sun, two ridges and water, each in its own colours.
    private static byte[] Landscape(int index)
    {
        (string Top,string Low,string Far,string Near)[] looks=
        [
            ("#5B4A63","#E2A07C","#7A4B55","#2C2230"),("#1D3F5E","#E98A62","#2D3B52","#101A26"),("#0E1B33","#3C5F8E","#22365A","#0A1120"),("#8E9AA6","#D9C7AE","#6E7780","#3A3F42"),
            ("#6FA3CF","#DCE9F1","#4D7280","#25464A"),("#050B1E","#27407A","#131E3F","#040712"),("#1E3A2A","#7FA37C","#27503A","#0E2117"),("#A5653F","#F3CE93","#8A5A3C","#3E2A1E"),
            ("#7D5A3B","#E8A34A","#9A4F2B","#40221A"),("#9CC4DE","#F2D8DE","#7E9B8A","#3C5548"),("#A9B4BA","#E3E5E1","#8C999C","#4F5D60"),("#5C7FA3","#E9F0F5","#9FB6C8","#54708A")
        ];
        var look=looks[index%looks.Length];
        var drawing=new DrawingVisual();
        using(var context=drawing.RenderOpen())
        {
            var random=new Random(index*7+3);
            context.DrawRectangle(new LinearGradientBrush(((SolidColorBrush)UI.Brush(look.Top)).Color,((SolidColorBrush)UI.Brush(look.Low)).Color,90),null,new Rect(0,0,960,540));
            context.DrawEllipse(new RadialGradientBrush(Color.FromArgb(230,255,244,220),Color.FromArgb(0,255,244,220)),null,new Point(260+index*37%420,250),110,110);
            Geometry Ridge(double level,double rise)
            {
                var figure=new PathFigure{StartPoint=new(0,level),IsClosed=true};
                for(int x=1;x<=12;x++)figure.Segments.Add(new LineSegment(new Point(x*80,level-random.NextDouble()*rise),false));
                figure.Segments.Add(new LineSegment(new Point(960,540),false));figure.Segments.Add(new LineSegment(new Point(0,540),false));
                return new PathGeometry([figure]);
            }
            context.DrawGeometry(UI.Brush(look.Far),null,Ridge(350,130));
            context.DrawRectangle(new LinearGradientBrush(((SolidColorBrush)UI.Brush(look.Low)).Color,((SolidColorBrush)UI.Brush(look.Near)).Color,90),null,new Rect(0,360,960,180));
            context.DrawGeometry(UI.Brush(look.Near),null,Ridge(480,60));
        }
        var bitmap=new RenderTargetBitmap(960,540,96,96,PixelFormats.Pbgra32);bitmap.Render(drawing);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream=new MemoryStream();encoder.Save(stream);return stream.ToArray();
    }

    public void Dispose()=>manager.Dispose();
}
