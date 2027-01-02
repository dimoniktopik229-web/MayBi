using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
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
    private Border? appearanceRail;
    private ScrollViewer? appearanceRailScroll;
    private readonly Border appearancePreviewBody=new();
    private readonly TextBlock appearanceRailTitle=UI.Caption("Live preview",13);
    private readonly FrameworkElement appearanceRailEye=Icons.Create("eye",16,UI.Muted);
    private readonly TextBlock appearancePreviewName=UI.Text("",11);
    private readonly TextBlock appearancePreviewValue=UI.Text("",12);
    private readonly TextBlock appearancePreviewNote=UI.Text("",11);
    private static bool UsesContextRail(string category)=>category is "Appearance" or IslandPetCategory or SettingsWindowAppearanceCategory or "Controls" || UsesGeometryPage(category)||UsesDesktopPreviewRail(category);
    private Func<string>? activeAppearanceValue;
    private IslandSettingDemo? appearanceIsland;
    private AppearanceThemePreview? appearanceThemePreview;
    private LensDemo? appearanceLens;
    private PetAnimationPreview? appearancePet;
    private string? currentAppearanceScene;
    private bool appearancePreviewScheduled,appearanceSystemLight,appearanceDarkWallpaper;
    private string appearanceNavigationPage="media";
    private TimerAppearance nextAppearanceAuto=TimerAppearance.Liquid;
    private double requestedPreviewHeight=250;
    // The open Start menu is tall: in a low preview it would be too small to read.
    private const double StartPreviewHeight=390;
    // The whole screen is the choice on the edge tab: it needs room to be pressed.
    private const double EdgePreviewHeight=360;
    private bool edgePreviewTall;
    private double requestedDesktopMenuPreviewHeight=425;
    private double appearanceSceneHeightLimit=double.PositiveInfinity;

    private bool ComparingDesktopMenus => current == WindowsIntegrationCategory && illustratedPreviewId == "desktopContextMenu";

    private void InitializeAppearanceRail(Grid workspace)
    {
        appearanceSystemLight=ThemeInk.SystemLight;
        var appearanceRailLayout=new Grid{ClipToBounds=true};
        appearanceRailLayout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        appearanceRailLayout.RowDefinitions.Add(new());
        appearanceRailLayout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        // Header: one caption pill in wide-tracked capitals ("THEME · LIQUID GLASS") and a
        // collapse pill. The name and value blocks stay as the data source for the caption.
        appearanceRailTitle.FontWeight=FontWeights.Bold;
        AutomationProperties.SetHeadingLevel(appearanceRailTitle,AutomationHeadingLevel.Level2);
        appearanceRailTitle.Visibility=appearanceRailEye.Visibility=Visibility.Collapsed;
        appearancePreviewName.TextTrimming=appearancePreviewValue.TextTrimming=TextTrimming.CharacterEllipsis;
        appearancePreviewName.TextWrapping=appearancePreviewValue.TextWrapping=TextWrapping.NoWrap;
        appearancePreviewName.FontFamily=SettingsTheme.Display;appearancePreviewName.FontWeight=FontWeights.Bold;
        appearancePreviewName.FontSize=10.5*Accessibility.TextScale;appearancePreviewValue.FontSize=11.5*Accessibility.TextScale;
        appearancePreviewName.VerticalAlignment=appearancePreviewValue.VerticalAlignment=VerticalAlignment.Center;
        var spaced=new TextBlock{FontFamily=SettingsTheme.Display,FontWeight=FontWeights.Bold,FontSize=10.5*Accessibility.TextScale,
            VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
        spaced.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(TextBlock.Text)){Source=appearancePreviewName,Converter=SpacedCaption.Instance});
        spaced.SetBinding(TextBlock.ForegroundProperty,new System.Windows.Data.Binding(nameof(TextBlock.Foreground)){Source=appearancePreviewName});
        appearancePreviewName.Visibility=Visibility.Collapsed;
        var dot=UI.Text("·",12,SettingsTheme.Quiet);dot.Margin=new(8,0,8,0);dot.VerticalAlignment=VerticalAlignment.Center;
        dot.SetBinding(VisibilityProperty,new System.Windows.Data.Binding(nameof(TextBlock.Text)){Source=appearancePreviewValue,Converter=SpacedCaption.Presence});
        // Mockups v3-1 and v3-2: a small accent dot leads the caption.
        var mark=new System.Windows.Shapes.Ellipse{Width=6,Height=6,Margin=new(0,0,7,0),VerticalAlignment=VerticalAlignment.Center};
        mark.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,"Accent");
        var caption=new Border
        {
            CornerRadius=new(12),Padding=new(10,5,12,6),HorizontalAlignment=HorizontalAlignment.Left,
            Background=UI.Brush("#D815181D"),BorderBrush=new SolidColorBrush(Color.FromArgb(46,255,255,255)),BorderThickness=new(.8),
            Child=new StackPanel{Orientation=Orientation.Horizontal,Children={mark,spaced,appearancePreviewName,dot,appearancePreviewValue}}
        };
        MayFinderAppearance.Preserve(caption);
        appearancePreviewCollapse=UI.CaptionButton("Collapse preview",ToggleAppearancePreviewCollapsed);
        appearancePreviewCollapse.Padding=new(10,3,10,4);appearancePreviewCollapse.MinHeight=28;appearancePreviewCollapse.Tag=new CornerRadius(12);
        appearancePreviewCollapse.VerticalAlignment=VerticalAlignment.Center;appearancePreviewCollapse.Margin=new(8,0,0,0);
        DockPanel.SetDock(appearancePreviewCollapse,Dock.Right);
        PaintAppearancePreviewCollapse();
        var studio=UI.CaptionButton("Open full-screen preview",OpenDesktopStudio);
        studio.Content=PreviewToolGlyph("M11.8,3.2 H16.8 V8.2 M16.6,3.4 L11.2,8.8 M8.2,16.8 H3.2 V11.8 M3.4,16.6 L8.8,11.2");
        studio.ToolTip=Localization.Text("Open full-screen preview");
        studio.Padding=new(10,3,10,4);studio.MinHeight=28;studio.Tag=new CornerRadius(12);
        studio.VerticalAlignment=VerticalAlignment.Center;studio.Margin=new(8,0,0,0);
        AutomationProperties.SetAutomationId(studio,"preview-full-screen");
        DockPanel.SetDock(studio,Dock.Right);
        var compare=CompareButton();
        compare.Padding=new(10,3,10,4);compare.MinHeight=28;compare.Tag=new CornerRadius(12);
        compare.VerticalAlignment=VerticalAlignment.Center;compare.Margin=new(8,0,0,0);
        DockPanel.SetDock(compare,Dock.Right);
        // The scene is the card: the caption and the pills float over its top corners.
        // The three preview buttons share one translucent capsule, as in the mockups.
        foreach(var button in new[]{compare,appearancePreviewCollapse,studio})
        {
            button.Margin=new(button==compare?0:4,0,0,0);button.Background=UI.Brush("#14FFFFFF");button.BorderThickness=new(0);button.Padding=new(7,3,7,3);button.Tag=new CornerRadius(9);
            button.VerticalAlignment=VerticalAlignment.Center;
        }
        var tools=new Border{CornerRadius=new(13),Padding=new(4),VerticalAlignment=VerticalAlignment.Center,
            Background=UI.Brush("#D815181D"),BorderBrush=new SolidColorBrush(Color.FromArgb(46,255,255,255)),BorderThickness=new(.8),
            Child=new StackPanel{Orientation=Orientation.Horizontal,Children={compare,appearancePreviewCollapse,studio}}};
        MayFinderAppearance.Preserve(tools);
        DockPanel.SetDock(tools,Dock.Right);
        var header=new DockPanel{Margin=new(10,10,10,0),MinHeight=30,LastChildFill=false,VerticalAlignment=VerticalAlignment.Top,Children={tools,caption}};
        ThemeInk.SetTone(header,Tone.Fixed);
        Grid.SetRow(header,1);Panel.SetZIndex(header,10);
        appearanceRailLayout.Children.Add(header);
        var sample=PreviewWallpaperSwitch();
        Grid.SetRow(sample,1);Panel.SetZIndex(sample,10);
        appearanceRailLayout.Children.Add(sample);
        appearancePreviewNote.Foreground=SettingsTheme.Quiet;
        appearancePreviewNote.Margin=new(16,6,16,12);
        // The note sits on the wallpaper under the scene: a dark chip keeps it readable.
        if(!Accessibility.HighContrast){appearancePreviewNote.Foreground=UI.Brush("#E6FFFFFF");appearancePreviewNote.Background=UI.Brush("#99000000");
            appearancePreviewNote.Padding=new(9,4,9,5);appearancePreviewNote.HorizontalAlignment=HorizontalAlignment.Left;}
        var stack=new StackPanel {Children={appearancePreviewBody,appearancePreviewNote}};
        // Scenes that are a whole desktop run under the floating caption; other previews start below it.
        appearancePreviewBody.LayoutUpdated+=(_,_)=>
        {
            bool bleed=appearancePreviewBody.Child is StagedScene or CardScene or GeometrySettingsPreview or CustomWidgetBuilderPreview
                ||appearancePreviewBody.Child is Border {Child:StudioDesktop}||appearancePreviewBody.Child is FrameworkElement {Tag:PanelSettingPreviewScene.CardBleed};
            var padding=bleed?new Thickness(0):new Thickness(0,46*Accessibility.TextScale,0,0);
            if(appearancePreviewBody.Padding!=padding)appearancePreviewBody.Padding=padding;
            bool named=appearancePreviewBody.Child is CardScene {OwnCaption:true}||appearancePreviewBody.Child is GeometrySettingsPreview&&GeometrySettingsPreview.OwnsCaption(illustratedPreviewId);
            // Collapsed to a strip, the caption is all there is to read.
            var captionShown=named&&!appearancePreviewCollapsed?Visibility.Collapsed:Visibility.Visible;
            if(caption.Visibility!=captionShown)caption.Visibility=captionShown;
            bool takes=current=="Layout"&&appearancePreviewBody.Child is GeometrySettingsPreview{TakesWallpaper:true}
                ||current=="Appearance"&&appearanceThemePreview!=null&&ReferenceEquals(appearancePreviewBody.Child,appearanceThemePreview);
            var switched=takes&&!appearancePreviewCollapsed?Visibility.Visible:Visibility.Collapsed;
            if(sample.Visibility!=switched)sample.Visibility=switched;
            if(appearancePreviewBody.Child is GeometrySettingsPreview drawn)drawn.LightWallpaper=previewLightWallpaper;
            if(!ReferenceEquals(appearancePreviewBody.Child,seamlessChild))
            {
                seamlessChild=appearancePreviewBody.Child;
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,()=>DropInnerFrames(seamlessChild));
            }
        };
        appearanceRailScroll=UI.Scroll(stack);
        // The scene is the card: no scrollbar line along its edge; taller previews still scroll with the wheel.
        appearanceRailScroll.VerticalScrollBarVisibility=ScrollBarVisibility.Hidden;
        appearanceRailScroll.SizeChanged+=(_,_)=>{if(appearancePreviewBody.Child is CardScene scene)scene.Height=CardSceneHeight;FitAppearanceThemePreview();RefreshSelectedSetting();RequestDesktopOverviewRefresh();};
        appearancePreviewNote.SizeChanged+=(_,e)=>{if(e.HeightChanged)FitAppearanceThemePreview();};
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
        InitializePreviewPicking(appearanceRailLayout);
        appearanceRailLayout.SizeChanged+=(_,_)=>appearanceRailLayout.Clip=new RectangleGeometry(new Rect(appearanceRailLayout.RenderSize),17,17);
        appearanceRail=new GeneralPreviewSurface{Child=appearanceRailLayout,CornerRadius=new(18),BorderThickness=new(1),
            BorderBrush=PreviewCardRim,Background=PreviewCardWallpaper,Visibility=Visibility.Collapsed,
            Effect=Accessibility.HighContrast?null:new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=28,ShadowDepth=6,Direction=270,Opacity=.32,Color=Colors.Black}};
        UI.LocalizedName(appearanceRail,"Selected setting preview");
        AutomationProperties.SetAutomationId(appearanceRail,"appearance-live-preview");
        AutomationProperties.SetAutomationId(appearancePreviewName,"appearance-preview-title");
        AutomationProperties.SetAutomationId(appearancePreviewValue,"appearance-preview-value");
        MayFinderAppearance.Preserve(appearanceRail);
        Grid.SetRow(appearanceRail,1);
        workspace.Children.Add(appearanceRail);
        Closed+=(_,_)=>{ClearAppearancePreview();ClearGeometryPreview();};
    }

    private bool previewLightWallpaper;
    private Border PreviewWallpaperSwitch()
    {
        var line=new StackPanel{Orientation=Orientation.Horizontal};
        var buttons=new System.Collections.Generic.List<(Button Button,bool Light)>();
        void Paint()
        {
            foreach(var (button,light) in buttons)
            {
                button.Background=light==previewLightWallpaper?UI.Brush("#2EFFFFFF"):Brushes.Transparent;
                AutomationProperties.SetItemStatus(button,light==previewLightWallpaper?Localization.Text("Selected for live preview"):"");
            }
        }
        foreach(var (light,caption,glyph) in new[]{(false,"Dark¦wallpaper","moon"),(true,"Light¦wallpaper","sun")})
        {
            var words=UI.Text(Localization.Text(caption),12,Brushes.White);words.FontWeight=FontWeights.SemiBold;words.VerticalAlignment=VerticalAlignment.Center;words.Margin=new(7,0,0,0);
            var button=UI.CaptionButton(caption,()=>{});
            UI.LocalizedName(button,light?"Light wallpaper example":"Dark wallpaper example");
            AutomationProperties.SetAutomationId(button,light?"preview-wallpaper-light":"preview-wallpaper-dark");
            button.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={Icons.Create(glyph,14,Brushes.White),words}};
            button.Padding=new(12,5,12,5);button.MinHeight=0;button.BorderThickness=new(0);button.Tag=new CornerRadius(10);
            button.Click+=(_,_)=>
            {
                previewLightWallpaper=light;
                if(appearancePreviewBody.Child is GeometrySettingsPreview shown)shown.LightWallpaper=light;
                if(current=="Appearance"){appearanceDarkWallpaper=false;RequestAppearancePreview();}
                Paint();
            };
            buttons.Add((button,light));line.Children.Add(button);
        }
        var box=new Border{Child=line,Padding=new(3),CornerRadius=new(13),Background=UI.Brush("#D815181D"),BorderThickness=new(.8),
            BorderBrush=new SolidColorBrush(Color.FromArgb(46,255,255,255)),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(0,0,10,10),
            Visibility=Visibility.Collapsed};
        ThemeInk.SetTone(box,Tone.Fixed);
        MayFinderAppearance.Preserve(box);
        Paint();return box;
    }

    // No dark frame around the preview: the card itself is the person's wallpaper with a thin light rim.
    private static Brush PreviewCardWallpaper=>Accessibility.HighContrast?SystemColors.WindowBrush:
        new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill,Opacity=.92};
    private static Brush PreviewCardRim=>Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#40FFFFFF");

    // Drawn on a 20 px grid; the second path is the filled part of the picture.
    internal static FrameworkElement PreviewToolGlyph(string data,string? filled=null)
    {
        var ink=Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White;
        var art=new Canvas{Width=20,Height=20,IsHitTestVisible=false,LayoutTransform=new ScaleTransform(.95,.95)};
        if(filled!=null)art.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(filled),Fill=ink});
        art.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(data),Stroke=ink,StrokeThickness=1.8,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round});
        return art;
    }

    private object? seamlessChild;

    // Older scenes draw their own small framed desktop. On the card that is a frame inside the frame:
    // an inset wallpaper box loses its rim and its own wallpaper, so the scene sits on the card's wallpaper.
    private void DropInnerFrames(object? root)
    {
        if(Accessibility.HighContrast||root is not DependencyObject start||!ReferenceEquals(appearancePreviewBody.Child,root))return;
        double cardWidth=appearancePreviewBody.ActualWidth;
        var pending=new System.Collections.Generic.Stack<DependencyObject>();pending.Push(start);
        while(pending.Count>0)
        {
            var node=pending.Pop();
            if(node is GeneralPreviewSurface {Child:StackPanel lines} illustrated&&!ReferenceEquals(illustrated,appearanceRail)
                &&AutomationProperties.GetAutomationId(illustrated).StartsWith("illustrated-scene:",StringComparison.Ordinal))
            {
                // An illustrated page scene: the card's caption names it, so its own glass panel, heading and
                // footnote go; the footnote stays readable as the scene's tooltip.
                illustrated.Background=null;illustrated.BorderThickness=new(0);illustrated.Padding=new(12,0,12,12);
                if(lines.Children.Count>0&&lines.Children[0] is DockPanel heading)heading.Visibility=Visibility.Collapsed;
                if(lines.Children.Count>2&&lines.Children[^1] is TextBlock {Text.Length:>0} note)
                {
                    note.Visibility=Visibility.Collapsed;illustrated.ToolTip=note.Text;
                }
            }
            if(node is Border box&&box is not StagedScene&&Shown(box) is {Width:>0} shown&&shown.Width<cardWidth-12)
            {
                // An album cover is painted with the same picture, but it is square: it stays.
                bool wallpaper=box.Background is ImageBrush {ImageSource:var art}&&ReferenceEquals(art,PreviewArtwork.Coast)&&Math.Abs(shown.Width-shown.Height)>4;
                bool desktopOutline=box.BorderThickness.Left>0&&shown.Width>cardWidth*.55&&shown.Height>90
                    &&box.Background is null or ImageBrush or SolidColorBrush {Color.A:<80};
                if(wallpaper||desktopOutline){box.Background=null;box.BorderThickness=new(0);}
            }
            if(node is TextBlock {Tag:GeneralSettingsPreview.PreviewDetailTag} detail)
            {
                // A footnote under a scene sits on the wallpaper: give it a dark chip so it reads and clears the card edge.
                detail.Foreground=UI.Brush("#E6FFFFFF");detail.Background=UI.Brush("#99000000");
                detail.Padding=new(9,4,9,5);detail.HorizontalAlignment=HorizontalAlignment.Left;
                detail.Margin=new(detail.Margin.Left,8,detail.Margin.Right,10);
            }
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)pending.Push(VisualTreeHelper.GetChild(node,i));
        }
    }

    // The size as drawn on the card, after any scaling of the scene.
    private Rect Shown(FrameworkElement element)
    {
        try{return element.TransformToAncestor(appearancePreviewBody).TransformBounds(new Rect(element.RenderSize));}
        catch(InvalidOperationException){return Rect.Empty;}
    }

    // The preview card grows and shrinks smoothly when it is folded, opened or resized; checks see the final size at once.
    private static readonly bool previewEaseOff=Environment.GetCommandLineArgs().Any(flag=>flag is "--self-test" or "--diagnostics" or "--isolated-diagnostics");
    private EventHandler? previewEase;
    private RowDefinition? previewEaseRow;
    private double previewEaseFrom,previewEaseTarget=-1;
    private long previewEaseStart;
    private void EasePreviewRow(RowDefinition row,double target)
    {
        double now=row.Height.IsAbsolute?row.Height.Value:0;
        if(previewEase!=null&&ReferenceEquals(previewEaseRow,row)&&previewEaseTarget==target)return;
        StopPreviewEase();
        if(previewEaseOff||!Motion.Enabled||!IsVisible||now<=0||target<=0||Math.Abs(now-target)<2)
        {
            if(!row.Height.IsAbsolute||row.Height.Value!=target)row.Height=new GridLength(target);
            return;
        }
        previewEaseRow=row;previewEaseFrom=now;previewEaseTarget=target;previewEaseStart=Environment.TickCount64;
        previewEase=(_,_)=>
        {
            double t=Math.Clamp((Environment.TickCount64-previewEaseStart)/220.0,0,1);
            double eased=1-Math.Pow(1-t,3);
            row.Height=new GridLength(Math.Round(previewEaseFrom+(previewEaseTarget-previewEaseFrom)*eased,1));
            if(t>=1)StopPreviewEase();
        };
        CompositionTarget.Rendering+=previewEase;
    }
    private void StopPreviewEase()
    {
        if(previewEase!=null)CompositionTarget.Rendering-=previewEase;
        previewEase=null;previewEaseRow=null;previewEaseTarget=-1;
    }

    private (double Min,double Max) PreviewHeightLimits(Grid workspace)
    {
        double controlsHeight=ComparingDesktopMenus?64:128;
        double max=Math.Clamp(workspace.ActualHeight-workspace.RowDefinitions[0].ActualHeight-controlsHeight,0,510);
        return (Math.Min(150,max),max);
    }

    private bool previewCompact;
    private double previewShrink;
    // Two states with a gap between them, so a small scroll back and forth does not make the preview jump.
    private void CompactPreviewOnScroll(double offset)
    {
        bool compact=previewCompact?offset>0:offset>16;
        if(compact==previewCompact)return;
        previewCompact=compact;refreshSettingsLayout?.Invoke();
    }

    private void ArrangeAppearanceRail(Grid workspace,double inset)
    {
        bool showing=UsesContextRail(current)&&HasPagePreview(current);
        bool geometry=UsesGeometryPage(current);
        var (min,max)=PreviewHeightLimits(workspace);
        double requested=ComparingDesktopMenus?requestedDesktopMenuPreviewHeight:current==SettingsWindowAppearanceCategory?330:UsesOwnCards(current)?current is "Motion" or "Ambience" or "FrameGlow" or "Effects"?330:current=="DesktopTools"?302:current=="Audio"?MusicPreviewHeight:current is "Notifications" or "SmartWarnings"?262:current=="CaptureTools"?271:current=="OrganizationTools"?246:StartPreviewHeight
            :geometry&&current=="Layout"&&GeometrySettingsPreview.Tall(illustratedPreviewId)?Math.Max(EdgePreviewHeight,requestedPreviewHeight):requestedPreviewHeight;
        double topHeight=showing?Math.Clamp(requested,min,max):0;
        if(topHeight<62)topHeight=0;
        // Collapsed: a thin strip with the caption and the expand pill; pinned above the settings either way.
        if(showing&&appearancePreviewCollapsed&&topHeight>0)topHeight=Math.Round(52*Accessibility.TextScale);
        // Scrolled settings get a shorter preview (v3-4) so the controls below fit. Only scenes that scale shrink: a theme card would cut its dock.
        double compact=Math.Min(topHeight,Math.Round(190*Accessibility.TextScale));
        previewShrink=showing&&previewCompact&&!appearancePreviewCollapsed&&(geometry||UsesDesktopPreviewRail(current))?topHeight-compact:0;
        topHeight-=previewShrink;
        double scale=Accessibility.TextScale;
        // The card keeps 22 px of the row for its own margins.
        geometryViewportLimit=Math.Clamp(topHeight-30,60,520);
        appearanceSceneHeightLimit=Math.Max(72,topHeight-137*scale);
        appearanceIsland?.SetSceneHeightLimit(appearanceSceneHeightLimit);
        if(geometry)geometryPreview?.SetViewportLimit(geometryViewportLimit);
        EasePreviewRow(workspace.RowDefinitions[1],topHeight);
        if(appearanceRail==null)return;
        appearanceRail.Visibility=showing&&topHeight>=(appearancePreviewCollapsed?40:62)?Visibility.Visible:Visibility.Collapsed;
        if(appearanceRailScroll!=null)appearanceRailScroll.Visibility=appearancePreviewCollapsed?Visibility.Collapsed:Visibility.Visible;
        if(!showing)return;
        var prefix=current.ToLowerInvariant()+"-";
        AutomationProperties.SetAutomationId(appearanceRail,prefix+"live-preview");
        AutomationProperties.SetAutomationId(appearancePreviewName,prefix+"preview-title");
        AutomationProperties.SetAutomationId(appearancePreviewValue,prefix+"preview-value");
        AutomationProperties.SetAutomationId(appearancePreviewBody,prefix+"preview-scene");
        appearanceRail.Background=PreviewCardWallpaper;
        appearanceRail.BorderBrush=PreviewCardRim;
        appearanceRailTitle.Foreground=SettingsTheme.Bone;
        ThemeInk.SetTone(appearanceRailEye,MayFinderAppearance.Light?Tone.Light:Tone.Dark);
        appearancePreviewName.Foreground=SettingsTheme.Bone;
        appearancePreviewValue.Foreground=SettingsTheme.Quiet;
        if(Accessibility.HighContrast)appearancePreviewNote.Foreground=SettingsTheme.Quiet;
        appearanceRail.Margin=new(inset,6,inset,14);
        bool desktopRail=UsesDesktopPreviewRail(current);
        if(current is not ("Appearance" or IslandPetCategory or SettingsWindowAppearanceCategory))
            appearancePreviewNote.Visibility=geometry||desktopRail?Visibility.Collapsed:Visibility.Visible;
        if(desktopRail&&appearanceRail.IsVisible&&appearancePreviewBody.Child==null)RefreshSelectedSetting();
    }

    private void ClearAppearancePreview()
    {
        appearancePet?.Dispose();
        appearancePet=null;
        appearanceIsland=null;
        appearanceThemePreview=null;
        appearanceLens=null;
        activeAppearanceOption=null;
        activeAppearanceValue=null;
        currentAppearanceScene=null;
        layoutAppearanceRows=null;
        appearanceRows.Clear();
        appearancePreviewBody.Child=null;
    }

    private void RequestAppearancePreview()
    {
        settingsMaterialPreviewWindow?.Refresh(Draft);
        if(current is not ("Appearance" or IslandPetCategory or SettingsWindowAppearanceCategory))return;
        if(appearancePreviewBody.Child==null && activeAppearanceOption is {Id:"style"} selected)
        {
            PaintAppearancePreview(selected);
            return;
        }
        if(appearancePreviewScheduled)return;
        appearancePreviewScheduled=true;
        _=Dispatcher.BeginInvoke(DispatcherPriority.Render,()=>
        {
            appearancePreviewScheduled=false;
            if(current is "Appearance" or IslandPetCategory or SettingsWindowAppearanceCategory && activeAppearanceOption!=null)PaintAppearancePreview(activeAppearanceOption);
        });
    }

    private void PaintAppearancePreview(AppearanceOption option)
    {
        string id=option.Id;
        if(current==SettingsWindowAppearanceCategory)
        {
            currentAppearanceScene=id;
            appearancePreviewName.Text=Localization.Text("Settings window");
            appearancePreviewValue.Text=Localization.Text(SettingsBackdrop.Requested(Draft));
            appearancePreviewNote.Visibility=Visibility.Collapsed;
            appearancePreviewBody.Child=AppearanceSettingsMaterial(Draft);
            NameWindowChip();
            return;
        }
        bool themeScene=id is "looks" or "wallpaperSample" or "style" or "glassOpacity" or "palette" or "tint" or "tintStrength" or "uiAccent" or "pack" or "savePack" or "restorePack" or "resetPage" or "surfaces" or "trackColors"
            ||current=="Appearance"&&(id is "album" or "controlFill" or "controlBorder" or "selection" or "contextMenuStyle" or "boldMedia" or "boldHeadings" or "panelDots"||IslandRows.Contains(id));
        bool changed=currentAppearanceScene!=id;
        if(changed)
        {
            appearancePet?.Dispose();
            appearancePet=null;
            appearanceIsland=null;
            appearanceLens=null;
            if(!themeScene||appearanceThemePreview==null)appearanceRailScroll?.ScrollToTop();
        }
        currentAppearanceScene=id;
        appearancePreviewName.Text=Localization.Text(option.Title);
        appearancePreviewValue.Text=activeAppearanceValue?.Invoke()??"";
        if(current=="Appearance"&&id is "controlFill" or "controlBorder" or "selection"){appearancePreviewName.Text=Localization.Text("Buttons and fields¦card");appearancePreviewValue.Text="";}
        if(id is "trackColors" or "album"){appearancePreviewName.Text=Localization.Text("Colors from the song¦chip");appearancePreviewValue.Text=Localization.Text(trackSample.Name);}
        // The glass tab names the glass and whether the lens is on (mockup mk64-3).
        if(current=="Appearance"&&id is "glassOpacity" or "palette" or "tint" or "tintStrength")
        {
            appearancePreviewName.Text=Localization.Text(GlassPaletteLabels[Math.Max(0,Array.IndexOf(GlassPalettes,GlassTransparency.Listed(Draft.GlassPalette)))]);
            appearancePreviewValue.Text=Localization.Text(Draft.LiquidGlass?"with the lens¦chip":"no lens¦chip");
        }
        appearancePreviewNote.Text=Localization.Text(option.Help);
        appearancePreviewNote.Visibility=Visibility.Visible;
        if(themeScene)
        {
            bool themeEditor=id is "looks" or "wallpaperSample" or "style" or "glassOpacity" or "palette" or "tint" or "tintStrength" or "uiAccent" or "pack" or "savePack" or "restorePack" or "surfaces" or "trackColors";
            // The island, music and buttons rows carry their words in the list; the picture stays clean.
            themeEditor|=id is "album" or "controlFill" or "controlBorder" or "selection" or "contextMenuStyle" or "boldMedia" or "boldHeadings" or "panelDots"||IslandRows.Contains(id);
            if(themeEditor)appearancePreviewNote.Visibility=Visibility.Collapsed;
            if(id is "glassOpacity" or "palette" or "tint" or "tintStrength" && Draft.MayFinderStyle!="Glass")
            {
                appearancePreviewNote.Text=Localization.Text("Glass tint and opacity are visible in Liquid glass mode.");
                appearancePreviewNote.Visibility=Visibility.Visible;
            }
            if(appearanceThemePreview==null)
            {
                appearanceThemePreview=new AppearanceThemePreview();
                appearancePreviewBody.Child=appearanceThemePreview;
            }
            var source=id switch
            {
                "pack"=>PreviewPackSettings(),
                "resetPage"=>FactoryDefaults.Create(),
                _=>Draft
            };
            appearanceThemePreview.LightWallpaper=previewLightWallpaper;
            appearanceThemePreview.Refresh(source,appearanceSystemLight,appearanceDarkWallpaper);
            appearanceThemePreview.ShowDesk(ThemeDesk(source,previewLightWallpaper));
            FitAppearanceThemePreview();
            return;
        }
        appearanceThemePreview=null;
        if(id.StartsWith("lens",StringComparison.Ordinal))// the switch, the places and the two numbers
        {
            // The real wallpaper with the usual glass beside the lens, so the difference is visible before switching on.
            if(appearanceLens==null)
            {
                appearanceLens=new LensDemo(()=>Draft.LiquidGlassStrength,()=>Draft.LiquidGlassTint/100.0){Height=200,Margin=new(0)};
                appearancePreviewBody.Child=appearanceLens;
            }
            appearanceLens.Refresh();
            if(!Draft.LiquidGlass)appearancePreviewNote.Text=Localization.Text("Switch on the lens to use it on your panels. The example shows how it looks.");
            return;
        }
        appearanceLens=null;
        if(id is "islandStyle" or "shape" or "same" or "islandColor" or "collapsedColor" or "collapsedOpacity" or "useTheme" or "accent" or "opacity" or "blackGlass" or "album" or "glassStrength")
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
                appearancePet=new PetAnimationPreview(Draft,embedded:true){Height=287};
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
            "contrast" or "manualOpacity"=>AppearanceContrast(),
            "controlFill" or "controlBorder" or "selection"=>ControlExample("Control colors"),
            "contextMenuStyle"=>ContextMenuStyleExample(),
            "boldMedia" or "boldHeadings"=>ControlExample("Typography"),
            "panelDots"=>AppearanceNavigation(),
            "material"=>AppearanceSettingsMaterial(Draft),
            _=>AppearancePetSample(id)
        };
        if(id=="material")
        {
            appearancePreviewNote.Text=Localization.Text("Mica follows the wallpaper tone. Acrylic blurs the background. The Windows material is applied after Apply changes.")+
                (string.IsNullOrEmpty(MaterialResult.Actual)?"":" "+Localization.Format("Current Windows material: {0}.",Localization.Text(MaterialResult.Actual)));
        }
        if(id=="panelDots")appearancePreviewNote.Text=Localization.Text("Try the buttons inside the island. Each button opens a sample panel.");
        appearancePreviewBody.Child=example;
    }

    private void FitAppearanceThemePreview()
    {
        if(appearanceThemePreview==null || appearanceRailScroll==null)return;
        double note=appearancePreviewNote.Visibility==Visibility.Visible
            ?appearancePreviewNote.ActualHeight+appearancePreviewNote.Margin.Top:0;
        appearanceThemePreview.FitViewport(appearanceRailScroll.ActualHeight-(appearanceThemePreview.HasDesk?0:12)-note);
    }

    private string paintedTimerChoice="";

    private Settings PreviewPackSettings()
    {
        if(appearancePackExample==null)return Draft;
        // The pack's preview uses only its visual properties and never changes the draft.
        return PackSettings(appearancePackExample);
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

    private FrameworkElement AppearanceSettingsMaterial(Settings source)
    {
        // Size by width and let the viewport crop the lower rows of the miniature.
        var window=new Viewbox{Child=SettingsMiniature(source),Stretch=Stretch.Uniform,Margin=new(0,24,0,0),
            VerticalAlignment=VerticalAlignment.Top};
        var scene=new Grid{Tag=PanelSettingPreviewScene.CardBleed,ClipToBounds=true};
        foreach(double width in new[]{30d,66d,4d})scene.ColumnDefinitions.Add(new(){Width=new GridLength(width,GridUnitType.Star)});
        var column=new StackPanel{Children={window}};
        Grid.SetColumn(column,1);scene.Children.Add(column);
        if(appearanceRailScroll!=null)scene.SetBinding(HeightProperty,new System.Windows.Data.Binding(nameof(ActualHeight)){Source=appearanceRailScroll});
        return scene;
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

