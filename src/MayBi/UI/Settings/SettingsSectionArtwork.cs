using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static readonly Style sectionArtworkSize=CreateSectionArtworkSize();

    private static Style CreateSectionArtworkSize()
    {
        var style=new Style(typeof(Border));
        style.Setters.Add(new Setter(HeightProperty,86d));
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
        RenderOptions.SetBitmapScalingMode(viewport,BitmapScalingMode.HighQuality);
        var surround=new Border
        {
            Style=sectionArtworkSize,Width=132,Padding=new(7,4,7,4),Margin=new(12,0,0,0),CornerRadius=new(11),
            VerticalAlignment=VerticalAlignment.Center,Child=viewport,IsHitTestVisible=false,UseLayoutRounding=true
        };
        MayFinderAppearance.Preserve(surround);
        // Keep the artwork on the right while giving the title priority in narrow windows.
        layout.SizeChanged+=(_,args)=>
        {
            if(!args.WidthChanged)return;
            bool stacked=args.NewSize.Width<148*Accessibility.TextScale;
            bool compact=args.NewSize.Width<270*Accessibility.TextScale;
            surround.Width=compact?stacked?43:50:92;
            surround.Height=compact?stacked?32:46:67;
            surround.HorizontalAlignment=stacked?HorizontalAlignment.Left:HorizontalAlignment.Center;
            surround.Margin=stacked?new(0,4,0,0):new(compact?5:8,0,0,0);
            Grid.SetColumn(surround,stacked?0:1);
            Grid.SetRow(surround,stacked?1:0);
        };
        labels.VerticalAlignment=VerticalAlignment.Center;
        layout.Children.Add(labels);
        Grid.SetColumn(surround,1);
        layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        layout.Children.Add(surround);
        return layout;
    }
}
