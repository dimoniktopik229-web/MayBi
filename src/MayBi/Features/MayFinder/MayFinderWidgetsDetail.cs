using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class MayFinderWidgets
{
    private static Brush GaugeTrack=>Accessibility.HighContrast?SystemColors.GrayTextBrush:MayFinderAppearance.Line;
    private static Border MonitoringCard(UIElement content,bool first=false)
    {
        var card=MayFinderAppearance.Card(content);
        card.Background=MayFinderAppearance.Tile;card.Padding=new(12,10,12,10);
        card.Margin=new(0,first?0:8,0,0);
        card.Tag="MonitoringCard";
        return card;
    }

    private static Viewbox FitReading(UIElement child,bool right=false)=>new()
    {
        Child=child,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
        HorizontalAlignment=right?HorizontalAlignment.Right:HorizontalAlignment.Left,
        VerticalAlignment=VerticalAlignment.Center
    };

    // Equal star columns keep all name tracks aligned, independent of the rate or unit.
    private static Grid ProcessGrid()
    {
        var grid=new Grid{Height=64};
        grid.ColumnDefinitions.Add(new(){Width=new GridLength(40)});
        grid.ColumnDefinitions.Add(new(){Width=new GridLength(10)});
        grid.ColumnDefinitions.Add(new());
        grid.ColumnDefinitions.Add(new(){Width=new GridLength(8)});
        grid.ColumnDefinitions.Add(new(){MaxWidth=94});
        return grid;
    }

    private static (TextBlock Name,ShareTrack Track) ProcessLabel(Grid grid,string tone)
    {
        var body=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var name=NetworkText("",12);name.FontWeight=FontWeights.SemiBold;
        name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;
        var track=new ShareTrack(tone){Margin=new(0,6,0,0)};
        body.Children.Add(name);body.Children.Add(track);Grid.SetColumn(body,2);grid.Children.Add(body);
        return(name,track);
    }

    internal sealed class ShareTrack : Grid
    {
        internal readonly string Tone;
        internal ShareTrack(string tone,double height=4)
        {
            Tone=tone;
            Height=height;
            ColumnDefinitions.Add(new());ColumnDefinitions.Add(new());
            var track=new Border{CornerRadius=new(height/2),Background=GaugeTrack};
            SetColumnSpan(track,2);Children.Add(track);
            Children.Add(new Border{CornerRadius=new(height/2),Background=NetworkTone(tone)});
            MayFinderAppearance.Preserve(this);
        }
        internal void SetFraction(double value)
        {
            double fraction=double.IsFinite(value)?Math.Clamp(value,0,1):0;
            ColumnDefinitions[0].Width=new(fraction,GridUnitType.Star);
            ColumnDefinitions[1].Width=new(1-fraction,GridUnitType.Star);
        }
    }

    internal sealed class UsageRing : FrameworkElement
    {
        internal double? Percent {get;private set;}
        private readonly Pen track,active;
        internal UsageRing(string tone,double size)
        {
            Width=Height=size;IsHitTestVisible=false;
            double stroke=size>=80?7:5;
            track=new(GaugeTrack,stroke);
            active=new(NetworkTone(tone),stroke){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        }
        internal void SetPercent(double? value)
        {
            double? next=value is double n&&double.IsFinite(n)?Math.Clamp(n,0,100):null;
            if(next==Percent)return;
            Percent=next;InvalidateVisual();
        }
        protected override void OnRender(DrawingContext dc)
        {
            var center=new Point(ActualWidth/2,ActualHeight/2);
            double radius=(Math.Min(ActualWidth,ActualHeight)-track.Thickness)/2;
            if(radius<=0)return;
            dc.DrawEllipse(null,track,center,radius,radius);
            if(Percent is not double percent||percent<=0)return;
            if(percent>=100){dc.DrawEllipse(null,active,center,radius,radius);return;}
            double angle=percent*Math.PI/50;
            var arc=new StreamGeometry();
            using(var path=arc.Open())
            {
                path.BeginFigure(new(center.X,center.Y-radius),false,false);
                path.ArcTo(new(center.X+radius*Math.Sin(angle),center.Y-radius*Math.Cos(angle)),
                    new(radius,radius),0,percent>50,SweepDirection.Clockwise,true,false);
            }
            arc.Freeze();dc.DrawGeometry(null,active,arc);
        }
    }

    private sealed class GaugeRow : DockPanel
    {
        internal readonly UsageRing Ring;
        internal readonly TextBlock Value,Title,Detail;
        internal readonly string Tone;
        internal GaugeRow(string tone,bool large)
        {
            Tone=tone;Margin=new(0,4,0,4);
            Ring=new(tone,large?88:58);
            var face=new Grid{Margin=new(0,0,12,0)};face.Children.Add(Ring);
            Value=NetworkText("",large?20:13,true);Value.FontWeight=FontWeights.SemiBold;
            var value=FitReading(Value);value.HorizontalAlignment=HorizontalAlignment.Center;
            value.MaxWidth=Ring.Width-(large?22:16);face.Children.Add(value);
            SetDock(face,Dock.Left);Children.Add(face);
            var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            Title=NetworkText("",large?15:13);Title.FontWeight=FontWeights.SemiBold;
            Detail=NetworkText("",12);Detail.Foreground=MayFinderAppearance.Muted;Detail.Margin=new(0,3,0,0);
            labels.Children.Add(Title);labels.Children.Add(Detail);Children.Add(labels);
        }
    }

    private sealed class MemoryProcessRow : Decorator
    {
        internal readonly MayFinderNetworkIcon Icon;
        internal readonly TextBlock ProcessName,Amount;
        internal readonly ShareTrack Track;
        internal readonly int Pid;
        internal MemoryProcessRow(int pid,bool diagnostics)
        {
            Pid=pid;
            var grid=ProcessGrid();Child=grid;
            Icon=new(pid,diagnostics);grid.Children.Add(Icon);
            (ProcessName,Track)=ProcessLabel(grid,"ram");
            Amount=NetworkText("",12,true);Amount.FontWeight=FontWeights.SemiBold;
            var fitted=FitReading(Amount,true);Grid.SetColumn(fitted,4);grid.Children.Add(fitted);
        }
    }

    // A detail panel is sampled for as long as it is open. Retain its cards and
    // matching row controls instead of detaching the entire visual tree on each
    // reading; a changed provider topology can still replace/trim those rows.
    internal sealed class MetricDetailView
    {
        private readonly StackPanel panel;
        private readonly List<MetricDetailSection> sections=new();
        private int next;
        internal MetricDetailView(StackPanel panel){this.panel=panel;panel.Children.Clear();}
        internal void Begin()=>next=0;
        internal MetricDetailSection Section()
        {
            if(next==sections.Count)
            {
                var body=new StackPanel();sections.Add(new(body));
                panel.Children.Add(MonitoringCard(body,next==0));
            }
            var section=sections[next++];section.Begin();return section;
        }
        internal void End()
        {
            while(sections.Count>next){panel.Children.RemoveAt(sections.Count-1);sections.RemoveAt(sections.Count-1);}
        }
    }
    internal sealed class MetricDetailSection
    {
        private readonly StackPanel body;
        private int next;
        internal MetricDetailSection(StackPanel body)=>this.body=body;
        internal void Begin()=>next=0;
        private FrameworkElement? Current=>next<body.Children.Count?body.Children[next] as FrameworkElement:null;
        private void Replace(FrameworkElement element)
        {
            if(next==body.Children.Count)body.Children.Add(element);
            else{body.Children.RemoveAt(next);body.Children.Insert(next,element);}
        }
        internal void Caption(string value,double size,bool bold=false)
        {
            if(Current is TextBlock text&&text.FontSize==size&&text.FontWeight==(bold?FontWeights.SemiBold:FontWeights.Normal))
                Motion.Text(text,value);
            else Replace(Text(value,size,bold));
            next++;
        }
        internal void Pair(string label,string value)
        {
            if(Current is Grid row&&row is not ShareTrack)
            {
                Motion.Text((TextBlock)row.Children[0],label);Motion.Text((TextBlock)row.Children[1],value);
            }
            else Replace(Row(label,value));
            next++;
        }
        internal void Meter(double value,string? tone=null)
        {
            if(Current is not ProgressBar meter)
            {
                meter=new ProgressBar{Minimum=0,Maximum=100,Height=6,BorderThickness=new(0),
                    Background=GaugeTrack,Margin=new(0,6,0,6)};
                MayFinderAppearance.Preserve(meter);Replace(meter);
            }
            meter.Foreground=tone==null?MayFinderAppearance.Ink:NetworkTone(tone);
            if(meter.Value!=value)meter.Value=value;
            next++;
        }
        internal void Scale(double value,string tone)
        {
            if(Current is not ShareTrack meter||meter.Tone!=tone)
            {
                meter=new ShareTrack(tone,6){Margin=new(0,6,0,6)};Replace(meter);
            }
            meter.SetFraction(value/100);next++;
        }
        internal void Gauge(string tone,double? percent,string title,string detail,string? reading=null,bool large=false)
        {
            if(Current is not GaugeRow row||row.Tone!=tone)
            {
                row=new(tone,large);Replace(row);
            }
            row.Ring.SetPercent(percent);
            Motion.Text(row.Value,reading??(row.Ring.Percent is double n?$"{n:0}%":"—"));
            Motion.Text(row.Title,title);Motion.Text(row.Detail,detail);
            row.Detail.Visibility=detail.Length==0?Visibility.Collapsed:Visibility.Visible;
            next++;
        }
        internal void Process(MonitorProcess process,double fraction,bool diagnostics)
        {
            if(Current is not MemoryProcessRow row||row.Pid!=process.Id)
            {
                row=new(process.Id,diagnostics);Replace(row);
            }
            Motion.Text(row.ProcessName,process.Name);Motion.Text(row.Amount,Bytes(process.WorkingSet));
            row.ToolTip=process.Name;row.Icon.Refresh(process.Id);row.Track.SetFraction(fraction);next++;
        }
        internal void ActionRow(string caption,System.Action action)
        {
            if(Current is not Button button||UI.Identity(button)!=caption)Replace(RemovalButton(caption,action));
            next++;
        }
        internal void End()
        {
            while(body.Children.Count>next)body.Children.RemoveAt(body.Children.Count-1);
        }
    }
    private static MetricDetailView BeginDetails(StackPanel panel)
    {
        if(panel.Tag is not MetricDetailView details){details=new(panel);panel.Tag=details;}
        details.Begin();return details;
    }
    private double? MetricLoad(string key)
    {
        if(diagnostics)return key switch{"cpu"=>23,"gpu"=>28,_=>null};
        return key switch
        {
            "cpu"=>snapshot!=null?SystemMonitor.Cpu(snapshot,previous):null,
            "gpu"=>hardware?.Gpus.Where(g=>g.Utilization.HasValue).Select(g=>g.Utilization!.Value).Where(double.IsFinite).DefaultIfEmpty(double.NaN).Max() is double gpu&&double.IsFinite(gpu)?gpu:null,
            _=>null
        };
    }
    private double? MemoryPercent=>snapshot?.Total is ulong total&&total>0&&snapshot.Available is ulong available&&available<=total
        ?100d*(total-available)/total:null;

    private void RenderMetricDetail(StackPanel panel,string key)
    {
        var details=BeginDetails(panel);var card=details.Section();
        if(key=="ram")
        {
            if(MemoryPercent is double used&&snapshot?.Total is ulong total&&snapshot.Available is ulong available)
            {
                card.Gauge("ram",used,Localization.Text("used"),Localization.Format("of {0}",Bytes(total)),large:true);
                card.Pair(Localization.Text("Memory in use"),Bytes(total-available));
                card.Pair(Localization.Text("Available memory"),Bytes(available));
            }
            else card.Caption(Localization.Text("No data"),13,true);
            if(diagnostics)card.Caption(Localization.Text("Synthetic measurements"),10);
            card.End();
            var memory=details.Section();memory.Caption(Localization.Text("Memory modules"),13,true);
            foreach(string module in modules)memory.Caption(module,12);
            if(modules.Length==0)memory.Caption(Localization.Text("Memory module data unavailable or loading"),12);
            memory.End();
            var processes=details.Section();processes.Caption(Localization.Text("Top memory users"),13,true);
            var list=snapshot?.Processes??[];double top=list.Count>0?Math.Max(1,list.Max(p=>p.WorkingSet)):1;
            foreach(var process in list)processes.Process(process,process.WorkingSet/top,diagnostics);
            if(list.Count==0)processes.Caption(Localization.Text("Waiting for process data"),12);
            processes.End();details.End();return;
        }
        card.Caption(Label(key),13,true);card.Caption(Value(key),26,true);
        if(diagnostics)card.Caption(Localization.Text("Synthetic measurements"),10);
        if(MetricLoad(key) is double load)card.Meter(System.Math.Clamp(load,0,100),tone:key);
        if(key=="cpu")
        {
            card.End();
            foreach(var cpu in cpuModels)
            {
                var model=details.Section();model.Caption(cpu.Name,13,true);
                model.Pair(Localization.Text("Cores / threads"),$"{cpu.Cores?.ToString()??"—"} / {cpu.Threads?.ToString()??"—"}");model.Pair(Localization.Text("Maximum frequency"),cpu.MaxClock is double mhz?Localization.Format("{0:0.##} GHz",mhz/1000):Localization.Text("Unavailable"));
                model.Caption(Localization.Text("Current frequency is not measured here"),11);model.End();
            }
            details.End();return;
        }
        if(key=="gpu")
        {
            var temperature=hardware?.Sensors.FirstOrDefault(s=>s.Type=="Temperature"&&s.Name.Contains("GPU",System.StringComparison.OrdinalIgnoreCase));
            card.Pair(Localization.Text("Temperature"),temperature is {}?HardwareMonitor.SensorValue(temperature):Localization.Text("Sensor unavailable"));card.End();
            var names=hardware?.GpuModels??[];var gpus=hardware?.Gpus??[];
            for(int i=0;i<System.Math.Max(names.Count,gpus.Count);i++)
            {
                var adapter=details.Section();adapter.Caption(i<names.Count?names[i]:Localization.Text("GPU"),13,true);
                if(i<gpus.Count)
                {
                    var gpu=gpus[i];
                    adapter.Pair(Localization.Text("Dedicated memory"),gpu.Dedicated is ulong d?Bytes(d):Localization.Text("Unavailable"));adapter.Pair(Localization.Text("Shared memory"),gpu.Shared is ulong sh?Bytes(sh):Localization.Text("Unavailable"));
                }
                adapter.End();
            }
            details.End();return;
        }
        card.End();details.End();
    }
}
