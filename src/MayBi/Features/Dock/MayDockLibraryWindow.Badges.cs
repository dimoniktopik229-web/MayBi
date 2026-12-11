using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

internal sealed partial class MayDockLibraryWindow
{
    private static Brush NewMark=>Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush("#7FC4FF");

    private bool IsNewApp(string id)=>!Editing&&MayDockLibraryNew.IsNew(app.Settings,id);

    // A small dot at the top-right corner of the icon, the same place a
    // phone home screen puts its "new" mark. It never shifts the label, so the
    // grid stays on one baseline.
    private static FrameworkElement WithNewDot(FrameworkElement content,Border artwork)
    {
        var host=new Grid{HorizontalAlignment=content.HorizontalAlignment,VerticalAlignment=content.VerticalAlignment};
        host.Children.Add(content);
        var dot=new Ellipse{Width=9,Height=9,Fill=NewMark,Stroke=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#CC10161D"),StrokeThickness=1.5,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false};
        double offset=artwork.Width/2-3;
        dot.Margin=new(offset*2,artwork.Margin.Top-3,0,0);
        host.Children.Add(dot);
        return host;
    }

    private static Border NewPill()
    {
        var text=new TextBlock{Text=Localization.Text("New badge"),FontSize=11,FontWeight=FontWeights.SemiBold,Foreground=Accessibility.HighContrast?SystemColors.HighlightTextBrush:UI.Brush("#0E1720")};
        return new Border{Child=text,Background=NewMark,CornerRadius=new(8),Padding=new(7,1,7,2),Margin=new(10,0,0,0),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
    }
}
