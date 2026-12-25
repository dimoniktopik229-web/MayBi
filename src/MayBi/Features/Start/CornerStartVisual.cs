using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

internal static class CornerStartVisual
{
    internal static readonly Size MaximumViewport=new(560,612);
    internal const double FaceSize=60;
    // The open pane floats this far from the screen edges; the rail takes RailWidth of it.
    internal const double PaneGap=14,RailWidth=54,Side=20;
    // The width left for a card's contents.
    internal static double CardWidth(double viewportWidth,double side=Side)=>Math.Max(64,viewportWidth-RailWidth-2*side-2*StartCards.Inset);
    internal const double BackdropBlur=.35;
    internal static readonly Thickness ContentMargin=new(0);
    private static readonly Brush graphite=Freeze(new LinearGradientBrush(new GradientStopCollection
    {
        new(System.Windows.Media.Color.FromArgb(205,74,75,75),0),new(System.Windows.Media.Color.FromArgb(215,37,39,41),.42),new(System.Windows.Media.Color.FromArgb(224,27,29,31),1)
    },new Point(0,0),new Point(.8,1)));
    private static readonly Brush graphiteLine=Freeze(new SolidColorBrush(System.Windows.Media.Color.FromArgb(85,255,255,255)));
    private static readonly Brush recentGraphite=Freeze(new LinearGradientBrush(UI.Brush("#B3484B4D").Color,UI.Brush("#B33A3D3F").Color,90));
    internal static Brush RecentTile(MayFinderAppearance.Palette palette,Settings? settings=null)=>Accessibility.HighContrast?SystemColors.WindowBrush:palette.Light?
        new LinearGradientBrush(UI.Brush("#EDF0F4").Color,UI.Brush("#DDE2E7").Color,90):Glass(palette,settings)?GlassTransparency.Apply(recentGraphite,settings):recentGraphite;
    private static Brush Freeze(Brush brush){brush.Freeze();return brush;}
    private static bool Glass(MayFinderAppearance.Palette palette,Settings? settings)=>palette.Style=="Glass"&&!Accessibility.HighContrast&&!MonitoringPolicy.SimplifyEffects(settings??App.Current?.Settings??new Settings());
    internal static Brush Line(MayFinderAppearance.Palette palette,Settings? settings=null)=>Glass(palette,settings)?GlassTransparency.Apply(graphiteLine,settings):palette.Line;
    // The plain look of "Start appearance": no desktop and no glass behind the menu.
    private static readonly Brush solidDark=Freeze(new SolidColorBrush(UI.Brush("#17191C").Color)),solidLight=Freeze(new SolidColorBrush(UI.Brush("#F1F4F7").Color));
    internal static Brush Surface(MayFinderAppearance.Palette palette,Settings? settings=null)=>
        (settings??App.Current?.Settings) is {StartBackgroundSolid:true}&&!Accessibility.HighContrast?palette.Light?solidLight:solidDark:Glass(palette,settings)?GlassTransparency.Apply(graphite,settings):palette.Surface;
    internal static void PhoneSurface(SurfaceBorder surface,MayFinderAppearance.Palette palette,Settings? settings=null)
    {
        // The paired phone has the same graphite paint and single inset edge as
        // Start. Shared bright lens reflections would wash out this material.
        surface.Background=Surface(palette,settings);surface.BorderBrush=Line(palette,settings);
        surface.Reflections=false;surface.InsideStroke=true;
        surface.UseLayoutRounding=true;surface.SnapsToDevicePixels=true;
        TextOptions.SetTextFormattingMode(surface,TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(surface,TextRenderingMode.Grayscale);
        surface.InvalidateVisual();
    }
    internal static readonly (string Title,string Icon,string Feature)[] DefaultTools=
    [
        ("Workspaces","windows","tools-workspaces"),("MayBi tools","settings","tools"),("Notes","notes","notes"),
        ("Timer","timer","timer"),("Calendar","calendar","calendar"),("Clipboard","clipboard","clips"),
        ("File shelf","folder","files"),("Settings","settings","")
    ];

    // MaximumViewport is the standard size; a dragged size replaces it.
    // It holds one row of readings; further rows make it taller, so the card is never cut.
    internal static Size Preferred(Settings s)=>new(
        s.StartMenuWidth>0?s.StartMenuWidth:MaximumViewport.Width,
        s.StartMenuHeight>0?s.StartMenuHeight:MaximumViewport.Height+CornerStartLayout.Extra(s));
    internal static Size Viewport(Rect workArea,double scale,Settings? settings=null)
    {
        var want=settings==null?MaximumViewport:Preferred(settings);
        return new(Math.Min(want.Width,Math.Max(160,workArea.Width/scale)),Math.Min(want.Height,Math.Max(160,workArea.Height/scale)));
    }

    internal static Geometry Contour(Size size,double progress,double hover,string corner)
        =>CornerStartLayout.Contour(CornerStartLayout.Frame(size.Width,size.Height,progress,hover,corner),progress,corner);

    internal static void Color(Path skin,MayFinderAppearance.Palette palette,Settings? settings=null)
    {
        // Start has its own approved graphite glass. Apply the shared density
        // and tint policy to that paint, keeping the user's global choices.
        skin.Fill=Surface(palette,settings);skin.Stroke=Line(palette,settings);skin.StrokeThickness=1;
    }

    internal static StackPanel Eyes(Brush ink,RotateTransform tilt,ScaleTransform right,ScaleTransform? left=null)
    {
        var eyes=new StackPanel
        {
            Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            RenderTransform=tilt,RenderTransformOrigin=new(.5,.5)
        };
        for(int i=0;i<2;i++)eyes.Children.Add(new Border
        {
            Width=5,Height=13,CornerRadius=new(3),Margin=new(3,0,3,0),Background=ink,
            RenderTransform=i==1?right:left is null?Transform.Identity:left,RenderTransformOrigin=new(.5,.5)
        });
        return eyes;
    }

    internal static void PlaceFace(Grid face,TranslateTransform slide,string corner,double progress,double hover)
    {
        bool left=CornerStartLayout.Left(corner),top=CornerStartLayout.Top(corner);
        face.HorizontalAlignment=left?HorizontalAlignment.Left:HorizontalAlignment.Right;
        face.VerticalAlignment=top?VerticalAlignment.Top:VerticalAlignment.Bottom;
        face.Opacity=1-Math.Min(1,progress*5);slide.X=(left?3:-3)*hover;slide.Y=(top?3:-3)*hover;
    }

    internal static (Grid Header,TextBlock Brand,Button Face) Header(TextBlock greeting,TextBlock mood,
        RotateTransform tilt,ScaleTransform eyelid,MayFinderAppearance.Palette palette,Action thought,Action<string>? action=null,Action<Button>? powerAnchor=null,Action<Button>? pinAnchor=null)
    {
        var header=new Grid();
        var bar=new DockPanel{LastChildFill=true};
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Top,Margin=new(0,-2,-6,0)};DockPanel.SetDock(buttons,Dock.Right);bar.Children.Add(buttons);
        foreach(var item in new[]{("pin","Pin Start"),("settings","Settings"),("power","Power"),("close","Collapse Start")})
        {
            var button=StartLineIcons.Button(item.Item1,item.Item2,()=>action?.Invoke(item.Item1),palette,30);
            button.Content=StartLineIcons.Create(item.Item1,18,StartCards.Muted(palette));button.Margin=new(2,0,2,0);button.Tag=new CornerRadius(9);buttons.Children.Add(button);
            // A click elsewhere closes Start, so the cross is needed only while it is kept open.
            if(item.Item1=="close")button.Visibility=Visibility.Collapsed;
            if(item.Item1=="power")powerAnchor?.Invoke(button);if(item.Item1=="pin")pinAnchor?.Invoke(button);
        }
        // The greeting itself is the face: pressing it asks the drop for a thought.
        greeting.FontWeight=FontWeights.Bold;greeting.Margin=new(0);greeting.FontSize=24;greeting.Foreground=palette.Ink;
        mood.FontSize=14;mood.Margin=new(0,3,0,0);mood.Foreground=StartCards.Muted(palette);mood.MaxWidth=320;mood.MaxHeight=38*Accessibility.TextScale;Accessibility.Live(mood);
        var words=new StackPanel{RenderTransform=tilt,Children={greeting,mood}};
        var face=StartLineIcons.Button("brand","Talk to the drop",thought,palette,28);
        face.Content=words;face.Width=face.Height=double.NaN;face.MinWidth=face.MinHeight=0;face.Padding=new(0);face.Margin=new(0);
        face.Background=Brushes.Transparent;face.BorderThickness=new(0);face.HorizontalAlignment=HorizontalAlignment.Left;face.HorizontalContentAlignment=HorizontalAlignment.Left;
        bar.Children.Add(face);header.Children.Add(bar);MayFinderAppearance.Preserve(header);
        return(header,greeting,face);
    }

