using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MayBi;

public sealed partial class SettingsWindow
{
    // Object tags: Settings diagnostics treat string-tagged borders as setting sections.
    private static readonly object StageControlsTag=new();
    private const double StageHeight=184;
    // The stage is a slice of your screen's top edge with the live dock hanging from it.
    private Border StageFrame(Border previewStage,StackPanel controls)
    {
        var grid=new Grid();grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new(){Width=new GridLength(250)});
        var screen=new Grid{ClipToBounds=true};
        screen.Background=Accessibility.HighContrast?SystemColors.WindowBrush:new ImageBrush(PreviewArtwork.Coast)
        {
            Stretch=Stretch.UniformToFill,AlignmentY=AlignmentY.Center
        };
        var bezel=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=new(1,0)};
        bezel.GradientStops.Add(new(Color.FromRgb(0x10,0x14,0x11),0));bezel.GradientStops.Add(new(Color.FromRgb(0x9A,0xA3,0x94),.5));bezel.GradientStops.Add(new(Color.FromRgb(0x10,0x14,0x11),1));bezel.Freeze();
        screen.Children.Add(new Border{Height=2,VerticalAlignment=VerticalAlignment.Top,Background=bezel,IsHitTestVisible=false});
        previewStage.VerticalAlignment=VerticalAlignment.Top;screen.Children.Add(previewStage);
        grid.Children.Add(screen);
        var side=new Border{BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1,0,0,0),Child=controls,Tag=StageControlsTag};Grid.SetColumn(side,1);grid.Children.Add(side);
        var frame=new Border{Background=Brush("#0A0E0B"),BorderBrush=SettingsTheme.Line,BorderThickness=new(.8),CornerRadius=new(16),Child=grid};
        grid.SizeChanged+=(_,_)=>grid.Clip=new RectangleGeometry(new Rect(grid.RenderSize),15,15);
        return frame;
    }
    private static void StageCompact(Border stage,bool narrow)
    {
        if(stage.Child is not Grid grid)return;
        var side=grid.Children.OfType<Border>().FirstOrDefault(b=>ReferenceEquals(b.Tag,StageControlsTag));if(side==null)return;
        side.Visibility=narrow?Visibility.Collapsed:Visibility.Visible;grid.ColumnDefinitions[1].Width=narrow?new GridLength(0):new GridLength(250);
    }
    private static Brush Brush(string hex)=>UI.Brush(hex);
}
