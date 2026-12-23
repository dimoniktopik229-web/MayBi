using System;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

// Menu examples share the editor's static specimen. They own no live readings,
// actions or animation; opening a menu cannot change the widget being edited.
internal static class WidgetMenuVisuals
{
    internal const string IllustratedTag="MayBiIllustratedMenuItem";

    internal static FrameworkElement Icon(string category,string value)
    {
        if(category=="Widget tint")return new Border
        {
            Width=14,Height=14,CornerRadius=new(4),Background=WidgetPresentation.Tint(value),
            BorderBrush=MayFinderAppearance.Ink,BorderThickness=new(1),IsHitTestVisible=false
        };
        if(category=="Meter style"&&value=="Ring")
        {
            var ring=new WidgetVectorMeter(true){Width=15,Height=15};ring.Update(65,MayFinderAppearance.Ink);return ring;
        }
        string glyph=category switch
        {
            "Widget style"=>value switch{"Segmented"=>"nav-launch","Minimal"=>"layers",_=>"widget-builder"},
            "Widget size"=>value switch{"Mini"=>"minus","Wide"=>"settings-swipe",_=>"screen"},
            "Meter style"=>value=="Numbers"?"notes":"widget-meter",
            "Widget visibility"=>value switch{"Desktop"=>"screen","Library"=>"nav-launch","Hover"=>"mouse","Editing"=>"settings",_=>"eye"},
            "Show widget labels"=>value=="Off"?"widget-eye-off":"notes",
            _=>"widget-builder"
        };
        return Icons.Create(glyph,14,MayFinderAppearance.Ink);
    }

    internal static FrameworkElement Header(string caption,string? detail=null,FrameworkElement? preview=null)
    {
        var text=new StackPanel{Width=preview==null?double.NaN:144,VerticalAlignment=VerticalAlignment.Center};
        text.Children.Add(new TextBlock{Text=Localization.Text(caption),Foreground=MayFinderAppearance.Ink,FontSize=12,TextWrapping=TextWrapping.Wrap});
        if(!string.IsNullOrEmpty(detail))text.Children.Add(new TextBlock{Text=detail,Foreground=MayFinderAppearance.Muted,FontSize=11,TextWrapping=TextWrapping.Wrap,Margin=new(0,2,0,0)});
        if(preview==null)return text;
        var row=new DockPanel{LastChildFill=false};row.Children.Add(text);preview.Margin=new(12,0,0,0);preview.IsHitTestVisible=false;row.Children.Add(preview);return row;
    }

    internal static FrameworkElement CustomPreview(Settings settings,CustomWidgetDefinition source,string category,string value)
    {
        var example=new CustomWidgetDefinition
        {
            Name=source.Name,Blocks=new(source.Blocks),HeaderIcon=source.HeaderIcon,Width=source.Width,Compact=source.Compact,
            Style=source.Style,Tint=source.Tint,MetricFill=source.MetricFill,Presentation=source.Presentation,ShowLabels=source.ShowLabels,
            ShowWhen=source.ShowWhen,ClickAction=source.ClickAction,AnimateFill=false,Background=source.Background,TextColor=source.TextColor
        };
        switch(category)
        {
            case "Widget style":example.Style=value;break;
            case "Widget size":example.Width=WidgetPresentation.DesktopWidth(value);example.Compact=value=="Mini";break;
            case "Meter style":example.Presentation=value;example.MetricFill=value!="Numbers";break;
            case "Widget tint":example.Tint=value;break;
            case "Widget visibility":example.ShowWhen=value;break;
            case "Show widget labels":example.ShowLabels=value=="On";break;
        }
        var specimen=CustomWidgetBuilderPreview.Card(settings,example,WidgetPresentation.BodyVisible(example.ShowWhen,false));
        return new Viewbox{Width=126,Height=74,Stretch=System.Windows.Media.Stretch.Uniform,Child=specimen,IsHitTestVisible=false,Focusable=false};
    }
}
