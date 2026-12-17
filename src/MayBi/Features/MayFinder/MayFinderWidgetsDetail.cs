using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal sealed partial class MayFinderWidgets
{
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
                panel.Children.Add(next==0?DetailCard(body):Card(body));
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
            if(Current is Grid row)
            {
                Motion.Text((TextBlock)row.Children[0],label);Motion.Text((TextBlock)row.Children[1],value);
            }
            else Replace(Row(label,value));
            next++;
        }
        internal void Meter(double value,bool disk=false,string? tone=null)
        {
            if(Current is ProgressBar meter)
            {
                if(meter.Value!=value)meter.Value=value;
            }
            else
            {
                var color=tone!=null?NetworkTone(tone):disk?(Accessibility.HighContrast?SystemColors.HighlightBrush:MayFinderAppearance.Light?UI.Brush("#5666C8"):MayFinderAppearance.Ink):MayFinderAppearance.Ink;
                var progress=new ProgressBar{Minimum=0,Maximum=100,Value=value,Height=tone!=null?8:6,Background=MayFinderAppearance.Tile,Foreground=color,Margin=new(0,10,0,10)};
                // Keep the disk indicator legible in the light theme, as before.
                if(disk)MayFinderAppearance.Preserve(progress);
                Replace(progress);
            }
            next++;
        }
        // A row with a thin bar under it shows how this item compares with the busiest one.
        internal void Share(string label,string value,double fraction,string tone)
        {
            fraction=System.Math.Clamp(double.IsFinite(fraction)?fraction:0,0,1);
            if(Current is Border{Tag:"share",Child:Grid grid})
            {
                Motion.Text((TextBlock)grid.Children[0],label);Motion.Text((TextBlock)grid.Children[1],value);
                var bar=(Grid)grid.Children[2];bar.ColumnDefinitions[0].Width=new(fraction,GridUnitType.Star);bar.ColumnDefinitions[1].Width=new(1-fraction,GridUnitType.Star);
            }
            else
            {
                var row=new Grid{Margin=new(0,3,0,5)};row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
                row.RowDefinitions.Add(new(){Height=GridLength.Auto});row.RowDefinitions.Add(new(){Height=GridLength.Auto});
                var name=Text(label,12);name.Margin=new(0,0,0,3);name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;
                var amount=Text(value,12,true);amount.Margin=new(10,0,0,3);Grid.SetColumn(amount,1);
                System.Windows.Documents.Typography.SetNumeralAlignment(amount,System.Windows.FontNumeralAlignment.Tabular);
                var bar=new Grid{Height=3};bar.ColumnDefinitions.Add(new(){Width=new(fraction,GridUnitType.Star)});bar.ColumnDefinitions.Add(new(){Width=new(1-fraction,GridUnitType.Star)});
                var track=new Border{CornerRadius=new(1.5),Background=MayFinderAppearance.Tile};Grid.SetColumnSpan(track,2);bar.Children.Add(track);
                bar.Children.Add(new Border{CornerRadius=new(1.5),Background=NetworkTone(tone)});
                Grid.SetRow(bar,1);Grid.SetColumnSpan(bar,2);
                row.Children.Add(name);row.Children.Add(amount);row.Children.Add(bar);
                Replace(new Border{Tag="share",Child=row});
            }
            next++;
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
    private void RenderMetricDetail(StackPanel panel,string key)
    {
        var details=BeginDetails(panel);var card=details.Section();
        card.Caption(Label(key),13,true);card.Caption(Value(key),26,true);
        if(diagnostics)card.Caption("Пример показателей",10);
        if(key=="ram")
        {
            if(snapshot?.Total is ulong total&&snapshot.Available is ulong available)
            {card.Meter(100d*(total-available)/total,tone:"ram");card.Caption("Доступно "+Bytes(available)+" из "+Bytes(total),12);}
            card.End();var processes=details.Section();processes.Caption("Больше всего памяти",13,true);
            var list=snapshot?.Processes??[];double top=list.Count>0?System.Math.Max(1,list.Max(p=>p.WorkingSet)):1;
            foreach(var p in list)processes.Share(p.Name,Bytes(p.WorkingSet),p.WorkingSet/top,"ram");
            if(list.Count==0)processes.Caption("Ожидание данных процессов",12);
            processes.End();var memory=details.Section();memory.Caption("Модули RAM",13,true);
            foreach(string module in modules)memory.Caption(module,12);
            if(modules.Length==0)memory.Caption("Данные модулей недоступны или загружаются",12);
            memory.End();details.End();return;
        }
        if(MetricLoad(key) is double load)card.Meter(System.Math.Clamp(load,0,100),tone:key);
        if(key=="cpu")
        {
            card.End();
            foreach(var cpu in cpuModels)
            {
                var model=details.Section();model.Caption(cpu.Name,13,true);
                model.Pair("Ядра / потоки",$"{cpu.Cores?.ToString()??"—"} / {cpu.Threads?.ToString()??"—"}");model.Pair("Максимальная частота",cpu.MaxClock is double mhz?$"{mhz/1000:0.##} ГГц":"Недоступно");
                model.Caption("Текущая частота здесь не измеряется",11);model.End();
            }
            details.End();return;
        }
        if(key=="gpu")
        {
            var temperature=hardware?.Sensors.FirstOrDefault(s=>s.Type=="Temperature"&&s.Name.Contains("GPU",System.StringComparison.OrdinalIgnoreCase));
            card.Pair("Температура",temperature is {}?HardwareMonitor.SensorValue(temperature):"датчик недоступен");card.End();
            var names=hardware?.GpuModels??[];var gpus=hardware?.Gpus??[];
            for(int i=0;i<System.Math.Max(names.Count,gpus.Count);i++)
            {
                var adapter=details.Section();adapter.Caption(i<names.Count?names[i]:"Видеокарта",13,true);
                if(i<gpus.Count)
                {
                    var gpu=gpus[i];
                    adapter.Pair("Выделенная память",gpu.Dedicated is ulong d?Bytes(d):"Недоступно");adapter.Pair("Общая память",gpu.Shared is ulong sh?Bytes(sh):"Недоступно");
                }
                adapter.End();
            }
            details.End();return;
        }
        card.End();details.End();
    }
}
