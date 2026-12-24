using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Path=System.IO.Path;

namespace MayBi;

// The page "History and downloads" of mockup v3-25 (mk21-25-history, preview mk26-25-island): what the history takes,
// the last downloads, and what MayBi remembers.
public sealed partial class SettingsWindow
{
    private const int DownloadRows=5;
    private HistoryStage? historyStage;

    private void OrganizationFeaturesSettings()
    {
        historyStage=null;
        var s=Draft;
        var (space,measure)=HistorySpace();
        page.Children.Add(TaggedCard("History size",PageCard("Space¦history",space,
            CardRow("Clear the whole history¦history","The downloaded files themselves stay.",ClearHistoryButton(measure)))));
        page.Children.Add(TaggedCard("Recent downloads",PageCard("Last downloads¦history",
            CardBlock("What was downloaded¦history","From the browser, Steam and the phone.",DownloadList(measure)))));

        Border actionsKept=null!,noticesKept=null!;
        void Rows()
        {
            Depend(actionsKept,s.LocalActivityHistory||s.LocalAppUsageHistory,"Remember actions in MayBi¦history","OrganizationTools","Local activity history","Keep local activity history");
            Depend(noticesKept,s.PersistNotificationHistory,"Remember notifications¦history","OrganizationTools","Saved notification history","Save notification history on this PC");
        }
        actionsKept=CardRow("Keep the actions¦history","",Retention("Activity history retention",s.LocalActivityRetentionDays,days=>s.LocalActivityRetentionDays=days));
        noticesKept=CardRow("Keep the notifications¦history","",Retention("Notification history retention",s.NotificationHistoryRetentionDays,days=>s.NotificationHistoryRetentionDays=days));
        page.Children.Add(TaggedCard("Local activity history",PageCard("Actions and programs¦history",
            CardRow("Remember actions in MayBi¦history","Without file names, note texts and the clipboard.",GestureSwitch("Keep local activity history",s.LocalActivityHistory,on=>{s.LocalActivityHistory=on;Rows();})),
            CardRow("Count the time in programs¦history","Only the names of programs.",GestureSwitch("Keep local app usage totals",s.LocalAppUsageHistory,on=>{s.LocalAppUsageHistory=on;Rows();})),
            actionsKept,
            CardRow("Journal of actions¦history","",StartPill("Open local activity history","Open¦history",()=>app.Tools?.OpenPage("tools-history"))))));
        var notices=new List<UIElement>
        {
            CardRow("Remember notifications¦history","Up to 50 of the latest. Switched off, the saved ones are erased.",GestureSwitch("Save notification history on this PC",s.PersistNotificationHistory,on=>{s.PersistNotificationHistory=on;Rows();})),
            noticesKept
        };
        if(app.Notifications.PersistenceError.Length>0)notices.Add(CardNote(app.Notifications.PersistenceError));
        page.Children.Add(TaggedCard("Saved notification history",PageCard("Notifications¦history",notices.ToArray())));
        Rows();
        page.Children.Add(RareSettings("Rare history settings","5 rare settings: clear one by one, download manager, PC status",PageCard(null,
            CardRow("Erase only the actions¦history","",StartPill("Clear local activity history","Clear¦history",()=>{app.Tools?.LocalJournal.Clear();measure();Accessibility.Announce(status,Localization.Text("History cleared"));})),
            CardRow("Erase only the notifications¦history","",StartPill("Clear MayBi notification history","Clear¦history",()=>{app.Notifications.ClearHistory();measure();Accessibility.Announce(status,Localization.Text("History cleared"));})),
            CardRow("All notifications¦history","",StartPill("Open notifications","Open¦history",app.OpenNotifications)),
            CardRow("Download by a link¦history","",StartPill("Download manager","Open¦history",()=>app.Tools?.OpenPage("tools-downloads"))),
            CardRow("How the computer is doing¦history","",StartPill("Open PC status","Open¦history",()=>app.Tools?.OpenPage("tools-pc-health"))))));
    }

