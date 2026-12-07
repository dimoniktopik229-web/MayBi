using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

internal sealed partial class MayFinderEdgeMonitoring
{
    private static MenuItem PinMenuEntry(string caption,string glyph,FrameworkElement? sample=null)
    {
        var entry=new MenuItem{Header=Localization.Text(caption),Icon=PinMenuIcon(glyph),Tag="MayBiIllustratedMenuItem"};
        UI.LocalizedName(entry,caption);
        if(sample==null)return entry;
        // Keep the semantic icon and selected-state check in the menu's own
        // columns; the small native sample sits beside its readable caption.
        sample.IsHitTestVisible=false;sample.Focusable=false;
        sample.HorizontalAlignment=HorizontalAlignment.Right;sample.VerticalAlignment=VerticalAlignment.Center;
        sample.Margin=new(14,0,0,0);
        var row=new Grid{MinWidth=230,MinHeight=30};
        row.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
        row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var label=new TextBlock{Text=Localization.Text(caption),VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
        label.SetBinding(TextBlock.ForegroundProperty,new Binding(nameof(MenuItem.Foreground)){Source=entry});
        row.Children.Add(label);Grid.SetColumn(sample,1);row.Children.Add(sample);entry.Header=row;
        return entry;
    }

    private static FrameworkElement PinMenuIcon(string glyph)
    {
        var icon=Icons.Create(glyph,16,MayFinderAppearance.Ink);
        icon.Loaded+=(_,_)=>FollowInk(icon);
        return icon;
        static void FollowInk(DependencyObject visual)
        {
            if(visual is Shape shape)
            {
                if(shape.Fill!=null)Accessibility.FollowContentForeground(shape,Shape.FillProperty);
                if(shape.Stroke!=null)Accessibility.FollowContentForeground(shape,Shape.StrokeProperty);
            }
            for(int index=0;index<VisualTreeHelper.GetChildrenCount(visual);index++)FollowInk(VisualTreeHelper.GetChild(visual,index));
        }
    }

    private static Brush PinMenuTint(string tint)=>tint=="Default"
        ? UI.Brush(MayFinderAppearance.Light?"#4F9EB0":"#6CD0E8"):WidgetPresentation.Tint(tint);

    private static FrameworkElement PinMenuSwatch(Brush color)
    {
        var swatch=new Border{Width=26,Height=16,Background=color,CornerRadius=new(4),
            BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:MayFinderAppearance.Ink,BorderThickness=new(.7)};
        AutomationProperties.SetAutomationId(swatch,"MonitoringMenuSwatch");
        return swatch;
    }

    private static FrameworkElement PinMenuSizeSample(double scale)
    {
        var sample=new Grid{Width=30,Height=26};
        sample.Children.Add(new Border{Width=12*scale,Height=12*scale,CornerRadius=new(3),
            Background=MayFinderAppearance.Tile,BorderBrush=MayFinderAppearance.Ink,BorderThickness=new(1),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
        return sample;
    }

    private static FrameworkElement PinMenuTileSample(Settings source,string pinId,string style,string meter)
    {
        // Synthetic values and a fresh settings object keep menu examples from
        // changing the real pin or creating a second monitoring subscription.
        var settings=new Settings{MayFinderStyle=source.MayFinderStyle,GlassOpacity=source.GlassOpacity,
            GlassPalette=source.GlassPalette,GlassTintColor=source.GlassTintColor,GlassTintStrength=source.GlassTintStrength};
        var saved=MonitoringWidgetAppearance.Get(source,pinId);
        var appearance=MonitoringWidgetAppearance.Edit(settings,pinId);
        appearance.Style=style;appearance.Meter=meter;appearance.Tint=saved.Tint;
        appearance.FillColor=saved.FillColor;appearance.ShowValue=saved.ShowValue;
        var tile=PinPreview(settings,pinId,"",62,0,0);
        tile.IsHitTestVisible=false;tile.Focusable=false;
        var sample=new Viewbox{Width=30,Height=30,Stretch=Stretch.Uniform,Child=tile};
        AutomationProperties.SetAutomationId(sample,"MonitoringMenuSample:"+style+":"+meter);
        return sample;
    }
}
