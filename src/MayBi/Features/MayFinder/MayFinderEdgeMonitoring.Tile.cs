using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace MayBi;

// The "Tile" look: a dark square, a level in the color of the kind and a white glyph, the same in every theme.
// The number under a tile belongs to both looks.
internal sealed partial class MayFinderEdgeMonitoring
{
    private const double TileRadius=MayFinderEdgePolicy.Size*.27;

    // Battery and clock have no page of their own among the monitoring panels.
    private static string PinPanel(string id)=>id switch{"battery"=>"tools-pc-health","clock"=>"tools-event",_=>"widget-"+id};

    private static Border? PinSurface(Button button)=>button.Content as Border??(button.Content as Panel)?.Children.OfType<Border>().FirstOrDefault();

    private static (Button Button,Border? Fill,TextBlock? Up,TextBlock? Down,WidgetVectorMeter? Ring,TextBlock? Number,TextBlock? Caption)
        BuildTileVisual(Settings settings,string id,string label,MayFinderAppearance.Palette palette)
    {
        const double side=MayFinderEdgePolicy.Size;
        bool move=MayFinderMonitoringPlacement.MoveEnabled(settings,id),contrast=Accessibility.HighContrast;
        double scale=MayFinderMonitoringPlacement.Scale(settings,id);var size=MayFinderMonitoringPlacement.Size(settings,id);
        var visual=MonitoringWidgetAppearance.Get(settings,id);
        string color=Settings.ValidColor(visual.FillColor)?visual.FillColor:visual.Tint!="Default"&&WidgetPresentation.Tint(visual.Tint,false) is SolidColorBrush tint?tint.Color.ToString():MiniWidgets.Color(id);
        var level=((SolidColorBrush)UI.Brush(color)).Color;
        var paint=new LinearGradientBrush(Color.FromArgb(204,level.R,level.G,level.B),Color.FromArgb(136,level.R,level.G,level.B),90);paint.Freeze();
        Brush ink=contrast?SystemColors.WindowTextBrush:Brushes.White;

        var body=new Grid{Width=side,Height=side,Clip=new RectangleGeometry(new Rect(0,0,side,side),TileRadius,TileRadius)};
        var fill=new Border{Height=0,VerticalAlignment=VerticalAlignment.Bottom,Background=paint,IsHitTestVisible=false};
        AutomationProperties.SetAutomationId(fill,"MonitoringFill:"+id);body.Children.Add(fill);
        var glyph=TileGlyph(id,ink);
        if(!contrast)glyph.Effect=new DropShadowEffect{Color=Colors.Black,Opacity=.8,BlurRadius=3,ShadowDepth=1,Direction=270};
        body.Children.Add(glyph);
        // Several drives look the same, so every drive except C: carries its letter.
        if(id.Length>5&&MayFinderMonitoringPlacement.IsCapacity(id))
        {
            var letter=UI.Text(id[5..6],8,ink);letter.FontFamily=IslandMockupStyle.Font;letter.FontWeight=FontWeights.Bold;letter.Margin=new(0,3,5,0);
            letter.HorizontalAlignment=HorizontalAlignment.Right;letter.VerticalAlignment=VerticalAlignment.Top;body.Children.Add(letter);
        }
        body.Children.Add(new Border{CornerRadius=new(TileRadius),BorderThickness=new((move?1.2:.8)/scale),IsHitTestVisible=false,
            BorderBrush=contrast||move?ink:UI.Brush("#2AFFFFFF")});
        var surface=new Border{CornerRadius=new(TileRadius),Background=contrast?SystemColors.WindowBrush:UI.Brush("#101218"),
            Child=body,LayoutTransform=new ScaleTransform(scale,scale)};
        MayFinderAppearance.Preserve(surface);

        var button=UI.CaptionButton(label,()=>{});button.Content=surface;button.Width=size.Width;button.Height=size.Height;
        button.MinWidth=0;button.MinHeight=0;button.Padding=new(0);button.Margin=new(0);button.Background=Brushes.Transparent;button.BorderThickness=new(0);
        button.Template=ButtonTemplate;button.Foreground=palette.Ink;button.Cursor=move?Cursors.SizeAll:Cursors.Hand;
        return(button,fill,null,null,null,null,MiniWidgets.HasCaption(settings,id)?AddPinCaption(button,scale):null);
    }