    private ComboBox Retention(string name,int days,Action<int> change)
    {
        int[] choices=[7,30,0];
        // A period set earlier stays in the list while it is in use.
        if(!choices.Contains(days))choices=[..choices.Append(days).OrderBy(value=>value==0?int.MaxValue:value)];
        return StartChoice(name,choices.Select(value=>value switch{0=>Localization.Text("Always¦history"),7=>Localization.Text("7 days¦history"),30=>Localization.Text("30 days¦history"),_=>Localization.Format("{0} days",value)}).ToArray(),
            Array.IndexOf(choices,days),index=>change(choices[index]));
    }

    // One bar for the four kinds of history, with their sizes under it.
    private (Border Row,Action Measure) HistorySpace()
    {
        (string Name,string Color)[] kinds=[("Notifications¦history","#5AA5FF"),("Clipboard¦history","#5BE07F"),("Actions¦history","#B58CFF"),("Downloads¦history","#FFC562")];
        var bar=new Grid{Height=13,Margin=new(0,4,0,10)};AutomationProperties.SetAutomationId(bar,"history-space");
        var legend=new Grid();var sizes=new TextBlock[kinds.Length];
        for(int i=0;i<kinds.Length;i++)
        {
            legend.ColumnDefinitions.Add(new());
            var name=UI.Caption(kinds[i].Name,12.5,SettingsTheme.Bone);name.TextTrimming=TextTrimming.CharacterEllipsis;name.TextWrapping=TextWrapping.NoWrap;
            sizes[i]=UI.Text("",13.5,SettingsTheme.Bone);sizes[i].FontWeight=FontWeights.SemiBold;sizes[i].Margin=new(0,1,0,0);
            var words=new StackPanel{Margin=new(17,0,8,0),Children={name,sizes[i]}};
            var dot=new Ellipse{Width=9,Height=9,Fill=UI.Brush(kinds[i].Color),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new(0,4,0,0)};
            var cell=new Grid{Children={dot,words}};Grid.SetColumn(cell,i);legend.Children.Add(cell);
        }
        var row=CardBlock("History size¦history","Everything is kept on this computer only.",new StackPanel{Children={bar,legend}});
        var title=SettingTree(row).OfType<TextBlock>().First();
        void Measure()
        {
            var size=app.Tools?.MeasureHistory()??default;
            long[] bytes=[size.Notifications,size.Clipboard,size.Activity,size.Downloads];
            title.Text=size.Total==0?Localization.Text("The history is empty¦history"):Localization.Format("The history takes {0}",ProgressText.Bytes(size.Total));
            bar.Children.Clear();bar.ColumnDefinitions.Clear();
            var present=Enumerable.Range(0,bytes.Length).Where(i=>bytes[i]>0).ToArray();
            if(present.Length==0)bar.Children.Add(new Border{Background=SettingsTheme.Line,CornerRadius=new(6.5)});
            for(int n=0;n<present.Length;n++)
            {
                int i=present[n];
                bar.ColumnDefinitions.Add(new(){Width=new(bytes[i],GridUnitType.Star),MinWidth=10});
                var part=new Border{Background=UI.Brush(kinds[i].Color),Margin=new(0,0,n==present.Length-1?0:3,0),
                    CornerRadius=new(n==0?6.5:0,n==present.Length-1?6.5:0,n==present.Length-1?6.5:0,n==0?6.5:0)};
                Grid.SetColumn(part,n);bar.Children.Add(part);
            }
            for(int i=0;i<bytes.Length;i++)sizes[i].Text=ProgressText.Bytes(bytes[i]);
            AutomationProperties.SetName(bar,title.Text+": "+string.Join(", ",kinds.Select((kind,i)=>Localization.Text(kind.Name)+" "+sizes[i].Text)));
        }
        Measure();
        return(row,Measure);
    }

