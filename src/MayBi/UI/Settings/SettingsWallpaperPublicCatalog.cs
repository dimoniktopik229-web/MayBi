using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private Func<SteamWorkshopBrowseOptions,CancellationToken,Task<IReadOnlyList<SteamWorkshopPublicItem>>>? workshopBrowseOverride;
    private Func<Uri,CancellationToken,Task<byte[]>>? workshopPreviewOverride;
    internal void UseWorkshopCatalogDiagnostics(
        Func<string,string,int,CancellationToken,Task<IReadOnlyList<SteamWorkshopPublicItem>>> browse,
        Func<Uri,CancellationToken,Task<byte[]>> preview)
    {
        workshopBrowseOverride=(options,token)=>browse(options.Query,options.Type,options.Page,token);
        workshopPreviewOverride=preview;
    }
    internal void UseWorkshopCatalogDiagnostics(
        Func<SteamWorkshopBrowseOptions,CancellationToken,Task<IReadOnlyList<SteamWorkshopPublicItem>>> browse,
        Func<Uri,CancellationToken,Task<byte[]>> preview)
    {
        workshopBrowseOverride=browse;
        workshopPreviewOverride=preview;
    }

    private static Border WorkshopBadge(string text,HorizontalAlignment side)
    {
        var label=UI.Caption(text,10,Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.Bone);
        return new Border{Child=label,HorizontalAlignment=side,VerticalAlignment=VerticalAlignment.Top,Margin=new(6),Padding=new(7,2,7,3),
            CornerRadius=new(8),Background=Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.FloatingSurface};
    }
    // 38 → "38", 12 400 → "12,4 тыс.", 1 200 000 → "1,2 млн".
    private static string CompactCount(long value)=>value switch
    {
        >=1_000_000=>(value/1_000_000d).ToString("0.#",CultureInfo.CurrentCulture)+" "+Localization.Text("M"),
        >=1_000=>(value/1_000d).ToString("0.#",CultureInfo.CurrentCulture)+" "+Localization.Text("K"),
        _=>value.ToString(CultureInfo.CurrentCulture)
    };
    private StackPanel WallpaperPublicCatalogControls(TextBox selectedWorkshopInput,
        Func<string,CancellationToken,Task<bool>> importDownloaded,CancellationToken pageCancellation,WallpaperController manager)
    {
        var body = new StackPanel();
        var query = new TextBox { MaxLength = 256, Margin = new(0, 6, 0, 8) };
        UI.LocalizedName(query, "Public Workshop search phrase or item ID");
        var searchLabel=UI.Caption("Public Workshop search phrase or item ID",12,UI.Muted);
        searchLabel.Margin=new(0,8,0,0);
        var type = new ComboBox { SelectedValuePath = "Tag", Margin = new(0, 0, 8, 8), MinWidth = 150 };
        UI.LocalizedName(type, "Workshop wallpaper type");
        foreach (var (id, label) in new[] { ("", "All wallpaper types"), ("Scene", "Scene"), ("Video", "Video"), ("Web", "Web"), ("Application", "Application") })
            type.Items.Add(new ComboBoxItem { Tag = id, Content = Localization.Text(label) });
        type.SelectedIndex = 0;
        var sort = new ComboBox { SelectedValuePath="Tag",MinWidth=148,Margin=new(0,0,8,8) };
        UI.LocalizedName(sort,"Workshop order");
        foreach(var (id,label) in new[]{(SteamWorkshopSort.Relevance,"Recommended order"),(SteamWorkshopSort.Popular,"Trending"),
            (SteamWorkshopSort.Recent,"Newest"),(SteamWorkshopSort.MostSubscribed,"Most subscribed")})
            sort.Items.Add(new ComboBoxItem{Tag=id,Content=Localization.Text(label)});
        sort.SelectedIndex=0;
        ComboBox Filter(string caption,string all,IEnumerable<string> values)
        {
            var filter=new ComboBox { SelectedValuePath="Tag",MinWidth=145,MaxWidth=205,Margin=new(0,0,8,7) };
            UI.LocalizedName(filter,caption);
            filter.Items.Add(new ComboBoxItem{Tag="",Content=Localization.Text(all)});
            foreach(string value in values)filter.Items.Add(new ComboBoxItem{Tag=value,Content=Localization.Text(value)});
            filter.SelectedIndex=0;
            return filter;
        }
        var genre=Filter("Workshop genre","All genres",SteamWorkshopPublicCatalog.Genres);
        var resolution=Filter("Workshop resolution","All resolutions",SteamWorkshopPublicCatalog.Resolutions);
        var feature=Filter("Workshop features","All features",SteamWorkshopPublicCatalog.Features);
        var filters=new WrapPanel();
        filters.Children.Add(genre);filters.Children.Add(resolution);filters.Children.Add(feature);
        var reset=UI.CaptionButton("Clear Workshop filters",()=>{});
        filters.Children.Add(reset);
        var advanced=new Expander{Header=Localization.Text("More Workshop filters"),Content=filters,Margin=new(0,3,0,7)};
        WallpaperArea(advanced,"workshop-catalog-filters","More Workshop filters");
        var search = UI.CaptionButton("Search public Workshop", () => { });
        var retry = UI.CaptionButton("Retry Workshop search", () => { }); retry.Visibility=Visibility.Collapsed;
        var controls = new WrapPanel(); controls.Children.Add(type); controls.Children.Add(sort); controls.Children.Add(search);controls.Children.Add(retry);
        var cards = new WrapPanel { Margin = new(0, 8, 0, 8) };
        // Quick genres: one click instead of opening the filters.
        var genreChips=new WrapPanel{Margin=new(0,2,0,4)};
        WallpaperArea(genreChips,"workshop-genre-chips","Popular genres");
        // Download queue: items opened in Steam are watched until Steam finishes and then added to the library.
        var queue=new StackPanel{Visibility=Visibility.Collapsed,Margin=new(0,4,0,8)};
        WallpaperArea(queue,"workshop-download-queue","Downloads");
        var queueRows=new StackPanel();
        var queueTitle=UI.Caption("Downloads",13,SettingsTheme.Bone);queueTitle.FontWeight=FontWeights.SemiBold;queueTitle.Margin=new(0,0,0,6);
        queue.Children.Add(new Border{Padding=new(12,10,12,6),CornerRadius=new(10),Background=SettingsTheme.Card,BorderBrush=SettingsTheme.Line,BorderThickness=new(1),
            Child=new StackPanel{Children={queueTitle,queueRows}}});
        var waiting=new Dictionary<string,CancellationTokenSource>();
        WallpaperArea(cards,"workshop-catalog-cards","Explore Steam Workshop");
        var status = UI.Caption("Reading public Workshop results…", 11, UI.Muted); Accessibility.Live(status);
        var selection=new StackPanel{Margin=new(0,12,0,6)};
        var preview=new Image{Height=210,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Stretch};
        var previewLabel=UI.Caption("No Workshop preview is available.",11,UI.Muted);
        previewLabel.HorizontalAlignment=HorizontalAlignment.Center;previewLabel.VerticalAlignment=VerticalAlignment.Center;
        var previewHost=new Grid{ClipToBounds=true};
        previewHost.Children.Add(preview);previewHost.Children.Add(previewLabel);
        var previewWell=new Border{Child=previewHost,Background=SettingsTheme.Card,CornerRadius=new(8),ClipToBounds=true};
        WallpaperArea(previewWell,"workshop-selection-preview","Workshop wallpaper preview");
        var titleHeading=UI.Text("",16,SettingsTheme.Bone);
        titleHeading.FontWeight=FontWeights.SemiBold;titleHeading.TextWrapping=TextWrapping.Wrap;
        var metadata=UI.Text("",11,UI.Muted);metadata.TextWrapping=TextWrapping.Wrap;
        var description=UI.Text("",12,SettingsTheme.Bone);description.TextWrapping=TextWrapping.Wrap;
        var descriptionScroll=new ScrollViewer
        {
            Content=description,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=88,Margin=new(0,6,0,7)
        };
        var open = UI.CaptionButton("Open selected item in Steam", () => { },true); open.IsEnabled = false;
        MayFinderAppearance.Preserve(open);
        open.Loaded+=(_,_)=>open.Foreground=WallpaperButtonInk(open.Background);
        var import=UI.CaptionButton("Add downloaded wallpaper",()=>{});import.IsEnabled=false;
        var scenePreviewAction=UI.CaptionButton("Preview installed scene",()=>{});
        scenePreviewAction.Visibility=Visibility.Collapsed;
        var scenePreviewNote=UI.Caption("Scene previews run the installed project's scripts in the MayBi renderer.",11,UI.Muted);
        scenePreviewNote.Visibility=Visibility.Collapsed;
        var itemActions=new WrapPanel();
        itemActions.Children.Add(open);itemActions.Children.Add(import);itemActions.Children.Add(scenePreviewAction);
        var itemStatus=UI.Caption("",11,UI.Muted);Accessibility.Live(itemStatus);
        var details=new StackPanel();
        details.Children.Add(titleHeading);details.Children.Add(metadata);details.Children.Add(descriptionScroll);
        details.Children.Add(itemActions);details.Children.Add(scenePreviewNote);details.Children.Add(itemStatus);
        var inspector=new Grid();
        inspector.ColumnDefinitions.Add(new());inspector.ColumnDefinitions.Add(new());
        inspector.RowDefinitions.Add(new(){Height=GridLength.Auto});inspector.RowDefinitions.Add(new(){Height=GridLength.Auto});
        inspector.Children.Add(previewWell);inspector.Children.Add(details);selection.Children.Add(inspector);
        var previous = UI.CaptionButton("Previous page", () => { }); previous.IsEnabled = false;
        var next = UI.CaptionButton("Next page", () => { }); next.IsEnabled = false;
        var pageLabel = UI.Caption("", 11, UI.Muted);
        var paging = new WrapPanel(); paging.Children.Add(previous); paging.Children.Add(next); paging.Children.Add(pageLabel);
        var results=new Grid();
        results.ColumnDefinitions.Add(new());results.ColumnDefinitions.Add(new());
        results.RowDefinitions.Add(new(){Height=GridLength.Auto});results.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var gallery=new StackPanel{Children={cards,paging}};
        results.Children.Add(gallery);results.Children.Add(selection);
        SteamWorkshopPublicItem? selectedItem = null;
        Button? selectedButton=null;
        CancellationTokenSource? selectedPreviewRequest=null;
        bool copying=false,suppressFilters=false;
        CancellationTokenSource? searching = null;
        int currentPage = 1;
        SteamWorkshopBrowseOptions? failedRequest=null;
        bool hasNextPage=false;
        bool started = false;
        Func<SteamWorkshopBrowseOptions,CancellationToken,Task<IReadOnlyList<SteamWorkshopPublicItem>>>? browse=
            app.DiagnosticMode?workshopBrowseOverride:SteamWorkshopPublicCatalog.BrowseAsync;
        var getPreview=app.DiagnosticMode?workshopPreviewOverride:SteamWorkshopPublicCatalog.PreviewAsync;
        var artworkCache=new Dictionary<Uri,byte[]>();
        const int MaxArtworkBytes=32*1024*1024;
        int artworkBytes=0;
        WallpaperEntry? installedPreview=null;
        ImageSource? fallbackArtwork=null;
        bool previewSuspended=false;
        Image? hoverImage=null;ImageSource? hoverStill=null;
        Border? hoverBadge=null;
        CancellationTokenSource? hoverRequest=null;
        Action? resumeSelectedPreview=null;
        WallpaperInlinePreview cardMotion=null!;
        cardMotion=new WallpaperInlinePreview(frame=>{if(hoverImage!=null)hoverImage.Source=frame;},error=>{app.Store.Log(error);MarkStatic();});
        var approvedScenes=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var motionPreview=new WallpaperInlinePreview(source=>
        {
            preview.Source=source;previewLabel.Visibility=Visibility.Collapsed;
        },error=>
        {
            if(fallbackArtwork!=null)preview.Source=fallbackArtwork;
            app.Store.Log(error);Accessibility.Announce(itemStatus,Localization.Text("Could not play this wallpaper preview. The cover is shown when available."));
        });
        async Task PlayInstalledScene(WallpaperEntry entry)
        {
            string package=WallpaperLibraryService.PackagePath(entry);
            string executable=manager.ResolveSceneHost(Draft.WallpaperSceneHostPath);
            if(package.Length==0||executable.Length==0)return;
            var values=app.Settings.WallpaperAssignments.FirstOrDefault(a=>a.EntryId==entry.Id&&a.NativeSceneApproved)?.Properties;
            await motionPreview.PlaySceneAsync(executable,package,manager.ResolveSceneAssets(Draft.WallpaperSceneAssetsPath),values,960,540,pageCancellation);
        }
        scenePreviewAction.Click+=async(_,_)=>
        {
            if(Draft.ReduceMotion||installedPreview is not {} entry)return;
            approvedScenes.Add(entry.Path);scenePreviewNote.Visibility=Visibility.Collapsed;
            await PlayInstalledScene(entry);
        };
        void StopSelectedPreview(){motionPreview.Stop();}
        void OnPreviewDeactivated(object? sender,EventArgs e){previewSuspended=true;selectedPreviewRequest?.Cancel();StopSelectedPreview();StopCardMotion();}
        void OnPreviewActivated(object? sender,EventArgs e){previewSuspended=false;if(body.IsVisible)resumeSelectedPreview?.Invoke();}
        Deactivated+=OnPreviewDeactivated;Activated+=OnPreviewActivated;
        body.IsVisibleChanged+=(_,_)=>{if(!body.IsVisible){selectedPreviewRequest?.Cancel();StopSelectedPreview();}else if(!previewSuspended)resumeSelectedPreview?.Invoke();};
        body.Unloaded+=(_,_)=>{motionPreview.Dispose();Deactivated-=OnPreviewDeactivated;Activated-=OnPreviewActivated;};

        void ArrangeInspector()
        {
            bool wide=inspector.ActualWidth>=620*Accessibility.TextScale;
            inspector.ColumnDefinitions[0].Width=new(1,GridUnitType.Star);
            inspector.ColumnDefinitions[1].Width=wide?new(1,GridUnitType.Star):new(0);
            Grid.SetColumn(details,wide?1:0);Grid.SetRow(details,wide?0:1);
            details.Margin=new Thickness(wide?14:0,wide?0:10,0,0);
        }
        inspector.SizeChanged+=(_,_)=>ArrangeInspector();
        void ArrangeResults()
        {
            bool split=results.ActualWidth>=720*Accessibility.TextScale&&selection.IsVisible;
            results.ColumnDefinitions[0].Width=new(1,GridUnitType.Star);
            results.ColumnDefinitions[1].Width=split?new(.62,GridUnitType.Star):new(0);
            Grid.SetColumn(selection,split?1:0);Grid.SetRow(selection,0);
            Grid.SetRow(gallery,split?0:1);
            selection.Margin=new Thickness(split?12:0,12,0,6);
        }
        results.SizeChanged+=(_,_)=>ArrangeResults();
        selection.IsVisibleChanged+=(_,_)=>ArrangeResults();
        ArrangeInspector();
        ArrangeResults();
        selection.Visibility=Visibility.Collapsed;
        // Animated covers play while the pointer is on a card; one at a time, from the bytes already loaded.
        void StopCardMotion(bool resume=false)
        {
            hoverRequest?.Cancel();hoverRequest=null;cardMotion.Stop();
            if(hoverImage==null)return;
            hoverImage.Source=hoverStill;
            hoverImage=null;hoverStill=null;hoverBadge=null;
            if(resume&&body.IsVisible&&!previewSuspended)resumeSelectedPreview?.Invoke();
        }
        void MarkStatic()
        {
            if(hoverBadge!=null)hoverBadge.Visibility=Visibility.Visible;
            StopCardMotion(true);
        }
        async void PlayCard(SteamWorkshopPublicItem item,Image image,Border badge,bool remoteMotion,string localMotion)
        {
            if(Draft.ReduceMotion||previewSuspended||!body.IsVisible||ReferenceEquals(hoverImage,image)||
                badge.Visibility==Visibility.Visible||!remoteMotion&&localMotion.Length==0)return;
            StopCardMotion();
            selectedPreviewRequest?.Cancel();StopSelectedPreview();
            using var request=CancellationTokenSource.CreateLinkedTokenSource(pageCancellation);
            hoverRequest=request;hoverImage=image;hoverStill=image.Source;hoverBadge=badge;
            try
            {
                if(localMotion.Length>0&&WallpaperLibraryService.Kind(localMotion)=="Video")cardMotion.PlayVideo(localMotion);
                else
                {
                    byte[] bytes=localMotion.Length>0?await WallpaperPreviewFrames.ReadGifAsync(localMotion,request.Token):
                        artworkCache.TryGetValue(item.Preview!,out var cached)?cached:await getPreview!(item.Preview!,request.Token);
                    request.Token.ThrowIfCancellationRequested();
                    if(!await cardMotion.ShowImageAsync(bytes,request.Token)&&ReferenceEquals(hoverRequest,request))MarkStatic();
                }
            }
            catch(OperationCanceledException){}
            catch(Exception ex){if(ReferenceEquals(hoverRequest,request)){app.Store.Log(ex);MarkStatic();}}
            finally{if(ReferenceEquals(hoverRequest,request))hoverRequest=null;}
        }
        body.IsVisibleChanged+=(_,_)=>{if(!body.IsVisible)StopCardMotion();};
        body.Unloaded+=(_,_)=>StopCardMotion();
        async Task<bool> LoadPreviewAsync(SteamWorkshopPublicItem item, Image image, SemaphoreSlim slots,int maxSize,CancellationToken token,Action<bool>? motionKnown=null)
        {
            if (item.Preview == null||getPreview==null) return false;
            try
            {
                await slots.WaitAsync(token);
                try
                {
                    if(!artworkCache.TryGetValue(item.Preview,out var bytes))
                    {
                        bytes=await getPreview(item.Preview,token);
                        token.ThrowIfCancellationRequested();
                        if(!artworkCache.ContainsKey(item.Preview))
                        {
                            if(bytes.Length+artworkBytes>MaxArtworkBytes)
                            {
                                artworkCache.Clear();
                                artworkBytes=0;
                            }
                            if(bytes.Length<=MaxArtworkBytes)
                            {
                                artworkCache.Add(item.Preview,bytes);
                                artworkBytes+=bytes.Length;
                            }
                        }
                    }
                    if(ReferenceEquals(image,preview))
                    {
                        await motionPreview.ShowImageAsync(bytes,token,!Draft.ReduceMotion&&!previewSuspended&&body.IsVisible);
                        token.ThrowIfCancellationRequested();return true;
                    }
                    var (bitmap,animated) = await Task.Run(() =>
                    {
                        using var stream = new MemoryStream(bytes, false);
                        var metadata = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.OnDemand);
                        if (metadata.Frames.Count == 0) throw new InvalidDataException("Workshop preview has no frames.");
                        var frame = metadata.Frames[0];
                        int width = frame.PixelWidth;
                        int height = frame.PixelHeight;
                        if (width < 1 || height < 1 || (long)width * height > 40_000_000)
                            throw new InvalidDataException("Unsupported Workshop preview dimensions.");
                        stream.Position = 0;
                        var decoded = new BitmapImage(); decoded.BeginInit(); decoded.CacheOption = BitmapCacheOption.OnLoad;
                        if (width >= height) decoded.DecodePixelWidth = Math.Min(width,maxSize);
                        else decoded.DecodePixelHeight = Math.Min(height,maxSize);
                        decoded.StreamSource = stream; decoded.EndInit(); decoded.Freeze();
                        return (decoded,WallpaperPreviewFrames.CanAnimateGif(metadata,bytes.Length));
                    }, token);
                    token.ThrowIfCancellationRequested(); image.Source = bitmap;motionKnown?.Invoke(animated);
                    return true;
                }
                finally { slots.Release(); }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { app.Store.Log(ex); }
            return false;
        }
        var largePreviewGate=new SemaphoreSlim(1);
        async Task ShowSelected(SteamWorkshopPublicItem item,Button button,bool resume=false)
        {
            selectedPreviewRequest?.Cancel();StopSelectedPreview();
            installedPreview=null;fallbackArtwork=null;scenePreviewAction.Visibility=scenePreviewNote.Visibility=Visibility.Collapsed;
            using var request=CancellationTokenSource.CreateLinkedTokenSource(pageCancellation);
            selectedPreviewRequest=request;
            if(selectedButton!=null)selectedButton.BorderBrush=SettingsTheme.Line;
            selectedButton=button;
            selectedButton.BorderBrush=SettingsTheme.NeutralAccent;
            selectedItem=item;
            selectedWorkshopInput.Text=item.Id;
            open.IsEnabled=true;import.IsEnabled=!copying;
            selection.Visibility=Visibility.Visible;
            preview.Source=null;
            previewLabel.Text=Localization.Text(item.Preview!=null?"Loading Workshop preview…":"No Workshop preview is available.");
            previewLabel.Visibility=Visibility.Visible;
            titleHeading.Text=item.Title;
            var summary=new List<string>{Localization.Text(item.Type)};
            summary.Add(Localization.Text("Workshop item ID")+" "+item.Id);
            if(item.UpdatedAt is {} date)summary.Add(date.ToLocalTime().ToString("d",CultureInfo.CurrentCulture));
            if(item.Subscriptions is {} count)summary.Add(Localization.Text("Workshop subscribers")+" "+count.ToString("N0",CultureInfo.CurrentCulture));
            if(item.Favorites is {} favorites)summary.Add(Localization.Text("Workshop favorites")+" "+favorites.ToString("N0",CultureInfo.CurrentCulture));
            metadata.Text=string.Join(" · ",summary);
            if(item.Tags.Length>0)metadata.Text+=Environment.NewLine+item.Tags;
            description.Text=item.Description;
            descriptionScroll.Visibility=item.Description.Length==0?Visibility.Collapsed:Visibility.Visible;
            descriptionScroll.ScrollToTop();
            itemStatus.Text="";
            if(!resume)selection.BringIntoView();
            try
            {
                bool loaded=await LoadPreviewAsync(item,preview,largePreviewGate,1080,request.Token);
                if(!ReferenceEquals(selectedPreviewRequest,request)||request.IsCancellationRequested)return;
                previewLabel.Visibility=loaded?Visibility.Collapsed:Visibility.Visible;
                if(!loaded)previewLabel.Text=Localization.Text("No Workshop preview is available.");
                fallbackArtwork=preview.Source;
                // Only an already downloaded, manifest-verified Steam item is
                // considered. Browsing never subscribes or downloads a project.
                var local=await FindLocal(item,request.Token);
                if(!ReferenceEquals(selectedPreviewRequest,request)||request.IsCancellationRequested)return;
                installedPreview=local;
                if(local?.Kind=="Video"&&!Draft.ReduceMotion&&!previewSuspended&&body.IsVisible)motionPreview.PlayVideo(local.Path);
                else if(local?.Kind=="Engine"&&WallpaperLibraryService.PackagePath(local).Length>0&&
                    manager.ResolveSceneHost(Draft.WallpaperSceneHostPath).Length>0)
                {
                    scenePreviewAction.Visibility=Visibility.Visible;
                    scenePreviewAction.IsEnabled=!Draft.ReduceMotion;
                    bool approved=approvedScenes.Contains(local.Path)||app.Settings.WallpaperAssignments.Any(a=>a.EntryId==local.Id&&a.NativeSceneApproved);
                    scenePreviewNote.Visibility=approved?Visibility.Collapsed:Visibility.Visible;
                    if(approved&&!Draft.ReduceMotion&&!previewSuspended&&body.IsVisible)_=PlayInstalledScene(local);
                }
            }
            catch(OperationCanceledException)when(request.IsCancellationRequested){}
            catch(Exception error){if(!request.IsCancellationRequested){app.Store.Log(error);Accessibility.Announce(itemStatus,Localization.Text("Could not play this wallpaper preview. The cover is shown when available."));}}
            finally{if(ReferenceEquals(selectedPreviewRequest,request))selectedPreviewRequest=null;}
        }

        resumeSelectedPreview=()=>{if(selectedItem is {} item&&selectedButton is {} button)_=ShowSelected(item,button,true);};

        async Task<WallpaperEntry?> FindLocal(SteamWorkshopPublicItem item,CancellationToken token)
        {
            var entry=app.Settings.WallpaperLibrary.FirstOrDefault(local=>local.WorkshopId==item.Id&&File.Exists(local.Path));
            return entry!=null||app.DiagnosticMode?entry:await Task.Run(()=>(WallpaperEntry?)WallpaperLibraryService.FindDownloaded(
                WallpaperLibraryService.InstalledSteamRoots(),item.Id,token),token);
        }

        async Task LoadCard(SteamWorkshopPublicItem item,Button button,Image image,Border badge,SemaphoreSlim slots,CancellationToken token)
        {
            bool animated=false;
            await LoadPreviewAsync(item,image,slots,320,token,value=>animated=value);
            string path="";
            try
            {
                token.ThrowIfCancellationRequested();
                if((!animated||item.Type=="Video")&&await FindLocal(item,token) is {} entry)
                    path=WallpaperPreviewFrames.MotionPath(entry);
            }
            catch(OperationCanceledException){return;}
            catch(Exception error){app.Store.Log(error);}
            if(token.IsCancellationRequested)return;
            badge.Visibility=animated||path.Length>0?Visibility.Collapsed:Visibility.Visible;
            button.MouseEnter+=(_,_)=>PlayCard(item,image,badge,animated,path);
            if(button.IsMouseOver)PlayCard(item,image,badge,animated,path);
        }

        async Task BrowseAsync(int page,SteamWorkshopBrowseOptions? repeat=null)
        {
            if(browse==null)return;
            started=true;
            searching?.Cancel();
            using var request = CancellationTokenSource.CreateLinkedTokenSource(pageCancellation); searching = request;
            previous.IsEnabled = false; next.IsEnabled = false;
            retry.Visibility=Visibility.Collapsed;
            Accessibility.Announce(status, Localization.Text("Reading public Workshop results…"));
            var options=repeat??new SteamWorkshopBrowseOptions(query.Text,(string?)type.SelectedValue??"",page,
                sort.SelectedValue is SteamWorkshopSort order?order:SteamWorkshopSort.Relevance,
                (string?)genre.SelectedValue??"",(string?)resolution.SelectedValue??"",(string?)feature.SelectedValue??"");
            try
            {
                var items = await browse(options,request.Token);
                request.Token.ThrowIfCancellationRequested();
                selectedPreviewRequest?.Cancel();StopSelectedPreview();installedPreview=null;
                scenePreviewAction.Visibility=scenePreviewNote.Visibility=Visibility.Collapsed;
                StopCardMotion();cards.Children.Clear(); selectedItem = null; selectedButton=null; open.IsEnabled = false;import.IsEnabled=false;
                selection.Visibility=Visibility.Collapsed;preview.Source=null;
                failedRequest=null;
                currentPage = page; pageLabel.Text = Localization.Text("Page") + " " + page;
                hasNextPage=page < 1000 && items.Count == 12;
                previous.IsEnabled = page > 1; next.IsEnabled = hasNextPage;
                Accessibility.Announce(status, Localization.Text(items.Count == 0 ?
                    "No public items were found. Try another search or filter." :
                    "Select a wallpaper, then open Steam to subscribe."));
                using var slots = new SemaphoreSlim(4);
                var previews = new List<Task>();
                foreach (var item in items)
                {
                    var image = new Image { Width = 204, Height = 115, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center };
                    var card = new StackPanel { Width = 204 };
                    var art=new Grid();art.Children.Add(image);
                    if(app.Settings.WallpaperLibrary.Any(e=>e.WorkshopId==item.Id))art.Children.Add(WorkshopBadge("In library",HorizontalAlignment.Left));
                    else if(waiting.ContainsKey(item.Id))art.Children.Add(WorkshopBadge("Downloading",HorizontalAlignment.Left));
                    var still=WorkshopBadge("Static preview",HorizontalAlignment.Left);
                    still.VerticalAlignment=VerticalAlignment.Bottom;still.Visibility=Visibility.Collapsed;
                    art.Children.Add(still);
                    card.Children.Add(new Border{Child=art,CornerRadius=new(8),Background=SettingsTheme.Card,ClipToBounds=true});
                    var title = UI.Text(item.Title,12);title.Margin=new(0,5,0,2);title.TextTrimming=TextTrimming.CharacterEllipsis;
                    card.Children.Add(title);
                    string kind=Localization.Text(item.Type);
                    if(item.Subscriptions is {} subscribers)kind+=" · "+Localization.Format("{0} subscribers",CompactCount(subscribers));
                    var subtitle = UI.Caption(kind, 10, UI.Muted); card.Children.Add(subtitle);
                    var button = new Button { Content = card, Margin = new(0, 0, 8, 8), Padding = new(5), Background = SettingsTheme.CardRaised,
                        Foreground = SettingsTheme.Bone, BorderBrush = SettingsTheme.Line, HorizontalContentAlignment = HorizontalAlignment.Left,
                        ToolTip = item.Title + Environment.NewLine + item.Tags };
                    UI.Named(button, item.Title);
                    button.Click += async (_, _) => {StopCardMotion();await ShowSelected(item,button);};
                    button.MouseLeave+=(_,_)=>{if(ReferenceEquals(hoverImage,image))StopCardMotion(true);};
                    cards.Children.Add(button);
                    previews.Add(LoadCard(item,button,image,still,slots,request.Token));
                }
                await Task.WhenAll(previews);
            }
            catch (OperationCanceledException)
            {
                if (!pageCancellation.IsCancellationRequested && !request.IsCancellationRequested)
                {
                    failedRequest=options;retry.Visibility=Visibility.Visible;
                    Accessibility.Announce(status, Localization.Text("Public Workshop request timed out. Try again or open the official Workshop."));
                }
            }
            catch (Exception ex)
            {
                app.Store.Log(ex);
                if (!pageCancellation.IsCancellationRequested && !request.IsCancellationRequested)
                {
                    failedRequest=options;retry.Visibility=Visibility.Visible;
                    Accessibility.Announce(status, Localization.Text("Public Workshop search is unavailable. Try an exact item ID or use the official Workshop."));
                }
            }
            finally
            {
                if(ReferenceEquals(searching,request))
                {
                    searching=null;
                    if(!pageCancellation.IsCancellationRequested)
                    {
                        previous.IsEnabled=currentPage>1;
                        next.IsEnabled=hasNextPage;
                    }
                }
            }
        }

        foreach(string genreName in new[]{"","Anime","Landscape","Nature","Abstract","Cyberpunk","Fantasy","Relaxing","Pixel art","Sci-Fi"})
        {
            var chip=new Button{Content=UI.Caption(genreName.Length==0?"All genres":genreName,12,SettingsTheme.Bone),Tag=genreName,Padding=new(11,5,11,5),Margin=new(0,0,6,6),
                Background=Brushes.Transparent,BorderBrush=SettingsTheme.Line,BorderThickness=new(1),Cursor=Cursors.Hand,Template=WallpaperPillTemplate()};
            WallpaperArea(chip,"workshop-genre:"+(genreName.Length==0?"all":genreName),genreName.Length==0?"All genres":genreName);
            chip.Click+=(_,_)=>genre.SelectedValue=genreName;
            genreChips.Children.Add(chip);
        }
        void MarkGenre()
        {
            foreach(Button chip in genreChips.Children)
                chip.Background=Equals(chip.Tag,(string?)genre.SelectedValue??"")?SettingsTheme.SelectionSurface:Brushes.Transparent;
        }
        genre.SelectionChanged+=(_,_)=>MarkGenre();MarkGenre();
        void ShowQueue()=>queue.Visibility=queueRows.Children.Count>0?Visibility.Visible:Visibility.Collapsed;
        // Opening an item in Steam starts watching it: once Steam has it, it joins the library on its own.
        void Watch(SteamWorkshopPublicItem item)
        {
            if(waiting.ContainsKey(item.Id)||app.Settings.WallpaperLibrary.Any(e=>e.WorkshopId==item.Id))return;
            var row=new Grid{Margin=new(0,0,0,6)};
            row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            var text=new StackPanel();
            var name=UI.Text(item.Title,12,SettingsTheme.Bone);name.TextTrimming=TextTrimming.CharacterEllipsis;
            var state=UI.Caption("Subscribe in Steam; MayBi adds it when the download finishes.",11,UI.Muted);Accessibility.Live(state);
            var bar=new ProgressBar{IsIndeterminate=true,Height=3,Margin=new(0,5,12,0),Foreground=SettingsTheme.NeutralAccent,Background=SettingsTheme.Line,BorderThickness=new(0)};
            text.Children.Add(name);text.Children.Add(state);text.Children.Add(bar);
            var action=UI.CaptionButton("Cancel",()=>{});
            Grid.SetColumn(action,1);action.VerticalAlignment=VerticalAlignment.Center;
            row.Children.Add(text);row.Children.Add(action);
            queueRows.Children.Add(row);ShowQueue();
            async Task Run()
            {
                using var watch=CancellationTokenSource.CreateLinkedTokenSource(pageCancellation);
                waiting[item.Id]=watch;
                bar.Visibility=Visibility.Visible;bar.IsIndeterminate=true;
                action.Content=UI.Caption("Cancel",12);
                Accessibility.Announce(state,Localization.Text("Subscribe in Steam; MayBi adds it when the download finishes."));
                string outcome="timeout";
                try
                {
                    var until=DateTime.UtcNow.AddMinutes(10);
                    while(DateTime.UtcNow<until)
                    {
                        if(await importDownloaded(item.Id,watch.Token)){outcome="added";break;}
                        await Task.Delay(TimeSpan.FromSeconds(5),watch.Token);
                    }
                }
                catch(OperationCanceledException){outcome="cancelled";}
                catch(Exception error){app.Store.Log(error);outcome="failed";}
                finally{waiting.Remove(item.Id);}
                if(pageCancellation.IsCancellationRequested)return;
                bar.Visibility=Visibility.Collapsed;
                Accessibility.Announce(state,Localization.Text(outcome switch
                {
                    "added"=>"Added to the library. Find it in My wallpapers.",
                    "cancelled"=>"Stopped watching. Steam keeps downloading on its own.",
                    "failed"=>"Could not add this wallpaper. Check that Steam finished downloading it, then try again.",
                    _=>"Steam did not finish in 10 minutes. Check Steam downloads, then try again."
                }));
                if(outcome=="added"){action.Content=UI.Caption("Hide",12);}
                else action.Content=UI.Caption("Try again",12);
            }
            action.Click+=async(_,_)=>
            {
                if(waiting.TryGetValue(item.Id,out var running)){running.Cancel();return;}
                if(state.Text==Localization.Text("Added to the library. Find it in My wallpapers.")){queueRows.Children.Remove(row);ShowQueue();return;}
                await Run();
            };
            _=Run();
        }
        search.Click += async (_, _) => await BrowseAsync(1);
        retry.Click += async (_, _) => {if(failedRequest is {} failed)await BrowseAsync(failed.Page,failed);};
        query.KeyDown += async (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; await BrowseAsync(1); } };
        var checkFilters=new[]{type,sort,genre,resolution,feature};
        foreach(var filter in checkFilters)
            filter.SelectionChanged+=async(_,_)=>{if(started&&!suppressFilters)await BrowseAsync(1);};
        reset.Click+=async(_,_)=>
        {
            suppressFilters=true;
            foreach(var filter in checkFilters)filter.SelectedIndex=0;
            suppressFilters=false;
            await BrowseAsync(1);
        };
        previous.Click += async (_, _) => await BrowseAsync(currentPage - 1);
        next.Click += async (_, _) => await BrowseAsync(currentPage + 1);
        body.IsVisibleChanged += async (_, _) => { if (body.IsVisible && !started && !pageCancellation.IsCancellationRequested) { started = true; await BrowseAsync(1); } };
        open.Click += (_, _) =>
        {
            if (selectedItem == null||app.DiagnosticMode) return;
            try { using var steam=Process.Start(new ProcessStartInfo(WallpaperLibraryService.WorkshopUri(selectedItem.Id).AbsoluteUri) { UseShellExecute = true }); Watch(selectedItem); }
            catch (Exception ex) { app.Store.Log(ex); Accessibility.Announce(status, Localization.Text("Could not open Steam. Open the official Workshop with the selected item ID.")); }
        };
        import.Click+=async(_,_)=>
        {
            if(copying||selectedItem is not {} item)return;
            copying=true;import.IsEnabled=false;
            Accessibility.Announce(itemStatus,Localization.Text("Checking Steam for this download…"));
            try
            {
                bool added=await importDownloaded(item.Id,pageCancellation);
                if(!pageCancellation.IsCancellationRequested&&ReferenceEquals(selectedItem,item))
                    Accessibility.Announce(itemStatus,Localization.Text(added?"Downloaded wallpaper added to the library.":
                        "Open this item in Steam, subscribe and let Steam finish downloading it."));
            }
            catch(OperationCanceledException){}
            catch(Exception error)
            {
                app.Store.Log(error);
                if(!pageCancellation.IsCancellationRequested&&ReferenceEquals(selectedItem,item))
                    Accessibility.Announce(itemStatus,Localization.Text("Could not import this Workshop wallpaper."));
            }
            finally{copying=false;if(!pageCancellation.IsCancellationRequested)import.IsEnabled=selectedItem!=null;}
        };
        body.Unloaded+=(_,_)=>{artworkCache.Clear();artworkBytes=0;};
        body.Children.Add(searchLabel);body.Children.Add(query);body.Children.Add(controls);body.Children.Add(genreChips);body.Children.Add(advanced);
        body.Children.Add(queue);body.Children.Add(status);body.Children.Add(results);
        return body;
    }
}
