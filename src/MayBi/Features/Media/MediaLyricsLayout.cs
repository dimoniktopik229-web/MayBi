using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal static class MediaLyricsLayout
{
    internal const double MinimumBodyWidth=500;
    internal static double Width(Settings s,double available,bool lyrics)
    {
        double normal=Math.Min(s.PanelWidth,available);
        if(!lyrics)return normal;
        double extended=Math.Min(normal+280*s.PanelScale,available);
        return (extended-2*s.PanelPadding)/s.PanelScale>=MinimumBodyWidth?extended:normal;
    }
}

public sealed partial class OverlayWindow
{
    private Grid? mediaLyricsLayout;
    private Border? lyricsAside;
    // The mockup player: the lyrics card stands beside it whether or not lyrics exist.
    private bool ShowLyricsLayout=>app.Settings.CompactLayout && activePage=="media" && !assistantOpen && !commandOpen && WidgetOn("media");
    private double PanelSide=>ShowLyricsLayout?IslandMockupStyle.PanelSide:app.Settings.PanelPadding;
    private StackPanel? lyricsEmpty;
    private TextBlock? lyricsEmptyDetail;
    private StackPanel? lyricsEmptyDots;
    private FrameworkElement WrapMediaLyrics(FrameworkElement controls)
    {
        mediaLyricsLayout=new Grid();mediaLyricsLayout.ColumnDefinitions.Add(new());mediaLyricsLayout.ColumnDefinitions.Add(new(){Width=GridLength.Auto});mediaLyricsLayout.RowDefinitions.Add(new(){Height=GridLength.Auto});mediaLyricsLayout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var card=new Grid();card.RowDefinitions.Add(new(){Height=GridLength.Auto});card.RowDefinitions.Add(new());
        var header=new LyricsSourcesControl(app,()=>{app.Lyrics.Retry();SyncLyrics();},()=>{LyricsFiles.Import(app,this);SyncLyrics();});
        header.AsCardHeader();
        card.Children.Add(header);
        var stage=new Grid();Grid.SetRow(stage,1);card.Children.Add(stage);stage.Children.Add(mediaLyrics!);
        var none=UI.Caption("No lyrics yet",16);none.FontWeight=FontWeights.SemiBold;none.HorizontalAlignment=HorizontalAlignment.Center;none.TextAlignment=TextAlignment.Center;
        lyricsEmptyDetail=UI.Text("",11.5,UI.Muted);lyricsEmptyDetail.FontWeight=FontWeights.Medium;lyricsEmptyDetail.TextAlignment=TextAlignment.Center;lyricsEmptyDetail.Margin=new(0,8,0,0);
        lyricsEmptyDots=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,14,0,0)};
        foreach(double opacity in new[]{.35,.6,.9}){var dot=new System.Windows.Shapes.Ellipse{Width=5,Height=5,Margin=new(2.5,0,2.5,0),Opacity=opacity};dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,"IslandSoft");lyricsEmptyDots.Children.Add(dot);}
        lyricsEmpty=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,0,20),Children={none,lyricsEmptyDetail,lyricsEmptyDots}};stage.Children.Add(lyricsEmpty);
        lyricsAside=new Border{Child=card,Background=UI.Brush("#0BFFFFFF"),CornerRadius=new(22),Padding=new(14)};mediaLyricsLayout.Children.Add(controls);mediaLyricsLayout.Children.Add(lyricsAside);ArrangeMediaLyrics();SyncLyrics();return mediaLyricsLayout;
    }
    private void ArrangeMediaLyrics()
    {
        if(mediaLyricsLayout==null || lyricsAside==null || mediaLyrics==null)return;
        bool side=bodyWidth>=560;
        lyricsAside.Visibility=ShowLyricsLayout?Visibility.Visible:Visibility.Collapsed;
        Grid.SetColumn(lyricsAside,side?1:0);Grid.SetRow(lyricsAside,side?0:1);
        lyricsAside.Width=side?262:double.NaN;lyricsAside.Height=side?276:220;lyricsAside.Margin=side?new Thickness(24,0,0,0):new Thickness(0,12,0,0);
        lyricsAside.VerticalAlignment=VerticalAlignment.Top;
        ((FrameworkElement)mediaLyricsLayout.Children[0]).Margin=new(side?6:0,0,0,0);
        // Content starts 58 below the screen edge, as in the mockup.
        mediaLyricsLayout.Margin=new(0,8,0,0);
        mediaLyrics.Height=side?206:160;mediaLyrics.Margin=new(0,8,0,0);mediaLyrics.VerticalAlignment=VerticalAlignment.Top;
    }
}
