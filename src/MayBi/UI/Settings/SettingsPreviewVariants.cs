using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Editors of the "MayBi theme" tile that belong to the look as a whole: ready-made
// looks as small wallpaper thumbnails with the pack's own island capsule, and the
// light/dark wallpaper used by the live preview card.
public sealed partial class SettingsWindow
{
    private string? stagedVariant;
    private Button? wallpaperLightSample,wallpaperDarkSample;

    private FrameworkElement AppearanceLooksEditor()
    {
        var tiles=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Left};
        foreach(var (caption,pack) in AppearancePackPolicy.BuiltIn)
        {
            var palette=MayFinderAppearance.For(PackSettings(pack));
            var capsule=new Border
            {
                Width=34,Height=11,CornerRadius=new(5.5),Background=palette.Capsule,BorderBrush=palette.Line,BorderThickness=new(.6),
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,Margin=new(0,5,0,0)
            };
            var thumbnail=new Border
            {
                Width=64,Height=38,CornerRadius=new(8),ClipToBounds=true,Child=capsule,
                Background=Accessibility.HighContrast?SystemColors.WindowBrush:new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill}
            };
            var label=UI.Text(Localization.Text(caption),10.5,SettingsTheme.Bone);
            label.Width=64;label.Margin=new(0,4,0,0);label.TextAlignment=TextAlignment.Center;
            label.TextWrapping=TextWrapping.Wrap;label.TextTrimming=TextTrimming.CharacterEllipsis;
            label.MaxHeight=label.FontSize*2.7;
            bool selected=stagedVariant==caption;
            var tile=new Button
            {
                Content=new StackPanel{Children={thumbnail,label}},Padding=new(3),Margin=new(0,0,3,3),
                VerticalContentAlignment=VerticalAlignment.Top,
                Cursor=System.Windows.Input.Cursors.Hand,MinHeight=0,
                Background=selected?SettingsTheme.SelectionSurface:Brushes.Transparent,
                BorderBrush=selected?SettingsTheme.NeutralAccent:Brushes.Transparent,BorderThickness=new(1),Tag=new CornerRadius(10)
            };
            UI.LocalizedName(tile,caption);
            AutomationProperties.SetAutomationId(tile,"appearance-look:"+caption);
            AutomationProperties.SetItemStatus(tile,selected?Localization.Text("Selected for live preview"):"");
            string captured=caption;
            tile.Click+=(_,_)=>
            {
                // Stages the look in the draft; the card shows it and Apply saves it.
                stagedVariant=captured;
                AppearancePackPolicy.Apply(Draft,pack);
                illustratedPreviewId="looks";
                Save();
                Navigate(current);
            };
            tiles.Children.Add(tile);
        }
        return tiles;
    }

    private string AppearanceLooksValue()=>stagedVariant==null?"":Localization.Text(stagedVariant);

    private FrameworkElement WallpaperSampleEditor()
    {
        wallpaperLightSample=WallpaperSampleButton(true);
        wallpaperDarkSample=WallpaperSampleButton(false);
        PaintWallpaperSamples();
        return new Border
        {
            Child=new StackPanel{Orientation=Orientation.Horizontal,Children={wallpaperLightSample,wallpaperDarkSample}},
            CornerRadius=new(13),Padding=new(2),HorizontalAlignment=HorizontalAlignment.Left,
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:SettingsTheme.Card,
            BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.LineSoft,BorderThickness=new(1)
        };
    }

    private Button WallpaperSampleButton(bool light)
    {
        var button=new Button
        {
            Content=UI.Text("",11.5,SettingsTheme.Bone),Padding=new(12,5,12,5),MinHeight=0,BorderThickness=new(0),
            Cursor=System.Windows.Input.Cursors.Hand,Tag=new CornerRadius(11)
        };
        AutomationProperties.SetAutomationId(button,light?"appearance-theme-light-sample":"appearance-theme-dark-sample");
        button.Click+=(_,_)=>
        {
            if(Draft.MayFinderStyle=="System")appearanceSystemLight=light;
            else appearanceDarkWallpaper=!light;
            PaintWallpaperSamples();
            SelectAppearanceRow("wallpaperSample");
            RequestAppearancePreview();
        };
        return button;
    }

    private bool WallpaperSampleLight=>Draft.MayFinderStyle=="System"?appearanceSystemLight:!appearanceDarkWallpaper;
    private string WallpaperSampleValue()=>Localization.Text(WallpaperSampleCaption(WallpaperSampleLight));
    private string WallpaperSampleCaption(bool light)=>Draft.MayFinderStyle=="System"
        ?light?"Light mode example":"Dark mode example"
        :light?"Light wallpaper example":"Dark wallpaper example";

    private void PaintWallpaperSamples()
    {
        foreach(var (button,light) in new[]{(wallpaperLightSample,true),(wallpaperDarkSample,false)})
        {
            if(button==null)continue;
            bool selected=WallpaperSampleLight==light;
            string caption=WallpaperSampleCaption(light);
            AutomationProperties.SetName(button,Localization.Text(caption));
            AutomationProperties.SetItemStatus(button,selected?Localization.Text("Selected for live preview"):"");
            if(button.Content is TextBlock text)
            {
                text.Text=Localization.Text(caption);
                text.FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;
                text.Foreground=Accessibility.HighContrast&&selected?SystemColors.HighlightTextBrush:SettingsTheme.Bone;
            }
            button.Background=Accessibility.HighContrast
                ?selected?SystemColors.HighlightBrush:SystemColors.WindowBrush
                :selected?SettingsTheme.SelectionSurface:Brushes.Transparent;
        }
    }

    private Settings PackSettings(AppearancePack pack)=>new()
    {
        MayFinderStyle=pack.Style,GlassPalette=pack.Palette,GlassTintColor=pack.Tint,GlassTintStrength=pack.TintStrength,
        GlassOpacity=pack.GlassOpacity,GlassStrength=pack.GlassStrength,Radius=pack.CornerRadius,
        UiAccent=pack.UiAccent,SurfaceAccents=AppearancePackPolicy.PaletteOverrides(pack),Background=pack.IslandColor,CollapsedSameColor=pack.SameColor,CollapsedBackground=pack.CollapsedColor,
        CollapsedOpacity=pack.CollapsedOpacity,BoldMediaTitle=pack.BoldMediaTitle,BoldHeadings=pack.BoldHeadings,
        MayDockLibraryIconShape=pack.IconShape,MayDockLibraryShadow=pack.IconShadow,MayDockLibraryLabelSize=pack.LibraryLabelSize,
        Preset=Draft.Preset,SettingsMaterial=Draft.SettingsMaterial
    };
}
