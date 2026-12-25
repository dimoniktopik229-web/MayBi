using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

// One file is downloading (approved mockup v3-25, picture mk26-25-island): under the pointer the
// island shows it with a ring and, below it, the last files that have arrived. Several transfers at
// once, and copying, keep the rows with a line of mockup mk28-bars.
public sealed partial class OverlayWindow
{
    internal const int DownloadRows=3;
    private DownloadsPanel? downloadsPanel;

    private ProgressOperation? SingleDownload(IReadOnlyList<ProgressOperation> all)=>all.Count==1&&ContentPlaces.KindOf(all[0])=="downloads"?all[0]:null;
    // The file that has just arrived is in the history as well, so it is not listed twice.
    internal static RecentDownload[] EarlierDownloads(ProgressOperation current,IEnumerable<RecentDownload> history)=>
        history.Where(item=>!string.Equals(item.Name,current.Name,StringComparison.OrdinalIgnoreCase)&&!(current.Path is {Length:>0} path&&string.Equals(item.Path,path,StringComparison.OrdinalIgnoreCase)))
            .Take(DownloadRows-1).ToArray();
    internal static string ArrivedLine(RecentDownload item,DateTime now)
    {
        var at=item.At.LocalDateTime;
        string when=at.Date==now.Date?at.ToString("t",Localization.DisplayCulture):at.Date==now.Date.AddDays(-1)?Localization.Text("Yesterday").ToLower(Localization.DisplayCulture):at.ToString("d MMM",Localization.DisplayCulture);
        return item.Bytes>0?ProgressText.Bytes(item.Bytes)+" · "+when:when;
    }
    // The settings page draws the same panel from its own sample.
    internal static FrameworkElement DownloadsSample(ProgressOperation current,IReadOnlyList<RecentDownload> history,Settings settings)
    {
        var panel=new DownloadsPanel(_=>{},()=>{});panel.Show(current,EarlierDownloads(current,history),ThemePalette.ProgressBrush(settings));return panel;
    }

    private sealed class DownloadsPanel:StackPanel
    {
        private static readonly Brush done=UI.Brush("#5DD97C"),plate=UI.Brush("#335DD97C");
        private readonly TextBlock name=Words(13,FontWeights.SemiBold),detail=Words(11.5,FontWeights.Normal),share=Words(13,FontWeights.SemiBold);
        private readonly ProgressRing ring=new(){Width=28,Height=28,Thickness=3};
        private readonly Border tile=new(),tick;
        private readonly StackPanel arrived=new();
        private readonly Action<string> reveal;
        private string icon="",rows="";
        internal Border Current {get;}
        internal DownloadsPanel(Action<ProgressOperation> open,Action history,Action<string>? reveal=null)
        {
            this.reveal=reveal??(_=>{});
            var header=new DockPanel{Margin=new(0,0,0,5)};
            var all=Words(11.5,FontWeights.Medium);all.Text=Localization.Text("All history");all.Foreground=UI.Muted;
            var link=new Border{Child=all,Background=Brushes.Transparent,Cursor=Cursors.Hand,Padding=new(8,2,0,2)};UI.Named(link,all.Text);
            link.MouseEnter+=(_,_)=>all.Foreground=name.Foreground;link.MouseLeave+=(_,_)=>all.Foreground=UI.Muted;
            link.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;history();};
            var title=Words(13,FontWeights.SemiBold);title.Text=Localization.Text("Downloads");title.VerticalAlignment=VerticalAlignment.Center;
            DockPanel.SetDock(link,Dock.Right);header.Children.Add(link);header.Children.Add(title);Children.Add(header);