    // The number stands on the wallpaper itself, so it is white with a dark halo in every theme.
    private static TextBlock AddPinCaption(Button button,double scale)
    {
        var surface=(FrameworkElement)button.Content;button.Content=null;
        bool contrast=Accessibility.HighContrast;
        var caption=UI.Text("—",10.5,contrast?SystemColors.WindowTextBrush:Brushes.White);
        caption.FontFamily=IslandMockupStyle.Font;caption.FontWeight=FontWeights.Bold;caption.Margin=new(0);caption.TextWrapping=TextWrapping.NoWrap;
        if(!contrast)caption.Effect=new DropShadowEffect{Color=Colors.Black,Opacity=.95,BlurRadius=4,ShadowDepth=0};
        MayFinderAppearance.Preserve(caption);
        AutomationProperties.SetAutomationId(caption,"MonitoringCaption");
        // A long speed shrinks to the tile instead of being cut off.
        var fit=new Viewbox{Child=caption,StretchDirection=StretchDirection.DownOnly,Width=MayFinderEdgePolicy.Size,Height=MiniWidgets.CaptionHeight,
            HorizontalAlignment=HorizontalAlignment.Center,LayoutTransform=new ScaleTransform(scale,scale),IsHitTestVisible=false};
        if(contrast)caption.Background=SystemColors.WindowBrush;
        surface.VerticalAlignment=VerticalAlignment.Top;
        var stack=new StackPanel();stack.Children.Add(surface);stack.Children.Add(fit);
        button.Content=stack;
        // The template keeps its hover and focus frames on the square alone.
        button.Padding=new(0,0,0,MiniWidgets.CaptionHeight*scale);
        return caption;
    }

