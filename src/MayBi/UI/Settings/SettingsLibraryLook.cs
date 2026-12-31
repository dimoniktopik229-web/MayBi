using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace MayBi;

// Library look in MayDock settings: theme tiles with a small picture of each
// theme, and one row per category with its own colour and icon.
public sealed partial class SettingsWindow
{
    private void LibraryThemeTiles(StackPanel library,Settings s)
    {
        var tiles=new UniformGrid{Columns=MayDockLibraryThemes.All.Length,Margin=new(5,2,5,4)};
        AutomationProperties.SetAutomationId(tiles,"library-theme-tiles");
        void Paint()
        {
            tiles.Children.Clear();
            foreach(var theme in MayDockLibraryThemes.All)
            {
                bool on=s.MayDockLibraryTheme==theme.Id;
                var label=UI.Caption(theme.Caption,11.5,SettingsTheme.Bone);label.HorizontalAlignment=HorizontalAlignment.Center;label.Margin=new(0,7,0,0);
                label.TextTrimming=TextTrimming.CharacterEllipsis;label.TextWrapping=TextWrapping.NoWrap;
                var button=new Button
                {
                    Content=new StackPanel{Children={LibraryThemePicture(theme),label}},Padding=new(7),Margin=new(0,0,8,0),Cursor=Cursors.Hand,
                    HorizontalContentAlignment=HorizontalAlignment.Stretch,Background=SettingsTheme.Card,BorderBrush=on?SettingsTheme.Lime:SettingsTheme.Line,
                    BorderThickness=new(on?2:1),Tag=new CornerRadius(14),ToolTip=Localization.Text(theme.Note)
                };
                MayFinderAppearance.Preserve(button);
                AutomationProperties.SetName(button,Localization.Text(theme.Caption));
                AutomationProperties.SetItemStatus(button,on?Localization.Text("Selected"):"");
                button.Click+=(_,_)=>{MayDockLibraryThemes.Apply(s,theme.Id);Save();OpenCategory("MayDock");};
                tiles.Children.Add(button);
            }
        }
        Paint();
        library.Children.Add(tiles);
    }

    // A tiny library: wallpaper, dimming and four icons in the theme's shape.
    private static FrameworkElement LibraryThemePicture(MayDockLibraryThemes.Theme theme)
    {
        Brush wallpaper=new LinearGradientBrush(Color.FromRgb(0x4B,0x6C,0x9A),Color.FromRgb(0x2A,0x2F,0x45),45);
        var picture=new Grid{Height=56,ClipToBounds=true};
        picture.Children.Add(new Border{CornerRadius=new(9),Background=wallpaper});
        if(theme.Dim>0)picture.Children.Add(new Border{CornerRadius=new(9),Background=new SolidColorBrush(Color.FromArgb((byte)Math.Round(theme.Dim*2.55),0,0,0))});
        if(theme.Blur>0)picture.Children.Add(new Border{CornerRadius=new(9),Background=new SolidColorBrush(Color.FromArgb(46,255,255,255))});
        var icons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        string[] colors=["#5B8CFF","#4ADE80","#FB923C","#F472B6"];
        foreach(var hex in colors)
        {
            var color=UI.Brush(hex).Color;
            double radius=theme.Shape switch{"Circle"=>8,"Original"=>3,_=>5};
            var icon=new Border{Width=16,Height=16,CornerRadius=new(radius),Background=new SolidColorBrush(color),Margin=new(3,0,3,0)};
            if(theme.Shadow>0)icon.Effect=new DropShadowEffect{Color=theme.Id=="Neon"?color:Colors.Black,BlurRadius=theme.Shadow/8.0,ShadowDepth=theme.Id=="Neon"?0:1.5,Opacity=theme.Id=="Neon"?.95:.45};
            icons.Children.Add(icon);
        }
        picture.Children.Add(icons);
        return picture;
    }

    private void LibraryCategoryLooks(StackPanel library,Settings s)
    {
        foreach(string category in MayDockCategorization.Categories)library.Children.Add(LibraryCategoryRow(s,category));
        var reset=DockAction("Reset all category colours and icons",()=>{MayDockLibraryCategoryLook.Reset(s);Save();OpenCategory("MayDock");});
        var words=UI.Caption("Reset all category colours and icons",12,SettingsTheme.Bone);words.Margin=new(8,0,0,0);
        reset.Content=UI.Row(Icons.Create("reset",17,SettingsTheme.Bone),words);reset.Padding=new(9,7,9,7);reset.FontWeight=FontWeights.Normal;reset.HorizontalContentAlignment=HorizontalAlignment.Left;
        reset.Margin=new(5,2,5,4);reset.IsEnabled=s.MayDockLibraryCategoryColors.Count+s.MayDockLibraryCategoryIcons.Count>0;
        library.Children.Add(reset);
    }

