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

        var side=new StackPanel{Width=246,Margin=new(14,12,10,0)};
        var brand=new StackPanel{Orientation=Orientation.Horizontal,Children={CreateHomeBrandMark(26,26)}};
        brand.Children.Add(new TextBlock{Text=Localization.Text("MayBi · Settings"),FontSize=15,Foreground=ink,Margin=new(10,2,0,0)});
        side.Children.Add(brand);
        var search=UI.Input("Settings search example",Localization.Text("Find a setting"));
        search.IsReadOnly=true;search.FontSize=13*Accessibility.TextScale;search.Margin=new(0,10,0,8);
        AutomationProperties.SetAutomationId(search,"settings-material-preview-input");
        // The real search box carries its shortcut on the right (mockup v3-5).
        var keys=new Border{Child=UI.Text("Ctrl K",11,quiet),BorderThickness=new(1),BorderBrush=quiet,Opacity=.8,Background=Brushes.Transparent,CornerRadius=new(6),Padding=new(7,2,7,2),
            HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,10,10,8)};
        side.Children.Add(new Grid{Children={search,keys}});
        void Navigation(string picture,string label,bool nested=false)
        {
            var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(nested?32:6,0,0,0),Height=38+density/2};
            if(CatalogPicture(picture) is {} art)row.Children.Add(CatalogImage(art,nested?46:26,nested?30:26));
            var name=UI.Caption(label,13,label=="MayDock"?ink:quiet);name.Margin=new(10,0,0,0);
            row.Children.Add(name);
            side.Children.Add(new Border{Child=row,CornerRadius=new(9),Background=label=="MayDock"?card:Brushes.Transparent});
        }
        Navigation("group-home","Home");
        foreach(var (key,label,pages) in SidebarGroups)
        {
            Navigation("group-"+SidebarGroupPicture(key),SidebarLabelKey(label));
            if(pages.Contains("MayDock"))
                foreach(string id in new[]{"StartMenu","MayDock","MayStage","MayFinder"}.Where(pages.Contains))Navigation("page-"+id,id=="StartMenu"?"MayBi Start":id,true);
        }

        var page=new StackPanel{Margin=new(24,18,24,0)};
        // The path and, at the right, the window buttons of the real window.
        var buttons=new TextBlock{Text="\uE921      \uE922      \uE8BB",FontFamily=new("Segoe Fluent Icons, Segoe MDL2 Assets"),FontSize=11,Foreground=quiet,
            HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
        page.Children.Add(new Grid{Children={UI.Text("←    "+Localization.Text("Panels and windows")+"    ›    MayDock",13,quiet),buttons}});
        var heading=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,16,0,14)};
        if(CatalogPicture("group-"+SidebarGroupPicture("WindowsLook")) is {} icon)heading.Children.Add(CatalogImage(icon,30,30));
        var title=UI.Caption("MayDock",23,ink);title.FontWeight=FontWeights.Bold;title.Margin=new(10,0,0,0);
        heading.Children.Add(title);
        // The header of the pictured page: the monitor and the page's own switch (mockup v3-5).
        var tools=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=heading.Margin};
        tools.Children.Add(new Border{Child=UI.Caption("Primary",13,ink),Background=card,CornerRadius=new(10),Padding=new(12,6,12,6),Margin=new(0,0,12,0)});
        tools.Children.Add(new Border{Width=40,Height=22,CornerRadius=new(11),Background=accent,VerticalAlignment=VerticalAlignment.Center,
            Child=new System.Windows.Shapes.Ellipse{Width=16,Height=16,Fill=Brushes.White,HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,0,3,0)}});
        page.Children.Add(new Grid{Children={heading,tools}});
        var tabs=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(string label in new[]{"Panel appearance","Panel contents","Panel placement","Panel behavior"})
            tabs.Children.Add(new Border{Child=UI.Caption(label,13,label=="Panel appearance"?ink:quiet),Padding=new(0,0,0,8),
                Margin=new(0,0,26,0),BorderThickness=new(0,0,0,2),BorderBrush=label=="Panel appearance"?accent:Brushes.Transparent});
        page.Children.Add(tabs);
        var desktop=new StudioDesktop(false,false,false,new Size(910,250),860)
            {Height=250,CapsuleIsland=true,ShowDockSize=true};
        desktop.Paint(source);
        var scene=new Grid{Margin=new(0,14,0,12),Children={SettingsIllustrations.Rounded(desktop,16)}};
        scene.Children.Add(DesktopPreviewLabel("Dock icon size"));
        page.Children.Add(scene);

        var dials=new UniformGrid{Columns=2};
        foreach(var (label,value,min,max) in new[]{("Dock icon size",source.MayDockIconSize,28,76),("Dock icon spacing",source.MayDockSpacing,2,14)})
        {
            var dial=new ArcDial{Minimum=min,Maximum=max,Value=value,Unit=Localization.Text("px"),Foreground=ink,Focusable=false};
            var controls=new StackPanel{Orientation=Orientation.Horizontal,Children={UI.Text("−",20,quiet),dial,UI.Text("+",20,quiet)}};
            var content=new DockPanel();DockPanel.SetDock(controls,Dock.Right);content.Children.Add(controls);
            var caption=new StackPanel{Orientation=Orientation.Horizontal};
            if(SettingsRowIcons.Badge(label) is {} badge)caption.Children.Add(badge);
            var name=UI.Caption(label,14,ink);name.Margin=new(10,0,0,0);caption.Children.Add(name);
            var hint=UI.Caption(SettingDescription(label),12,quiet);hint.Margin=new(0,8,8,0);
            content.Children.Add(new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={caption,hint}});
            dials.Children.Add(new Border{Child=content,Padding=new(14,10,14,10),Margin=new(0,0,10,0),CornerRadius=new(14),
                BorderThickness=new(1),BorderBrush=label=="Dock icon size"?accent:card,Background=card});
        }
        page.Children.Add(dials);
        foreach(var (label,choice) in new[]{("Dock icon style","Original¦shape"),("Dock icon labels","On hover"),("Dock background material","Glass")})
        {
            var row=new DockPanel{Height=54+density};
            var control=UI.Caption(choice,13,quiet);DockPanel.SetDock(control,Dock.Right);row.Children.Add(control);
            if(SettingsRowIcons.Badge(label) is {} badge)row.Children.Add(badge);
            var text=UI.Caption(label,14,ink);text.Margin=new(10,0,0,0);row.Children.Add(text);
            page.Children.Add(new Border{Child=row,BorderThickness=new(0,0,0,1),BorderBrush=card});
        }

        // Content scale zooms what is inside the window; the window itself keeps its size.
        var inside=new DockPanel{LayoutTransform=new ScaleTransform(source.SettingsContentScale,source.SettingsContentScale)};
        DockPanel.SetDock(side,Dock.Left);inside.Children.Add(side);inside.Children.Add(page);
        var window=new Border{Width=1230,Height=750,Child=inside,ClipToBounds=true,CornerRadius=new(14),BorderThickness=new(1),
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
