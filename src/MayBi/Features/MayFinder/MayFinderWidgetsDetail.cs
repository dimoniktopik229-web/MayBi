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
                panel.Children.Add(SectionCard(body,next==0));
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
        internal void Caption(string value,double size,bool bold=false,bool muted=false,bool networkFont=false)
        {
            TextBlock caption;
            if(Current is TextBlock text&&text.FontSize==size&&text.FontWeight==(bold?FontWeights.SemiBold:FontWeights.Normal))
            {caption=text;Motion.Text(caption,value);}
            else{caption=Text(value,size,bold);if(size>=20)caption.Margin=new(0,0,0,2);Replace(caption);}
            caption.Foreground=muted?MayFinderAppearance.Muted:MayFinderAppearance.Ink;
            if(networkFont)caption.FontFamily=NetworkFont;
            next++;
        }
        internal void Pair(string label,string value)
        {
            if(Current is Grid{Tag:null} row)
            {
                Motion.Text((TextBlock)row.Children[0],label);Motion.Text((TextBlock)row.Children[1],value);
            }
            else Replace(PairRow(label,value));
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
                var progress=new ProgressBar{Minimum=0,Maximum=100,Value=value,Height=6,Background=tone!=null?Faded(MayFinderAppearance.Ink,.08):MayFinderAppearance.Tile,Foreground=color,Margin=tone!=null?new(0,8,0,6):new(0,10,0,10),BorderThickness=new(0)};
                // Keep the disk indicator legible in the light theme, as before; a toned bar keeps its colour in every theme.
                if(disk||tone!=null)MayFinderAppearance.Preserve(progress);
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
        // The memory card: a ring with the used share inside it, and the amounts beside it.
        internal void Ring(double percent,string used,string total,string free,string? detail,string tone)
        {
            percent=System.Math.Clamp(double.IsFinite(percent)?percent:0,0,100);
            if(Current is not Border{Tag:RingParts parts})
            {
                parts=new RingParts(tone);Replace(parts.Root);
            }
            parts.Set(percent,used,total,free,detail);
            next++;
        }
        // One process: its own icon, a bar for its share of the busiest one, and its amount on the right.
        internal void Process(int pid,string label,string value,double fraction,string tone,bool diagnostics)
        {
            if(Current is not Border{Tag:ProcessParts parts}){parts=new ProcessParts(pid,label,tone,diagnostics);Replace(parts.Root);}
            parts.Set(pid,label,value,fraction);
            next++;
        }
        // Two readings side by side, each with a coloured arrow, like read and write speed.
        internal void Rates(string leftCaption,string leftValue,string leftTone,string rightCaption,string rightValue,string rightTone)
        {
            if(Current is not Border{Tag:RatesParts parts}){parts=new RatesParts(leftCaption,leftTone,rightCaption,rightTone);Replace(parts.Root);}
            Motion.Text(parts.Left,leftValue);Motion.Text(parts.Right,rightValue);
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
    // Mockup A cards: a filled tile with soft corners and no outline.
    private static Border SectionCard(UIElement body,bool first)=>new(){Child=body,Background=MayFinderAppearance.Tile,CornerRadius=new(20),Padding=new(14,12,14,12),Margin=first?new(0):new(0,10,0,0)};
    private static Grid PairRow(string label,string value)
    {
        var grid=new Grid{Margin=new(0,3,0,3)};grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var name=Text(label,12);name.Margin=new(0);name.Foreground=MayFinderAppearance.Muted;grid.Children.Add(name);
        var amount=Text(value,12,true);amount.Margin=new(10,0,0,0);amount.TextWrapping=TextWrapping.NoWrap;Grid.SetColumn(amount,1);grid.Children.Add(amount);
        return grid;
    }
    private static MetricDetailView BeginDetails(StackPanel panel)
    {
        if(panel.Tag is not MetricDetailView details){details=new(panel);panel.Tag=details;}
        details.Begin();return details;
    }
    // Design previews only: show real running programs so their own icons and names can be checked.
    internal void SetProcessFixture(MonitorProcess[] processes)
    {
        if(!diagnostics||snapshot==null)throw new System.InvalidOperationException("Process fixtures require isolated diagnostics.");
        snapshot=snapshot with{Processes=processes};
        foreach(var view in views.ToArray())if(view.Panel.TryGetTarget(out var panel)&&view.Id=="widget-ram")Render(panel,view.Id);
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
        if(key=="ram"&&panel.Tag is not MetricDetailView)
        {
            panel.Loaded-=AlignNetworkScroll;panel.Loaded+=AlignNetworkScroll;
        }
        var details=BeginDetails(panel);var card=details.Section();
        if(key=="ram")
        {
            if(snapshot?.Total is ulong total&&snapshot.Available is ulong available&&total>0)
                card.Ring(100d*(total-available)/total,Bytes(total-available),Localization.Format("of {0}",Bytes(total)),Localization.Format("Free {0}",Bytes(available)),ModuleSummary(),"ram");
            else{card.Caption(Value(key),26,true,networkFont:true);card.Caption(Localization.Text("Waiting for memory data"),11.5,muted:true,networkFont:true);}
            if(diagnostics)card.Caption("Пример показателей",10,muted:true);
            card.End();var processes=details.Section();processes.Caption(Localization.Text("Using the most memory"),13,true,networkFont:true);
            var list=snapshot?.Processes??[];double top=list.Count>0?System.Math.Max(1,list.Max(p=>p.WorkingSet)):1;
            foreach(var p in list)processes.Process(p.Id,p.Name,Bytes(p.WorkingSet),p.WorkingSet/top,"ram",diagnostics);
            if(list.Count==0)processes.Caption(Localization.Text("Waiting for process data"),12,muted:true,networkFont:true);
            processes.End();details.End();return;
        }
        // Processor and graphics card: the load in large figures, a coloured bar, then the hardware.
        card.Caption(Value(key),26,true);
        card.Caption(key=="cpu"?"Загрузка процессора":"Загрузка видеокарты",11.5,muted:true);
        if(MetricLoad(key) is double load)card.Meter(System.Math.Clamp(load,0,100),tone:key);
        if(diagnostics)card.Caption("Пример показателей",10,muted:true);
        if(key=="cpu")
        {
            card.End();
            foreach(var cpu in cpuModels)
            {
                var model=details.Section();model.Caption(cpu.Name,13,true);
                model.Pair("Ядра / потоки",$"{cpu.Cores?.ToString()??"—"} / {cpu.Threads?.ToString()??"—"}");model.Pair("Максимальная частота",cpu.MaxClock is double mhz?$"{mhz/1000:0.##} ГГц":"Недоступно");
                model.Caption("Текущая частота здесь не измеряется",11,muted:true);model.End();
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
                    if(gpu.Utilization is double used&&double.IsFinite(used)){adapter.Pair("Загрузка",$"{used:0}%");adapter.Meter(System.Math.Clamp(used,0,100),tone:"gpu");}
                    adapter.Pair("Выделенная память",gpu.Dedicated is ulong d?Bytes(d):"Недоступно");adapter.Pair("Общая память",gpu.Shared is ulong sh?Bytes(sh):"Недоступно");
                }
                adapter.End();
            }
            details.End();return;
        }
        card.End();details.End();
    }
    // "2 × DDR5 · 6000 МГц" from the per-slot lines, grouped by type and speed.
    private string? ModuleSummary()
    {
        var slots=modules.Select(m=>m.Split(" · ")).Where(p=>p.Length>=4).ToArray();
        if(slots.Length==0)return null;
        var groups=slots.GroupBy(p=>(Type:p[1].Trim(),Speed:p[3].Trim().Split(' ')[0]));
        return string.Join(", ",groups.Select(group=>
        {
            var label=$"{group.Count()} × {group.Key.Type}";
            return int.TryParse(group.Key.Speed,out int mhz)&&mhz>0?label+" · "+Localization.Format("{0} MHz",mhz):label;
        }));
    }
}
