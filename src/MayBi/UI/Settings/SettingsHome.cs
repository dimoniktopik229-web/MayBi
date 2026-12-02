using System;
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
        var title=UI.Caption("Start here",32,SettingsTheme.Bone);
        title.FontFamily=SettingsTheme.Display;
        title.FontWeight=FontWeights.Bold;
        title.Margin=new(6,2,0,19);
        AutomationProperties.SetHeadingLevel(title,AutomationHeadingLevel.Level1);
        page.Children.Add(title);
        page.Children.Add(HomeHero());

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

    private Border HomeHero()
    {
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new());
        grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        grid.RowDefinitions.Add(new(){Height=GridLength.Auto});
        grid.RowDefinitions.Add(new(){Height=GridLength.Auto});

        var copy=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var heading=UI.Caption("Make MayBi yours",28,SettingsTheme.Bone);
        heading.FontFamily=SettingsTheme.Display;
        heading.FontWeight=FontWeights.Bold;
        copy.Children.Add(heading);
        var detail=UI.Caption("Choose what you want to change.",14,SettingsTheme.Quiet);
        detail.Margin=new(0,8,0,0);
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
        search.Background=Brushes.Transparent;
        search.BorderBrush=SettingsTheme.Line;
        search.BorderThickness=new(1);
        search.Tag=new CornerRadius(21);
        var actions=new WrapPanel{Margin=new(0,17,0,0),Children={setup,search}};
        copy.Children.Add(actions);
        grid.Children.Add(copy);

        var mark=CreateHomeBrandMark(224,132);
        mark.Margin=new(24,0,2,0);
        mark.VerticalAlignment=VerticalAlignment.Center;
        Grid.SetColumn(mark,1);
        grid.Children.Add(mark);
        bool? stacked=null;
        grid.SizeChanged+=(_,args)=>
        {
            bool compact=args.NewSize.Width<560*Accessibility.TextScale;
            if(compact==stacked)return;
            stacked=compact;
            Grid.SetColumn(mark,compact?0:1);
            Grid.SetRow(mark,compact?1:0);
            mark.Width=compact?123:224;
            mark.Height=compact?62:132;
            mark.Margin=compact?new(0,12,0,0):new(24,0,2,0);
            mark.HorizontalAlignment=compact?HorizontalAlignment.Left:HorizontalAlignment.Center;
            heading.FontSize=(compact?23:28)*Accessibility.TextScale;
        };

        var card=new Border
        {
            Background=HomeSurface(),BorderBrush=SettingsTheme.Line,BorderThickness=new(1),
            CornerRadius=new(17),Padding=new(24,21,24,21),Margin=new(0,0,0,18),
            MinHeight=174,Child=grid
        };
        UI.LocalizedName(card,"Welcome");
        return card;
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
