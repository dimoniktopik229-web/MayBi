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
using System.Windows.Controls.Primitives;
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

    // 38 → "38", 12 400 → "12,4 тыс.", 1 200 000 → "1,2 млн".
    private static string CompactCount(long value)=>value switch
    {
        >=1_000_000=>(value/1_000_000d).ToString("0.#",CultureInfo.CurrentCulture)+" "+Localization.Text("M"),
        >=1_000=>(value/1_000d).ToString("0.#",Localization.DisplayCulture)+" "+Localization.Text("K"),
        _=>value.ToString(CultureInfo.CurrentCulture)
    };
    private StackPanel WallpaperPublicCatalogControls(TextBox selectedWorkshopInput,
        Func<string,CancellationToken,Task<bool>> importDownloaded,CancellationToken pageCancellation,WallpaperController manager)
    {
        var body = new StackPanel();
        var query=new TextBox{MaxLength=256};
        UI.LocalizedName(query,"Public Workshop search phrase or item ID");
        ComboBox Choice<T>(string caption,double width,params (T Id,string Label)[] choices)
        {
            var box=new ComboBox{SelectedValuePath="Tag",Width=width*Accessibility.TextScale,VerticalAlignment=VerticalAlignment.Center};
            UI.LocalizedName(box,caption);
            foreach(var (id,label) in choices)box.Items.Add(new ComboBoxItem{Tag=id,Content=Localization.Text(label)});
            box.SelectedIndex=0;
            return box;
        }
        var sort=Choice("Workshop order",150,(SteamWorkshopSort.Popular,"Popular¦workshop"),(SteamWorkshopSort.Recent,"Newest first¦workshop"),
            (SteamWorkshopSort.MostSubscribed,"Most downloaded¦workshop"),(SteamWorkshopSort.Relevance,"By the words¦workshop"));
        var period=Choice("Workshop period",128,(30,"In a month¦workshop"),(7,"In a week¦workshop"),(365,"In a year¦workshop"),(-1,"All the time¦workshop"));
        period.IsEnabledChanged+=(_,_)=>period.Opacity=period.IsEnabled?1:.5;
        var openWorkshop=StartPill("Browse Steam Workshop","Open in Steam¦workshop",()=>
        {
            if(app.DiagnosticMode)return;
            try{using var steam=Process.Start(new ProcessStartInfo("steam://url/SteamWorkshopPage/431960"){UseShellExecute=true});}
            catch(Exception ex) when(ex is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                app.Store.Log(ex);
                try{using var web=Process.Start(new ProcessStartInfo("https://steamcommunity.com/app/431960/workshop/"){UseShellExecute=true});}
                catch(Exception error){app.Store.Log(error);}
            }
        });
        var types=new WallpaperFilterGroup("type","Type¦wallpaper",2,("Scene","Scene"),("Video","Video"),("Web","Web¦workshop"),("Application","Application¦workshop"));
        var ages=new WallpaperFilterGroup("age","Age¦workshop",1,("Everyone","For everyone¦workshop"),("Questionable","Questionable¦workshop"),("Mature","Adults only¦workshop")){Usual=["Everyone"]};
        var sizes=new WallpaperFilterGroup("resolution","Resolution¦workshop",1,("mine","Fits my screen¦workshop"),("1920 x 1080","1920 × 1080"),("2560 x 1440","2560 × 1440"),("3840 x 2160","3840 × 2160"),
            ("Ultrawide","Ultrawide¦workshop"),("Dual","Two monitors¦workshop"),("Portrait","Vertical¦workshop"));
        var genres=new WallpaperFilterGroup("genre","Category¦workshop",2,("Nature","Nature"),("Anime","Anime"),("Animal","Animals¦workshop"),("Game","Games¦workshop"),
            ("Landscape","Landscapes¦workshop"),("Technology","Technology¦workshop"),("Sci-Fi","Science fiction¦workshop"),("Fantasy","Fantasy¦workshop"),("Cyberpunk","Cyberpunk"),("Vehicle","Cars¦workshop"),
            ("Music","Music"),("Relaxing","Calm¦workshop"),("Abstract","Abstract¦workshop"),("Pixel art","Pixels¦workshop"),("Retro","Retro¦workshop"),("Memes","Memes¦workshop"));
        var features=new WallpaperFilterGroup("feature","They can¦workshop",1,("Audio responsive","Move to music¦workshop"),("Customizable","Change colors and details¦workshop"),("Media Integration","Show what is playing¦workshop"));
        var only=new WallpaperFilterGroup("only","Only¦workshop",1,("Approved","Approved by Steam¦workshop"),("missing","Not downloaded yet¦workshop"));
        var filters=new WallpaperFilterCard("workshop-filters","Workshop filters",types,ages,sizes,genres,features,only);
        var retry=UI.CaptionButton("Retry Workshop search",()=>{});retry.Visibility=Visibility.Collapsed;retry.HorizontalAlignment=HorizontalAlignment.Left;
        // Three cards in a row while they fit, never narrower than their button.
        var cards=new UniformGrid{Columns=3,VerticalAlignment=VerticalAlignment.Top};
        cards.SizeChanged+=(_,args)=>{if(args.WidthChanged)cards.Columns=Math.Clamp((int)(args.NewSize.Width/(168*Accessibility.TextScale)),1,3);};
        // Download queue: items opened in Steam are watched until Steam finishes and then added to the library.
        var queue=new StackPanel{Visibility=Visibility.Collapsed,Margin=new(0,4,0,8)};
        WallpaperArea(queue,"workshop-download-queue","Downloads");
        var queueRows=new StackPanel();
        var queueTitle=UI.Caption("Downloads",13,SettingsTheme.Bone);queueTitle.FontWeight=FontWeights.SemiBold;queueTitle.Margin=new(0,0,0,6);
        queue.Children.Add(new Border{Padding=new(14,11,14,7),CornerRadius=new(18),Background=SettingsTheme.CardRaised,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1),
            Child=new StackPanel{Children={queueTitle,queueRows}}});
        var waiting=new Dictionary<string,CancellationTokenSource>();
        var chosenTags=new WrapPanel();WallpaperArea(chosenTags,"workshop-chosen","Chosen filters");
        var found=UI.Text("",12,SettingsTheme.Quiet);found.VerticalAlignment=VerticalAlignment.Top;found.Margin=new(12,5,2,0);
        // The button of each card on the page, so it follows the download.
        var cardStates=new Dictionary<string,Action>();
        WallpaperArea(cards,"workshop-catalog-cards","Explore Steam Workshop");
        var status=UI.Caption("Reading public Workshop results…", 11, UI.Muted); Accessibility.Live(status);
        var selection=new Border{Margin=new(0,0,0,12),Padding=new(14),CornerRadius=new(18),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=SettingsTheme.Card};
        var preview=new Image{MaxHeight=210,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Stretch};
        var previewLabel=UI.Caption("No Workshop preview is available.",11,UI.Muted);
        previewLabel.HorizontalAlignment=HorizontalAlignment.Center;previewLabel.VerticalAlignment=VerticalAlignment.Center;
        var previewHost=new Grid{ClipToBounds=true};
        previewHost.Children.Add(preview);previewHost.Children.Add(previewLabel);
        var previewWell=new Border{Child=previewHost,Background=SettingsTheme.Card,CornerRadius=new(8),ClipToBounds=true,VerticalAlignment=VerticalAlignment.Top};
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
        WallpaperAccentButton(open,"Download¦workshop");open.Padding=new(16,7,16,8);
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
        inspector.Children.Add(previewWell);inspector.Children.Add(details);selection.Child=inspector;
        var more=UI.CaptionButton("Show more¦workshop",()=>{});more.HorizontalAlignment=HorizontalAlignment.Center;more.Margin=new(0,4,0,8);more.Visibility=Visibility.Collapsed;
        WallpaperArea(more,"workshop-more","Show more¦workshop");
        SteamWorkshopPublicItem? selectedItem = null;
        Border? selectedCard=null;
        CancellationTokenSource? selectedPreviewRequest=null;
        bool copying=false;
        CancellationTokenSource? searching = null;
        int currentPage = 1;
        SteamWorkshopBrowseOptions? failedRequest=null;
        bool started=false;
        int filterVersion=0;
        Func<SteamWorkshopBrowseOptions,CancellationToken,Task<IReadOnlyList<SteamWorkshopPublicItem>>>? browse=
            app.DiagnosticMode?workshopBrowseOverride:SteamWorkshopPublicCatalog.BrowseAsync;
        var getPreview=app.DiagnosticMode?workshopPreviewOverride:SteamWorkshopPublicCatalog.PreviewAsync;
        var artworkCache=new WorkshopArtworkCache();
        WallpaperEntry? installedPreview=null;
        ImageSource? fallbackArtwork=null;
        bool previewSuspended=false;
        Image? hoverImage=null;ImageSource? hoverStill=null;
        // Covers that turned out not to move are not tried again.
        var still=new HashSet<string>(StringComparer.Ordinal);string hoverId="";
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
            bool wide=inspector.ActualWidth>=500*Accessibility.TextScale;
            inspector.ColumnDefinitions[0].Width=new(1,GridUnitType.Star);
            inspector.ColumnDefinitions[1].Width=wide?new(1,GridUnitType.Star):new(0);
            Grid.SetColumn(details,wide?1:0);Grid.SetRow(details,wide?0:1);
            details.Margin=new Thickness(wide?14:0,wide?0:10,0,0);
        }
        inspector.SizeChanged+=(_,_)=>ArrangeInspector();
        ArrangeInspector();
        selection.Visibility=Visibility.Collapsed;
        // Animated covers play while the pointer is on a card; one at a time, from the bytes already loaded.
        void StopCardMotion(bool resume=false)
        {
            hoverRequest?.Cancel();hoverRequest=null;cardMotion.Stop();
            if(hoverImage==null)return;
            hoverImage.Source=hoverStill;
            hoverImage=null;hoverStill=null;hoverId="";
            if(resume&&body.IsVisible&&!previewSuspended)resumeSelectedPreview?.Invoke();
        }
        void MarkStatic()
        {
            if(hoverId.Length>0)still.Add(hoverId);
            StopCardMotion(true);
        }
        async void PlayCard(SteamWorkshopPublicItem item,Image image,bool remoteMotion,string localMotion)
        {
            if(Draft.ReduceMotion||previewSuspended||!body.IsVisible||ReferenceEquals(hoverImage,image)||
                still.Contains(item.Id)||!remoteMotion&&localMotion.Length==0)return;
            StopCardMotion();
            selectedPreviewRequest?.Cancel();StopSelectedPreview();
            using var request=CancellationTokenSource.CreateLinkedTokenSource(pageCancellation);
            hoverRequest=request;hoverImage=image;hoverStill=image.Source;hoverId=item.Id;
            try
            {
                if(localMotion.Length>0&&WallpaperLibraryService.Kind(localMotion)=="Video")cardMotion.PlayVideo(localMotion);
                else
                {
                    byte[] bytes=localMotion.Length>0?await WallpaperPreviewFrames.ReadGifAsync(localMotion,request.Token):
                        artworkCache.TryGet(item.Preview!,out var cached)?cached!:await getPreview!(item.Preview!,request.Token);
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
                    await artworkCache.Load(item.Preview,getPreview,Decode,token);
                    return true;
                }
                finally { slots.Release(); }

                async Task Decode(byte[] bytes)
                {
                    if(ReferenceEquals(image,preview))
                    {
                        await motionPreview.ShowImageAsync(bytes,token,!Draft.ReduceMotion&&!previewSuspended&&body.IsVisible);
                        return;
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
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { app.Store.Log(ex); }
            return false;
        }
        var largePreviewGate=new SemaphoreSlim(1);
        async Task ShowSelected(SteamWorkshopPublicItem item,Border card,bool resume=false)
        {
            selectedPreviewRequest?.Cancel();StopSelectedPreview();
            installedPreview=null;fallbackArtwork=null;scenePreviewAction.Visibility=scenePreviewNote.Visibility=Visibility.Collapsed;
            using var request=CancellationTokenSource.CreateLinkedTokenSource(pageCancellation);
            selectedPreviewRequest=request;
            if(selectedCard!=null)selectedCard.BorderBrush=SettingsTheme.LineSoft;
            selectedCard=card;
            selectedCard.BorderBrush=SettingsTheme.NeutralAccent;
            selectedItem=item;
            selectedWorkshopInput.Text=item.Id;
            open.IsEnabled=!InLibrary(item)&&!waiting.ContainsKey(item.Id);import.IsEnabled=!copying&&!InLibrary(item);
            selection.Visibility=Visibility.Visible;
            preview.Source=null;
            previewLabel.Text=Localization.Text(item.Preview!=null?"Loading Workshop preview…":"No Workshop preview is available.");
            previewLabel.Visibility=Visibility.Visible;
            titleHeading.Text=item.Title;
            // Steam names its tags in English; the ones offered as filters already have a name here.
            string TagName(string tag)=>new[]{types,ages,genres,features}.SelectMany(group=>group.Choices).FirstOrDefault(choice=>choice.Id.Equals(tag,StringComparison.OrdinalIgnoreCase)) is {Label:{Length:>0} label}?Localization.Text(label):tag;
            var summary=new List<string>{Localization.Text(item.Type)};
            summary.Add(Localization.Text("Workshop item ID")+" "+item.Id);
            if(item.UpdatedAt is {} date)summary.Add(date.ToLocalTime().ToString("d",CultureInfo.CurrentCulture));
            if(item.Subscriptions is {} count)summary.Add(Localization.Text("Workshop subscribers")+" "+count.ToString("N0",Localization.DisplayCulture));
            if(item.Favorites is {} favorites)summary.Add(Localization.Text("Workshop favorites")+" "+favorites.ToString("N0",Localization.DisplayCulture));
            metadata.Text=string.Join(" · ",summary);
            if(item.Tags.Length>0)metadata.Text+=Environment.NewLine+string.Join(", ",item.Tags.Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).Select(TagName));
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

        resumeSelectedPreview=()=>{if(selectedItem is {} item&&selectedCard is {} card)_=ShowSelected(item,card,true);};

        async Task<WallpaperEntry?> FindLocal(SteamWorkshopPublicItem item,CancellationToken token)
        {
            var entry=app.Settings.WallpaperLibrary.FirstOrDefault(local=>local.WorkshopId==item.Id&&File.Exists(local.Path));
            return entry!=null||app.DiagnosticMode?entry:await Task.Run(()=>(WallpaperEntry?)WallpaperLibraryService.FindDownloaded(
                WallpaperLibraryService.InstalledSteamRoots(),item.Id,token),token);
        }

        async Task LoadCard(SteamWorkshopPublicItem item,Border card,Image image,SemaphoreSlim slots,CancellationToken token)
        {
            bool animated=false;
            await LoadPreviewAsync(item,image,slots,480,token,value=>animated=value);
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
            card.MouseEnter+=(_,_)=>PlayCard(item,image,animated,path);
            if(card.IsMouseOver)PlayCard(item,image,animated,path);
        }

        bool InLibrary(SteamWorkshopPublicItem item)=>app.Settings.WallpaperLibrary.Any(entry=>entry.WorkshopId==item.Id);
        // Steam downloads after "Subscribe"; MayBi opens the item there and waits for the files.
        void Download(SteamWorkshopPublicItem item)
        {
            if(app.DiagnosticMode)return;
            try{using var steam=Process.Start(new ProcessStartInfo(WallpaperLibraryService.WorkshopUri(item.Id).AbsoluteUri){UseShellExecute=true});Watch(item);}
            catch(Exception ex){app.Store.Log(ex);Accessibility.Announce(status,Localization.Text("Could not open Steam. Open the official Workshop with the selected item ID."));}
        }
        (Border Card,Image Art) ItemCard(SteamWorkshopPublicItem item)
        {
            var image=new Image{Stretch=Stretch.UniformToFill,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            var badge=new Border{Child=new TextBlock{Text=Localization.Text(item.Type is "Web" or "Application"?item.Type+"¦workshop":item.Type),FontSize=11*Accessibility.TextScale,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White},
                Background=UI.Brush("#A6141414"),CornerRadius=new(9),Padding=new(8,2,8,3),Margin=new(8),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false};
            var art=new Grid{Background=SettingsTheme.IconSurface,Children={image,badge}};
            art.SizeChanged+=(_,args)=>
            {
                if(args.WidthChanged)art.Height=Math.Round(args.NewSize.Width*.52);
                art.Clip=new RectangleGeometry(new Rect(0,0,args.NewSize.Width,args.NewSize.Height+24),17,17);
            };
            var look=UI.CaptionButton(item.Title,()=>{});look.Content=art;look.Padding=new(0);look.BorderThickness=new(0);look.Background=Brushes.Transparent;look.MinHeight=0;look.MinWidth=0;
            look.HorizontalContentAlignment=HorizontalAlignment.Stretch;look.VerticalContentAlignment=VerticalAlignment.Stretch;look.Cursor=Cursors.Hand;look.Tag=new CornerRadius(17,17,0,0);
            look.ToolTip=item.Title+(item.Tags.Length>0?Environment.NewLine+item.Tags:"");
            MayFinderAppearance.Preserve(look);System.Windows.Automation.AutomationProperties.SetName(look,item.Title);
            var title=UI.Text(item.Title,13,SettingsTheme.Bone);title.FontWeight=FontWeights.SemiBold;title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;
            var facts=new List<string>();
            if(item.Subscriptions is {} people)facts.Add(CompactCount(people));
            if(item.FileSize is >0 and var bytes)facts.Add(Localization.Format("{0} MB",(bytes/1048576d).ToString(bytes<10485760?"0.#":"0",CultureInfo.CurrentCulture)));
            var line=UI.Text(string.Join(" · ",facts),11.5,SettingsTheme.Quiet);line.Margin=new(0,2,0,8);line.TextWrapping=TextWrapping.NoWrap;line.TextTrimming=TextTrimming.CharacterEllipsis;
            var get=UI.CaptionButton("Download¦workshop",()=>Download(item));
            get.HorizontalAlignment=HorizontalAlignment.Stretch;get.Padding=new(8,5,8,6);get.Margin=new(0);
            System.Windows.Automation.AutomationProperties.SetAutomationId(get,"workshop-get:"+item.Id);
            void State()
            {
                bool have=InLibrary(item),busy=waiting.ContainsKey(item.Id);
                WallpaperAccentButton(get,have?"✓ In the library¦workshop":busy?"Downloading…¦workshop":"Download¦workshop");
                get.Tag=new CornerRadius(9);get.FontSize=12.5*Accessibility.TextScale;
                // "In the library" is news rather than a dead button: it stays fully readable and cannot be pressed.
                get.IsEnabled=!busy;get.IsHitTestVisible=get.Focusable=!have;
                if(have||busy){get.Background=SettingsTheme.CardRaised;get.Foreground=have?SettingsTheme.Bone:SettingsTheme.Quiet;}
                System.Windows.Automation.AutomationProperties.SetName(get,Localization.Text(have?"✓ In the library¦workshop":busy?"Downloading…¦workshop":"Download¦workshop")+": "+item.Title);
                if(ReferenceEquals(selectedItem,item)){open.IsEnabled=!have&&!busy;import.IsEnabled=!copying&&!have;}
            }
            State();cardStates[item.Id]=State;
            var card=new Border{Child=new StackPanel{Children={look,new StackPanel{Margin=new(11,9,11,11),Children={title,line,get}}}},Margin=new(0,0,10,10),CornerRadius=new(18),
                BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=SettingsTheme.Card};
            MayFinderAppearance.Preserve(card);WallpaperArea(card,"workshop-item:"+item.Id,item.Title);
            look.Click+=async(_,_)=>{StopCardMotion();await ShowSelected(item,card);};
            card.MouseLeave+=(_,_)=>{if(ReferenceEquals(hoverImage,image))StopCardMotion(true);};
            return (card,image);
        }
        string[] Sizes(string choice)
        {
            if(SteamWorkshopPublicCatalog.Resolutions.Contains(choice))return [choice];
            if(choice!="mine")return SteamWorkshopPublicCatalog.Resolutions.Where(name=>name.StartsWith(choice,StringComparison.Ordinal)).ToArray();
            var screen=(manager.Monitors().FirstOrDefault(monitor=>monitor.Primary)??manager.Monitors().FirstOrDefault())?.Bounds;
            return screen is {Width:>0,Height:>0} area?SteamWorkshopPublicCatalog.ForScreen(area.Width,area.Height):[];
        }
        SteamWorkshopBrowseOptions Options(int page)
        {
            var order=sort.SelectedValue is SteamWorkshopSort chosen?chosen:SteamWorkshopSort.Popular;
            // Typed words are looked up by meaning first; the order is the person's choice as soon as they pick one.
            var parts=new[]
            {
                SteamWorkshopPublicCatalog.AnyOf(SteamWorkshopPublicCatalog.Types,types.Chosen),
                SteamWorkshopPublicCatalog.AnyOf(SteamWorkshopPublicCatalog.Ages,ages.Chosen),
                SteamWorkshopPublicCatalog.AnyOf(SteamWorkshopPublicCatalog.Resolutions,sizes.Chosen.SelectMany(Sizes).Distinct().ToArray()),
                SteamWorkshopPublicCatalog.AnyOf(SteamWorkshopPublicCatalog.Genres,genres.Chosen)
            };
            return new(query.Text,"",page,order)
            {
                Days=order==SteamWorkshopSort.Popular&&period.SelectedValue is int days?days:0,
                Required=parts.SelectMany(part=>part.Required).Concat(features.Chosen).Concat(only.Chosen.Where(id=>id!="missing")).ToArray(),
                Excluded=parts.SelectMany(part=>part.Excluded).ToArray()
            };
        }

        async Task BrowseAsync(int page,SteamWorkshopBrowseOptions? repeat=null)
        {
            if(browse==null)return;
            started=true;
            searching?.Cancel();
            using var request=CancellationTokenSource.CreateLinkedTokenSource(pageCancellation);searching=request;
            more.IsEnabled=false;retry.Visibility=Visibility.Collapsed;
            status.Visibility=Visibility.Visible;
            Accessibility.Announce(status,Localization.Text("Reading public Workshop results…"));
            var options=repeat??Options(page);
            int? total=null;
            try
            {
                var items=await browse(options with{Found=count=>total=count},request.Token);
                request.Token.ThrowIfCancellationRequested();
                if(page==1)
                {
                    selectedPreviewRequest?.Cancel();StopSelectedPreview();installedPreview=null;
                    scenePreviewAction.Visibility=scenePreviewNote.Visibility=Visibility.Collapsed;
                    StopCardMotion();cards.Children.Clear();cardStates.Clear();selectedItem=null;selectedCard=null;open.IsEnabled=import.IsEnabled=false;
                    selection.Visibility=Visibility.Collapsed;preview.Source=null;
                }
                failedRequest=null;currentPage=page;
                found.Text=total is {} count?Localization.Format("Found: {0}¦workshop",count.ToString("N0",Localization.DisplayCulture)):"";
                more.Visibility=page<1000&&items.Count==SteamWorkshopPublicCatalog.PageSize?Visibility.Visible:Visibility.Collapsed;
                var shown=items.Where(item=>!cardStates.ContainsKey(item.Id)&&(!only.Chosen.Contains("missing")||!InLibrary(item))).ToArray();
                Accessibility.Announce(status,cards.Children.Count+shown.Length>0?"":
                    Localization.Text(more.IsVisible?"Everything on this page is already in the library. Show more.":"No public items were found. Try another search or filter."));
                status.Visibility=status.Text.Length>0?Visibility.Visible:Visibility.Collapsed;
                using var slots=new SemaphoreSlim(4);
                var previews=new List<Task>();
                foreach(var item in shown)
                {
                    var (card,image)=ItemCard(item);
                    cards.Children.Add(card);
                    previews.Add(LoadCard(item,card,image,slots,request.Token));
                }
                more.IsEnabled=true;
                await Task.WhenAll(previews);
            }
            catch(OperationCanceledException)
            {
                if(!pageCancellation.IsCancellationRequested&&!request.IsCancellationRequested)
                    Failed("Public Workshop request timed out. Try again or open the official Workshop.");
            }
            catch(Exception ex)
            {
                app.Store.Log(ex);
                if(!pageCancellation.IsCancellationRequested&&!request.IsCancellationRequested)
                    Failed("Public Workshop search is unavailable. Try an exact item ID or use the official Workshop.");
            }
            finally
            {
                if(ReferenceEquals(searching,request)){searching=null;more.IsEnabled=true;}
            }
            void Failed(string text)
            {
                failedRequest=options;retry.Visibility=status.Visibility=Visibility.Visible;
                Accessibility.Announce(status,Localization.Text(text));
            }
        }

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
            void Mark(){if(cardStates.TryGetValue(item.Id,out var refresh))refresh();}
            async Task Run()
            {
                using var watch=CancellationTokenSource.CreateLinkedTokenSource(pageCancellation);
                waiting[item.Id]=watch;Mark();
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
                Mark();
                bar.Visibility=Visibility.Collapsed;
                Accessibility.Announce(state,Localization.Text(outcome switch
                {
                    "added"=>"Added to the library.",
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
                if(state.Text==Localization.Text("Added to the library.")){queueRows.Children.Remove(row);ShowQueue();return;}
                await Run();
            };
            _=Run();
        }
        retry.Click+=async(_,_)=>{if(failedRequest is {} failed)await BrowseAsync(failed.Page,failed);};
        query.KeyDown+=async(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;filterVersion++;await BrowseAsync(1);}};
        // A few quick ticks in a row make one request.
        async void Again()
        {
            int version=++filterVersion;
            period.IsEnabled=sort.SelectedValue is SteamWorkshopSort.Popular;
            RenderChosen();
            if(!started)return;
            await Task.Delay(350);
            if(version==filterVersion&&!pageCancellation.IsCancellationRequested)await BrowseAsync(1);
        }
        query.TextChanged+=(_,_)=>Again();
        sort.SelectionChanged+=(_,_)=>Again();period.SelectionChanged+=(_,_)=>Again();filters.Changed+=Again;
        void RenderChosen()
        {
            chosenTags.Children.Clear();
            foreach(var (group,id,label) in filters.Chosen)
            {
                string name=Localization.Text(label);
                var tag=UI.CaptionButton(name,()=>filters.Set(group,id,false));
                tag.Content=new TextBlock{Text=name+"  ×",FontSize=12*Accessibility.TextScale,Foreground=SettingsTheme.NeutralAccent};
                tag.Background=SettingsTheme.SelectionSurface;tag.BorderBrush=SettingsTheme.NeutralAccent;tag.BorderThickness=new(1);tag.Padding=new(10,3,9,4);tag.Margin=new(0,0,6,6);tag.MinHeight=0;tag.Tag=new CornerRadius(12);
                MayFinderAppearance.Preserve(tag);System.Windows.Automation.AutomationProperties.SetName(tag,Localization.Format("Remove the filter “{0}”¦workshop",name));
                chosenTags.Children.Add(tag);
            }
        }
        RenderChosen();
        more.Click+=async(_,_)=>await BrowseAsync(currentPage+1);
        body.IsVisibleChanged += async (_, _) => { if (body.IsVisible && !started && !pageCancellation.IsCancellationRequested) { started = true; await BrowseAsync(1); } };
        open.Click+=(_,_)=>{if(selectedItem is {} item)Download(item);};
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
            finally{copying=false;if(!pageCancellation.IsCancellationRequested)import.IsEnabled=selectedItem is {} now&&!InLibrary(now);}
        };
        body.Unloaded+=(_,_)=>artworkCache.Clear();
        body.Children.Add(WallpaperToolbar(WallpaperSearchField(query,"Search the Workshop, or a link¦workshop"),sort,period,openWorkshop));
        var chosenLine=new DockPanel{Margin=new(0,0,0,6)};
        DockPanel.SetDock(found,Dock.Right);chosenLine.Children.Add(found);chosenLine.Children.Add(chosenTags);
        body.Children.Add(chosenLine);
        body.Children.Add(WallpaperColumns(filters,new StackPanel{Children={queue,selection,status,retry,cards,more}},null));
        return body;
    }
}
