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
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private WallpaperController? wallpaperSettingsOverride;
    private Func<WallpaperLockScreenSource,byte[],CancellationToken,Task>? wallpaperLockScreenOverride;
    private Func<CancellationToken,Task<byte[]>>? currentLockScreenOverride;
    private Func<WallpaperMonitor,CancellationToken,Task<DesktopPreviewLayer[]>>? wallpaperDesktopPreviewOverride;
    private Func<WallpaperFrameRequest,CancellationToken,Task<byte[]>>? wallpaperFrameOverride;
    private bool allowDiagnosticLockMotion;
    private string? wallpaperSelectedEntryId;
    private string? wallpaperSelectedMonitorId;
    private string? wallpaperManagerTab;
    private readonly Dictionary<(string Entry,string Display),WallpaperEditorDraft> wallpaperEditorDrafts=new();
    private readonly Dictionary<string,WallpaperLockProfile> wallpaperLockDrafts=new();
    private sealed record WallpaperEditorDraft(string Placement,double Volume,double Brightness,double Blur,double Speed,
        Dictionary<string,JsonElement> Properties);
    internal sealed record WallpaperFrameRequest(WallpaperLockScreenSource Source,double Position,string Executable,string Assets,
        int Width,int Height,string PropertiesJson);
    internal void UseWallpaperDiagnostics(WallpaperController controller,
        Func<WallpaperMonitor,CancellationToken,Task<DesktopPreviewLayer[]>>? desktopPreview=null)
    {
        wallpaperSettingsOverride=controller;
        wallpaperDesktopPreviewOverride=desktopPreview;
    }
    internal void UseWallpaperLockScreenDiagnostics(Func<WallpaperLockScreenSource,byte[],CancellationToken,Task> apply,
        Func<CancellationToken,Task<byte[]>>? read=null,bool previewScene=false)
    {
        wallpaperLockScreenOverride=apply;
        currentLockScreenOverride=read;
        allowDiagnosticLockMotion=previewScene;
    }
    internal void UseWallpaperFrameDiagnostics(Func<WallpaperFrameRequest,CancellationToken,Task<byte[]>> prepare)
        =>wallpaperFrameOverride=prepare;
    private void WallpapersSettings()
    {
        var s=app.Settings;var preferences=Draft;var manager=wallpaperSettingsOverride??app.Wallpapers;
        if(manager==null){page.Children.Add(Section("Wallpapers",UI.Caption("Wallpaper controls are unavailable in this isolated session.",12,UI.Muted)));return;}
        var cancellation=new CancellationTokenSource();CancellationTokenSource? workshopWait=null;bool live=true;int selectionVersion=0;
        var library=new ListBox{SelectionMode=SelectionMode.Single};
        UI.LocalizedName(library,"Wallpaper library");
        var gallery=BuildWallpaperGallery(library,cancellation.Token);
        gallery.ShowBadges(preferences.WallpaperShowTypeBadges);
        gallery.Motion=!preferences.ReduceMotion;
        gallery.IsActive=entry=>s.WallpaperAssignments.Any(a=>a.EntryId==entry.Id);
        gallery.FavoriteChanged+=_=>app.ChangeSettings();
        string activeWallpapers=ActiveWallpapers();
        string ActiveWallpapers()=>string.Join("|",s.WallpaperAssignments.Select(a=>a.EntryId).Order(StringComparer.Ordinal));
        var selectedTitle=UI.Caption("Choose a wallpaper",17);var kindHint=UI.Caption("Add an image, video or Wallpaper Engine project to get started.",12,UI.Muted);
        var previewImage=new Image{Stretch=Stretch.Uniform,SnapsToDevicePixels=true};
        RenderOptions.SetBitmapScalingMode(previewImage,BitmapScalingMode.HighQuality);
        var previewShade=new Border{Background=Brushes.Black,Opacity=0,IsHitTestVisible=false};
        var previewHint=UI.Caption("No preview available",12,UI.Muted);
        var wallpaperPreview=new WallpaperManagerPreview(previewImage,previewShade,previewHint,wallpaperDesktopPreviewOverride);
        var selectedPreview=new Border{CornerRadius=new(12),Margin=new(0,8,0,8),Child=wallpaperPreview.View};
        var monitorBox=new ComboBox{Margin=new(0,4,0,10)};UI.LocalizedName(monitorBox,"Wallpaper display");
        IReadOnlyList<WallpaperMonitor> availableMonitors=Array.Empty<WallpaperMonitor>();
        bool refreshingMonitors=false;
        var displays=new WrapPanel{Margin=new(0,0,0,8)};
        var placement=new ComboBox{ItemsSource=WallpaperPlacement.Choices,ItemTemplate=Localization.OptionTemplate,SelectedItem="Fill",Margin=new(0,4,0,8)};UI.LocalizedName(placement,"Image placement");
        AppearanceOptions.Decorate(placement,"wallpaper-placement",Draft,WallpaperPlacement.Choices);
        var volume=new Slider{Minimum=0,Maximum=100,TickFrequency=1,IsSnapToTickEnabled=true,Value=0,Margin=new(0,4,0,8)};UI.LocalizedName(volume,"Wallpaper volume");
        var volumeLabel=UI.Caption("Wallpaper volume · muted",12,UI.Muted);volume.ValueChanged+=(_,_)=>volumeLabel.Text=Localization.Text("Wallpaper volume")+" · "+volume.Value.ToString("0",CultureInfo.CurrentCulture)+"%";
        var brightness=new Slider{Minimum=30,Maximum=100,Value=100,TickFrequency=1,IsSnapToTickEnabled=true,Margin=new(0,4,0,8)};
        UI.LocalizedName(brightness,"Wallpaper brightness");
        var brightnessLabel=UI.Caption("Brightness",12);
        var blur=new CheckBox{Content=Localization.Text("Subtle wallpaper blur"),Margin=new(0,2,0,8)};
        UI.LocalizedName(blur,"Subtle wallpaper blur");
        var speed=new ComboBox{Margin=new(0,4,0,8),SelectedValuePath="Tag"};
        UI.LocalizedName(speed,"Wallpaper video playback speed");
        foreach(double rate in new[]{.5,.75,1,1.25,1.5})
            speed.Items.Add(new ComboBoxItem{Tag=rate,Content=rate.ToString("0.##",CultureInfo.CurrentCulture)+"×"});
        speed.SelectedValue=1d;
        var target=new ComboBox{Margin=new(0,4,0,8),SelectedValuePath="Tag"};
        UI.LocalizedName(target,"Wallpaper destination");
        target.Items.Add(new ComboBoxItem{Content=Localization.Text("Desktop"),Tag=false});
        target.Items.Add(new ComboBoxItem{Content=Localization.Text("Lock screen"),Tag=true});
        target.SelectedValue=false;
        var detailTitle=UI.Text("",14,SettingsTheme.Bone);
        var detailKind=UI.Text("",12,SettingsTheme.Quiet);
        var desktopSettings=new StackPanel();
        var lockSettings=new StackPanel();
        var lockAuthorArea=new StackPanel();
        var hideSceneClock=UI.CaptionButton("Hide the scene clock",()=>{});
        hideSceneClock.Visibility=Visibility.Collapsed;
        var appearanceSettings=new StackPanel();
        var audioSettings=new StackPanel();
        var speedSettings=new StackPanel();
        var authorArea=new StackPanel();
        var propertiesDisclosure=new Expander{Header=Localization.Text("Wallpaper author settings"),Margin=new(0,8,0,8)};
        (string Entry,string Display)? editorKey=null;
        bool loadingEditor=false;
        var propertiesHost=new StackPanel();var propertyValues=new Dictionary<string,JsonElement>();IReadOnlyList<WallpaperProperty> properties=Array.Empty<WallpaperProperty>();
        Dictionary<string,JsonElement> clockOff=new();
        var feedback=UI.Caption(manager.Status,12,UI.Muted);UI.LocalizedName(feedback,"Wallpaper status");Accessibility.Live(feedback);
        var playbackState=UI.Caption(manager.PlaybackStatus,12,UI.Muted);UI.LocalizedName(playbackState,"Animated wallpaper playback status");Accessibility.Live(playbackState);
        var activationState=UI.Caption("",11,UI.Muted);UI.LocalizedName(activationState,"Wallpaper apply status");Accessibility.Live(activationState);
        var engineState=UI.Caption("",12,UI.Muted);
        var apply=UI.CaptionButton("Apply wallpaper",()=>{},true);var pause=UI.CaptionButton("Pause / resume",()=>{});var remove=UI.CaptionButton("Remove from library",()=>{});
        Func<WallpaperLockScreenSource,byte[],CancellationToken,Task>? setLockScreen=app.DiagnosticMode
            ?wallpaperLockScreenOverride:(_,png,token)=>app.LockScreenFrame.ApplyAsync(png,token);
        var lockScreenAction=UI.CaptionButton("Set lock screen background",()=>{},true);
        MayFinderAppearance.Preserve(lockScreenAction);
        lockScreenAction.Loaded+=(_,_)=>lockScreenAction.Foreground=WallpaperButtonInk(lockScreenAction.Background);
        var lockScreenNote=UI.Caption("",11,UI.Muted);
        var lockScreenStatus=UI.Caption("",11,UI.Muted);Accessibility.Live(lockScreenStatus);
        UI.LocalizedName(lockScreenStatus,"Lock screen status");
        var lockMotionAction=UI.CaptionButton("Preview scene animation",()=>{});
        var lockMotionStatus=UI.Caption("",11,UI.Muted);Accessibility.Live(lockMotionStatus);
        var frameControls=new StackPanel{Margin=new(0,10,0,6)};
        var frameLabel=UI.Caption("",12);
        var framePosition=new Slider{Minimum=0,Maximum=100,Value=25,TickFrequency=1,IsSnapToTickEnabled=true,Margin=new(0,4,0,0)};
        UI.LocalizedName(framePosition,"Video frame position");
        frameControls.Children.Add(frameLabel);
        frameControls.Children.Add(framePosition);
        var lockFormat=UI.Caption("Lock screen preview · still image",12,UI.Muted);
        var lockPlacement=new ComboBox{ItemsSource=new[]{"Fill","Fit","Stretch"},ItemTemplate=Localization.OptionTemplate,SelectedItem="Fill",Margin=new(0,4,0,8)};
        UI.LocalizedName(lockPlacement,"Lock screen image placement");
        var lockBrightness=LockSlider("Lock screen brightness",30,100,100);
        var lockBlur=LockSlider("Lock screen blur",0,12,0);
        var lockBrightnessLabel=UI.Caption("",12);
        var lockBlurLabel=UI.Caption("",12);
        var lockAppearanceControls=new StackPanel();
        var showLockClock=new CheckBox{Content=Localization.Text("Show preview clock"),IsChecked=true,Margin=new(0,4,0,6)};
        var showLockWidgets=new CheckBox{Content=Localization.Text("Show preview widgets"),Margin=new(0,0,0,6)};
        var showSignIn=new CheckBox{Content=Localization.Text("Preview sign-in screen"),Margin=new(0,0,0,6)};
        var showCurrentLock=new CheckBox{Content=Localization.Text("Preview current Windows background"),Margin=new(0,6,0,6)};
        UI.LocalizedName(showLockClock,"Show preview clock");
        UI.LocalizedName(showLockWidgets,"Show preview widgets");
        UI.LocalizedName(showSignIn,"Preview sign-in screen");
        UI.LocalizedName(showCurrentLock,"Preview current Windows background");
        var windowsStatus=UI.Caption("",11,UI.Muted);Accessibility.Live(windowsStatus);
        string? lockDraftId=null;
        bool loadingLockDraft=false;
        BitmapSource? currentLockPreview=null;
        bool readingCurrentLock=false;
        Slider LockSlider(string caption,int min,int max,int value)
        {
            var slider=new Slider{Minimum=min,Maximum=max,Value=value,TickFrequency=1,IsSnapToTickEnabled=true,Margin=new(0,4,0,8)};
            UI.LocalizedName(slider,caption);return slider;
        }
        WallpaperArea(previewImage,"wallpaper-preview:image","Wallpaper preview");
        BitmapSource? desktopPreview=null,scenePreview=null,lockPreview=null;
        ImageSource? desktopMotionImage=null;
        string desktopMotionKey="";
        bool desktopPreviewSuspended=false;
        var scenePreviewApprovals=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var previewSceneAction=UI.CaptionButton("Preview installed scene",()=>{});
        previewSceneAction.Visibility=Visibility.Collapsed;
        var previewSceneNote=UI.Caption("Scene previews run the installed project's scripts in the MayBi renderer.",11,UI.Muted);
        previewSceneNote.Visibility=Visibility.Collapsed;
        var sceneCoverNote=UI.Caption("",11,SettingsTheme.Quiet);
        Accessibility.Live(sceneCoverNote);
        var choosePreviewHost=UI.CaptionButton("Choose MayBi scene helper…",()=>{});
        choosePreviewHost.HorizontalAlignment=HorizontalAlignment.Left;
        WriteableBitmap? lockMotionFrame=null;
        CancellationTokenSource? lockMotion=null;
        byte[]? lockImage=null;
        WallpaperFrameRequest? lastLockFrame=null,lastSceneFrame=null;
        CancellationTokenSource? frameRequest=null;
        CancellationTokenSource? scenePreviewRequest=null;
        bool preparingFrame=false,frameFailed=false;
        string? frameFailure=null;
        bool applyingLockScreen=false;
        var desktopMotion=new WallpaperInlinePreview(source=>
        {
            desktopMotionImage=source;UpdateAppearancePreview();
        },error=>{if(live)Report(error);});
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
        var nativeSetup=new Expander
        {
            Header=Localization.Text("Scene playback in MayBi"),Content=nativeScene,Margin=new(0,8,0,8)
        };
        var sceneHostState=UI.Caption("",11,UI.Muted);
        var sceneAssetsState=UI.Caption("",11,UI.Muted);
        var playScene=UI.CaptionButton("Play scene in MayBi",()=>{},true);
        MayFinderAppearance.Preserve(playScene);
        playScene.Loaded+=(_,_)=>playScene.Foreground=WallpaperButtonInk(playScene.Background);
        nativeScene.Children.Add(UI.Caption("Scene playback uses the MayBi renderer. Compatibility depends on the effects used by the scene.",11,UI.Muted));
        nativeScene.Children.Add(UI.CaptionButton("Choose MayBi scene helper…",ChooseSceneHost));choosePreviewHost.Click+=(_,_)=>ChooseSceneHost();
        void ChooseSceneHost()
        {
            var picker=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Choose MayBi.SceneHost.exe first."),Filter=Localization.Text("MayBi scene helper")+"|"+WallpaperSceneHost.Executable,CheckFileExists=true};
            if(picker.ShowDialog(this)!=true)return;
            if(!Path.GetFileName(picker.FileName).Equals("MayBi.SceneHost.exe",StringComparison.OrdinalIgnoreCase)){Report(new InvalidOperationException(Localization.Text("Choose MayBi.SceneHost.exe first.")));return;}
            preferences.WallpaperSceneHostPath=picker.FileName;Save();RefreshButtons();
        }
        nativeScene.Children.Add(sceneHostState);
        nativeScene.Children.Add(UI.CaptionButton("Choose optional scene assets folder…",()=>
        {
            var picker=new Microsoft.Win32.OpenFolderDialog{Title=Localization.Text("Choose optional scene assets folder…")};
            if(picker.ShowDialog(this)!=true)return;preferences.WallpaperSceneAssetsPath=picker.FolderName;Save();RefreshButtons();
        }));
        nativeScene.Children.Add(UI.CaptionButton("Use scene helper default assets",()=>{preferences.WallpaperSceneAssetsPath="";Save();RefreshButtons();}));
        nativeScene.Children.Add(sceneAssetsState);
        var engineBody=new StackPanel();var discoveryStatus=UI.Caption("Search reads installed Steam libraries and downloaded Workshop items only.",11,UI.Muted);
        var downloaded=new ComboBox{DisplayMemberPath="Name",Margin=new(0,8,0,8)};UI.LocalizedName(downloaded,"Downloaded Wallpaper Engine projects");
        var discover=UI.CaptionButton("Find installed Wallpaper Engine and wallpapers",()=>{});var addDownloaded=UI.CaptionButton("Add selected downloaded wallpaper",()=>{});addDownloaded.IsEnabled=false;
        var workshopInput=new TextBox{MaxLength=2048,Margin=new(0,6,0,8)};UI.LocalizedName(workshopInput,"Steam Workshop link or item ID");
        WallpaperEntry? Selected()=>gallery.Selected;
        WallpaperMonitor[] SelectedMonitors()=>monitorBox.SelectedItem is ComboBoxItem choice?choice.Tag is WallpaperMonitor one?new[]{one}:availableMonitors.ToArray():Array.Empty<WallpaperMonitor>();
        bool LockTarget()=>target.SelectedValue is true;
        WallpaperMonitor? PreviewMonitor()=>(!LockTarget()&&monitorBox.SelectedItem is ComboBoxItem{Tag:WallpaperMonitor selected})?selected:
            availableMonitors.FirstOrDefault(monitor=>monitor.Primary)??availableMonitors.FirstOrDefault();
        LockScreenAppearance LockAppearance()=>new(lockPlacement.SelectedItem as string??"Fill",lockBrightness.Value/100,lockBlur.Value);
        double Speed()=>speed.SelectedValue is double rate?rate:1d;
        double Blur()=>blur.IsChecked==true?4d:0d;
        void UpdateAppearancePreview()
        {
            bool lockTarget=LockTarget();
            bool current=lockTarget&&showCurrentLock.IsChecked==true;
            var selected=Selected();
            previewImage.Source=lockTarget?current?currentLockPreview:lockMotionFrame??lockPreview??(selected?.Kind=="Engine"?desktopPreview:null):
                scenePreview??desktopMotionImage??desktopPreview;
            previewImage.Visibility=previewImage.Source==null?Visibility.Collapsed:Visibility.Visible;
            previewHint.Visibility=previewImage.Source==null?Visibility.Visible:Visibility.Collapsed;
            previewHint.Text=Localization.Text(!lockTarget?"No preview available":current?readingCurrentLock?"Reading the Windows lock screen background…":"Current Windows background is unavailable.":preparingFrame?"Preparing lock screen background…":
                frameFailed?frameFailure??"Windows could not prepare a still frame for the lock screen.":"No preview available");
            bool effects=appearanceSettings.Visibility==Visibility.Visible&&!lockTarget;
            double opacity=lockTarget&&!current?lockBrightness.Value/100:effects?brightness.Value/100:1;
            double blurRadius=lockTarget&&!current?lockBlur.Value:effects?Blur():0;
            previewShade.Opacity=1-opacity;
            previewShade.Visibility=previewImage.Source==null?Visibility.Collapsed:Visibility.Visible;
            previewImage.Effect=blurRadius>0?new BlurEffect{Radius=blurRadius}:null;
            previewImage.Stretch=lockTarget?current?Stretch.UniformToFill:LockAppearance().ImageStretch:placement.SelectedItem switch
            {
                "Fill"=>Stretch.UniformToFill,"Stretch"=>Stretch.Fill,"Center"=>Stretch.None,_=>Stretch.Uniform
            };
            wallpaperPreview.Update(lockTarget,previewImage.Source!=null,current?Localization.Text("Current Windows background"):selected?.Name??"",Localization.Text(selected?.Kind switch
            {
                "Image"=>"Image","Video"=>"Video","Engine"=>"Scene","Web"=>"Web",_=>""
            }),PreviewMonitor(),showLockClock.IsChecked==true,showLockWidgets.IsChecked==true,showSignIn.IsChecked==true,preferences);
            brightnessLabel.Text=Localization.Text("Brightness")+" · "+brightness.Value.ToString("0",CultureInfo.CurrentCulture)+"%";
            lockBrightnessLabel.Text=Localization.Text("Lock screen brightness")+" · "+lockBrightness.Value.ToString("0",CultureInfo.CurrentCulture)+"%";
            lockBlurLabel.Text=Localization.Text("Lock screen blur")+" · "+lockBlur.Value.ToString("0",CultureInfo.CurrentCulture)+" "+Localization.Text("px");
        }
        void RememberWallpaperDraft()
        {
            if(loadingEditor||editorKey is not {} key)return;
            wallpaperEditorDrafts[key]=new(placement.SelectedItem as string??"Fill",volume.Value/100,
                brightness.Value/100,Blur(),Speed(),new(propertyValues));
        }
        void EditAppearance()
        {
            UpdateAppearancePreview();
            RememberWallpaperDraft();
        }
        placement.SelectionChanged+=(_,_)=>EditAppearance();
        brightness.ValueChanged+=(_,_)=>EditAppearance();
        blur.Checked+=(_,_)=>EditAppearance();blur.Unchecked+=(_,_)=>EditAppearance();
        volume.ValueChanged+=(_,_)=>RememberWallpaperDraft();
        speed.SelectionChanged+=(_,_)=>{desktopMotion.SetSpeed(Speed());RememberWallpaperDraft();};
        target.SelectionChanged+=(_,_)=>{RenderAuthorFields();RefreshButtons();};
        void LockEditorChanged()
        {
            if(loadingLockDraft)return;
            if(lockDraftId is {} id && wallpaperLockDrafts.TryGetValue(id,out var profile))
            {
                var appearance=LockAppearance();
                profile.Placement=appearance.Placement;
                profile.Brightness=appearance.Brightness;
                profile.Blur=appearance.Blur;
                profile.FramePosition=framePosition.Value;
            }
            RefreshButtons();
        }
        framePosition.ValueChanged+=(_,_)=>LockEditorChanged();
        lockPlacement.SelectionChanged+=(_,_)=>LockEditorChanged();
        lockBrightness.ValueChanged+=(_,_)=>LockEditorChanged();
        lockBlur.ValueChanged+=(_,_)=>LockEditorChanged();
        void PreviewChromeChanged(object sender,RoutedEventArgs args)
        {
            showLockWidgets.IsEnabled=showLockClock.IsEnabled=showSignIn.IsChecked!=true;
            UpdateAppearancePreview();
        }
        foreach(var option in new[]{showLockClock,showLockWidgets,showSignIn})
        {
            option.Checked+=PreviewChromeChanged;
            option.Unchecked+=PreviewChromeChanged;
        }
        showCurrentLock.IsEnabled=!app.DiagnosticMode||currentLockScreenOverride!=null;
        showCurrentLock.Checked+=async(_,_)=>
        {
            if(readingCurrentLock||!showCurrentLock.IsEnabled)return;
            readingCurrentLock=true;
            currentLockPreview=null;
            windowsStatus.Text="";
            RefreshButtons();
            try
            {
                var png=await (currentLockScreenOverride??WallpaperLockScreen.ReadCurrentAsync)(cancellation.Token);
                if(live)currentLockPreview=WallpaperLockScreen.DecodePreview(png,1280);
            }
            catch(OperationCanceledException){}
            catch(Exception error)
            {
                app.Store.Log(error);
                if(live)Accessibility.Announce(windowsStatus,Localization.Text("Current Windows background is unavailable."));
            }
            finally{readingCurrentLock=false;if(live)RefreshButtons();}
        };
        showCurrentLock.Unchecked+=(_,_)=>RefreshButtons();
        Task<byte[]> PrepareFrame(WallpaperFrameRequest capture,CancellationToken token)
        {
            if(wallpaperFrameOverride!=null)return wallpaperFrameOverride(capture,token);
            return WallpaperLockScreen.PrepareAsync(capture.Source,capture.Position,token,
                sceneExecutable:capture.Executable,sceneAssets:capture.Assets,
                properties:JsonSerializer.Deserialize<Dictionary<string,JsonElement>>(capture.PropertiesJson),
                displayWidth:capture.Width,displayHeight:capture.Height);
        }
        void StopLockMotion()
        {
            if(lockMotion==null)return;
            var stopping=lockMotion;lockMotion=null;stopping.Cancel();
            lockMotionFrame=null;
            lockMotionAction.Content=Localization.Text("Preview scene animation");
            UI.LocalizedName(lockMotionAction,"Preview scene animation");
            UpdateAppearancePreview();
        }
        async Task PreviewLockMotion(WallpaperFrameRequest capture)
        {
            using var request=CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);
            lockMotion=request;
            lockMotionAction.Content=Localization.Text("Stop scene preview");
            UI.LocalizedName(lockMotionAction,"Stop scene preview");
            Accessibility.Announce(lockMotionStatus,Localization.Text("Starting the scene preview…"));
            try
            {
                await WallpaperLockScreen.PlayScenePreviewAsync(capture.Executable,capture.Source.Path,capture.Assets,
                    JsonSerializer.Deserialize<Dictionary<string,JsonElement>>(capture.PropertiesJson),capture.Width,capture.Height,
                    (pixels,width,height)=>Dispatcher.InvokeAsync(()=>
                    {
                        if(!live||request.IsCancellationRequested||!ReferenceEquals(lockMotion,request))return;
                        if(lockMotionFrame==null)
                        {
                            lockMotionFrame=new WriteableBitmap(width,height,96,96,PixelFormats.Bgr32,null);
                            lockMotionStatus.Text="";
                            UpdateAppearancePreview();
                        }
                        lockMotionFrame.WritePixels(new Int32Rect(0,0,width,height),pixels,width*4,0);
                    },System.Windows.Threading.DispatcherPriority.Background,request.Token).Task,request.Token);
            }
            catch(OperationCanceledException)when(request.IsCancellationRequested){}
            catch(Exception error)
            {
                if(!live||request.IsCancellationRequested)return;
                app.Store.Log(error);
                Accessibility.Announce(lockMotionStatus,Localization.Text("Could not play this scene preview."));
            }
            finally{if(ReferenceEquals(lockMotion,request))StopLockMotion();}
        }
        lockMotionAction.Click+=(_,_)=>
        {
            if(lockMotion!=null){StopLockMotion();return;}
            if(lastLockFrame is { Source.Kind:WallpaperLockScreenSourceKind.SceneFrame } capture)
                _=PreviewLockMotion(capture);
        };
        async Task RefreshLockPreview(WallpaperFrameRequest? capture)
        {
            StopLockMotion();
            frameRequest?.Cancel();
            frameRequest=null;
            lastLockFrame=capture;
            lockImage=null;
            lockPreview=null;
            lockScreenStatus.Text="";
            frameFailed=false;
            frameFailure=null;
            preparingFrame=capture!=null;
            if(capture==null)return;
            using var request=CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);
            frameRequest=request;
            try
            {
                if(capture.Source.Kind is WallpaperLockScreenSourceKind.VideoFrame or WallpaperLockScreenSourceKind.SceneFrame)
                    await Task.Delay(220,request.Token);
                var png=await PrepareFrame(capture,request.Token);
                if(!live||request.IsCancellationRequested)return;
                lockPreview=WallpaperLockScreen.DecodePreview(png,capture.Source.Kind==WallpaperLockScreenSourceKind.SceneFrame?0:1280);
                lockImage=png;
            }
            catch(OperationCanceledException)when(request.IsCancellationRequested){}
            catch(Exception ex)
            {
                if(!live||request.IsCancellationRequested)return;
                app.Store.Log(ex);
                frameFailed=true;
                if(capture.Source.Kind==WallpaperLockScreenSourceKind.SceneFrame)
                {
                    if(string.IsNullOrEmpty(capture.Executable))frameFailure="Choose MayBi.SceneHost.exe first.";
                    else if(ex is DirectoryNotFoundException)frameFailure="The scene assets folder was not found.";
                }
            }
            finally
            {
                if(ReferenceEquals(frameRequest,request))
                {
                    frameRequest=null;
                    preparingFrame=false;
                    if(live)RefreshButtons();
                }
            }
        }
        async Task RefreshDesktopMotion(WallpaperFrameRequest? capture,WallpaperEntry? media)
        {
            string key=capture!=null?"Scene:"+JsonSerializer.Serialize(capture)+(preferences.ReduceMotion?":still":""):media?.Kind=="Video"?"Video:"+media.Path:
                media!=null&&WallpaperLibraryService.IsAnimatedCover(media.PreviewPath)?"Gif:"+media.PreviewPath:"";
            if(key==desktopMotionKey){desktopMotion.SetSpeed(Speed());return;}
            desktopMotionKey=key;desktopMotion.Stop();desktopMotionImage=null;
            scenePreviewRequest?.Cancel();scenePreviewRequest=null;
            lastSceneFrame=capture;scenePreview=null;
            if(key.Length==0)return;
            using var request=CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);
            scenePreviewRequest=request;
            try
            {
                await Task.Delay(180,request.Token);
                if(capture!=null)
                {
                    if(wallpaperFrameOverride!=null||preferences.ReduceMotion)
                    {
                        var png=await PrepareFrame(capture,request.Token);
                        if(!live||request.IsCancellationRequested)return;
                        scenePreview=WallpaperLockScreen.DecodePreview(png);UpdateAppearancePreview();
                    }
                    else await desktopMotion.PlaySceneAsync(capture.Executable,capture.Source.Path,capture.Assets,
                        JsonSerializer.Deserialize<Dictionary<string,JsonElement>>(capture.PropertiesJson),capture.Width,capture.Height,request.Token,displayResolution:true);
                }
                else if(media?.Kind=="Video")desktopMotion.PlayVideo(media.Path,Speed());
                else if(media!=null)
                {
                    var bytes=await WallpaperPreviewFrames.ReadGifAsync(media.PreviewPath,request.Token);
                    await desktopMotion.ShowImageAsync(bytes,request.Token);
                }
            }
            catch(OperationCanceledException)when(request.IsCancellationRequested){}
            catch(Exception error){if(live&&!request.IsCancellationRequested)app.Store.Log(error);}
            finally{if(ReferenceEquals(scenePreviewRequest,request))scenePreviewRequest=null;}
        }
        previewSceneAction.Click+=(_,_)=>
        {
            if(Selected() is not {} entry)return;
            scenePreviewApprovals.Add(entry.Path);RefreshButtons();
        };
        WallpaperLockProfile LockProfile(WallpaperEntry item)
        {
            if(wallpaperLockDrafts.TryGetValue(item.Id,out var profile))return profile;
            var saved=s.WallpaperLockProfiles.FirstOrDefault(p=>p.EntryId==item.Id);
            var primary=PreviewMonitor();
            var prior=primary==null?null:manager.FindPreferences(item,new[]{primary});
            profile=new WallpaperLockProfile
            {
                EntryId=item.Id,Placement=saved?.Placement??"Fill",Brightness=saved?.Brightness??1,Blur=saved?.Blur??0,
                FramePosition=saved?.FramePosition??25,
                Properties=new(saved?.Properties??prior?.Properties??new())
            };
            wallpaperLockDrafts.Add(item.Id,profile);
            return profile;
        }
        WallpaperFrameRequest Frame(WallpaperLockScreenSource source,double position,string executable,
            WallpaperMonitor? monitor,Dictionary<string,JsonElement>? values,bool fullResolution)
        {
            int width=monitor?.Bounds.Width??1920,height=monitor?.Bounds.Height??1080;
            if(!fullResolution)
            {
                var size=WallpaperRenderOptions.Create(preferences.WallpaperQuality,preferences.WallpaperFps,width,height,preferences.WallpaperSceneResolution);
                width=size.Width;height=size.Height;
            }
            bool isScene=source.Kind==WallpaperLockScreenSourceKind.SceneFrame;
            var activeValues=values?.Where(value=>properties.Any(property=>property.Key==value.Key))
                .ToDictionary(value=>value.Key,value=>value.Value);
            return new(source,position,isScene?executable:"",isScene?manager.ResolveSceneAssets(preferences.WallpaperSceneAssetsPath):"",
                width,height,activeValues==null?"{}":JsonSerializer.Serialize(activeValues));
        }
        Dictionary<string,JsonElement> SceneClockOff(WallpaperEntry? item)
        {
            var options=new Dictionary<string,JsonElement>();
            if(item?.WorkshopId!="3597772384")return options;
            foreach(var property in properties.Where(p=>(p.Key is "day" or "clock")&&p.Type=="combo"))
                if(property.Options.FirstOrDefault(option=>option.Text.Equals("None",StringComparison.OrdinalIgnoreCase)) is {} none)
                    options.Add(property.Key,none.Value);
            return options;
        }
        hideSceneClock.Click+=(_,_)=>
        {
            if(!LockTarget()||Selected() is not {} item)return;
            var values=LockProfile(item).Properties;
            foreach(var option in clockOff)values[option.Key]=option.Value;
            RenderAuthorFields();
            RefreshButtons();
        };
        void Report(Exception ex)
        {
            app.Store.Log(ex);
            Accessibility.Announce(feedback,ex.Message);
            activationState.Text=ex.Message;
        }
        sceneRenderer=WallpaperSceneRenderControls(()=>packagePath,Selected,entry=>
        {string id=AddLibraryEntry(entry);app.ChangeSettings();RefreshLibrary(id);},cancellation.Token,Report);
        void RefreshMonitors()
        {
            refreshingMonitors=true;
            try
            {
                var monitors=manager.Monitors();
                availableMonitors=monitors;
                monitorBox.Items.Clear();
                foreach(var monitor in monitors)
                {
                    string full=monitor.Name+(monitor.Primary?" · "+Localization.Text("Primary display"):"");
                    // Keep the selected caption compact even in the narrow settings
                    // column. The device name, primary marker and stable ID remain
                    // available to the pointer and assistive technology.
                    var option=new ComboBoxItem{Content=$"{monitor.Index+1} · {monitor.Bounds.Width}×{monitor.Bounds.Height}",Tag=monitor,ToolTip=full+Environment.NewLine+monitor.Id};
                    UI.Named(option,full);System.Windows.Automation.AutomationProperties.SetHelpText(option,monitor.Id);monitorBox.Items.Add(option);
                }
                if(monitors.Count>1)monitorBox.Items.Add(new ComboBoxItem{Content=Localization.Text("All displays"),Tag="All"});
                int selected=wallpaperSelectedMonitorId=="All"&&monitors.Count>1?monitors.Count:monitors.ToList().FindIndex(x=>x.Id==wallpaperSelectedMonitorId);
                monitorBox.SelectedIndex=selected>=0?selected:Math.Max(0,monitors.ToList().FindIndex(x=>x.Primary));
            }
            catch(Exception ex){Report(ex);}
            finally{refreshingMonitors=false;}
        }
        void RefreshButtons()
        {
            gallery.Motion=!preferences.ReduceMotion;
            var item=Selected();
            var monitors=SelectedMonitors();
            bool scene=item?.Kind=="Engine",web=item?.Kind=="Web",video=item?.Kind=="Video";
            bool native=scene&&item!=null&&manager.IsNativeScene(item,monitors);
            string nativePath=manager.ResolveSceneHost(preferences.WallpaperSceneHostPath);
            bool nativeReady=scene&&packagePath.Length>0&&nativePath.Length>0;
            bool animated=web||video||native;
            bool lockTarget=LockTarget();
            bool current=showCurrentLock.IsChecked==true;
            if(lockTarget&&lockDraftId!=item?.Id)
            {
                lockDraftId=item?.Id;
                loadingLockDraft=true;
                var saved=item!=null?LockProfile(item):new WallpaperLockProfile();
                lockPlacement.SelectedItem=saved.Placement;
                lockBrightness.Value=saved.Brightness*100;
                lockBlur.Value=saved.Blur;
                framePosition.Value=saved.FramePosition;
                loadingLockDraft=false;
            }
            lockSettings.Visibility=lockTarget?Visibility.Visible:Visibility.Collapsed;
            desktopSettings.Visibility=item!=null&&!lockTarget?Visibility.Visible:Visibility.Collapsed;
            target.IsEnabled=item!=null;
            detailTitle.Text=selectedTitle.Text;
            detailKind.Text=native?Localization.Text("Scene · MayBi playback"):
                nativeReady?Localization.Text("Scene · MayBi renderer available"):kindHint.Text;
            var source=loadingEditor?null:WallpaperLockScreen.Source(item,packagePath);
            var lockSource=lockTarget?source:null;
            bool sceneFrame=source?.Kind==WallpaperLockScreenSourceKind.SceneFrame;
            bool videoFrame=lockSource?.Kind==WallpaperLockScreenSourceKind.VideoFrame;
            double position=videoFrame?framePosition.Value/100:0;
            bool sceneApproved=item!=null&&(scenePreviewApprovals.Contains(item.Path)||s.WallpaperAssignments.Any(a=>a.EntryId==item.Id&&a.NativeSceneApproved));
            bool canRenderScene=sceneApproved||wallpaperFrameOverride!=null;
            previewSceneAction.Visibility=sceneFrame&&nativeReady&&!sceneApproved&&(!lockTarget||!current)?Visibility.Visible:Visibility.Collapsed;
            previewSceneNote.Visibility=previewSceneAction.Visibility;
            bool missingHost=scene&&!loadingEditor&&nativePath.Length==0&&wallpaperFrameOverride==null&&(!lockTarget||!current);
            sceneCoverNote.Text=Localization.Text(desktopPreview==null?"The exact scene preview requires the MayBi scene renderer.":
                "This preview uses the scene cover. The exact image requires the MayBi scene renderer.");
            sceneCoverNote.Visibility=choosePreviewHost.Visibility=missingHost?Visibility.Visible:Visibility.Collapsed;
            var lockCapture=lockSource!=null&&!current&&(!sceneFrame||canRenderScene&&(nativeReady||wallpaperFrameOverride!=null))
                ?Frame(lockSource,position,nativePath,PreviewMonitor(),sceneFrame&&item!=null?LockProfile(item).Properties:null,true):null;
            if(lockCapture!=lastLockFrame)_ = RefreshLockPreview(lockCapture);
            bool showDesktop=!lockTarget&&!loadingEditor&&!desktopPreviewSuspended&&!gallery.HoverPlaying&&wallpaperPreview.View.IsVisible;
            bool playDesktop=showDesktop&&!scene&&!preferences.ReduceMotion;
            var desktopCapture=showDesktop&&sceneFrame&&canRenderScene&&source!=null&&(nativeReady||wallpaperFrameOverride!=null)
                ?Frame(source,0,nativePath,PreviewMonitor(),propertyValues,false):null;
            _=RefreshDesktopMotion(desktopCapture,playDesktop?item:null);
            frameControls.Visibility=videoFrame?Visibility.Visible:Visibility.Collapsed;
            frameLabel.Text=Localization.Text("Video frame position")+" · "+position.ToString("P0",CultureInfo.CurrentCulture);
            displays.Visibility=lockTarget?Visibility.Collapsed:Visibility.Visible;
            lockFormat.Visibility=lockTarget?Visibility.Visible:Visibility.Collapsed;
            lockAppearanceControls.IsEnabled=!current&&lockSource!=null;
            lockAuthorArea.Visibility=sceneFrame&&properties.Count>0?Visibility.Visible:Visibility.Collapsed;
            lockAuthorArea.IsEnabled=!current;
            hideSceneClock.Visibility=lockTarget&&sceneFrame&&clockOff.Count>0?Visibility.Visible:Visibility.Collapsed;
            if(hideSceneClock.Visibility==Visibility.Visible&&item!=null)
                hideSceneClock.IsEnabled=clockOff.Any(option=>!LockProfile(item).Properties.TryGetValue(option.Key,out var value)||
                    value.GetRawText()!=option.Value.GetRawText());
            lockScreenAction.IsEnabled=setLockScreen!=null&&lockImage!=null&&!applyingLockScreen&&!current;
            lockMotionAction.Visibility=lockSource?.Kind==WallpaperLockScreenSourceKind.SceneFrame&&!current?Visibility.Visible:Visibility.Collapsed;
            lockMotionAction.IsEnabled=lockMotion!=null||!gallery.HoverPlaying&&!preferences.ReduceMotion&&(!app.DiagnosticMode||allowDiagnosticLockMotion)&&!preparingFrame&&lockImage!=null&&nativeReady;
            lockScreenNote.Text=Localization.Text(lockSource?.Kind switch
            {
                WallpaperLockScreenSourceKind.VideoFrame=>"Choose the video frame Windows will use as a still image.",
                WallpaperLockScreenSourceKind.SceneFrame when missingHost=>"The scene renderer is required to set this scene on the lock screen.",
                WallpaperLockScreenSourceKind.SceneFrame=>"Windows uses a still frame of the scene. Author settings are applied to this frame.",
                WallpaperLockScreenSourceKind.Image when item?.Kind=="Image"=>"Windows will use this photo as the lock screen background.",
                WallpaperLockScreenSourceKind.Image or WallpaperLockScreenSourceKind.GifFrame=>"Windows will use a still cover from this project.",
                _=>"Add an image, a video or a project with a cover to set the lock screen background."
            });
            apply.IsEnabled=!loadingEditor&&item!=null&&monitors.Length>0&&File.Exists(item.Path)&&(!scene||manager.EngineReady);
            apply.Visibility=scene&&nativeReady&&!manager.EngineReady?Visibility.Collapsed:Visibility.Visible;
            apply.Content=Localization.Text(scene?"Apply with Wallpaper Engine":"Apply wallpaper");
            pause.IsEnabled=animated&&manager.HasVideos||scene&&!native&&manager.EngineReady;
            remove.IsEnabled=item!=null;
            placementSection.Visibility=item?.Kind is "Image" or "Video"||scene?Visibility.Visible:Visibility.Collapsed;
            appearanceSettings.Visibility=item?.Kind is "Image" or "Video"||nativeReady?Visibility.Visible:Visibility.Collapsed;
            audioSettings.Visibility=video||web?Visibility.Visible:Visibility.Collapsed;
            speedSettings.Visibility=video?Visibility.Visible:Visibility.Collapsed;
            projectProperties.Visibility=scene||web?Visibility.Visible:Visibility.Collapsed;stop.IsEnabled=manager.HasVideos;
            authorArea.Visibility=scene||web?Visibility.Visible:Visibility.Collapsed;
            webHelp.Visibility=web?Visibility.Visible:Visibility.Collapsed;
            addCover.Visibility=(scene||web)&&WallpaperLibraryService.HasCover(item!)?Visibility.Visible:Visibility.Collapsed;
            addCover.IsEnabled=!preparingAsset;
            listAssets.Visibility=scene&&Path.GetExtension(packagePath).Equals(".pkg",StringComparison.OrdinalIgnoreCase)
                ?Visibility.Visible:Visibility.Collapsed;
            listAssets.IsEnabled=!preparingAsset;
            sceneRenderer.Visibility=scene&&packagePath.Length>0?Visibility.Visible:Visibility.Collapsed;
            nativeSetup.Visibility=scene&&packagePath.Length>0?Visibility.Visible:Visibility.Collapsed;
            sceneHostState.Text=nativePath.Length>0?Localization.Text("MayBi scene renderer is available."):Localization.Text("Choose MayBi.SceneHost.exe first.");
            sceneAssetsState.Text=preferences.WallpaperSceneAssetsPath.Length>0?preferences.WallpaperSceneAssetsPath:Localization.Text("Using the scene helper default assets.");
            playScene.Visibility=scene&&packagePath.Length>0?Visibility.Visible:Visibility.Collapsed;
            playScene.IsEnabled=nativeReady&&!loadingEditor&&monitors.Length>0;
            importAsset.IsEnabled=!preparingAsset&&sceneAssets.SelectedItem is WorkshopSceneMediaItem;
            applyProperties.IsEnabled=!loadingEditor&&(web||native||scene&&manager.EngineReady)&&monitors.Length>0&&properties.Count>0&&
                monitors.All(m=>s.WallpaperAssignments.Any(a=>a.Monitor==m.Id&&a.EntryId==item!.Id&&(!web||a.NativeWebApproved)));
            engineState.Text=Localization.Text(manager.EngineReady?"Wallpaper Engine is installed and running.":manager.EngineInstalled?"Wallpaper Engine is installed. Start it before applying a scene.":"Wallpaper Engine was not found. Local images and videos work in MayBi.");
            UpdateAppearancePreview();
        }
        void RefreshLibrary(string? selectedId=null)
        {
            selectedId??=Selected()?.Id??wallpaperSelectedEntryId;
            gallery.ReplaceEntries(s.WallpaperLibrary.ToArray(),selectedId);
            wallpaperSelectedEntryId=Selected()?.Id;
            _=LoadSelection();
        }
        string AddLibraryEntry(WallpaperEntry entry)
        {
            var existing=s.WallpaperLibrary.FirstOrDefault(e=>e.Path.Equals(entry.Path,StringComparison.OrdinalIgnoreCase));
            if(existing!=null)return existing.Id;
            if(s.WallpaperLibrary.Count>=1000)throw new InvalidOperationException(Localization.Text("The library can contain up to 1000 wallpapers."));
            entry.AddedAt??=DateTime.UtcNow;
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
        void RenderAuthorFields()
        {
            bool isLock=LockTarget();
            var host=isLock?lockAuthorArea:authorArea;
            if(propertiesDisclosure.Parent is Panel previous && previous!=host)
                previous.Children.Remove(propertiesDisclosure);
            if(propertiesDisclosure.Parent==null)host.Children.Insert(isLock?host.Children.Count:0,propertiesDisclosure);
            propertiesHost.Children.Clear();
            if(Selected() is not {} item||item.Kind is not ("Engine" or "Web"))return;
            var values=isLock?LockProfile(item).Properties:propertyValues;
            var fields=new List<(WallpaperProperty Property,FrameworkElement Control)>();
            void RefreshConditions()
            {
                JsonElement Resolve(string key)=>values.TryGetValue(key,out var edited)?edited:
                    properties.FirstOrDefault(p=>p.Key==key)?.Value??default;
                foreach(var field in fields)
                    field.Control.Visibility=WallpaperAuthorCondition(field.Property.Condition,Resolve)?Visibility.Visible:Visibility.Collapsed;
            }
            foreach(var group in properties.GroupBy(p=>p.Group))
            {
                var content=new StackPanel();
                foreach(var property in group)
                {
                    JsonElement value=values.TryGetValue(property.Key,out var saved)?saved:property.Value;
                    var control=WallpaperAuthorControl(property,value,changed=>
                    {
                        values[property.Key]=changed;
                        if(!isLock)RememberWallpaperDraft();
                        RefreshConditions();
                        RefreshButtons();
                    });
                    content.Children.Add(control);
                    fields.Add((property,control));
                }
                string label=WallpaperAuthorCaption(group.Key);
                propertiesHost.Children.Add(label.Length==0?content:new Expander{Header=label,Content=content,Margin=new(0,4,0,4)});
            }
            if(fields.Count==0)propertiesHost.Children.Add(UI.Caption("This project has no supported editable properties.",11,UI.Muted));
            RefreshConditions();
        }
        async Task LoadSelection()
        {
            int version=++selectionVersion;
            desktopMotion.Stop();desktopMotionKey="";desktopMotionImage=null;scenePreview=null;lastSceneFrame=null;
            scenePreviewRequest?.Cancel();
            var item=Selected();
            loadingEditor=true;
            editorKey=null;
            propertyValues.Clear();properties=Array.Empty<WallpaperProperty>();propertiesHost.Children.Clear();
            clockOff.Clear();
            desktopPreview=null;
            packagePath="";sceneAssets.ItemsSource=null;sceneAssets.Visibility=importAsset.Visibility=Visibility.Collapsed;
            selectedTitle.Text=item?.Name??Localization.Text("Choose a wallpaper");kindHint.Text=item==null?Localization.Text("Add an image, video or Wallpaper Engine project to get started."):Localization.Text(item.WorkshopSource switch
            {
                "Cover"=>"Workshop cover · still wallpaper",
                "SceneMedia"=>"Workshop scene media · MayBi playback",
                _=>item.Kind switch{"Image"=>"Image · Windows desktop","Video"=>"Video · MayBi playback","Web"=>"Web wallpaper · MayBi playback","Engine"=>"Workshop scene",_=>"Unsupported wallpaper format"}
            });
            RefreshButtons();
            if(item!=null)
            {
                var monitors=SelectedMonitors();
                var key=(item.Id,wallpaperSelectedMonitorId??"");
                editorKey=key;
                wallpaperEditorDrafts.TryGetValue(key,out var cached);
                var applied=manager.FindPreferences(item,monitors);
                placement.ItemsSource=item.Kind is "Video" or "Engine"?new[]{"Fill","Fit","Stretch","Center"}:WallpaperPlacement.Choices;
                placement.SelectedItem=cached?.Placement??applied?.Placement??"Fill";
                if(placement.SelectedIndex<0)placement.SelectedItem="Fill";
                volume.Value=(cached?.Volume??applied?.Volume??0)*100;
                brightness.Value=(cached?.Brightness??applied?.Brightness??1)*100;
                blur.IsChecked=(cached?.Blur??applied?.Blur??0)>0;
                speed.SelectedValue=cached?.Speed??applied?.Speed??1d;
                try
                {
                    var token=cancellation.Token;
                    var loaded=await Task.Run(()=>
                    {
                        token.ThrowIfCancellationRequested();
                        var image=ReadWallpaperCover(item,token);
                        var available=item.Kind is "Engine" or "Web"?WallpaperController.ReadProperties(item):Array.Empty<WallpaperProperty>();
                        return (Image:image,Properties:available,Package:WallpaperLibraryService.PackagePath(item));
                    },token);
                    if(!live||version!=selectionVersion)return;
                    desktopPreview=loaded.Image;
                    if(desktopPreview==null&&item.Kind=="Video")
                    {
                        var frame=await WallpaperLockScreen.VideoPreviewAsync(item.Path,960,token);
                        if(!live||version!=selectionVersion)return;
                        desktopPreview=frame;
                    }
                    properties=loaded.Properties;
                    packagePath=loaded.Package;
                    clockOff=SceneClockOff(item);
                    var stored=cached?.Properties??applied?.Properties;
                    if(stored!=null)
                        foreach(var property in properties)
                            if(stored.TryGetValue(property.Key,out var saved))propertyValues[property.Key]=saved;
                }
                catch(OperationCanceledException){}catch(Exception ex){if(live&&version==selectionVersion)Report(ex);}
            }
            if(!live||version!=selectionVersion)return;
            loadingEditor=false;
            RenderAuthorFields();
            RefreshButtons();
        }
        library.SelectionChanged+=async(_,_)=>
        {
            if(gallery.IsUpdating)return;
            if(Selected() is {} selected)wallpaperSelectedEntryId=selected.Id;
            await LoadSelection();
        };
        monitorBox.SelectionChanged+=async(_,_)=>
        {
            if(monitorBox.SelectedItem is ComboBoxItem choice)wallpaperSelectedMonitorId=choice.Tag is WallpaperMonitor display?display.Id:"All";
            monitorBox.ToolTip=(monitorBox.SelectedItem as ComboBoxItem)?.ToolTip;
            System.Windows.Automation.AutomationProperties.SetHelpText(monitorBox,monitorBox.ToolTip?.ToString()??"");
            if(live&&!refreshingMonitors)await LoadSelection();
        };
        playScene.Click+=(_,_)=>
        {
            if(Selected() is not WallpaperEntry selected)return;
            try
            {
                scenePreviewApprovals.Add(selected.Path);
                manager.ApplyNativeScene(selected,SelectedMonitors(),placement.SelectedItem as string??"Fill",
                    preferences.WallpaperSceneHostPath,preferences.WallpaperSceneAssetsPath,
                    volume:volume.Value/100,brightness:brightness.Value/100,blur:Blur(),properties:propertyValues);
                app.ChangeSettings();
                Accessibility.Announce(activationState,Localization.Text(manager.Status));
                RefreshButtons();
            }
            catch(Exception ex){Report(ex);}
        };
        apply.Click+=(_,_)=>
        {
            if(Selected() is not WallpaperEntry selected)return;
            try
            {
                bool useAppearance=selected.Kind is "Image" or "Video";
                var author=selected.Kind=="Web"||propertyValues.Count>0?propertyValues:null;
                manager.Apply(selected,SelectedMonitors(),placement.SelectedItem as string??"Fill",volume.Value/100,author,
                    brightness:useAppearance?brightness.Value/100:1,blur:useAppearance?Blur():0,speed:Speed());
                app.ChangeSettings();
                Accessibility.Announce(activationState,Localization.Text(manager.Status));
                RefreshButtons();
            }
            catch(Exception ex){Report(ex);}
        };
        lockScreenAction.Click+=async(_,_)=>
        {
            if(applyingLockScreen||setLockScreen==null||!LockTarget()||showCurrentLock.IsChecked==true||
                lastLockFrame is not {} capture||lockImage is not {} png||Selected() is not {} item)return;
            var appearance=LockAppearance();
            var saved=new WallpaperLockProfile
            {
                EntryId=item.Id,Placement=appearance.Placement,Brightness=appearance.Brightness,Blur=appearance.Blur,
                FramePosition=framePosition.Value,Properties=new(LockProfile(item).Properties)
            };
            StopLockMotion();
            applyingLockScreen=true;RefreshButtons();
            Accessibility.Announce(lockScreenStatus,Localization.Text("Setting the Windows lock screen background…"));
            try
            {
                var image=await WallpaperLockScreen.ComposeAsync(png,appearance,capture.Width,capture.Height,cancellation.Token);
                await setLockScreen(capture.Source,image,cancellation.Token);
                if(s.WallpaperLibrary.Any(entry=>entry.Id==saved.EntryId))
                {
                    s.WallpaperLockProfiles.RemoveAll(profile=>profile.EntryId==saved.EntryId);
                    s.WallpaperLockProfiles.Add(saved);
                    if(!app.DiagnosticMode)app.ChangeSettings();
                }
                if(live&&ReferenceEquals(lockImage,png))Accessibility.Announce(lockScreenStatus,Localization.Text("Windows lock screen background updated."));
            }
            catch(OperationCanceledException){}
            catch(Exception ex)
            {
                app.Store.Log(ex);
                if(live&&ReferenceEquals(lockImage,png))Accessibility.Announce(lockScreenStatus,Localization.Text("Windows could not set this lock screen background."));
            }
            finally{applyingLockScreen=false;if(live)RefreshButtons();}
        };
        pause.Click+=(_,_)=>{try{manager.TogglePause(Selected());}catch(Exception ex){Report(ex);}};
        remove.Click+=(_,_)=>
        {
            if(Selected() is not WallpaperEntry selected)return;
            foreach(var key in wallpaperEditorDrafts.Keys.Where(key=>key.Entry==selected.Id).ToArray())wallpaperEditorDrafts.Remove(key);
            wallpaperLockDrafts.Remove(selected.Id);
            manager.Remove(selected);app.ChangeSettings();RefreshLibrary();
        };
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
        var import=UI.CaptionButton("Add wallpaper…",()=>
        {
            var picker=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Choose wallpaper files"),Filter=Localization.Text("Images and videos")+"|*.jpg;*.jpeg;*.png;*.bmp;*.mp4;*.wmv;*.m4v;*.avi|"+Localization.Text("Wallpaper Engine projects")+"|project.json;*.pkg;*.html;*.htm",Multiselect=true};if(picker.ShowDialog(this)!=true)return;
            ImportLibraryPaths(picker.FileNames);
        });
        var addProject=UI.CaptionButton("Open downloaded project folder…",()=>
        {
            var picker=new Microsoft.Win32.OpenFolderDialog{Title=Localization.Text("Open downloaded project folder…")};
            if(picker.ShowDialog(this)==true)ImportLibraryPaths(new[]{picker.FolderName});
        });
        var headerActions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,0,0,8)};
        var importSteam=UI.CaptionButton("Import Steam wallpapers",()=>{});
        headerActions.Children.Add(import);
        headerActions.Children.Add(importSteam);
        var previewBody=new StackPanel();
        var displayLabel=UI.Caption("Display",12,UI.Muted);displayLabel.Margin=new(0,0,8,0);
        monitorBox.MinWidth=112;monitorBox.MaxWidth=240*Accessibility.TextScale;monitorBox.Margin=new(0,0,0,0);
        displays.Children.Add(displayLabel);displays.Children.Add(monitorBox);
        var titleLine=new WrapPanel();
        var previewTitle=UI.Caption("Preview",17);
        previewTitle.FontFamily=SettingsTheme.Display;
        previewTitle.FontWeight=FontWeights.SemiBold;
        titleLine.Children.Add(previewTitle);
        previewTitle.Margin=new(0,0,14,0);
        titleLine.Children.Add(displays);
        previewBody.Children.Add(titleLine);previewBody.Children.Add(lockFormat);previewBody.Children.Add(selectedPreview);
        previewBody.Children.Add(previewSceneAction);previewBody.Children.Add(previewSceneNote);
        previewBody.Children.Add(sceneCoverNote);previewBody.Children.Add(choosePreviewHost);
        wallpaperPreview.View.IsVisibleChanged+=(_,_)=>{if(live)RefreshButtons();};
        var details=new StackPanel();
        detailTitle.FontWeight=FontWeights.SemiBold;
        details.Children.Add(detailTitle);details.Children.Add(detailKind);
        details.Children.Add(WallpaperSectionHeading("Wallpaper destination"));details.Children.Add(target);
        details.Children.Add(desktopSettings);details.Children.Add(lockSettings);
        lockSettings.Children.Add(lockScreenNote);
        lockAuthorArea.Children.Add(hideSceneClock);
        lockSettings.Children.Add(lockAuthorArea);
        lockAppearanceControls.Children.Add(WallpaperSectionHeading("Lock screen appearance"));
        lockAppearanceControls.Children.Add(UI.Caption("Lock screen image placement",12,UI.Muted));
        lockAppearanceControls.Children.Add(lockPlacement);
        lockAppearanceControls.Children.Add(lockBrightnessLabel);
        lockAppearanceControls.Children.Add(lockBrightness);
        lockAppearanceControls.Children.Add(lockBlurLabel);
        lockAppearanceControls.Children.Add(lockBlur);
        lockAppearanceControls.Children.Add(frameControls);
        lockSettings.Children.Add(lockAppearanceControls);
        lockSettings.Children.Add(lockMotionAction);
        lockSettings.Children.Add(lockMotionStatus);
        lockSettings.Children.Add(lockScreenAction);
        lockSettings.Children.Add(lockScreenStatus);
        var previewOptions=new StackPanel();
        previewOptions.Children.Add(showLockClock);
        previewOptions.Children.Add(showLockWidgets);
        previewOptions.Children.Add(showSignIn);
        var previewOptionsGroup=new Expander{Header=Localization.Text("Lock screen preview options"),Content=previewOptions,Margin=new(0,8,0,4)};
        WallpaperArea(previewOptionsGroup,"lock-preview-options","Lock screen preview options");
        lockSettings.Children.Add(previewOptionsGroup);
        var windowsOptions=new StackPanel();
        windowsOptions.Children.Add(showCurrentLock);
        windowsOptions.Children.Add(windowsStatus);
        windowsOptions.Children.Add(Check("Restore the last MayBi lock screen image after sign-in and sleep",
            preferences.WallpaperRestoreLockScreenFrame,value=>preferences.WallpaperRestoreLockScreenFrame=value));
        windowsOptions.Children.Add(UI.Caption("Manage Spotlight, slideshows, widgets and the sign-in background in Windows Settings.",11,UI.Muted));
        var openWindowsLockSettings=UI.CaptionButton("Open Windows lock screen settings",()=>
        {
            if(app.DiagnosticMode)return;
            try{using var settings=Process.Start(new ProcessStartInfo("ms-settings:lockscreen"){UseShellExecute=true});}
            catch(Exception ex){app.Store.Log(ex);Accessibility.Announce(windowsStatus,ex.Message);}
        });
        windowsOptions.Children.Add(openWindowsLockSettings);
        var windowsOptionsGroup=new Expander{Header=Localization.Text("Windows settings"),Content=windowsOptions,Margin=new(0,8,0,4)};
        WallpaperArea(windowsOptionsGroup,"lock-windows-options","Windows settings");
        lockSettings.Children.Add(windowsOptionsGroup);
        placementSection.Children.Add(WallpaperSectionHeading("Wallpaper appearance"));
        placementSection.Children.Add(UI.Caption("Image placement",12,UI.Muted));
        placementSection.Children.Add(placement);
        var actions=new WrapPanel{Margin=new(0,3,0,8)};
        actions.Children.Add(playScene);actions.Children.Add(apply);actions.Children.Add(pause);
        desktopSettings.Children.Add(WallpaperSectionHeading("Apply to display"));
        desktopSettings.Children.Add(actions);desktopSettings.Children.Add(activationState);desktopSettings.Children.Add(playbackState);
        desktopSettings.Children.Add(placementSection);
        appearanceSettings.Children.Add(brightnessLabel);appearanceSettings.Children.Add(brightness);appearanceSettings.Children.Add(blur);
        desktopSettings.Children.Add(appearanceSettings);
        audioSettings.Children.Add(WallpaperSectionHeading("Wallpaper playback"));
        speedSettings.Children.Add(UI.Caption("Playback speed",12,UI.Muted));speedSettings.Children.Add(speed);
        audioSettings.Children.Add(speedSettings);audioSettings.Children.Add(volumeLabel);audioSettings.Children.Add(volume);
        desktopSettings.Children.Add(audioSettings);
        propertiesDisclosure.Content=propertiesHost;
        authorArea.Children.Add(propertiesDisclosure);
        authorArea.Children.Add(applyProperties);
        desktopSettings.Children.Add(authorArea);
        projectProperties.Children.Add(webHelp);projectProperties.Children.Add(nativeSetup);
        projectProperties.Children.Add(addCover);projectProperties.Children.Add(listAssets);
        projectProperties.Children.Add(sceneAssets);projectProperties.Children.Add(importAsset);projectProperties.Children.Add(sceneRenderer);
        var managementActions=new WrapPanel{Margin=new(0,8,0,0)};
        managementActions.Children.Add(remove);managementActions.Children.Add(stop);
        var moreBody=new StackPanel();moreBody.Children.Add(projectProperties);moreBody.Children.Add(managementActions);
        var more=new Expander{Header=Localization.Text("More actions"),Content=moreBody,Margin=new(0,10,0,0)};
        WallpaperArea(more,"wallpaper-more-actions","More actions");
        desktopSettings.Children.Add(more);
        var performance=new StackPanel();
        performance.Children.Add(WallpaperSectionHeading("Wallpaper quality and frame limit"));
        var quality=new ComboBox{SelectedValuePath="Tag",Margin=new(0,4,0,12)};
        UI.LocalizedName(quality,"Wallpaper quality");
        foreach(var (id,label) in new[]{("Low","Wallpaper quality low"),("Balanced","Wallpaper quality balanced"),("High","Wallpaper quality high")})
            quality.Items.Add(new ComboBoxItem{Tag=id,Content=Localization.Text(label)});
        quality.SelectedValue=preferences.WallpaperQuality;
        quality.SelectionChanged+=(_,_)=>{if(quality.SelectedValue is string choice){preferences.WallpaperQuality=choice;Save();}};
        performance.Children.Add(UI.Caption("Wallpaper quality",12,UI.Muted));
        performance.Children.Add(quality);
        var fps=new ComboBox{SelectedValuePath="Tag",Margin=new(0,4,0,12)};
        UI.LocalizedName(fps,"Wallpaper scene FPS");
        foreach(int frameRate in new[]{15,30,60})
            fps.Items.Add(new ComboBoxItem{Tag=frameRate,Content=frameRate.ToString(CultureInfo.CurrentCulture)+" FPS"});
        fps.SelectedValue=preferences.WallpaperFps;
        fps.SelectionChanged+=(_,_)=>{if(fps.SelectedValue is int frameRate){preferences.WallpaperFps=frameRate;Save();}};
        performance.Children.Add(UI.Caption("Wallpaper scene FPS",12,UI.Muted));
        performance.Children.Add(fps);
        var resolution=new ComboBox{SelectedValuePath="Tag",Margin=new(0,4,0,12)};
        UI.LocalizedName(resolution,"Wallpaper scene resolution");
        foreach(var (id,label) in new[]{("Display","Native display resolution (up to 4K)"),("1080","Up to 1920 × 1080"),("720","Up to 1280 × 720"),("Quality","Use the quality preset")})
            resolution.Items.Add(new ComboBoxItem{Tag=id,Content=Localization.Text(label)});
        resolution.SelectedValue=preferences.WallpaperSceneResolution;
        quality.IsEnabled=preferences.WallpaperSceneResolution=="Quality";
        resolution.SelectionChanged+=(_,_)=>
        {
            if(resolution.SelectedValue is not string selected)return;
            preferences.WallpaperSceneResolution=selected;
            quality.IsEnabled=selected=="Quality";
            Save();
        };
        performance.Children.Add(UI.Caption("Wallpaper scene resolution",12,UI.Muted));
        performance.Children.Add(resolution);
        performance.Children.Add(UI.Caption("Quality presets set the resolution in the preset mode.",11,UI.Muted));
        performance.Children.Add(UI.Caption("These limits apply to scenes rendered by MayBi. Video uses the resolution and frame rate of its source.",11,UI.Muted));
        performance.Children.Add(WallpaperSectionHeading("Wallpaper pause rules"));
        performance.Children.Add(Check("Pause during fullscreen apps and games",preferences.WallpaperPauseFullscreen,v=>preferences.WallpaperPauseFullscreen=v));
        performance.Children.Add(Check("Pause when a window is maximized",preferences.WallpaperPauseMaximized,v=>preferences.WallpaperPauseMaximized=v));
        performance.Children.Add(Check("Pause on battery power",preferences.WallpaperPauseBattery,v=>preferences.WallpaperPauseBattery=v));
        performance.Children.Add(UI.Caption("Pause when the computer is busy",12,UI.Muted));
        var busyBox=new ComboBox{SelectedValuePath="Tag",Margin=new(0,4,0,8)};UI.LocalizedName(busyBox,"Pause when the computer is busy");
        foreach(int percent in Settings.WallpaperBusyChoices)
            busyBox.Items.Add(new ComboBoxItem{Tag=percent,Content=percent==0?Localization.Text("Never"):Localization.Format("CPU or GPU above {0}%",percent)});
        busyBox.SelectedValue=preferences.WallpaperPauseBusy;
        busyBox.SelectionChanged+=(_,_)=>{if(busyBox.SelectedValue is int percent){preferences.WallpaperPauseBusy=percent;Save();}};
        performance.Children.Add(busyBox);
        performance.Children.Add(Check("Pause when Windows is locked",preferences.WallpaperPauseLocked,v=>preferences.WallpaperPauseLocked=v));
        performance.Children.Add(Check("Pause only the covered display",preferences.WallpaperPausePerMonitor,v=>preferences.WallpaperPausePerMonitor=v));
        performance.Children.Add(UI.Caption("MayBi resumes playback when the pause reason clears. A manual pause lasts until you resume.",11,UI.Muted));
        performance.Children.Add(WallpaperSectionHeading("Wallpaper cache"));
        var cacheState=UI.Caption("",11,UI.Muted);Accessibility.Live(cacheState);
        string cacheFolder=Path.Combine(app.Store.DirectoryPath,"wallpaper-image-cache");
        void ShowCache()=>cacheState.Text=Localization.Format("Brightened and blurred copies of your images: {0}",WallpaperCacheSize(cacheFolder));
        ShowCache();
        performance.Children.Add(cacheState);
        performance.Children.Add(UI.CaptionButton("Clear wallpaper cache",()=>
        {
            int removed=ClearWallpaperCache(cacheFolder,app.Store.Log);ShowCache();
            Accessibility.Announce(cacheState,Localization.Format("Removed {0} files. MayBi makes them again when needed.",removed));
        }));
        var managerPreferences=new StackPanel();managerPreferences.Children.Add(LiveLockSettings(preferences));
        managerPreferences.Children.Add(Check("Remember the tab while Settings is open",preferences.WallpaperRememberManagerTab,v=>preferences.WallpaperRememberManagerTab=v));
        managerPreferences.Children.Add(Check("Show wallpaper types on cards",preferences.WallpaperShowTypeBadges,v=>
        {
            preferences.WallpaperShowTypeBadges=v;
            gallery.ShowBadges(v);
        }));
        var firstTab=new ComboBox{SelectedValuePath="Tag",Margin=new(0,4,0,12)};
        UI.LocalizedName(firstTab,"Open wallpaper manager on");
        foreach(var (id,label) in new[]{("collection","My wallpapers"),("workshop","Steam Workshop")})
            firstTab.Items.Add(new ComboBoxItem{Tag=id,Content=Localization.Text(label)});
        firstTab.SelectedValue=preferences.WallpaperManagerHomeTab;
        firstTab.SelectionChanged+=(_,_)=>{if(firstTab.SelectedValue is string id){preferences.WallpaperManagerHomeTab=id;Save();}};
        managerPreferences.Children.Add(UI.Caption("Open wallpaper manager on",12,UI.Muted));
        managerPreferences.Children.Add(firstTab);
        managerPreferences.Children.Add(UI.CaptionButton("Refresh displays",()=>{try{manager.RefreshDisplays();RefreshMonitors();_=LoadSelection();}catch(Exception ex){Report(ex);}}));
        engineBody.Children.Add(addProject);engineBody.Children.Add(engineState);engineBody.Children.Add(discover);engineBody.Children.Add(discoveryStatus);engineBody.Children.Add(downloaded);engineBody.Children.Add(addDownloaded);
        engineBody.Children.Add(UI.CaptionButton("Choose Wallpaper Engine executable…",()=>
        {
            var picker=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Choose installed Wallpaper Engine"),Filter="Wallpaper Engine|wallpaper32.exe;wallpaper64.exe"};if(picker.ShowDialog(this)!=true)return;var adapter=new WallpaperEngineClient();if(!adapter.Available(picker.FileName))return;preferences.WallpaperEnginePath=picker.FileName;Save();RefreshButtons();
        }));
        engineBody.Children.Add(UI.CaptionButton("Open Wallpaper Engine",()=>{try{if(manager.EngineInstalled)Process.Start(new ProcessStartInfo(manager.EnginePath){UseShellExecute=true});else Process.Start(new ProcessStartInfo("steam://run/431960"){UseShellExecute=true});}catch(Exception ex){Report(ex);}}));
        engineBody.Children.Add(UI.CaptionButton("Refresh engine status",RefreshButtons));engineBody.Children.Add(UI.CaptionButton("Browse Steam Workshop",()=>{try{Process.Start(new ProcessStartInfo("https://steamcommunity.com/app/431960/workshop/"){UseShellExecute=true});}catch(Exception ex){Report(ex);}}));
        engineBody.Children.Add(UI.Caption("Steam Workshop link or item ID",12,UI.Muted));engineBody.Children.Add(workshopInput);
        async Task<bool> ImportWorkshopDownload(string id,CancellationToken token)
        {
            if(app.DiagnosticMode)return false;
            var item=await Task.Run(()=>WallpaperLibraryService.FindDownloaded(WallpaperLibraryService.InstalledSteamRoots(),id,token),token);
            if(!live||item==null)return false;
            string entry=AddLibraryEntry(item);
            app.ChangeSettings();
            RefreshLibrary(entry);
            return true;
        }
        var findLocal=UI.CaptionButton("Find this downloaded item",()=>{});
        engineBody.Children.Add(findLocal);
        findLocal.Click+=async(_,_)=>
        {
            string? id=WallpaperLibraryService.WorkshopId(workshopInput.Text);
            if(id==null){Accessibility.Announce(feedback,Localization.Text("Enter a Steam Workshop file-details link or numeric item ID."));return;}
            findLocal.IsEnabled=false;
            try
            {
                if(!await ImportWorkshopDownload(id,cancellation.Token)&&live)
                    Accessibility.Announce(feedback,Localization.Text("Steam is still downloading or updating this item, or it is not installed yet."));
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
        var workspace=new StackPanel();
        var tabs=WallpaperManagerTabs();
        var tabHeader=new Grid();
        tabHeader.ColumnDefinitions.Add(new ColumnDefinition());
        tabHeader.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        tabHeader.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        tabHeader.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        Grid.SetRow(headerActions,1);
        tabHeader.Children.Add(tabs);tabHeader.Children.Add(headerActions);
        var collection=new Grid();collection.ColumnDefinitions.Add(new());collection.ColumnDefinitions.Add(new());collection.RowDefinitions.Add(new(){Height=GridLength.Auto});collection.RowDefinitions.Add(new(){Height=GridLength.Auto});
        collection.IsVisibleChanged+=(_,_)=>{if(!collection.IsVisible)StopLockMotion();};
        var collectionBody=new StackPanel();
        var previewCard=new Border{Child=previewBody};
        WallpaperArea(previewCard,"wallpaper-area:preview","Wallpaper preview");
        var libraryCard=new Border{Child=gallery.Root,Margin=new(0,16,0,12)};
        WallpaperArea(libraryCard,"wallpaper-area:library","Wallpaper library collection");
        var detailsCard=WallpaperCard("Settings",details);WallpaperArea(detailsCard,"wallpaper-area:properties","Selected wallpaper properties");
        detailsCard.VerticalAlignment=VerticalAlignment.Top;
        var playlistCard=WallpaperCard("Wallpaper playlist",WallpaperPlaylistSettings(preferences,()=>{RefreshLibrary();Changed();}));
        WallpaperArea(playlistCard,"wallpaper-area:playlist","Wallpaper playlist");
        var sideColumn=new StackPanel{VerticalAlignment=VerticalAlignment.Top};sideColumn.Children.Add(detailsCard);sideColumn.Children.Add(playlistCard);
        collectionBody.Children.Add(previewCard);collectionBody.Children.Add(libraryCard);collection.Children.Add(collectionBody);collection.Children.Add(sideColumn);
        var workshop=new StackPanel();
        workshop.Children.Add(WallpaperCard("Steam Workshop",WallpaperPublicCatalogControls(workshopInput,ImportWorkshopDownload,cancellation.Token,manager)));
        var downloadControls=new Expander{Header=Localization.Text("Workshop downloads and import"),Content=engineBody,Margin=new(0,6,0,12)};
        WallpaperArea(downloadControls,"workshop-downloads","Workshop downloads and import");
        workshop.Children.Add(downloadControls);
        var global=new Grid();
        global.ColumnDefinitions.Add(new ColumnDefinition());
        global.ColumnDefinitions.Add(new ColumnDefinition());
        global.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        global.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        var managerCard=WallpaperCard("Wallpaper manager settings",managerPreferences);
        var performanceCard=WallpaperCard("Performance",performance);
        managerCard.VerticalAlignment=performanceCard.VerticalAlignment=VerticalAlignment.Top;
        global.Children.Add(managerCard);global.Children.Add(performanceCard);
        WallpaperArea(collection,"wallpaper-view:collection","My wallpapers");WallpaperArea(workshop,"wallpaper-view:workshop","Steam Workshop");WallpaperArea(global,"wallpaper-view:settings","Wallpaper settings");
        // Keep every view attached. TabControl normally unloads inactive content,
        // which would cancel the library's requests and detach the controller.
        var views=new Grid();views.Children.Add(collection);views.Children.Add(workshop);views.Children.Add(global);
        workspace.Children.Add(tabHeader);workspace.Children.Add(views);workspace.Children.Add(feedback);page.Children.Add(workspace);
        var tabViews=new[]{("collection","My wallpapers",(FrameworkElement)collection),("workshop","Steam Workshop",(FrameworkElement)workshop),("settings","Settings",(FrameworkElement)global)};
        var tabLabels=new Dictionary<TabItem,TextBlock>();
        foreach(var (id,title,_) in tabViews)
        {
            var label=UI.Caption(title,13);label.TextWrapping=TextWrapping.NoWrap;
            var tab=new TabItem{Header=WallpaperPillHeader(id switch{"collection"=>"\uE8B9","workshop"=>"\uE719",_=>"\uE713"},label),Tag=id,Style=tabs.ItemContainerStyle};
            tabLabels[tab]=label;
            WallpaperArea(tab,"wallpaper-tab:"+id,title);tabs.Items.Add(tab);
        }
        // "Create" opens the Sandbox page, where new wallpapers are made and saved to this library.
        var create=new Button{Content=WallpaperPillHeader("\uE790",UI.Caption("Create",13)),Padding=new(14,7,16,7),Margin=new(0,0,6,3),
            Background=Brushes.Transparent,BorderBrush=SettingsTheme.Line,BorderThickness=new(1),Foreground=SettingsTheme.Bone,Cursor=System.Windows.Input.Cursors.Hand,
            Template=WallpaperPillTemplate()};
        WallpaperArea(create,"wallpaper-tab:create","Create");
        create.Click+=(_,_)=>Navigate("Sandbox");
        tabs.Items.Add(new TabItem{Header=create,Focusable=false,Style=WallpaperBareTabStyle()});
        void SelectView()
        {
            if(tabs.SelectedItem is not TabItem {Tag:string id})return;
            wallpaperManagerTab=id;
            foreach(TabItem tab in tabs.Items)
            {
                if(!tabLabels.TryGetValue(tab,out var label))continue;
                label.FontWeight=tab.IsSelected?FontWeights.SemiBold:FontWeights.Normal;
                label.Foreground=Accessibility.HighContrast&&tab.IsSelected?SystemColors.HighlightTextBrush:SettingsTheme.Bone;
            }
            foreach(var (viewId,_,view) in tabViews)view.Visibility=viewId==id?Visibility.Visible:Visibility.Collapsed;
        }
        tabs.SelectionChanged+=(_,args)=>{if(ReferenceEquals(args.Source,tabs))SelectView();};
        importSteam.Click+=(_,_)=>{tabs.SelectedIndex=1;downloadControls.IsExpanded=true;};
        var initialTab=preferences.WallpaperRememberManagerTab?wallpaperManagerTab??preferences.WallpaperManagerHomeTab:preferences.WallpaperManagerHomeTab;
        tabs.SelectedIndex=Array.FindIndex(tabViews,x=>x.Item1==initialTab);
        if(tabs.SelectedIndex<0)tabs.SelectedIndex=0;SelectView();
        void ArrangeCollection()
        {
            bool wide=collection.ActualWidth>=740*Accessibility.TextScale;
            collection.ColumnDefinitions[0].Width=new GridLength(1,GridUnitType.Star);
            collection.ColumnDefinitions[1].Width=wide?new GridLength(306*Accessibility.TextScale):new GridLength(0);
            Grid.SetColumn(sideColumn,wide?1:0);Grid.SetRow(sideColumn,wide?0:1);
            sideColumn.Margin=new Thickness(wide?12:0,0,0,12);
            wallpaperPreview.HeightLimit=Math.Clamp(ActualHeight*.44,215,510);
            wallpaperPreview.Arrange();
        }
        tabHeader.SizeChanged+=(_,_)=>
        {
            bool inline=tabHeader.ActualWidth>=820*Accessibility.TextScale;
            Grid.SetColumn(headerActions,inline?1:0);
            Grid.SetRow(headerActions,inline?0:1);
            headerActions.HorizontalAlignment=inline?HorizontalAlignment.Right:HorizontalAlignment.Left;
        };
        collection.SizeChanged+=(_,_)=>ArrangeCollection();ArrangeCollection();
        void ArrangeGlobal()
        {
            bool wide=global.ActualWidth>=680*Accessibility.TextScale;
            global.ColumnDefinitions[0].Width=new GridLength(1,GridUnitType.Star);
            global.ColumnDefinitions[1].Width=wide?new GridLength(1,GridUnitType.Star):new GridLength(0);
            Grid.SetColumn(performanceCard,wide?1:0);
            Grid.SetRow(performanceCard,wide?0:1);
            performanceCard.Margin=new Thickness(wide?12:0,0,0,12);
        }
        global.SizeChanged+=(_,_)=>ArrangeGlobal();ArrangeGlobal();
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
        void Changed()
        {
            if(!live)return;
            feedback.Text=activationState.Text=Localization.Text(manager.Status);
            if(ActiveWallpapers() is var nowActive&&nowActive!=activeWallpapers){activeWallpapers=nowActive;gallery.Refresh();}
            playbackState.Text=Localization.Text(manager.PlaybackStatus);
            RefreshButtons();
        }
        void StopMotionOnDeactivate(object? sender,EventArgs args)
        {desktopPreviewSuspended=true;gallery.StopHover();StopLockMotion();desktopMotion.Stop();desktopMotionKey="";scenePreviewRequest?.Cancel();}
        gallery.HoverChanged+=()=>
        {
            if(!live)return;
            if(gallery.HoverPlaying)StopLockMotion();
            RefreshButtons();
        };
        void ResumeMotionOnActivate(object? sender,EventArgs args){desktopPreviewSuspended=false;if(live)RefreshButtons();}
        Deactivated+=StopMotionOnDeactivate;Activated+=ResumeMotionOnActivate;
        manager.Changed+=Changed;workspace.Unloaded+=(_,_)=>
        {
            if(!live)return;live=false;StopLockMotion();desktopMotion.Dispose();scenePreviewRequest?.Cancel();
            Deactivated-=StopMotionOnDeactivate;Activated-=ResumeMotionOnActivate;
            cancellation.Cancel();cancellation.Dispose();manager.Changed-=Changed;
        };
        RefreshMonitors();RefreshLibrary();
    }
    private static BitmapSource? ReadWallpaperCover(WallpaperEntry item,CancellationToken token)
    {
        string cover=item.PreviewPath.Length==0&&item.Kind=="Image"?item.Path:item.PreviewPath;
        var candidates=new List<string>{cover};
        if(item.Kind=="Engine"&&Path.GetDirectoryName(item.Path) is {Length:>0} folder)
        {
            foreach(string stem in new[]{"preview",Path.GetFileNameWithoutExtension(cover)}.Distinct(StringComparer.OrdinalIgnoreCase))
                foreach(string extension in new[]{".png",".jpg",".jpeg",".bmp"})
                {
                    string path=WallpaperLibraryService.ContainedFile(folder,stem+extension);
                    if(path.Length>0&&!candidates.Contains(path,StringComparer.OrdinalIgnoreCase))candidates.Add(path);
                }
        }
        BitmapSource? best=null;
        long bestPixels=0;
        foreach(string path in candidates)
        {
            token.ThrowIfCancellationRequested();
            if(WallpaperLibraryService.Kind(path)!="Image"&&!WallpaperLibraryService.IsAnimatedCover(path))continue;
            try
            {
                using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
                if(stream.Length>64L*1024*1024)continue;
                var frame=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.OnDemand).Frames[0];
                int width=frame.PixelWidth,height=frame.PixelHeight;
                long pixels=(long)width*height;
                if(pixels<=bestPixels||pixels>40_000_000)continue;
                stream.Position=0;
                var bitmap=new BitmapImage();
                bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
                int limit=item.Kind=="Engine"?WallpaperRenderOptions.MaxFrameSide:1280;
                if(Math.Max(width,height)>limit)
                {
                    if(width>=height)bitmap.DecodePixelWidth=limit;
                    else bitmap.DecodePixelHeight=limit;
                }
                bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();
                best=bitmap;bestPixels=pixels;
            }
            catch(Exception ex) when(ex is IOException or NotSupportedException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or FormatException){}
        }
        return best;
    }
    private static void WallpaperArea(DependencyObject element,string id,string caption)
    {
        UI.Named(element,Localization.Text(caption));System.Windows.Automation.AutomationProperties.SetAutomationId(element,id);
    }
    private TabControl WallpaperManagerTabs()
    {
        var tabs=new TabControl{Margin=new(0,0,0,12),Background=Brushes.Transparent,BorderThickness=new(0)};
        WallpaperArea(tabs,"wallpaper-manager-tabs","Wallpaper manager sections");
        MayFinderAppearance.Preserve(tabs);
        // Only the native tab headers are hosted here; the three content panels
        // remain siblings so switching sections never unloads live controls.
        var headers=new FrameworkElementFactory(typeof(WrapPanel));headers.SetValue(Panel.IsItemsHostProperty,true);
        tabs.Template=new ControlTemplate(typeof(TabControl)){VisualTree=headers};
        var style=new Style(typeof(TabItem));style.Setters.Add(new Setter(Control.ForegroundProperty,SettingsTheme.Bone));style.Setters.Add(new Setter(Control.BackgroundProperty,Brushes.Transparent));style.Setters.Add(new Setter(Control.BorderBrushProperty,Brushes.Transparent));style.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(1)));style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(14,7,16,7)));style.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(0,0,6,3)));style.Setters.Add(new Setter(Control.CursorProperty,System.Windows.Input.Cursors.Hand));style.Setters.Add(new Setter(Control.FontSizeProperty,13d));
        var frame=new FrameworkElementFactory(typeof(Border));frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(17));frame.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));frame.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Control.BorderBrushProperty));frame.SetValue(Border.BorderThicknessProperty,new TemplateBindingExtension(Control.BorderThicknessProperty));frame.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));
        var caption=new FrameworkElementFactory(typeof(ContentPresenter));caption.SetValue(ContentPresenter.ContentSourceProperty,"Header");caption.SetValue(ContentPresenter.RecognizesAccessKeyProperty,true);frame.AppendChild(caption);style.Setters.Add(new Setter(Control.TemplateProperty,new ControlTemplate(typeof(TabItem)){VisualTree=frame}));
        var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(Control.BackgroundProperty,SettingsTheme.Card));style.Triggers.Add(hover);
        var selected=new Trigger{Property=TabItem.IsSelectedProperty,Value=true};selected.Setters.Add(new Setter(Control.BackgroundProperty,Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.SelectionSurface));selected.Setters.Add(new Setter(Control.ForegroundProperty,Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.Bone));selected.Setters.Add(new Setter(Control.BorderBrushProperty,Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.Line));style.Triggers.Add(selected);
        style.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty,(Style)FindResource("KeyboardFocusOutline")));
        tabs.ItemContainerStyle=style;
        return tabs;
    }
    // Playlist: change the wallpaper on its own every few minutes, from favourites or the whole library.
    private StackPanel WallpaperPlaylistSettings(Settings preferences,Action changed)
    {
        var body=new StackPanel();
        body.Children.Add(UI.Caption("MayBi puts the next wallpaper on each screen. Placement, brightness and sound stay as you set them.",11,UI.Muted));
        var options=new StackPanel();
        body.Children.Add(Check("Change wallpapers automatically",preferences.WallpaperRotate,v=>{preferences.WallpaperRotate=v;options.IsEnabled=v;}));
        options.IsEnabled=preferences.WallpaperRotate;
        options.Children.Add(UI.Caption("Change every",12,UI.Muted));
        var every=new ComboBox{SelectedValuePath="Tag",Margin=new(0,4,0,8)};UI.LocalizedName(every,"Change every");
        foreach(int minutes in Settings.WallpaperRotateChoices)
            every.Items.Add(new ComboBoxItem{Tag=minutes,Content=minutes<60?Localization.Format("{0} min",minutes):minutes<1440?Localization.Format("{0} h",minutes/60):Localization.Text("Once a day")});
        every.SelectedValue=preferences.WallpaperRotateMinutes;
        every.SelectionChanged+=(_,_)=>{if(every.SelectedValue is int minutes){preferences.WallpaperRotateMinutes=minutes;Save();}};
        options.Children.Add(every);
        options.Children.Add(Check("Only favourites",preferences.WallpaperRotateFavorites,v=>preferences.WallpaperRotateFavorites=v));
        options.Children.Add(Check("Random order",preferences.WallpaperRotateShuffle,v=>preferences.WallpaperRotateShuffle=v));
        options.Children.Add(Check("Keep the wallpaper during games",preferences.WallpaperRotatePauseGames,v=>preferences.WallpaperRotatePauseGames=v));
        var status=UI.Caption("",11,UI.Muted);Accessibility.Live(status);
        var next=UI.CaptionButton("Next wallpaper",()=>
        {
            if(app.WallpaperRotation==null){Accessibility.Announce(status,Localization.Text("Wallpaper controls are unavailable in this isolated session."));return;}
            Accessibility.Announce(status,Localization.Text(app.WallpaperRotation.Advance()?"Next wallpaper is on the screen.":"Add at least two wallpapers to the playlist."));
            changed();
        });
        options.Children.Add(next);options.Children.Add(status);
        int favourites=app.Settings.WallpaperLibrary.Count(e=>e.Favorite);
        options.Children.Add(UI.Caption(favourites>0?Localization.Format("Favourites: {0}. Mark more with the heart on a card.",favourites)
            :Localization.Text("No favourites yet, so the whole library takes part. Mark wallpapers with the heart on a card."),11,UI.Muted));
        body.Children.Add(options);
        return body;
    }
    private static string WallpaperCacheSize(string folder)
    {
        long bytes=0;
        try{if(Directory.Exists(folder))bytes=new DirectoryInfo(folder).EnumerateFiles("*",SearchOption.AllDirectories).Sum(f=>f.Length);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
        return bytes<1024*1024?Localization.Format("{0} KB",(bytes/1024d).ToString("0",CultureInfo.CurrentCulture))
            :Localization.Format("{0} MB",(bytes/1048576d).ToString("0.#",CultureInfo.CurrentCulture));
    }
    // Keeps copies touched in the last minute: one of them may be the picture Windows is showing right now.
    internal static int ClearWallpaperCache(string folder,Action<Exception> log)
    {
        int removed=0;
        if(!Directory.Exists(folder))return 0;
        foreach(var file in new DirectoryInfo(folder).EnumerateFiles("*",SearchOption.AllDirectories).ToArray())
        {
            if(DateTime.UtcNow-file.LastWriteTimeUtc<TimeSpan.FromMinutes(1))continue;
            try{file.Delete();removed++;}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){log(ex);}
        }
        return removed;
    }
    private static StackPanel WallpaperPillHeader(string glyph,TextBlock label)
    {
        var icon=UI.Text(glyph,13,SettingsTheme.Quiet);icon.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        icon.Margin=new(0,0,8,0);icon.VerticalAlignment=VerticalAlignment.Center;label.VerticalAlignment=VerticalAlignment.Center;
        var row=new StackPanel{Orientation=Orientation.Horizontal};row.Children.Add(icon);row.Children.Add(label);return row;
    }
    private static ControlTemplate WallpaperPillTemplate()
    {
        var frame=new FrameworkElementFactory(typeof(Border));frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(17));
        frame.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
        frame.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Control.BorderBrushProperty));
        frame.SetValue(Border.BorderThicknessProperty,new TemplateBindingExtension(Control.BorderThicknessProperty));
        frame.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));
        frame.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        var template=new ControlTemplate(typeof(Button)){VisualTree=frame};
        var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(Control.BackgroundProperty,SettingsTheme.Card));template.Triggers.Add(hover);
        return template;
    }
    // A tab slot that only hosts the Create button: it never becomes the selected section.
    private static Style WallpaperBareTabStyle()
    {
        var style=new Style(typeof(TabItem));
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(ContentPresenter.ContentSourceProperty,"Header");
        style.Setters.Add(new Setter(Control.TemplateProperty,new ControlTemplate(typeof(TabItem)){VisualTree=presenter}));
        return style;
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
        var selected=new Trigger{Property=ListBoxItem.IsSelectedProperty,Value=true};selected.Setters.Add(new Setter(Control.BackgroundProperty,Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.SelectionSurface));selected.Setters.Add(new Setter(Control.ForegroundProperty,Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.NeutralAccent));selected.Setters.Add(new Setter(Control.BorderBrushProperty,Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.NeutralAccent));style.Triggers.Add(selected);
        var focused=new Trigger{Property=UIElement.IsKeyboardFocusedProperty,Value=true};focused.Setters.Add(new Setter(Control.BorderBrushProperty,Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.NeutralAccent));style.Triggers.Add(focused);return style;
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
        var modStatus=UI.Caption("",11,UI.Muted);Accessibility.Live(modStatus);
        body.Children.Add(UI.CaptionButton("Copy lock screen mod code",()=>
        {
            try
            {
                using var stream=typeof(App).Assembly.GetManifestResourceStream("MayBi.LockScreenMod.cpp")??throw new InvalidOperationException("The lock screen mod is not part of this build.");
                using var reader=new System.IO.StreamReader(stream,System.Text.Encoding.UTF8);
                Clipboard.SetText(reader.ReadToEnd());
                Accessibility.Announce(modStatus,Localization.Text("Mod code copied. In Windhawk choose Create a new mod, paste it, then Compile and Enable."));
            }
            catch(Exception ex) when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException or System.IO.IOException)
            {app.Store.Log(ex);Accessibility.Announce(modStatus,Localization.Text("Could not copy the mod code."));}
        }));
        body.Children.Add(modStatus);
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
