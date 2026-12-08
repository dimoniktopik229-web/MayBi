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
    private static readonly (string Category,string Title,string Detail,string Art)[] homeTasks=
    [
        ("Appearance","Appearance","Theme, glass and shape of the island.","look"),
        ("Layout","Placement","Place the island on the screen and edge you prefer.","placement"),
        ("Visibility","Auto-hide","Free the edge when an app fills the screen.","autohide"),
        ("Content","Tools","Arrange the panels around your everyday tasks.","widgets"),
        ("Audio","Music","Cover art, lyrics and playback controls.","music"),
        ("Notifications","Notifications","Alerts, banners and quiet hours.","notices"),
        ("AI","Naby AI","Chat and voice for the original companion.","assistant"),
        ("Application","Application","Language, startup, local data and build information.","application")
    ];

    private void SettingsHome()
    {
        page.Children.Add(HomeHero());

        var tiles=new UniformGrid{Columns=2,Margin=new(-6,0,-6,0)};
        UI.LocalizedName(tiles,"Common tasks");
        foreach(var task in homeTasks)
            tiles.Children.Add(HomeTask(task.Category,task.Title,task.Detail,task.Art));
        tiles.SizeChanged+=(_,args)=>tiles.Columns=args.NewSize.Width<540*Accessibility.TextScale?1:2;
        page.Children.Add(tiles);
        HomeFeatureStatuses();
    }

    private Button HomeTask(string category,string title,string detail,string art)
    {
        var button=UI.CaptionButton(title,()=>NavigateFromSettingsNavigation(category));
        AutomationProperties.SetAutomationId(button,"home-task:"+category);
        AutomationProperties.SetHelpText(button,Localization.Text(detail));
        if(category=="AI")UI.Named(button,title);
        button.Tag=new CornerRadius(11);
        button.Margin=new(6,0,6,12);
        button.Padding=new(10);
        button.Background=HomeSurface();
        button.BorderBrush=SettingsTheme.Line;
        button.BorderThickness=new(1);
        button.MinHeight=94;
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;

        var content=new Grid();
        content.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        content.ColumnDefinitions.Add(new());
        content.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var graphic=HomeImage(HomeBitmap(art+".png"));
        graphic.Width=76;graphic.Height=70;graphic.Margin=new(0,0,12,0);
        content.Children.Add(graphic);
        var labels=HomeTileLabels(category=="AI"?title:Localization.Text(title),detail,17);
        Grid.SetColumn(labels,1);
        content.Children.Add(labels);
        var arrow=Icons.Create("chevron-right",13,SettingsTheme.Quiet);
        arrow.Margin=new(7,0,0,0);
        Grid.SetColumn(arrow,2);
        content.Children.Add(arrow);
        button.Content=content;

        content.SizeChanged+=(_,args)=>
        {
            double width=Math.Clamp(args.NewSize.Width*.19,39,76);
            graphic.Width=width;
            graphic.Height=Math.Min(70,width);
            graphic.Margin=new(0,0,width<55?7:12,0);
        };
        return button;
    }

    private Border HomeHero()
    {
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        grid.ColumnDefinitions.Add(new());
        var graphic=HomeImage(HomeBitmap("quick-setup.png"));
        graphic.Width=224;graphic.Height=145;
        graphic.Margin=new(0,0,27,0);
        grid.Children.Add(graphic);
        var copy=HomeTileLabels(Localization.Text("Quick setup"),"Choose a workflow and the tools you need.",35);
        Grid.SetColumn(copy,1);
        var setup=UI.CaptionButton("Run quick setup",OpenQuickSetup);
        setup.Content=Localization.Text("Open wizard");
        UI.Named(setup,(string)setup.Content);
        setup.HorizontalAlignment=HorizontalAlignment.Left;
        setup.Background=Accessibility.HighContrast?SystemColors.WindowBrush:SettingsTheme.Card;
        setup.Foreground=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Bone;
        setup.BorderBrush=SettingsTheme.Line;
        setup.BorderThickness=new(1);
        setup.FontWeight=FontWeights.SemiBold;
        setup.Padding=new(11,4,11,4);
        setup.MinHeight=29;
        setup.Margin=new(0,12,0,0);
        setup.Tag=new CornerRadius(6);
        MayFinderAppearance.Preserve(setup);
        copy.Children.Add(setup);
        grid.Children.Add(copy);
        grid.SizeChanged+=(_,args)=>
        {
            double width=args.NewSize.Width;
            graphic.Width=Math.Clamp(width*.21,70,240);
            graphic.Height=Math.Clamp(width*.16,76,146);
            graphic.Margin=new(0,0,Math.Clamp(width*.03,11,42),0);
            Accessibility.SetFontSize((TextBlock)copy.Children[0],Math.Clamp(width*.032,22,39));
        };

        var card=new Border
        {
            Background=HomeSurface(),BorderBrush=SettingsTheme.Line,BorderThickness=new(1),
            CornerRadius=new(11),Padding=new(18,12,18,12),Margin=new(0,0,0,12),
            MinHeight=130,Child=grid
        };
        UI.LocalizedName(card,"Quick setup");
        return card;
    }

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
        var mark=HomeImage(homeBrand.Value);
        mark.Width=width;
        mark.Height=height;
        return mark;
    }
}