    // Clearing cannot be undone, so the button asks once more in its own place.
    private Button ClearHistoryButton(Action measure)
    {
        Button button=null!;bool sure=false;
        void Paint()=>button.Content=Localization.Text(sure?"Erase for good?¦history":"Clear¦history");
        button=StartPill("Clear all history","Clear¦history",()=>
        {
            if(sure){app.Tools?.ClearAllHistory();measure();Accessibility.Announce(status,Localization.Text("History cleared"));}
            sure=!sure;Paint();
        });
        AutomationProperties.SetAutomationId(button,"history-clear");
        button.LostKeyboardFocus+=(_,_)=>{sure=false;Paint();};
        return button;
    }

    // Downloads running now come first, then the finished ones.
    private StackPanel DownloadList(Action measure)
    {
        var list=new StackPanel();AutomationProperties.SetAutomationId(list,"history-downloads");
        var live=new Dictionary<string,(TextBlock Line,TextBlock Share,Action<double> Ring)>();
        string shown="?";
        void Fill()
        {
            var running=RunningDownloads();
            var finished=(app.Tools?.RecentDownloads.Items??[]).Take(Math.Max(0,DownloadRows-running.Length)).ToArray();
            string now=string.Join('|',running.Select(item=>item.Id+item.Name))+"#"+string.Join('|',finished.Select(item=>item.Name+item.At.Ticks));
            if(now!=shown)
            {
                shown=now;live.Clear();list.Children.Clear();
                foreach(var item in running)
                {
                    var (ring,set)=OverlayWindow.TransferRing(UI.Brush("#5AA5FF"),26);
                    var share=UI.Text("",13,SettingsTheme.Bone);share.FontWeight=FontWeights.SemiBold;share.VerticalAlignment=VerticalAlignment.Center;share.Margin=new(10,0,2,0);share.MinWidth=38;share.TextAlignment=TextAlignment.Right;
                    var line=DownloadLine("");
                    list.Children.Add(DownloadRow(DownloadKind(item.Source==ProgressSource.Steam?"Steam":"",item.Name),item.Name,line,new StackPanel{Orientation=Orientation.Horizontal,Children={ring,share}}));
                    live[item.Id]=(line,share,set);
                }
                foreach(var item in finished)
                {
                    var tick=new Grid{Width=26,Height=26,Margin=new(12,0,0,0),VerticalAlignment=VerticalAlignment.Center,Children={new Ellipse{Fill=UI.Brush("#385BE07F")},new System.Windows.Shapes.Path{Data=Geometry.Parse("M 8,13.5 11.5,17 18,9.5"),Stroke=UI.Brush("#5BE07F"),StrokeThickness=1.8,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round}}};
                    var end=new StackPanel{Orientation=Orientation.Horizontal};
                    if(item.Path.Length>0)
                    {
                        var show=StartPill(Localization.Format("Show {0} in its folder",item.Name),"Show in folder",()=>app.Tools?.ShowDownload(item));
                        AutomationProperties.SetName(show,Localization.Format("Show {0} in its folder",item.Name));
                        // The file may be gone by now; then there is nothing to show.
                        show.IsEnabled=app.DiagnosticMode||File.Exists(item.Path);end.Children.Add(show);
                    }
                    end.Children.Add(tick);
                    var facts=new List<string>{Localization.Text(item.Source=="Phone"?"From the phone¦history":item.Source)};
                    if(item.Bytes>0)facts.Add(ProgressText.Bytes(item.Bytes));
                    facts.Add(DownloadTime(item.At,DateTimeOffset.Now));
                    list.Children.Add(DownloadRow(DownloadKind(item.Source,item.Name),item.Name,DownloadLine(string.Join(" · ",facts)),end));
                }
                if(list.Children.Count==0)
                {
                    var none=UI.Caption("Nothing yet. New downloads will appear here by themselves.",12.5,SettingsTheme.Quiet);none.TextWrapping=TextWrapping.Wrap;none.HorizontalAlignment=HorizontalAlignment.Left;
                    list.Children.Add(none);
                }
                measure();
            }
            foreach(var item in running)
            {
                var (line,share,ring)=live[item.Id];
                line.Text=ProgressText.SourceName(item.Source,item.Verb)+" · "+ProgressText.Detail(item);share.Text=ProgressText.Percent(item.Fraction);ring(item.Fraction??0);
            }
            ShowHistoryStage();
        }
        list.Loaded+=(_,_)=>
        {
            if(app.Progress is {} progress){progress.Changed-=Fill;progress.Changed+=Fill;}
            if(app.Tools is {} tools){tools.RecentDownloads.Changed-=Fill;tools.RecentDownloads.Changed+=Fill;}
            Fill();
        };
        list.Unloaded+=(_,_)=>
        {
            if(app.Progress is {} progress)progress.Changed-=Fill;
            if(app.Tools is {} tools)tools.RecentDownloads.Changed-=Fill;
        };
        Fill();
        return list;
    }

