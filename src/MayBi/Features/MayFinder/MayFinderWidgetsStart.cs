using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class MayFinderWidgets
{
    private static readonly string[] StartWidgetKeys=["cpu","ram","gpu","network","disk-activity"];

    internal static int StartReadings(Settings settings)=>StartWidgetKeys.Count(key=>Enabled(settings,key));
    internal static bool StartReadings(Settings settings,string key)=>Enabled(settings,key);

    // Sampling must not detach the clickable readings. Keep the controls and their
    // flyout anchors alive, refreshing only the displayed numbers and bars.
    internal sealed class StartWidgetsView
    {
        internal const double NarrowWidth=300;
        private readonly Dictionary<string,(TextBlock Value,StartCards.MeterBar? Bar,TextBlock? Detail,Button Button)> tiles=new();

        internal StartWidgetsView(StackPanel panel,IEnumerable<string> enabled,bool diagnostics,Action<string,FrameworkElement?> navigate,MayFinderAppearance.Palette palette=default)
        {
            panel.Children.Clear();
            var keys=enabled.ToArray();
            if(keys.Length==0)return;
            var body=new StackPanel();body.Children.Add(StartCards.Heading("Monitoring",null,null,palette));
            var grid=new UniformGrid{Columns=2,Margin=new(-11,-6,-11,-6)};
            // Beside the recent files the card is narrow: the readings stand under each other.
            grid.SizeChanged+=(_,args)=>{int columns=args.NewSize.Width<NarrowWidth||keys.Length==1?1:2;if(grid.Columns!=columns)grid.Columns=columns;};
            foreach(string key in keys)
            {
                var line=new DockPanel();var value=StartCards.Text("",14,palette.Ink,FontWeights.Bold);value.Margin=new(8,0,0,0);
                DockPanel.SetDock(value,Dock.Right);line.Children.Add(value);line.Children.Add(StartCards.Text(StartLabel(key),14,palette.Ink));
                var content=new StackPanel{Children={line}};StartCards.MeterBar? bar=null;TextBlock? detail=null;
                if(key=="network")
                {
                    detail=StartCards.Text("",13,StartCards.Muted(palette),FontWeights.Normal);detail.HorizontalAlignment=HorizontalAlignment.Right;detail.Visibility=Visibility.Collapsed;content.Children.Add(detail);
                }
                else{bar=(StartCards.MeterBar)StartCards.Bar(0,UI.Brush(key switch{"cpu"=>"#6FA8FF","ram"=>"#5FD08A","gpu"=>"#AE8BFF",_=>"#F7B35A"}),palette);content.Children.Add(bar);}
                var button=StartCards.Plain(StartLabel(key),()=>{},content,10);button.Padding=new(11,6,11,6);
                button.Click+=(_,_)=>navigate("widget-"+key,button);grid.Children.Add(button);
                tiles.Add(key,(value,bar,detail,button));
            }
            body.Children.Add(grid);panel.Children.Add(StartCards.Card(body,palette));
        }

        internal Button this[string key]=>tiles[key].Button;
        internal string Reading(string key)=>tiles[key].Value.Text;
        internal double? Percent(string key)=>tiles[key].Bar?.Percent;

        internal void Update(Func<string,string> value,Func<string,string?> detail)
        {
            foreach(var (key,tile) in tiles)
            {
                string next=value(key);if(tile.Value.Text!=next)tile.Value.Text=next;
                if(tile.Bar is {} bar)bar.Percent=next.EndsWith('%')&&double.TryParse(next[..^1].Trim(),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.CurrentCulture,out double percent)?percent:0;
                string? caption=detail(key);
                if(tile.Detail is {} text)
                {
                    if(caption!=null&&text.Text!=caption)text.Text=caption;
                    var visibility=caption==null?Visibility.Collapsed:Visibility.Visible;
                    if(text.Visibility!=visibility)text.Visibility=visibility;
                }
                else if(!Equals(tile.Button.ToolTip,caption))tile.Button.ToolTip=caption;
            }
        }
    }
    private static string StartLabel(string key)=>Localization.Text(key switch{"cpu"=>"CPU","ram"=>"Memory","gpu"=>"GPU","disk-activity"=>"Drive","network"=>"Network",_=>key});

    internal static FrameworkElement StartWidgetsPreview(Settings settings,Func<string,string> value,Func<string,string?> detail)
    {
        var panel=new StackPanel();
        var view=new StartWidgetsView(panel,StartWidgetKeys.Where(key=>Enabled(settings,key)),false,(_,_)=>{},MayFinderAppearance.For(settings));
        view.Update(value,detail);return panel;
    }

    internal void Configure(FrameworkElement? anchor)=>navigate("widgets",anchor);
    private double? MemoryPercent=>diagnostics?62:snapshot?.Total is ulong total and >0&&snapshot.Available is ulong available?100d*(total-Math.Min(total,available))/total:null;
    private void RenderStartWidgets(StackPanel panel)
    {
        if(panel.Tag is not StartWidgetsView view)
        {
            view=new(panel,StartWidgetKeys.Where(Enabled),diagnostics,navigate);
            panel.Tag=view;
        }
        view.Update(
            key=>key=="network"?"↓ "+Rate(NetworkRates.Download):key=="disk-activity"?DiskActivityValue():key=="ram"&&MemoryPercent is double used?$"{used:0}%":Value(key),
            key=>key switch
            {
                "network"=>"↑ "+Rate(NetworkRates.Upload),
                "disk-activity"=>Localization.Text("Active time"),
                "ram" when snapshot?.Total is ulong total=>Value("ram")+" / "+Bytes(total),
                _=>null
            });
    }
}
