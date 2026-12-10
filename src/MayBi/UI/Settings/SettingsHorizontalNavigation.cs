using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static readonly (string Key,string Label)[][] catalogueColumns =
    [
        [("Desktop","Desktop"),("MayBi Start","Start and launch")],
        [("App","Application"),("Assistant","Assistant")],
        [("Island","Island and widgets")]
    ];
    private readonly StackPanel settingsNavigation = new() { Orientation=Orientation.Horizontal };
    private Button catalogueButton = null!;
    private FrameworkElement catalogueArrow = null!;
    private Border settingsNavigationBar = null!,settingsNavigationOverlay = null!;
    private ScrollViewer catalogueViewport = null!;
    private static double NavigationInset(double width) => Math.Clamp(width*.03,16,43);
    private bool IsCatalogueOpen => catalogueViewport.IsVisible;

    private Border BuildSettingsNavigation()
    {
        UI.LocalizedName(settingsNavigation,"Settings navigation");
        catalogueButton = UI.CaptionButton("All sections",ToggleSettingsCatalogue);
        catalogueArrow = NavigationGlyph("down","chevron",11);
        catalogueArrow.Margin = new(8,0,0,0);
        ConfigureNavigationButton(catalogueButton,Localization.Text("All sections"),"menu","nav-tools",catalogueArrow);
        settingsNavigation.Children.Add(catalogueButton);
        settingsNavigation.Children.Add(CreateCategoryButton(Category("Home")));
        UpdateCatalogueButton(false);
        settingsNavigation.PreviewKeyDown += (_,e) =>
        {
            if(e.Key is not (Key.Left or Key.Right))return;
            (e.Key==Key.Left?catalogueButton:navigationButtons["Home"]).Focus();
            e.Handled=true;
        };
        settingsNavigationBar = new Border
        {
            Child=settingsNavigation,Background=SettingsTheme.Void,BorderBrush=SettingsTheme.LineSoft,
            BorderThickness=new(0,1,0,1),Padding=new(16,3,16,3)
        };
        return settingsNavigationBar;
    }

    // Sidebar layout: the Codex bar still owns the shared navigation state (search overlay, materials),
    // but its category buttons are listed vertically and the "All sections" toggle is not shown.
    // The sidebar is short, as the owner chose: a few places at the top level, Windows look in one
    // folding group, the rest of the pages folded into a few groups, and MayBi's own settings last.
    private static readonly string[] SidebarTop=["Home","Wallpapers","WidgetBuilder","Updates"];
    private static readonly (string Key,string Label,string[] Pages)[] SidebarGroups=
    [
        ("WindowsLook","Windows look",["MayDock","StartMenu",StartMenuAppearanceCategory,StartPetCategory,"Launch","MayFinder","MayStage","ActivityCapsules"]),
        ("Island","Island",["Appearance",IslandPetCategory,"Ambience","Motion","Layout","Visibility","Controls","Content","ModeFeatures","Audio","Clipboard","Weather","System"]),
        ("Tools","Tools",["CaptureTools","DesktopTools","OrganizationTools","SmartWarnings"]),
        ("Assistant","Assistant",["AI"]),
        ("App","MayBi settings",["Application",WindowsIntegrationCategory,SettingsWindowAppearanceCategory,"Notifications","Performance"]),
    ];
    private readonly System.Collections.Generic.Dictionary<string,string> sidebarGroupOf=new(StringComparer.Ordinal);

    private void BuildNavigation(StackPanel navigation)
    {
        BuildSettingsNavigation();
        settingsNavigation.Children.Clear();
        catalogueButton.Visibility=Visibility.Collapsed;
        foreach(var id in SidebarTop)
        {
            var button=id=="Home"?navigationButtons["Home"]:CreateCategoryButton(Category(id));
            // The widget builder reads simply as "Widgets" in the short sidebar.
            if(id=="WidgetBuilder")ConfigureNavigationButton(button,Localization.Text("Widgets"),"widget-builder",CategoryIcon(id));
            navigation.Children.Add(button);
        }
        foreach(var (key,label,pages) in SidebarGroups)
        {
            navigation.Children.Add(NavigationGroupHeading(key,label));
            foreach(var id in pages)
            {
                sidebarGroupOf[id]=key;
                var button=CreateCategoryButton(Category(id));
                // Pages sit a step in from their group, so the tree reads at a glance.
                button.Margin=new(12,0,4,1);
                navigation.Children.Add(button);
            }
            // Effects and Presets are places of their own, right after the Windows look group.
            if(key=="WindowsLook")
            {
                navigation.Children.Add(CreateCategoryButton(Category("Colors")));
                navigation.Children.Add(CreateCategoryButton(Category("Effects")));
                navigation.Children.Add(CreateCategoryButton(Category("Cursors")));
                navigation.Children.Add(CreateCategoryButton(Category("Sandbox")));
                navigation.Children.Add(SidebarPresets());
            }
        }
        // Pages not placed above still get a home, so nothing becomes unreachable.
        foreach(var category in SettingsCategories.Where(c=>c.Id is not ("Home" or "Colors" or "Effects" or "Cursors" or "Sandbox")&&!SidebarTop.Contains(c.Id)&&!sidebarGroupOf.ContainsKey(c.Id)))
        {
            sidebarGroupOf[category.Id]="App";
            var button=CreateCategoryButton(category);button.Margin=new(12,0,4,1);navigation.Children.Add(button);
        }
    }

    private Button SidebarPresets()
    {
        var button=UI.CaptionButton("Presets",()=>OpenPresets());
        UI.Named(button,Localization.Text("Presets"));
        ConfigureNavigationButton(button,Localization.Text("Presets"),"tile-mode-profiles","layers");
        AutomationProperties.SetAutomationId(button,"sidebar-presets");
        SetNavigationSelection(button,false);
        return button;
    }

    private FrameworkElement SidebarNavigation(StackPanel navigation)
    {
        navigation.Margin=new(10,10,8,12);
        var viewport=new ScrollViewer{Content=navigation,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,CanContentScroll=false};
        UI.LocalizedName(viewport,"Settings navigation");
        navigation.PreviewKeyDown+=(_,e)=>
        {
            if(e.Key is not (Key.Up or Key.Down or Key.Home or Key.End))return;
            var buttons=navigation.Children.OfType<Button>().Where(b=>b.Visibility==Visibility.Visible).ToArray();int at=Array.FindIndex(buttons,b=>b.IsKeyboardFocusWithin);if(at<0)return;
            int next=e.Key==Key.Home?0:e.Key==Key.End?buttons.Length-1:Math.Clamp(at+(e.Key==Key.Up?-1:1),0,buttons.Length-1);
            buttons[next].Focus();e.Handled=true;
        };
        // Detail level lives at the foot of the sidebar: one switch between the essentials and every setting.
        var layout=new Grid();layout.RowDefinitions.Add(new());layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        layout.Children.Add(viewport);
        if(showAllSwitch!=null)
        {
            var caption=UI.Caption("Show all settings",12,SettingsTheme.Bone);
            caption.SetResourceReference(TextBlock.ForegroundProperty,"ControlText");
            showAllSwitch.Content=caption;showAllSwitch.VerticalAlignment=VerticalAlignment.Center;
            showAllSwitch.ToolTip=Localization.Text("Off: only the essentials of each page. On: every section and its help text.");
            var foot=new Border{Child=showAllSwitch,Padding=new(18,10,12,12),BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(0,1,0,0)};
            Grid.SetRow(foot,1);layout.Children.Add(foot);
        }
        settingsNavigationBar=new Border{Child=layout,Background=SettingsTheme.Void,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(0,0,1,0)};
        UI.LocalizedName(settingsNavigationBar,"Settings sidebar");
        return settingsNavigationBar;
    }

    private void InitializeSettingsCatalogue(Grid host)
    {
        var columns=new Grid();
        KeyboardNavigation.SetDirectionalNavigation(columns,KeyboardNavigationMode.Contained);
        KeyboardNavigation.SetTabNavigation(columns,KeyboardNavigationMode.Cycle);
        for(int index=0;index<catalogueColumns.Length;index++)
        {
            columns.ColumnDefinitions.Add(new());
            var column=new StackPanel{Margin=new(index==0?0:6,0,index==catalogueColumns.Length-1?0:6,0)};
            Grid.SetColumn(column,index);
            columns.Children.Add(column);
            foreach(var (group,label) in catalogueColumns[index])
            {
                var header=UI.Text(Localization.Text(label).ToUpperInvariant(),10,SettingsTheme.Quiet);
                header.Margin=new(8,7,4,5);
                header.FontWeight=FontWeights.Bold;
                AutomationProperties.SetHeadingLevel(header,AutomationHeadingLevel.Level2);
                column.Children.Add(new Border
                {
                    BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(0,1,0,0),
                    Margin=new(0,column.Children.Count==0?0:8,0,0),Child=header
                });
                foreach(var category in SettingsCategories.Where(c=>c.Id!="Home"&&c.Group==group&&!navigationButtons.ContainsKey(c.Id)))
                    column.Children.Add(CreateCategoryButton(category));
            }
        }

        catalogueViewport=UI.Scroll(columns);
        catalogueViewport.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
        catalogueViewport.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        UI.LocalizedName(catalogueViewport,"Settings category viewport");
        catalogueViewport.Visibility=Visibility.Collapsed;
        searchResultsHost!.Visibility=Visibility.Collapsed;

        var panes=new Grid();
        panes.Children.Add(catalogueViewport);
        panes.Children.Add(searchResultsHost);
        settingsNavigationOverlay=new Border
        {
            Child=panes,Background=SettingsTheme.FloatingSurface,BorderBrush=SettingsTheme.Line,
            BorderThickness=new(1),CornerRadius=new(10),Padding=new(12,10,12,12),
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
            Margin=new(16,5,16,6),Visibility=Visibility.Collapsed,
            Effect=new DropShadowEffect{BlurRadius=26,ShadowDepth=7,Opacity=.4,Color=Colors.Black}
        };
        MayFinderAppearance.Preserve(settingsNavigationOverlay);
        Panel.SetZIndex(settingsNavigationOverlay,40);
        host.Children.Add(settingsNavigationOverlay);
        host.SizeChanged+=(_,_)=>ArrangeSettingsNavigation(host);
        PreviewMouseDown+=(_,e)=>
        {
            if(!settingsNavigationOverlay.IsVisible||e.OriginalSource is not DependencyObject source)return;
            if(!Inside(source,settingsNavigationOverlay)&&!Inside(source,catalogueButton)
                && !Inside(source,settingsSearchHeader!))
                CloseSettingsNavigationOverlay();
        };
        catalogueViewport.PreviewKeyDown+=(_,e)=>
        {
            if(e.Key is not (Key.Home or Key.End))return;
            navigationButtons[e.Key==Key.Home?"MayDock":"System"].Focus();
            e.Handled=true;
        };
    }

    private void ArrangeSettingsNavigation(Grid host)
    {
        double inset=NavigationInset(host.ActualWidth);
        settingsNavigationOverlay.Margin=new(inset,5,inset,6);
        settingsNavigationOverlay.Width=Math.Min(720,Math.Max(0,host.ActualWidth-2*inset));
        settingsNavigationOverlay.MaxHeight=Math.Max(0,host.ActualHeight-12);
    }

    private Button CreateCategoryButton(SettingsCategory category)
    {
        string title=category.Id=="MayStage"?"MayStage":category.Title;
        string caption=category.Id is "StartMenu" or "AI"?title:Localization.Text(title);
        var button=UI.CaptionButton(title,()=>NavigateFromSettingsNavigation(category.Id));
        UI.Named(button,caption);
        AutomationProperties.SetHelpText(button,Localization.Text(category.Description));
        button.ToolTip=Localization.Text(category.Description);
        string image=category.Id switch
        {
            "Home"=>"home","Updates"=>"tile-finder-refresh","StartMenu"=>"start-menu",StartMenuAppearanceCategory=>"start-menu","ActivityCapsules"=>"activity-capsules",
            WindowsIntegrationCategory=>"tile-windows-taskbar",
            IslandPetCategory=>"tile-pet-appearance",StartPetCategory=>"pet-editor-character",
            SettingsWindowAppearanceCategory=>"tile-settings-material",
            "CaptureTools"=>"capture-tools","DesktopTools"=>"desktop-tools","OrganizationTools"=>"organization-tools",
            "SmartWarnings"=>"smart-warnings","WidgetBuilder"=>"widget-builder","Effects"=>"weather","Colors"=>"appearance","Cursors"=>"controls","Sandbox"=>"widget-builder","ModeFeatures"=>"mode-features",
            _=>category.Id.ToLowerInvariant()
        };
        ConfigureNavigationButton(button,caption,image,CategoryIcon(category.Id));
        navigationButtons.Add(category.Id,button);
        return button;
    }

    private static void ConfigureNavigationButton(Button button,string caption,string image,string fallback,FrameworkElement? ending=null)
    {
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        button.VerticalContentAlignment=VerticalAlignment.Center;
        button.Padding=new(8,4,8,4);
        button.Margin=new(0,0,5,1);
        button.Tag=new CornerRadius(8);
        button.MinHeight=32;
        button.BorderThickness=new(1);
        var row=new DockPanel();
        if(ending!=null)
        {
            DockPanel.SetDock(ending,Dock.Right);
            row.Children.Add(ending);
        }
        // A short accent bar marks the open page; it stays hidden on the others.
        var accent=new Border{Width=3,Height=14,CornerRadius=new(1.5),Margin=new(-5,0,6,0),Tag=NavigationAccentTag,
            Background=Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.Bone,Opacity=0,VerticalAlignment=VerticalAlignment.Center};
        DockPanel.SetDock(accent,Dock.Left);
        row.Children.Add(accent);
        var glyph=NavigationGlyph(image,fallback,18);
        glyph.Margin=new(0,0,10,0);
        DockPanel.SetDock(glyph,Dock.Left);
        row.Children.Add(glyph);
        var text=UI.Text(caption,12);
        text.VerticalAlignment=VerticalAlignment.Center;
        text.TextWrapping=TextWrapping.NoWrap;text.TextTrimming=TextTrimming.CharacterEllipsis;
        text.SetBinding(TextBlock.ForegroundProperty,new Binding(nameof(Control.Foreground)){Source=button});
        text.SetBinding(TextBlock.FontWeightProperty,new Binding(nameof(Control.FontWeight)){Source=button});
        MayFinderAppearance.Preserve(text);
        row.Children.Add(text);
        button.Content=row;
    }

    private const string NavigationAccentTag="nav-accent";

    private static FrameworkElement NavigationGlyph(string image,string fallback,double size)
    {
        if(Accessibility.HighContrast)
        {
            var glyph=Icons.Create(fallback,size,SystemColors.WindowTextBrush);
            var shapes=glyph is Viewbox {Child:Canvas canvas}?canvas.Children.OfType<Shape>():
                glyph is Shape shape?[shape]:Enumerable.Empty<Shape>();
            foreach(var path in shapes)
                path.SetBinding(path.Stroke!=null?Shape.StrokeProperty:Shape.FillProperty,
                    new Binding(nameof(Control.Foreground)){RelativeSource=new(RelativeSourceMode.FindAncestor,typeof(Button),1)});
            return glyph;
        }
        var source=new BitmapImage(new Uri("pack://application:,,,/Assets/SettingsNavigation/"+image+".png"));
        source.Freeze();
        var icon=HomeImage(source);
        icon.Width=size;
        icon.Height=size;
        icon.VerticalAlignment=VerticalAlignment.Center;
        return icon;
    }

    private void ToggleSettingsCatalogue()
    {
        if(IsCatalogueOpen)
        {
            CloseSettingsNavigationOverlay();
            catalogueButton.Focus();
            return;
        }
        settingsSearch?.Clear();
        searchResultsHost!.Visibility=Visibility.Collapsed;
        catalogueViewport.Visibility=Visibility.Visible;
        settingsNavigationOverlay.Background=SettingsTheme.FloatingSurface;
        settingsNavigationOverlay.Visibility=Visibility.Visible;
        catalogueViewport.ScrollToTop();
        UpdateCatalogueButton(true);
        Dispatcher.BeginInvoke(DispatcherPriority.Input,()=>
        {
            if(IsCatalogueOpen)navigationButtons["MayDock"].Focus();
        });
    }

    private void ShowSettingsSearchOverlay()
    {
        catalogueViewport.Visibility=Visibility.Collapsed;
        searchResultsHost!.Visibility=Visibility.Visible;
        settingsNavigationOverlay.Background=SettingsTheme.FloatingSurface;
        settingsNavigationOverlay.Visibility=Visibility.Visible;
        UpdateCatalogueButton(false);
    }

    private void CloseSettingsNavigationOverlay()
    {
        catalogueViewport.Visibility=Visibility.Collapsed;
        searchResultsHost!.Visibility=Visibility.Collapsed;
        settingsNavigationOverlay.Visibility=Visibility.Collapsed;
        UpdateCatalogueButton(false);
    }

    private void UpdateCatalogueButton(bool expanded)
    {
        SetNavigationSelection(catalogueButton,expanded);
        catalogueArrow.RenderTransformOrigin=new(.5,.5);
        catalogueArrow.RenderTransform=expanded?new RotateTransform(180):Transform.Identity;
        AutomationProperties.SetItemStatus(catalogueButton,Localization.Text(expanded?"Expanded":"Collapsed"));
    }

    private void NavigateFromSettingsNavigation(string category)
    {
        settingsSearch?.Clear();
        Navigate(category);
        categoryHeading.Focus();
    }

    private void StyleNavigationSelection(string selected)
    {
        foreach(var (id,button) in navigationButtons)
        {
            bool active=id==selected;
            SetNavigationSelection(button,active);
            AutomationProperties.SetItemStatus(button,active?Localization.Text("Current section"):"");
        }
        RefreshNavigationGroups();
    }

    private static void SetNavigationSelection(Button button,bool selected)
    {
        button.FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal;
        button.Foreground=Accessibility.HighContrast
            ? selected?SystemColors.HighlightTextBrush:SystemColors.WindowTextBrush
            : SettingsTheme.Bone;
        button.Background=selected
            ? Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush("#1FFFFFFF")
            : Brushes.Transparent;
        button.BorderBrush=Brushes.Transparent;
        if(button.Content is DockPanel row)
            foreach(var bar in row.Children.OfType<Border>().Where(b=>Equals(b.Tag,NavigationAccentTag)))bar.Opacity=selected?1:0;
        MayFinderAppearance.Preserve(button);
    }

    private void ApplyNavigationReadingMaterial()
    {
        settingsNavigationBar.Background=Accessibility.HighContrast?SystemColors.WindowBrush:
            Draft.MayFinderStyle=="Glass"?GlassTransparency.Apply(UI.Brush("#C0172D3D"),Draft,.4):SettingsTheme.Void;
        settingsNavigationOverlay.Background=SettingsTheme.FloatingSurface;
        StyleNavigationSelection(current);
        UpdateCatalogueButton(IsCatalogueOpen);
    }
}
