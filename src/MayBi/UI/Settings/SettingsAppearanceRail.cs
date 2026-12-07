using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace MayBi;

internal static class AppearancePreviewPaint
{
    internal static bool IsLight(Settings settings,bool systemLight)=>MayFinderAppearance.ResolveStyle(settings.MayFinderStyle,systemLight)=="Light";
    internal static Brush Ink(Settings settings,bool systemLight)=>
        Accessibility.HighContrast?SystemColors.WindowTextBrush:IsLight(settings,systemLight)?UI.Brush("#171C21"):Brushes.White;

    internal static Brush Theme(Settings settings,bool systemLight,Brush glass,double min=.28)
    {
        if(Accessibility.HighContrast)return SystemColors.WindowBrush;
        return MayFinderAppearance.ResolveStyle(settings.MayFinderStyle,systemLight) switch
        {
            "Light"=>SurfaceMaterial.Light,
            "Dark"=>SurfaceMaterial.Dark,
            _=>GlassTransparency.Apply(glass,settings,min)
        };
    }
}

public sealed partial class SettingsWindow
{
    private enum PreviewPlacement { Auto, Right, Top }

    private sealed class PreviewLayoutPreferences
    {
        public PreviewLayoutPreferences() { }
        public PreviewPlacement Placement { get; set; }
    }

    private const string PreviewLayoutDocument="settings-preview-layout";
    private Border? appearanceRail;
    private ScrollViewer? appearanceRailScroll;
    private readonly Border appearancePreviewBody=new();
    private readonly TextBlock appearancePreviewName=UI.Text("",14);
    private readonly TextBlock appearancePreviewValue=UI.Text("",12);
    private readonly TextBlock appearancePreviewNote=UI.Text("",11);
    private Button? appearanceRailToggle;
    private ComboBox? appearanceRailPlacement;
    private TextBlock? islandPreviewSampleLabel;
    private Border? appearanceRailHeader;
    private static bool UsesContextRail(string category)=>category is "Appearance" or "Ambience" || UsesGeometryPage(category)||UsesDesktopPreviewRail(category);
    private Func<string>? activeAppearanceValue;
    private IslandSettingDemo? appearanceIsland;
    private PetAnimationPreview? appearancePet;
    private string? currentAppearanceScene;
    private bool appearancePreviewScheduled,appearanceRailExpanded=true,appearanceSystemLight,appearanceDarkWallpaper;
    private string appearanceNavigationPage="media";
    private TimerAppearance nextAppearanceAuto=TimerAppearance.Liquid;
    private PreviewPlacement previewPlacement;
    private double appearanceSceneHeightLimit=double.PositiveInfinity;

