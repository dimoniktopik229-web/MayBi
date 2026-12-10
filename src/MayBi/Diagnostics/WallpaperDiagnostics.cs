using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class WallpaperDiagnostics
{
    internal static WallpaperController CreateSettingsPreviewFixture(App app,string directory)
    {
        string image=Path.Combine(directory,"audit-wallpaper.png");
        SyntheticImage(image);
        var entry=WallpaperLibraryService.Import(image);
        entry.Name="Синтетические обои";
        app.Settings.WallpaperLibrary=[entry];
        app.Settings.WallpaperAssignments=[];
        app.Settings.WallpaperEnabled=false;
        return new WallpaperController(app.Settings,app.Store.Log,new WallpaperTests.FakeDesktop(),
            new WallpaperEngineClient(_=>{},_=>false));
    }

    internal static async Task Run(App app,OverlayWindow overlay,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Wallpaper checks require isolated diagnostics.");
        directory=Path.GetFullPath(directory);
        Directory.CreateDirectory(directory);overlay.Hide();app.Settings.SettingsMaterial="Solid";app.Settings.ReduceMotion=true;
        var originalLibrary=app.Settings.WallpaperLibrary;var originalAssignments=app.Settings.WallpaperAssignments;
        var originalProfiles=app.Settings.WallpaperProfiles;
        var originalLockProfiles=app.Settings.WallpaperLockProfiles;
        bool enabled=app.Settings.WallpaperEnabled;string enginePath=app.Settings.WallpaperEnginePath;
        string image=Path.Combine(directory,"synthetic-wallpaper.png");SyntheticImage(image);string video=Path.Combine(directory,"synthetic-wallpaper.avi");SyntheticVideo(video);
        string project=Path.Combine(directory,"project.json");File.WriteAllText(project,"{\"type\":\"scene\",\"title\":\"Синтетическая сцена\",\"preview\":\"synthetic-wallpaper.png\",\"general\":{\"properties\":{\"speed\":{\"text\":\"Темп сцены\",\"type\":\"slider\",\"min\":0,\"max\":2,\"value\":1},\"color\":{\"text\":\"Цвет сцены\",\"type\":\"color\",\"value\":\"0.3 0.5 0.7\"},\"sound\":{\"text\":\"Звук сцены\",\"type\":\"bool\",\"value\":false}}}}");
        string package=Path.Combine(directory,"scene.pkg");
        File.WriteAllText(package,"Synthetic scene, rendered by the diagnostic frame provider.");
        string executable=Path.Combine(directory,"wallpaper64.exe");File.WriteAllText(executable,"Synthetic diagnostic sentinel. Never executed.");
        var imageEntry=WallpaperLibraryService.Import(image);imageEntry.Name="Синтетический туман";var videoEntry=WallpaperLibraryService.Import(video);videoEntry.Name="Синтетическое видео";var scene=WallpaperLibraryService.Import(project);
        app.Settings.WallpaperLibrary=new(){imageEntry,videoEntry,scene};app.Settings.WallpaperAssignments=new();app.Settings.WallpaperProfiles=new();
        app.Settings.WallpaperLockProfiles=new();
        app.Settings.WallpaperEnabled=false;app.Settings.WallpaperEnginePath=executable;
        app.Settings.WallpaperSceneResolution="Display";
        var desktop=new WallpaperTests.FakeDesktop();var launches=new List<System.Diagnostics.ProcessStartInfo>();using var manager=new WallpaperController(app.Settings,app.Store.Log,desktop,new WallpaperEngineClient(launches.Add,_=>true),Path.Combine(directory,"wallpaper-runtime.json"));
        desktop.Displays[1]=desktop.Displays[1] with {Bounds=new(1920,0,1080,1920)};
        var lockRequests=new List<(WallpaperLockScreenSource Source,byte[] Image)>();
        var workshopQueries=new List<SteamWorkshopBrowseOptions>();
        bool failWorkshopRequest=false;
        var window=new SettingsWindow(app){Width=1000,Height=750};
        var fixturePng=File.ReadAllBytes(image);
        var fixtureGif=WallpaperRenderTests.AnimatedPreviewFixture();
        const string desktopIcon="Тестовый ярлык";
        var desktopIconArt=WallpaperLockScreen.DecodePreview(fixturePng,64);
        window.UseWallpaperDiagnostics(manager,(monitor,_)=>Task.FromResult<DesktopPreviewLayer[]>([
            new(new Rect(monitor.Bounds.Left+24,monitor.Bounds.Top+32,90,88),desktopIconArt,desktopIcon)
        ]));
        window.UseWallpaperLockScreenDiagnostics((source,png,_)=>{lockRequests.Add((source,png));return Task.CompletedTask;},_=>Task.FromResult(fixturePng));
        var sceneFrames=new List<SettingsWindow.WallpaperFrameRequest>();
        window.UseWallpaperFrameDiagnostics((capture,token)=>
        {
            if(capture.Source.Kind!=WallpaperLockScreenSourceKind.SceneFrame)
                return WallpaperLockScreen.PrepareAsync(capture.Source,capture.Position,token,displayWidth:capture.Width,displayHeight:capture.Height);
            sceneFrames.Add(capture);
            using var json=JsonDocument.Parse(capture.PropertiesJson);
            double speed=json.RootElement.TryGetProperty("speed",out var value)?value.GetDouble():1;
            var pixels=new byte[capture.Width*capture.Height*4];
            for(int index=0;index<pixels.Length;index+=4)
            {
                pixels[index]=80;
                pixels[index+1]=(byte)(speed*100);
                pixels[index+2]=32;
                pixels[index+3]=255;
            }
            var bitmap=BitmapSource.Create(capture.Width,capture.Height,96,96,PixelFormats.Bgra32,null,pixels,capture.Width*4);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var png=new MemoryStream();encoder.Save(png);
            return Task.FromResult(png.ToArray());
        });
        window.UseWorkshopCatalogDiagnostics((options,_) =>
        {
            workshopQueries.Add(options);
            if(failWorkshopRequest)return Task.FromException<IReadOnlyList<SteamWorkshopPublicItem>>(new IOException("Synthetic Workshop outage"));
            IReadOnlyList<SteamWorkshopPublicItem> items=Enumerable.Range(1,12).Select(index=>new SteamWorkshopPublicItem(
                (options.Page*100+index).ToString(),$"Обои · страница {options.Page} · {index}",options.Type==""?"Video":options.Type,"Steam",
                new Uri("https://images.steamusercontent.com/synthetic-preview"+(index==2?".gif":".png")))
                {Description="Описание от автора тестового проекта.",Subscriptions=38}).ToArray();
            return Task.FromResult(items);
        },(uri,_)=>Task.FromResult(uri.AbsolutePath.EndsWith(".gif",StringComparison.Ordinal)?fixtureGif:fixturePng));
        window.OpenCategory("Wallpapers");window.Show();
        try
        {
            await Task.Delay(350);window.UpdateLayout();check("Wallpaper diagnostics use synthetic monitors and never call a real wallpaper API",desktop.Images.Count==0&&desktop.Videos.Count==0&&launches.Count==0);
            Save(window,Path.Combine(directory,"wallpapers-1000.png"));
            ListBox Library()=>Diagnostics.Descendants(window).OfType<ListBox>().Single(x=>UI.Identity(x)=="Wallpaper library");
            Button ActionButton(string id)=>Diagnostics.Descendants(window).OfType<Button>().Single(x=>UI.Identity(x)==id);
            var list=Library();
            bool ItemReadable(int index,bool selected)
            {
                var container=list.ItemContainerGenerator.ContainerFromIndex(index) as ListBoxItem;if(container==null||container.IsSelected!=selected)return false;
                var title=((WallpaperEntry)list.Items[index]).Name;
                var text=Diagnostics.Descendants(container).OfType<TextBlock>().FirstOrDefault(t=>t.Text==title);
                return text!=null&&Contrast(text.Foreground,SettingsTheme.CardRaised)>=4.5;
            }
            check("Wallpaper selected and normal library captions have at least 4.5:1 computed contrast",ItemReadable(0,true)&&ItemReadable(1,false));
            FrameworkElement Area(string id)=>Diagnostics.Descendants(window).OfType<FrameworkElement>().SingleOrDefault(x=>UI.Identity(x)==id)
                ??throw new InvalidOperationException("Wallpaper fixture element is missing: "+id);
            var tabs=(TabControl)Area("wallpaper-manager-tabs");
            var display=(ComboBox)Area("Wallpaper display");
            var search=(TextBox)Area("wallpaper-gallery:search");
            var videoFilter=(RadioButton)Area("wallpaper-gallery:filter:video");
            var anyFilter=(RadioButton)Area("wallpaper-gallery:filter:all");
            search.Text="не существует";
            check("Wallpaper gallery searchable collection shows the empty state",list.Items.Count==0&&Area("wallpaper-gallery:empty").IsVisible);
            search.Clear();
            videoFilter.IsChecked=true;
            check("Wallpaper gallery type chips filter actual entries",list.Items.Count==1&&ReferenceEquals(list.Items[0],videoEntry));
            anyFilter.IsChecked=true;
            check("Clearing the type chip restores the selected wallpaper",list.Items.Count==3&&ReferenceEquals(list.SelectedItem,imageEntry));
            window.Height=1010;
            window.UpdateLayout();
            bool CardThumbnail(int index)=>list.ItemContainerGenerator.ContainerFromIndex(index) is ListBoxItem card&&
                Diagnostics.Descendants(card).OfType<Border>().Any(b=>b.Background is ImageBrush{ImageSource:BitmapSource});
            for(int attempt=0;attempt<120&&(!CardThumbnail(0)||!CardThumbnail(1));attempt++)await Task.Delay(50);
            check("The gallery paints the imported image as a thumbnail",CardThumbnail(0));
            check("The gallery uses a real video frame when the video has no poster",CardThumbnail(1));
            Save(window,Path.Combine(directory,"wallpapers-gallery.png"));
            check("Desktop preview positions the supplied shell layer over the selected image",
                Area("wallpaper-preview:desktop").IsVisible&&Area("wallpaper-preview:image") is Image{Source:BitmapSource}&&
                Area("wallpaper-preview:desktop") is Canvas desktopLayer&&desktopLayer.Children.Count==1&&
                Canvas.GetLeft(desktopLayer.Children[0])==24&&Canvas.GetTop(desktopLayer.Children[0])==32&&
                Diagnostics.Descendants(desktopLayer).OfType<TextBlock>().Any(label=>label.Text==desktopIcon));
            window.Height=750;
            bool OnlyView(string id)=>new[]{"collection","workshop","settings"}.All(view=>
                Area("wallpaper-view:"+view).IsVisible==(view==id)&&
                ((TabItem)Area("wallpaper-tab:"+view)).Header is TextBlock caption&&
                (caption.TextDecorations?.Count>0)==(view==id));
            void SelectTab(string id)
            {
                tabs.SelectedItem=Area("wallpaper-tab:"+id);
                window.UpdateLayout();
            }
            check("Wallpaper manager opens in a single visible My wallpapers tab",tabs.Items.Count==3&&OnlyView("collection"));
            check("Wallpaper preview, collection and item properties are arranged side-by-side",
                Grid.GetColumn((UIElement)Area("wallpaper-area:properties").Parent)==1&&Grid.GetRow((UIElement)Area("wallpaper-area:properties").Parent)==0&&
                Area("wallpaper-area:preview").IsVisible&&Area("wallpaper-area:library").IsVisible);
            check("Wallpaper tab headers have localized accessible names",
                new[]{("collection","My wallpapers"),("workshop","Steam Workshop"),("settings","Settings")}
                    .All(item=>System.Windows.Automation.AutomationProperties.GetName(Area("wallpaper-tab:"+item.Item1))==Localization.Text(item.Item2)));
            var firstEntry=list.SelectedItem;
            display.SelectedIndex=1;
            await Task.Delay(160);window.UpdateLayout();
            var portrait=Area("wallpaper-preview:surface");
            check("Desktop preview renders the whole portrait monitor at its original aspect",
                portrait.ActualHeight>0&&Math.Abs(portrait.ActualWidth/portrait.ActualHeight-1080d/1920)<.015);
            Save(window,Path.Combine(directory,"wallpapers-portrait-desktop.png"));
            var chosenDisplay=display.SelectedItem;
            ActionButton("Import Steam wallpapers").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.UpdateLayout();
            check("Workshop controls are available only in the Workshop tab",
                OnlyView("workshop")&&Area("Steam Workshop link or item ID").IsVisible&&!Area("Wallpaper quality").IsVisible);
            var catalog=(WrapPanel)Area("workshop-catalog-cards");
            check("Steam Workshop loads a browsable first page automatically",catalog.Children.Count==12&&workshopQueries.Last()==new SteamWorkshopBrowseOptions("",Page:1));
            ((TextBox)Area("Public Workshop search phrase or item ID")).Text="nature";
            ((ComboBox)Area("Workshop wallpaper type")).SelectedValue="Scene";
            check("Steam Workshop submits search and type filters together",workshopQueries.Last()==new SteamWorkshopBrowseOptions("nature","Scene",1));
            ((Expander)Area("workshop-catalog-filters")).IsExpanded=true;
            window.UpdateLayout();
            ((ComboBox)Area("Workshop order")).SelectedValue=SteamWorkshopSort.Recent;
            ((ComboBox)Area("Workshop genre")).SelectedIndex=1;
            ((ComboBox)Area("Workshop resolution")).SelectedIndex=1;
            ((ComboBox)Area("Workshop features")).SelectedIndex=1;
            var filter=workshopQueries.Last();
            check("Steam Workshop combines sorting, genre, resolution and features without dropping the typed search",
                filter.Query=="nature"&&filter.Type=="Scene"&&filter.Sort==SteamWorkshopSort.Recent&&filter.Page==1&&
                filter.Genre.Length>0&&filter.Resolution.Length>0&&filter.Feature.Length>0);
            ActionButton("Next page").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("Steam Workshop next page displays a distinct result set",
                workshopQueries.Last()==(filter with {Page=2})&&catalog.Children.Count==12&&
                UI.Identity(catalog.Children[0]).Contains("2"));
            for(int attempt=0;attempt<40&&!Diagnostics.Descendants(catalog).OfType<Image>().Any(thumbnail=>thumbnail.Source!=null);attempt++)await Task.Delay(50);
            check("Steam Workshop cards display a decoded thumbnail",Diagnostics.Descendants(catalog).OfType<Image>().Any(thumbnail=>thumbnail.Source!=null));
            ((Button)catalog.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.UpdateLayout();
            var inspector=Area("workshop-selection-preview");
            for(int attempt=0;attempt<40&&!Diagnostics.Descendants(inspector).OfType<Image>().Any(image=>image.Source!=null);attempt++)await Task.Delay(50);
            check("Steam Workshop opens a selected wallpaper preview, metadata and actions inline",
                inspector.IsVisible&&Diagnostics.Descendants(inspector).OfType<Image>().Any(image=>image.Source is BitmapSource{PixelWidth:640})&&
                ActionButton("Open selected item in Steam").IsEnabled&&ActionButton("Add downloaded wallpaper").IsEnabled&&
                ((TextBox)Area("Steam Workshop link or item ID")).Text=="201");
            Save(window,Path.Combine(directory,"wallpapers-workshop-1000.png"));
            var wallpaperDraft=(Settings)typeof(SettingsWindow).GetProperty("Draft",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(window)!;
            wallpaperDraft.ReduceMotion=false;
            ((Button)catalog.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var selectedArtwork=Diagnostics.Descendants(inspector).OfType<Image>().Single();
            for(int attempt=0;attempt<40&&selectedArtwork.Source==null;attempt++)await Task.Delay(50);
            var firstAnimatedFrame=selectedArtwork.Source;
            for(int attempt=0;attempt<12&&ReferenceEquals(firstAnimatedFrame,selectedArtwork.Source);attempt++)await Task.Delay(45);
            check("Selected official Workshop GIF advances through real preview frames",firstAnimatedFrame!=null&&
                !ReferenceEquals(firstAnimatedFrame,selectedArtwork.Source));
            wallpaperDraft.ReduceMotion=true;
            ((Button)catalog.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for(int attempt=0;attempt<40&&selectedArtwork.Source is not BitmapSource{PixelWidth:640};attempt++)await Task.Delay(50);
            var stillArtwork=selectedArtwork.Source;await Task.Delay(260);
            check("Changing Workshop selection stops the previous animation and preserves the new still preview",
                stillArtwork is BitmapSource{PixelWidth:640}&&ReferenceEquals(stillArtwork,selectedArtwork.Source));
            ActionButton("Clear Workshop filters").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("Clearing Workshop filters keeps the typed query and returns to page one",
                workshopQueries.Last()==new SteamWorkshopBrowseOptions("nature")&&!inspector.IsVisible);
            failWorkshopRequest=true;
            ActionButton("Next page").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("Workshop failed page preserves successful results and offers an explicit retry",
                catalog.Children.Count==12&&ActionButton("Retry Workshop search").IsVisible&&!ActionButton("Previous page").IsEnabled);
            failWorkshopRequest=false;
            ActionButton("Retry Workshop search").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("Workshop retry repeats the failed page and restores navigation",
                workshopQueries.Last()==new SteamWorkshopBrowseOptions("nature",Page:2)&&catalog.Children.Count==12&&
                ActionButton("Previous page").IsEnabled&&!ActionButton("Retry Workshop search").IsVisible);
            SelectTab("settings");
            check("Quality, frame rate and pause controls are grouped in wallpaper settings",
                OnlyView("settings")&&Area("Wallpaper quality").IsVisible&&Area("Wallpaper scene FPS").IsVisible&&
                Area("Wallpaper scene resolution").IsVisible&&Area("Pause when Windows is locked").IsVisible&&
                Area("Pause during fullscreen apps and games").IsVisible&&!Area("Wallpaper display").IsVisible);
            var quality=(ComboBox)Area("Wallpaper quality");
            var fps=(ComboBox)Area("Wallpaper scene FPS");
            var resolution=(ComboBox)Area("Wallpaper scene resolution");
            check("Native display resolution is explicit and independent of the quality preset",Equals(resolution.SelectedValue,"Display")&&!quality.IsEnabled);
            resolution.SelectedValue="Quality";
            quality.SelectedValue="High";fps.SelectedValue=60;
            check("Scene quality and frame cap stage globally without changing an applied profile",
                quality.IsEnabled&&fps.IsEnabled&&app.Settings.WallpaperQuality!="High"&&app.Settings.WallpaperFps!=60);
            Save(window,Path.Combine(directory,"wallpapers-settings-1000.png"));
            SelectTab("collection");
            check("Changing tabs preserves the library controller, selected item and selected display",
                OnlyView("collection")&&ReferenceEquals(list,Library())&&list.IsLoaded&&ReferenceEquals(list.SelectedItem,firstEntry)&&
                ReferenceEquals(display.SelectedItem,chosenDisplay)&&desktop.Images.Count==0&&launches.Count==0);
            display.SelectedIndex=0;
            await Task.Delay(240);
            check("Image settings expose brightness and blur but no video or author controls",
                Area("Wallpaper brightness").IsVisible&&Area("Subtle wallpaper blur").IsVisible&&
                !Area("Wallpaper video playback speed").IsVisible&&!Area("Apply wallpaper properties").IsVisible);
            var imageBrightness=(Slider)Area("Wallpaper brightness");
            imageBrightness.Value=67;
            ((CheckBox)Area("Subtle wallpaper blur")).IsChecked=true;
            Library().SelectedItem=videoEntry;await Task.Delay(190);
            check("Video settings have their own brightness, volume and speed",
                ((Slider)Area("Wallpaper brightness")).Value==100&&Area("Wallpaper volume").IsVisible&&
                Area("Wallpaper video playback speed").IsVisible);
            wallpaperDraft.ReduceMotion=false;
            Library().SelectedItem=imageEntry;Library().SelectedItem=videoEntry;
            var inlineVideoImage=(Image)Area("wallpaper-preview:image");
            for(int attempt=0;attempt<100&&inlineVideoImage.Source is not DrawingImage{Drawing:VideoDrawing};attempt++)await Task.Delay(40);
            var inlineDrawing=(inlineVideoImage.Source as DrawingImage)?.Drawing as VideoDrawing;
            var inlinePlayer=inlineDrawing?.Player;
            double previewStart=inlinePlayer?.Position.TotalSeconds??0;
            for(int attempt=0;attempt<30&&inlinePlayer!=null&&inlinePlayer.Position.TotalSeconds<previewStart+.15;attempt++)await Task.Delay(40);
            check("Selecting a synthetic video plays real moving frames inside the wallpaper inspector",
                inlinePlayer!=null&&inlinePlayer.Position.TotalSeconds>previewStart+.1&&inlinePlayer.IsMuted&&inlinePlayer.Volume==0);
            var inlineSpeed=(ComboBox)Area("Wallpaper video playback speed");
            inlineSpeed.SelectedValue=1.25d;
            check("Wallpaper speed draft immediately updates the inline video clock",inlinePlayer?.SpeedRatio==1.25&&
                !app.Settings.WallpaperAssignments.Any(assignment=>assignment.EntryId==videoEntry.Id));
            ((ComboBox)Area("Wallpaper destination")).SelectedValue=true;
            double stoppedPreview=inlinePlayer?.Position.TotalSeconds??0;await Task.Delay(150);
            check("Switching to lock-screen preview closes the separate inline video decoder",
                inlinePlayer!=null&&inlineDrawing?.Player==null&&inlinePlayer.Position.TotalSeconds==0&&stoppedPreview==0&&inlineVideoImage.Source is not DrawingImage);
            wallpaperDraft.ReduceMotion=true;
            inlineSpeed.SelectedValue=1d;
            ((ComboBox)Area("Wallpaper destination")).SelectedValue=false;
            Library().SelectedItem=imageEntry;await Task.Delay(220);
            check("Draft adjustments stay with the selected wallpaper",((Slider)Area("Wallpaper brightness")).Value==67&&
                ((CheckBox)Area("Subtle wallpaper blur")).IsChecked==true);
            void ChooseLock(bool isLock){((ComboBox)Area("Wallpaper destination")).SelectedValue=isLock;window.UpdateLayout();}
            async Task WaitForLockPreview()
            {
                for(int attempt=0;attempt<80&&!ActionButton("Set lock screen background").IsEnabled;attempt++)await Task.Delay(50);
                window.UpdateLayout();
            }
            ChooseLock(true);
            var lockScreen=ActionButton("Set lock screen background");
            await WaitForLockPreview();
            check("Lock-screen destination shows its own controls without desktop display selection",lockScreen.IsVisible&&!Area("Wallpaper brightness").IsVisible&&!Area("Wallpaper display").IsVisible);
            Save(window,Path.Combine(directory,"lock-screen-photo.png"));
            lockScreen.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForLockPreview();
            check("Lock screen applies only the selected still image to the isolated backend",lockScreen.IsEnabled&&lockRequests.Count==1&&
                lockRequests[0].Source==new WallpaperLockScreenSource(image,WallpaperLockScreenSourceKind.Image)&&
                lockRequests[0].Image.Length>0&&desktop.Images.Count==0);
            ChooseLock(false);
            var apply=ActionButton("Apply wallpaper");apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(150);
            apply=ActionButton("Apply wallpaper");
            var primaryText=Diagnostics.Descendants(apply).OfType<TextBlock>().FirstOrDefault(t=>!string.IsNullOrWhiteSpace(t.Text));
            check("Wallpaper primary action caption remains readable after Settings chrome styling",primaryText!=null&&Contrast(primaryText.Foreground,apply.Background)>=4.5&&apply.IsEnabled);
            check("Wallpaper Apply button targets only the selected synthetic display",desktop.Images.Count==1&&desktop.Images[0].Monitor=="left"&&File.Exists(image));
            check("Brightness and blur are saved for the selected image and monitor",
                app.Settings.WallpaperAssignments.Single().Brightness==.67&&app.Settings.WallpaperAssignments.Single().Blur>0);
            Library().SelectedItem=scene;await Task.Delay(250);
            var cover=ActionButton("Add still cover to library");
            check("A downloaded scene offers its standalone cover without applying it",cover.IsVisible&&cover.IsEnabled&&desktop.Images.Count==1);
            bool VolumeRowVisible()=>Area("Wallpaper volume").IsVisible;
            check("A scene hides the video volume row",!VolumeRowVisible());
            var expander=Diagnostics.Descendants(window).OfType<Expander>().Single(x=>x.Header?.ToString()==Localization.Text("Wallpaper author settings"));expander.IsExpanded=true;window.UpdateLayout();
            apply=ActionButton("Apply wallpaper");apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(250);
            check("Wallpaper settings preserve the selected scene after saving",(Library().SelectedItem as WallpaperEntry)?.Id==scene.Id);
            var sceneAuthor=((Slider)Area("wallpaper-author:speed"));
            sceneAuthor.Value=1.5;
            var applyProperties=ActionButton("Apply wallpaper properties");applyProperties.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(150);
            check("Wallpaper scene and author properties reach only the fake engine launcher",launches.Count==2&&launches[0].ArgumentList.Contains("openWallpaper")&&launches[1].ArgumentList.Contains("applyProperties"));
            for(int attempt=0;attempt<80&&!sceneFrames.Any(frame=>frame.Width==1920&&frame.PropertiesJson.Contains("1.5"));attempt++)await Task.Delay(50);
            check("Desktop scene preview uses an author-rendered frame at the display resolution",
                Area("wallpaper-preview:image") is Image{Source:BitmapSource{PixelWidth:1920,PixelHeight:1080}}&&
                sceneFrames.Any(frame=>frame.Width==1920&&frame.Height==1080&&frame.PropertiesJson.Contains("1.5")));
            var page=(FrameworkElement)typeof(SettingsWindow).GetField("page",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(window)!;page.UpdateLayout();Save(page,Path.Combine(directory,"wallpapers-full-form.png"));
            Library().SelectedItem=videoEntry;await Task.Delay(150);
            check("Selecting a video shows the volume row again",VolumeRowVisible());
            ChooseLock(true);
            await WaitForLockPreview();
            ActionButton("Set lock screen background").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForLockPreview();
            check("Lock screen requests a still frame for a selected video",lockRequests.Count==2&&
                lockRequests[1].Source==new WallpaperLockScreenSource(video,WallpaperLockScreenSourceKind.VideoFrame));
            ((Slider)Area("Video frame position")).Value=75;
            check("Applying is disabled while a different video frame is decoded",!ActionButton("Set lock screen background").IsEnabled);
            await WaitForLockPreview();
            Save(window,Path.Combine(directory,"lock-screen-video-frame.png"));
            ActionButton("Set lock screen background").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForLockPreview();
            check("Changing the frame slider submits different still-image bytes",lockRequests.Count==3&&
                !lockRequests[1].Image.SequenceEqual(lockRequests[2].Image));
            Library().SelectedItem=scene;
            await WaitForLockPreview();
            check("Selecting a scene keeps the lock-screen destination and hides the video frame control",
                ActionButton("Set lock screen background").IsEnabled&&ActionButton("Set lock screen background").IsVisible&&
                !Area("Video frame position").IsVisible);
            var lockAuthor=(Slider)Area("wallpaper-author:speed");
            check("Lock screen exposes the same scene author control with the desktop setting as a starting point",
                lockAuthor.IsVisible&&lockAuthor.Value==1.5);
            lockAuthor.Value=.75;
            check("Editing scene author controls disables Apply while a fresh lock-screen frame is prepared",
                !ActionButton("Set lock screen background").IsEnabled);
            await WaitForLockPreview();
            Save(window,Path.Combine(directory,"lock-screen-scene-author.png"));
            ActionButton("Set lock screen background").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await WaitForLockPreview();
            check("Windows receives a native-size scene frame with its own author settings while the desktop is unchanged",lockRequests.Count==4&&
                lockRequests[3].Source==new WallpaperLockScreenSource(package,WallpaperLockScreenSourceKind.SceneFrame)&&
                WallpaperLockScreen.DecodePreview(lockRequests[3].Image) is {PixelWidth:1920,PixelHeight:1080}&&
                app.Settings.WallpaperLockProfiles.Single(p=>p.EntryId==scene.Id).Properties["speed"].GetDouble()==.75&&
                app.Settings.WallpaperAssignments.Single(a=>a.EntryId==scene.Id).Properties["speed"].GetDouble()==1.5&&desktop.Images.Count==1);
            if(lockRequests.Count>=3)
            {
                File.WriteAllBytes(Path.Combine(directory,"lock-screen-photo-submitted.png"),lockRequests[0].Image);
                File.WriteAllBytes(Path.Combine(directory,"lock-screen-video-submitted.png"),lockRequests[2].Image);
            }
            window.Height=1040;
            ((Expander)Area("lock-preview-options")).IsExpanded=true;
            ((Expander)Area("lock-windows-options")).IsExpanded=true;
            window.UpdateLayout();
            var lockBrightness=(Slider)Area("Lock screen brightness");
            lockBrightness.Value=62;
            ((Slider)Area("Lock screen blur")).Value=7;
            ((ComboBox)Area("Lock screen image placement")).SelectedItem="Fit";
            ((CheckBox)Area("Show preview widgets")).IsChecked=true;
            window.UpdateLayout();
            check("Lock preview displays the clock and widgets with the independent wallpaper effects",
                Area("wallpaper-preview:lock-clock").IsVisible&&Area("wallpaper-preview:lock-widgets").IsVisible&&
                Area("wallpaper-preview:image") is Image{Stretch:Stretch.Uniform,Effect:System.Windows.Media.Effects.BlurEffect{Radius:7}});
            Save(window,Path.Combine(directory,"lock-screen-appearance.png"));
            ActionButton("Set lock screen background").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for(int attempt=0;attempt<100&&lockRequests.Count<5;attempt++)await Task.Delay(50);
            if(lockRequests.Count==5)File.WriteAllBytes(Path.Combine(directory,"lock-screen-adjusted-submitted.png"),lockRequests[4].Image);
            check("Lock-screen adjustments change the transmitted PNG and leave desktop settings untouched",lockRequests.Count==5&&
                !lockRequests[3].Image.SequenceEqual(lockRequests[4].Image)&&desktop.Images.Count==1);
            ((CheckBox)Area("Preview sign-in screen")).IsChecked=true;
            window.UpdateLayout();
            check("Sign-in preview replaces the clock and widgets without changing Windows",
                Area("wallpaper-preview:sign-in").IsVisible&&!Area("wallpaper-preview:lock-clock").IsVisible&&lockRequests.Count==5);
            Save(window,Path.Combine(directory,"lock-screen-sign-in.png"));
            var showCurrent=(CheckBox)Area("Preview current Windows background");
            showCurrent.IsChecked=true;
            check("Current Windows background is previewed separately with no apply or draft effect",
                !ActionButton("Set lock screen background").IsEnabled&&Area("wallpaper-preview:image") is Image{Source:BitmapSource,Effect:null}&&
                lockBrightness.Value==62&&lockRequests.Count==5);
            showCurrent.IsChecked=false;
            window.Height=750;
            ChooseLock(false);
            Library().SelectedItem=videoEntry;
            await Task.Delay(150);
            ((ComboBox)Area("Wallpaper video playback speed")).SelectedValue=1.25d;
            ((Slider)Area("Wallpaper volume")).Value=35;
            ActionButton("Apply wallpaper").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(150);check("Wallpaper native video requests use an isolated fake surface",desktop.Videos.Count==1);
            check("Video speed and volume are stored independently from the scene",
                app.Settings.WallpaperAssignments.Single().Speed==1.25&&app.Settings.WallpaperAssignments.Single().Volume==.35);
            Save(window,Path.Combine(directory,"wallpapers-video-1000.png"));
            foreach(var width in new[]{640d,480d})
            {
                window.Width=width;window.Height=700;await Task.Delay(120);window.UpdateLayout();Save(window,Path.Combine(directory,$"wallpapers-{width:0}.png"));
                var form=Diagnostics.Descendants(window).OfType<ScrollViewer>().Single(x=>UI.Identity(x)=="Settings form viewport");
                check($"Wallpaper controls fit a {width:0}px settings window",page.ActualWidth<=form.ViewportWidth+1&&page.ActualWidth>0);
                check($"Wallpaper properties move below the collection at {width:0}px",
                    Grid.GetColumn((UIElement)Area("wallpaper-area:properties").Parent)==0&&Grid.GetRow((UIElement)Area("wallpaper-area:properties").Parent)==1);
            }
            manager.Stop();check("Wallpaper Stop releases all isolated video surfaces",desktop.Videos.All(x=>x.Disposed));
            await ProbeNativeVideo(video,directory,check);
            await ProbeLayeredHost(video,check);
            try
            {
                using var timeout=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(10));
                using var frame=new MemoryStream(await WallpaperLockScreen.PrepareAsync(new(video,WallpaperLockScreenSourceKind.VideoFrame),.5,timeout.Token),writable:false);
                var still=new PngBitmapDecoder(frame,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                check("Lock screen prepares a non-empty still PNG from the synthetic video",still.Frames.Count==1&&still.Frames[0].PixelWidth>0);
            }
            catch(Exception error)
            {
                File.WriteAllText(Path.Combine(directory,"lock-screen-frame-error.txt"),error.ToString());
                check("Lock screen prepares a non-empty still PNG from the synthetic video",false);
            }
            File.WriteAllText(Path.Combine(directory,"wallpaper-evidence.json"),JsonSerializer.Serialize(new{RealWallpaperChanges=0,SyntheticImageRequests=desktop.Images.Count,SyntheticVideoRequests=desktop.Videos.Count,FakeEngineLaunches=launches.Count,OriginalImagePreserved=File.Exists(image),OriginalVideoPreserved=File.Exists(video),OriginalProjectPreserved=File.Exists(project)},new JsonSerializerOptions{WriteIndented=true}));
        }
        finally{window.Close();app.Settings.WallpaperLibrary=originalLibrary;app.Settings.WallpaperAssignments=originalAssignments;app.Settings.WallpaperProfiles=originalProfiles;app.Settings.WallpaperLockProfiles=originalLockProfiles;app.Settings.WallpaperEnabled=enabled;app.Settings.WallpaperEnginePath=enginePath;}
        string Argument(string key)
        {
            string[] args=Environment.GetCommandLineArgs();
            int index=Array.IndexOf(args,key);
            return index>=0&&index+1<args.Length?args[index+1]:"";
        }
        string workshop=Argument("--wallpaper-workshop-project");
        if(workshop.Length>0)
            await ShowWorkshopProperties(app,directory,workshop,Argument("--wallpaper-workshop-host"),Argument("--wallpaper-workshop-assets"),check);
    }
    private static async Task ShowWorkshopProperties(App app,string directory,string project,string host,string assets,Action<string,bool> check)
    {
        var settings=app.Settings;
        var entry=WallpaperLibraryService.Import(project);
        var previous=(settings.WallpaperLibrary,settings.WallpaperAssignments,settings.WallpaperProfiles,
            settings.WallpaperEnabled,settings.WallpaperEnginePath,settings.WallpaperSceneHostPath,settings.WallpaperSceneAssetsPath,settings.WallpaperLockProfiles);
        settings.WallpaperLibrary=[entry];settings.WallpaperAssignments=[];settings.WallpaperProfiles=[];
        settings.WallpaperLockProfiles=[];
        settings.WallpaperEnabled=false;settings.WallpaperEnginePath="";
        settings.WallpaperSceneResolution="Display";
        bool bundled=WallpaperSceneHost.Resolve("",AppContext.BaseDirectory).Length>0;
        settings.WallpaperSceneHostPath=bundled?"":host;
        settings.WallpaperSceneAssetsPath=assets;
        var desktop=new WallpaperTests.FakeDesktop();
        desktop.Displays[0]=desktop.Displays[0] with {Bounds=new(0,0,2560,1440)};
        using var manager=new WallpaperController(settings,app.Store.Log,desktop,new WallpaperEngineClient(_=>{},_=>false));
        var window=new SettingsWindow(app){Width=1260,Height=1000};
        try
        {
            window.UseWallpaperDiagnostics(manager);
            byte[]? submitted=null;
            window.UseWallpaperLockScreenDiagnostics((source,png,_)=>{submitted=png;return Task.CompletedTask;},previewScene:true);
            window.OpenCategory("Wallpapers");window.Show();
            await Task.Delay(500);
            var author=Diagnostics.Descendants(window).OfType<Expander>().Single(x=>x.Header?.ToString()==Localization.Text("Wallpaper author settings"));
            author.IsExpanded=true;
            window.UpdateLayout();
            var controls=SettingsWindow.SettingTree(author).OfType<FrameworkElement>()
                .Count(x=>UI.Identity(x).StartsWith("wallpaper-author:",StringComparison.Ordinal));
            var play=Diagnostics.Descendants(window).OfType<Button>().Single(x=>UI.Identity(x)=="Play scene in MayBi");
            check("The actual Workshop project exposes typed author controls and MayBi playback with no external engine",
                controls>20&&play.IsEnabled&&!manager.EngineReady);
            Save(window,Path.Combine(directory,"wallpapers-workshop-real-properties.png"));
            play.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("Scene Apply starts the local renderer without using a saved helper path",
                bundled&&settings.WallpaperSceneHostPath==""&&desktop.Scenes.Count==1&&
                settings.WallpaperAssignments.Single().NativeSceneApproved);
            foreach(var group in SettingsWindow.SettingTree(author).OfType<Expander>())
                if(group.Header?.ToString()=="Environement")group.IsExpanded=true;
            window.UpdateLayout();
            var viewport=Diagnostics.Descendants(window).OfType<ScrollViewer>().Single(x=>UI.Identity(x)=="Settings form viewport");
            double authorOffset=author.TranslatePoint(new Point(0,0),viewport).Y+viewport.VerticalOffset;
            viewport.ScrollToVerticalOffset(Math.Max(0,authorOffset-16));
            await Task.Delay(180);
            window.UpdateLayout();
            Save(window,Path.Combine(directory,"wallpapers-workshop-author-controls.png"));
            var preview=Diagnostics.Descendants(window).OfType<Image>().Single(x=>UI.Identity(x)=="wallpaper-preview:image");
            for(int attempt=0;attempt<240&&preview.Source is not BitmapSource{PixelWidth:2560};attempt++)await Task.Delay(50);
            check("Lost Landscape uses a 2560×1440 desktop preview from SceneHost",
                preview.Source is BitmapSource{PixelWidth:2560,PixelHeight:1440});
            viewport.ScrollToTop();
            window.UpdateLayout();
            Save(window,Path.Combine(directory,"wallpapers-workshop-sharp-preview.png"));
            var destination=Diagnostics.Descendants(window).OfType<ComboBox>().Single(x=>UI.Identity(x)=="Wallpaper destination");
            destination.SelectedValue=true;
            var applyLock=Diagnostics.Descendants(window).OfType<Button>().Single(x=>UI.Identity(x)=="Set lock screen background");
            for(int attempt=0;attempt<240&&!applyLock.IsEnabled;attempt++)await Task.Delay(50);
            window.UpdateLayout();
            preview=Diagnostics.Descendants(window).OfType<Image>().Single(x=>UI.Identity(x)=="wallpaper-preview:image");
            var lockAuthor=Diagnostics.Descendants(window).OfType<Expander>().Single(x=>x.Header?.ToString()==Localization.Text("Wallpaper author settings"));
            var lockBitmap=preview.Source as BitmapSource;
            int lockFields=SettingsWindow.SettingTree(lockAuthor).OfType<FrameworkElement>()
                .Count(x=>UI.Identity(x).StartsWith("wallpaper-author:",StringComparison.Ordinal));
            File.WriteAllText(Path.Combine(directory,"lock-screen-lost-landscape-preview.json"),JsonSerializer.Serialize(new
            {
                FrameWidth=lockBitmap?.PixelWidth,FrameHeight=lockBitmap?.PixelHeight,
                AuthorControls=lockFields,AuthorVisible=lockAuthor.IsVisible,ApplyEnabled=applyLock.IsEnabled
            }));
            check("Lost Landscape lock screen previews a 2560×1440 SceneHost frame and exposes author settings",
                applyLock.IsEnabled&&lockAuthor.IsVisible&&lockFields>20&&lockBitmap is {PixelWidth:2560,PixelHeight:1440});
            Save(window,Path.Combine(directory,"lock-screen-lost-landscape.png"));
            var previewMotion=Diagnostics.Descendants(window).OfType<Button>().Single(x=>UI.Identity(x)=="Preview scene animation");
            previewMotion.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for(int attempt=0;attempt<240&&preview.Source is not WriteableBitmap;attempt++)await Task.Delay(50);
            string FrameHash(WriteableBitmap bitmap)
            {
                int stride=bitmap.PixelWidth*4;
                byte[] sample=new byte[stride*bitmap.PixelHeight];
                bitmap.CopyPixels(sample,stride,0);
                return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(sample));
            }
            string? first=preview.Source is WriteableBitmap start?FrameHash(start):null;
            bool advancing=false;
            for(int i=0;i<12&&first!=null&&!advancing;i++)
            {
                await Task.Delay(140);
                advancing=preview.Source is WriteableBitmap next&&FrameHash(next)!=first;
            }
            check("Lost Landscape animation renders changing frames inside the lock screen preview",advancing&&submitted==null);
            if(advancing)Save(window,Path.Combine(directory,"lock-screen-scene-animation.png"));
            if(UI.Identity(previewMotion)=="Stop scene preview")previewMotion.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("Stopping scene motion restores the Windows still preview",preview.Source==lockBitmap&&applyLock.IsEnabled);
            var hideClock=Diagnostics.Descendants(window).OfType<Button>().Single(x=>UI.Identity(x)=="Hide the scene clock");
            bool couldHide=hideClock.IsVisible&&hideClock.IsEnabled;
            hideClock.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for(int attempt=0;attempt<240&&!applyLock.IsEnabled;attempt++)await Task.Delay(50);
            window.UpdateLayout();
            check("Lost Landscape can hide the scene clock and date for the Windows clock",
                couldHide&&!hideClock.IsEnabled&&applyLock.IsEnabled);
            Save(window,Path.Combine(directory,"lock-screen-lost-landscape-windows-clock.png"));
            if(applyLock.IsEnabled)applyLock.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for(int attempt=0;attempt<240&&submitted==null&&!applyLock.IsEnabled;attempt++)await Task.Delay(50);
            check("Lost Landscape delivers the same native-size frame to the isolated lock screen backend",
                submitted!=null&&WallpaperLockScreen.DecodePreview(submitted) is {PixelWidth:2560,PixelHeight:1440}&&
                settings.WallpaperLockProfiles.SingleOrDefault(profile=>profile.EntryId==entry.Id) is {} profile&&
                profile.Properties["day"].GetString()=="2"&&profile.Properties["clock"].GetString()=="2");
            if(submitted!=null)File.WriteAllBytes(Path.Combine(directory,"lock-screen-lost-landscape-frame.png"),submitted);
        }
        finally
        {
            window.Close();
            (settings.WallpaperLibrary,settings.WallpaperAssignments,settings.WallpaperProfiles,
                settings.WallpaperEnabled,settings.WallpaperEnginePath,settings.WallpaperSceneHostPath,settings.WallpaperSceneAssetsPath,settings.WallpaperLockProfiles)=previous;
        }
    }
    private static double Contrast(Brush? foreground,Brush? background)
    {
        if(foreground is not SolidColorBrush ink||background is not SolidColorBrush fill)return 0;
        static double Luminance(Color c){static double Linear(byte value){double v=value/255d;return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);}return .2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);}
        double a=Luminance(ink.Color),b=Luminance(fill.Color);return (Math.Max(a,b)+.05)/(Math.Min(a,b)+.05);
    }
    private static async Task ProbeNativeVideo(string video,string directory,Action<string,bool> check)
    {
        // Same WPF/Windows decoding component as the desktop renderer, in an ordinary
        // isolated test window: no WorkerW request, no SetParent and no desktop changes.
        var media=new MediaElement{LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Manual,Volume=0,IsMuted=true,Stretch=Stretch.Uniform};var result=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        media.MediaOpened+=(_,_)=>result.TrySetResult(media.NaturalVideoWidth==32&&media.NaturalVideoHeight==32);media.MediaFailed+=(_,args)=>{File.WriteAllText(Path.Combine(directory,"native-video-error.txt"),args.ErrorException?.ToString()??"Unknown decoder failure");result.TrySetResult(false);};
        var stage=new Window{Title="MayBi isolated video decoder check",Width=320,Height=200,ShowActivated=false,ShowInTaskbar=false,Content=media,Background=Brushes.Black};
        try
        {
            stage.Show();media.Source=new Uri(video,UriKind.Absolute);media.Play();var finished=await Task.WhenAny(result.Task,Task.Delay(5000));bool opened=finished==result.Task&&await result.Task;
            await Task.Delay(350);TimeSpan position=media.Position;check("Wallpaper Windows video decoder opens and advances a synthetic local video",opened&&position>TimeSpan.Zero);media.Pause();TimeSpan before=media.Position;await Task.Delay(200);check("Wallpaper paused WPF video stops advancing",!opened||Math.Abs((media.Position-before).TotalMilliseconds)<100);
        }
        finally{media.Stop();media.Close();media.Source=null;stage.Close();}
    }
    private static async Task ProbeLayeredHost(string video,Action<string,bool> check)
    {
        // Exercise the real host/renderer code under an owned synthetic HWND. This
        // never discovers Progman, sends its protocol message or touches Explorer.
        var stage=new Window{Title="MayBi isolated layered host check",Width=320,Height=200,Left=0,Top=0,WindowStyle=WindowStyle.None,ShowActivated=false,ShowInTaskbar=false,Background=Brushes.Black};
        DesktopVideoWindow? surface=null;long handle=0;Exception? failure=null;
        try
        {
            stage.Show();var parent=new System.Windows.Interop.WindowInteropHelper(stage).Handle;
            surface=DesktopVideoWindow.CreateIsolated(video,new WallpaperMonitor("synthetic-owned-parent","Synthetic native host",0,new System.Drawing.Rectangle(0,0,320,200),true),parent,ex=>failure=ex);
            handle=surface.Snapshot.WindowHandle;
            check("Wallpaper opaque layered host owns a live WPF child renderer",surface.LayeredChildRenderer&&surface.Alive&&surface.Snapshot.ParentHandle==parent.ToInt64()&&!surface.Snapshot.AttachedToDesktop);
            for(int i=0;i<40&&!surface.Snapshot.Opened&&failure==null;i++)await Task.Delay(100);
            await Task.Delay(250);check("Wallpaper layered child renderer opens and advances synthetic video",failure==null&&surface.Snapshot.Opened&&surface.Snapshot.PositionSeconds>0);
            surface.SetPaused(true);double paused=surface.Snapshot.PositionSeconds;await Task.Delay(200);check("Wallpaper layered child renderer holds video position on pause",surface.Snapshot.Paused&&Math.Abs(surface.Snapshot.PositionSeconds-paused)<.1);
        }
        finally
        {
            surface?.Dispose();check("Wallpaper native host disposal destroys its owned HWND",handle!=0&&!DesktopVideoWindow.IsHandleAlive(handle));stage.Close();
        }
    }
    private static void Save(FrameworkElement element,string path)
    {
        element.UpdateLayout();int width=(int)Math.Ceiling(element.ActualWidth),height=(int)Math.Ceiling(element.ActualHeight);if(width<1||height<1)return;
        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bitmap.Render(element);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var output=File.Create(path);encoder.Save(output);
    }
    private static void SyntheticImage(string path)
    {
        var drawing=new DrawingVisual();using(var context=drawing.RenderOpen())
        {
            context.DrawRectangle(new LinearGradientBrush(Color.FromRgb(32,65,78),Color.FromRgb(150,183,174),90),null,new Rect(0,0,640,360));
            context.DrawGeometry(new SolidColorBrush(Color.FromArgb(80,210,226,218)),null,Geometry.Parse("M0,260 C180,180 300,330 640,210 L640,360 L0,360Z"));
        }
        var bitmap=new RenderTargetBitmap(640,360,96,96,PixelFormats.Pbgra32);bitmap.Render(drawing);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(path);encoder.Save(stream);
    }
    private static void SyntheticVideo(string path)
    {
        // Tiny uncompressed AVI, generated here instead of using a real user's clip.
        const int size=32,frames=30,fps=15,frameBytes=size*size*3;
        using var stream=File.Create(path);using var writer=new BinaryWriter(stream);
        void Four(string value)=>writer.Write(System.Text.Encoding.ASCII.GetBytes(value));
        long Chunk(string id){Four(id);long length=stream.Position;writer.Write(0);return length;}
        void End(long position){long end=stream.Position;stream.Position=position;writer.Write((int)(end-position-4));stream.Position=end;if((stream.Position&1)!=0)writer.Write((byte)0);}
        Four("RIFF");long riff=stream.Position;writer.Write(0);Four("AVI ");long header=Chunk("LIST");Four("hdrl");long avih=Chunk("avih");
        foreach(int n in new[]{1000000/fps,frameBytes*fps,0,0x10,frames,0,1,frameBytes,size,size,0,0,0,0})writer.Write(n);End(avih);
        long strl=Chunk("LIST");Four("strl");long strh=Chunk("strh");Four("vids");Four("DIB ");writer.Write(0);writer.Write((short)0);writer.Write((short)0);foreach(int n in new[]{0,1,fps,0,frames,frameBytes,-1,0})writer.Write(n);foreach(short n in new short[]{0,0,size,size})writer.Write(n);End(strh);
        long format=Chunk("strf");writer.Write(40);writer.Write(size);writer.Write(size);writer.Write((short)1);writer.Write((short)24);foreach(int n in new[]{0,frameBytes,0,0,0,0})writer.Write(n);End(format);End(strl);End(header);
        long movi=Chunk("LIST");Four("movi");long moviOrigin=stream.Position-4;var offsets=new List<int>();
        for(int frame=0;frame<frames;frame++){offsets.Add((int)(stream.Position-moviOrigin));long chunk=Chunk("00db");for(int y=0;y<size;y++)for(int x=0;x<size;x++){writer.Write((byte)(frame*6));writer.Write((byte)(y*7));writer.Write((byte)(x*7));}End(chunk);}End(movi);
        long index=Chunk("idx1");foreach(int offset in offsets){Four("00db");writer.Write(0x10);writer.Write(offset);writer.Write(frameBytes);}End(index);End(riff);
    }
}
