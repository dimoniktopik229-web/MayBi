using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace MayBi;

// The row of sensor tiles under the clock of the Status page.
internal sealed class IslandSensors:Panel
{
    private const double Gap=10;
    private readonly SensorFeed feed;private readonly Settings settings;
    private readonly List<SensorTile> tiles=new();
    internal IslandSensors(SensorFeed feed,Settings settings)
    {
        this.feed=feed;this.settings=settings;
        foreach(string id in MonitorSensors.Ids)
        {
            var sensor=MonitorSensors.Get(settings,id);if(!sensor.On)continue;
            var tile=new SensorTile(id,sensor);tiles.Add(tile);Children.Add(tile);
        }
        IsVisibleChanged+=(_,_)=>Follow(IsVisible);Unloaded+=(_,_)=>Follow(false);Loaded+=(_,_)=>Follow(IsVisible);
        Refresh();
    }
    private bool following;
    private void Follow(bool on)
    {
        if(on==following)return;following=on;
        if(on){feed.Updated+=Refresh;Refresh();}else feed.Updated-=Refresh;
        feed.Watch(this,on);
    }
    private void Refresh(){foreach(var tile in tiles)tile.Show(feed.Reading(tile.Id),feed.History(tile.Id));}
    internal static bool Any(Settings settings)=>MonitorSensors.Ids.Any(id=>MonitorSensors.Get(settings,id).On);
    // Isolated previews and the settings page: tiles with sample figures.
    internal void ShowSamples(){foreach(var tile in tiles)tile.ShowSample();}

    // Spread over the whole width; a narrow panel starts another line.
    private List<List<UIElement>> Lines(double width)
    {
        var lines=new List<List<UIElement>>();double taken=0;
        foreach(UIElement child in InternalChildren)
        {
            if(child.Visibility==Visibility.Collapsed)continue;
            double own=child.DesiredSize.Width;
            if(lines.Count==0||taken+Gap+own>width+.5){lines.Add([]);taken=own;}else taken+=Gap+own;
            lines[^1].Add(child);
        }
        return lines;
    }
    protected override Size MeasureOverride(Size available)
    {
        foreach(UIElement child in InternalChildren)child.Measure(new(double.PositiveInfinity,double.PositiveInfinity));
        var lines=Lines(available.Width);
        double widest=lines.Count==0?0:lines.Max(line=>line.Sum(child=>child.DesiredSize.Width)+Gap*(line.Count-1));
        return new(double.IsFinite(available.Width)?available.Width:widest,lines.Count==0?0:lines.Count*(SensorTile.Tall+Gap)-Gap);
    }
    protected override Size ArrangeOverride(Size size)
    {
        var lines=Lines(size.Width);double y=0;
        foreach(var line in lines)
        {
            double free=size.Width-line.Sum(child=>child.DesiredSize.Width),x=0;
            // Few tiles stay together instead of flying apart; following lines keep the same step.
            double step=line.Count>1?Math.Min(lines.Count>1?Gap:line.Count>3?64:34,Math.Max(Gap,free/(line.Count-1))):0;
            foreach(var child in line){child.Arrange(new(x,y,child.DesiredSize.Width,SensorTile.Tall));x+=child.DesiredSize.Width+step;}
            y+=SensorTile.Tall+Gap;
        }
        return size;
    }
}

