using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// Shared by the actual island and the Appearance draft preview.
internal static class PanelNavigationPresentation
{
    private static readonly Brush SoftSelection=Freeze(new SolidColorBrush(Color.FromArgb(46,255,255,255)));
    private static Brush Freeze(Brush brush){brush.Freeze();return brush;}
    internal static string Normalize(string? style)=>style is "Bars" or "Icons" or "IconsLabels"?style:"Dots";
    internal static string GetGlyph(string page)=>page switch
    {
        "media"=>"nav-media", "focus"=>"nav-focus", "stopwatch"=>"timer", "voice"=>"mic",
        "status"=>"nav-status", "tools"=>"nav-tools", "files"=>"folder", "notes"=>"notes",
        "tasks"=>"clipboard", "clips"=>"copy", "calendar"=>"calendar", "weather"=>"weather",
        "awake"=>"coffee", "links"=>"link", "power"=>"power", "quick-access"=>"sparkles",
        _=>"nav-launch"
    };
    internal static void RevealSelection(ScrollViewer viewer,Button button)
    {
        if(viewer.Content is not FrameworkElement strip || !strip.IsAncestorOf(button) ||
            !viewer.IsVisible || viewer.ViewportWidth<=0 || viewer.ScrollableWidth<=0 || button.ActualWidth<=0)
            return;
        double left=button.TranslatePoint(new Point(0,0),strip).X;
        double right=left+button.ActualWidth;
        double offset=viewer.HorizontalOffset;
        if(left<offset || button.ActualWidth>viewer.ViewportWidth)
            viewer.ScrollToHorizontalOffset(left);
        else if(right>offset+viewer.ViewportWidth)
            viewer.ScrollToHorizontalOffset(right-viewer.ViewportWidth);
    }

    internal static void Apply(Button button,string page,string label,string? style,bool selected,Brush selection)
    {
        string mode=Normalize(style);bool icons=mode is "Icons" or "IconsLabels";
        Brush foreground=Accessibility.HighContrast?SystemColors.WindowTextBrush:selected?Brushes.White:UI.Muted;
        button.MinWidth=mode=="Dots"?18:mode=="Bars"?26:32;
        button.Width=mode=="Dots"?18:mode=="Bars"?26:double.NaN;
        button.MinHeight=icons?26:30;button.Padding=icons?new Thickness(mode=="IconsLabels"?11:9,5,mode=="IconsLabels"?12:9,5):new Thickness(mode=="Dots"?2.5:3);
        // Pill tabs inside the rounded track.
        button.Margin=new Thickness(icons?3:0,0,icons?3:0,0);button.Tag=new CornerRadius(13);
        // The selected tab is a soft grey pill (not the selection colour), as in the island mockup.
        button.Background=icons && selected?(Accessibility.HighContrast?SystemColors.HighlightBrush:SoftSelection):Brushes.Transparent;
        if(icons && selected)foreground=Accessibility.HighContrast?SystemColors.HighlightTextBrush:Brushes.White;
        button.Foreground=foreground;
        if(!icons)
            button.Content=new Rectangle{Width=mode=="Bars"?(selected?20:14):(selected?13:5),Height=mode=="Bars"?3:5,RadiusX=mode=="Bars"?1.5:2.5,RadiusY=mode=="Bars"?1.5:2.5,Fill=foreground,Opacity=Accessibility.HighContrast || selected?1:.5};
        else
        {
            var content=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            content.Children.Add(Icons.Create(GetGlyph(page),16,foreground));
            if(mode=="IconsLabels")
            {
                var text=UI.Text(label,10.5,foreground);text.Margin=new Thickness(6,0,0,0);text.TextWrapping=TextWrapping.NoWrap;
                content.Children.Add(text);
            }
            button.Content=content;
        }
        button.ToolTip=label;UI.Named(button,label);
        AutomationProperties.SetItemStatus(button,selected?Localization.Text("Selected"):"");
    }
}