            tick=Tick();
            var right=new Grid{Width=30,Height=30,Margin=new(14,0,0,0),Children={ring,tick}};
            share.VerticalAlignment=VerticalAlignment.Center;share.Margin=new(12,0,0,0);System.Windows.Documents.Typography.SetNumeralAlignment(share,FontNumeralAlignment.Tabular);
            Current=Row(tile,name,detail,new StackPanel{Orientation=Orientation.Horizontal,Children={share,right}});
            Current.MouseLeftButtonUp+=(_,e)=>{if(operation!=null){open(operation);e.Handled=true;}};
            Children.Add(Current);Children.Add(arrived);
        }
        private ProgressOperation? operation;
        internal void Show(ProgressOperation current,RecentDownload[] history,Brush tint)
        {
            operation=current;name.Text=current.Name;detail.Text=current.Paused?ProgressText.Detail(current).Replace(Localization.Text("Paused"),"").Trim(' ','·'):ProgressText.RowDetail(current);
            Paint(tile,current,ref icon);
            bool finished=current.State==ProgressOperationState.Completed,running=current.State==ProgressOperationState.Running;
            tick.Visibility=finished?Visibility.Visible:Visibility.Collapsed;
            ring.Visibility=!finished&&current.Fraction!=null?Visibility.Visible:Visibility.Collapsed;ring.Brush=tint;ring.Set(current.Fraction??0);
            share.Text=finished?"":running?ProgressText.Percent(current.Fraction):StateText(current.State);share.Foreground=running?name.Foreground:tint;
            if(running)Current.ToolTip=ProgressText.Detail(current);else Current.ToolTip=null;
            System.Windows.Automation.AutomationProperties.SetName(Current,current.Name+" · "+(running||finished?"":StateText(current.State)+" · ")+ProgressText.Detail(current));
            var now=DateTime.Now;string next=string.Join("\n",history.Select(item=>item.Name+"|"+ArrivedLine(item,now)));
            if(next==rows)return;rows=next;arrived.Children.Clear();
            foreach(var item in history)
            {
                var badge=new Border();string glyph="";
                Paint(badge,new("",item.Source=="Steam"?ProgressSource.Steam:ProgressSource.Browser,item.Name,null,0,null,0,null),ref glyph);
                TextBlock title=Words(13,FontWeights.SemiBold),line=Words(11.5,FontWeights.Normal);title.Text=item.Name;line.Text=ArrivedLine(item,now);
                var row=Row(badge,title,line,Tick());row.Margin=new(0,6,0,0);string path=item.Path;
                if(path.Length>0)row.MouseLeftButtonUp+=(_,e)=>{e.Handled=true;reveal(path);};else row.Cursor=null;
                System.Windows.Automation.AutomationProperties.SetName(row,item.Name+" · "+line.Text+" · "+Localization.Text("Done"));arrived.Children.Add(row);
            }
        }
        private static TextBlock Words(double size,FontWeight weight)
        {
            var text=UI.Text("",size);text.FontFamily=IslandMockupStyle.Font;text.FontWeight=weight;text.TextWrapping=TextWrapping.NoWrap;text.TextTrimming=TextTrimming.CharacterEllipsis;return text;
        }
        private static Border Row(Border badge,TextBlock title,TextBlock line,FrameworkElement right)
        {
            line.Foreground=UI.Muted;line.Margin=new(0,3,0,0);
            badge.Width=badge.Height=32;badge.CornerRadius=new(9);badge.Margin=new(0,0,12,0);badge.VerticalAlignment=right.VerticalAlignment=VerticalAlignment.Center;
            var grid=new Grid{ColumnDefinitions={new(){Width=GridLength.Auto},new(),new(){Width=GridLength.Auto}}};
            var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={title,line}};Grid.SetColumn(words,1);Grid.SetColumn(right,2);
            grid.Children.Add(badge);grid.Children.Add(words);grid.Children.Add(right);
            var row=new Border{Child=grid,Background=Brushes.Transparent,Height=40,Cursor=Cursors.Hand};
            row.MouseEnter+=(_,_)=>row.Opacity=.88;row.MouseLeave+=(_,_)=>row.Opacity=1;return row;
        }
        private static Border Tick()=>new(){Width=30,Height=30,CornerRadius=new(15),Background=plate,Child=StartLineIcons.Fixed("tick",15,done)};
        private static void Paint(Border badge,ProgressOperation operation,ref string shown)
        {
            var (kind,fill)=TransferBadge.For(operation);badge.Background=fill;
            string glyph=kind switch
            {
                "archive"=>"file-archive","image"=>"file-image","film"=>"file-video","music"=>"file-music","tiles"=>"file-app","gamepad"=>"file-game",
                "file-text"=>operation.Name.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase)?"file-pdf":"file-text",_=>"file-any"
            };
            if(shown==glyph)return;shown=glyph;badge.Child=StartLineIcons.Fixed(glyph,17,Brushes.White);
        }
    }
}
