using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
namespace MayBi;

public sealed partial class SettingsWindow
{
    // Mockup 5: the preview shows the whole Settings window, so scale, row spacing and transparency
    // are visible on it before Apply. Nothing in it takes input.
    private FrameworkElement SettingsMiniature(Settings source)
    {
        bool light=AppearancePreviewPaint.IsLight(source,ThemeInk.SystemLight),contrast=Accessibility.HighContrast;
        Brush ink=contrast?SystemColors.WindowTextBrush:UI.Brush(light?"#242327":"#EEEAE4");
        Brush quiet=contrast?SystemColors.WindowTextBrush:UI.Brush(light?"#58545C":"#B9B3AC");
        Brush card=contrast?SystemColors.WindowBrush:UI.Brush(light?"#14000000":"#12FFFFFF");
        Brush accent=contrast?SystemColors.HighlightBrush:SettingsTheme.NeutralAccent;
        double density=source.SettingsRowDensity switch{"Spacious"=>9,"Compact"=>-9,_=>0};

        var side=new StackPanel{Width=210,Margin=new(14,12,10,0)};
        side.Children.Add(UI.Caption("MayBi · Settings",15,ink));
        var search=UI.Input("Settings search example",Localization.Text("Find a setting"));
        search.IsReadOnly=true;search.FontSize=13*Accessibility.TextScale;search.Margin=new(0,10,0,8);
        AutomationProperties.SetAutomationId(search,"settings-material-preview-input");
        side.Children.Add(search);
        foreach(var (key,label,pages) in SidebarGroups)
        {
            bool here=pages.Contains(SettingsWindowAppearanceCategory);
            var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(6,0,0,0),Height=38+density/2};
            if(CatalogPicture("group-"+SidebarGroupPicture(key)) is {} art)row.Children.Add(CatalogImage(art,22,22));
            var name=UI.Caption(SidebarLabelKey(label),13,here?ink:quiet);name.Margin=new(10,0,0,0);name.VerticalAlignment=VerticalAlignment.Center;
            row.Children.Add(name);
            side.Children.Add(new Border{Child=row,CornerRadius=new(9),Background=here?card:Brushes.Transparent});
        }

        var page=new StackPanel{Margin=new(22,14,22,0)};
        var title=UI.Caption("Settings window",22,ink);title.FontWeight=FontWeights.Bold;page.Children.Add(title);
        // A small wallpaper with a dock stands in for the page's own preview.
        var dock=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        foreach(string color in new[]{"#6C7BF0","#F0B44C","#57B6E8","#E8669A","#62C07A","#A58BF0"})
            dock.Children.Add(new Border{Width=34,Height=34,CornerRadius=new(9),Margin=new(4,0,4,0),Background=UI.Brush(color)});
        page.Children.Add(new Border{Height=170,Margin=new(0,12,0,10),CornerRadius=new(14),
            Background=new LinearGradientBrush(Color.FromRgb(0x8F,0xA5,0xB8),Color.FromRgb(0x2B,0x36,0x45),90),
            Child=new Border{Child=dock,Padding=new(8),CornerRadius=new(14),Background=UI.Brush("#99202022"),
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}});
        var dials=new UniformGrid{Columns=2};
        foreach(var (label,value) in new[]{("Content scale",Math.Round(source.SettingsContentScale*100)+" %"),("Window transparency",source.SettingsWindowTransparency+" %")})
        {
            var number=UI.Caption(value,22,ink);number.FontWeight=FontWeights.SemiBold;number.HorizontalAlignment=HorizontalAlignment.Right;
            var caption=UI.Caption(label,13,ink);caption.VerticalAlignment=VerticalAlignment.Center;
            var content=new DockPanel();DockPanel.SetDock(number,Dock.Right);content.Children.Add(number);content.Children.Add(caption);
            dials.Children.Add(new Border{Child=content,Padding=new(14,16,14,16),Margin=new(0,0,8,0),CornerRadius=new(12),Background=card});
        }
        page.Children.Add(dials);
        foreach(string label in new[]{"Row density","Zoom with Ctrl and mouse wheel","Settings material"})
        {
            var row=new DockPanel{Height=44+density};
            var control=new Border{Width=44,Height=22,CornerRadius=new(11),Background=accent,VerticalAlignment=VerticalAlignment.Center};
            DockPanel.SetDock(control,Dock.Right);row.Children.Add(control);
            var text=UI.Caption(label,13,ink);text.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(text);
            page.Children.Add(new Border{Child=row,BorderThickness=new(0,0,0,1),BorderBrush=card});
        }

        // Content scale zooms what is inside the window; the window itself keeps its size.
        var inside=new DockPanel{LayoutTransform=new ScaleTransform(source.SettingsContentScale,source.SettingsContentScale)};
        DockPanel.SetDock(side,Dock.Left);inside.Children.Add(side);inside.Children.Add(page);
        var window=new Border{Width=860,Height=520,Child=inside,ClipToBounds=true,CornerRadius=new(14),BorderThickness=new(1),
            Resources=SettingsTheme.ChromeResources(source),IsHitTestVisible=false,
            Opacity=contrast?1:1-source.SettingsWindowTransparency/100d,
            Background=contrast?SystemColors.WindowBrush:UI.Brush(light?"#F4F2EF":"#1D1C1B"),
            BorderBrush=contrast?SystemColors.WindowTextBrush:UI.Brush(light?"#C6C2BD":"#514B47")};
        KeyboardNavigation.SetTabNavigation(window,KeyboardNavigationMode.None);
        search.Focusable=false;
        AutomationProperties.SetAutomationId(window,"settings-material-preview-components");
        ThemeInk.SetTone(window,light?Tone.Light:Tone.Dark);
        MayFinderAppearance.Preserve(window);
        return window;
    }
}
