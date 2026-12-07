using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// A single row of ready-made looks under the live preview card. Each tile is a
// tiny wallpaper thumbnail with the pack's own island capsule; a click stages
// the pack in the draft, so the card above shows it before anything is applied.
public sealed partial class SettingsWindow
{
    private readonly StackPanel appearanceVariantRow=new(){Orientation=Orientation.Horizontal};
    private ScrollViewer? appearanceVariants;
    private string? stagedVariant;

    private FrameworkElement CreateAppearanceVariants()
    {
        appearanceVariants=new ScrollViewer
        {
            Content=appearanceVariantRow,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=new(10,2,10,10),Visibility=Visibility.Collapsed
        };
        appearanceVariants.PreviewMouseWheel+=(_,e)=>
        {
            if(appearanceVariants.ScrollableWidth<=0)return;
            appearanceVariants.ScrollToHorizontalOffset(appearanceVariants.HorizontalOffset-e.Delta/3d);
            e.Handled=true;
        };
        UI.LocalizedName(appearanceVariants,"Ready-made looks");
        AutomationProperties.SetAutomationId(appearanceVariants,"preview-variants");
        return appearanceVariants;
    }

    private void PaintAppearanceVariants()
    {
        if(appearanceVariants==null)return;
        bool show=current=="Appearance"&&!appearancePreviewCollapsed;
        appearanceVariants.Visibility=show?Visibility.Visible:Visibility.Collapsed;
        if(!show)return;
        appearanceVariantRow.Children.Clear();
        foreach(var (caption,pack) in AppearancePackPolicy.BuiltIn)
        {
            var look=PackSettings(pack);
            var palette=MayFinderAppearance.For(look);
            var capsule=new Border
            {
                Width=26,Height=9,CornerRadius=new(4.5),Background=palette.Capsule,BorderBrush=palette.Line,BorderThickness=new(.6),
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,Margin=new(0,4,0,0)
            };
            var thumbnail=new Border
            {
                Width=46,Height=28,CornerRadius=new(7),ClipToBounds=true,Child=capsule,
                Background=Accessibility.HighContrast?SystemColors.WindowBrush:new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill}
            };
            var label=UI.Text(Localization.Text(caption),11,SettingsTheme.Bone);
            label.VerticalAlignment=VerticalAlignment.Center;label.Margin=new(8,0,2,0);
            bool selected=stagedVariant==caption;
            var tile=new Button
            {
                Content=new StackPanel{Orientation=Orientation.Horizontal,Children={thumbnail,label}},
                Padding=new(4,4,10,4),Margin=new(0,0,6,0),Cursor=System.Windows.Input.Cursors.Hand,
                Background=selected?SettingsTheme.SelectionSurface:Brushes.Transparent,
                BorderBrush=selected?SettingsTheme.NeutralAccent:SettingsTheme.LineSoft,BorderThickness=new(1),Tag=new CornerRadius(11)
            };
            UI.LocalizedName(tile,caption);
            AutomationProperties.SetItemStatus(tile,selected?Localization.Text("Selected for live preview"):"");
            string captured=caption;
            tile.Click+=(_,_)=>
            {
                stagedVariant=captured;
                AppearancePackPolicy.Apply(Draft,pack);
                Save();
                Navigate(current);
                PaintAppearanceVariants();
            };
            appearanceVariantRow.Children.Add(tile);
        }
    }

    private Settings PackSettings(AppearancePack pack)=>new()
    {
        MayFinderStyle=pack.Style,GlassPalette=pack.Palette,GlassTintColor=pack.Tint,GlassTintStrength=pack.TintStrength,
        GlassOpacity=pack.GlassOpacity,GlassStrength=pack.GlassStrength,Radius=pack.CornerRadius,
        Accent=pack.Accent,UiAccent=pack.UiAccent,Background=pack.IslandColor,CollapsedSameColor=pack.SameColor,CollapsedBackground=pack.CollapsedColor,
        CollapsedOpacity=pack.CollapsedOpacity,BoldMediaTitle=pack.BoldMediaTitle,BoldHeadings=pack.BoldHeadings,
        MayDockLibraryIconShape=pack.IconShape,MayDockLibraryShadow=pack.IconShadow,MayDockLibraryLabelSize=pack.LibraryLabelSize,
        Preset=Draft.Preset,SettingsMaterial=Draft.SettingsMaterial
    };
}
