using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// Category colour and icon: the rounded mark beside each category name, and
// the right-click menu that changes it without leaving the library.
internal sealed partial class MayDockLibraryWindow
{
    internal static FrameworkElement CategoryMark(Settings s,string? category,double size)
    {
        string glyph=MayDockLibraryCategoryLook.Glyph(s,category);
        var tint=Accessibility.HighContrast?null:MayDockLibraryCategoryLook.Tint(s,category);
        Brush plate=tint is {} color
            ?GlassTransparency.Apply(new SolidColorBrush(MayDockLibraryCategoryLook.WithAlpha(color,.24)),minimumAlpha:.3)
            :Accessibility.HighContrast?Brushes.Transparent:GlassTransparency.Apply(UI.Brush("#1CFFFFFF"),minimumAlpha:.3);
        Brush edge=tint is {} line
            ?GlassTransparency.Apply(new SolidColorBrush(MayDockLibraryCategoryLook.WithAlpha(line,.5)),minimumAlpha:.3)
            :Accessibility.HighContrast?SystemColors.WindowTextBrush:GlassTransparency.Apply(UI.Brush("#24FFFFFF"),minimumAlpha:.3);
        Brush ink=tint is {} glyphColor?new SolidColorBrush(MayDockLibraryCategoryLook.Readable(glyphColor)):Muted;
        return new Border
        {
            Width=size,Height=size,CornerRadius=new(size*.32),Background=plate,BorderBrush=edge,BorderThickness=new(.8),
            VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false,
            Child=new Border{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Child=Icons.Create(glyph,size*.58,ink)}
        };
    }
    private FrameworkElement CategoryMark(string? category,double size)=>CategoryMark(app.Settings,category,size);

    // List view: the category as a small mark and name, tinted when it has a colour.
    private FrameworkElement CategoryChip(string category)
    {
        var tint=Accessibility.HighContrast?null:MayDockLibraryCategoryLook.Tint(app.Settings,category);
        var mark=CategoryMark(category,20);mark.Margin=new(0,0,7,0);
        var name=new TextBlock{Text=Localization.Text(category),FontSize=12,VerticalAlignment=VerticalAlignment.Center,
            Foreground=tint is {} color?new SolidColorBrush(MayDockLibraryCategoryLook.Readable(color)):Muted,
            TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap};
        var chip=new Grid{MaxWidth=168,VerticalAlignment=VerticalAlignment.Center,Margin=new(12,0,0,0)};
        chip.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        chip.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        Grid.SetColumn(name,1);
        chip.Children.Add(mark);chip.Children.Add(name);
        return chip;
    }

    private void ShowCategoryLook(Button anchor,string category)
    {
        var choice=ExtrasMenu();
        var colours=new MenuItem{Header=Localization.Text("Category colour"),Foreground=Ink,Icon=Swatch(MayDockLibraryCategoryLook.Tint(app.Settings,category))};
        string? current=app.Settings.MayDockLibraryCategoryColors.TryGetValue(category,out var hex)?hex:null;
        AddChoice(colours,"No colour",current==null,()=>MayDockLibraryCategoryLook.SetColor(app.Settings,category,null),Swatch(null));
        foreach(var (value,caption) in MayDockLibraryCategoryLook.Palette)
            AddChoice(colours,caption,value.Equals(current,System.StringComparison.OrdinalIgnoreCase),()=>MayDockLibraryCategoryLook.SetColor(app.Settings,category,value),
                Swatch(MayDockLibraryCategoryLook.TryParse(value,out var c)?c:null));
        choice.Items.Add(colours);
        string glyph=MayDockLibraryCategoryLook.Glyph(app.Settings,category);
        var icons=new MenuItem{Header=Localization.Text("Category icon"),Foreground=Ink,Icon=Icons.Create(glyph,14,Ink)};
        foreach(var (value,caption) in MayDockLibraryCategoryLook.Glyphs)
            AddChoice(icons,caption,value==glyph,()=>MayDockLibraryCategoryLook.SetGlyph(app.Settings,category,value),Icons.Create(value,14,Ink));
        choice.Items.Add(icons);
        choice.Items.Add(new Separator());
        var reset=AddMenu(choice,"Reset category look",()=>ChangeCategoryLook(()=>MayDockLibraryCategoryLook.Reset(app.Settings,category)));
        reset.IsEnabled=MayDockLibraryCategoryLook.IsCustomized(app.Settings,category);
        PresentMenu(anchor,choice);

        void AddChoice(MenuItem parent,string caption,bool selected,System.Action change,object icon)
        {
            var item=new MenuItem{Header=Localization.Text(caption),Foreground=Ink,Icon=icon,IsCheckable=true,IsChecked=selected};
            item.Click+=(_,_)=>ChangeCategoryLook(change);parent.Items.Add(item);
        }
    }

    private void ChangeCategoryLook(System.Action change)
    {
        if(closed)return;
        change();coordinator.SaveLibrary();Render();
    }

    private static FrameworkElement Swatch(Color? color)
    {
        if(color is {} fill)return new Ellipse{Width=12,Height=12,Fill=new SolidColorBrush(fill),Stroke=Line,StrokeThickness=.8};
        // No colour: an empty ring crossed by a thin line.
        var empty=new Grid{Width=12,Height=12};
        empty.Children.Add(new Ellipse{Stroke=Muted,StrokeThickness=1});
        empty.Children.Add(new System.Windows.Shapes.Line{X1=2.5,Y1=9.5,X2=9.5,Y2=2.5,Stroke=Muted,StrokeThickness=1});
        return empty;
    }
}