    internal static void DressHeader(FrameworkElement header,TextBlock greeting,TextBlock mood,MayFinderAppearance.Palette palette)
    {
        greeting.Foreground=palette.Ink;mood.Foreground=StartCards.Muted(palette);
        Visit(header);
        void Visit(DependencyObject item)
        {
            if(item is Border {Tag:"StartLineIcon"} icon)icon.Background=StartCards.Muted(palette);
            foreach(var child in LogicalTreeHelper.GetChildren(item))if(child is DependencyObject next)Visit(next);
        }
    }

    internal static (Border Surface,TextBlock Placeholder) Search(TextBox search,MayFinderAppearance.Palette palette)
    {
        var row=new DockPanel{VerticalAlignment=VerticalAlignment.Center};var glyph=StartLineIcons.Create("search",19,palette.Ink);glyph.Margin=new(0,0,11,0);glyph.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(glyph);
        var field=new Grid();field.Children.Add(search);
        var placeholder=StartCards.Text(Localization.Text("Apps, files, the web"),16,StartCards.Muted(palette),FontWeights.Normal);placeholder.IsHitTestVisible=false;placeholder.Margin=new(2,0,0,0);
        field.Children.Add(placeholder);row.Children.Add(field);
        search.FocusVisualStyle=null;search.BorderThickness=new(0);search.Background=Brushes.Transparent;search.FontSize=16;
        search.VerticalContentAlignment=VerticalAlignment.Center;search.VerticalAlignment=VerticalAlignment.Center;
        search.Margin=new(0);search.Padding=new(0,4,0,4);search.MinWidth=search.MinHeight=0;search.Foreground=palette.Ink;
        var pill=new Border{Child=row,Height=46,CornerRadius=new(23),Padding=new(18,0,18,0),BorderThickness=new(1.5)};
        StartCards.TextElementFont(pill);DressSearch(pill,search,palette);return(pill,placeholder);
    }
    // The pill carries the one accent outline of Start; the shared theme pass would repaint it.
    internal static void DressSearch(Border pill,TextBox search,MayFinderAppearance.Palette palette)
    {
        pill.Background=StartCards.Chip(palette);pill.BorderBrush=StartCards.Accent();pill.BorderThickness=new(Accessibility.HighContrast?2:1.5);
        search.CaretBrush=StartCards.AccentInk(palette);search.Foreground=palette.Ink;MayFinderAppearance.Preserve(pill);
        foreach(var text in Texts(pill))text.Foreground=StartCards.Muted(palette);
        static IEnumerable<TextBlock> Texts(DependencyObject parent)
        {
            foreach(var child in LogicalTreeHelper.GetChildren(parent))
                if(child is TextBlock text)yield return text;
                else if(child is DependencyObject next and not TextBox)foreach(var inner in Texts(next))yield return inner;
        }
    }

