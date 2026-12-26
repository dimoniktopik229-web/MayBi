using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

// The "Clock & system" page of mockup v3-21: the clock as four pictures, and every sensor of the island with its own settings.
public sealed partial class SettingsWindow
{
    private CardScene? systemStage;
    private string? openSensor="cpu";

    private void SystemSettings()
    {
        var s=Draft;
        var tiles=new List<(Func<bool> Chosen,Button Tile)>();
        var grid=new UniformGrid{Columns=4};
        CheckBox? date=null;
        void PaintClock()
        {
            foreach(var (chosen,tile) in tiles)MarkTile(tile,chosen());
            ShowSystemStage();
        }
        foreach(var (id,label,note,big,small,chosen,choose) in new (string,string,string?,string,string,Func<bool>,Action)[]
        {
            ("time","Time only¦clock",null,"12:30","",()=>s.Clock24Hour&&!s.ClockSeconds&&!s.ShowDate,()=>{s.Clock24Hour=true;s.ClockSeconds=false;s.ShowDate=false;}),
            ("seconds","With seconds¦clock",null,"12:30",":48",()=>s.Clock24Hour&&s.ClockSeconds,()=>{s.Clock24Hour=true;s.ClockSeconds=true;}),
            ("date","With the date¦clock",null,"12:30","date",()=>s.Clock24Hour&&!s.ClockSeconds&&s.ShowDate,()=>{s.Clock24Hour=true;s.ClockSeconds=false;s.ShowDate=true;}),
            ("half","12 hours¦clock","AM and PM","12:30","PM",()=>!s.Clock24Hour,()=>s.Clock24Hour=false)
        })
        {
            var tile=PetTile(ClockSpecimen(big,small),label,note,chosen(),()=>
            {
                choose();if(date!=null)date.IsChecked=s.ShowDate;Save();PaintClock();
            },captionLeft:true);
            AutomationProperties.SetAutomationId(tile,"system-clock:"+id);
            tiles.Add((chosen,tile));grid.Children.Add(tile);
        }
        date=GestureSwitch("Date in the open island",s.ShowDate,value=>{s.ShowDate=value;PaintClock();});
        page.Children.Add(TaggedCard("Clock",PageCard("Clock¦system",
            CardBlock("How to show the time","Press an option.",grid),
            CardRow("Date in the open island","",date))));

        var sensors=new StackPanel();
        var texts=new List<(string Id,SensorTile Tile,TextBlock Status)>();
        var often=StartChoice("Refresh readings",["Every second","Every 3 seconds","Every 10 seconds¦short"],Math.Max(0,Array.IndexOf(MonitorSensors.Seconds,s.MonitorSeconds)),
            index=>{s.MonitorSeconds=MonitorSensors.Seconds[index];PaintSensors();});
        ShowSegments(often);
        var list=CardBlock("Sensors in the island","Each one has its own settings.",sensors);
        page.Children.Add(TaggedCard("Monitor details",PageCard("About the computer¦system",list,
            CardRow(RowLayout(RowHeading(RowBadge("Refresh readings"),RowTitle("Refresh readings"),"The more often, the more exact. The less often, the lighter for the computer."),often,pills:true)))));
        // What the page of the mockup does not show stays here: the tabs of the separate monitor window and seconds with 12 hours.
        page.Children.Add(TaggedCard("Monitor details",new Border{Child=RareSettings("Rare clock and monitor settings","4 rare settings: the monitor window tabs and seconds¦system",
            PageCard(null,
                CardRow("Show seconds in Status","",GestureSwitch("Show seconds in Status",s.ClockSeconds,value=>{s.ClockSeconds=value;PaintClock();})),
                CardRow("Network transfer rates","",GestureSwitch("Network transfer rates",s.MonitorNetwork,value=>s.MonitorNetwork=value)),
                CardRow("Storage capacity","",GestureSwitch("Storage capacity",s.MonitorStorage,value=>s.MonitorStorage=value)),
                CardRow("Processes by memory","",GestureSwitch("Processes by memory",s.MonitorProcesses,value=>s.MonitorProcesses=value))))}));

        void Read()
        {
            foreach(var (id,tile,status) in texts)
            {
                var reading=app.Tools?.Sensors?.Reading(id)??SensorReading.None;
                if(reading.Missing){tile.ShowSample();status.Text=app.DiagnosticMode?SensorExample(id):Localization.Text("No data");}
                else{tile.Show(reading,app.Tools.Sensors.History(id));status.Text=id=="cpu"?Localization.Format("Now {0}",FormattableString.Invariant($"{reading.Percent:0}\u00A0%")):reading.Detail;}
            }
        }
        void PaintSensors()
        {
            sensors.Children.Clear();texts.Clear();
            foreach(string id in MonitorSensors.Ids)sensors.Children.Add(SensorCard(id,texts,PaintSensors));
            Read();ShowSystemStage();
        }
        sensors.Loaded+=(_,_)=>
        {
            if(app.Tools?.Sensors==null)return;
            app.Tools.Sensors.Updated-=Read;app.Tools.Sensors.Updated+=Read;app.Tools.Sensors.Watch(sensors,true);
        };
        sensors.Unloaded+=(_,_)=>{if(app.Tools?.Sensors==null)return;app.Tools.Sensors.Updated-=Read;app.Tools.Sensors.Watch(sensors,false);};
        PaintSensors();
    }