    private void InitializeAppearanceRail(Grid workspace)
    {
        appearanceSystemLight=ThemeInk.SystemLight;
        var placement=app.Store.Load<PreviewLayoutPreferences>(PreviewLayoutDocument).Placement;
        if(Enum.IsDefined(placement))previewPlacement=placement;
        var appearanceRailLayout=new Grid{ClipToBounds=true};
        appearanceRailLayout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        appearanceRailLayout.RowDefinitions.Add(new());
        var header=new DockPanel{Margin=new(13,9,13,8)};
        appearanceRailToggle=GeneralAction("Collapse live preview","Collapse",()=>
        {
            appearanceRailExpanded=!appearanceRailExpanded;
            refreshSettingsLayout?.Invoke();
        });
        appearanceRailToggle.Margin=new(7,0,0,0);
        DockPanel.SetDock(appearanceRailToggle,Dock.Right);header.Children.Add(appearanceRailToggle);
        appearanceRailPlacement=new ComboBox{MinWidth=80,MinHeight=34,VerticalAlignment=VerticalAlignment.Center,Margin=new(8,0,0,0)};
        UI.LocalizedName(appearanceRailPlacement,"Preview position");
        AutomationProperties.SetAutomationId(appearanceRailPlacement,"preview-placement");
        foreach(var (position,caption) in new[]{(PreviewPlacement.Auto,"Automatic"),(PreviewPlacement.Right,"Right"),(PreviewPlacement.Top,"Top")})
        {
            var choice=new ComboBoxItem{Content=Localization.Text(caption),Tag=position};
            AutomationProperties.SetAutomationId(choice,"preview-placement:"+position.ToString().ToLowerInvariant());
            appearanceRailPlacement.Items.Add(choice);
        }
        appearanceRailPlacement.SelectedIndex=(int)previewPlacement;
        appearanceRailPlacement.SelectionChanged+=(_,eventArgs)=>
        {
            if(!ReferenceEquals(eventArgs.OriginalSource,appearanceRailPlacement)||
                appearanceRailPlacement.SelectedItem is not ComboBoxItem {Tag:PreviewPlacement selected}||selected==previewPlacement)return;
            previewPlacement=selected;
            appearanceRailExpanded=true;
            refreshSettingsLayout?.Invoke();
            try{app.Store.Save(PreviewLayoutDocument,new PreviewLayoutPreferences{Placement=selected});}
            catch(System.IO.IOException error){app.Store.Log(error);}
            catch(UnauthorizedAccessException error){app.Store.Log(error);}
        };
        DockPanel.SetDock(appearanceRailPlacement,Dock.Right);header.Children.Add(appearanceRailPlacement);
        islandPreviewSampleLabel=UI.Caption("Example data",10,SettingsTheme.Quiet);
        islandPreviewSampleLabel.Visibility=Visibility.Collapsed;
        var title=UI.Caption("Appearance live preview",17,SettingsTheme.Bone);
        title.FontWeight=FontWeights.SemiBold;title.VerticalAlignment=VerticalAlignment.Center;
        AutomationProperties.SetHeadingLevel(title,AutomationHeadingLevel.Level2);
        header.Children.Add(new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={title,islandPreviewSampleLabel}});
        appearanceRailHeader=new Border{Child=header,BorderBrush=SettingsTheme.LineSoft};
        appearanceRailLayout.Children.Add(appearanceRailHeader);
        var context=new Grid{Margin=new(0,0,0,8)};
        context.ColumnDefinitions.Add(new(){Width=new GridLength(2,GridUnitType.Star)});
        context.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        appearancePreviewName.FontWeight=FontWeights.SemiBold;
        appearancePreviewName.Foreground=SettingsTheme.Bone;
        appearancePreviewName.Margin=new(0,0,6,0);
        appearancePreviewValue.Foreground=HomeAccentInk();
        appearancePreviewValue.TextAlignment=TextAlignment.Right;
        Grid.SetColumn(appearancePreviewValue,1);
        context.Children.Add(appearancePreviewName);
        context.Children.Add(appearancePreviewValue);
        appearancePreviewNote.Foreground=SettingsTheme.Quiet;
        appearancePreviewNote.Margin=new(0,8,0,0);
        var stack=new StackPanel {Margin=new(12,3,12,12),Children={context,appearancePreviewBody,appearancePreviewNote}};
        appearanceRailScroll=UI.Scroll(stack);
        appearanceRailScroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        UI.LocalizedName(appearanceRailScroll,"Preview content viewport");
        AutomationProperties.SetAutomationId(appearanceRailScroll,"preview-content-viewport");
        // Keep the native scrollbar discoverable whenever the preview has more content.
        ScrollChrome.SetEnabled(appearanceRailScroll,false);
        appearanceRailScroll.Loaded+=(_,_)=>
        {
            appearanceRailScroll.ApplyTemplate();
            if(appearanceRailScroll.Template.FindName("PART_VerticalScrollBar",appearanceRailScroll) is ScrollBar bar)
                bar.Opacity=.9;
        };
        Grid.SetRow(appearanceRailScroll,1);
        appearanceRailLayout.Children.Add(appearanceRailScroll);
        appearanceRail=new GeneralPreviewSurface{Child=appearanceRailLayout,CornerRadius=new(15),BorderThickness=new(1),
            BorderBrush=SettingsTheme.Line,Background=SettingsTheme.Card,Visibility=Visibility.Collapsed};
        UI.LocalizedName(appearanceRail,"Selected setting preview");
        AutomationProperties.SetAutomationId(appearanceRail,"appearance-live-preview");
        AutomationProperties.SetAutomationId(appearancePreviewName,"appearance-preview-title");
        AutomationProperties.SetAutomationId(appearancePreviewValue,"appearance-preview-value");
        MayFinderAppearance.Preserve(appearanceRail);
        Grid.SetRow(appearanceRail,1);
        Grid.SetColumn(appearanceRail,1);
        workspace.Children.Add(appearanceRail);
        Closed+=(_,_)=>{ClearAppearancePreview();ClearAmbiencePreview();ClearGeometryPreview();};
    }

    private double ArrangeAppearanceRail(Grid workspace)
    {
        bool showing=UsesContextRail(current);
        bool geometry=UsesGeometryPage(current);
        bool islandCards=UsesIslandCards(current)||current=="Ambience";
        double scale=Accessibility.TextScale;
        double rightThreshold=previewPlacement==PreviewPlacement.Right
            ?(islandCards?615:660):(islandCards?680:750);
        bool side=showing&&previewPlacement!=PreviewPlacement.Top&&workspace.ActualWidth>=rightThreshold*scale&&workspace.ActualHeight>=310;
        double width=side?Math.Max(workspace.ActualWidth*(islandCards?.445:.415),(islandCards?294:310)*scale):0;
        double topHeight=Math.Min(appearanceRailExpanded?Math.Min(workspace.ActualHeight*.58,520):61*scale,
            Math.Max(0,workspace.ActualHeight-72));
        var reservedHeight=new GridLength(showing&&!side?topHeight:0);
        geometryViewportLimit=side?double.PositiveInfinity:Math.Clamp(topHeight-155*scale,60,300);
        appearanceSceneHeightLimit=side?double.PositiveInfinity:Math.Max(72,topHeight-180*scale);
        appearanceIsland?.SetSceneHeightLimit(appearanceSceneHeightLimit);
        if(geometry)geometryPreview?.SetViewportLimit(geometryViewportLimit);
        if(workspace.RowDefinitions[0].Height!=reservedHeight)workspace.RowDefinitions[0].Height=reservedHeight;
        if(appearanceRail==null||appearanceRailToggle==null||appearanceRailScroll==null||appearanceRailPlacement==null)return width;
        appearanceRail.Visibility=showing?Visibility.Visible:Visibility.Collapsed;
        if(!showing)return width;
        var prefix=current.ToLowerInvariant()+"-";
        AutomationProperties.SetAutomationId(appearanceRail,prefix+"live-preview");
        AutomationProperties.SetAutomationId(appearancePreviewName,prefix+"preview-title");
        AutomationProperties.SetAutomationId(appearancePreviewValue,prefix+"preview-value");
        AutomationProperties.SetAutomationId(appearancePreviewBody,prefix+"preview-scene");
        appearanceRail.Background=Accessibility.HighContrast?SystemColors.WindowBrush:MayFinderAppearance.Light?UI.Brush("#EDF1F2"):UI.Brush("#292D2D");
        Grid.SetColumn(appearanceRail,side?1:0);
        Grid.SetRow(appearanceRail,side?1:0);
        double top=current=="Appearance"?28:ActualHeight<600?64:UsesIslandCards(current)
            ?Math.Round(18+72*Accessibility.TextScale):Math.Round(28+88*Accessibility.TextScale);
        appearanceRail.Margin=side?new(5,top,17,16):new(16,8,16,3);
        appearanceRail.VerticalAlignment=side?VerticalAlignment.Top:VerticalAlignment.Stretch;
        appearanceRail.MaxHeight=side?Math.Max(110,workspace.ActualHeight-top-16):double.PositiveInfinity;
        string placementHelp=Localization.Text(previewPlacement==PreviewPlacement.Right&&!side
            ?"The preview moves to the right when the window has enough room."
            :"Choose where the live preview appears.");
        appearanceRailPlacement.ToolTip=placementHelp;
        AutomationProperties.SetHelpText(appearanceRailPlacement,placementHelp);
        appearanceRailToggle.Visibility=side?Visibility.Collapsed:Visibility.Visible;
        if(islandPreviewSampleLabel!=null)islandPreviewSampleLabel.Visibility=islandCards&&(side||appearanceRailExpanded)?Visibility.Visible:Visibility.Collapsed;
        if(appearanceRailHeader!=null)appearanceRailHeader.BorderThickness=islandCards?new(0,0,0,1):new(0);
        appearanceRailToggle.Content=UI.Caption(appearanceRailExpanded?"Collapse":"Expand",11);
        UI.LocalizedName(appearanceRailToggle,appearanceRailExpanded?"Collapse live preview":"Expand live preview");
        AutomationProperties.SetAutomationId(appearanceRailToggle,prefix+"preview-toggle");
        appearanceRailScroll.Visibility=side||appearanceRailExpanded?Visibility.Visible:Visibility.Collapsed;
        bool desktopRail=UsesDesktopPreviewRail(current);
        appearancePreviewNote.Visibility=geometry||desktopRail?Visibility.Collapsed:Visibility.Visible;
        if(desktopRail&&appearanceRailScroll.Visibility==Visibility.Visible&&appearancePreviewBody.Child==null)RefreshSelectedSetting();
        return width;
    }

    private void ClearAppearancePreview()
    {
        appearancePet?.Dispose();
        appearancePet=null;
        appearanceIsland=null;
        activeAppearanceOption=null;
        activeAppearanceValue=null;
        currentAppearanceScene=null;
        layoutAppearanceRows=null;
        appearanceRows.Clear();
        appearancePreviewBody.Child=null;
    }

    private void RequestAppearancePreview()
    {
        if(current!="Appearance"||appearancePreviewScheduled)return;
        appearancePreviewScheduled=true;
        _=Dispatcher.BeginInvoke(DispatcherPriority.Render,()=>
        {
            appearancePreviewScheduled=false;
            if(current=="Appearance"&&activeAppearanceOption!=null)PaintAppearancePreview(activeAppearanceOption);
        });
    }

    private void PaintAppearancePreview(AppearanceOption option)
    {
        string id=option.Id;
        bool changed=currentAppearanceScene!=id;
        if(changed)
        {
            appearancePet?.Dispose();
            appearancePet=null;
            appearanceIsland=null;
            appearanceRailScroll?.ScrollToTop();
        }
        currentAppearanceScene=id;
        appearancePreviewName.Text=Localization.Text(option.Title);
        appearancePreviewValue.Text=activeAppearanceValue?.Invoke()??"";
        appearancePreviewNote.Text=Localization.Text(option.Help);
        if(id is "shape" or "same" or "islandColor" or "collapsedColor" or "collapsedOpacity" or "useTheme" or "accent" or "opacity" or "blackGlass" or "album" or "glassStrength")
        {
            if(appearanceIsland==null)
            {
                appearanceIsland=new IslandSettingDemo("Color & material",option.Title,Draft,false,null,appearanceTheme:true,
                    assistantEnabled:app.Assistant.Options.Enabled,islandCharacter:app.Assistant.Options.IslandCharacter);
                appearanceIsland.SetSceneHeightLimit(appearanceSceneHeightLimit);
                appearancePreviewBody.Child=appearanceIsland;
            }
            appearanceIsland.Refresh(Draft,appearancePreviewValue.Text);
            return;
        }
        if(id is "petAnimations" or "timerLook")
        {
            if(appearancePet==null)
            {
                appearancePet=new PetAnimationPreview(Draft){Height=id=="timerLook"?287:419};
                appearancePreviewBody.Child=appearancePet;
            }
            if(id=="timerLook")
            {
                appearancePet.ControlsViewport.Visibility=Visibility.Collapsed;
                var mode=Enum.TryParse<TimerAppearance>(Draft.PowerTimerAppearance,out var explicitMode)?explicitMode:nextAppearanceAuto;
                if(changed||paintedTimerChoice!=Draft.PowerTimerAppearance)
                {
                    paintedTimerChoice=Draft.PowerTimerAppearance;
                    appearancePet.SelectAppearance(mode);
                    appearancePet.Appearance();
                }
                appearancePreviewNote.Text=Localization.Text(Draft.PowerTimerAppearance switch
                {
                    "Liquid"=>"The glass drop widens before the time appears.",
                    "Spring"=>"The capsule settles with a soft bounce.",
                    "Quiet"=>"The capsule appears without changing shape.",
                    _=>"The timer picks one of the three effects at launch."
                });
                if(appearancePreviewBody.Child==appearancePet)
                {
                    var replay=GeneralAction("Replay transition","Replay transition",()=>
                    {
                        if(appearancePet==null)return;
                        if(Draft.PowerTimerAppearance=="Auto")
                        {
                            nextAppearanceAuto=(TimerAppearance)(((int)nextAppearanceAuto+1)%3);
                            appearancePet.SelectAppearance(nextAppearanceAuto);
                        }
                        appearancePet.Appearance();
                    });
                    replay.Margin=new(0,6,0,0);
                    appearancePreviewBody.Child=null;
                    appearancePreviewBody.Child=new StackPanel {Children={appearancePet,replay}};
                }
            }
            return;
        }
        if(changed)paintedTimerChoice="";
        FrameworkElement example=id switch
        {
            "style" or "glassOpacity" or "palette" or "tint" or "tintStrength" or "uiAccent"=>AppearanceDesktop(Draft,false),
            "contrast" or "manualOpacity"=>AppearanceContrast(),
            "controlFill" or "controlBorder" or "selection"=>ControlExample("Control colors"),
            "boldMedia" or "boldHeadings"=>ControlExample("Typography"),
            "panelDots"=>AppearanceNavigation(),
            "material"=>AppearanceDesktop(Draft,true),
            "pack"=>AppearanceDesktop(PreviewPackSettings(),false),
            "savePack" or "restorePack"=>AppearanceDesktop(Draft,false),
            "resetPage"=>AppearanceDesktop(FactoryDefaults.Create(),false),
            _=>AppearancePetSample(id)
        };
        if((id is "glassOpacity" or "palette" or "tint" or "tintStrength") && Draft.MayFinderStyle!="Glass")
            appearancePreviewNote.Text=Localization.Text("Glass tint and opacity are visible in Liquid glass mode.");
        if(id=="material")
        {
            appearancePreviewNote.Text=Localization.Text("Mica follows the wallpaper tone. Acrylic blurs the background. The Windows material is applied after Apply changes.")+
                (string.IsNullOrEmpty(MaterialResult.Actual)?"":" "+Localization.Format("Current Windows material: {0}.",Localization.Text(MaterialResult.Actual)));
        }
        if(id=="panelDots")appearancePreviewNote.Text=Localization.Text("Try the buttons inside the island. Each button opens a sample panel.");
        appearancePreviewBody.Child=example;
    }

    private string paintedTimerChoice="";

    private Settings PreviewPackSettings()
    {
        if(appearancePackExample==null)return Draft;
        var pack=appearancePackExample;
        // The pack's preview uses only its visual properties and never changes the draft.
        return new Settings 
        {
            MayFinderStyle=pack.Style,GlassPalette=pack.Palette,GlassTintColor=pack.Tint,GlassTintStrength=pack.TintStrength,
            GlassOpacity=pack.GlassOpacity,GlassStrength=pack.GlassStrength,Radius=pack.CornerRadius,
            Accent=pack.Accent,UiAccent=pack.UiAccent,Background=pack.IslandColor,CollapsedSameColor=pack.SameColor,CollapsedBackground=pack.CollapsedColor,
            CollapsedOpacity=pack.CollapsedOpacity,BoldMediaTitle=pack.BoldMediaTitle,BoldHeadings=pack.BoldHeadings,
            MayDockLibraryIconShape=pack.IconShape,MayDockLibraryShadow=pack.IconShadow,MayDockLibraryLabelSize=pack.LibraryLabelSize,
            Preset=Draft.Preset,SettingsMaterial=Draft.SettingsMaterial
        };
    }

    private Border AppearanceStage(FrameworkElement child,double height=266)
    {
        var backdrop=new Grid();
        if(!Accessibility.HighContrast)
        {
            backdrop.Background=new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill};
            if(appearanceDarkWallpaper)backdrop.Children.Add(new Border{Background=UI.Brush("#920B121E"),IsHitTestVisible=false});
        }
        else backdrop.Background=SystemColors.WindowBrush;
        backdrop.Children.Add(child);
        var rounded=SettingsIllustrations.Rounded(backdrop,12);
        rounded.Height=height;
        rounded.BorderThickness=new(1);
        rounded.BorderBrush=SettingsTheme.LineSoft;
        return rounded;
    }

    private FrameworkElement AppearanceDesktop(Settings source,bool windowOnly)
    {
        var ink=AppearancePreviewPaint.Ink(source,appearanceSystemLight);
        var surface=AppearancePreviewPaint.Theme(source,appearanceSystemLight,SurfaceMaterial.GlassIsland);
        var screen=new Grid();
        var body=new DockPanel{Margin=new(8)};
        var bar=new DockPanel{Margin=new(3,2,3,7)};
        var mark=CreateHomeBrandMark(18,13);mark.Margin=new(0,1,6,0);
        DockPanel.SetDock(mark,Dock.Left);bar.Children.Add(mark);
        bar.Children.Add(UI.Text("MayBi   ·   "+Localization.Text("Settings"),11,ink));
        DockPanel.SetDock(bar,Dock.Top);body.Children.Add(bar);
        var columns=new Grid();
        columns.ColumnDefinitions.Add(new(){Width=new GridLength(69)});
        columns.ColumnDefinitions.Add(new());
        var nav=new StackPanel();
        foreach(string label in new[]{"Theme","MayDock","MayStage"})
        {
            var title=UI.Caption(label,10,ink);title.Margin=new(3,2,2,3);
            nav.Children.Add(title);
        }
        columns.Children.Add(nav);
        var options=new StackPanel();
        var headline=UI.Caption(windowOnly?"Settings window":"Look & colors",12,ink);
        headline.FontWeight=FontWeights.SemiBold;options.Children.Add(headline);
        var selection=UI.Caption(windowOnly?SettingsBackdrop.Requested(source):source.MayFinderStyle=="System"?"Follow Windows":
            AppearanceTheme.Labels[Math.Max(0,Array.IndexOf(AppearanceTheme.Choices,source.MayFinderStyle))],10,ink);
        selection.Margin=new(4);
        options.Children.Add(new Border{Background=Accessibility.HighContrast?Brushes.Transparent:UI.Brush("#448C999E"),CornerRadius=new(4),Margin=new(0,4,0,2),Child=selection});
        options.Children.Add(UI.Caption("Buttons & input fields",10,ink));
        Grid.SetColumn(options,1);columns.Children.Add(options);body.Children.Add(columns);
        var window=new Border{MaxWidth=246,Width=246,CornerRadius=new(10),BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#80D2E2EB"),
            BorderThickness=new(1),Background=surface,Child=body,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        if(windowOnly&&!Accessibility.HighContrast)
        {
            string material=SettingsBackdrop.Requested(source);
            bool light=AppearancePreviewPaint.IsLight(source,appearanceSystemLight);
            window.Background=material=="Solid"?(light?UI.Brush("#ECEFF1"):UI.Brush("#272D30")):
                material=="Native Mica"?(light?UI.Brush("#D6E1EA"):UI.Brush("#304451")):surface;
            if(material is "Native Acrylic" or "Simulated glass")
            {
                var layers=new Grid{ClipToBounds=true};
                layers.Children.Add(new Border
                {
                    Background=new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill,Opacity=.32},
                    Effect=material=="Native Acrylic"?new BlurEffect{Radius=14}:null,
                    IsHitTestVisible=false
                });
                window.Child=layers;
                layers.Children.Add(body);
            }
        }
        screen.Children.Add(window);
        if(!windowOnly)
        {
            var surfaceSource=IslandPalette.CustomColors(source)?IslandPalette.Fill(source,true):surface;
            var label=UI.Text("MayBi     ∿∿∿    22:48",11,IslandPalette.CustomColors(source)?SettingEffectPreview.CapsuleInk(source,true):ink);
            label.HorizontalAlignment=HorizontalAlignment.Center;label.VerticalAlignment=VerticalAlignment.Center;
            var barFrame=new Border{Width=157,Height=27,Background=surfaceSource,Child=label,HorizontalAlignment=HorizontalAlignment.Center,
                VerticalAlignment=VerticalAlignment.Top,Margin=new(0,source.Preset=="Mac"?0:13,0,0),Clip=IslandGeometry.Create(157,27,source.Radius*.65,source.Preset=="Mac")};
            screen.Children.Add(barFrame);
            var dock=new StackPanel{Orientation=Orientation.Horizontal};
            foreach(var (glyph,fill) in new[]{("nav-launch","#435F74"),("folder","#755679"),("music","#47675D"),("screen","#516573")})
                dock.Children.Add(new Border{Width=21,Height=21,CornerRadius=new(source.MayDockLibraryIconShape=="Original"?3:6),
                    Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(fill),Margin=new(3,0,3,0),Child=Icons.Create(glyph,13,ink)});
            screen.Children.Add(new Border{Child=dock,Padding=new(5),CornerRadius=new(10),Background=surface,VerticalAlignment=VerticalAlignment.Bottom,
                BorderBrush=SettingsTheme.Line,BorderThickness=new(1),HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,0,0,12)});
        }
        var actions=new WrapPanel{Margin=new(0,7,0,0)};
        void Toggle(string label,Action change)
        {
            var button=GeneralAction(label,label,()=>{change();RequestAppearancePreview();});
            button.Margin=new(0,0,5,4);actions.Children.Add(button);
        }
        if(source.MayFinderStyle=="System"&&!windowOnly)
        {
            Toggle("Windows dark example",()=>appearanceSystemLight=false);
            Toggle("Windows light example",()=>appearanceSystemLight=true);
        }
        else
        {
            Toggle("Light wallpaper example",()=>appearanceDarkWallpaper=false);
            Toggle("Dark wallpaper example",()=>appearanceDarkWallpaper=true);
        }
        return new StackPanel {Children={AppearanceStage(screen),actions}};
    }

    private FrameworkElement AppearanceContrast()
    {
        var scene=new UniformGrid{Columns=2,Rows=1};
        foreach(var (label,light,luma) in new[]{("Light wallpaper example",true,.8),("Dark wallpaper example",false,.2)})
        {
            var paint=ModeContrastMaterial.Apply(Draft,UI.Brush("#66202629"),luma);
            var badge=UI.Text("22:48  ·  MayBi",11,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White);
            badge.TextAlignment=TextAlignment.Center;
            var caption=UI.Caption(label,11,Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush(light?"#172027":"#FFFFFF"));
            caption.TextAlignment=TextAlignment.Center;
            scene.Children.Add(new Border{Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(light?"#C7D5DB":"#243540"),
                Padding=new(7),Child=new StackPanel
                {
                    VerticalAlignment=VerticalAlignment.Center,
                    Children={caption,new Border{Child=badge,Margin=new(0,9,0,0),Padding=new(4,6,4,6),CornerRadius=new(14),
                        Background=Accessibility.HighContrast?SystemColors.WindowBrush:paint}}
                }});
        }
        return new Border{Child=scene,Height=142,BorderBrush=SettingsTheme.Line,BorderThickness=new(1),CornerRadius=new(10),ClipToBounds=true};
    }

    private FrameworkElement AppearanceNavigation()
    {
        var canvas=new Grid();
        var header=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
        var strip=new ScrollViewer { Content=header,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,HorizontalContentAlignment=HorizontalAlignment.Center };
        void RevealTab()
        {
            var selected=header.Children.OfType<Button>().FirstOrDefault(button=>UI.Identity(button)=="appearance-panel:"+appearanceNavigationPage);
            if(selected!=null)PanelNavigationPresentation.RevealSelection(strip,selected);
        }
        strip.Loaded+=(_,_)=>RevealTab();
        strip.ScrollChanged+=(_,e)=>{if(e.ExtentWidthChange!=0||e.ViewportWidthChange!=0)RevealTab();};
        strip.PreviewMouseWheel+=(_,e)=>
        {
            if(strip.ScrollableWidth<=0)return;
            strip.ScrollToHorizontalOffset(strip.HorizontalOffset-e.Delta*.5);e.Handled=true;
        };
        var pages=new[]{("media","Music"),("status","Status"),("launch","Launch"),("tools","Tools")};
        foreach(var (pageId,label) in pages)
        {
            string captured=pageId;
            var button=UI.Button(Localization.Text(label),()=>
            {
                appearanceNavigationPage=captured;
                PaintAppearancePreview(activeAppearanceOption!);
                if(SettingTree(appearancePreviewBody).OfType<Button>().FirstOrDefault(b=>UI.Identity(b)=="appearance-panel:"+captured) is {} next)
                    next.Focus();
            });
            button.Margin=new(1);button.MinHeight=27;button.Padding=new(4,3,4,3);button.Tag=new CornerRadius(7);
            button.Background=Brushes.Transparent;
            PanelNavigationPresentation.Apply(button,pageId,Localization.Text(label),Draft.PanelNavigationStyle,pageId==appearanceNavigationPage,UI.Brush(Draft.SelectionFill));
            AutomationProperties.SetAutomationId(button,"appearance-panel:"+pageId);
            header.Children.Add(button);
        }
        var ink=AppearancePreviewPaint.Ink(Draft,appearanceSystemLight);
        var title=UI.Caption(pages.Single(item=>item.Item1==appearanceNavigationPage).Item2,14,ink);
        title.FontWeight=Draft.BoldHeadings?FontWeights.SemiBold:FontWeights.Normal;
        var detail=UI.Caption(appearanceNavigationPage switch
        {
            "status"=>"CPU  37%   ·   RAM  42%","tools"=>"Notes · Clipboard · Timer",
            "launch"=>"Library · App search",_=>"Quiet road"
        },11,ink);
        var panel=new StackPanel{Margin=new(9),Children={strip,new Border{Height=1,Background=SettingsTheme.Line,Margin=new(0,4,0,6)},title,detail}};
        var scene=new Border
        {
            Background=AppearancePreviewPaint.Theme(Draft,appearanceSystemLight,SurfaceMaterial.GlassIsland),
            CornerRadius=Draft.Preset=="Mac"?new(0,0,13,13):new(13),BorderBrush=SettingsTheme.Line,BorderThickness=new(1),
            Margin=new(10,Draft.Preset=="Mac"?0:13,10,0),Padding=new(2),Child=panel,
            VerticalAlignment=VerticalAlignment.Top,MinHeight=119
        };
        canvas.Children.Add(scene);
        return AppearanceStage(canvas,236);
    }

    private FrameworkElement AppearancePetSample(string id)
    {
        var pet=new AssistantOrb{Character=Draft.PetCharacter,PreviewSettings=Draft,PreviewMode=true,
            ReduceMotion=Draft.PetEditorReduceMotion||Draft.ReduceMotion,Width=96,Height=96,IsHitTestVisible=false};
        var stage=AppearanceStage(new Grid{Children={pet}},204);
        var stack=new StackPanel{Children={stage}};
        if(id is "petLive" or "petRare" or "petChance" or "petPause" or "petReduced")
        {
            bool rare=id is "petRare" or "petChance" or "petPause";
            bool enabled=Draft.PetLiveReactions&&(!rare||Draft.PetRareReactions&&Draft.PetReactionChance>0);
            var button=GeneralAction("Play sample animation","Play sample animation",()=>
            {
                if(rare)pet.PlayCountdownScene(PetRareScene.TimerFeint);
                else pet.PlayPetCue(PetCue.AppLaunch);
            });
            button.Margin=new(0,8,0,0);
            button.IsEnabled=enabled;
            stack.Children.Add(button);
            if(rare)appearancePreviewNote.Text=Localization.Format("Rare scene chance: {0}%. Pause: {1} s.",Draft.PetReactionChance,Draft.PetReactionCooldownSeconds);
        }
        return stack;
    }
}