    private ProgressOperation[] RunningDownloads()=>(app.Progress?.Operations??[]).Where(item=>item.Source is ProgressSource.Steam or ProgressSource.Browser or ProgressSource.MayBi&&!item.Terminal).Take(DownloadRows).ToArray();

    private static TextBlock DownloadLine(string text)
    {
        var line=UI.Text(text,11.5,SettingsTheme.Quiet);line.Margin=new(0,2,0,0);line.TextWrapping=TextWrapping.NoWrap;line.TextTrimming=TextTrimming.CharacterEllipsis;
        return line;
    }

    private static Border DownloadRow(string kind,string title,TextBlock line,FrameworkElement end)
    {
        var badge=RowBadge(kind);badge.VerticalAlignment=VerticalAlignment.Center;badge.Margin=new(0,0,12,0);
        var name=UI.Text(title,13,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;name.ToolTip=title;
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={name,line}};
        end.VerticalAlignment=VerticalAlignment.Center;end.Margin=new(12,0,0,0);
        var body=new DockPanel();DockPanel.SetDock(badge,Dock.Left);DockPanel.SetDock(end,Dock.Right);
        foreach(var part in new UIElement[]{badge,end,words})body.Children.Add(part);
        var row=new Border{Child=body,CornerRadius=new(12),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=Accessibility.HighContrast?SystemColors.WindowBrush:SettingsTheme.CardRaised,Padding=new(12,8,12,8),Margin=new(0,0,0,8),MinHeight=52};
        MayFinderAppearance.Preserve(row);
        return row;
    }

