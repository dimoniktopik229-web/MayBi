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
        internal void Meter(double value,bool disk=false)
        {
            if(Current is ProgressBar meter)
            {
                if(meter.Value!=value)meter.Value=value;
            }
            else
            {
                var progress=new ProgressBar{Minimum=0,Maximum=100,Value=value,Height=6,Background=MayFinderAppearance.Tile,Foreground=disk?(Accessibility.HighContrast?SystemColors.HighlightBrush:MayFinderAppearance.Light?UI.Brush("#5666C8"):MayFinderAppearance.Ink):MayFinderAppearance.Ink,Margin=new(0,12,0,12)};
                // Keep the disk indicator legible in the light theme, as before.
                if(disk)MayFinderAppearance.Preserve(progress);
                Replace(progress);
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
    private void RenderMetricDetail(StackPanel panel,string key)
    {
        var details=BeginDetails(panel);var card=details.Section();
        card.Caption(Label(key),13,true);card.Caption(Value(key),26,true);
        if(diagnostics)card.Caption("Пример показателей",10);
        if(key=="ram")
        {
            if(snapshot?.Total is ulong total&&snapshot.Available is ulong available)
            {card.Meter(100d*(total-available)/total);card.Caption("Доступно "+Bytes(available)+" из "+Bytes(total),12);}
            card.End();var processes=details.Section();processes.Caption("Процессы · рабочий набор",13,true);
            foreach(var p in snapshot?.Processes??[])processes.Pair(p.Name,Bytes(p.WorkingSet));
            if(snapshot?.Processes.Count is not >0)processes.Caption("Ожидание данных процессов",12);
            processes.End();var memory=details.Section();memory.Caption("Модули RAM",13,true);
            foreach(string module in modules)memory.Caption(module,12);
            if(modules.Length==0)memory.Caption("Данные модулей недоступны или загружаются",12);
            memory.End();details.End();return;
        }
        if(key=="cpu")
        {
            foreach(var cpu in cpuModels)
            {card.Caption(cpu.Name,12);card.Pair("Ядра / потоки",$"{cpu.Cores?.ToString()??"—"} / {cpu.Threads?.ToString()??"—"}");card.Pair("Максимальная частота",cpu.MaxClock is double mhz?$"{mhz/1000:0.##} ГГц":"Недоступно");}
            card.Caption("Текущая частота и нагрузка процессов здесь не измеряются",11);
        }
        if(key=="gpu")
        {
            foreach(var name in hardware?.GpuModels??[])card.Caption(name,12);
            foreach(var gpu in hardware?.Gpus??[])
            {card.Pair("Выделенная память",gpu.Dedicated is ulong d?Bytes(d):"Недоступно");card.Pair("Общая память",gpu.Shared is ulong s?Bytes(s):"Недоступно");}
            card.Caption("Температура: "+(hardware?.Sensors.FirstOrDefault(s=>s.Type=="Temperature"&&s.Name.Contains("GPU",System.StringComparison.OrdinalIgnoreCase)) is {} sensor?HardwareMonitor.SensorValue(sensor):"датчик недоступен"),12);
        }
        card.End();details.End();
    }
}
