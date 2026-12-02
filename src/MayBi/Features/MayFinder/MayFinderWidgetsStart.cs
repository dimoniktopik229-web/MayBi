using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class MayFinderWidgets
{
    private static readonly string[] StartWidgetKeys=["cpu","ram","gpu","network","disk-activity"];

    // Sampling must not detach the clickable tiles. Keep the controls and their
    // flyout anchors alive, refreshing only the displayed readings.
    internal sealed class StartWidgetsView
    {
        private readonly Dictionary<string,(TextBlock Value,TextBlock? Detail)> tiles=new();

        internal StartWidgetsView(StackPanel panel,IEnumerable<string> enabled,bool diagnostics,Action<string,FrameworkElement?> navigate,MayFinderAppearance.Palette palette=default)
        {
            panel.Children.Clear();
            var keys=enabled.ToArray();
            if(keys.Length==0)return;
            var heading=new DockPanel{Height=22,Margin=new(3,0,3,3)};
            var configure=Icons.Button("settings","Настроить виджеты",()=>{},false,21);
            configure.Click+=(_,_)=>navigate("widgets",configure);
            configure.Width=configure.Height=21;configure.MinHeight=0;configure.Padding=new(4);configure.Tag=new CornerRadius(6);configure.Margin=new(0);configure.Background=Brushes.Transparent;configure.Foreground=palette.Ink;configure.Content=Icons.Create("settings",13,palette.Ink);
            DockPanel.SetDock(configure,Dock.Right);heading.Children.Add(configure);heading.Children.Add(Label("Мониторинг",11));panel.Children.Add(heading);
            if(diagnostics)panel.Children.Add(Label("Пример показателей",10));
            var grid=new UniformGridCompat();
            foreach(string key in keys)
            {
                var body=new StackPanel{Height=51};body.Children.Add(Label(ShortLabel(key),10));
                var value=Label("",16,true);value.TextWrapping=TextWrapping.NoWrap;value.TextTrimming=TextTrimming.CharacterEllipsis;body.Children.Add(value);
                TextBlock? detail=null;
                if(key is "network" or "disk-activity" or "ram")
                {
                    detail=Label("",10);detail.Visibility=Visibility.Collapsed;body.Children.Add(detail);
                }
                foreach(var caption in body.Children.OfType<TextBlock>())caption.Margin=new(0,1,0,1);
                var tile=palette.Card(body,14);tile.Padding=new(12,7,12,7);
                var button=new Button{Content=tile,Padding=new(0),Margin=new(3),Background=Brushes.Transparent,BorderThickness=new(0),HorizontalContentAlignment=HorizontalAlignment.Stretch};
                Motion.Button(button);button.Click+=(_,_)=>navigate("widget-"+key,button);grid.Children.Add(button);
                tiles.Add(key,(value,detail));
            }
            panel.Children.Add(grid);

            TextBlock Label(string text,double size,bool bold=false)
            {
                var label=Text(text,size,bold);label.Foreground=palette.Ink;return label;
            }
        }

        internal void Update(Func<string,string> value,Func<string,string?> detail)
        {
            foreach(var (key,tile) in tiles)
            {
                string next=value(key);if(tile.Value.Text!=next)tile.Value.Text=next;
                if(tile.Detail is not {} text)continue;
                string? caption=detail(key);
                if(caption!=null&&text.Text!=caption)text.Text=caption;
                var visibility=caption==null?Visibility.Collapsed:Visibility.Visible;
                if(text.Visibility!=visibility)text.Visibility=visibility;
            }
        }
    }

    internal static FrameworkElement StartWidgetsPreview(Settings settings,Func<string,string> value,Func<string,string?> detail)
    {
        var panel=new StackPanel();
        var view=new StartWidgetsView(panel,StartWidgetKeys.Where(key=>Enabled(settings,key)),false,(_,_)=>{},MayFinderAppearance.For(settings));
        view.Update(value,detail);return panel;
    }

    private void RenderStartWidgets(StackPanel panel)
    {
        if(panel.Tag is not StartWidgetsView view)
        {
            view=new(panel,StartWidgetKeys.Where(Enabled),diagnostics,navigate);
            panel.Tag=view;
        }
        view.Update(
            key=>key=="network"?"↑ "+Rate(NetworkRates.Upload):key=="disk-activity"?DiskActivityValue():Value(key),
            key=>key switch
            {
                "network"=>"↓ "+Rate(NetworkRates.Download),
                "disk-activity"=>Localization.Text("Active time"),
                "ram" when snapshot?.Total is ulong total=>"из "+Bytes(total),
                _=>null
            });
    }
}