    // The badge follows what the file is.
    private static string DownloadKind(string source,string name)=>source=="Steam"?"Game file¦history":Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".zip" or ".rar" or ".7z" or ".tar" or ".gz"=>"Archive¦history",".pdf"=>"PDF file¦history",
        ".jpg" or ".jpeg" or ".png" or ".gif" or ".webp" or ".heic" or ".bmp"=>"Picture¦history",
        ".mp4" or ".mkv" or ".mov" or ".avi" or ".webm"=>"Video¦history",".mp3" or ".flac" or ".wav" or ".ogg" or ".m4a"=>"Music¦history",
        ".exe" or ".msi" or ".msix"=>"Program¦history",_=>"File¦history"
    };

    internal static string DownloadTime(DateTimeOffset at,DateTimeOffset now)
    {
        var local=at.ToLocalTime();string time=local.ToString("HH:mm");
        return (now.ToLocalTime().Date-local.Date).Days switch
        {
            0=>Localization.Format("today at {0}",time),1=>Localization.Text("yesterday¦history"),_=>local.ToString("d MMMM",Localization.DisplayCulture)
        };
    }

    // ---- Preview

    private void ShowHistoryStage()
    {
        if(current!="OrganizationTools")return;
        historyStage??=new(app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter);
        historyStage.Scene.Height=CardSceneHeight;
        historyStage.Show(Draft,RunningDownloads(),app.Tools?.RecentDownloads.Items??[]);
        PublishEffectsScene(historyStage.Scene,"History and downloads");
    }

    // The island while a file is downloading: closed on the left, under the pointer on the right.
    private sealed class HistoryStage
    {
        private readonly bool assistant,character;
        private readonly Canvas desk=new();
        private Settings shown=new();
        private ProgressOperation[] transfers=[];
        internal CardScene Scene {get;}

        internal HistoryStage(bool assistant,bool character)
        {
            this.assistant=assistant;this.character=character;
            Scene=new CardScene(desk){Background=Brushes.Transparent,OwnCaption=true};
            AutomationProperties.SetAutomationId(Scene,"settings-history-preview");
            Scene.Stage.SizeChanged+=(_,args)=>{if(args.WidthChanged)Draw();};
        }

        internal void Show(Settings s,ProgressOperation[] running,IReadOnlyList<RecentDownload> finished)
        {
            shown=s;
            ProgressOperation Done(string id,string name,long bytes,ProgressSource source)=>new(id,source,name,1,bytes,bytes,0,null,State:ProgressOperationState.Completed);
            const long mb=1024*1024;
            // Real downloads when there are any; otherwise a sample.
            var list=running.Take(3).ToList();
            if(list.Count==0)list.Add(new("sample-zip",ProgressSource.Browser,Localization.Text("Sunset_wallpaper.zip¦history"),.34,38*mb,112*mb,3.7*mb,20));
            list.AddRange(finished.Take(3-list.Count).Select((item,i)=>Done("recent"+i,item.Name,item.Bytes,item.Source=="Steam"?ProgressSource.Steam:ProgressSource.Browser)));
            if(list.Count<3)list.Add(Done("sample-pdf",Localization.Text("Contract.pdf¦history"),(long)(2.4*mb),ProgressSource.Browser));
            if(list.Count<3)list.Add(Done("sample-jpg",Localization.Text("holiday_photo.jpg¦tools"),(long)(4.2*mb),ProgressSource.Browser));
            transfers=list.ToArray();Draw();
        }

        private static StackPanel DownloadsPanel(ProgressOperation[] transfers)
        {
            var head=new DockPanel{Margin=new(0,0,0,6)};
            var all=UI.Text(Localization.Text("All history¦history"),11,Brushes.White);all.Opacity=.62;DockPanel.SetDock(all,Dock.Right);
            var title=UI.Text(Localization.Text("Downloads¦history"),12,Brushes.White);title.FontWeight=FontWeights.SemiBold;
            head.Children.Add(all);head.Children.Add(title);
            var panel=new StackPanel{Children={head}};
            foreach(var item in transfers)
            {
                bool running=item.State==ProgressOperationState.Running;
                var badge=RowBadge(DownloadKind(item.Source==ProgressSource.Steam?"Steam":"",item.Name));
                badge.LayoutTransform=new ScaleTransform(26/SettingsBadgeArt.Size,26/SettingsBadgeArt.Size);badge.VerticalAlignment=VerticalAlignment.Center;badge.Margin=new(0,0,10,0);
                var name=UI.Text(item.Name,11.5,Brushes.White);name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;
                var facts=new List<string>();
                if(running&&item.Total is long total&&total>0)
                {
                    facts.Add(Localization.Format("{0} of {1}",ProgressText.BytesIn(item.Done,total),ProgressText.Bytes(total)));
                    if(item.SecondsRemaining is double left)facts.Add(ProgressText.TimeWords(left));
                }
                else
                {
                    if(item.Done>0)facts.Add(ProgressText.Bytes(item.Done));
                    // The two made-up files carry the times of the mockup.
                    if(item.Id=="sample-pdf")facts.Add(new DateTime(2000,1,1,11,2,0).ToString("HH:mm"));
                    else if(item.Id=="sample-jpg")facts.Add(Localization.Text("yesterday¦history"));
                }
                var line=UI.Text(string.Join(" · ",facts),10,Brushes.White);line.Opacity=.62;line.TextWrapping=TextWrapping.NoWrap;line.TextTrimming=TextTrimming.CharacterEllipsis;
                var end=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new(10,0,0,0)};
                if(running)
                {
                    var share=UI.Text(ProgressText.Percent(item.Fraction),11.5,Brushes.White);share.FontWeight=FontWeights.SemiBold;share.VerticalAlignment=VerticalAlignment.Center;share.Margin=new(0,0,10,0);
                    var (ring,set)=OverlayWindow.TransferRing(UI.Brush("#5AA5FF"),22);set(item.Fraction??0);
                    end.Children.Add(share);end.Children.Add(ring);
                }
                else end.Children.Add(new Grid{Width=22,Height=22,Children={new Ellipse{Fill=UI.Brush("#385BE07F")},new System.Windows.Shapes.Path{Data=Geometry.Parse("M 6.5,11.5 9.5,14.5 15.5,8"),Stroke=UI.Brush("#5BE07F"),StrokeThickness=1.6,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round}}});
                var row=new DockPanel{Height=36};DockPanel.SetDock(badge,Dock.Left);DockPanel.SetDock(end,Dock.Right);
                row.Children.Add(badge);row.Children.Add(end);row.Children.Add(new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={name,line}});
                panel.Children.Add(row);
            }
            System.Windows.Documents.TextElement.SetFontFamily(panel,IslandMockupStyle.Font);
            return panel;
        }

        private void Draw()
        {
            double width=Scene.Stage.ActualWidth;if(width<100||transfers.Length==0)return;
            desk.Children.Clear();
            var bare=shown.CopyForPreview();
            // The transfer takes the place of the clock and the music.
            bare.ClosedMediaContent="None";bare.ShowDate=false;bare.Widgets=shown.Widgets.Select(widget=>new WidgetSetting{Id=widget.Id,Enabled=false}).ToList();
            var (closed,size)=ClosedWeatherIsland(bare,false,assistant,character);
            bool notch=closed.Children.OfType<IslandSurface>().First().Notch;
            closed.Children.Add(OverlayWindow.ClosedTransferSample(transfers.Where(item=>item.State==ProgressOperationState.Running).ToArray(),shown,size,notch,assistant&&character?IslandPanelPresentation.CharacterSize(size.Height)+20:0));

            double open=Math.Clamp(shown.HoverWidth,330,430);
            // The open island lists the files as mockup v3-25 does.
            var rows=DownloadsPanel(transfers);
            rows.Width=open-36;rows.Measure(new(rows.Width,double.PositiveInfinity));
            double height=Math.Ceiling(rows.DesiredSize.Height)+24;
            rows.HorizontalAlignment=HorizontalAlignment.Center;rows.VerticalAlignment=VerticalAlignment.Top;rows.Margin=new(0,12,0,0);
            var peek=OpenWeatherIsland(shown,new(open,height),rows);
            if(!Accessibility.HighContrast)
            {
                // The colour of the cover glows from the lower edge, inside the contour of the island.
                var surface=peek.Children.OfType<IslandSurface>().First();
                var light=new RadialGradientBrush{Center=new(.3,1.1),GradientOrigin=new(.3,1.1),RadiusX=.75,RadiusY=.7};
                light.GradientStops.Add(new(Color.FromArgb(0x73,0x2F,0xB5,0xD0),0));light.GradientStops.Add(new(Color.FromArgb(0x33,0xD9,0x9A,0x2B),.6));light.GradientStops.Add(new(Color.FromArgb(0,0xD9,0x9A,0x2B),1));light.Freeze();
                var glow=new Border{Background=light,Clip=surface.Contour};
                surface.ContourChanged+=()=>glow.Clip=surface.Contour;
                peek.Children.Insert(1,glow);
            }
            double scale=Math.Min(1,(CardScene.DesignHeight-14)/height);
            if(scale<1)peek.LayoutTransform=new ScaleTransform(scale,scale);

            // Both islands stand clear of the preview's own buttons on the right.
            double gap=Math.Max(24,(width-120-size.Width-open*scale)/3),left=gap;
            Put(desk,closed,left,0);
            var words=CardScene.Line("While a file is downloading¦history",12.5);words.Width=size.Width+40;words.TextAlignment=TextAlignment.Center;Put(desk,words,left-20,size.Height+12);
            Put(desk,peek,left+size.Width+gap,0);
        }
    }
}