    internal static (Grid Surface,UniformGrid Dock,Button Power) Footer(MayFinderAppearance.Palette palette,Action<string>? action,Settings settings)
    {
        var footer=new Grid{Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(palette.Light?"#0D1B2430":"#2B000000")};MayFinderAppearance.Preserve(footer);
        var dock=new UniformGrid{Columns=1,Rows=7,Margin=new(9,18,9,10),VerticalAlignment=VerticalAlignment.Top};footer.Children.Add(dock);
        Add("home","Start home");Add("grid","Library");Add("folder","Documents");Add("recent","Recent");
        Add("star","Pinned apps");Add("download","Downloads");
        var trash=Add("trash","Recycle Bin");SelectRail(dock,false,palette,settings);return(footer,dock,trash);
        Button Add(string icon,string label)
        {
            var button=StartLineIcons.Button(icon,label,()=>action?.Invoke(icon),palette,36);
            button.Margin=new(0,0,0,8);button.Tag=new CornerRadius(12);button.HorizontalAlignment=HorizontalAlignment.Center;dock.Children.Add(button);return button;
        }
    }

    internal static void SelectRail(UniformGrid dock,bool favorites,MayFinderAppearance.Palette palette,Settings settings)
    {
        foreach(var child in dock.Children)
        {
            if(child is not Button button)continue;
            bool selected=UI.Identity(button)==(favorites?"Pinned apps":"Start home");
            button.Background=selected?Accessibility.HighContrast?SystemColors.HighlightBrush:StartCards.Raised(palette):Brushes.Transparent;
            button.BorderThickness=new(0);
            if(button.Content is Border {Tag:"StartLineIcon"} icon)icon.Background=!selected?StartCards.Muted(palette):Accessibility.HighContrast?SystemColors.HighlightTextBrush:StartCards.AccentInk(palette,settings);
        }
    }

