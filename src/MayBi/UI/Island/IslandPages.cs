using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

// The shared visual language of the expanded island pages: glass controls, one header,
// chips instead of dropdowns, quiet empty states.
internal static class IslandPages
{
    // Only the factory colours become glass: colours a person picked stay as they are.
    internal static void ApplyGlass(FrameworkElement scope,Settings settings)
    {
        bool light=ThemeInk.LightAt(scope);
        void Set(string key,bool factory,string glass)
        {if(factory && !Accessibility.HighContrast)scope.Resources[key]=light?ThemeInk.Remap(UI.Brush(glass),key=="ControlText"?ThemeInk.Role.Ink:ThemeInk.Role.Surface):UI.Brush(glass);else scope.Resources.Remove(key);}
        bool fill=Same(settings.ControlFill,"#16171B");
        Set("ControlFill",fill,"#12FFFFFF");
        Set("ControlText",fill,"#F2F3F5");
        Set("ControlBorder",Same(settings.ControlBorder,"#303238"),"#1AFFFFFF");
        Set("SelectionFill",Same(settings.SelectionFill,"#34373E"),"#26FFFFFF");
    }
    private static bool Same(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);

    internal static Grid Header(string title,string? detail,params UIElement[] actions)
    {
        var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var heading=UI.Heading(title,15);heading.FontWeight=FontWeights.SemiBold;heading.TextWrapping=TextWrapping.NoWrap;heading.TextTrimming=TextTrimming.CharacterEllipsis;text.Children.Add(heading);
        if(!string.IsNullOrEmpty(detail)){var line=UI.Text(detail,11,UI.Muted);line.Margin=new(0,1,0,0);text.Children.Add(line);}
        var row=new Grid{MinHeight=32,Margin=new(0,0,0,10)};row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        row.Children.Add(text);
        if(actions.Length>0)
        {
            var side=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new(8,0,0,0)};
            foreach(var action in actions)side.Children.Add(action);
            Grid.SetColumn(side,1);row.Children.Add(side);
        }
        return row;
    }

    internal static Button IconAction(string icon,string label,Action action,double size=30)
    {
        var button=Icons.Button(icon,label,action,false,size);
        button.Content=Icons.Create(icon,15);button.Margin=new(2,0,0,0);button.Padding=new((size-15)/2-1);
        button.Tag=new CornerRadius(9);button.Background=Brushes.Transparent;button.BorderThickness=new(0);
        return button;
    }

    internal static T Chip<T>(T chip,string label) where T:ToggleButton
    {
        chip.Content=label;chip.SetResourceReference(FrameworkElement.StyleProperty,"IslandChip");
        return chip;
    }

    // A glass text field with a leading icon and a placeholder that leaves when text arrives.
    internal static Border Field(TextBox input,string icon,string placeholder)
    {
        input.Background=Brushes.Transparent;input.BorderThickness=new(0);input.Margin=new(0);input.Padding=new(0,6,0,6);input.MinHeight=32;input.MinWidth=0;input.FontSize=12;
        var glyph=Icons.Create(icon,14,UI.Muted);glyph.Margin=new(11,0,9,0);glyph.VerticalAlignment=VerticalAlignment.Center;
        var hint=UI.Text(placeholder,12,UI.Muted);hint.IsHitTestVisible=false;hint.Margin=new(2,0,0,0);hint.TextWrapping=TextWrapping.NoWrap;hint.TextTrimming=TextTrimming.CharacterEllipsis;
        void Hint()=>hint.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        input.TextChanged+=(_,_)=>Hint();Hint();
        var layers=new Grid();layers.Children.Add(hint);layers.Children.Add(input);
        var row=new DockPanel();DockPanel.SetDock(glyph,Dock.Left);row.Children.Add(glyph);row.Children.Add(layers);
        var frame=new Border{Child=row,CornerRadius=new(10),BorderThickness=new(1),Padding=new(0,0,6,0)};
        frame.SetResourceReference(Border.BackgroundProperty,"ControlFill");frame.SetResourceReference(Border.BorderBrushProperty,"ControlBorder");
        return frame;
    }

    internal static StackPanel Empty(string icon,string text)
    {
        var glyph=Icons.Create(icon,18,UI.Muted);
        var circle=new Border{Width=40,Height=40,CornerRadius=new(20),Child=glyph,HorizontalAlignment=HorizontalAlignment.Center};
        circle.SetResourceReference(Border.BackgroundProperty,"ControlFill");
        var label=UI.Text(text,11.5,UI.Muted);label.TextAlignment=TextAlignment.Center;label.HorizontalAlignment=HorizontalAlignment.Center;label.Margin=new(12,8,12,0);
        return new StackPanel{Margin=new(0,14,0,10),Children={circle,label}};
    }

    internal static Border Tile(UIElement child)
    {
        var tile=new Border{Child=child,CornerRadius=new(12),BorderThickness=new(1),Padding=new(12,10,12,10)};
        tile.SetResourceReference(Border.BackgroundProperty,"ControlFill");tile.SetResourceReference(Border.BorderBrushProperty,"ControlBorder");
        return tile;
    }
}