// The small desktop tile (MayFinderEdgeMonitoring.Tile.cs) on the island: a dark square, a level in the color of the
// kind, a white glyph and the number below. Speed is a wide tile with both directions in the capsule's colors.
internal sealed class SensorTile:StackPanel
{
    internal const double Side=50,Wide=96,Tall=Side+CaptionRoom;
    private const double CaptionRoom=20,Radius=Side*.27;
    internal string Id {get;}
    private readonly MonitorSensor sensor;private readonly Border fill;private readonly TextBlock? caption,up,down;private readonly SensorLine? line;
    internal SensorTile(string id,MonitorSensor sensor)
    {
        Id=id;this.sensor=sensor;bool graph=sensor.Show=="Graph",wide=sensor.Show=="Speed",contrast=Accessibility.HighContrast;
        double width=wide?Wide:Side;Width=width;Height=Tall;
        var tint=Tint(id,sensor.Color);
        var paint=new LinearGradientBrush(Color.FromArgb(204,tint.R,tint.G,tint.B),Color.FromArgb(136,tint.R,tint.G,tint.B),90);paint.Freeze();
        Brush ink=contrast?SystemColors.WindowTextBrush:Brushes.White;
        var body=new Grid{Width=width,Height=Side,Clip=new RectangleGeometry(new Rect(0,0,width,Side),Radius,Radius)};
        fill=new Border{Height=0,VerticalAlignment=VerticalAlignment.Bottom,Background=paint,IsHitTestVisible=false};body.Children.Add(fill);
        if(graph){line=new SensorLine(tint){Margin=new(6,24,6,7)};body.Children.Add(line);}
        if(wide)
        {
            var rates=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            TextBlock Rate(bool upload)
            {
                var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,upload?0:3,0,0)};
                var arrow=MayFinderWidgets.NetworkArrow(upload,upload?"up":"down",10);arrow.Margin=new(0,0,5,0);row.Children.Add(arrow);
                var amount=Words("—",11,ink);row.Children.Add(amount);rates.Children.Add(row);return amount;
            }
            up=Rate(true);down=Rate(false);body.Children.Add(rates);
        }
        else
        {
            double size=graph?15:Side*.44;var glyph=MayFinderEdgeMonitoring.TileGlyph(id switch{"memory"=>"ram","storage"=>"disk",_=>id},ink);
            glyph.Width=glyph.Height=size;
            if(graph){glyph.VerticalAlignment=VerticalAlignment.Top;glyph.Margin=new(0,7,0,0);}
            else if(!contrast)glyph.Effect=new DropShadowEffect{Color=Colors.Black,Opacity=.8,BlurRadius=3,ShadowDepth=1,Direction=270};
            body.Children.Add(glyph);
        }
        body.Children.Add(new Border{CornerRadius=new(Radius),BorderThickness=new(.8),IsHitTestVisible=false,BorderBrush=contrast?ink:UI.Brush("#2AFFFFFF")});
        var surface=new Border{CornerRadius=new(Radius),Background=contrast?SystemColors.WindowBrush:UI.Brush("#101218"),Child=body};
        // The island's theme leaves the tile and its white glyph alone.
        MayFinderAppearance.Preserve(surface);Children.Add(surface);
        caption=Words(wide?Localization.Text("Network"):"—",11,null);
        Children.Add(new Viewbox{Child=caption,StretchDirection=StretchDirection.DownOnly,Width=width,Height=CaptionRoom-4,Margin=new(0,4,0,0),HorizontalAlignment=HorizontalAlignment.Center,IsHitTestVisible=false});
        Show(SensorReading.None,[]);
    }
    private static TextBlock Words(string text,double size,Brush? ink)
    {
        var words=UI.Text(text,size,ink);words.FontFamily=IslandMockupStyle.Font;words.FontWeight=FontWeights.SemiBold;words.TextWrapping=TextWrapping.NoWrap;words.Margin=new(0);
        if(ink==null)words.SetResourceReference(TextBlock.ForegroundProperty,"ControlText");
        TextOptions.SetTextFormattingMode(words,TextFormattingMode.Ideal);TextOptions.SetTextRenderingMode(words,TextRenderingMode.Grayscale);
        return words;
    }
    internal void Show(SensorReading reading,IReadOnlyCollection<double> history)
    {
        // A desktop PC has no battery and needs no tile for it.
        Visibility=Id=="battery"&&reading.Missing?Visibility.Collapsed:Visibility.Visible;
        if(up!=null&&down!=null)
        {
            var rates=reading.Missing?[]:reading.Text.Split('\n');
            up.Text=rates.FirstOrDefault(rate=>rate.StartsWith('↑'))?[1..].Trim()??"—";down.Text=rates.FirstOrDefault(rate=>rate.StartsWith('↓'))?[1..].Trim()??"—";
        }
        else caption!.Text=reading.Missing?"—":Id=="network"?MayFinderRateText.Format((reading.Value??0)*1048576):
            sensor.Show is "Clock" or "Amount"||reading.Percent==null?reading.Text:FormattableString.Invariant($"{reading.Percent:0}\u00A0%");
        line?.Draw(history,Id=="network"?null:100);
        string text=Localization.Text(MonitorSensors.Title(Id))+" · "+(reading.Detail.Length>0?reading.Detail:Localization.Text("No data"));
        if(!Equals(ToolTip,text)){ToolTip=text;AutomationProperties.SetName(this,text);}
        double height=line!=null||up!=null?0:Math.Round(Side*Math.Clamp(reading.Percent??0,0,100)/100),old=fill.Height;
        if(Math.Abs((double)fill.GetAnimationBaseValue(HeightProperty)-height)<.01)return;
        fill.BeginAnimation(HeightProperty,null);fill.Height=height;
        if(Motion.Enabled&&IsVisible)fill.BeginAnimation(HeightProperty,new DoubleAnimation(old,height,TimeSpan.FromMilliseconds(450)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
    }
    internal void ShowSample()
    {
        string Capacity(double gb)=>MayFinderRateText.Capacity(gb*1073741824);
        var reading=Id switch
        {
            "cpu"=>new SensorReading(34,34,Localization.Format("{0} GHz",3.8.ToString("0.0",Localization.DisplayCulture)),"34%"),
            "memory"=>new(61,61,Capacity(9.8),Localization.Format("{0} of {1}",Capacity(9.8),Capacity(16))),
            "network"=>new(null,1.2,"↑ "+MayFinderRateText.Format(128*1024)+"\n↓ "+MayFinderRateText.Format(1.2*1048576),""),
            "storage"=>new(72,72,Capacity(140),""),"processes"=>new(null,2.1,Capacity(2.1),""),_=>new SensorReading(80,80,"80%","80%")
        };
        Show(reading,Enumerable.Range(0,SensorFeed.HistoryLength).Select(i=>34+16*Math.Sin(i*.7)+9*Math.Sin(i*1.9)).ToArray());
    }
    // For the settings page: the tile exactly as the island draws it.
    internal static SensorTile Preview(Settings settings,string id){var tile=new SensorTile(id,MonitorSensors.Get(settings,id));tile.ShowSample();return tile;}
    // Without a color of its own a sensor has the color of the same tile on the desktop.
    internal static Color Tint(string id,string color)=>((SolidColorBrush)UI.Brush(Settings.ValidColor(color)?color:MiniWidgets.Color(id switch{"memory"=>"ram",_=>id}))).Color;
}

internal sealed class SensorLine:FrameworkElement
{
    private readonly Pen pen;private double[] values=[];private double? top;
    internal SensorLine(Color color){pen=new(new SolidColorBrush(color),1.6){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};pen.Freeze();}
    // Without a fixed top the highest point of the last readings is the top.
    internal void Draw(IReadOnlyCollection<double> history,double? highest){values=history.ToArray();top=highest;InvalidateVisual();}
    protected override void OnRender(DrawingContext dc)
    {
        if(values.Length<2||ActualWidth<2||ActualHeight<2)return;
        double scale=Math.Max(top??values.Max(),.001),step=ActualWidth/(SensorFeed.HistoryLength-1),x=ActualWidth-step*(values.Length-1);
        var shape=new StreamGeometry();
        using(var path=shape.Open())for(int i=0;i<values.Length;i++)
        {
            var point=new Point(x+step*i,ActualHeight*(1-Math.Clamp(values[i]/scale,0,1)));
            if(i==0)path.BeginFigure(point,false,false);else path.LineTo(point,true,true);
        }
        shape.Freeze();dc.DrawGeometry(null,pen,shape);
    }
}

public sealed partial class OverlayWindow
{
    private IslandSensors? islandSensors;
    // Isolated previews only: the open Status page with sample figures.
    internal void DiagnosticSensors(){SelectPage("status");UpdateLayout();islandSensors?.ShowSamples();}
}
