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
    // Pages opened since MayBi started, newest first.
    private static readonly System.Collections.Generic.List<string> recentPages=new();
    private Action? homeHeroPaint;

    private static void RememberPage(string id)
    {
        if(id=="Home"||!SidebarDestinations().Contains(id))return;
        recentPages.Remove(id);recentPages.Insert(0,id);
        if(recentPages.Count>4)recentPages.RemoveAt(4);
    }

    private void SettingsHome()
    {
        page.Children.Add(HomeHero());
        page.Children.Add(HomePinnedSettingsCard());
        if(recentPages.Count>0)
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
        var heading=UI.Caption(text,14,SettingsTheme.Bone);
        heading.FontFamily=SettingsTheme.Display;heading.FontWeight=FontWeights.SemiBold;heading.Margin=new(2,0,0,3);
        AutomationProperties.SetHeadingLevel(heading,AutomationHeadingLevel.Level2);
        return heading;
    }

    private Button HomeTile(string identity,string name,UIElement content,string category)
    {
        var button=UI.CaptionButton(name,()=>NavigateFromSettingsNavigation(category));
        AutomationProperties.SetAutomationId(button,identity);
        UI.Named(button,name);
        button.Content=content;button.Tag=new CornerRadius(12);button.Margin=new(0,0,8,5);button.Padding=new(6,5,6,5);
        button.Background=HomeSurface();button.BorderBrush=SettingsTheme.Line;button.BorderThickness=new(1);
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        return button;
    }

    private UniformGrid HomeRecentPages()
    {
        var grid=new UniformGrid{Columns=4,Margin=new(0,0,-8,2)};
        UI.LocalizedName(grid,"Recent pages");
        foreach(var id in recentPages)
        {
            var line=new DockPanel();
            if(CatalogPicture("page-"+id) is {} art)
            {
                var image=CatalogImage(art,58,37);image.Margin=new(0,0,11,0);
                DockPanel.SetDock(image,Dock.Left);line.Children.Add(image);
            }
            var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            var title=UI.Caption(CategoryTitle(id),12.5,SettingsTheme.Bone);title.FontWeight=FontWeights.SemiBold;
            labels.Children.Add(title);
            labels.Children.Add(UI.Caption(Localization.Text(SidebarGroupLabel(id)??Category(id).Group),11,SettingsTheme.Quiet));
            line.Children.Add(labels);
            grid.Children.Add(HomeTile("home-recent:"+id,CategoryTitle(id),line,id));
        }
        grid.SizeChanged+=(_,e)=>grid.Columns=e.NewSize.Width<700*Accessibility.TextScale?2:4;
        return grid;
    }

    private UniformGrid HomeAllSections()
    {
        var grid=new UniformGrid{Columns=SidebarGroups.Length,Margin=new(0,0,-8,8)};
        UI.LocalizedName(grid,"All sections");
        foreach(var (key,label,pages) in SidebarGroups)
        {
            var content=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
            var glyph=CatalogPicture("group-"+SidebarGroupPicture(key)) is {} art?CatalogImage(art,30,30):NavigationGlyph(SidebarGroupIcon(key).Image,SidebarGroupIcon(key).Fallback,24);
            glyph.HorizontalAlignment=HorizontalAlignment.Center;
            content.Children.Add(glyph);
            // Mockup v3-8: one short word under each section badge.
            string shortLabel=key switch{"Island"=>"Island¦tile","WindowsLook"=>"Panels","Tools"=>"Widgets","Sound"=>"Sound",_=>SidebarLabelKey(label)};
            var title=UI.Caption(shortLabel,11.5,SettingsTheme.Bone);
            title.TextAlignment=TextAlignment.Center;title.TextWrapping=TextWrapping.Wrap;title.Margin=new(0,5,0,0);
            content.Children.Add(title);
            grid.Children.Add(HomeTile("home-section:"+key,Localization.Text(SidebarLabelKey(label)),content,pages[0]));
        }
        grid.SizeChanged+=(_,e)=>grid.Columns=Math.Clamp((int)(e.NewSize.Width/(88*Accessibility.TextScale)),3,SidebarGroups.Length);
        return grid;
    }

    // The v3 mockups write titles and captions in normal case.
    internal static string SpacedTitle(string text)=>text??"";

    private static StackPanel HomeTileLabels(string title,string explanation,double size)
    {
        var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var heading=UI.Text(title,size,SettingsTheme.Bone);
        heading.FontFamily=SettingsTheme.Display;
        heading.FontWeight=FontWeights.Bold;
        labels.Children.Add(heading);
        var description=UI.Caption(explanation,12,SettingsTheme.Quiet);
        description.Margin=new(0,4,0,0);
        labels.Children.Add(description);
        return labels;
    }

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

    // The first screen is the person's own desktop drawn from the draft, with the current look summed up on it.
    private Border HomeHero()
    {
        bool contrast=Accessibility.HighContrast;
        var scene=new Grid{Height=Math.Round(168*Accessibility.TextScale)};
        var picture=new Border();scene.Children.Add(picture);
        scene.Children.Add(DesktopPreviewLabel("Your desktop"));
        var summary=new StackPanel();
        var title=UI.Caption("Your MayBi right now",15,contrast?SystemColors.WindowTextBrush:Brushes.White);
        title.FontFamily=SettingsTheme.Display;title.FontWeight=FontWeights.Bold;
        summary.Children.Add(title);
        var chips=new ContentControl{Focusable=false,Margin=new(0,5,0,0),Content=HomeChips()};
        summary.Children.Add(chips);
        var setup=UI.CaptionButton("Run quick setup",OpenQuickSetup,true);
        setup.Content=Localization.Text("Quick setup");
        UI.Named(setup,(string)setup.Content);
        setup.HorizontalAlignment=HorizontalAlignment.Left;setup.Margin=new(0,6,0,0);
        setup.Padding=new(12,5,12,5);setup.MinHeight=30;setup.Tag=new CornerRadius(15);setup.FontWeight=FontWeights.SemiBold;
        summary.Children.Add(setup);
        var glass=new Border
        {
            Child=summary,CornerRadius=new(20),Padding=new(16,8,16,8),Margin=new(16,44*Accessibility.TextScale,0,0),
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
            Background=contrast?SystemColors.WindowBrush:UI.Brush("#C0181A1F"),
            BorderBrush=contrast?SystemColors.WindowTextBrush:UI.Brush("#33FFFFFF"),BorderThickness=new(1)
        };
        scene.Children.Add(glass);
        // The mockup's sample desktop: what is playing beside the island and the weather at the right.
        Border Sample(UIElement child,double radius,Thickness padding)=>new()
        {
            Child=child,CornerRadius=new(radius),Padding=padding,IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Top,
            Background=contrast?SystemColors.WindowBrush:UI.Brush("#C0181A1F"),
            BorderBrush=contrast?SystemColors.WindowTextBrush:UI.Brush("#33FFFFFF"),BorderThickness=new(1)
        };
        var ink=contrast?SystemColors.WindowTextBrush:Brushes.White;
        var playing=Sample(PreviewMusic(ink,false),16,new(8,4,14,4));
        playing.HorizontalAlignment=HorizontalAlignment.Left;
        var weather=Sample(PreviewTile(ink),21,new(16,13,16,13));
        weather.Width=150*Accessibility.TextScale;
        weather.HorizontalAlignment=HorizontalAlignment.Right;weather.Margin=new(0,48*Accessibility.TextScale,20,0);
        if(!contrast)playing.Background=weather.Background=GlassTransparency.Apply(SurfaceMaterial.Glass,Draft,.32);
        MayFinderAppearance.Preserve(playing);MayFinderAppearance.Preserve(weather);
        scene.Children.Add(playing);scene.Children.Add(weather);
        var card=new Border{Child=scene,CornerRadius=new(18),Margin=new(0,0,0,8),BorderThickness=new(1),
            BorderBrush=contrast?SystemColors.WindowTextBrush:UI.Brush("#33FFFFFF"),
            Background=contrast?SystemColors.WindowBrush:new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill}};
        MayFinderAppearance.Preserve(card);MayFinderAppearance.Preserve(glass);
        UI.LocalizedName(card,"Welcome");

        StudioDesktop? desk=null;
        homeHeroPaint=()=>{desk?.Paint(Draft);chips.Content=HomeChips();};
        scene.SizeChanged+=(_,e)=>
        {
            if(!e.WidthChanged||e.NewSize.Width<300)return;
            scene.Clip=new RectangleGeometry(new Rect(e.NewSize),17,17);
            // Narrow windows keep only the summary card and the desktop itself.
            playing.Visibility=weather.Visibility=e.NewSize.Width>=800*Accessibility.TextScale?Visibility.Visible:Visibility.Collapsed;
            // The desktop is centred a little to the right, so its dock stays clear of the summary card.
            double shift=e.NewSize.Width>=720?150:0;
            picture.HorizontalAlignment=HorizontalAlignment.Left;picture.Width=e.NewSize.Width+shift;
            playing.Margin=new((e.NewSize.Width+shift)/2+90,9,0,0);
            if(contrast)return;
            desk=new StudioDesktop(false,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter,new Size(e.NewSize.Width+shift,e.NewSize.Height))
                {CapsuleIsland=true,SampleDock=true};
            desk.Paint(Draft);picture.Child=desk;
        };
        return card;
    }

    // Theme, accent and island shape in one glance; each opens the page that changes it.
    private FrameworkElement HomeChips()
    {
        var s=Draft;
        int index=Array.IndexOf(AppearanceTheme.Choices,s.MayFinderStyle);
        var row=new WrapPanel();
        Button Chip(string label,string value,Brush? dot=null)
        {
            var line=new StackPanel{Orientation=Orientation.Horizontal};
            if(dot!=null)line.Children.Add(new System.Windows.Shapes.Ellipse{Width=12,Height=12,Fill=dot,Margin=new(0,0,6,0),VerticalAlignment=VerticalAlignment.Center});
            var text=UI.Caption(value,12.5,Brushes.White);text.FontWeight=FontWeights.SemiBold;
            line.Children.Add(text);
            var content=new StackPanel{Children={UI.Caption(Localization.Text(label),11,UI.Brush("#B4B8C0")),line}};
            var chip=UI.CaptionButton(label,()=>Navigate("Appearance"));
            chip.Content=content;chip.Padding=new(0,2,8,2);chip.Margin=new(0,0,14,0);chip.Tag=new CornerRadius(8);
            chip.Background=Brushes.Transparent;chip.BorderThickness=new(0);chip.HorizontalContentAlignment=HorizontalAlignment.Left;
            MayFinderAppearance.Preserve(chip);
            AutomationProperties.SetName(chip,Localization.Text(label)+": "+value);
            AutomationProperties.SetAutomationId(chip,"home-chip:Appearance:"+label);
            return chip;
        }
        row.Children.Add(Chip("Theme",Localization.Text(index>=0?AppearanceTheme.Labels[index]:s.MayFinderStyle)));
        // Until an accent is picked the window itself is peach, so say that rather than the stored default.
        bool peach=ThemePalette.UsesDefault(ThemeSurface.Settings,s);
        row.Children.Add(Chip("Accent",peach?Localization.Text("Peach"):ThemePalette.Hex(ThemeSurface.Settings,s),
            Accessibility.HighContrast?SystemColors.HighlightBrush:peach?SettingsTheme.NeutralAccent:ThemePalette.AccentBrush(ThemeSurface.Settings,s)));
        row.Children.Add(Chip("Island shape",Localization.Text(s.Preset=="Mac"?"Notch":"Pill")));
        return row;
    }

    private static Brush HomeSurface()
    {
        if(Accessibility.HighContrast)return SystemColors.WindowBrush;
        var fill=new LinearGradientBrush
        {
            StartPoint=new(0,0),EndPoint=new(1,1)
        };
        fill.GradientStops.Add(new((Color)ColorConverter.ConvertFromString(MayFinderAppearance.Light?"#EDF1F4":"#4A76777A"),0));
        fill.GradientStops.Add(new((Color)ColorConverter.ConvertFromString(MayFinderAppearance.Light?"#E1E7EA":"#300E1011"),1));
        fill.Freeze();
        return fill;
    }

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
