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
    internal static readonly Size MaximumViewport=new(376,536);
    internal const double FaceSize=60;
    internal static readonly Thickness ContentMargin=new(24);
    internal static readonly (string Title,string Icon,string Feature)[] DefaultTools=
    [
        ("Workspaces","windows","tools-workspaces"),("MayBi tools","settings","tools"),("Notes","notes","notes"),
        ("Timer","timer","timer"),("Calendar","calendar","calendar"),("Clipboard","clipboard","clips"),
        ("File shelf","folder","files"),("Settings","settings","")
    ];

    internal static Size Viewport(Rect workArea,double scale)=>new(
        Math.Min(MaximumViewport.Width,Math.Max(160,workArea.Width/scale)),
        Math.Min(MaximumViewport.Height,Math.Max(160,workArea.Height/scale)));

    internal static Geometry Contour(Size size,double progress,double hover,string corner)
        =>CornerStartLayout.Contour(CornerStartLayout.Frame(size.Width,size.Height,progress,hover,corner),progress,corner);

    internal static void Color(Path skin,MayFinderAppearance.Palette palette)
    {
        skin.Fill=palette.Surface;skin.Stroke=palette.Line;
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
        RotateTransform tilt,ScaleTransform eyelid,MayFinderAppearance.Palette palette,Action thought)
    {
        var header=new Grid{Margin=new(0,0,0,20)};
        header.ColumnDefinitions.Add(new());header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var label=new StackPanel();var brand=UI.Caption("MAYBI · YOUR CORNER",10,palette.Muted);label.Children.Add(brand);
        greeting.FontWeight=FontWeights.SemiBold;greeting.Margin=new(0,7,0,5);label.Children.Add(greeting);
        mood.MaxHeight=48*Accessibility.TextScale;Accessibility.Live(mood);label.Children.Add(mood);header.Children.Add(label);

        var faceColumn=new StackPanel{Margin=new(12,0,0,0),VerticalAlignment=VerticalAlignment.Top};
        var face=UI.CaptionButton("Talk to the drop",thought);
        face.Width=50;face.Height=48;face.MinHeight=0;face.Padding=new(0);face.Margin=new(0);
        face.Background=palette.Tile;face.Tag=new CornerRadius(17);face.ToolTip=Localization.Text("Tap the face for a tiny thought");
        face.Content=Eyes(palette.Ink,tilt,eyelid);faceColumn.Children.Add(face);
        Grid.SetColumn(faceColumn,1);header.Children.Add(faceColumn);
        return(header,brand,face);
    }

    internal static (Border Surface,TextBlock Placeholder) Search(TextBox search,MayFinderAppearance.Palette palette)
    {
        var row=new DockPanel();var glyph=Icons.Create("search",16,palette.Muted);glyph.Margin=new(0,0,10,0);row.Children.Add(glyph);
        var field=new Grid();field.Children.Add(search);
        var placeholder=UI.Caption("Find apps, files and the web…",12,palette.Muted);placeholder.IsHitTestVisible=false;
        field.Children.Add(placeholder);row.Children.Add(field);
        search.FocusVisualStyle=null;search.BorderThickness=new(0);search.Background=Brushes.Transparent;
        search.Margin=new(0);search.Padding=new(0,9,0,9);search.MinWidth=0;search.Foreground=palette.Ink;
        return(new Border
        {
            Child=row,Background=palette.Tile,BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#28292C"),
            BorderThickness=new(.7),CornerRadius=new(14),Padding=new(13,0,13,0),Margin=new(0,0,0,18)
        },placeholder);
    }

    internal static (Grid Surface,UniformGrid Dock,Button Power) Footer(MayFinderAppearance.Palette palette,Action<string>? action)
    {
        var footer=new Grid{Margin=new(0,0,0,14)};
        footer.RowDefinitions.Add(new(){Height=GridLength.Auto});footer.RowDefinitions.Add(new(){Height=GridLength.Auto});
        footer.Children.Add(new Border{Height=.7,Background=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#292A2D"),Margin=new(0,0,0,10)});
        var dock=new UniformGrid{Columns=7};Grid.SetRow(dock,1);footer.Children.Add(dock);
        Add("settings","Make it yours");Add("downloads","Downloads");Add("folder","Explorer");Add("trash","Recycle Bin");
        Add("windows-settings","Windows settings");Add("nav-launch","Windows Start");
        return(footer,dock,Add("power","Power"));

        Button Add(string icon,string label)
        {
            double glyph=icon=="windows-settings"?17:icon=="settings"?14:16;
            var button=Icons.Button(icon,label,()=>action?.Invoke(icon),false,34);
            button.Content=Icons.Create(icon,glyph,palette.Ink);button.MinHeight=0;button.Padding=new((34-glyph)/2);button.Margin=new(2,0,2,0);
            button.HorizontalAlignment=HorizontalAlignment.Center;button.VerticalAlignment=VerticalAlignment.Center;button.Background=Brushes.Transparent;
            button.Tag=new CornerRadius(9);button.UseLayoutRounding=true;button.SnapsToDevicePixels=true;dock.Children.Add(button);
            return button;
        }
    }

    internal static double ToolWidth(double available)=>Math.Floor(available/(available>=260?2:1));

    internal static void DressTool(Button button,FrameworkElement icon,TextBlock name)
    {
        var row=new Grid();row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});row.ColumnDefinitions.Add(new());
        icon.Width=icon.Height=20;icon.Margin=new(0,0,9,0);row.Children.Add(icon);Grid.SetColumn(name,1);row.Children.Add(name);
        button.Content=row;button.Padding=new(11,11,9,11);button.Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#101113");
        button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    }

    internal static FrameworkElement ToolsPreview(double available,MayFinderAppearance.Palette palette)
    {
        var group=new StackPanel{Margin=new(0,0,0,18)};
        var header=UI.Caption("MayBi tools",11,palette.Muted);header.Margin=new(0,0,0,10);group.Children.Add(header);
        var items=new WrapPanel();
        foreach(var (title,glyph,_) in DefaultTools)
        {
            string caption=Localization.Text(title);
            var button=UI.Button(caption,()=>{});button.Width=ToolWidth(available)-6;button.Margin=new(0,0,6,6);button.Tag=new CornerRadius(12);
            var icon=new Grid();icon.Children.Add(glyph=="settings"?Icons.Create("settings",16,palette.Ink):StartGlyphs.Create(StartGlyphs.Kind(null,glyph),20));
            var name=UI.Text(caption,11,palette.Ink);name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;
            DressTool(button,icon,name);button.Background=palette.Tile;items.Children.Add(button);
        }
        group.Children.Add(items);return group;
    }
}
