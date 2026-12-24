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
    private static double NavigationInset(double width) => Math.Clamp(width*.0195,16,32);
    private const double SidebarWidth=272;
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

    private static readonly string[] SidebarTop=["Home"];
    private static readonly (string Key,string Label,string[] Pages)[] SidebarGroups=
    [
        ("Island","Island and capsules",["Layout","Visibility","Controls",IslandPetCategory,"ActivityCapsules"]),
        ("WindowsLook","Panels and windows",["StartMenu",StartMenuAppearanceCategory,StartPetCategory,"Launch","MayDock","MayStage","MayFinder"]),
        ("Design","Appearance",["Appearance","Colors","Motion","Ambience","FrameGlow",SettingsWindowAppearanceCategory]),
        ("Desktop","Desktop",["Wallpapers","Sandbox","Effects","Cursors"]),
        ("Tools","Widgets & tools",["Content","WidgetBuilder","Weather","System","Clipboard","CaptureTools","DesktopTools","OrganizationTools"]),
        ("Sound","Sound and notifications",["Audio","Sounds","Notifications","SmartWarnings"]),
        ("Assistant","May Ai",["AI"]),
        ("Windows","Windows",[WindowsIntegrationCategory]),
        ("App","Application",["Application","Updates","Performance","ModeFeatures"]),
    ];
    // Only Russian needs separate keys for these headings. Keep the original labels for search.
    private static string SidebarLabelKey(string label)=>Localization.Language!="ru"?label:label switch
    {
        "Appearance"=>"Appearance settings group",
        "Windows"=>"Windows settings group",
        _=>label
    };
    internal static string? SidebarGroupLabel(string id)=>
        SidebarGroups.FirstOrDefault(group=>group.Pages.Contains(id)).Label is {} label?SidebarLabelKey(label):null;
    private static string SidebarGroupTerms(string id)
    {
        var label=SidebarGroups.FirstOrDefault(group=>group.Pages.Contains(id)).Label;
        if(label==null)return "";
        string key=SidebarLabelKey(label);
        return label+" "+Localization.Text(label)+(key==label?"":" "+Localization.Text(key));
    }
    internal static string[] SidebarDestinations()=>SidebarTop.Concat(SidebarGroups.SelectMany(g=>g.Pages)).ToArray();
    // Mockup v3-7: "Theme & colors" is one place in the sidebar. Colors keeps its own id, links and search,
    // and opens as the second tab of that place.
    private static readonly (string Id,string Label)[] ThemeTabs=[("Appearance","Appearance"),("Colors","Colors")];
    internal static string SidebarPlace(string id)=>id=="Colors"?"Appearance":id;
    private readonly System.Collections.Generic.Dictionary<string,string> sidebarGroupOf=new(StringComparer.Ordinal);

    private readonly Border sidebarSearchHost=new(){Margin=new(0,0,0,8)};
    private readonly TextBlock breadcrumb=UI.Caption("",13,SettingsTheme.Quiet);
    private readonly Border categoryBadge=new(){Margin=new(0,0,12,0),VerticalAlignment=VerticalAlignment.Center};

    // The mockups keep a page's tabs above its preview, so they live in the pinned header.
    private readonly ContentControl pageTabsHost=new(){IsTabStop=false};

    // The open page's name stands out from the path that leads to it.
    private void ShowBreadcrumb(string path)
    {
        breadcrumb.Inlines.Clear();
        breadcrumb.FontWeight=FontWeights.Medium;
        int at=path.LastIndexOf('›');
        if(at<0){breadcrumb.Text=path;return;}
        breadcrumb.Inlines.Add(new System.Windows.Documents.Run(path[..at].TrimEnd()+"   "));
        breadcrumb.Inlines.Add(new System.Windows.Documents.Run("›   "){FontWeight=FontWeights.Normal});
        breadcrumb.Inlines.Add(new System.Windows.Documents.Run(path[(at+1)..].Trim()){FontWeight=FontWeights.SemiBold,Foreground=SettingsTheme.Bone});
    }

    private void ShowPagePlace(string id)
    {
        pageTabsHost.Content=null;
        PaintBackArrow();
        // The mockups keep the open page's group unfolded, with its sibling pages and their pictures.
        if(!SidebarFiltering)
        {
            foreach(var key in sidebarGroups.Keys)collapsedGroups.Add(key);
            if(sidebarGroupOf.TryGetValue(id,out var open))collapsedGroups.Remove(open);
            RefreshNavigationGroups();
        }
        var group=SidebarGroups.FirstOrDefault(candidate=>candidate.Pages.Contains(id));
        string place=CategoryTitle(SidebarPlace(id));
        string path=id=="Home"?Localization.Text("Overview and quick access"):group.Key==null?place:Localization.Text(SidebarLabelKey(group.Label))+"  ›  "+place;
        ShowBreadcrumb(path);
        var art=id=="Home"?CatalogPicture("group-home"):CatalogPicture("tile-"+SidebarPlace(id))??CatalogPicture(group.Key==null?"page-"+id:"group-"+SidebarGroupPicture(group.Key));
        categoryBadge.Child=art==null?null:CatalogImage(art,40,40);
        categoryBadge.Visibility=art==null?Visibility.Collapsed:Visibility.Visible;
        if(ThemeTabs.Any(tab=>tab.Id==id))pageTabsHost.Content=ThemeTabStrip(id);
    }

    // The same quiet tabs as MayDock and the Settings window page; each tab opens its own page.
    private SettingsTabStrip ThemeTabStrip(string id)
    {
        var strip=new SettingsTabStrip();
        foreach(var (tab,label) in ThemeTabs)
            strip.Add(label,"theme-tab:"+tab,()=>{if(current!=tab)NavigateFromSettingsNavigation(tab);});
        strip.Select(Array.FindIndex(ThemeTabs,tab=>tab.Id==id));
        return strip;
    }

    private void BuildNavigation(StackPanel navigation)
    {
        BuildSettingsNavigation();
        settingsNavigation.Children.Clear();
        catalogueButton.Visibility=Visibility.Collapsed;
        sidebarPanel=navigation;
        // One search, as in the mockups; the old section filter stays for keyboard code but is not shown.
        navigation.Children.Add(sidebarSearchHost);
        var filterField=SidebarFilterField();filterField.Visibility=Visibility.Collapsed;navigation.Children.Add(filterField);
        navigation.Children.Add(SidebarEmptyNote());
        foreach(var id in SidebarTop)
        {
            // The widget builder reads simply as "Widgets" in the short sidebar.
            var button=id=="Home"?navigationButtons["Home"]:CreateCategoryButton(Category(id),id=="WidgetBuilder"?"Widgets":null);
            navigation.Children.Add(button);
            RegisterSidebarRow(id,button,null);
        }
        foreach(var (key,label,pages) in SidebarGroups)
        {
            var group=SidebarGroupBlock(key,SidebarLabelKey(label));
            navigation.Children.Add(group.Block);
            foreach(var id in pages)
            {
                sidebarGroupOf[id]=key;
                var button=CreateCategoryButton(Category(id));
                // A tab of another place keeps its button for links, but no row of its own.
                if(SidebarPlace(id)!=id)continue;
                // Pages hang from their group's guide line, so the tree reads at a glance.
                group.Rows.Children.Add(button);
                RegisterSidebarRow(id,button,key);
            }
        }
        // Presets open from the small button next to the PC mode menu at the top, so the sidebar keeps to the sections.
        // Pages not placed above still get a home, so nothing becomes unreachable.
        foreach(var category in SettingsCategories.Where(c=>c.Id!="Home"&&!SidebarTop.Contains(c.Id)&&!sidebarGroupOf.ContainsKey(c.Id)&&!navigationButtons.ContainsKey(c.Id)))
        {
            sidebarGroupOf[category.Id]="App";
            var button=CreateCategoryButton(category);
            sidebarGroups["App"].Rows.Children.Add(button);
            RegisterSidebarRow(category.Id,button,"App");
        }
        foreach(var group in sidebarGroups.Values)group.Count.Text=group.Rows.Children.Count.ToString(System.Globalization.CultureInfo.CurrentCulture);
        // The sidebar paints its own rows for every material and theme.
        MayFinderAppearance.Preserve(navigation);
    }

    private void AddSidebarPlace(StackPanel navigation,string id)
    {
        if(navigationButtons.ContainsKey(id))return;
        var button=CreateCategoryButton(Category(id));
        navigation.Children.Add(button);
        RegisterSidebarRow(id,button,null);
    }

    private FrameworkElement SidebarNavigation(StackPanel navigation)
    {
        navigation.Margin=new(8,10,8,12);
        var viewport=new ScrollViewer{Content=navigation,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,CanContentScroll=false};
        UI.LocalizedName(viewport,"Settings navigation");
        // The thin scroll grip floats over the list's right margin, so long page names keep the room the mockup gives them.
        viewport.Loaded+=(_,_)=>{viewport.ApplyTemplate();if(viewport.Template?.FindName("PART_ScrollContentPresenter",viewport) is FrameworkElement list)Grid.SetColumnSpan(list,2);};
        navigation.PreviewKeyDown+=(_,e)=>
        {
            if(e.Key is not (Key.Up or Key.Down or Key.Home or Key.End))return;
            // The find field keeps its own keys; Down from it moves into the list.
            if(sidebarFilter?.IsKeyboardFocusWithin==true)return;
            var buttons=SidebarRows().ToArray();int at=Array.FindIndex(buttons,b=>b.IsKeyboardFocusWithin);if(at<0)return;
            if(e.Key==Key.Up&&at==0&&sidebarFilter!=null){sidebarFilter.Focus();e.Handled=true;return;}
            int next=e.Key==Key.Home?0:e.Key==Key.End?buttons.Length-1:Math.Clamp(at+(e.Key==Key.Up?-1:1),0,buttons.Length-1);
            buttons[next].Focus();e.Handled=true;
        };
        settingsNavigationBar=new Border{Child=viewport,Background=SettingsTheme.Void,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(0,0,1,0)};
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

    private Button CreateCategoryButton(SettingsCategory category,string? shortTitle=null)
    {
        string title=shortTitle??(category.Id=="MayStage"?"MayStage":category.Title);
        string caption=category.Id=="AI"?title:Localization.Text(title);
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
            "SmartWarnings"=>"smart-warnings","WidgetBuilder"=>"widget-builder","Effects"=>"weather","Colors"=>"appearance","Cursors"=>"controls","Sounds"=>"tile-audio-feedback","FrameGlow"=>"ambience","Sandbox"=>"widget-builder","ModeFeatures"=>"mode-features",
            _=>category.Id.ToLowerInvariant()
        };
        ConfigureNavigationButton(button,caption,image,CategoryIcon(category.Id),picture:category.Id=="Home"?"group-home":"page-"+category.Id);
        navigationButtons.Add(category.Id,button);
        return button;
    }

    private const string NavigationAccentTag="nav-accent";

    private static FrameworkElement NavigationGlyph(string image,string fallback,double size)
    {
        var glyph=Icons.Create(fallback,size,SettingsTheme.Bone);
        var shapes=glyph is Viewbox {Child:Canvas canvas}?canvas.Children.OfType<Shape>():
            glyph is Shape shape?[shape]:Enumerable.Empty<Shape>();
        foreach(var path in shapes)
            path.SetBinding(path.Stroke!=null?Shape.StrokeProperty:Shape.FillProperty,
                new Binding(nameof(Control.Foreground)){RelativeSource=new(RelativeSourceMode.FindAncestor,typeof(Button),1)});
        return glyph;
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
        // A found page opens in its place in the tree, so the filter steps aside.
        if(SidebarFiltering)sidebarFilter!.Clear();
        Navigate(category);
        categoryHeading.Focus();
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
