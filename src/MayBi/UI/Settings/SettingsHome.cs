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
    private static readonly (string Category,string Title,string Detail,string Icon,string Art)[] homeTasks=
    [
        ("Appearance","Appearance","Shape, color and glow of the island.","image","look"),
        ("Layout","Position and size","Screen, edge and size of the island.","screen","placement"),
        ("Visibility","Auto-hide","Free the edge when an app fills the screen.","eye","autohide"),
        ("Content","Widgets","Show the widgets you use.","layers","widgets"),
        ("Audio","Music and lyrics","Playback controls and synced lyrics.","music-outline","music"),
        ("Notifications","Notifications","Alerts and quiet hours.","bell","notices"),
        ("AI","AI assistant","Chat and voice settings.","sparkles","assistant"),
        ("Application","Application","Startup, language and updates.","nav-settings","application")
    ];

    private void SettingsHome()
    {
        page.Children.Add(HomeHero());
        page.Children.Add(HomeChips());
        page.Children.Add(HomeQuickSettings());

        var tiles=new UniformGrid{Columns=2,Margin=new(-6,0,-6,0)};
        UI.LocalizedName(tiles,"Common tasks");
        foreach(var task in homeTasks)
            tiles.Children.Add(HomeTask(task.Category,task.Title,task.Detail,task.Icon,task.Art));
        tiles.SizeChanged+=(_,args)=>tiles.Columns=args.NewSize.Width<710?1:2;
        page.Children.Add(tiles);
        HomeFeatureStatuses();
    }

    private Button HomeTask(string category,string title,string detail,string icon,string art)
    {
        var button=UI.CaptionButton(title,()=>Navigate(category));
        AutomationProperties.SetAutomationId(button,"home-task:"+category);
        AutomationProperties.SetHelpText(button,Localization.Text(detail));
        button.Tag=new CornerRadius(16);
        button.Margin=new(6,0,6,12);
        button.Padding=new(16);
        button.Background=HomeSurface();
        button.BorderBrush=SettingsTheme.Line;
        button.BorderThickness=new(1);
        button.MinHeight=154;
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;

        var content=new Grid();
        content.ColumnDefinitions.Add(new(){Width=new GridLength(1.03,GridUnitType.Star)});
        content.ColumnDefinitions.Add(new(){Width=new GridLength(.97,GridUnitType.Star)});
        content.RowDefinitions.Add(new(){Height=GridLength.Auto});
        content.RowDefinitions.Add(new(){Height=GridLength.Auto});

        var copy=new DockPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,14,0)};
        var glyph=Icons.Create(icon,22,HomeAccentInk());
        glyph.VerticalAlignment=VerticalAlignment.Top;
        glyph.Margin=new(0,1,12,0);
        DockPanel.SetDock(glyph,Dock.Left);
        copy.Children.Add(glyph);
        var lines=new StackPanel();
        var heading=UI.Caption(title,17,SettingsTheme.Bone);
        heading.FontFamily=SettingsTheme.Display;
        heading.FontWeight=FontWeights.Bold;
        lines.Children.Add(heading);
        var description=UI.Caption(detail,12,SettingsTheme.Quiet);
        description.Margin=new(0,5,0,0);
        lines.Children.Add(description);
        copy.Children.Add(lines);
        content.Children.Add(copy);

        var graphic=SettingsIllustrations.Rounded(HomeImage(HomeBitmap(art+".png")),11);
        graphic.HorizontalAlignment=HorizontalAlignment.Stretch;
        graphic.VerticalAlignment=VerticalAlignment.Center;
        graphic.Height=116;
        graphic.IsHitTestVisible=false;
        Grid.SetColumn(graphic,1);
        content.Children.Add(graphic);
        button.Content=content;

        bool? stacked=null;
        content.SizeChanged+=(_,args)=>
        {
            bool compact=args.NewSize.Width<294*Accessibility.TextScale;
            if(compact==stacked)return;
            stacked=compact;
            Grid.SetColumn(graphic,compact?0:1);
            Grid.SetColumnSpan(graphic,compact?2:1);
            Grid.SetColumnSpan(copy,compact?2:1);
            Grid.SetRow(graphic,compact?1:0);
            copy.Margin=compact?new(0):new(0,0,14,0);
            graphic.Margin=compact?new(0,10,0,0):new(0);
            graphic.Height=compact?86:116;
        };
        return button;
    }

    // WPF has no letter-spacing, so wide-tracked uppercase titles (the look of the
    // reference) are built from hair spaces. The plain text stays in the automation name.
    internal static string SpacedTitle(string text)
    {
        var words=(text??"").ToUpper(System.Globalization.CultureInfo.CurrentUICulture).Split(' ',StringSplitOptions.RemoveEmptyEntries);
        return string.Join("   ",words.Select(word=>string.Join("\u200A\u200A",word.Select(c=>c.ToString()))));
    }

    private TextBlock HomeLabel(string text)
    {
        var label=UI.Caption(SpacedTitle(Localization.Text(text)),11,SettingsTheme.Quiet);
        label.FontFamily=SettingsTheme.Display;label.FontWeight=FontWeights.Bold;label.Margin=new(2,4,0,10);
        AutomationProperties.SetName(label,Localization.Text(text));
        return label;
    }

    // The home card shows the person's own desktop wallpaper under the greeting, so the
    // first screen already looks like their setup.
    private Border HomeHero()
    {
        var copy=new StackPanel{VerticalAlignment=VerticalAlignment.Bottom};
        var heading=UI.Caption(SpacedTitle(Localization.Text("Make MayBi yours")),26,Brushes.White);
        heading.FontFamily=SettingsTheme.Display;heading.FontWeight=FontWeights.Medium;heading.TextWrapping=TextWrapping.Wrap;
        AutomationProperties.SetName(heading,Localization.Text("Make MayBi yours"));
        AutomationProperties.SetHeadingLevel(heading,AutomationHeadingLevel.Level1);
        copy.Children.Add(heading);
        var detail=UI.Caption("Choose what you want to change.",14,UI.Brush("#E6E6EE"));
        detail.Margin=new(0,10,0,0);
        copy.Children.Add(detail);
        var setup=UI.CaptionButton("Run quick setup",app.ShowWelcome,true);
        setup.Content=Localization.Text("Quick setup");
        UI.Named(setup,(string)setup.Content);
        setup.Background=Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.Lime;
        setup.Foreground=Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.LimeInk;
        setup.Padding=new(18,9,18,9);
        setup.Tag=new CornerRadius(21);
        MayFinderAppearance.Preserve(setup);
        var search=UI.CaptionButton("Search settings",()=>settingsSearch?.Focus());
        search.Content=Localization.Text("Find settings");
        UI.Named(search,(string)search.Content);
        search.Padding=new(16,9,16,9);
        search.Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#33FFFFFF");
        search.Foreground=Brushes.White;
        search.BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#55FFFFFF");
        search.BorderThickness=new(1);
        search.Tag=new CornerRadius(21);
        MayFinderAppearance.Preserve(search);
        copy.Children.Add(new WrapPanel{Margin=new(0,18,0,0),Children={setup,search}});

        bool contrast=Accessibility.HighContrast;
        var tint=WallpaperTint.Current;
        var shade=new LinearGradientBrush(
            [new GradientStop(Color.FromArgb(0x30,tint.R,tint.G,tint.B),0),new GradientStop(Color.FromArgb(0xC8,0x10,0x0E,0x1C),1)],90);
        shade.Freeze();
        var photo=new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Center};
        photo.Freeze();
        var overlay=new Border{CornerRadius=new(20),Background=contrast?SystemColors.WindowBrush:shade,Padding=new(28,24,28,24),Child=copy,MinHeight=210};
        var card=new Border
        {
            Background=contrast?SystemColors.WindowBrush:photo,BorderBrush=contrast?SystemColors.WindowTextBrush:UI.Brush("#33FFFFFF"),
            BorderThickness=new(1),CornerRadius=new(20),Margin=new(0,0,0,16),Child=overlay
        };
        MayFinderAppearance.Preserve(card);MayFinderAppearance.Preserve(overlay);
        UI.LocalizedName(card,"Welcome");
        return card;
    }

    // One-glance summary of the current look; every chip opens the page that changes it.
    private FrameworkElement HomeChips()
    {
        var s=Draft;
        string StyleLabel()
        {
            int index=Array.IndexOf(AppearanceTheme.Choices,s.MayFinderStyle);
            return Localization.Text(index>=0?AppearanceTheme.Labels[index]:s.MayFinderStyle);
        }
        var row=new WrapPanel{Margin=new(0,0,0,18)};
        Button Chip(string label,string value,string category,Brush? dot=null)
        {
            var content=new StackPanel{Orientation=Orientation.Horizontal};
            if(dot!=null)content.Children.Add(new System.Windows.Shapes.Ellipse{Width=10,Height=10,Fill=dot,Margin=new(0,0,7,0),VerticalAlignment=VerticalAlignment.Center});
            content.Children.Add(UI.Caption(Localization.Text(label),12,SettingsTheme.Quiet));
            var text=UI.Caption(value,12,SettingsTheme.Bone);text.FontWeight=FontWeights.SemiBold;text.Margin=new(7,0,0,0);
            content.Children.Add(text);
            var chip=UI.CaptionButton(label,()=>Navigate(category));
            chip.Content=content;chip.Padding=new(13,7,13,7);chip.Margin=new(0,0,8,8);chip.Tag=new CornerRadius(12);
            chip.Background=HomeSurface();chip.BorderBrush=SettingsTheme.Line;chip.BorderThickness=new(1);
            AutomationProperties.SetName(chip,Localization.Text(label)+": "+value);
            AutomationProperties.SetAutomationId(chip,"home-chip:"+category+":"+label);
            return chip;
        }
        row.Children.Add(Chip("Theme",StyleLabel(),"Appearance"));
        if(s.MayFinderStyle=="Glass")
        {
            int palette=Array.IndexOf(GlassPalettes,s.GlassPalette);
            row.Children.Add(Chip("Glass color palette",Localization.Text(palette>=0?GlassPaletteLabels[palette]:s.GlassPalette),"Appearance"));
        }
        row.Children.Add(Chip("Interface accent",s.UiAccent.ToUpperInvariant(),"Appearance",Accessibility.HighContrast?SystemColors.HighlightBrush:new SolidColorBrush(SettingsTheme.AccentColor(s.UiAccent))));
        row.Children.Add(Chip("Island shape",Localization.Text(s.Preset=="Mac"?"Notch":"Pill"),"Appearance"));
        return row;
    }

    // Switches people reach for most often, available without opening a page.
    private FrameworkElement HomeQuickSettings()
    {
        var s=Draft;
        var host=new StackPanel{Margin=new(0,0,0,6)};
        host.Children.Add(HomeLabel("Quick settings"));
        var grid=new UniformGrid{Columns=3,Margin=new(-4,0,-4,10)};
        void Add(CheckBox box)
        {
            var card=new Border{Margin=new(4,0,4,8),Padding=new(14,6,14,6),CornerRadius=new(14),Background=HomeSurface(),BorderBrush=SettingsTheme.Line,BorderThickness=new(1),Child=box};
            grid.Children.Add(card);
        }
        Add(Check("Reduce motion",s.ReduceMotion,v=>s.ReduceMotion=v));
        Add(Check("Always tucked",s.AlwaysTucked,v=>s.AlwaysTucked=v));
        Add(Check("Show synced lyrics in the media panel",s.LyricsEnabled,v=>s.LyricsEnabled=v));
        grid.SizeChanged+=(_,args)=>grid.Columns=args.NewSize.Width<640?1:3;
        host.Children.Add(grid);
        host.Children.Add(HomeLabel("Common tasks"));
        return host;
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

    private static Brush HomeAccentInk()=>Accessibility.HighContrast?SystemColors.WindowTextBrush:
        MayFinderAppearance.Light?UI.Brush("#3D5E1F"):SettingsTheme.Lime;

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
        var mark=HomeImage(homeBrand.Value);
        mark.Width=width;
        mark.Height=height;
        return mark;
    }
}
