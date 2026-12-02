using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static readonly Style sectionArtworkSize=CreateSectionArtworkSize();

    private static Style CreateSectionArtworkSize()
    {
        var style=new Style(typeof(Border));
        style.Setters.Add(new Setter(HeightProperty,86d));
        var expanded=new DataTrigger
        {
            Binding=new Binding(nameof(Expander.IsExpanded))
            {
                RelativeSource=new RelativeSource(RelativeSourceMode.FindAncestor,typeof(Expander),1)
            },
            Value=true
        };
        expanded.Setters.Add(new Setter(HeightProperty,58d));
        style.Triggers.Add(expanded);
        return style;
    }

    private static Grid SettingsSectionHeader(FrameworkElement labels,FrameworkElement illustration)
    {
        var layout=new Grid();
        layout.ColumnDefinitions.Add(new());
        layout.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var viewport=new Viewbox
        {
            Child=illustration,Stretch=Stretch.Uniform,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center
        };
        if(!Accessibility.HighContrast)
        {
            var edgeFade=new RadialGradientBrush
            {
                RadiusX=.66,RadiusY=.66,
                GradientStops=new GradientStopCollection
                {
                    new(Colors.White,0),new(Colors.White,.67),new(Colors.Transparent,1)
                }
            };
            edgeFade.Freeze();
            viewport.OpacityMask=edgeFade;
        }
        RenderOptions.SetBitmapScalingMode(viewport,BitmapScalingMode.HighQuality);
        var surround=new Border
        {
            Style=sectionArtworkSize,Width=132,Padding=new(7,4,7,4),Margin=new(12,0,0,0),CornerRadius=new(11),
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:MayFinderAppearance.Light
                ?UI.Brush("#E7ECEC"):new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#333838"),
                    (Color)ColorConverter.ConvertFromString("#1D2223"),75),
            BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.LineSoft,BorderThickness=new(1),
            VerticalAlignment=VerticalAlignment.Center,Child=viewport,IsHitTestVisible=false,UseLayoutRounding=true
        };
        MayFinderAppearance.Preserve(surround);
        // Keep the artwork on the right while giving the title priority in narrow windows.
        layout.SizeChanged+=(_,args)=>
        {
            if(!args.WidthChanged)return;
            surround.Width=args.NewSize.Width<260*Accessibility.TextScale?72:132;
            surround.Margin=new(surround.Width==72?8:12,0,0,0);
        };
        labels.VerticalAlignment=VerticalAlignment.Center;
        layout.Children.Add(labels);
        Grid.SetColumn(surround,1);
        layout.Children.Add(surround);
        return layout;
    }
}