    private Border SensorCard(string id,List<(string,SensorTile,TextBlock)> texts,Action repaint)
    {
        var s=Draft;var sensor=MonitorSensors.Get(s,id);bool open=openSensor==id;
        var tile=SensorTile.Preview(s,id);
        // The tile without the figure under it: the line beside says it. The network one shows its sign, not the rates.
        var sign=id=="network"?new SensorTile(id,new MonitorSensor{Show="Amount",Color=sensor.Color}):null;sign?.ShowSample();
        var picture=new Border{Child=sign??tile,Height=SensorTile.Side,ClipToBounds=true,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,12,0)};
        var name=UI.Caption(MonitorSensors.Title(id),13,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;
        var status=UI.Caption("",11.5,SettingsTheme.Quiet);
        texts.Add((id,tile,status));
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={name,status}};
        var setUp=PagePill("Set up¦sensor",()=>{openSensor=open?null:id;repaint();});
        AutomationProperties.SetAutomationId(setUp,"sensor-set:"+id);
        AutomationProperties.SetName(setUp,Localization.Text("Set up¦sensor")+" · "+Localization.Text(MonitorSensors.Title(id)));
        setUp.Margin=new(0,0,12,0);
        var on=GestureSwitch(MonitorSensors.Title(id),sensor.On,value=>{MonitorSensors.Edit(s,id).On=value;ShowSystemStage();});
        AutomationProperties.SetAutomationId(on,"sensor-on:"+id);
        var head=new DockPanel{LastChildFill=true};
        DockPanel.SetDock(picture,Dock.Left);head.Children.Add(picture);
        DockPanel.SetDock(on,Dock.Right);head.Children.Add(on);
        DockPanel.SetDock(setUp,Dock.Right);head.Children.Add(setUp);
        head.Children.Add(words);
        var body=new StackPanel{Children={head}};
        if(open)
        {
            void Line(string label,FrameworkElement control)
            {
                var text=UI.Caption(label,12.5,SettingsTheme.Bone);text.VerticalAlignment=VerticalAlignment.Center;
                var line=new DockPanel{Margin=new(SensorTile.Side+12,8,0,0),MinHeight=34};
                control.HorizontalAlignment=HorizontalAlignment.Right;DockPanel.SetDock(control,Dock.Right);line.Children.Add(control);line.Children.Add(text);
                body.Children.Add(line);
            }
            var shows=MonitorSensors.Shows(id);
            if(shows.Length>1)
            {
                var show=StartChoice("What the sensor shows",shows.Select(value=>value+"¦sensor").ToArray(),Math.Max(0,Array.IndexOf(shows,sensor.Show)),
                    index=>{MonitorSensors.Edit(s,id).Show=shows[index];repaint();});
                ShowSegments(show);Line("What to show¦sensor",show);
            }
            var colors=new StackPanel{Orientation=Orientation.Horizontal};
            foreach(string color in MonitorSensors.Colors)
            {
                string value=color;
                // A sensor's usual color may repeat one of the palette: one dot is enough.
                if(value.Length>0&&value!=sensor.Color&&SensorTile.Tint(id,value)==SensorTile.Tint(id,""))continue;
                var dot=new Border{Width=20,Height=20,CornerRadius=new(10),Background=new SolidColorBrush(SensorTile.Tint(id,value))};
                var ring=new Border{Child=dot,CornerRadius=new(14),BorderThickness=new(2),Padding=new(2),BorderBrush=sensor.Color==value?SettingsTheme.Bone:Brushes.Transparent};
                var swatch=UI.Button("",()=>{MonitorSensors.Edit(s,id).Color=value;Save();repaint();});
                swatch.Content=ring;swatch.Padding=new(0);swatch.MinWidth=0;swatch.MinHeight=30;swatch.Margin=new(2,0,0,0);
                swatch.Background=Brushes.Transparent;swatch.BorderThickness=new(0);
                AutomationProperties.SetName(swatch,value.Length==0?Localization.Text("Usual color¦sensor"):value);
                MayFinderAppearance.Preserve(swatch);colors.Children.Add(swatch);
            }
            Line("Color¦sensor",colors);
            string unit=MonitorSensors.WarnUnit(id);
            var limits=(id=="battery"?new double[]{0,10,15,20,30}:unit=="%"?[0,70,80,90,95]:unit=="GB"?[0,2,4,8]:[0,1,5,10,50]).Append(sensor.WarnAbove).Distinct().OrderBy(value=>value).ToArray();
            var warn=StartChoice("Warning of the sensor",limits.Select(value=>value==0?"Do not warn¦sensor":unit=="%"?value.ToString("0",CultureInfo.InvariantCulture)+" %":
                value.ToString("0.#",Localization.DisplayCulture)+" "+Localization.Text(unit)).ToArray(),Array.IndexOf(limits,sensor.WarnAbove),index=>MonitorSensors.Edit(s,id).WarnAbove=limits[index]);
            warn.MinWidth=190;warn.MinHeight=34;
            Line(MonitorSensors.WarnsBelow(id)?"Warn if below¦sensor":"Warn if above¦sensor",warn);
            var often=StartChoice("How often the sensor refreshes",["1 s¦sensor","3 s¦sensor","10 s¦sensor"],Math.Max(0,Array.IndexOf(MonitorSensors.Seconds,MonitorSensors.Interval(s,sensor))),
                index=>MonitorSensors.Edit(s,id).Seconds=MonitorSensors.Seconds[index]);
            ShowSegments(often);Line("How often to refresh¦sensor",often);
        }
        return new Border{Child=body,Padding=new(12,10,12,open?14:10),Margin=new(0,0,0,8),CornerRadius=new(12),BorderThickness=new(1),
            BorderBrush=open?SettingsTheme.NeutralAccent:SettingsTheme.LineSoft,Background=SettingsTheme.CardRaised};
    }

    // What the mockup writes under each sensor, for pictures taken without real readings.
    private static string SensorExample(string id)
    {
        string Capacity(double gb)=>MayFinderRateText.Capacity(gb*1073741824);
        return id switch
        {
            "cpu"=>Localization.Format("Now {0}","34\u00A0%"),"memory"=>Localization.Format("{0} of {1}",Capacity(9.8),Capacity(16)),
            "network"=>MayFinderRateText.Format(1.2*1048576),"storage"=>Localization.Format("{0} free¦sensor",Capacity(140)),
            "processes"=>"Chrome, "+Capacity(2.1),_=>"80\u00A0%"
        };
    }

    private static Border ClockSpecimen(string time,string small)
    {
        var face=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
        var line=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
        line.Children.Add(new TextBlock{Text=time,FontSize=22,FontWeight=FontWeights.Bold,Foreground=Brushes.White});
        if(small.StartsWith(':'))line.Children.Add(new TextBlock{Text=small,FontSize=13,FontWeight=FontWeights.Bold,Foreground=SettingsTheme.NeutralAccent,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(0,0,0,2)});
        face.Children.Add(line);
        if(small=="PM"||small=="date")face.Children.Add(new TextBlock{Text=small=="PM"?"PM":new DateTime(2026,12,22).ToString("ddd, d MMMM",Localization.DisplayCulture),FontSize=9,Foreground=UI.Brush("#C9C6BF"),HorizontalAlignment=HorizontalAlignment.Center});
        var island=new Border{Child=face,MinWidth=92,Padding=new(10,6,10,9),CornerRadius=new(0,0,16,16),Background=UI.Brush("#07080A"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top};
        var picture=new Border{Child=island,Height=96,CornerRadius=new(14),ClipToBounds=true,IsHitTestVisible=false,Background=PreviewCardWallpaper};
        MayFinderAppearance.Preserve(picture);
        return picture;
    }

    // The open island on its Status page, as the draft would show it.
    private void ShowSystemStage()
    {
        if(current!="System")return;
        var s=Draft;var now=DateTime.Now;
        var real=new IslandProfilePreview(s,false,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter);
        if(real.PanelPages.Contains("status")){ShowStage(StatusIsland(s,real));return;}
        var time=new TextBlock{Text=now.ToString(s.Clock24Hour?(s.ClockSeconds?"HH:mm:ss":"HH:mm"):(s.ClockSeconds?"h:mm:ss tt":"h:mm tt"),Localization.DisplayCulture),FontSize=34,FontWeight=FontWeights.Bold,Foreground=Brushes.White};
        var content=new StackPanel{Children={time}};
        if(s.ShowDate)content.Children.Add(new TextBlock{Text=now.ToString("dddd, d MMMM",Localization.DisplayCulture),FontSize=12,Foreground=UI.Brush("#BCB9B2")});
        var tiles=new WrapPanel{Margin=new(0,14,0,0),HorizontalAlignment=HorizontalAlignment.Center};
        foreach(string id in MonitorSensors.Ids)
        {
            if(!MonitorSensors.Get(s,id).On)continue;
            var tile=SensorTile.Preview(s,id);tile.Margin=new(6,0,6,0);tiles.Children.Add(tile);
        }
        content.Children.Add(tiles);
        var island=new Border{Child=content,Width=404,Padding=new(22,14,22,12),CornerRadius=new(0,0,28,28),Background=UI.Brush("#F20B0C10"),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false};
        ShowStage(island);
    }

    private static FrameworkElement StatusIsland(Settings s,IslandProfilePreview real)
    {
        static ActivityVisual Wave(double width,double height,bool slender){var wave=new ActivityVisual{Width=width,Height=height,WaveOnly=true,Slender=slender};wave.Pose();return wave;}
        double width=real.PanelWidth("status",936,true),frame=IslandPanelPresentation.Frame(s.CompactLayout);
        var panel=real.Panel(width,"status",_=>{},Wave);
        panel.Measure(new(panel.Width,double.PositiveInfinity));
        double height=AdaptiveIslandLayout.Height(panel.DesiredSize.Height,frame,s.PanelScale,1084,s.Height);
        panel.LayoutTransform=new ScaleTransform(s.PanelScale,s.PanelScale);
        panel.Margin=new(0,IslandPanelPresentation.Top(s.CompactLayout),0,0);
        panel.HorizontalAlignment=HorizontalAlignment.Center;panel.VerticalAlignment=VerticalAlignment.Top;
        var surface=new IslandSurface{IsHitTestVisible=false,SharedMaterial=true,Width=width,Height=height};
        IslandProfilePreview.ApplySurface(surface,s,false,"Top");
        surface.BeginUpdate();surface.SurfaceWidth=width;surface.SurfaceHeight=height;surface.EndUpdate();surface.Refresh();
        var body=new Grid{Width=width,Height=height,Clip=surface.Contour,Children={panel}};
        var whole=new Grid{Width=width,Height=height,Children={surface,body}};
        // The whole open island, made smaller when the card is lower than it.
        return new Viewbox{Child=whole,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,MaxHeight=CardScene.DesignHeight-22,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false};
    }

    private void ShowStage(FrameworkElement island)
    {
        MayFinderAppearance.Preserve(island);
        systemStage=new CardScene(island){Height=CardSceneHeight};
        desktopOverviewScene=systemStage;
        appearancePreviewBody.Child=systemStage;
        appearancePreviewName.Text=desktopOverviewTitle=Localization.Text("Clock & system");
        appearancePreviewValue.Text="";
    }
}
