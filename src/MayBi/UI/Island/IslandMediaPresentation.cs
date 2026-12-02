using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal static class IslandMediaPresentation
{
    internal static Grid Track(FrameworkElement artwork,FrameworkElement title,FrameworkElement artist)
    {
        var labels=new StackPanel {VerticalAlignment=VerticalAlignment.Center,Children={title,artist}};
        var row=new Grid();
        row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        row.ColumnDefinitions.Add(new());
        row.Children.Add(artwork);
        Grid.SetColumn(labels,1);
        row.Children.Add(labels);
        return row;
    }

    internal static (Button Previous,Button Play,Button Next) Transport(string playGlyph,bool compact,
        System.Action previous,System.Action play,System.Action next)
    {
        double secondary=compact?38:42;
        var back=Icons.Button("previous","Previous track",previous,false,secondary);
        var toggle=Icons.Button(playGlyph,"Play or pause",play,true,compact?46:50);
        var forward=Icons.Button("next","Next track",next,false,secondary);
        back.Background=forward.Background=Brushes.Transparent;
        return (back,toggle,forward);
    }
}
