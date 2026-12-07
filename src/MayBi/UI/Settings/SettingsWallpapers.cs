using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private WallpaperController? wallpaperSettingsOverride;
    private Func<WallpaperLockScreenSource,CancellationToken,Task>? wallpaperLockScreenOverride;
    private string? wallpaperSelectedEntryId;
    internal void UseWallpaperDiagnostics(WallpaperController controller)=>wallpaperSettingsOverride=controller;
    internal void UseWallpaperLockScreenDiagnostics(Func<WallpaperLockScreenSource,CancellationToken,Task> apply)=>wallpaperLockScreenOverride=apply;
    private void WallpapersSettings()
    {
        var s=app.Settings;var preferences=Draft;var manager=wallpaperSettingsOverride??app.Wallpapers;
        if(manager==null){page.Children.Add(Section("Wallpapers",UI.Caption("Wallpaper controls are unavailable in this isolated session.",12,UI.Muted)));return;}
        var cancellation=new CancellationTokenSource();CancellationTokenSource? workshopWait=null;bool live=true;int selectionVersion=0;
        var library=new ListBox{MinHeight=84,MaxHeight=214,Margin=new(0,10,0,12),DisplayMemberPath="Name",SelectionMode=SelectionMode.Single,Background=Accessibility.HighContrast?SystemColors.WindowBrush:MayFinderAppearance.Light?SettingsTheme.CardRaised:SurfaceMaterial.Dark,Foreground=SettingsTheme.Bone,BorderBrush=SettingsTheme.Line,BorderThickness=new(1),ItemContainerStyle=WallpaperLibraryItemStyle()};UI.LocalizedName(library,"Wallpaper library");
        // The default Windows ListBox template is light. Keep this library and its
        // selected item in the existing Settings palette, including generated text.
        MayFinderAppearance.Preserve(library);
        VirtualizingPanel.SetIsVirtualizing(library,true);VirtualizingPanel.SetVirtualizationMode(library,VirtualizationMode.Recycling);ScrollViewer.SetCanContentScroll(library,true);
        var selectedTitle=UI.Caption("Choose a wallpaper",17);var kindHint=UI.Caption("Add an image, video or Wallpaper Engine project to get started.",12,UI.Muted);
        var previewImage=new Image{Height=140,Stretch=Stretch.Uniform};var previewHint=UI.Caption("No preview available",12,UI.Muted);
        var previewGrid=new Grid{MinHeight=80};previewGrid.Children.Add(previewImage);previewGrid.Children.Add(previewHint);
        var selectedPreview=new Border{Background=SettingsTheme.Void,CornerRadius=new(8),Padding=new(8),Margin=new(0,8,0,12),Child=previewGrid};
        var monitorBox=new ComboBox{Margin=new(0,4,0,10)};UI.LocalizedName(monitorBox,"Wallpaper display");
        var placement=new ComboBox{ItemsSource=WallpaperPlacement.Choices,ItemTemplate=Localization.OptionTemplate,SelectedItem="Fill",Margin=new(0,4,0,8)};UI.LocalizedName(placement,"Image placement");
        var volume=new Slider{Minimum=0,Maximum=100,TickFrequency=1,IsSnapToTickEnabled=true,Value=0,Margin=new(0,4,0,8)};UI.LocalizedName(volume,"Wallpaper volume");
        var volumeLabel=UI.Caption("Wallpaper volume · muted",12,UI.Muted);volume.ValueChanged+=(_,_)=>volumeLabel.Text=Localization.Text("Wallpaper volume")+" · "+volume.Value.ToString("0",CultureInfo.CurrentCulture)+"%";
        var propertiesHost=new StackPanel();var propertyValues=new Dictionary<string,JsonElement>();IReadOnlyList<WallpaperProperty> properties=Array.Empty<WallpaperProperty>();
        var feedback=UI.Caption(manager.Status,12,UI.Muted);UI.LocalizedName(feedback,"Wallpaper status");Accessibility.Live(feedback);
        var playbackState=UI.Caption(manager.PlaybackStatus,12,UI.Muted);UI.LocalizedName(playbackState,"Animated wallpaper playback status");Accessibility.Live(playbackState);
        var engineState=UI.Caption("",12,UI.Muted);
        var apply=UI.CaptionButton("Apply wallpaper",()=>{},true);var pause=UI.CaptionButton("Pause / resume",()=>{});var remove=UI.CaptionButton("Remove from library",()=>{});
        Func<WallpaperLockScreenSource,CancellationToken,Task>? setLockScreen=app.DiagnosticMode?wallpaperLockScreenOverride:WallpaperLockScreen.ApplyAsync;
        var lockScreenAction=UI.CaptionButton("Set lock screen background",()=>{});
        var lockScreenNote=UI.Caption("",11,UI.Muted);
        var lockScreenStatus=UI.Caption("",11,UI.Muted);Accessibility.Live(lockScreenStatus);
        bool applyingLockScreen=false;
        MayFinderAppearance.Preserve(apply);apply.Loaded+=(_,_)=>apply.Foreground=WallpaperButtonInk(apply.Background);
        var applyProperties=UI.CaptionButton("Apply wallpaper properties",()=>{});
        var addCover=UI.CaptionButton("Add still cover to library",()=>{});
        var listAssets=UI.CaptionButton("Find media inside the scene package",()=>{});
        var sceneAssets=new ComboBox{DisplayMemberPath="Name",Margin=new(0,5,0,7),Visibility=Visibility.Collapsed};
        UI.LocalizedName(sceneAssets,"Media in the scene package");
        var importAsset=UI.CaptionButton("Add selected scene media",()=>{});
        importAsset.Visibility=Visibility.Collapsed;
        string packagePath="";
        string? sceneMediaDirectory=null;
        bool preparingAsset=false;
        var sceneRenderer=new Expander();
        var placementSection=new StackPanel();
        var projectProperties=new StackPanel();
        var webHelp=UI.Caption("Web wallpapers run local files. Online resources and access to your files are blocked.",11,UI.Muted);
        var stop=UI.CaptionButton("Stop animated wallpapers",()=>{manager.Stop();app.ChangeSettings();});
        var nativeScene=new StackPanel();
        var sceneHostState=UI.Caption("",11,UI.Muted);
        var sceneAssetsState=UI.Caption("",11,UI.Muted);
        var playScene=UI.CaptionButton("Play scene in MayBi",()=>{});
        nativeScene.Children.Add(UI.Caption("Scene playback in MayBi",13));
        nativeScene.Children.Add(UI.Caption("Use the local scene helper to play this scene without Wallpaper Engine. Compatibility depends on the scene. Author settings are not available yet.",11,UI.Muted));
        nativeScene.Children.Add(UI.CaptionButton("Choose MayBi scene helper…",()=>
        {
            var picker=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Choose MayBi.SceneHost.exe first."),Filter="MayBi scene helper|MayBi.SceneHost.exe",CheckFileExists=true};
            if(picker.ShowDialog(this)!=true)return;
            if(!Path.GetFileName(picker.FileName).Equals("MayBi.SceneHost.exe",StringComparison.OrdinalIgnoreCase)){Report(new InvalidOperationException(Localization.Text("Choose MayBi.SceneHost.exe first.")));return;}
            preferences.WallpaperSceneHostPath=picker.FileName;Save();RefreshButtons();
        }));
        nativeScene.Children.Add(sceneHostState);
        nativeScene.Children.Add(UI.CaptionButton("Choose optional scene assets folder…",()=>
        {
            var picker=new Microsoft.Win32.OpenFolderDialog{Title=Localization.Text("Choose optional scene assets folder…")};
            if(picker.ShowDialog(this)!=true)return;preferences.WallpaperSceneAssetsPath=picker.FolderName;Save();RefreshButtons();
        }));
        nativeScene.Children.Add(UI.CaptionButton("Use scene helper default assets",()=>{preferences.WallpaperSceneAssetsPath="";Save();RefreshButtons();}));
        nativeScene.Children.Add(sceneAssetsState);nativeScene.Children.Add(playScene);
        var engineBody=new StackPanel();var discoveryStatus=UI.Caption("Search reads installed Steam libraries and downloaded Workshop items only.",11,UI.Muted);
        var downloaded=new ComboBox{DisplayMemberPath="Name",Margin=new(0,8,0,8)};UI.LocalizedName(downloaded,"Downloaded Wallpaper Engine projects");
        var discover=UI.CaptionButton("Find installed Wallpaper Engine and wallpapers",()=>{});var addDownloaded=UI.CaptionButton("Add selected downloaded wallpaper",()=>{});addDownloaded.IsEnabled=false;
        var workshopInput=new TextBox{MaxLength=2048,Margin=new(0,6,0,8)};UI.LocalizedName(workshopInput,"Steam Workshop link or item ID");
        WallpaperEntry? Selected()=>library.SelectedItem as WallpaperEntry;
        WallpaperMonitor[] SelectedMonitors()=>monitorBox.SelectedItem is ComboBoxItem choice?choice.Tag is WallpaperMonitor one?new[]{one}:manager.Monitors().ToArray():Array.Empty<WallpaperMonitor>();
        void Report(Exception ex){app.Store.Log(ex);Accessibility.Announce(feedback,ex.Message);}
        sceneRenderer=WallpaperSceneRenderControls(()=>packagePath,Selected,entry=>
        {string id=AddLibraryEntry(entry);app.ChangeSettings();RefreshLibrary(id);},cancellation.Token,Report);
        void RefreshMonitors()
        {
            monitorBox.Items.Clear();try
            {
                var monitors=manager.Monitors();foreach(var monitor in monitors)
                {
                    string full=monitor.Name+(monitor.Primary?" · "+Localization.Text("Primary display"):"");
                    // Keep the selected caption compact even in the narrow settings
                    // column. The device name, primary marker and stable ID remain
                    // available to the pointer and assistive technology.
                    var option=new ComboBoxItem{Content=$"{monitor.Index+1} · {monitor.Bounds.Width}×{monitor.Bounds.Height}",Tag=monitor,ToolTip=full+Environment.NewLine+monitor.Id};
                    UI.Named(option,full);System.Windows.Automation.AutomationProperties.SetHelpText(option,monitor.Id);monitorBox.Items.Add(option);
                }
                if(monitors.Count>1)monitorBox.Items.Add(new ComboBoxItem{Content=Localization.Text("All displays"),Tag="All"});
                monitorBox.SelectedIndex=Math.Max(0,monitors.ToList().FindIndex(x=>x.Primary));
            }catch(Exception ex){Report(ex);}
        }
        void RefreshButtons()
        {
            var item=Selected();bool needsEngine=item?.Kind=="Engine",web=item?.Kind=="Web",native=needsEngine&&item!=null&&manager.IsNativeScene(item,SelectedMonitors()),animated=web||item?.Kind=="Video"||native;
            var lockSource=WallpaperLockScreen.Source(item);
            lockScreenAction.IsEnabled=setLockScreen!=null&&lockSource!=null&&!applyingLockScreen;
            lockScreenNote.Text=Localization.Text(lockSource?.Kind switch
            {
                WallpaperLockScreenSourceKind.Image=>"Use the selected still image or project cover on the Windows lock screen.",
                WallpaperLockScreenSourceKind.VideoFrame or WallpaperLockScreenSourceKind.GifFrame=>"Use one still frame on the Windows lock screen.",
                _=>"Add an image, a video or a project with a cover to set the lock screen background."
            });
            apply.IsEnabled=item!=null&&monitorBox.SelectedIndex>=0&&File.Exists(item.Path)&&(!needsEngine||manager.EngineReady);
            apply.Content=Localization.Text(needsEngine?"Apply with Wallpaper Engine":"Apply wallpaper");
            pause.IsEnabled=animated&&manager.HasVideos||needsEngine&&!native&&manager.EngineReady;
            remove.IsEnabled=item!=null;placement.IsEnabled=item?.Kind is "Image" or "Video"||needsEngine;volume.IsEnabled=animated&&!native;
            placementSection.Visibility=item?.Kind is "Image" or "Video"||needsEngine?Visibility.Visible:Visibility.Collapsed;
            volume.Visibility=volumeLabel.Visibility=animated&&!native?Visibility.Visible:Visibility.Collapsed;
            projectProperties.Visibility=needsEngine||web?Visibility.Visible:Visibility.Collapsed;stop.IsEnabled=manager.HasVideos;
            webHelp.Visibility=web?Visibility.Visible:Visibility.Collapsed;
            addCover.Visibility=(needsEngine||web)&&WallpaperLibraryService.HasCover(item!)?Visibility.Visible:Visibility.Collapsed;
            addCover.IsEnabled=!preparingAsset;
            listAssets.Visibility=needsEngine&&packagePath.Length>0?Visibility.Visible:Visibility.Collapsed;
            listAssets.IsEnabled=!preparingAsset;
            sceneRenderer.Visibility=needsEngine&&packagePath.Length>0?Visibility.Visible:Visibility.Collapsed;
            nativeScene.Visibility=needsEngine&&packagePath.Length>0?Visibility.Visible:Visibility.Collapsed;
            sceneHostState.Text=preferences.WallpaperSceneHostPath.Length>0?preferences.WallpaperSceneHostPath:Localization.Text("Choose MayBi.SceneHost.exe first.");
            sceneAssetsState.Text=preferences.WallpaperSceneAssetsPath.Length>0?preferences.WallpaperSceneAssetsPath:Localization.Text("Using the scene helper default assets.");
            playScene.IsEnabled=needsEngine&&packagePath.Length>0&&monitorBox.SelectedIndex>=0&&File.Exists(preferences.WallpaperSceneHostPath);
            importAsset.IsEnabled=!preparingAsset&&sceneAssets.SelectedItem is WorkshopSceneMediaItem;
            applyProperties.IsEnabled=(web||needsEngine&&manager.EngineReady)&&monitorBox.SelectedIndex>=0&&properties.Count>0&&SelectedMonitors().All(m=>s.WallpaperAssignments.Any(a=>a.Monitor==m.Id&&a.EntryId==item!.Id&&(!web||a.NativeWebApproved)&&!a.NativeSceneApproved));
            engineState.Text=Localization.Text(manager.EngineReady?"Wallpaper Engine is installed and running.":manager.EngineInstalled?"Wallpaper Engine is installed. Start it before applying a scene.":"Wallpaper Engine was not found. Local images and videos work in MayBi.");
        }
        void RefreshLibrary(string? selectedId=null)
        {
            selectedId??=Selected()?.Id??wallpaperSelectedEntryId;
            library.ItemsSource=null;library.ItemsSource=s.WallpaperLibrary.ToArray();
            library.SelectedItem=s.WallpaperLibrary.FirstOrDefault(e=>e.Id==selectedId)??s.WallpaperLibrary.FirstOrDefault();
            wallpaperSelectedEntryId=Selected()?.Id;RefreshButtons();
        }
        string AddLibraryEntry(WallpaperEntry entry)
        {
            var existing=s.WallpaperLibrary.FirstOrDefault(e=>e.Path.Equals(entry.Path,StringComparison.OrdinalIgnoreCase));
            if(existing!=null)return existing.Id;
            if(s.WallpaperLibrary.Count>=1000)throw new InvalidOperationException(Localization.Text("The library can contain up to 1000 wallpapers."));
            s.WallpaperLibrary.Add(entry);
            return entry.Id;
        }
        void ImportLibraryPaths(IEnumerable<string> paths)
        {
            string? last=null;
            foreach(string path in paths)
            {
                try{last=AddLibraryEntry(WallpaperLibraryService.Import(path));}
                catch(Exception ex){Report(ex);}
            }
            if(last!=null){app.ChangeSettings();RefreshLibrary(last);}
        }
        async Task LoadSelection()
        {
            int version=++selectionVersion;var item=Selected();propertyValues.Clear();properties=Array.Empty<WallpaperProperty>();propertiesHost.Children.Clear();previewImage.Source=null;previewImage.Visibility=Visibility.Collapsed;previewHint.Visibility=Visibility.Visible;
            packagePath="";sceneAssets.ItemsSource=null;sceneAssets.Visibility=importAsset.Visibility=Visibility.Collapsed;RefreshButtons();
            selectedTitle.Text=item?.Name??Localization.Text("Choose a wallpaper");kindHint.Text=item==null?Localization.Text("Add an image, video or Wallpaper Engine project to get started."):Localization.Text(item.WorkshopSource switch
            {
                "Cover"=>"Workshop cover · still wallpaper",
                "SceneMedia"=>"Workshop scene media · MayBi playback",
                _=>item.Kind switch{"Image"=>"Image · Windows desktop","Video"=>"Video · MayBi playback","Web"=>"Web wallpaper · MayBi playback","Engine"=>"Wallpaper Engine project",_=>"Unsupported wallpaper format"}
            });
            if(item!=null)
            {
                placement.ItemsSource=item.Kind is "Video" or "Engine"?new[]{"Fill","Fit","Stretch","Center"}:WallpaperPlacement.Choices;
                var assignment=s.WallpaperAssignments.FirstOrDefault(a=>a.EntryId==item.Id&&SelectedMonitors().Any(m=>m.Id==a.Monitor));placement.SelectedItem=assignment?.Placement??"Fill";volume.Value=(assignment?.Volume??0)*100;
                try
                {
                    var token=cancellation.Token;
                    var loaded=await Task.Run(()=>
                    {
                        token.ThrowIfCancellationRequested();BitmapSource? image=null;
                        if(item.PreviewPath.Length>0&&WallpaperLibraryService.Kind(item.PreviewPath)=="Image"&&File.Exists(item.PreviewPath))
                        {
                            try
                            {
                                using var stream=new FileStream(item.PreviewPath,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.DecodePixelWidth=256;bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();image=bitmap;
                            }
                            catch(Exception ex) when(ex is IOException or NotSupportedException or UnauthorizedAccessException or ArgumentException){}
                        }
                        var available=item.Kind is "Engine" or "Web"?WallpaperController.ReadProperties(item):Array.Empty<WallpaperProperty>();
                        return (Image:image,Properties:available,Package:WallpaperLibraryService.PackagePath(item));
                    },token);
                    if(!live||version!=selectionVersion)return;
                    if(loaded.Image!=null){previewImage.Source=loaded.Image;previewImage.Visibility=Visibility.Visible;previewHint.Visibility=Visibility.Collapsed;}
                    properties=loaded.Properties;
                    packagePath=loaded.Package;
                    foreach(var property in properties)
                    {
                        JsonElement value=assignment?.Properties.TryGetValue(property.Key,out var stored)==true?stored:property.Value;propertyValues[property.Key]=value.Clone();
                        if(property.Type!="bool")propertiesHost.Children.Add(UI.Text(property.Caption,12));
                        if(property.Type=="bool")
                        {
                            var check=new CheckBox{Content=property.Caption,IsChecked=value.ValueKind==JsonValueKind.True,Margin=new(0,4,0,10)};UI.Named(check,property.Caption);check.Checked+=(_,_)=>propertyValues[property.Key]=JsonSerializer.SerializeToElement(true);check.Unchecked+=(_,_)=>propertyValues[property.Key]=JsonSerializer.SerializeToElement(false);propertiesHost.Children.Add(check);
                        }
                        else if(property.Type=="slider")
                        {
                            var currentValue=UI.Text(value.ToString(),11,UI.Muted);var slider=new Slider{Minimum=property.Minimum,Maximum=property.Maximum,Value=value.ValueKind==JsonValueKind.Number&&value.TryGetDouble(out double n)?n:property.Minimum,Margin=new(0,4,0,6)};UI.Named(slider,property.Caption);slider.ValueChanged+=(_,_)=>{propertyValues[property.Key]=JsonSerializer.SerializeToElement(slider.Value);currentValue.Text=slider.Value.ToString("0.##",CultureInfo.CurrentCulture);};propertiesHost.Children.Add(slider);propertiesHost.Children.Add(currentValue);
                        }
                        else if(property.Type=="combo")
                        {
                            var combo=new ComboBox{Margin=new(0,4,0,10)};UI.Named(combo,property.Caption);foreach(var option in property.Options)combo.Items.Add(new ComboBoxItem{Content=option.Text,Tag=option.Value});combo.SelectedIndex=property.Options.ToList().FindIndex(x=>x.Value.GetRawText()==value.GetRawText());combo.SelectionChanged+=(_,_)=>{if(combo.SelectedItem is ComboBoxItem selected&&selected.Tag is JsonElement picked)propertyValues[property.Key]=picked.Clone();};propertiesHost.Children.Add(combo);
                        }
                        else
                        {
                            var text=new TextBox{Text=value.ValueKind==JsonValueKind.String?value.GetString()??"":value.ToString(),MaxLength=property.Type=="color"?100:4096,Margin=new(0,4,0,10)};UI.Named(text,property.Caption);text.TextChanged+=(_,_)=>propertyValues[property.Key]=JsonSerializer.SerializeToElement(text.Text);propertiesHost.Children.Add(text);if(property.Type=="color")propertiesHost.Children.Add(UI.Caption("Color: three values from 0 to 1, separated by spaces (R G B).",11,UI.Muted));
                        }
                    }
                    if(item.Kind is "Engine" or "Web"&&properties.Count==0)propertiesHost.Children.Add(UI.Caption("This project has no supported editable properties.",11,UI.Muted));
                }
                catch(OperationCanceledException){}catch(Exception ex){if(live&&version==selectionVersion)Report(ex);}
            }
            RefreshButtons();
        }
        library.SelectionChanged+=async(_,_)=>
        {
            if(Selected() is {} selected)wallpaperSelectedEntryId=selected.Id;
            await LoadSelection();
        };
        monitorBox.SelectionChanged+=async(_,_)=>
        {
            monitorBox.ToolTip=(monitorBox.SelectedItem as ComboBoxItem)?.ToolTip;
            System.Windows.Automation.AutomationProperties.SetHelpText(monitorBox,monitorBox.ToolTip?.ToString()??"");
            if(live)await LoadSelection();
        };
        playScene.Click+=(_,_)=>
        {
            if(Selected() is not WallpaperEntry selected)return;
            try{manager.ApplyNativeScene(selected,SelectedMonitors(),placement.SelectedItem as string??"Fill",preferences.WallpaperSceneHostPath,preferences.WallpaperSceneAssetsPath);app.ChangeSettings();RefreshButtons();}catch(Exception ex){Report(ex);}
        };
        apply.Click+=(_,_)=>
        {
            if(Selected() is not WallpaperEntry selected)return;
            try{manager.Apply(selected,SelectedMonitors(),placement.SelectedItem?.ToString()??"Fill",volume.Value/100);app.ChangeSettings();RefreshButtons();}catch(Exception ex){Report(ex);}
        };
        lockScreenAction.Click+=async(_,_)=>
        {
            if(applyingLockScreen||setLockScreen==null||WallpaperLockScreen.Source(Selected()) is not {} source)return;
            applyingLockScreen=true;RefreshButtons();
            Accessibility.Announce(lockScreenStatus,Localization.Text("Preparing lock screen background…"));
            try
            {
                await setLockScreen(source,cancellation.Token);
                if(live)Accessibility.Announce(lockScreenStatus,Localization.Text("Windows lock screen background updated."));
            }
            catch(OperationCanceledException){}
            catch(Exception ex)
            {
                app.Store.Log(ex);
                if(live)Accessibility.Announce(lockScreenStatus,Localization.Text("Windows could not set this lock screen background."));
            }
            finally{applyingLockScreen=false;if(live)RefreshButtons();}
        };
        pause.Click+=(_,_)=>{try{manager.TogglePause(Selected());}catch(Exception ex){Report(ex);}};
        remove.Click+=(_,_)=>{if(Selected() is WallpaperEntry selected){manager.Remove(selected);app.ChangeSettings();RefreshLibrary();}};
        string? ChooseSceneMediaDirectory()
        {
            if(sceneMediaDirectory==null)
            {
                var picker=new Microsoft.Win32.OpenFolderDialog
                {
                    Title=Localization.Text("Choose a folder for extracted scene media"),
                    InitialDirectory=Path.GetPathRoot(AppContext.BaseDirectory)??AppContext.BaseDirectory
                };
                if(picker.ShowDialog(this)!=true)return null;
                sceneMediaDirectory=picker.FolderName;
            }
            return Path.Combine(sceneMediaDirectory,"MayBi Workshop Media");
        }
        addCover.Click+=async(_,_)=>
        {
            if(preparingAsset||Selected() is not WallpaperEntry project)return;
            int version=selectionVersion;
            preparingAsset=true;RefreshButtons();
            try
            {
                bool animated=WallpaperLibraryService.IsAnimatedCover(project.PreviewPath);
                string? cache=animated?ChooseSceneMediaDirectory():null;
                if(animated&&cache==null)return;
                var token=cancellation.Token;
                var cover=await Task.Run(()=>WallpaperLibraryService.AsCover(project,cache,token),token);
                if(!live||version!=selectionVersion)return;
                string id=AddLibraryEntry(cover);
                app.ChangeSettings();RefreshLibrary(id);
            }
            catch(OperationCanceledException){}
            catch(Exception ex){sceneMediaDirectory=null;if(live&&version==selectionVersion)Report(ex);}
            finally{preparingAsset=false;if(live)RefreshButtons();}
        };
        listAssets.Click+=async(_,_)=>
        {
            if(packagePath.Length==0||preparingAsset)return;
            string path=packagePath;
            int version=selectionVersion;
            preparingAsset=true;RefreshButtons();
            try
            {
                var token=cancellation.Token;
                var items=await Task.Run(()=>WorkshopSceneMedia.List(path,token),token);
                if(!live||version!=selectionVersion)return;
                sceneAssets.ItemsSource=items;
                sceneAssets.Visibility=importAsset.Visibility=items.Count>0?Visibility.Visible:Visibility.Collapsed;
                if(items.Count>0)sceneAssets.SelectedIndex=0;
                else Accessibility.Announce(feedback,Localization.Text("No supported standalone media was found in this scene package."));
            }
            catch(OperationCanceledException){}
            catch(Exception ex){if(live&&version==selectionVersion)Report(ex);}
            finally{preparingAsset=false;if(live)RefreshButtons();}
        };
        sceneAssets.SelectionChanged+=(_,_)=>RefreshButtons();
        importAsset.Click+=async(_,_)=>
        {
            if(preparingAsset||Selected() is not WallpaperEntry project||sceneAssets.SelectedItem is not WorkshopSceneMediaItem asset)return;
            string package=packagePath;
            int version=selectionVersion;
            preparingAsset=true;RefreshButtons();
            try
            {
                string? cache=ChooseSceneMediaDirectory();
                if(cache==null)return;
                var token=cancellation.Token;
                string extracted=await Task.Run(()=>WorkshopSceneMedia.Extract(package,asset.Name,cache,token),token);
                if(!live||version!=selectionVersion)return;
                string id=AddLibraryEntry(WallpaperLibraryService.AsNativeAsset(project,extracted,"SceneMedia"));
                app.ChangeSettings();RefreshLibrary(id);
            }
            catch(OperationCanceledException){}
            catch(Exception ex){sceneMediaDirectory=null;if(live&&version==selectionVersion)Report(ex);}
            finally{preparingAsset=false;if(live)RefreshButtons();}
        };
        applyProperties.Click+=(_,_)=>
        {
            if(Selected() is not WallpaperEntry selected)return;
            try{manager.ApplySelectedProperties(selected,SelectedMonitors(),propertyValues);app.ChangeSettings();}catch(Exception ex){Report(ex);}
        };
        var import=UI.CaptionButton("Add images or videos…",()=>
        {
            var picker=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Choose wallpaper files"),Filter=Localization.Text("Images and videos")+"|*.jpg;*.jpeg;*.png;*.bmp;*.mp4;*.wmv;*.m4v;*.avi|"+Localization.Text("Wallpaper Engine projects")+"|project.json;*.pkg;*.html;*.htm",Multiselect=true};if(picker.ShowDialog(this)!=true)return;
            ImportLibraryPaths(picker.FileNames);
        });
        var libraryBody=new StackPanel();libraryBody.Children.Add(import);
        libraryBody.Children.Add(UI.CaptionButton("Open downloaded project folder…",()=>
        {
            var picker=new Microsoft.Win32.OpenFolderDialog{Title=Localization.Text("Open downloaded project folder…")};
            if(picker.ShowDialog(this)==true)ImportLibraryPaths(new[]{picker.FolderName});
        }));
        libraryBody.Children.Add(UI.Caption("Downloaded images and videos play directly in MayBi. A scene or web project can be added as a still cover; compatible media inside a scene package can be added on its own.",12,UI.Muted));libraryBody.Children.Add(library);libraryBody.Children.Add(UI.Caption("Adding and selecting a wallpaper does not change the desktop. Original files stay in their folders.",11,UI.Muted));page.Children.Add(WallpaperCard("Library",libraryBody));
        var details=new StackPanel();details.Children.Add(selectedTitle);details.Children.Add(kindHint);details.Children.Add(selectedPreview);details.Children.Add(UI.Caption("Display",12,UI.Muted));details.Children.Add(monitorBox);details.Children.Add(UI.CaptionButton("Refresh displays",()=>{try{manager.RefreshDisplays();RefreshMonitors();RefreshButtons();}catch(Exception ex){Report(ex);}}));
        placementSection.Children.Add(UI.Caption("Image placement",12,UI.Muted));placementSection.Children.Add(placement);placementSection.Children.Add(UI.Caption("Windows image placement applies to all displays. Each display can use its own image. Video supports Fill, Fit, Stretch and Center; Tile and Span are image-only.",11,UI.Muted));details.Children.Add(placementSection);details.Children.Add(volumeLabel);details.Children.Add(volume);
        projectProperties.Children.Add(new Expander{Header=Localization.Text("Properties exposed by this wallpaper"),Content=propertiesHost,Margin=new(0,8,0,8)});projectProperties.Children.Add(applyProperties);
        projectProperties.Children.Add(addCover);projectProperties.Children.Add(listAssets);
        projectProperties.Children.Add(sceneAssets);projectProperties.Children.Add(importAsset);
        projectProperties.Children.Add(webHelp);
        projectProperties.Children.Add(nativeScene);
        projectProperties.Children.Add(sceneRenderer);
        projectProperties.Children.Add(UI.Caption("Apply the scene first, then apply its properties. Author captions and internal property names are preserved.",11,UI.Muted));details.Children.Add(projectProperties);
        details.Children.Add(UI.Caption("Choose a display, placement and volume, then press Apply wallpaper.",11,UI.Muted));
        var actions=new WrapPanel{Margin=new(0,12,0,8)};actions.Children.Add(apply);actions.Children.Add(pause);actions.Children.Add(remove);details.Children.Add(actions);details.Children.Add(feedback);details.Children.Add(playbackState);
        details.Children.Add(UI.Caption("Lock screen",13));details.Children.Add(lockScreenNote);details.Children.Add(lockScreenAction);details.Children.Add(lockScreenStatus);
        projectProperties.Children.Add(UI.Caption("Pause / resume affects all Wallpaper Engine wallpapers when an Engine project is selected.",11,UI.Muted));
        details.Children.Add(stop);page.Children.Add(WallpaperCard("Selected wallpaper",details));
        page.Children.Add(WallpaperCard("Live lock screen",LiveLockSettings(preferences)));
        var performance=new StackPanel();performance.Children.Add(Check("Pause during fullscreen apps and games",preferences.WallpaperPauseFullscreen,v=>preferences.WallpaperPauseFullscreen=v));performance.Children.Add(Check("Pause when a window is maximized",preferences.WallpaperPauseMaximized,v=>preferences.WallpaperPauseMaximized=v));performance.Children.Add(Check("Pause on battery power",preferences.WallpaperPauseBattery,v=>preferences.WallpaperPauseBattery=v));performance.Children.Add(Check("Pause only the covered display",preferences.WallpaperPausePerMonitor,v=>preferences.WallpaperPausePerMonitor=v));
        performance.Children.Add(UI.Caption("Pause rules apply automatically to MayBi videos, including when Windows is locked. Playback resumes when the reason clears. Manual pause remains until you press Pause / resume again.",11,UI.Muted));
        var quality=new ComboBox{ItemsSource=new[]{"Source quality"},ItemTemplate=Localization.OptionTemplate,SelectedIndex=0,IsEnabled=false};UI.LocalizedName(quality,"Wallpaper quality");performance.Children.Add(UI.Caption("Quality · source file information",12,UI.Muted));performance.Children.Add(quality);
        var fps=new ComboBox{ItemsSource=new[]{"Source frame rate"},ItemTemplate=Localization.OptionTemplate,SelectedIndex=0,IsEnabled=false};UI.LocalizedName(fps,"Wallpaper scene FPS");performance.Children.Add(UI.Caption("Frame rate · source file information",12,UI.Muted));performance.Children.Add(fps);
        performance.Children.Add(UI.Caption("Video keeps its source resolution and frame rate. Pause holds the current frame; Stop releases the video player and restores the Windows background. Wallpaper Engine scenes use that app's own performance settings.",11,UI.Muted));page.Children.Add(WallpaperCard("Performance and pause",performance));
        engineBody.Children.Add(engineState);engineBody.Children.Add(discover);engineBody.Children.Add(discoveryStatus);engineBody.Children.Add(downloaded);engineBody.Children.Add(addDownloaded);
        engineBody.Children.Add(UI.CaptionButton("Choose Wallpaper Engine executable…",()=>
        {
            var picker=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Choose installed Wallpaper Engine"),Filter="Wallpaper Engine|wallpaper32.exe;wallpaper64.exe"};if(picker.ShowDialog(this)!=true)return;var adapter=new WallpaperEngineClient();if(!adapter.Available(picker.FileName))return;preferences.WallpaperEnginePath=picker.FileName;Save();RefreshButtons();
        }));
        engineBody.Children.Add(UI.CaptionButton("Open Wallpaper Engine",()=>{try{if(manager.EngineInstalled)Process.Start(new ProcessStartInfo(manager.EnginePath){UseShellExecute=true});else Process.Start(new ProcessStartInfo("steam://run/431960"){UseShellExecute=true});}catch(Exception ex){Report(ex);}}));
        engineBody.Children.Add(UI.CaptionButton("Refresh engine status",RefreshButtons));engineBody.Children.Add(UI.CaptionButton("Browse Steam Workshop",()=>{try{Process.Start(new ProcessStartInfo("https://steamcommunity.com/app/431960/workshop/"){UseShellExecute=true});}catch(Exception ex){Report(ex);}}));
        engineBody.Children.Add(WallpaperPublicCatalogControls(workshopInput,cancellation.Token));
        engineBody.Children.Add(UI.Caption("Steam Workshop link or item ID",12,UI.Muted));engineBody.Children.Add(workshopInput);
        var findLocal=UI.CaptionButton("Find this downloaded item",()=>{});
        engineBody.Children.Add(findLocal);
        findLocal.Click+=async(_,_)=>
        {
            string? id=WallpaperLibraryService.WorkshopId(workshopInput.Text);
            if(id==null){Accessibility.Announce(feedback,Localization.Text("Enter a Steam Workshop file-details link or numeric item ID."));return;}
            findLocal.IsEnabled=false;
            try
            {
                var item=await Task.Run(()=>WallpaperLibraryService.FindDownloaded(WallpaperLibraryService.InstalledSteamRoots(),id,cancellation.Token),cancellation.Token);
                if(!live)return;
                if(item==null){Accessibility.Announce(feedback,Localization.Text("Steam is still downloading or updating this item, or it is not installed yet."));return;}
                string entry=AddLibraryEntry(item);app.ChangeSettings();RefreshLibrary(entry);
            }
            catch(OperationCanceledException){}
            catch(Exception ex){if(live)Report(ex);}
            finally{if(live)findLocal.IsEnabled=true;}
        };
        engineBody.Children.Add(UI.CaptionButton("Open this item in Steam",()=>
        {
            string? id=WallpaperLibraryService.WorkshopId(workshopInput.Text);if(id==null){Accessibility.Announce(feedback,Localization.Text("Enter a Steam Workshop file-details link or numeric item ID."));return;}
            try{Process.Start(new ProcessStartInfo(WallpaperLibraryService.WorkshopUri(id).AbsoluteUri){UseShellExecute=true});}catch(Exception ex){Report(ex);}
        }));
        engineBody.Children.Add(UI.CaptionButton("Open this item in browser",()=>
        {
            try{Process.Start(new ProcessStartInfo(SteamWorkshopAcquisition.ItemWebUri(workshopInput.Text).AbsoluteUri){UseShellExecute=true});}
            catch(ArgumentException){Accessibility.Announce(feedback,Localization.Text("Enter a Steam Workshop file-details link or numeric item ID."));}
            catch(Exception ex){Report(ex);}
        }));
        var waitStatus=UI.Caption("",11,UI.Muted);Accessibility.Live(waitStatus);
        var waitForDownload=UI.CaptionButton("Wait for download and add",()=>{});
        var stopWaiting=UI.CaptionButton("Stop waiting",()=>workshopWait?.Cancel());stopWaiting.IsEnabled=false;
        engineBody.Children.Add(waitForDownload);engineBody.Children.Add(stopWaiting);engineBody.Children.Add(waitStatus);
        page.Children.Add(WallpaperCard("Wallpaper Engine and Workshop",engineBody));
        waitForDownload.Click+=async(_,_)=>
        {
            string? id=WallpaperLibraryService.WorkshopId(workshopInput.Text);
            if(id==null){Accessibility.Announce(feedback,Localization.Text("Enter a Steam Workshop file-details link or numeric item ID."));return;}
            using var waiting=CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);workshopWait=waiting;
            waitForDownload.IsEnabled=false;stopWaiting.IsEnabled=true;
            Accessibility.Announce(waitStatus,Localization.Text("Waiting for Steam to finish this download (up to 10 minutes). Subscribe to the item in Steam first."));
            try
            {
                var item=await SteamWorkshopAcquisition.WaitForDownload(id,WallpaperLibraryService.InstalledSteamRoots(),waiting.Token);
                if(!live||waiting.IsCancellationRequested)return;
                if(item==null){Accessibility.Announce(waitStatus,Localization.Text("Download was not confirmed in 10 minutes. Check Steam downloads, then try again."));return;}
                string entry=AddLibraryEntry(item);app.ChangeSettings();RefreshLibrary(entry);
                Accessibility.Announce(waitStatus,Localization.Text("Downloaded wallpaper added to the library. Select a display and press Apply wallpaper."));
            }
            catch(OperationCanceledException){if(live)Accessibility.Announce(waitStatus,Localization.Text("Stopped waiting. Steam downloads continue independently."));}
            catch(Exception ex){if(live)Report(ex);}
            finally{if(ReferenceEquals(workshopWait,waiting))workshopWait=null;if(live){waitForDownload.IsEnabled=true;stopWaiting.IsEnabled=false;}}
        };
        discover.Click+=async(_,_)=>
        {
            discover.IsEnabled=false;discoveryStatus.Text=Localization.Text("Searching installed Steam libraries…");
            try
            {
                var result=await Task.Run(()=>WallpaperLibraryService.Discover(WallpaperLibraryService.InstalledSteamRoots(),cancellation.Token),cancellation.Token);if(!live)return;
                if(result.EnginePath.Length>0){preferences.WallpaperEnginePath=result.EnginePath;Save();}downloaded.ItemsSource=result.Entries;downloaded.SelectedIndex=result.Entries.Count>0?0:-1;discoveryStatus.Text=Localization.Text(result.Entries.Count>0?"Downloaded projects found. Select one to add to your library.":"No downloaded projects found. Download a wallpaper with Steam, then search again.");RefreshButtons();
            }catch(OperationCanceledException){}catch(Exception ex){if(live)Report(ex);}finally{if(live)discover.IsEnabled=true;}
        };
        downloaded.SelectionChanged+=(_,_)=>addDownloaded.IsEnabled=downloaded.SelectedItem is WallpaperEntry;
        addDownloaded.Click+=(_,_)=>{if(downloaded.SelectedItem is not WallpaperEntry item)return;try{string id=AddLibraryEntry(item);app.ChangeSettings();RefreshLibrary(id);}catch(Exception ex){Report(ex);}};
        void Changed(){if(!live)return;feedback.Text=Localization.Text(manager.Status);playbackState.Text=Localization.Text(manager.PlaybackStatus);RefreshButtons();}
        manager.Changed+=Changed;library.Unloaded+=(_,_)=>{live=false;cancellation.Cancel();cancellation.Dispose();manager.Changed-=Changed;};
        RefreshMonitors();RefreshLibrary();
    }
    private static Border WallpaperCard(string title,UIElement content)
    {
        var body=new StackPanel();var heading=UI.Caption(title,17);heading.FontFamily=SettingsTheme.Display;heading.FontWeight=FontWeights.SemiBold;heading.Margin=new(0,0,0,12);body.Children.Add(heading);body.Children.Add(content);
        return new Border{Tag=title,Child=body,Padding=new(16),Background=SettingsTheme.CardRaised,BorderBrush=SettingsTheme.Line,BorderThickness=new(1),CornerRadius=new(12),Margin=new(0,0,0,12)};
    }
    private static Style WallpaperLibraryItemStyle()
    {
        var style=new Style(typeof(ListBoxItem));style.Setters.Add(new Setter(Control.ForegroundProperty,SettingsTheme.Bone));style.Setters.Add(new Setter(Control.BackgroundProperty,Brushes.Transparent));style.Setters.Add(new Setter(Control.BorderBrushProperty,Brushes.Transparent));style.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(1)));style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(10,7,10,7)));style.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(3,1,3,1)));style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));
        var frame=new FrameworkElementFactory(typeof(Border),"WallpaperLibraryFrame");frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(6));frame.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));frame.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Control.BorderBrushProperty));frame.SetValue(Border.BorderThicknessProperty,new TemplateBindingExtension(Control.BorderThicknessProperty));frame.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(ContentPresenter.ContentProperty,new TemplateBindingExtension(ContentControl.ContentProperty));presenter.SetValue(ContentPresenter.ContentTemplateProperty,new TemplateBindingExtension(ContentControl.ContentTemplateProperty));presenter.SetValue(ContentPresenter.ContentTemplateSelectorProperty,new TemplateBindingExtension(ContentControl.ContentTemplateSelectorProperty));presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);frame.AppendChild(presenter);style.Setters.Add(new Setter(Control.TemplateProperty,new ControlTemplate(typeof(ListBoxItem)){VisualTree=frame}));
        var selected=new Trigger{Property=ListBoxItem.IsSelectedProperty,Value=true};selected.Setters.Add(new Setter(Control.BackgroundProperty,Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.LimeWash));selected.Setters.Add(new Setter(Control.ForegroundProperty,Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.Lime));selected.Setters.Add(new Setter(Control.BorderBrushProperty,Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.Lime));style.Triggers.Add(selected);
        var focused=new Trigger{Property=UIElement.IsKeyboardFocusedProperty,Value=true};focused.Setters.Add(new Setter(Control.BorderBrushProperty,Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Lime));style.Triggers.Add(focused);return style;
    }
    private static Brush WallpaperButtonInk(Brush background)
    {
        if(Accessibility.HighContrast)return SystemColors.HighlightTextBrush;
        if(background is not SolidColorBrush solid)return Brushes.Black;
        static double Linear(byte value){double v=value/255d;return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);}
        var c=solid.Color;double luminance=.2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);
        return luminance>.179?Brushes.Black:Brushes.White;
    }

    private StackPanel LiveLockSettings(Settings preferences)
    {
        var body=new StackPanel();
        body.Children.Add(UI.Caption("Windows does not allow apps to animate its own lock screen. MayBi shows your live wallpaper with a clock instead; any key or click then locks Windows, whose lock screen shows a still frame of the same wallpaper.",11,UI.Muted));
        body.Children.Add(Check("Live lock screen",preferences.WallpaperLiveLockEnabled,v=>preferences.WallpaperLiveLockEnabled=v));
        body.Children.Add(Check("Send wallpaper to the lock screen mod",preferences.WallpaperLockModFeed,v=>preferences.WallpaperLockModFeed=v));
        body.Children.Add(UI.Caption("For the MayBi Lock Screen Live Wallpaper mod (native/LockScreenMod in the MayBi repository), installed in Windhawk with LogonUI.exe added to its process list. Scenes play live on the real Windows lock screen; videos are played from their file. If the mod is missing nothing changes.",11,UI.Muted));
        body.Children.Add(UI.Caption("Show after inactivity",12,UI.Muted));
        var idle=new ComboBox{Margin=new(0,4,0,8)};UI.LocalizedName(idle,"Show after inactivity");
        foreach(int minutes in new[]{0,1,2,3,5,10,15,20,30,45,60})
        {
            string text=minutes==0?Localization.Text("Only from the tray or this button"):Localization.Format("{0} min",minutes);
            idle.Items.Add(new ComboBoxItem{Content=text,Tag=minutes});
        }
        int current=preferences.WallpaperLiveLockIdleMinutes;
        if(!idle.Items.Cast<ComboBoxItem>().Any(i=>(int)i.Tag==current))idle.Items.Add(new ComboBoxItem{Content=Localization.Format("{0} min",current),Tag=current});
        idle.SelectedItem=idle.Items.Cast<ComboBoxItem>().First(i=>(int)i.Tag==current);
        idle.SelectionChanged+=(_,_)=>{if(idle.SelectedItem is ComboBoxItem {Tag:int minutes}){preferences.WallpaperLiveLockIdleMinutes=minutes;Save();}};
        body.Children.Add(idle);
        body.Children.Add(UI.Caption("It does not start while a video or game keeps the screen on, or while a full-screen app is open.",11,UI.Muted));
        body.Children.Add(Check("Use the current frame on the Windows lock screen",preferences.WallpaperLiveLockSyncFrame,v=>preferences.WallpaperLiveLockSyncFrame=v));
        var status=UI.Caption("",11,UI.Muted);Accessibility.Live(status);
        body.Children.Add(UI.CaptionButton("Show live lock screen now",()=>
        {
            if(app.LiveLock==null){Accessibility.Announce(status,Localization.Text("Wallpaper controls are unavailable in this isolated session."));return;}
            app.LiveLock.Show();
        }));
        body.Children.Add(status);
        body.Children.Add(UI.Caption("Win+L always opens the regular Windows lock screen right away. Wallpaper Engine and web wallpapers show their cover image; videos and scenes playing in MayBi stay animated.",11,UI.Muted));
        return body;
    }
}
