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
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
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
    private ComboBox? wallpaperDisplayPicker;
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
        IReadOnlyList<WallpaperMonitor> availableMonitors=Array.Empty<WallpaperMonitor>();
        var library=new ListBox{SelectionMode=SelectionMode.Single};
        UI.LocalizedName(library,"Wallpaper library");
        var gallery=BuildWallpaperGallery(library,cancellation.Token);
        gallery.ShowBadges(preferences.WallpaperShowTypeBadges);
        gallery.Motion=!preferences.ReduceMotion;
        gallery.Place=PlaceOf;
        gallery.IsLock=entry=>s.WallpaperLockProfiles.LastOrDefault()?.EntryId==entry.Id;
        gallery.IsOwn=entry=>entry.Path.StartsWith(SandboxFolder,StringComparison.OrdinalIgnoreCase);
        gallery.FavoriteChanged+=_=>app.ChangeSettings();
        string activeWallpapers=ActiveWallpapers();
        string ActiveWallpapers()=>string.Join("|",s.WallpaperAssignments.Select(a=>a.EntryId+"@"+a.Monitor).Order(StringComparer.Ordinal))+"|"+s.WallpaperLockProfiles.LastOrDefault()?.EntryId;
        var selectedTitle=UI.Caption("Choose a wallpaper",17);var kindHint=UI.Caption("Add an image, video or Wallpaper Engine project to get started.",12,UI.Muted);
        var previewImage=new Image{Stretch=Stretch.Uniform,SnapsToDevicePixels=true};
        RenderOptions.SetBitmapScalingMode(previewImage,BitmapScalingMode.HighQuality);
        var previewShade=new Border{Background=Brushes.Black,Opacity=0,IsHitTestVisible=false};
        var previewHint=UI.Caption("No preview available",12,UI.Muted);
        var wallpaperPreview=new WallpaperManagerPreview(previewImage,previewShade,previewHint,wallpaperDesktopPreviewOverride,24){Wide=true,HeightLimit=300};
        // The library shows the same picture beside the cards; it repeats whatever the preview has now.
        var livePicture=new ImageBrush();
        foreach(var (brushProperty,imageProperty) in new[]{(ImageBrush.ImageSourceProperty,nameof(Image.Source)),(TileBrush.StretchProperty,nameof(Image.Stretch))})
            BindingOperations.SetBinding(livePicture,brushProperty,new Binding(imageProperty){Source=previewImage});
        var sideArt=new Border{Background=livePicture};sideArt.SetBinding(EffectProperty,new Binding(nameof(Effect)){Source=previewImage});
        var sideShade=new Border{Background=Brushes.Black};sideShade.SetBinding(OpacityProperty,new Binding(nameof(Opacity)){Source=previewShade});
        var sideHint=UI.Caption("",12,SettingsTheme.Quiet);sideHint.HorizontalAlignment=HorizontalAlignment.Center;sideHint.VerticalAlignment=VerticalAlignment.Center;sideHint.Margin=new(14);sideHint.TextAlignment=TextAlignment.Center;
        var sidePicture=new Grid{ClipToBounds=true,Background=SettingsTheme.IconSurface,Children={sideArt,sideShade,sideHint}};
        sidePicture.SizeChanged+=(_,args)=>
        {
            if(args.WidthChanged)sidePicture.Height=Math.Round(args.NewSize.Width*9/16);
            sidePicture.Clip=new RectangleGeometry(new Rect(0,0,args.NewSize.Width,args.NewSize.Height+24),17,17);
        };
        var monitorBox=wallpaperDisplayPicker=new ComboBox{Margin=new(0,4,0,10)};UI.LocalizedName(monitorBox,"Wallpaper display");
        bool refreshingMonitors=false;
        // The screens ticked in "Where to put"; the header's list shows the same choice.
        var pickedMonitors=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var screenTiles=new Canvas{Margin=new(0,5,0,5)};
        var screenBox=new Border{Margin=new(0,6,0,0),CornerRadius=new(12),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=SettingsTheme.CardRaised,Child=screenTiles};
        ComboBox lockMode=null!;CheckBox restoreLock=null!;var ownTiles=new UniformGrid{Columns=4};
        var put=WallpaperAccentButton(UI.CaptionButton("Put¦wallpaper",()=>{},true));
        bool lockToo=preferences.WallpaperLockModFeed||s.WallpaperAssignments.Any(a=>a.EntryId==s.WallpaperLockProfiles.LastOrDefault()?.EntryId);
        var placement=new ComboBox{ItemsSource=WallpaperPlacement.Choices,ItemTemplate=Localization.OptionTemplate,SelectedItem="Fill",Margin=new(0,4,0,8)};UI.LocalizedName(placement,"Image placement");
        AppearanceOptions.Decorate(placement,"wallpaper-placement",Draft,WallpaperPlacement.Choices);
        var volume=new Slider{Minimum=0,Maximum=100,TickFrequency=1,IsSnapToTickEnabled=true,Value=0,Margin=new(0,4,0,8)};UI.LocalizedName(volume,"Wallpaper volume");
        var brightness=new Slider{Minimum=30,Maximum=100,Value=100,TickFrequency=1,IsSnapToTickEnabled=true,Margin=new(0,4,0,8)};
        UI.LocalizedName(brightness,"Wallpaper brightness");
        var blur=new Slider{Minimum=0,Maximum=100,Value=0,TickFrequency=1,IsSnapToTickEnabled=true,Margin=new(0,4,0,8)};
        UI.LocalizedName(blur,"Wallpaper blur");
        var speed=new ComboBox{Margin=new(0,4,0,8),SelectedValuePath="Tag"};
        UI.LocalizedName(speed,"Wallpaper video playback speed");
        foreach(double rate in new[]{.5,.75,1,1.25,1.5})
            speed.Items.Add(new ComboBoxItem{Tag=rate,Content=rate.ToString("0.##",CultureInfo.CurrentCulture)+"×"});
        speed.SelectedValue=1d;
        var speedSlider=new Slider{Minimum=.5,Maximum=1.5,Value=1,TickFrequency=.25,IsSnapToTickEnabled=true,SmallChange=.25,LargeChange=.25};
        UI.LocalizedName(speedSlider,"Playback speed");
        speedSlider.ValueChanged+=(_,_)=>speed.SelectedValue=Math.Round(speedSlider.Value*4)/4;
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
        var feedback=UI.Caption("",12,UI.Muted);UI.LocalizedName(feedback,"Wallpaper status");Accessibility.Live(feedback);
        var playbackState=UI.Caption(manager.PlaybackStatus,12,UI.Muted);UI.LocalizedName(playbackState,"Animated wallpaper playback status");Accessibility.Live(playbackState);
        var activationState=UI.Caption("",11,UI.Muted);UI.LocalizedName(activationState,"Wallpaper apply status");Accessibility.Live(activationState);
        var engineState=UI.Caption("",12,UI.Muted);
        var apply=UI.CaptionButton("Apply wallpaper",()=>{},true);var pause=UI.CaptionButton("Pause / resume",()=>{});var remove=UI.CaptionButton("Remove from library",()=>{});
        Func<WallpaperLockScreenSource,byte[],CancellationToken,Task>? setLockScreen=app.DiagnosticMode
            ?wallpaperLockScreenOverride:(_,png,token)=>app.LockScreenFrame.ApplyAsync(png,token);
        var lockScreenAction=UI.CaptionButton("Set lock screen background",()=>{},true);
        MayFinderAppearance.Preserve(lockScreenAction);
        var lockScreenNote=UI.Caption("",11,UI.Muted);
        var lockScreenStatus=UI.Caption("",11,UI.Muted);Accessibility.Live(lockScreenStatus);
        UI.LocalizedName(lockScreenStatus,"Lock screen status");
        var lockMotionAction=StartPill("Preview scene animation","Play¦lock wallpaper",()=>{});
        var lockMotionStatus=UI.Caption("",11,UI.Muted);Accessibility.Live(lockMotionStatus);
        var frameControls=new StackPanel();
        var framePosition=new Slider{Minimum=0,Maximum=100,Value=25,TickFrequency=1,IsSnapToTickEnabled=true,Margin=new(0,4,0,0)};
        UI.LocalizedName(framePosition,"Video frame position");
        var lockPlacement=new ComboBox{ItemsSource=new[]{"Fill","Fit","Stretch"},ItemTemplate=Localization.OptionTemplate,SelectedItem="Fill",Margin=new(0,4,0,8)};
        UI.LocalizedName(lockPlacement,"Lock screen image placement");
        var lockBrightness=LockSlider("Lock screen brightness",30,100,100);
        var lockBlur=LockSlider("Lock screen blur",0,12,0);
        var lockAppearanceControls=new StackPanel();
        var showLockClock=new CheckBox{Content=Localization.Text("Show preview clock"),IsChecked=true,Margin=new(0,4,0,6)};
        var showLockWidgets=new CheckBox{Content=Localization.Text("Show preview widgets"),Margin=new(0,0,0,6)};
        var showSignIn=new CheckBox{Content=Localization.Text("Preview sign-in screen"),Margin=new(0,0,0,6)};
        var showCurrentLock=new CheckBox{Content=Localization.Text("Preview current Windows background"),Margin=new(0,6,0,6)};
        foreach(var option in new[]{showLockClock,showLockWidgets,showSignIn,showCurrentLock}){option.Content=null;option.Margin=new(0);}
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
        previewSceneAction.Content="\u25B6  "+Localization.Text("Show the movement¦wallpaper");previewSceneAction.HorizontalAlignment=HorizontalAlignment.Left;previewSceneAction.Padding=new(0,5,10,6);previewSceneAction.MinHeight=0;
        previewSceneAction.ToolTip=Localization.Text("Scene previews run the installed project's scripts in the MayBi renderer.");
        previewSceneAction.Visibility=Visibility.Collapsed;
        var sceneCoverNote=UI.Caption("",11,SettingsTheme.Quiet);
        Accessibility.Live(sceneCoverNote);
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
        nativeScene.Children.Add(UI.CaptionButton("Choose MayBi scene helper…",ChooseSceneHost));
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
        WallpaperMonitor[] SelectedMonitors()=>availableMonitors.Where(monitor=>pickedMonitors.Contains(monitor.Id)).ToArray();
        bool LockTarget()=>target.SelectedValue is true;
        WallpaperMonitor? PreviewMonitor()=>(!LockTarget()&&monitorBox.SelectedItem is ComboBoxItem{Tag:WallpaperMonitor selected})?selected:
            availableMonitors.FirstOrDefault(monitor=>monitor.Primary)??availableMonitors.FirstOrDefault();
        string PlaceOf(WallpaperEntry entry)
        {
            var numbers=availableMonitors.Where(monitor=>s.WallpaperAssignments.Any(a=>a.Monitor.Equals(monitor.Id,StringComparison.OrdinalIgnoreCase)&&a.EntryId==entry.Id)).Select(monitor=>monitor.Index+1).ToArray();
            return numbers.Length==0?"":numbers.Length==1?Localization.Format("Display {0}",numbers[0]):Localization.Format("Displays {0}¦wallpaper",string.Join(", ",numbers));
        }
        LockScreenAppearance LockAppearance()=>new(lockPlacement.SelectedItem as string??"Fill",lockBrightness.Value/100,lockBlur.Value);
        double Speed()=>speed.SelectedValue is double rate?rate:1d;
        double Blur()=>Math.Round(blur.Value)*12/100;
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
            sideHint.Visibility=previewHint.Visibility;sideHint.Text=selected==null?Localization.Text("Choose a wallpaper"):previewHint.Text;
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
        void LiveLook(double? light=null,double? soft=null,double? loud=null,double? pace=null)
        {
            if(loadingEditor||Selected() is not {} playing||playing.Kind=="Image")return;
            var on=SelectedMonitors();
            if(!on.Any(m=>s.WallpaperAssignments.Any(a=>a.Monitor==m.Id&&a.EntryId==playing.Id)))return;
            try{manager.Adjust(playing,on,light,soft,loud,pace);app.ChangeSettingsSoon();}
            catch(Exception ex){Report(ex);}
        }
        brightness.ValueChanged+=(_,_)=>LiveLook(light:brightness.Value/100);
        blur.ValueChanged+=(_,_)=>LiveLook(soft:Blur());
        volume.ValueChanged+=(_,_)=>LiveLook(loud:volume.Value/100);
        speed.SelectionChanged+=(_,_)=>LiveLook(pace:Speed());
        brightness.ValueChanged+=(_,_)=>EditAppearance();
        blur.ValueChanged+=(_,_)=>EditAppearance();
        volume.ValueChanged+=(_,_)=>RememberWallpaperDraft();
        speed.SelectionChanged+=(_,_)=>{speedSlider.Value=Speed();desktopMotion.SetSpeed(Speed());RememberWallpaperDraft();};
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
            lockMotionAction.Content=Localization.Text("Play¦lock wallpaper");
            UI.LocalizedName(lockMotionAction,"Preview scene animation");
            UpdateAppearancePreview();
        }
        async Task PreviewLockMotion(WallpaperFrameRequest capture)
        {
            using var request=CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);
            lockMotion=request;
            lockMotionAction.Content=Localization.Text("Stop¦lock wallpaper");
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
                    UI.Named(option,full);AutomationProperties.SetHelpText(option,monitor.Id);monitorBox.Items.Add(option);
                }
                if(monitors.Count>1)monitorBox.Items.Add(new ComboBoxItem{Content=Localization.Text("All displays"),Tag="All"});
                int selected=wallpaperSelectedMonitorId=="All"&&monitors.Count>1?monitors.Count:monitors.ToList().FindIndex(x=>x.Id==wallpaperSelectedMonitorId);
                monitorBox.SelectedIndex=selected>=0?selected:Math.Max(0,monitors.ToList().FindIndex(x=>x.Primary));
            }
            catch(Exception ex){Report(ex);}
            finally{refreshingMonitors=false;}
            FollowPicker();
        }
        bool PlayNative()=>Selected()?.Kind=="Engine"&&playScene.IsEnabled;
        // Mockup mk60-screens: the screens stand as they stand on the desk, with their own shape and turn.
        void RenderScreens()
        {
            screenTiles.Children.Clear();
            var places=WallpaperScreenPlaces(availableMonitors.Select(m=>m.Bounds).ToList(),screenTiles.ActualWidth>0?screenTiles.ActualWidth:260);
            screenTiles.Height=places.Count>0?places.Max(p=>p.Bottom)+10:60;
            for(int i=0;i<places.Count;i++)
            {
                var monitor=availableMonitors[i];
                var tile=WallpaperScreenTile(monitor,livePicture,places[i].Size,pickedMonitors.Contains(monitor.Id),()=>PickMonitor(monitor.Id));
                Canvas.SetLeft(tile,places[i].X);Canvas.SetTop(tile,places[i].Y);screenTiles.Children.Add(tile);
            }
        }
        screenTiles.SizeChanged+=(_,args)=>{if(args.WidthChanged)RenderScreens();};
        // A screen plugged in, unplugged or turned shows at once.
        void DisplaysChanged(object? sender,EventArgs args)=>Dispatcher.BeginInvoke(()=>
        {
            if(!live)return;
            try{manager.RefreshDisplays();RefreshMonitors();}catch(Exception ex){Report(ex);}
        });
        screenTiles.Loaded+=(_,_)=>{Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplaysChanged;Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplaysChanged;};
        screenTiles.Unloaded+=(_,_)=>Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplaysChanged;
        void PickMonitor(string id)
        {
            if(!pickedMonitors.Remove(id))pickedMonitors.Add(id);
            // The controls keep what is on the panel now, so a second tick does not bring back older values.
            if(Selected() is {} item&&editorKey is {} key&&wallpaperEditorDrafts.TryGetValue(key,out var draft))wallpaperEditorDrafts[(item.Id,PickedKey())]=draft;
            wallpaperSelectedMonitorId=PickedKey();
            refreshingMonitors=true;
            try{if(pickedMonitors.Count>0)monitorBox.SelectedItem=monitorBox.Items.OfType<ComboBoxItem>().FirstOrDefault(option=>pickedMonitors.Count==1?option.Tag is WallpaperMonitor one&&pickedMonitors.Contains(one.Id):option.Tag is "All");}
            finally{refreshingMonitors=false;}
            RenderScreens();_=LoadSelection();
        }
        string PickedKey()=>pickedMonitors.Count==1?pickedMonitors.First():pickedMonitors.Count==availableMonitors.Count?"All":string.Join("+",pickedMonitors.Order(StringComparer.Ordinal));
        void FollowPicker()
        {
            pickedMonitors.Clear();
            foreach(var monitor in monitorBox.SelectedItem is ComboBoxItem{Tag:WallpaperMonitor one}?new[]{one}:availableMonitors)pickedMonitors.Add(monitor.Id);
            RenderScreens();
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
            detailKind.Text=item==null?kindHint.Text:WallpaperLink.IsLink(item)?Localization.Text(WallpaperLink.IsVideo(item)?"Video · from a link":"Site · from a link"):Localization.Text(item.Kind switch{"Image"=>"Photo¦wallpaper","Video"=>"Video","Web"=>"Web¦wallpaper","Engine"=>"Scene",_=>item.Kind})+(gallery.Facts(item) is {Width:>0} info?$" · {info.Width} × {info.Height}":"")+
                (item.WorkshopId.Length>0?" · "+Localization.Text("from Steam¦wallpaper"):"");
            var source=loadingEditor?null:WallpaperLockScreen.Source(item,packagePath);
            var lockSource=lockTarget?source:null;
            bool sceneFrame=source?.Kind==WallpaperLockScreenSourceKind.SceneFrame;
            bool videoFrame=lockSource?.Kind==WallpaperLockScreenSourceKind.VideoFrame;
            double position=videoFrame?framePosition.Value/100:0;
            bool sceneApproved=item!=null&&(scenePreviewApprovals.Contains(item.Path)||s.WallpaperAssignments.Any(a=>a.EntryId==item.Id&&a.NativeSceneApproved));
            bool canRenderScene=sceneApproved||wallpaperFrameOverride!=null;
            previewSceneAction.Visibility=sceneFrame&&nativeReady&&!sceneApproved&&(!lockTarget||!current)?Visibility.Visible:Visibility.Collapsed;
            bool missingHost=scene&&!loadingEditor&&nativePath.Length==0&&wallpaperFrameOverride==null&&(!lockTarget||!current);
            sceneCoverNote.Text=Localization.Text(desktopPreview==null?"The exact scene preview requires the MayBi scene renderer.":
                "This preview uses the scene cover. The exact image requires the MayBi scene renderer.");
            sceneCoverNote.Visibility=missingHost?Visibility.Visible:Visibility.Collapsed;
            var lockCapture=lockSource!=null&&!current&&(!sceneFrame||canRenderScene&&(nativeReady||wallpaperFrameOverride!=null))
                ?Frame(lockSource,position,nativePath,PreviewMonitor(),sceneFrame&&item!=null?LockProfile(item).Properties:null,true):null;
            if(lockCapture!=lastLockFrame)_ = RefreshLockPreview(lockCapture);
            bool showDesktop=!lockTarget&&!loadingEditor&&!desktopPreviewSuspended&&!gallery.HoverPlaying&&sidePicture.IsVisible;
            bool playDesktop=showDesktop&&!scene&&!preferences.ReduceMotion;
            var desktopCapture=showDesktop&&sceneFrame&&canRenderScene&&source!=null&&(nativeReady||wallpaperFrameOverride!=null)
                ?Frame(source,0,nativePath,PreviewMonitor(),propertyValues,false):null;
            _=RefreshDesktopMotion(desktopCapture,playDesktop?item:null);
            frameControls.Visibility=videoFrame?Visibility.Visible:Visibility.Collapsed;
            lockAppearanceControls.IsEnabled=!current&&lockSource!=null;
            lockAuthorArea.Visibility=sceneFrame&&properties.Count>0?Visibility.Visible:Visibility.Collapsed;
            lockAuthorArea.IsEnabled=!current;
            hideSceneClock.Visibility=lockTarget&&sceneFrame&&clockOff.Count>0?Visibility.Visible:Visibility.Collapsed;
            if(hideSceneClock.Visibility==Visibility.Visible&&item!=null)
                hideSceneClock.IsEnabled=clockOff.Any(option=>!LockProfile(item).Properties.TryGetValue(option.Key,out var value)||
                    value.GetRawText()!=option.Value.GetRawText());
            lockScreenAction.IsEnabled=setLockScreen!=null&&lockImage!=null&&!applyingLockScreen&&!current;
            lockMotionAction.IsEnabled=lockMotion!=null||lockSource?.Kind==WallpaperLockScreenSourceKind.SceneFrame&&!current&&!gallery.HoverPlaying&&!preferences.ReduceMotion&&(!app.DiagnosticMode||allowDiagnosticLockMotion)&&!preparingFrame&&lockImage!=null&&nativeReady;
            lockScreenNote.Text=Localization.Text(lockSource?.Kind switch
            {
                WallpaperLockScreenSourceKind.VideoFrame=>"Choose the video frame Windows will use as a still image.",
                WallpaperLockScreenSourceKind.SceneFrame when missingHost=>"The scene renderer is required to set this scene on the lock screen.",
                WallpaperLockScreenSourceKind.SceneFrame=>"Windows uses a still frame of the scene. Author settings are applied to this frame.",
                WallpaperLockScreenSourceKind.Image when item?.Kind=="Image"=>"Windows will use this photo as the lock screen background.",
                WallpaperLockScreenSourceKind.Image or WallpaperLockScreenSourceKind.GifFrame=>"Windows will use a still cover from this project.",
                _=>"Add an image, a video or a project with a cover to set the lock screen background."
            });
            apply.IsEnabled=!loadingEditor&&item!=null&&monitors.Length>0&&WallpaperLibraryService.Available(item.Path)&&(!scene||manager.EngineReady);
            apply.Content=Localization.Text(scene?"Apply with Wallpaper Engine":"Apply wallpaper");
            pause.IsEnabled=animated&&manager.HasVideos||scene&&!native&&manager.EngineReady;
            remove.IsEnabled=item!=null;
            placementSection.Visibility=item?.Kind is "Image" or "Video"||scene?Visibility.Visible:Visibility.Collapsed;
            appearanceSettings.Visibility=item?.Kind is "Image" or "Video" or "Web"||nativeReady?Visibility.Visible:Visibility.Collapsed;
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
            sceneHostState.Text=(item==null?null:manager.SceneStatus(item,monitors))??Localization.Text(nativePath.Length>0?"MayBi scene renderer is available.":"This build has no MayBi scene renderer.");
            sceneAssetsState.Text=preferences.WallpaperSceneAssetsPath.Length>0?preferences.WallpaperSceneAssetsPath:Localization.Text("Using the scene helper default assets.");
            playScene.Visibility=scene&&packagePath.Length>0?Visibility.Visible:Visibility.Collapsed;
            playScene.IsEnabled=nativeReady&&!loadingEditor&&monitors.Length>0;
            bool byMayBi=PlayNative();
            put.IsEnabled=item!=null&&!loadingEditor&&!applyingLockScreen&&(pickedMonitors.Count>0&&(byMayBi||apply.IsEnabled)||lockToo&&pickedMonitors.Count==0&&setLockScreen!=null);
            // Both ways to run a scene are ready: the big button uses MayBi, the other one stays among the extras.
            apply.Visibility=scene&&byMayBi&&manager.EngineReady?Visibility.Visible:Visibility.Collapsed;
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
            // A short list is worth seeing at once.
            propertiesDisclosure.IsExpanded=properties.Count<=6;
            foreach(var group in properties.GroupBy(p=>p.Group))
            {
                var content=WallpaperAuthorPanel();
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
                blur.Value=(cached?.Blur??applied?.Blur??0)*100/12;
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
            if(!refreshingMonitors&&monitorBox.SelectedItem is ComboBoxItem choice)wallpaperSelectedMonitorId=choice.Tag is WallpaperMonitor display?display.Id:"All";
            RefreshModeMenu();
            if(!refreshingMonitors)FollowPicker();
            monitorBox.ToolTip=(monitorBox.SelectedItem as ComboBoxItem)?.ToolTip;
            AutomationProperties.SetHelpText(monitorBox,monitorBox.ToolTip?.ToString()??"");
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
                bool useAppearance=selected.Kind is "Image" or "Video" or "Web";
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
            await ApplyLock(capture,png,appearance,saved,lockScreenStatus);
        };
        async Task ApplyLock(WallpaperFrameRequest capture,byte[]? ready,LockScreenAppearance appearance,WallpaperLockProfile saved,TextBlock report)
        {
            applyingLockScreen=true;RefreshButtons();
            Accessibility.Announce(report,Localization.Text("Setting the Windows lock screen background…"));
            try
            {
                var image=await WallpaperLockScreen.ComposeAsync(ready??await PrepareFrame(capture,cancellation.Token),appearance,capture.Width,capture.Height,cancellation.Token);
                await setLockScreen!(capture.Source,image,cancellation.Token);
                if(s.WallpaperLibrary.Any(entry=>entry.Id==saved.EntryId))
                {
                    s.WallpaperLockProfiles.RemoveAll(profile=>profile.EntryId==saved.EntryId);
                    s.WallpaperLockProfiles.Add(saved);
                    if(!app.DiagnosticMode)app.ChangeSettings();
                }
                if(live){Accessibility.Announce(report,Localization.Text("Windows lock screen background updated."));MarkPlaces();}
            }
            catch(OperationCanceledException){}
            catch(Exception ex)
            {
                app.Store.Log(ex);
                if(live)Accessibility.Announce(report,Localization.Text("Windows could not set this lock screen background."));
            }
            finally{applyingLockScreen=false;if(live)RefreshButtons();}
        }
        void RenderLockTiles()
        {
            ownTiles.Children.Clear();
            var entries=s.WallpaperLibrary.OrderByDescending(entry=>gallery.IsLock(entry)).ThenByDescending(entry=>entry.Favorite).ThenByDescending(entry=>entry.AddedAt??DateTime.MinValue).Take(7).ToList();
            if(Selected() is {} chosen&&!entries.Contains(chosen)){if(entries.Count==7)entries.RemoveAt(6);entries.Insert(0,chosen);}
            foreach(var entry in entries)
            {
                var picture=new Border{CornerRadius=new(15,15,4,4),Background=SettingsTheme.IconSurface};
                gallery.Paint(picture,entry);
                // Mockup mk28-14: on the small lock tiles the clock stands near the top, clear of the sun.
                var clock=WallpaperClock(17,false);clock.VerticalAlignment=VerticalAlignment.Top;clock.Margin=new(0,6,0,0);
                var art=new Border{Height=74,Child=new Grid{Children={picture,clock}}};
                var tile=PetTile(art,entry.Name.Length>0?entry.Name:"Wallpaper",null,entry==Selected()&&showCurrentLock.IsChecked!=true,()=>
                {
                    lockMode.SelectedIndex=1;showCurrentLock.IsChecked=false;gallery.Select(entry.Id);
                    RenderLockTiles();
                },true);
                AutomationProperties.SetAutomationId(tile,"wallpaper-lock:"+entry.Id);
                ownTiles.Children.Add(tile);
            }
            var whole=UI.CaptionButton("The whole library¦wallpaper",()=>selectWallpaperTab?.Invoke("collection"));
            whole.Background=Brushes.Transparent;whole.BorderThickness=new(0);whole.Padding=new(0);whole.Margin=new(0,0,8,8);whole.MinHeight=100;whole.Tag=new CornerRadius(18);
            whole.HorizontalContentAlignment=HorizontalAlignment.Stretch;whole.VerticalContentAlignment=VerticalAlignment.Stretch;MayFinderAppearance.Preserve(whole);
            var words=UI.Caption("The whole library¦wallpaper",12.5,SettingsTheme.Bone);words.FontWeight=FontWeights.SemiBold;words.HorizontalAlignment=HorizontalAlignment.Center;words.VerticalAlignment=VerticalAlignment.Center;words.TextAlignment=TextAlignment.Center;
            whole.Content=new Grid{Children={new System.Windows.Shapes.Rectangle{RadiusX=17,RadiusY=17,Stroke=SettingsTheme.Line,StrokeThickness=1,StrokeDashArray=new([4,3])},
                new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={new System.Windows.Shapes.Path{Data=Geometry.Parse("M1,0 h5 a1,1 0 0 1 1,1 v5 a1,1 0 0 1 -1,1 h-5 a1,1 0 0 1 -1,-1 v-5 a1,1 0 0 1 1,-1 z M10,0 h5 a1,1 0 0 1 1,1 v5 a1,1 0 0 1 -1,1 h-5 a1,1 0 0 1 -1,-1 v-5 a1,1 0 0 1 1,-1 z M1,9 h5 a1,1 0 0 1 1,1 v5 a1,1 0 0 1 -1,1 h-5 a1,1 0 0 1 -1,-1 v-5 a1,1 0 0 1 1,-1 z M10,9 h5 a1,1 0 0 1 1,1 v5 a1,1 0 0 1 -1,1 h-5 a1,1 0 0 1 -1,-1 v-5 a1,1 0 0 1 1,-1 z"),
                    Fill=SettingsTheme.Bone,Width=16,Height=16,HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,0,0,7)},words}}}};
            ownTiles.Children.Add(whole);
        }
        // "Together with the desktop": the same wallpaper with the same look goes to the lock screen.
        async Task PutOnLock(WallpaperEntry item)
        {
            if(applyingLockScreen||setLockScreen==null||WallpaperLockScreen.Source(item,packagePath) is not {} source)return;
            bool scene=source.Kind==WallpaperLockScreenSourceKind.SceneFrame;
            string host=manager.ResolveSceneHost(preferences.WallpaperSceneHostPath);
            if(scene&&host.Length==0&&wallpaperFrameOverride==null)
            {
                Accessibility.Announce(activationState,Localization.Text("The scene renderer is required to set this scene on the lock screen."));
                return;
            }
            var look=new LockScreenAppearance(placement.SelectedItem is "Fit" or "Stretch"?(string)placement.SelectedItem:"Fill",Math.Max(.3,brightness.Value/100),Blur());
            var saved=new WallpaperLockProfile{EntryId=item.Id,Placement=look.Placement,Brightness=look.Brightness,Blur=look.Blur,FramePosition=LockProfile(item).FramePosition,Properties=new(propertyValues)};
            wallpaperLockDrafts.Remove(item.Id);lockDraftId=null;
            var capture=Frame(source,source.Kind==WallpaperLockScreenSourceKind.VideoFrame?saved.FramePosition/100:0,host,PreviewMonitor(),scene?propertyValues:null,true);
            await ApplyLock(capture,null,look,saved,activationState);
        }
        void MarkPlaces()
        {
            if(ActiveWallpapers() is var nowActive&&nowActive!=activeWallpapers){activeWallpapers=nowActive;gallery.Refresh();RenderLockTiles();}
        }
        put.Click+=async(_,_)=>
        {
            if(Selected() is not {} item)return;
            if(pickedMonitors.Count>0)(PlayNative()?playScene:apply).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            if(lockToo)await PutOnLock(item);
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
                token.ThrowIfCancellationRequested();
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
                token.ThrowIfCancellationRequested();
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
        wallpaperPreview.View.IsVisibleChanged+=(_,_)=>{if(live)RefreshButtons();};
        sidePicture.IsVisibleChanged+=(_,_)=>{if(live)RefreshButtons();};
        string cacheFolder=Path.Combine(app.Store.DirectoryPath,"wallpaper-image-cache");
        string ClearCache()=>Localization.Format("Removed {0} files. MayBi makes them again when needed.",ClearWallpaperCache(cacheFolder,app.Store.Log));
        void ChooseEngine()
        {
            var picker=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Choose installed Wallpaper Engine"),Filter="Wallpaper Engine|wallpaper32.exe;wallpaper64.exe"};
            if(picker.ShowDialog(this)!=true)return;
            if(!new WallpaperEngineClient().Available(picker.FileName)){Report(new InvalidOperationException(Localization.Text("Choose installed Wallpaper Engine")));return;}
            preferences.WallpaperEnginePath=picker.FileName;Save();RefreshButtons();
        }
        engineBody.Children.Add(addProject);engineBody.Children.Add(engineState);engineBody.Children.Add(discover);engineBody.Children.Add(discoveryStatus);engineBody.Children.Add(downloaded);engineBody.Children.Add(addDownloaded);
        engineBody.Children.Add(UI.CaptionButton("Open Wallpaper Engine",()=>{try{if(manager.EngineInstalled)Process.Start(new ProcessStartInfo(manager.EnginePath){UseShellExecute=true});else Process.Start(new ProcessStartInfo("steam://run/431960"){UseShellExecute=true});}catch(Exception ex){Report(ex);}}));
        engineBody.Children.Add(UI.CaptionButton("Refresh engine status",RefreshButtons));engineBody.Children.Add(UI.CaptionButton("Browse Steam Workshop",()=>{try{Process.Start(new ProcessStartInfo("https://steamcommunity.com/app/431960/workshop/"){UseShellExecute=true});}catch(Exception ex){Report(ex);}}));
        engineBody.Children.Add(UI.Caption("Steam Workshop link or item ID",12,UI.Muted));engineBody.Children.Add(workshopInput);
        async Task<bool> ImportWorkshopDownload(string id,CancellationToken token)
        {
            if(app.DiagnosticMode)return false;
            var item=await Task.Run(()=>WallpaperLibraryService.FindDownloaded(WallpaperLibraryService.InstalledSteamRoots(),id,token),token);
            token.ThrowIfCancellationRequested();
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
        // ---- Library: filters, cards, and the panel of the chosen wallpaper
        var add=WallpaperAccentButton(UI.CaptionButton("Add wallpaper…",()=>{},true));
        add.Content="+  "+Localization.Text("Add¦wallpaper");add.Padding=new(18,0,20,1);add.Height=38*Math.Max(1,Accessibility.TextScale);add.VerticalAlignment=VerticalAlignment.Center;
        var libraryBar=WallpaperToolbar(gallery.SearchField,gallery.SortBox,add);
        // What a scene still needs before it can be shown; the lines follow the open tab.
        var sceneHints=new StackPanel{Margin=new(0,8,0,0),Children={previewSceneAction,sceneCoverNote}};
        speedSettings.Children.Add(WallpaperSlider("Speed¦wallpaper",speedSlider,value=>value.ToString("0.0#",CultureInfo.CurrentCulture)+"×"));
        audioSettings.Children.Add(WallpaperSlider("Volume¦wallpaper",volume,value=>value.ToString("0",CultureInfo.CurrentCulture)+" %"));
        appearanceSettings.Children.Add(WallpaperSlider("Brightness",brightness,value=>value.ToString("0",CultureInfo.CurrentCulture)+" %"));
        appearanceSettings.Children.Add(WallpaperSlider("Blur¦wallpaper",blur,value=>value.ToString("0",CultureInfo.CurrentCulture)+" %"));
        propertiesDisclosure.Content=propertiesHost;
        authorArea.Children.Add(propertiesDisclosure);
        desktopSettings.Children.Add(WallpaperCaps("Settings of this wallpaper¦wallpaper"));
        desktopSettings.Children.Add(speedSettings);desktopSettings.Children.Add(audioSettings);desktopSettings.Children.Add(appearanceSettings);
        desktopSettings.Children.Add(authorArea);
        desktopSettings.Children.Add(WallpaperCaps("Where to put¦wallpaper"));
        desktopSettings.Children.Add(UI.Caption("Desktop",12,SettingsTheme.Quiet));desktopSettings.Children.Add(screenBox);
        desktopSettings.Children.Add(new Border{Margin=new(0,8,0,0),Child=UI.Caption("Lock screen",12,SettingsTheme.Quiet)});
        var lockTile=new Border{Margin=new(0,6,0,0)};
        void RenderLockTile()
        {
            var tile=WallpaperTarget(Localization.Text(lockToo?"Together with the desktop¦wallpaper":"Stays as it is¦wallpaper"),Localization.Text("Lock screen"),livePicture,
            new(Math.Max(120,lockTile.ActualWidth>0?lockTile.ActualWidth-6:200),96),WallpaperClock(28,true),lockToo,()=>{lockToo=!lockToo;RenderLockTile();RefreshButtons();});
            tile.Margin=new(0,0,0,4);lockTile.Child=tile;
        }
        lockTile.SizeChanged+=(_,args)=>{if(args.WidthChanged)RenderLockTile();};RenderLockTile();
        desktopSettings.Children.Add(lockTile);
        put.Margin=new(0,12,0,0);put.Padding=new(12,9,12,10);put.HorizontalAlignment=HorizontalAlignment.Stretch;put.FontSize=14*Accessibility.TextScale;
        desktopSettings.Children.Add(put);
        activationState.Margin=new(0,8,0,0);playbackState.Margin=new(0,4,0,0);
        // With nothing to say the two lines take no room between the button and what follows.
        var silent=new Style(typeof(TextBlock),activationState.Style);
        silent.Triggers.Add(new Trigger{Property=TextBlock.TextProperty,Value="",Setters={new Setter(VisibilityProperty,Visibility.Collapsed)}});
        activationState.Style=silent;
        // "Nothing is playing" is no news under a picture that stands still.
        void ShowPlayback()=>playbackState.Visibility=manager.HasVideos?Visibility.Visible:Visibility.Collapsed;
        ShowPlayback();
        desktopSettings.Children.Add(activationState);desktopSettings.Children.Add(playbackState);
        placementSection.Children.Add(UI.Caption("Image placement",12,UI.Muted));placementSection.Children.Add(placement);
        projectProperties.Children.Add(webHelp);projectProperties.Children.Add(nativeSetup);
        projectProperties.Children.Add(addCover);projectProperties.Children.Add(listAssets);
        projectProperties.Children.Add(sceneAssets);projectProperties.Children.Add(importAsset);projectProperties.Children.Add(sceneRenderer);
        var extras=new WrapPanel{Margin=new(0,8,0,0)};
        foreach(var button in new[]{apply,applyProperties,pause,stop,remove})extras.Children.Add(button);
        var more=WallpaperMoreLine(placementSection,extras,projectProperties);
        WallpaperArea(more,"wallpaper-more-actions","More actions");
        detailTitle.FontSize=15*Accessibility.TextScale;detailTitle.FontWeight=FontWeights.SemiBold;detailTitle.TextWrapping=TextWrapping.Wrap;detailKind.TextWrapping=TextWrapping.Wrap;detailKind.Margin=new(0,2,0,0);
        var sideHints=new StackPanel();
        var side=new Border{CornerRadius=new(18),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=SettingsTheme.Card,VerticalAlignment=VerticalAlignment.Top,
            Child=new StackPanel{Children={sidePicture,new StackPanel{Margin=new(14,12,14,14),Children={detailTitle,detailKind,sideHints,desktopSettings,more}}}}};
        MayFinderAppearance.Preserve(side);WallpaperArea(side,"wallpaper-area:properties","Selected wallpaper properties");
        var columns=WallpaperColumns(gallery.Filters,gallery.Root,side);
        void FitLibrary()=>library.MaxHeight=Math.Max(560*Accessibility.TextScale,Math.Max(side.ActualHeight,gallery.Filters.View.ActualHeight));
        side.SizeChanged+=(_,_)=>FitLibrary();
        WallpaperArea(gallery.Root,"wallpaper-area:library","Wallpaper library collection");
        var recent=WallpaperRecentStrip(gallery,manager,()=>SelectedMonitors() is {Length:>0} ticked?ticked:availableMonitors,Report,RefreshButtons);
        var collection=new StackPanel{Children={libraryBar,recent.View,TaggedCard("Library",new Border{Child=columns})}};

        // ---- Workshop
        var workshop=new StackPanel{Children={WallpaperPublicCatalogControls(workshopInput,ImportWorkshopDownload,cancellation.Token,manager),
            RareSettings("Workshop downloads and import","2 rare settings: add by a link or from a folder",PageCard(null,engineBody))}};

        // ---- Lock screen
        var lockChip=new Border{Child=new StackPanel{Orientation=Orientation.Horizontal,Children={
                new System.Windows.Shapes.Ellipse{Width=6,Height=6,Fill=SettingsTheme.NeutralAccent,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,7,0)},
                new TextBlock{Text=Localization.Text("Lock screen"),FontSize=12*Accessibility.TextScale,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White},
                new TextBlock{Text="  "+Localization.Text("how it will look¦wallpaper"),FontSize=12*Accessibility.TextScale,Foreground=UI.Brush("#C8FFFFFF")}}},
            Background=UI.Brush("#A6141414"),CornerRadius=new(11),Padding=new(11,5,12,6),Margin=new(12),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false};
        var lockStage=new Grid{Margin=new(0,14,0,6),Children={wallpaperPreview.View,lockChip}};
        var lockHints=new StackPanel();
        UI.LocalizedName(ownTiles,"Lock screen background");
        // As on the desktop: the live picture is passed on. Own: the one set here stays. Windows: MayBi leaves the lock screen alone.
        lockMode=StartChoice("Lock screen wallpaper",["As on the desktop¦wallpaper","Own¦lock wallpaper","As in Windows¦wallpaper"],
            preferences.WallpaperLockModFeed?0:preferences.WallpaperRestoreLockScreenFrame&&s.WallpaperLockProfiles.Count>0?1:2,index=>
            {
                preferences.WallpaperLockModFeed=index==0;
                restoreLock.IsChecked=index==1||index==0&&restoreLock.IsChecked==true;
                showCurrentLock.IsChecked=index==2&&showCurrentLock.IsEnabled;
                if(index==0&&PreviewMonitor() is {} primary&&s.WallpaperAssignments.FirstOrDefault(a=>a.Monitor.Equals(primary.Id,StringComparison.OrdinalIgnoreCase)) is {} shown)gallery.Select(shown.EntryId);
                RenderLockTiles();
            });
        restoreLock=GestureSwitch("Restore the last MayBi lock screen image after sign-in and sleep",preferences.WallpaperRestoreLockScreenFrame,on=>preferences.WallpaperRestoreLockScreenFrame=on);
        WallpaperAccentButton(lockScreenAction,"Put on the lock screen¦wallpaper");lockScreenAction.Padding=new(16,7,16,8);lockScreenAction.HorizontalAlignment=HorizontalAlignment.Left;
        lockScreenAction.Margin=new(RowTextInset+2,4,0,4);lockScreenStatus.Margin=lockScreenNote.Margin=new(RowTextInset+2,2,0,4);lockScreenNote.TextWrapping=lockScreenStatus.TextWrapping=TextWrapping.Wrap;
        var lockWhat=PageCard("What is on the lock screen¦wallpaper",
            CardRow("Lock screen wallpaper¦wallpaper","Seen when the PC is locked and when you sign in.¦wallpaper",lockMode),
            CardBlock("From your library¦wallpaper","Press one and it shows on the preview.¦wallpaper",ownTiles),
            lockScreenNote,new StackPanel{Children={lockScreenAction,lockScreenStatus}});
        var service=UI.Text(LockScreenHostStatus.Describe(),12,SettingsTheme.Quiet);service.TextWrapping=TextWrapping.Wrap;service.Margin=new(0,3,0,0);Accessibility.Live(service);
        var serviceButton=WallpaperAccentButton(StartPill("Install or update MayBi service","Install or update¦wallpaper",async()=>
        {
            Accessibility.Announce(service,Localization.Text("Windows asks permission to update the MayBi service."));
            var result=await NetworkCounterSetup.Request(false);
            Accessibility.Announce(service,Localization.Text(result.Success?"MayBi service updated.":result.Status)+" "+LockScreenHostStatus.Describe());
        }));
        var serviceHeading=RowHeading(RowBadge("MayBi service¦wallpaper"),RowTitle("MayBi service¦wallpaper"),"Moves the picture on the real lock screen. Windows asks for permission.¦wallpaper");
        ((StackPanel)serviceHeading.Children[1]).Children.Add(service);
        lockMotionStatus.Margin=new(RowTextInset+2,2,0,6);
        var lockLive=PageCard("Live wallpapers¦wallpaper",CardRow(RowLayout(serviceHeading,serviceButton)),
            CardRow("See how it will look¦wallpaper","Works for scenes.¦wallpaper",lockMotionAction),
            CardRow("Bring the picture back after sleep and sign-in¦wallpaper","",restoreLock),
            CardRow("Lock now¦wallpaper","Check it for real.¦wallpaper",StartPill("Lock now","Lock¦wallpaper",()=>app.LiveLock?.Show())),lockMotionStatus);
        frameControls.Children.Add(CardRow("Frame of the video¦wallpaper","Windows shows a still picture: choose the moment.¦wallpaper",WallpaperTrack("Video frame position","wallpaper-lock-frame",framePosition," %",25)));
        var openWindows=StartPill("Open Windows lock screen settings","Open¦wallpaper",()=>
        {
            if(app.DiagnosticMode)return;
            try{using var settings=Process.Start(new ProcessStartInfo("ms-settings:lockscreen"){UseShellExecute=true});}
            catch(Exception ex){app.Store.Log(ex);Accessibility.Announce(windowsStatus,ex.Message);}
        });
        lockAppearanceControls.Children.Add(CardRow("Brightness¦lock wallpaper","",WallpaperTrack("Lock screen brightness","wallpaper-lock-brightness",lockBrightness," %",100)));
        lockAppearanceControls.Children.Add(CardRow("Blur¦lock wallpaper","",WallpaperTrack("Lock screen blur","wallpaper-lock-blur",lockBlur," px",0)));
        lockAppearanceControls.Children.Add(frameControls);
        windowsStatus.Margin=new(RowTextInset+2,2,0,4);
        var lockPicture=PageCard("Picture¦lock wallpaper",lockAppearanceControls,
            CardRow("Windows settings¦lock wallpaper","The clock and notifications on the lock screen.¦wallpaper",openWindows),windowsStatus);
        var lockClock=LockClockCard(preferences,back=>{if(Selected() is {} shown)gallery.Paint(back,shown);},()=>UpdateAppearancePreview(),out var renderLockClock);
        var idle=new[]{0,1,2,3,5,10,15,20,30,45,60}.Append(preferences.WallpaperLiveLockIdleMinutes).Distinct().Order().ToArray();
        lockAuthorArea.Children.Add(hideSceneClock);
        lockSettings.Children.Add(lockHints);lockSettings.Children.Add(lockWhat);lockSettings.Children.Add(lockClock);lockSettings.Children.Add(lockLive);lockSettings.Children.Add(lockPicture);
        lockSettings.Children.Add(RareSettings("Rare lock screen settings","7 rare settings: MayBi’s own lock screen, what the preview shows",
            PageCard("Own lock screen¦wallpaper",
                CardRow("MayBi’s own lock screen¦wallpaper","Full-screen, used while the wallpaper is not “As on the desktop”.¦wallpaper",GestureSwitch("Live lock screen",preferences.WallpaperLiveLockEnabled,on=>{preferences.WallpaperLiveLockEnabled=on;OwnLockClock();UpdateAppearancePreview();})),
                CardRow("Show by itself¦wallpaper","After this time without the mouse and keyboard. Not over a film or a game.¦wallpaper",StartChoice("Show after inactivity",
                    idle.Select(minutes=>minutes==0?Localization.Text("Only by the button"):Localization.Format("{0} min",minutes)).ToArray(),Array.IndexOf(idle,preferences.WallpaperLiveLockIdleMinutes),index=>preferences.WallpaperLiveLockIdleMinutes=idle[index]))),
            PageCard("Preview¦wallpaper",CardRow("How the picture fits¦wallpaper","",lockPlacement),
                CardRow("Show the clock¦lock preview","",showLockClock),CardRow("Show widgets¦lock preview","",showLockWidgets),
                CardRow("Show the sign-in screen¦lock preview","",showSignIn),CardRow("Show the Windows picture¦lock preview","The one set in Windows now.¦lock preview",showCurrentLock),lockAuthorArea)));
        var lockView=TaggedCard("Lock screen background",new Border{Child=new StackPanel{Children={lockStage,lockSettings}}});
        lockView.IsVisibleChanged+=(_,_)=>{if(!lockView.IsVisible)StopLockMotion();else{RenderLockTiles();renderLockClock();OwnLockClock();}};
        void OwnLockClock()=>DependRows(lockClock,preferences.WallpaperLiveLockEnabled,"MayBi’s own lock screen¦wallpaper","Wallpapers","Selected wallpaper","Live lock screen");

        // ---- The six tabs
        gallery.FactsRead+=()=>
        {
            if(gallery.Selected is {} shown&&!WallpaperLink.IsLink(shown)&&gallery.Facts(shown) is {Width:>0} info&&!detailKind.Text.Contains('×'))
                detailKind.Text=Localization.Text(shown.Kind switch{"Image"=>"Photo¦wallpaper","Video"=>"Video","Web"=>"Web¦wallpaper","Engine"=>"Scene",_=>shown.Kind})+$" · {info.Width} × {info.Height}"+(shown.WorkshopId.Length>0?" · "+Localization.Text("from Steam¦wallpaper"):"");
        };
        var rotation=WallpaperRotationTab(preferences,gallery,()=>{RefreshLibrary();Changed();});
        var pauses=WallpaperPauseTab(preferences,ClearCache);
        var options=WallpaperOptionsTab(preferences,gallery,ClearCache,()=>WallpaperCacheSize(cacheFolder),
            ()=>preferences.WallpaperEnginePath.Length>0?preferences.WallpaperEnginePath:manager.EngineInstalled?manager.EnginePath:"",ChooseEngine,
            ()=>{try{manager.RefreshDisplays();RefreshMonitors();_=LoadSelection();}catch(Exception ex){Report(ex);}});
        // Keep every view attached: taking one out would cancel the library's requests and detach the controller.
        var views=new Grid();var strip=new SettingsTabStrip();
        var tabViews=new FrameworkElement[]{collection,workshop,rotation,pauses,lockView,options};
        for(int i=0;i<tabViews.Length;i++)
        {
            string id=WallpaperTabs[i].Id;
            WallpaperArea(tabViews[i],"wallpaper-view:"+id,WallpaperTabs[i].Label);views.Children.Add(tabViews[i]);
            strip.Add(WallpaperTabs[i].Label,"wallpaper-tab:"+id,()=>selectWallpaperTab?.Invoke(id));
        }
        pageTabsHost.Content=strip;
        void SelectView(string id)
        {
            int index=Math.Max(0,Array.FindIndex(WallpaperTabs,tab=>tab.Id==id));
            wallpaperManagerTab=WallpaperTabs[index].Id;
            strip.Select(index);feedback.Text="";
            bool locking=wallpaperManagerTab=="lock";
            var hints=locking?lockHints:sideHints;
            if(!ReferenceEquals(sceneHints.Parent,hints)){(sceneHints.Parent as Panel)?.Children.Remove(sceneHints);hints.Children.Add(sceneHints);}
            for(int i=0;i<tabViews.Length;i++)tabViews[i].Visibility=i==index?Visibility.Visible:Visibility.Collapsed;
            // Everything else on the page speaks about the desktop.
            target.SelectedValue=locking;
        }
        selectWallpaperTab=SelectView;
        feedback.Margin=new(2,10,2,0);
        var workspace=new StackPanel{Children={views,feedback}};
        page.Children.Add(workspace);
        void Press(Button button)=>button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        add.Click+=(_,_)=>OpenGlassMenu(add,close=>new UIElement[]
        {
            GlassRow("image","Pictures and videos¦wallpaper","From this computer¦wallpaper",()=>Press(import),close),
            GlassRow("folder","A project folder¦wallpaper","Wallpaper Engine¦folder",()=>Press(addProject),close),
            GlassRow("link","A link¦wallpaper","A site or a video¦wallpaper",()=>OpenWallpaperLink(manager,entry=>{app.ChangeSettings();RefreshLibrary(entry.Id);},Report),close),
            GlassRow("downloads","Find in the Workshop¦wallpaper","Thousands of live wallpapers¦wallpaper",()=>SelectView("workshop"),close),
            GlassRow("sparkles","Make your own¦wallpaper","Colors, a photo, shapes¦wallpaper",()=>Navigate("Sandbox"),close)
        });
        SelectView((preferences.WallpaperRememberManagerTab?wallpaperManagerTab:null)??preferences.WallpaperManagerHomeTab);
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
            activationState.Text=Localization.Text(manager.Status);
            MarkPlaces();
            playbackState.Text=Localization.Text(manager.PlaybackStatus);ShowPlayback();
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
        UI.Named(element,Localization.Text(caption));AutomationProperties.SetAutomationId(element,id);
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
    private static Brush WallpaperButtonInk(Brush background)
    {
        if(Accessibility.HighContrast)return SystemColors.HighlightTextBrush;
        if(background is not SolidColorBrush solid)return Brushes.Black;
        static double Linear(byte value){double v=value/255d;return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);}
        var c=solid.Color;double luminance=.2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);
        return luminance>.179?Brushes.Black:Brushes.White;
    }
}
