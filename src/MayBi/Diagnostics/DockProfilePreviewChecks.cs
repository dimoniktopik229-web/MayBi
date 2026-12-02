using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class DockProfilePreviewChecks
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Dock profile checks require isolated diagnostics.");

        var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];
        for(int variant=0;variant<2;variant++)
        {
            bool alternate=variant==1;
            string profile=alternate?"B":"A",prefix=Path.Combine(directory,"profile-"+profile);
            ConfigureFixture(app.Settings,screen.DeviceName,alternate,app.Store.DirectoryPath);
            app.ChangeSettings();
            using var coordinator=new MayDockCoordinator(app,fixture:true,headless:true);
            coordinator.SetFixture([]);
            var dock=coordinator.Dock??throw new InvalidOperationException("Synthetic MayDock failed to initialize.");
            dock.SetVisible(true,immediate:true);
            await WaitArtwork(dock.DiagnosticProfileTiles().Values);
            dock.DiagnosticLook(true);
            StartVisualDiagnostics.Save(dock,prefix+"-dock-runtime.png",backdrop:PanelSettingPreviewScene.PanelPreviewBackdrop);

            var window=new SettingsWindow(app){Width=1340,Height=900};
            try
            {
                window.Show();
                window.OpenMayDockProfile(screen.DeviceName);
                await Select(window,"MayDock","MayDockIconSize");
                var draft=(SettingsDraft)typeof(SettingsWindow).GetField("settingsDraft",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(window)!;
                var dockHost=Scene(window,"MayDockSettingsRail");
                var content=dockHost.Tag as PanelSettingPreviewScene.DockDraftContent;
                var shown=dockHost.Children.OfType<Canvas>().SelectMany(layer=>layer.Children.OfType<Button>()).ToArray();
                var nativeTiles=dock.DiagnosticProfileTiles();
                var pinned=shown.Where(button=>button.Tag is string id&&nativeTiles.ContainsKey(id)).ToArray();
                await WaitArtwork(pinned);
                string[] nativeOrder=dock.DiagnosticVisibleOrder();
                check("Dock profile "+profile+" preserves actual pinned, group and utility order in the right preview",
                    content!=null&&nativeOrder.Length>=4&&nativeOrder.SequenceEqual(content.Items.Select(item=>item.Id))&&
                    nativeOrder.SequenceEqual(shown.Select(tile=>tile.Tag as string)));
                var liveProfile=app.Settings.MayDockDisplayProfiles.Single(item=>item.MonitorId==screen.DeviceName);
                var workingProfile=draft.Working.MayDockDisplayProfiles.Single(item=>item.MonitorId==screen.DeviceName);
                double before=liveProfile.MayDockIconSize;
                var slider=Diagnostics.Descendants(window).OfType<Slider>().Single(item=>UI.Identity(item)=="Dock icon size");
                check("Dock profile "+profile+" uses selected monitor edge and native tile sizes",
                    (alternate?liveProfile.MayDockEdge=="Left"&&dock.Width<dock.Height:liveProfile.MayDockEdge=="Bottom"&&dock.Width>dock.Height)&&
                    pinned.Length==liveProfile.MayDockPins.Count&&pinned.All(tile=>nativeTiles[(string)tile.Tag].Width==tile.Width&&
                        nativeTiles[(string)tile.Tag].Height==tile.Height));
                var tileLayer=dockHost.Children.OfType<Canvas>().Single();
                var clip=tileLayer.Clip.Bounds;
                check("Dock profile "+profile+" fits every native tile in the preview rail",
                    shown.All(tile=>clip.Contains(new Rect(Canvas.GetLeft(tile),Canvas.GetTop(tile),tile.Width,tile.Height))));
                check("Dock profile "+profile+" uses the same prepared local artwork in runtime and Settings",
                    pinned.All(tile=>Artwork(tile) is {} preview&&Artwork(nativeTiles[(string)tile.Tag]) is {} actual&&preview.SequenceEqual(actual)));
                StartVisualDiagnostics.Save(window,prefix+"-dock-settings.png");
                ProfilePreviewDiagnostics.SavePair(prefix+"-dock-runtime.png",prefix+"-dock-settings.png",prefix+"-dock-pair.png");
                slider.Value=before+8;
                await Task.Delay(130);
                var edited=Scene(window,"MayDockSettingsRail").Children.OfType<Canvas>().SelectMany(layer=>layer.Children.OfType<Button>()).ToArray();
                check("Dock profile "+profile+" slider changes visible tile geometry in the selected draft only",
                    workingProfile.MayDockIconSize==before+8&&liveProfile.MayDockIconSize==before&&edited.Length==shown.Length&&
                    edited.Select(tile=>tile.Width).Zip(shown.Select(tile=>tile.Width)).Any(pair=>pair.First>pair.Second));
                await Discard(window);
                check("Dock profile "+profile+" discard restores the selected monitor baseline",
                    draft.Working.MayDockDisplayProfiles.Single(item=>item.MonitorId==screen.DeviceName).MayDockIconSize==before);

                coordinator.OpenLibrary(dock);
                var library=coordinator.Library??throw new InvalidOperationException("Synthetic MayDock library failed to initialize.");
                await Task.Delay(250);
                var native=library.DiagnosticPreviewContent();
                StartVisualDiagnostics.Save(library,prefix+"-library-runtime.png",backdrop:PanelSettingPreviewScene.PanelPreviewBackdrop);
                library.Hide();
                window.Activate();

                await Select(window,"Application library","MayDockLibraryShowNames");
                var board=Scene(window,"MayDockLibrarySettingsBoard");
                var page=board.Tag as PanelSettingPreviewScene.LibraryDraftPage;
                var nativeSized=PanelSettingPreviewScene.DescribeLibrary(draft.Working,native.Viewport.Width,native.Viewport.Height,native.Page,false);
                var settingsTiles=board.Children.OfType<Button>().ToArray();
                await WaitArtwork(settingsTiles);
                var settingsWidgets=board.Children.OfType<Border>().Where(child=>UI.Identity(child).StartsWith("MayDockLibrarySampleWidget:",StringComparison.Ordinal)).ToArray();
                check("Library profile "+profile+" preserves actual page membership and order in the right preview",
                    page?.Page?.Name==app.Settings.MayDockLibraryPages[0].Name&&native.Apps.Length>=3&&
                    native.Apps.SequenceEqual(page.Tiles.Select(tile=>tile.Id))&&settingsTiles.Length==native.Apps.Length);
                check("Library profile "+profile+" uses the same placement and widget bounds as the working library at equal viewport",
                    native.Board==new Size(nativeSized.Layout.Width,nativeSized.Layout.Height)&&
                    native.Positions.SequenceEqual(nativeSized.Tiles.Select(tile=>tile.Placement.Bounds))&&native.Widgets.Length>=2&&
                    native.Widgets.SequenceEqual(nativeSized.Widgets)&&native.Widgets.Length==settingsWidgets.Length);
                check("Library profile "+profile+" builds its configured widget cards at the draft coordinates",
                    page!=null&&settingsWidgets.Select(widget=>new Rect(Canvas.GetLeft(widget),Canvas.GetTop(widget),widget.Width,widget.Height))
                    .SequenceEqual(page.Widgets));
                check("Library profile "+profile+" shows prepared artwork for every configured library tile",
                    settingsTiles.Length>0&&settingsTiles.All(tile=>Artwork(tile)!=null));
                StartVisualDiagnostics.Save(window,prefix+"-library-settings.png");
                ProfilePreviewDiagnostics.SavePair(prefix+"-library-runtime.png",prefix+"-library-settings.png",prefix+"-library-pair.png");

                double overview=((ScaleTransform)board.RenderTransform).ScaleX;
                var magnify=Diagnostics.Descendants(window).OfType<Button>().Single(button=>UI.Identity(button)=="MayDockLibrarySampleZoom");
                magnify.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(150);
                var enlarged=Scene(window,"MayDockLibrarySettingsBoard");
                check("Library profile "+profile+" enlarges the same draft board in a scrollable viewport",
                    enlarged.RenderTransform is ScaleTransform enlargedAt&&enlargedAt.ScaleX>overview&&
                    Diagnostics.Descendants(window).OfType<ScrollViewer>().Any(item=>UI.Identity(item)=="MayDockLibrarySampleZoomViewport"&&item.ScrollableWidth>0)&&!draft.IsDirty);
                StartVisualDiagnostics.Save(window,prefix+"-library-settings-zoom.png");
                Diagnostics.Descendants(window).OfType<Button>().Single(button=>UI.Identity(button)=="MayDockLibrarySampleZoom")
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(120);
                var next=Diagnostics.Descendants(window).OfType<Button>().Single(button=>UI.Identity(button)=="MayDockLibrarySamplePage:Next");
                next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await Task.Delay(110);
                var second=Scene(window,"MayDockLibrarySettingsBoard").Tag as PanelSettingPreviewScene.LibraryDraftPage;
                check("Library profile "+profile+" preview pages have the saved widgets and app identities",
                    second?.Index==1&&second.Page?.Name==app.Settings.MayDockLibraryPages[1].Name&&
                    second.Tiles.Select(tile=>tile.Id).SequenceEqual(app.Settings.MayDockLibraryPages[1].AppIds)&&!draft.IsDirty);
                var names=Diagnostics.Descendants(window).OfType<CheckBox>().Single(item=>UI.Identity(item)=="Show application names in library");
                bool initialNames=app.Settings.MayDockLibraryShowNames;
                names.IsChecked=!initialNames;
                await Task.Delay(130);
                check("Library profile "+profile+" name toggle remains local to the draft",
                    app.Settings.MayDockLibraryShowNames==initialNames&&draft.Working.MayDockLibraryShowNames!=initialNames);
                await Discard(window);
                check("Library profile "+profile+" discard restores its own settings",draft.Working.MayDockLibraryShowNames==initialNames);
            }
            finally{window.Close();}
        }
    }

    private static Canvas Scene(SettingsWindow window,string identity)
        =>Diagnostics.Descendants(window).OfType<Canvas>().Single(item=>item.IsVisible&&UI.Identity(item)==identity);

    private static async Task Select(SettingsWindow window,string id,string key)
    {
        await Task.Delay(160);
        var group=Diagnostics.Descendants(window).OfType<Expander>().Single(item=>UI.Identity(item)=="section:"+id);
        group.IsExpanded=true;
        window.UpdateLayout();
        var preview=Diagnostics.Descendants(window).OfType<Button>().Single(item=>UI.Identity(item)=="preview:"+key);
        preview.BringIntoView();
        preview.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(160);
    }

    private static async Task Discard(SettingsWindow window)
    {
        var discard=Diagnostics.Descendants(window).OfType<Button>().Single(item=>UI.Identity(item)=="Discard changes");
        discard.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(130);
    }

    private static byte[]? Artwork(Button button)
    {
        var source=Diagnostics.Descendants(button).OfType<Image>().Select(image=>image.Source).OfType<BitmapSource>().FirstOrDefault();
        if(source==null)return null;
        var bitmap=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
        var pixel=new byte[4];
        bitmap.CopyPixels(new Int32Rect(bitmap.PixelWidth/2,bitmap.PixelHeight/2,1,1),pixel,4,0);
        return pixel;
    }

    private static async Task WaitArtwork(System.Collections.Generic.IEnumerable<Button> buttons)
    {
        var items=buttons.ToArray();
        for(int poll=0;poll<25&&items.Any(button=>Artwork(button)==null);poll++)await Task.Delay(65);
    }

    private static string FixtureIcon(string directory,int index)
    {
        Color[] colors=[Color.FromRgb(85,192,232),Color.FromRgb(247,175,70),Color.FromRgb(154,123,242),
            Color.FromRgb(94,207,157),Color.FromRgb(234,111,153)];
        var visual=new DrawingVisual();
        using(var drawing=visual.RenderOpen())
        {
            drawing.DrawRoundedRectangle(new SolidColorBrush(colors[index]),null,new Rect(4,4,88,88),20,20);
            var ink=new Pen(System.Windows.Media.Brushes.White,4){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            for(int mark=0;mark<index+1;mark++)drawing.DrawLine(ink,new Point(18,22+mark*9),new Point(52+mark*4,22+mark*9));
        }
        var bitmap=new RenderTargetBitmap(96,96,96,96,PixelFormats.Pbgra32);
        bitmap.Render(visual);bitmap.Freeze();
        return DockPersonalization.SaveIcon(directory,bitmap);
    }

    private static void ConfigureFixture(Settings settings,string monitor,bool alternate,string directory)
    {
        Shortcut Item(string id,string name)=>new(){Name=name,Target="C:\\MayBiSyntheticProfile\\"+id+".exe"};
        var editor=Item("editor","Редактор · пример");
        var documents=Item("documents","Файлы · пример");
        var browser=Item("browser","Браузер · пример");
        var player=Item("player","Проигрыватель · пример");
        var calendar=Item("calendar","Планировщик · пример");
        string ItemId(Shortcut item)=>DockPinPolicy.Identity(item);
        settings.MayDockEnabled=true;
        settings.MayDockLibraryEnabled=true;
        settings.MayDockIndependentDisplays=true;
        settings.MayStageEnabled=false;
        settings.ReduceMotion=true;
        settings.SettingsShowAll=true;
        var display=MayDockDisplayProfilePolicy.Capture(settings,monitor,alternate?"Синтетический дисплей B":"Синтетический дисплей A");
        settings.MayDockDisplayProfiles=[display];
        display.MayDockEnabled=true;
        display.MayStageEnabled=false;
        display.MayDockEdge=alternate?"Left":"Bottom";
        display.MayDockMonitor=monitor;
        display.MayDockVisibility="Always";
        display.MayDockRecentFilesEnabled=alternate;
        display.MayDockRecentAddonEdge="Dock";
        display.MayDockShowRunning=false;
        display.MayDockShowNames=alternate;
        display.MayDockIconSize=alternate?64:46;
        display.MayDockSpacing=alternate?14:6;
        display.MayDockSegmented=true;
        display.MayDockHiddenUtilities=alternate?["utility:start","utility:add"]:["utility:settings"];
        display.MayDockPins=alternate?[browser,calendar,editor,documents]:[editor,documents,browser];
        var group=new MayDockAppGroup{Name=alternate?"Проект B":"Проект A",Kind=alternate?MayDockAppGroupKind.LaunchSet:MayDockAppGroupKind.Folder,
            Id=alternate?"46d85c39a7ae46d58e0511f12513dcb7":"be55e3b91deb47229325193198d06fdb",Items=[browser,documents]};
        settings.MayDockAppGroups=[group];
        settings.MayDockCustomIcons=new();
        var examples=new[]{editor,documents,browser,player,calendar};
        for(int index=0;index<examples.Length;index++)settings.MayDockCustomIcons[ItemId(examples[index])]=FixtureIcon(directory,index);
        display.MayDockCustomIcons=new(settings.MayDockCustomIcons,StringComparer.OrdinalIgnoreCase);
        string groupId=DockAppGroupPolicy.Identity(group);
        display.MayDockItemOrder=alternate?[groupId,ItemId(calendar),ItemId(editor),ItemId(browser),"utility:library"]:
            [ItemId(documents),"utility:start",ItemId(editor),groupId,ItemId(browser),"utility:library"];
        display.MayDockDividers=new(){{groupId,alternate?MayDockDividerKind.LargeSpace:MayDockDividerKind.Line}};

        settings.MayDockLibraryMode="Mine";
        settings.MayDockLibraryPersonalInitialized=settings.MayDockLibraryPagesInitialized=true;
        settings.MayDockLibraryPageCapacity=21;
        settings.MayDockLibraryColumns=alternate?5:6;
        settings.MayDockLibraryRows=alternate?4:3;
        settings.MayDockLibraryIconSize=alternate?100:78;
        settings.MayDockLibraryShowNames=true;
        settings.MayDockLibraryApps=[editor,documents,browser,player,calendar];
        settings.MayDockLibraryCatalog=[calendar,player,editor];
        settings.MayDockLibraryItemSizes=new(){{ItemId(alternate?player:editor),alternate?135:114}};
        var opened=new MayDockLibraryPageSettings
        {
            Id=alternate?"f7e4ea4a6c844bcd89909a690fc60678":"a07e208c51544f4badc334dea6c2dafe",
            Name=alternate?"Маршрут и музыка":"Проект и чтение",Columns=alternate?5:4,Rows=3,
            Material=alternate?"Warm":"Cool",MaterialOpacity=alternate?73:52,PreservePositions=true,PrecisePositions=true,
            SnapToGrid=alternate?false:true,IconShape=alternate?"Circle":"Rounded",
            AppIds=(alternate?new[]{player,browser,editor,calendar}:new[]{documents,editor,browser}).Select(ItemId).ToList(),
            Widgets=
            [
                new(){Id="66c7e2875b7a478499731efeb60bce8c",Kind=alternate?"Calendar":"Clock",X=.08,Y=.96,Width=alternate?290:200,Height=108},
                new(){Id="cf3883b47605429aa3683afbc15a55b9",Kind=alternate?"Weather":"Notes",X=.93,Y=.85,Width=275,Height=125}
            ],
            Decorations=[new(){Id="db3a9ebdda5e4e6eb7659dd4ff4729a5",Kind="Section",Text=alternate?"Рабочий маршрут":"Текущий проект",X=.48,Y=.06,Width=260,Height=35}]
        };
        string[] remaining=settings.MayDockLibraryApps.Select(ItemId).Where(id=>!opened.AppIds.Contains(id)).ToArray();
        settings.MayDockLibraryPages=[opened,new(){Id="dc7d95c36df64a6eb25a026e412121af",Name="Вторая страница",AppIds=remaining.ToList(),
            Widgets=[new(){Id="fabde09cd6f64d8cb0a002a36476c3ef",Kind="Clock",X=.63,Y=.65,Width=200,Height=100}]}];
        settings.MayDockLibraryPositions=opened.AppIds.Select((id,index)=>new MayDockLibraryPosition{Id=id,X=.15+index*.2,Y=alternate?.38:.28}).ToList();
    }
}