    private Border LibraryCategoryRow(Settings s,string category)
    {
        var mark=new Border{Width=34,Height=34,CornerRadius=new(11),BorderThickness=new(1),VerticalAlignment=VerticalAlignment.Top,Margin=new(0,1,12,0)};
        var swatches=new WrapPanel{Margin=new(0,6,0,0)};
        var icons=new ComboBox{MinWidth=150,VerticalAlignment=VerticalAlignment.Top,Margin=new(10,0,0,0)};
        AutomationProperties.SetName(icons,Localization.Text(category)+" · "+Localization.Text("Category icon"));
        foreach(var (glyph,caption) in MayDockLibraryCategoryLook.Glyphs)
        {
            var text=UI.Caption(caption,12,SettingsTheme.Bone);text.Margin=new(8,0,0,0);
            icons.Items.Add(new ComboBoxItem{Tag=glyph,Content=UI.Row(Icons.Create(glyph,15,SettingsTheme.Bone),text)});
        }
        var name=UI.Caption(category,13,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;
        var middle=new StackPanel{Children={name,swatches}};
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});grid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        grid.Children.Add(mark);Grid.SetColumn(middle,1);grid.Children.Add(middle);Grid.SetColumn(icons,2);grid.Children.Add(icons);
        var card=new Border{Background=SettingsTheme.CardRaised,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1),CornerRadius=new(12),Margin=new(5,0,5,6),Padding=new(12,10,12,6),Child=grid};
        AutomationProperties.SetAutomationId(card,"library-category-"+category);
        bool painting=false;
        void Paint()
        {
            painting=true;
            var tint=MayDockLibraryCategoryLook.Tint(s,category);
            string glyph=MayDockLibraryCategoryLook.Glyph(s,category);
            mark.Background=tint is {} plate?new SolidColorBrush(MayDockLibraryCategoryLook.WithAlpha(plate,.22)):SettingsTheme.Card;
            mark.BorderBrush=tint is {} edge?new SolidColorBrush(MayDockLibraryCategoryLook.WithAlpha(edge,.6)):SettingsTheme.Line;
            mark.Child=new Border{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
                Child=Icons.Create(glyph,18,tint is {} ink?new SolidColorBrush(ink):SettingsTheme.Bone)};
            string? current=s.MayDockLibraryCategoryColors.TryGetValue(category,out var hex)?hex:null;
            swatches.Children.Clear();
            swatches.Children.Add(NoColourSwatch(current==null,()=>Change(()=>MayDockLibraryCategoryLook.SetColor(s,category,null))));
            foreach(var (value,caption) in MayDockLibraryCategoryLook.Palette)
            {
                var swatch=Swatch(value,value.Equals(current,StringComparison.OrdinalIgnoreCase),()=>Change(()=>MayDockLibraryCategoryLook.SetColor(s,category,value)),22);
                swatch.Margin=new(0,0,7,6);swatch.ToolTip=Localization.Text(caption);AutomationProperties.SetName(swatch,Localization.Text(caption));
                swatches.Children.Add(swatch);
            }
            icons.SelectedItem=icons.Items.Cast<ComboBoxItem>().FirstOrDefault(i=>(string)i.Tag==glyph);
            painting=false;
        }
        void Change(Action change){change();Save();Paint();}
        icons.SelectionChanged+=(_,_)=>{if(!painting&&icons.SelectedItem is ComboBoxItem item)Change(()=>MayDockLibraryCategoryLook.SetGlyph(s,category,(string)item.Tag));};
        Paint();
        return card;
    }

    private static Button NoColourSwatch(bool selected,Action choose)
    {
        var mark=new Grid{Width=10,Height=10};
        mark.Children.Add(new System.Windows.Shapes.Line{X1=1,Y1=9,X2=9,Y2=1,Stroke=SettingsTheme.Quiet,StrokeThickness=1.2});
        var button=new Button
        {
            Width=22,Height=22,MinWidth=0,MinHeight=0,Padding=new(0),Margin=new(0,0,7,6),Cursor=Cursors.Hand,Background=Brushes.Transparent,Content=mark,
            BorderBrush=selected?SettingsTheme.Bone:SettingsTheme.Line,BorderThickness=new(selected?2.5:1),Tag=new CornerRadius(11),ToolTip=Localization.Text("No colour")
        };
        MayFinderAppearance.Preserve(button);
        AutomationProperties.SetName(button,Localization.Text("No colour"));
        AutomationProperties.SetItemStatus(button,selected?Localization.Text("Selected"):"");
        button.Click+=(_,_)=>choose();
        return button;
    }
}
