using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Path=System.Windows.Shapes.Path;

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
        return new(double.IsFinite(available.Width)?available.Width:widest,lines.Count==0?0:lines.Count*(SensorTile.Side+Gap)-Gap);
    }
    protected override Size ArrangeOverride(Size size)
    {
        var lines=Lines(size.Width);double y=0;
        foreach(var line in lines)
        {
            double free=size.Width-line.Sum(child=>child.DesiredSize.Width),x=0;
            // Few tiles stay together instead of flying apart; following lines keep the same step.
            double step=line.Count>1?Math.Min(lines.Count>1?Gap:line.Count>3?64:34,Math.Max(Gap,free/(line.Count-1))):0;
            foreach(var child in line){child.Arrange(new(x,y,child.DesiredSize.Width,SensorTile.Side));x+=child.DesiredSize.Width+step;}
            y+=SensorTile.Side+Gap;
        }
        return size;
    }
}

internal sealed class SensorTile:Border
{
    internal const double Side=50,Wide=88;
    // The empty part is nearly black, so the coloured level reads at a glance.
    private static readonly Brush empty=Frozen(Color.FromArgb(0xD9,0x1F,0x21,0x23));
    internal string Id {get;}
    private readonly MonitorSensor sensor;private readonly Border fill;private readonly TextBlock? figure;private readonly SensorLine? line;
    internal SensorTile(string id,MonitorSensor sensor)
    {
        Id=id;this.sensor=sensor;bool figures=sensor.Show is "Clock" or "Amount" or "Speed",graph=sensor.Show=="Graph",wide=sensor.Show=="Speed";
        Width=wide?Wide:Side;Height=Side;CornerRadius=new(14);BorderThickness=new(1);
        Background=empty;SetResourceReference(BorderBrushProperty,"ControlBorder");
        var body=new Grid{Clip=new RectangleGeometry(new Rect(0,0,Width-2,Side-2),13,13)};
        var tint=Tint(sensor.Color);
        fill=new Border{Height=0,VerticalAlignment=VerticalAlignment.Bottom,Background=Frozen(Color.FromArgb(105,tint.R,tint.G,tint.B)),IsHitTestVisible=false};body.Children.Add(fill);
        if(graph){line=new SensorLine(tint){Margin=new(6,22,6,6)};body.Children.Add(line);}
        if(!wide)
        {
            var icon=Glyph(id,figures||graph?16:21);
            if(figures||graph){icon.VerticalAlignment=VerticalAlignment.Top;icon.Margin=new(0,8,0,0);}
            body.Children.Add(icon);
        }
        if(figures)
        {
            figure=UI.Text("—",wide?10:9);figure.SetResourceReference(TextBlock.ForegroundProperty,"ControlText");figure.TextWrapping=TextWrapping.NoWrap;figure.TextAlignment=TextAlignment.Center;
            figure.HorizontalAlignment=HorizontalAlignment.Center;figure.VerticalAlignment=wide?VerticalAlignment.Center:VerticalAlignment.Bottom;figure.Margin=wide?new(0):new(0,0,0,7);
            body.Children.Add(figure);
        }
        Child=body;Show(SensorReading.None,[]);
    }
    internal void Show(SensorReading reading,IReadOnlyCollection<double> history)
    {
        // A desktop PC has no battery and needs no tile for it.
        Visibility=Id=="battery"&&reading.Missing?Visibility.Collapsed:Visibility.Visible;
        if(figure!=null)figure.Text=sensor.Show=="Speed"&&reading.Missing?"↑ —\n↓ —":reading.Text;
        line?.Draw(history,Id=="network"?null:100);
        string text=Localization.Text(MonitorSensors.Title(Id))+" · "+(reading.Detail.Length>0?reading.Detail:Localization.Text("No data"));
        if(!Equals(ToolTip,text)){ToolTip=text;AutomationProperties.SetName(this,text);}
        double height=line!=null?0:Math.Round((Side-2)*Math.Clamp(reading.Percent??0,0,100)/100),old=fill.Height;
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
    internal static Color Tint(string color)=>Settings.ValidColor(color)&&UI.Brush(color) is SolidColorBrush own?own.Color:Color.FromRgb(0x6C,0xD0,0xE8);
    private static Brush Frozen(Color color){var brush=new SolidColorBrush(color);brush.Freeze();return brush;}
    private static FrameworkElement Glyph(string id,double size)
    {
        string? own=id switch
        {
            "processes"=>"M4,5 A1.5,1.5 0 1 1 3.99,5 M4,10.5 A1.5,1.5 0 1 1 3.99,10.5 M4,16 A1.5,1.5 0 1 1 3.99,16 M10,6.5 H21 M10,12 H21 M10,17.5 H21",
            "battery"=>"M4,7 H17 A2,2 0 0 1 19,9 V15 A2,2 0 0 1 17,17 H4 A2,2 0 0 1 2,15 V9 A2,2 0 0 1 4,7 Z M22,10.5 V13.5",
            "network"=>"M3,9.5 A13,13 0 0 1 21,9.5 M6,13 A8.6,8.6 0 0 1 18,13 M9,16.4 A4.3,4.3 0 0 1 15,16.4 M12,19.5 A.5,.5 0 1 1 11.99,19.5",
            _=>null
        };
        string data=own??MayFinderEdgeMonitoring.MetricShape(id switch{"memory"=>"ram","storage"=>"disk",_=>id});
        var icon=new Path{Data=Geometry.Parse(data),StrokeThickness=1.6,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Width=size,Height=size,Stretch=Stretch.Uniform,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
        icon.SetResourceReference(Path.StrokeProperty,"ControlText");return icon;
    }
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