    internal static void Layout(Grid body,FrameworkElement header,FrameworkElement search,FrameworkElement rail,FrameworkElement list,double side=Side)
    {
        StartCards.TextElementFont(body);
        if(body.ColumnDefinitions.Count==0){body.ColumnDefinitions.Add(new(){Width=new(RailWidth)});body.ColumnDefinitions.Add(new());}
        for(int i=0;i<4;i++)body.RowDefinitions[i].Height=i==3?new GridLength(1,GridUnitType.Star):GridLength.Auto;
        Grid.SetColumn(header,1);Grid.SetRow(header,0);header.Margin=new(side,side,side,0);
        Grid.SetColumn(search,1);Grid.SetRow(search,1);search.Margin=new(side,14,side,0);
        Grid.SetColumn(rail,0);Grid.SetRow(rail,0);Grid.SetRowSpan(rail,4);rail.Margin=new(0);
        Grid.SetColumn(list,1);Grid.SetRow(list,3);list.Margin=new(side,0,side,18);
    }

    internal static double ToolWidth(double available)=>Math.Floor(available/(available>=300?3:available>=180?2:1));

    internal static void DressTool(Button button,FrameworkElement icon,TextBlock name)
    {
        var row=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
        icon.Width=icon.Height=25;icon.Margin=new(0,0,0,3);row.Children.Add(icon);
        name.TextWrapping=TextWrapping.Wrap;name.TextTrimming=TextTrimming.None;name.TextAlignment=TextAlignment.Center;name.LineHeight=13;row.Children.Add(name);
        button.Content=row;button.Padding=new(3,6,3,6);button.MinHeight=54;
        button.Background=Accessibility.HighContrast?SystemColors.WindowBrush:MayFinderAppearance.Tile;
        button.BorderBrush=MayFinderAppearance.Line;button.BorderThickness=new(.7);button.Tag=new CornerRadius(11);
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    }

    internal static FrameworkElement ToolsPreview(double available,MayFinderAppearance.Palette palette)
    {
        var group=new StackPanel{Margin=new(0,0,0,12)};
        var header=UI.Caption("MayBi tools",11,palette.Muted);header.Margin=new(0,0,0,5);group.Children.Add(header);
        var items=new WrapPanel();
        foreach(var (title,glyph,_) in DefaultTools[..6])
        {
            string caption=Localization.Text(title);
            var button=UI.Button(caption,()=>{});button.Width=ToolWidth(available)-6;button.Margin=new(0,0,6,6);
            var icon=new Grid();icon.Children.Add(StartLineIcons.Create(title=="MayBi tools"?"grid":StartLineIcons.Tool(glyph),25,palette.Ink));
            var name=UI.Text(caption,11,palette.Ink);DressTool(button,icon,name);button.Background=palette.Tile;items.Children.Add(button);
        }
        group.Children.Add(items);return group;
    }
}