    // Filled Fluent glyphs (MIT, see third-party notices); the graphics card is MayBi's own.
    internal static FrameworkElement TileGlyph(string id,Brush ink)
    {
        const double size=MayFinderEdgePolicy.Size*.44;
        string data=id switch
        {
            "cpu"=>"M10 12a2 2 0 1 0 0-4 2 2 0 0 0 0 4M8 2.5a.5.5 0 0 0-1 0V4h-.5A2.5 2.5 0 0 0 4 6.5V7H2.5a.5.5 0 0 0 0 1H4v1.5H2.5a.5.5 0 0 0 0 1H4V12H2.5a.5.5 0 0 0 0 1H4v.5A2.5 2.5 0 0 0 6.5 16H7v1.5a.5.5 0 0 0 1 0V16h1.5v1.5a.5.5 0 0 0 1 0V16H12v1.5a.5.5 0 0 0 1 0V16h.5a2.5 2.5 0 0 0 2.5-2.5V13h1.5a.5.5 0 0 0 0-1H16v-1.5h1.5a.5.5 0 0 0 0-1H16V8h1.5a.5.5 0 0 0 0-1H16v-.5A2.5 2.5 0 0 0 13.5 4H13V2.5a.5.5 0 0 0-1 0V4h-1.5V2.5a.5.5 0 0 0-1 0V4H8zm5 7.5a3 3 0 1 1-6 0 3 3 0 0 1 6 0",
            "ram"=>"M5 7h2.5v3H5zm6.5 0v3h-3V7zm1 3H15V7h-2.5zm3.54-6q.39 0 .74.16A2.1 2.1 0 0 1 18 5.96V11a2 2 0 0 1-1 1.73v1.77a1.5 1.5 0 0 1-.44 1.05q-.2.21-.48.33-.28.14-.58.12h-4a.5.5 0 0 1-.35-.15L10 14.7l-1.15 1.15q-.14.15-.35.15h-4a1.5 1.5 0 0 1-1.05-.44q-.21-.2-.33-.48A1.3 1.3 0 0 1 3 14.5v-1.77q-.45-.26-.73-.73A2 2 0 0 1 2 11V5.96q0-.38.16-.74A2.1 2.1 0 0 1 3.96 4zm-.66 2.08A1 1 0 0 0 15 6H5a1 1 0 0 0-.4.08q-.18.09-.31.22A1 1 0 0 0 4 7v3q0 .22.08.4t.2.31q.15.13.33.21T5 11h10q.2 0 .4-.08.18-.09.31-.22A1 1 0 0 0 16 10V7a1 1 0 0 0-.3-.71 1 1 0 0 0-.32-.21",
            "network"=>"M16.73 7.56q.6.62 1.11 1.35a.75.75 0 0 1-1.23.85q-.43-.62-.94-1.14a7.97 7.97 0 0 0-12.2 1.14.75.75 0 1 1-1.23-.86q.51-.75 1.1-1.34c3.7-3.7 9.7-3.7 13.39 0m-2.14 1.9c.47.46.88 1.04 1.2 1.64a.75.75 0 1 1-1.34.69 4.94 4.94 0 0 0-8.82-.02.75.75 0 0 1-1.34-.67q.45-.91 1.19-1.65a6.44 6.44 0 0 1 9.11 0m-1.64 2.38q.56.55.87 1.28a.75.75 0 0 1-1.37.6q-.2-.47-.56-.82a2.63 2.63 0 0 0-4.26.81.75.75 0 1 1-1.38-.6q.32-.71.86-1.27a4.13 4.13 0 0 1 5.84 0m-2.03 2.04a1.24 1.24 0 1 1-1.76 1.76 1.24 1.24 0 0 1 1.76-1.76",
            "disk-activity"=>"M10 2a8 8 0 0 1 5.52 13.8.75.75 0 0 1-1.04-1.1 6.5 6.5 0 0 0 1.94-3.7h-1.17a.75.75 0 0 1 0-1.5h1.23a6.5 6.5 0 0 0-5.73-5.96v1.27c0 .4-.36.69-.75.69-.4 0-.75-.3-.75-.69V3.54A6.5 6.5 0 0 0 5.97 4.9l.8.82a.75.75 0 0 1-1.05 1.06l-.81-.82A6.5 6.5 0 0 0 3.52 9.5h1.3a.75.75 0 0 1 0 1.5H3.58c.2 1.34.82 2.54 1.71 3.48l.23.23.05.05a.75.75 0 0 1-1.09 1.03A8 8 0 0 1 10 2m3.2 4.1a.5.5 0 0 1 .74.64l-.01.01-.02.04-.08.14a195 195 0 0 1-2.1 3.64l-.37.6q-.15.24-.3.39a1.5 1.5 0 0 1-2.12-2.12c.12-.12.46-.4.86-.72a153 153 0 0 1 3.23-2.5q.08-.05.12-.09l.04-.02",
            "battery"=>"M16 5a3 3 0 0 1 3 3 1 1 0 0 1 1 1v2a1 1 0 0 1-1 1v.15A3 3 0 0 1 16 15H3a3 3 0 0 1-3-3V8a3 3 0 0 1 3-3zM3 7a1 1 0 0 0-1 1v4a1 1 0 0 0 1 1h10a1 1 0 0 0 1-1V8a1 1 0 0 0-1-1z",
            "processes"=>"M4 3h4.5a1 1 0 0 1 1 1v4.5a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1z M4 10.5h4.5a1 1 0 0 1 1 1v4.5a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V11.5a1 1 0 0 1 1-1z M11.5 3h4.5a1 1 0 0 1 1 1v4.5a1 1 0 0 1-1 1H11.5a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1z M11.5 10.5h4.5a1 1 0 0 1 1 1v4.5a1 1 0 0 1-1 1H11.5a1 1 0 0 1-1-1V11.5a1 1 0 0 1 1-1z",
            "clock"=>"M10 2a8 8 0 1 1 0 16 8 8 0 0 1 0-16m-.5 3a.5.5 0 0 0-.5.5v5.09a.5.5 0 0 0 .5.41h3.09a.5.5 0 0 0-.09-1H10V5.41A.5.5 0 0 0 9.5 5",
            _=>"M4 10q-.9.01-1.6.46l2.25-5.25A2 2 0 0 1 6.5 4h7.1c.75 0 1.43.41 1.77 1.09.54 1.1 1.53 3.2 2.33 5.43A3 3 0 0 0 16 10zm12 1a2 2 0 0 1 2 2v1a2 2 0 0 1-2 2H3.99A2 2 0 0 1 2 14v-1c0-1.1.9-2 2-2zm-.5 3.25a.75.75 0 1 0 0-1.5.75.75 0 0 0 0 1.5"
        };
        Canvas art;
        if(id=="gpu")
        {
            art=new Canvas{Width=24,Height=24};
            void Draw(string geometry,Brush? paint,Brush? stroke=null,double thickness=0,double turn=0)=>art.Children.Add(new Path
            {
                Data=Geometry.Parse(geometry),Fill=paint,Stroke=stroke,StrokeThickness=thickness,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
                StrokeLineJoin=PenLineJoin.Round,RenderTransform=new RotateTransform(turn,11.3,11.8)
            });
            var fan=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#1D5A33");
            Draw("M1.5 4.5h2.7v15",null,ink,1.9);
            Draw("M5.4 6h15a2.1 2.1 0 0 1 2.1 2.1v7.4a2.1 2.1 0 0 1-2.1 2.1H5.4Z",ink);
            Draw("M7.2 18.8h8.3v1.9H7.2Z",ink);
            Draw("M7.2 11.8a4.1 4.1 0 1 0 8.2 0a4.1 4.1 0 1 0-8.2 0Z",fan);
            for(int blade=0;blade<5;blade++)Draw("M11.3 11.8c-1.3-1-1.3-2.5-.2-3.5 1 .7 1.3 2.1.2 3.5Z",ink,turn:blade*72);
            Draw("M17.7 8.9v5.8M20 8.9v5.8",null,fan,1.3);
        }
        else
        {
            // F1: overlapping figures cut each other out by direction, as in the original SVG.
            art=new Canvas{Width=20,Height=20};art.Children.Add(new Path{Data=Geometry.Parse("F1 "+data),Fill=ink});
        }
        return new Viewbox{Child=art,Width=id=="gpu"?size*1.1:size,Height=id=="gpu"?size*1.1:size,IsHitTestVisible=false,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    }
}
