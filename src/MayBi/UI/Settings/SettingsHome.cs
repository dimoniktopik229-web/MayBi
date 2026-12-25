using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static readonly Lazy<BitmapImage> homeBrand=new(()=>HomeBitmap("maybi-mark.png"));
    // Small marks use a copy shrunk ahead of time; scaling the large picture down forty times on the fly leaves jagged edges.
    private static readonly Lazy<BitmapImage> homeBrandSmall=new(()=>HomeBitmap("maybi-mark-128.png"));
    // Pages opened last, newest first; kept in the data folder so they survive a restart.
    private System.Collections.Generic.List<string>? recentPages;
    private System.Collections.Generic.List<string> RecentPages=>recentPages??=
        app.Store.Load<System.Collections.Generic.List<string>>("recent-pages").Where(IsRecentPage).Distinct().Take(4).ToList();
    private static bool IsRecentPage(string id)=>id!="Home"&&SidebarDestinations().Contains(id)&&SidebarPlace(id)==id;
    private Action? homeHeroPaint;

    private void RememberPage(string id)
    {
        id=SidebarPlace(id);
        if(!IsRecentPage(id))return;
        var pages=RecentPages;
        if(pages.Count>0&&pages[0]==id)return;
        pages.Remove(id);pages.Insert(0,id);
        if(pages.Count>4)pages.RemoveAt(4);
        try{app.Store.Save("recent-pages",pages);}
        catch(Exception ex) when(ex is System.IO.IOException or UnauthorizedAccessException){app.Store.Log(ex);}
    }

    private void SettingsHome()
    {
        page.Children.Add(HomeHero());
        page.Children.Add(HomePinnedSettingsCard());
        if(RecentPages.Count>0)
        {
            page.Children.Add(HomeSectionHeading("Recent pages"));
            page.Children.Add(HomeRecentPages());
        }
        page.Children.Add(HomeSectionHeading("All sections"));
        page.Children.Add(HomeAllSections());
        HomeFeatureStatuses();
    }

    private static TextBlock HomeSectionHeading(string text)
    {
        var heading=UI.Caption(text,17,SettingsTheme.Bone);
        heading.FontFamily=SettingsTheme.Display;heading.FontWeight=FontWeights.SemiBold;heading.Margin=new(2,22,0,10);
        AutomationProperties.SetHeadingLevel(heading,AutomationHeadingLevel.Level2);
        return heading;
    }

    private Button HomeTile(string identity,string name,UIElement content,string category)
    {
        var button=UI.CaptionButton(name,()=>NavigateFromSettingsNavigation(category));
        AutomationProperties.SetAutomationId(button,identity);
        UI.Named(button,name);
        button.Content=content;button.Tag=new CornerRadius(16);button.Margin=new(0,0,8,8);button.Padding=new(9,11,6,11);
        button.Background=HomeSurface();button.BorderBrush=SettingsTheme.LineSoft;button.BorderThickness=new(1);
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        return button;
    }

    private UniformGrid HomeRecentPages()
    {
        var grid=new UniformGrid{Columns=4,Margin=new(0,0,-8,-8)};
        UI.LocalizedName(grid,"Recent pages");
        foreach(var id in RecentPages)
        {
            var line=new DockPanel();
            if(CatalogPicture("page-"+(id=="Appearance"?"Colors":id)) is {} art)
            {
                var picture=new Border{Width=52,Height=36,CornerRadius=new(8),Margin=new(0,0,9,0),VerticalAlignment=VerticalAlignment.Center,
                    Background=new ImageBrush(art){Stretch=Stretch.UniformToFill}};
                DockPanel.SetDock(picture,Dock.Left);line.Children.Add(picture);
            }
            var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            var title=UI.Caption(CategoryTitle(id),13,SettingsTheme.Bone);title.FontWeight=FontWeights.SemiBold;
            var group=UI.Caption(Localization.Text(SidebarGroupLabel(id)??Category(id).Group),12,SettingsTheme.Quiet);group.Margin=new(0,3,0,0);
            title.TextTrimming=group.TextTrimming=TextTrimming.CharacterEllipsis;
            labels.Children.Add(title);labels.Children.Add(group);
            line.Children.Add(labels);
            grid.Children.Add(HomeTile("home-recent:"+id,CategoryTitle(id),line,id));
        }
        grid.SizeChanged+=(_,e)=>grid.Columns=e.NewSize.Width<700*Accessibility.TextScale?2:4;
        return grid;
    }

    private UniformGrid HomeAllSections()
    {
        var grid=new UniformGrid{Columns=SidebarGroups.Length,Margin=new(0,0,-8,4)};
        UI.LocalizedName(grid,"All sections");
        foreach(var (key,label,pages) in SidebarGroups)
        {
            var content=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
            var glyph=CatalogPicture("group-"+SidebarGroupPicture(key)) is {} art?CatalogImage(art,32,32):NavigationGlyph(SidebarGroupIcon(key).Image,SidebarGroupIcon(key).Fallback,24);
            glyph.HorizontalAlignment=HorizontalAlignment.Center;
            content.Children.Add(glyph);
            // Mockup v3-8: one short word under each section badge.
            string shortLabel=key switch{"Island"=>"Island¦tile","WindowsLook"=>"Panels","Tools"=>"Widgets","Sound"=>"Sound",_=>SidebarLabelKey(label)};
            var title=UI.Caption(shortLabel,12,SettingsTheme.Bone);
            title.TextAlignment=TextAlignment.Center;title.TextWrapping=TextWrapping.Wrap;title.Margin=new(0,8,0,0);
            content.Children.Add(title);
            var tile=HomeTile("home-section:"+key,Localization.Text(SidebarLabelKey(label)),content,pages[0]);
            tile.Padding=new(2,13,2,11);
            grid.Children.Add(tile);
        }
        grid.SizeChanged+=(_,e)=>grid.Columns=Math.Clamp((int)(e.NewSize.Width/(88*Accessibility.TextScale)),3,SidebarGroups.Length);
        return grid;
    }

    // The v3 mockups write titles and captions in normal case.
    internal static string SpacedTitle(string text)=>text??"";

    private TextBlock HomeLabel(string text)
    {
        var label=UI.Caption(SpacedTitle(Localization.Text(text)),11,SettingsTheme.Quiet);
        label.FontFamily=SettingsTheme.Display;label.FontWeight=FontWeights.Bold;label.Margin=new(2,4,0,10);
        AutomationProperties.SetName(label,Localization.Text(text));
        return label;
    }

    private static Border DesktopPreviewLabel(string label)
    {
        var dot=new System.Windows.Shapes.Ellipse{Width=6,Height=6,Fill=SettingsTheme.NeutralAccent,Margin=new(0,0,7,0)};
        return new Border{CornerRadius=new(14),Padding=new(11,5,12,6),Margin=new(12),
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#66000000"),
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false,
            Child=new StackPanel{Orientation=Orientation.Horizontal,Children={dot,UI.Caption(label,12,Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White)}}};
    }

    private static StackPanel PreviewMusic(Brush ink,bool detailed)
    {
        var icon=new Border{Width=detailed?26:20,Height=detailed?26:20,CornerRadius=new(5),Margin=new(0,0,8,0),
            Background=new LinearGradientBrush(Color.FromRgb(255,127,144),Color.FromRgb(223,32,79),90),
            Child=Icons.Create("music",detailed?17:14,Brushes.White)};
        var title=UI.Caption("Now playing",12,ink);title.FontWeight=FontWeights.SemiBold;
        var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={title}};
        if(detailed)labels.Children.Add(UI.Caption("Night city",11,ink));
        return new StackPanel{Orientation=Orientation.Horizontal,Children={icon,labels}};
    }

    private static StackPanel PreviewTile(Brush ink,bool calendar=false)
    {
        var heading=UI.Text(Localization.Text(calendar?"Friday":"Dushanbe").ToUpperInvariant(),11,ink);
        var value=UI.Text(calendar?"30":"22°",31,ink);value.FontWeight=FontWeights.SemiBold;value.Margin=new(0,3,0,6);
        return new StackPanel{Children={heading,value,UI.Caption(calendar?"Coffee at 9:40":"Cloudy¦preview",12,ink)}};
    }

    // The first screen: the person's own desktop drawn from the draft, and the current look summed up under it.
    private Border HomeHero()
    {
        bool contrast=Accessibility.HighContrast;
        var scene=new Grid{Height=Math.Round(252*Accessibility.TextScale),ClipToBounds=true};
        var picture=new Border();scene.Children.Add(picture);
        scene.Children.Add(DesktopPreviewLabel("Your desktop"));
        var ink=contrast?SystemColors.WindowTextBrush:Brushes.White;
        // What is playing beside the island and the weather at the right.
        Border Sample(UIElement child,double radius,Thickness padding,Brush fill)=>new()
        {
            Child=child,CornerRadius=new(radius),Padding=padding,IsHitTestVisible=false,
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
            Background=contrast?SystemColors.WindowBrush:fill,
            BorderBrush=contrast?SystemColors.WindowTextBrush:UI.Brush("#24FFFFFF"),BorderThickness=new(1)
        };
        var playing=Sample(PreviewMusic(ink,false),17,new(7,5,14,5),UI.Brush("#F20B0B0C"));
        var weather=Sample(HomeWeather(ink),18,new(16,11,16,12),UI.Brush("#80181A1F"));
        weather.MinWidth=138*Accessibility.TextScale;
        weather.HorizontalAlignment=HorizontalAlignment.Right;weather.Margin=new(0,62,16,0);
        // Mockup mk52: in the glass theme the weather is a light pane that the wallpaper shows through.
        if(!contrast)weather.Background=Draft.MayFinderStyle=="Glass"?UI.Brush("#5C7C8590"):GlassTransparency.Apply(SurfaceMaterial.Glass,Draft,.32);
        MayFinderAppearance.Preserve(playing);MayFinderAppearance.Preserve(weather);
        playing.Visibility=weather.Visibility=Visibility.Collapsed;
        scene.Children.Add(playing);scene.Children.Add(weather);

        var strip=new DockPanel{Margin=new(20,13,18,13)};
        var setup=PrimaryPill("Quick setup",OpenQuickSetup);
        setup.VerticalAlignment=VerticalAlignment.Center;
        DockPanel.SetDock(setup,Dock.Right);strip.Children.Add(setup);
        var title=UI.Caption("Your MayBi right now",15.5,SettingsTheme.Bone);
        title.FontFamily=SettingsTheme.Display;title.FontWeight=FontWeights.SemiBold;
        title.VerticalAlignment=VerticalAlignment.Center;title.Margin=new(0,0,22,0);
        var chips=new ContentControl{Focusable=false,Content=HomeChips()};
        strip.Children.Add(new WrapPanel{Children={title,chips}});

        var body=new StackPanel{Children={scene,strip}};
        var card=new Border{Child=body,CornerRadius=new(24),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=HomeSurface()};
        body.SizeChanged+=(_,e)=>body.Clip=new RectangleGeometry(new Rect(e.NewSize),23,23);
        MayFinderAppearance.Preserve(card);
        UI.LocalizedName(card,"Welcome");

        StudioDesktop? desk=null;
        // The samples keep clear of the real island, wherever the person put it.
        void Place()
        {
            if(desk==null)return;
            var island=desk.IslandBounds;
            double width=scene.ActualWidth,left=island.Right+12;
            weather.Visibility=width>=600*Accessibility.TextScale?Visibility.Visible:Visibility.Collapsed;
            playing.Visibility=!island.IsEmpty&&left+180*Accessibility.TextScale<width?Visibility.Visible:Visibility.Collapsed;
            if(playing.Visibility==Visibility.Visible)playing.Margin=new(left,Math.Max(3,island.Top+3),0,0);
        }
        homeHeroPaint=()=>{desk?.Paint(Draft);chips.Content=HomeChips();Place();};
        scene.SizeChanged+=(_,e)=>
        {
            if(!e.WidthChanged||e.NewSize.Width<300)return;
            // Real size: the scene is a slice of the desktop as wide as the card.
            desk=new StudioDesktop(false,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter,e.NewSize,e.NewSize.Width)
                {SampleDock=true};
            desk.Paint(Draft);picture.Child=desk;
            Place();
        };
        return card;
    }

    // The saved forecast of the chosen city; a sample until there is one.
    private StackPanel HomeWeather(Brush ink)
    {
        var data=app.Weather.Saved(Draft);
        var city=UI.Text(data!=null&&Draft.WeatherCity.Length>0?Draft.WeatherCity:Localization.Text("Dushanbe"),12.5,ink);
        city.FontWeight=FontWeights.Medium;
        var value=UI.Text(data!=null?data.Temperature.ToString("0",Localization.DisplayCulture)+"°":"22°",32,ink);
        value.FontWeight=FontWeights.SemiBold;value.Margin=new(0,1,0,1);
        return new StackPanel{Children={city,value,UI.Caption(data!=null?WeatherService.Condition(data.Code):Localization.Text("Cloudy¦preview"),12.5,ink)}};
    }

    // Theme, accent and island shape in one glance; each opens the page that changes it.
    private FrameworkElement HomeChips()
    {
        var s=Draft;
        int index=Array.IndexOf(AppearanceTheme.Choices,s.MayFinderStyle);
        var row=new WrapPanel();
        void Chip(string label,string value,Brush? dot=null)
        {
            var line=new StackPanel{Orientation=Orientation.Horizontal};
            if(dot!=null)line.Children.Add(new System.Windows.Shapes.Ellipse{Width=12,Height=12,Fill=dot,Margin=new(0,0,7,0),VerticalAlignment=VerticalAlignment.Center});
            var text=UI.Caption(value,14,SettingsTheme.Bone);text.FontWeight=FontWeights.SemiBold;
            line.Children.Add(text);
            var caption=UI.Caption(Localization.Text(label),12,SettingsTheme.Quiet);caption.Margin=new(0,0,0,3);
            var chip=UI.CaptionButton(label,()=>Navigate("Appearance"));
            chip.Content=new StackPanel{Children={caption,line}};chip.Padding=new(21,2,21,2);chip.Margin=new(0);chip.Tag=new CornerRadius(8);
            chip.Background=Brushes.Transparent;chip.BorderThickness=new(0);chip.HorizontalContentAlignment=HorizontalAlignment.Left;
            MayFinderAppearance.Preserve(chip);
            AutomationProperties.SetName(chip,Localization.Text(label)+": "+value);
            AutomationProperties.SetAutomationId(chip,"home-chip:Appearance:"+label);
            var divider=new Border{BorderThickness=new(1,0,0,0),BorderBrush=SettingsTheme.LineSoft,Child=chip};
            MayFinderAppearance.Preserve(divider);
            row.Children.Add(divider);
        }
        Chip("Theme",Localization.Text(index>=0?AppearanceTheme.Labels[index]:s.MayFinderStyle));
        // Until an accent is picked the window itself is peach, so say that rather than the stored default.
        bool peach=ThemePalette.UsesDefault(ThemeSurface.Settings,s);
        Chip("Accent",peach?Localization.Text("Peach"):ThemePalette.Hex(ThemeSurface.Settings,s),
            Accessibility.HighContrast?SystemColors.HighlightBrush:peach?SettingsTheme.NeutralAccent:ThemePalette.AccentBrush(ThemeSurface.Settings,s));
        Chip("Island shape",Localization.Text(s.Preset=="Mac"?"Notch":"Pill"));
        return row;
    }

    private static Brush HomeSurface()=>SettingsTheme.Card;

    private static Brush HomeAccentInk()=>SettingsTheme.Bone;

    private static BitmapImage HomeBitmap(string asset)=>
        new(new Uri("pack://application:,,,/Assets/SettingsHome/"+asset));

    private static Image HomeImage(ImageSource source)
    {
        var image=new Image{Source=source,Stretch=Stretch.Uniform,Focusable=false,IsHitTestVisible=false};
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
        return image;
    }

    private static Image CreateHomeBrandMark(double width,double height)
    {
        var mark=HomeImage(Math.Max(width,height)<=64?homeBrandSmall.Value:homeBrand.Value);
        mark.UseLayoutRounding=true;mark.SnapsToDevicePixels=true;
        mark.Width=width;
        mark.Height=height;
        return mark;
    }
}
