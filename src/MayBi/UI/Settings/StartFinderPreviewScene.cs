using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using System.Diagnostics;
using System.Windows.Shapes;

namespace MayBi;

internal static partial class PanelSettingPreviewScene
{
    private const string FixtureCpu="cpu";
    private static readonly Rect finderDesk=new(7,7,266,89);
    private static readonly StartRecentItem[] startExamples=
    [
        new("Plan.pdf",@"C:\MayBiSample\Plan.pdf","Recently opened",DateTime.UnixEpoch.AddMinutes(6)),
        new("Browser",@"C:\MayBiSample\Browser.exe","Recently installed",DateTime.UnixEpoch.AddMinutes(5)),
        new("Notes.txt",@"C:\MayBiSample\Notes.txt","Downloaded",DateTime.UnixEpoch.AddMinutes(4)),
        new("Calendar",@"C:\MayBiSample\Calendar.exe","Recently installed",DateTime.UnixEpoch.AddMinutes(3)),
        new("Budget.xlsx",@"C:\MayBiSample\Budget.xlsx","Recently opened",DateTime.UnixEpoch.AddMinutes(2)),
        new("Archive.zip",@"C:\MayBiSample\Archive.zip","Downloaded",DateTime.UnixEpoch.AddMinutes(1)),
    ];


    private const double FixtureUpload=131072,FixtureDownload=524288;

    private static DockDisplaySnapshot[] FinderDisplays()
    {
        var displays=DockDisplaySnapshot.Read();
        return displays.Length>0?displays:[new("MayBiSample",new(0,0,1280,720),new(0,0,1280,680),1,true)];
    }

    private static DockDisplaySnapshot StartDisplay(Settings settings,DockDisplaySnapshot[] displays)
        =>displays.FirstOrDefault(display=>display.Id==settings.StartMenuMonitor)??displays.FirstOrDefault(display=>display.Primary)??displays[0];

    private static Rect FinderMonitorArea(DockDisplaySnapshot display,bool workArea)
    {
        var area=workArea?display.WorkArea:display.Bounds;
        return new((area.X-display.Bounds.X)/display.Scale,(area.Y-display.Bounds.Y)/display.Scale,area.Width/display.Scale,area.Height/display.Scale);
    }

    internal static Rect FinderPreviewAnchor(Settings settings,DockDisplaySnapshot display)
    {
        var work=FinderMonitorArea(display,settings.DockEdge!="Top");
        int width=Math.Max(1,(int)Math.Ceiling(settings.Width)),height=Math.Max(1,(int)Math.Ceiling(settings.Height));
        var location=MonitorFollowPolicy.Place(settings,new((int)work.X,(int)work.Y,(int)work.Width,(int)work.Height),1,width,height,false,width);
        return new(location.X,location.Y,settings.Width,settings.Height);
    }

    internal static (string Id,Rect Bounds)[] FinderPreviewPins(Settings settings,DockDisplaySnapshot display,DockDisplaySnapshot[] displays,bool reset=false)
    {
        if(!settings.StartMenuEnabled)return [];
        var primary=StartDisplay(settings,displays);
        var work=FinderMonitorArea(display,true);
        var options=MayFinderEdgeMonitoring.RailOptions(MayFinderEdgePolicy.Configured(settings),MayFinderDrivePins.Selected(settings));
        bool Custom(string id)=>!reset&&settings.MayFinderMonitoringPositions.TryGetValue(id,out var position)&&MayFinderMonitoringPlacement.Valid(position);
        var rail=display.Id==primary.Id?MayFinderEdgePolicy.RailLayout(work,settings.StartMenuCorner,
            options.Where(option=>!Custom(option.Id)).Select(option=>option.Id).ToArray(),id=>MayFinderMonitoringPlacement.Size(settings,id),settings.MayFinderMonitoringDirection,settings.MayFinderMonitoringJoined):
            (Bounds:Rect.Empty,Pins:Array.Empty<(string Id,Rect Bounds)>());
        var placed=new List<(string Id,Rect Bounds)>();
        foreach(var option in options)
        {
            if(Custom(option.Id))
            {
                var position=settings.MayFinderMonitoringPositions[option.Id];
                string target=displays.Any(item=>item.Id==position.Monitor)?position.Monitor:primary.Id;
                if(target==display.Id)placed.Add((option.Id,MayFinderMonitoringPlacement.Restore(work,1,MayFinderMonitoringPlacement.Size(settings,option.Id),position)));
            }
            else if(rail.Pins.FirstOrDefault(item=>item.Id==option.Id) is {Id:not null} pin)
                placed.Add((pin.Id,new Rect(rail.Bounds.TopLeft+new Vector(pin.Bounds.X,pin.Bounds.Y),pin.Bounds.Size)));
        }
        return placed.ToArray();
    }

    private static (Point Origin,double Scale) FitFinderArea(Rect work,Rect preview)
    {
        double scale=Math.Min(preview.Width/work.Width,preview.Height/work.Height);
        return(new(preview.X+(preview.Width-work.Width*scale)/2-work.X*scale,preview.Y+(preview.Height-work.Height*scale)/2-work.Y*scale),scale);
    }

    private static string DrawFinder(Canvas canvas,string key,Settings settings,object? value)
    {
        if(key.StartsWith("Monitoring",StringComparison.Ordinal)&&key.EndsWith("IntervalSeconds",StringComparison.Ordinal))
            return DrawIntervals(canvas,key,settings);
        if(key=="FinderVisibilityLink")return Journey("MayFinder","Show & hide","Floating widget visibility");
        if(key is "MayFinderStyle" or "MayFinderLeftSlot" || key.Contains("Capsule",StringComparison.Ordinal))
            return DrawFinderCapsules(canvas,key,settings);
        if(key is "MayFinderMonitoringMoveEnabled" or "MayFinderMonitoringSnapToGrid" or "MayFinderMonitoringGridSize" or "MayFinderMonitoringPositions")
            return DrawFinderPlacement(canvas,key,settings);
        return DrawEdgePin(canvas,key,settings,value is true);
    }

    private static string DrawFinderVisibility(Canvas canvas,string key,Settings settings)
    {
        const string pinPrefix="MayFinderMonitoringAutoHide:";
        string pinId=key.StartsWith(pinPrefix,StringComparison.Ordinal)?key[pinPrefix.Length..]:FixtureCpu;
        bool start=key=="StartMenuAutoHide",left=key=="MayFinderLeftCapsuleAutoHide",right=key=="MayFinderControlsAutoHide";
        bool automatic=key switch
        {
            "StartMenuAutoHide"=>settings.StartMenuAutoHide,
            "MayFinderLeftCapsuleAutoHide"=>settings.MayFinderLeftCapsuleAutoHide,
            "MayFinderControlsAutoHide"=>settings.MayFinderControlsAutoHide,
            "MayFinderMonitoringAutoHide"=>settings.MayFinderMonitoringAutoHide,
            _=>MayFinderMonitoringPlacement.AutoHide(settings,pinId)
        };
        System.Windows.Automation.AutomationProperties.SetAutomationId(canvas,"MayFinderSettingsVisibility");
        var palette=MayFinderAppearance.For(settings);
        Screen(new(7,8,129,72),false);
        bool outcome=Screen(new(144,8,129,72),true);
        Label(canvas,L("Desktop"),new(12,85),9,Ink);
        Label(canvas,L("Covering window"),new(149,85),9,Ink);
        return L(outcome?"Hide automatically":"Keep visible");

        bool Screen(Rect screen,bool covered)
        {
            const double zoom=.49;
            var desktop=new Canvas{Width=screen.Width,Height=screen.Height,ClipToBounds=true};
            System.Windows.Automation.AutomationProperties.SetAutomationId(desktop,covered?"MayFinderCoveredSample":"MayFinderVisibleSample");
            At(canvas,desktop,screen.TopLeft);
            FinderDesktop(desktop,new(0,0,screen.Width,screen.Height));
            var work=new Rect(0,0,screen.Width/zoom,screen.Height/zoom);
            if(covered)
            {
                Box(desktop,new(1,1,screen.Width-2,screen.Height-2),WindowFill,Edge,4);
                Segment(desktop,new(1,14),new(screen.Width-1,14),Edge,1);
                for(int i=0;i<3;i++)Box(desktop,new(6+i*6,6,3,3),Edge,null,1);
            }
            if(start)
            {
                bool tuck=covered&&automatic&&settings.HideFullscreen;
                if(!tuck)
                {
                    Size size=new(CornerStartVisual.FaceSize,CornerStartVisual.FaceSize);
                    var at=CornerStartLayout.Position(work,1,size.Width,size.Height,settings.StartMenuCorner);
                    PlaceFinderVisual(desktop,StartDrop(settings,size,0,0,false),new(at.X*zoom,at.Y*zoom),zoom);
                }
                return tuck;
            }
            if(left||right)
            {
                string source=MayFinderSlotSettings.ActiveSource(settings);
                if(left&&source=="Hidden")return covered;
                FrameworkElement capsule=left?FinderPreviewLeft(settings,work,source,palette):FinderPreviewRight(settings,work,palette);
                var size=Measure(capsule,work.Size);
                var bounds=new Rect(new((work.Width-size.Width)/2,0),size);
                bool tuck=MayFinderHidePolicy.Hide(automatic,false,false,bounds,covered?work:Rect.Empty);
                PlaceFinderVisual(desktop,capsule,new(bounds.X*zoom,MayFinderHidePolicy.Offset(size.Height,tuck)*zoom),zoom);
                return tuck;
            }
            var placement=MayFinderEdgePolicy.Layout(work,settings.StartMenuCorner,[pinId],id=>MayFinderMonitoringPlacement.Size(settings,id));
            if(placement.Pins.Length==0)return false;
            var pin=ExamplePin(settings,pinId);
            var rest=placement.Pins[0].Bounds;rest.Offset(placement.Bounds.X,placement.Bounds.Y);
            if(covered&&automatic)
            {
                var plan=MayFinderMonitoringHide.Plan(work,rest,1,rest.Size);
                rest.Offset(plan.Offset.X,plan.Offset.Y);
                if(plan.Mode==MonitoringPinHideMode.Fade)pin.Opacity=0;
            }
            PlaceFinderVisual(desktop,pin,new(rest.X*zoom,rest.Y*zoom),zoom);
            return covered&&automatic;
        }
    }

    private static string DrawFinderCapsules(Canvas canvas,string key,Settings settings)
    {
        var palette=MayFinderAppearance.For(settings);
        System.Windows.Automation.AutomationProperties.SetAutomationId(canvas,"MayFinderSettingsCapsules");
        canvas.Height=Math.Max(150,canvas.Height);
        var displays=FinderDisplays();
        var primary=displays.FirstOrDefault(display=>display.Primary)??displays[0];
        string target=MonitorFollowPolicy.Target(displays.Select(display=>display.Id).ToArray(),primary.Id,settings.DisplayMode,settings.Monitor,Native.FollowMonitor);
        var selected=displays.First(display=>display.Id==target);
        var work=FinderMonitorArea(selected,false);
        var island=FinderPreviewAnchor(settings,selected);
        string source=MayFinderSlotSettings.ActiveSource(settings);
        string slotSample=SlotSample(source);
        bool showLeft=source!="Hidden";
        var left=Left("MayFinderSampleLeftCapsuleOverview");
        var right=Right("MayFinderSampleRightCapsuleOverview");
        Size leftSize=Measure(left,work.Size);
        Size rightSize=Measure(right,work.Size);
        var positions=MayFinderCapsulePlacement.Place(island,work,leftSize,rightSize);
        var desk=new Rect(7,7,266,77);
        var (top,overview)=FitFinderArea(work,desk);
        double extra=canvas.Height-150;
        if(extra>0)FinderDesktop(canvas,new Rect(7,7,266,77+extra));
        else FinderDesktop(canvas,Map(work,top,overview));
        var closeup=new Rect(7,88+extra,266,55);FinderDesktop(canvas,closeup);
        var shape=new Path
        {
            Data=IslandGeometry.Create(island.Width,island.Height,settings.Radius,settings.Preset=="Mac"&&settings.DockEdge=="Top"),Fill=palette.Surface,
            Stretch=Stretch.None,Width=island.Width,Height=island.Height
        };
        PlaceFinderVisual(canvas,shape,Map(island,top,overview).TopLeft,overview);

        if(showLeft)PlaceFinderVisual(canvas,left,Map(new Rect(positions.Traffic,leftSize),top,overview).TopLeft,overview);
        if(settings.MayFinderRightCapsuleEnabled)PlaceFinderVisual(canvas,right,Map(new Rect(positions.Tools,rightSize),top,overview).TopLeft,overview);

        bool rightChanged=key.Contains("Right",StringComparison.Ordinal);
        if(key=="MayFinderStyle")
        {
            var leftDetail=Left("MayFinderSampleLeftCapsule");
            var rightDetail=Right("MayFinderSampleRightCapsule");
            const double gap=12;
            var group=new StackPanel{Orientation=Orientation.Horizontal};
            if(showLeft){leftDetail.Margin=new(0,0,gap,0);group.Children.Add(leftDetail);}
            if(settings.MayFinderRightCapsuleEnabled)group.Children.Add(rightDetail);
            if(group.Children.Count==0)return L("Hidden");
            var size=Measure(group,new(double.PositiveInfinity,double.PositiveInfinity));
            double zoom=Math.Min(1.02,Math.Min((closeup.Width-18)/size.Width,(closeup.Height-6)/size.Height));
            PlaceFinderVisual(canvas,group,new(closeup.X+(closeup.Width-zoom*size.Width)/2,closeup.Y+(closeup.Height-zoom*size.Height)/2),zoom);
            return L(palette.Style switch{"Dark"=>"Black theme","Light"=>"White theme",_=>"Liquid glass"});
        }

        if(!showLeft&&!rightChanged||rightChanged&&!settings.MayFinderRightCapsuleEnabled)
            return L("Hidden");

        var focus=rightChanged?Right("MayFinderSampleRightCapsule"):Left("MayFinderSampleLeftCapsule");
        Size focusSize=rightChanged?rightSize:leftSize;
        double scale=.63;
        PlaceFinderVisual(canvas,focus,new(closeup.X+(closeup.Width-focusSize.Width*scale)/2,closeup.Y+(closeup.Height-focusSize.Height*scale)/2),scale);
        if(key=="MayFinderRightCapsuleEnabled")return L("On");
        if(key=="MayFinderLeftSlot")return slotSample.Replace("\n"," · ",StringComparison.Ordinal);
        return $"{focusSize.Width:0.#} × {focusSize.Height:0.#} px";

        FrameworkElement Left(string automationId)
        {
            var card=FinderPreviewLeft(settings,work,source,palette);
            if(automationId=="MayFinderSampleLeftCapsule")
                return new PreviewSampleHost(card,automationId,Localization.Text("Left capsule"));
            System.Windows.Automation.AutomationProperties.SetAutomationId(card,automationId);
            return card;
        }

        FrameworkElement Right(string automationId)
        {
            var card=FinderPreviewRight(settings,work,palette);
            if(automationId=="MayFinderSampleRightCapsule")
                return new PreviewSampleHost(card,automationId,Localization.Text("Right capsule size"));
            System.Windows.Automation.AutomationProperties.SetAutomationId(card,automationId);
            return card;
        }
    }

    private static Border FinderPreviewLeft(Settings settings,Rect work,string source,MayFinderAppearance.Palette palette)
    {
        var desired=MayFinderCapsuleSizing.Left(settings,source);
        var (body,rates)=MayFinderCapsuleVisual.Left(MayFinderCapsuleSizing.Content(desired,work),palette.Ink);
        MayFinderCapsuleVisual.Show(body,source,SlotSample(source));return palette.Card(body,18,true);
    }

    private static Border FinderPreviewRight(Settings settings,Rect work,MayFinderAppearance.Palette palette)
    {
        var controls=MayFinderCapsuleVisual.Right(settings,palette.Ink);
        controls.Language.Text="EN";
        if(controls.Body is Viewbox sizer)MayFinderCapsuleVisual.SizeRight(sizer,settings,work.Width);
        return palette.Card(controls.Body,18,true);
    }

    private static Size Measure(FrameworkElement visual,Size constraint)
    {
        visual.Measure(constraint);return visual.DesiredSize;
    }

    private static string SlotSample(string source)
    {
        if(source=="Network")return "↑ "+MayFinderRateText.Format(FixtureUpload)+"\n↓ "+MayFinderRateText.Format(FixtureDownload);
        string detail=source switch
        {
            "Volume"=>MayFinderWindow.VolumeSlotText(true,.56f),"Focus"=>"18:42","Timer"=>"04:59","Media"=>"Night Walk",
            "Reminder"=>"14:30","Downloads"=>Localization.Format("{0} files being checked",3),
            "Clipboard"=>Localization.Format("{0} saved items",3),"Quiet"=>L("On"),"Battery"=>"74%","Weather"=>"22 °C",
            "QuickActions"=>L("Open control center"),_=>string.Empty
        };
        return source=="Hidden"?string.Empty:L(MayFinderSlotSettings.Caption(source))+"\n"+detail;
    }

    private static string DrawEdgePin(Canvas canvas,string key,Settings settings,bool visible)
    {
        string id=key switch
        {
            "MayFinderEdgeCpuEnabled"=>"cpu","MayFinderEdgeRamEnabled"=>"ram","MayFinderEdgeGpuEnabled"=>"gpu",
            "MayFinderEdgeNetworkEnabled"=>"network","MayFinderEdgeDiskActivityEnabled"=>"disk-activity",_=>MayFinderMonitoringPlacement.PinIdForDrive(key["MayFinderDisk:".Length..])
        };
        var displays=FinderDisplays();
        var selected=StartDisplay(settings,displays);
        if(settings.MayFinderMonitoringPositions.TryGetValue(id,out var stored)&&MayFinderMonitoringPlacement.Valid(stored))
            selected=displays.FirstOrDefault(display=>display.Id==stored.Monitor)??selected;
        var work=FinderMonitorArea(selected,false);
        var (origin,scale)=FitFinderArea(work,finderDesk);
        FinderDesktop(canvas,Map(work,origin,scale));
        DrawFinderStart(canvas,settings,selected,displays,origin,scale);
        var positions=FinderPreviewPins(settings,selected,displays);
        foreach(var pin in positions)
            PlaceFinderVisual(canvas,ExamplePin(settings,pin.Id),Map(pin.Bounds,origin,scale).TopLeft,scale);
        var focus=positions.FirstOrDefault(pin=>pin.Id==id);
        if(!visible||focus.Id==null)return L("Hidden");
        var live=Map(focus.Bounds,origin,scale);
        double zoom=Math.Min(1.35,66/focus.Bounds.Height);
        double width=focus.Bounds.Width*zoom,height=focus.Bounds.Height*zoom;
        double x=finderDesk.Left+7,y=finderDesk.Top+(finderDesk.Height-height)/2;
        if(live.Left<finderDesk.Left+finderDesk.Width/2)x=finderDesk.Right-width-7;
        Segment(canvas,new(live.X+live.Width/2,live.Y+live.Height/2),new(x+width/2,y+height/2),Edge,.8);
        PlaceFinderVisual(canvas,ExamplePin(settings,id,"MayFinderSampleEdgePinDetail:"+id),new(x,y),zoom);
        return MetricLabel(id)+" · "+MetricSample(id);
    }

    private static void DrawFinderStart(Canvas canvas,Settings settings,DockDisplaySnapshot display,DockDisplaySnapshot[] displays,Point origin,double scale)
    {
        if(!settings.StartMenuEnabled||display.Id!=StartDisplay(settings,displays).Id)return;
        var work=FinderMonitorArea(display,true);
        Size size=new(CornerStartVisual.FaceSize,CornerStartVisual.FaceSize);
        var anchor=CornerStartLayout.Position(work,1,size.Width,size.Height,settings.StartMenuCorner);
        PlaceFinderVisual(canvas,StartDrop(settings,size,0,0,false),Map(new Rect(anchor,size),origin,scale).TopLeft,scale);
    }

    private static string DrawFinderPlacement(Canvas canvas,string key,Settings settings)
    {
        var displays=FinderDisplays();
        var selected=StartDisplay(settings,displays);
        bool reset=key=="MayFinderMonitoringPositions";
        if(reset&&settings.MayFinderMonitoringPositions.Values.FirstOrDefault(MayFinderMonitoringPlacement.Valid) is {} saved)
            selected=displays.FirstOrDefault(display=>display.Id==saved.Monitor)??selected;
        var displayArea=FinderMonitorArea(selected,false);
        var work=FinderMonitorArea(selected,true);
        var (origin,scale)=FitFinderArea(displayArea,finderDesk);
        FinderDesktop(canvas,Map(displayArea,origin,scale));
        DrawFinderStart(canvas,settings,selected,displays,origin,scale);
        var current=FinderPreviewPins(settings,selected,displays);
        var fallback=reset?FinderPreviewPins(settings,selected,displays,true):current;
        var pins=reset?fallback:current;
        var sample=current.FirstOrDefault(pin=>reset?settings.MayFinderMonitoringPositions.ContainsKey(pin.Id):
            key=="MayFinderMonitoringMoveEnabled"?!settings.MayFinderMonitoringMoveOverrides.ContainsKey(pin.Id):
            !settings.MayFinderMonitoringSnapOverrides.ContainsKey(pin.Id));
        int grid=Math.Clamp(settings.MayFinderMonitoringGridSize,8,64);
        bool move=sample.Id!=null&&MayFinderMonitoringPlacement.MoveEnabled(settings,sample.Id);
        bool snap=sample.Id!=null&&MayFinderMonitoringPlacement.SnapToGrid(settings,sample.Id);
        if((key is "MayFinderMonitoringSnapToGrid" or "MayFinderMonitoringGridSize")&&snap)
        {
            // Paint a bounded number of divisions even on large high-density displays.
            int step=grid*Math.Max(1,(int)Math.Ceiling(4/(grid*scale)));
            var bounds=Map(work,origin,scale);
            for(double x=work.Left+step;x<work.Right;x+=step)
                Segment(canvas,new(origin.X+x*scale,bounds.Top),new(origin.X+x*scale,bounds.Bottom),Edge,.5);
            for(double y=work.Top+step;y<work.Bottom;y+=step)
                Segment(canvas,new(bounds.Left,origin.Y+y*scale),new(bounds.Right,origin.Y+y*scale),Edge,.5);
        }
        if(reset)
        {
            foreach(var restored in pins)
            {
                var before=current.FirstOrDefault(pin=>pin.Id==restored.Id);
                if(before.Id!=null&&before.Bounds!=restored.Bounds)Route(Map(before.Bounds,origin,scale),Map(restored.Bounds,origin,scale));
            }
        }
        foreach(var pin in pins)
        {
            var bounds=pin.Bounds;
            if(!reset&&pin.Id==sample.Id&&move)
            {
                var dragTo=new Point(work.X+work.Width*.54,work.Y+work.Height*.47);
                var next=MayFinderMonitoringPlacement.ClampAndSnap(work,1,bounds.Size,dragTo,snap,grid);
                next=MayFinderMonitoringPlacement.AvoidOverlap(next,work,1,snap,grid,pins.Where(other=>other.Id!=pin.Id).Select(other=>other.Bounds));
                Route(Map(bounds,origin,scale),Map(next,origin,scale));
                bounds=next;
            }
            PlaceFinderVisual(canvas,ExamplePin(settings,pin.Id),Map(bounds,origin,scale).TopLeft,scale);
        }
        return key switch
        {
            "MayFinderMonitoringGridSize"=>$"{grid} px",
            "MayFinderMonitoringPositions"=>Journey("Reset monitoring positions","Edge monitoring"),
            "MayFinderMonitoringMoveEnabled"=>L(move?"Drag to move. Click to open details.":"Keep visible"),
            _=>string.Empty
        };

        void Route(Rect from,Rect to)
        {
            Segment(canvas,new(from.X+from.Width/2,from.Y+from.Height/2),new(to.X+to.Width/2,to.Y+to.Height/2),Accent,1);
            Box(canvas,from,null,Edge,4);
        }
    }

    private static FrameworkElement ExamplePin(Settings settings,string id,string? automationId=null)
    {
        var pin=MayFinderEdgeMonitoring.PinPreview(settings,id,MetricLabel(id),MetricPercent(id),FixtureUpload,FixtureDownload);
        System.Windows.Automation.AutomationProperties.SetAutomationId(pin,automationId??"MayFinderSampleEdgePin:"+id);
        return pin;
    }

    private static string DrawIntervals(Canvas canvas,string key,Settings settings)
    {
        var stream=key switch{"MonitoringCpuIntervalSeconds"=>MonitoringStream.Cpu,"MonitoringRamIntervalSeconds"=>MonitoringStream.Ram,
            "MonitoringGpuIntervalSeconds"=>MonitoringStream.Gpu,"MonitoringNetworkIntervalSeconds"=>MonitoringStream.Network,
            "MonitoringDiskIntervalSeconds"=>MonitoringStream.Disk,_=>MonitoringStream.None};
        int seconds=stream==MonitoringStream.None?settings.MonitoringIntervalSeconds:MonitoringPolicy.Interval(settings,stream);
        seconds=Math.Max(1,seconds);
        Segment(canvas,new(17,52),new(265,52),Edge,1);
        for(int i=0;i<=20;i++)
        {
            double x=17+i*12.4;
            if(i%seconds==0)Box(canvas,new(x-1,37,3,16),Accent,null,1);
            else Segment(canvas,new(x,49),new(x,55),Edge,1);
            if(i%5==0)Label(canvas,i.ToString(CultureInfo.CurrentCulture),new(x-3,64),9,Ink);
        }
        return Localization.Format("{0} seconds",seconds);
    }


    private static string DrawStart(Canvas canvas,string key,Settings settings,object? value,Control source)
    {
        return key switch
        {
            "StartContentEnabled" or "StartContentMode" or "StartRecommendedApps" or "StartRecommendedFiles" or "StartRecommendedRows"=>DrawRecommendations(canvas,key,settings),
            "StartMenuEnabled" or "StartMenuIconStyle" or "StartMenuCorner" or "StartMenuMonitor" or "StartMenuPlayful" or "StartMenuPhonePanel" or "TryStart"=>DrawStartSurface(canvas,key,settings),
            "StartMenuWinKey"=>settings.StartMenuWinKey?Journey("Win","MayBi Start")+" · "+Journey("Ctrl+Win","Windows Start"):Journey("Win","Windows Start"),
            "ManagePinnedApps"=>Journey("MayBi Start","Manage pinned apps","Shortcuts"),
            "AddStartBrowser"=>Journey("Add browser…","Choose your browser","Start search browser"),
            "RemoveStartBrowser"=>Journey("Remove selected browser","System default"),
            "StartEverythingPath"=>Journey("Choose Everything.exe…","Everything","Start Everything"),
            "StartEverything"=>Journey("Everything","Start Everything","Files · Everything"),
            "DownloadEverything"=>Journey("Download Everything","Browser")+" · https://www.voidtools.com/downloads/",
            "StartSearchEngine" or "StartSearchBrowser" or "StartSearchEverything"=>DrawStartSearch(canvas,key,settings,source),
            "OpenDiskActivity"=>Journey("MayBi Start","Disk activity","Active time, read and write speed"),
            _=>DrawStartWidget(canvas,key,settings,value is true),
        };
    }

    private static string DrawStartSurface(Canvas canvas,string key,Settings settings)
    {
        System.Windows.Automation.AutomationProperties.SetAutomationId(canvas,"MayBiStartSettingsDrop");
        if(key=="StartMenuIconStyle")
        {
            DrawStartIconStates(canvas,settings);
            return string.Empty;
        }
        var displays=FinderDisplays();
        var selected=StartDisplay(settings,displays);
        var work=FinderMonitorArea(selected,true);
        var viewport=CornerStartVisual.Viewport(work,1,settings);
        bool opened=key is "StartMenuPhonePanel" or "TryStart";
        bool phone=key=="StartMenuPhonePanel"&&settings.StartMenuPhonePanel&&work.Width>=StartPreviewWidth(settings,viewport,true)+StartCompanionPanel.Gap+StartCompanionPanel.PanelWidth;
        bool playful=key=="StartMenuPlayful"&&settings.StartMenuPlayful;
        if(key=="StartMenuMonitor")
        {
            var layout=Rect.Empty;
            foreach(var display in displays)layout.Union(display.Bounds);
            var (origin,scale)=FitFinderArea(layout,finderDesk);
            for(int index=0;index<displays.Length;index++)
            {
                var display=displays[index];
                var screen=Map(display.Bounds,origin,scale);
                FinderDesktop(canvas,screen);
                if(display.Id==selected.Id&&settings.StartMenuEnabled)
                {
                    var logical=FinderMonitorArea(display,true);
                    double dipZoom=scale*display.Scale;
                    var face=UsesSparkStart(settings)?StartPreviewFaceSize(settings):new Size(CornerStartVisual.FaceSize,CornerStartVisual.FaceSize);
                    var pos=CornerStartLayout.Position(logical,1,face.Width,face.Height,settings.StartMenuCorner);
                    Draw(new(screen.X+pos.X*dipZoom,screen.Y+pos.Y*dipZoom),face,dipZoom,false,false);
                }
                Label(canvas,(index+1).ToString(CultureInfo.CurrentCulture),new(screen.X+3,screen.Y+3),8,Ink);
            }
            return settings.StartMenuEnabled?string.Empty:L("Hidden");
        }

        var standard=opened?new Rect(7,7,266,144):finderDesk;
        canvas.Height=Math.Max(canvas.Height,standard.Bottom+7);
        var box=new Rect(standard.X,standard.Y,standard.Width,canvas.Height-standard.Y-7);
        FinderDesktop(canvas,box);
        var screenWork=new Rect(box.X+1,box.Y+1,box.Width-2,box.Height-9);
        Box(canvas,new(box.X,box.Bottom-7,box.Width,7),WindowFill,Edge,2);
        if(!settings.StartMenuEnabled)return L("Hidden");
        var size=opened?viewport:StartPreviewFaceSize(settings);
        double startWidth=StartPreviewWidth(settings,size,opened);
        double width=phone?startWidth+StartCompanionPanel.Gap+StartCompanionPanel.PanelWidth:startWidth;
        double zoom=opened?Math.Min((screenWork.Width-3)/width,(standard.Height-12)/size.Height):.66;
        var anchor=CornerStartLayout.Position(screenWork,zoom,width,size.Height,settings.StartMenuCorner);
        Draw(anchor,size,zoom,opened,playful);
        if(phone)
        {
            var companion=StartCompanionPanel.PhonePreview("MayBi Sample Phone",MayFinderAppearance.For(settings),size.Height,settings);
            PlaceFinderVisual(canvas,companion,new(anchor.X+(startWidth+StartCompanionPanel.Gap)*zoom,anchor.Y),zoom);
            return Journey("MayBi Start","Phone Link")+" · "+L("Connected to this PC");
        }
        if(key=="StartMenuPlayful")return L(playful?"Hover to wink · click to open":"Open");
        return string.Empty;

        void Draw(Point anchor,Size size,double zoom,bool reveal,bool wink)
        {
            var drop=StartDrop(settings,size,reveal?1:0,wink?1:0,key=="TryStart"||wink);
            PlaceFinderVisual(canvas,new PreviewSampleHost(drop,"MayBiStartSampleDrop",Localization.Text("MayBi Start")),anchor,zoom);
        }
    }

    private static bool UsesSparkStart(Settings settings)=>CornerStartIcon.Normalize(settings.StartMenuIconStyle)==CornerStartIcon.SparkStyle;

    private static Size StartPreviewFaceSize(Settings settings)=>UsesSparkStart(settings)
        ?new(CornerStartWindow.SparkLaneWidth,CornerStartWindow.SparkLaneHeight)
        :new(CornerStartVisual.FaceSize+10,CornerStartVisual.FaceSize+5);

    private static double StartPreviewWidth(Settings settings,Size viewport,bool opened)
        =>viewport.Width+(opened&&UsesSparkStart(settings)?CornerStartWindow.SparkLaneWidth:0);

    private static void DrawStartIconStates(Canvas canvas,Settings settings)
    {
        const double width=130,height=100;
        canvas.Height=Math.Max(canvas.Height,126);
        State(false,7,"Start on the desktop");
        State(true,143,"With Start open");

        void State(bool opened,double x,string caption)
        {
            var area=new Rect(0,0,width,height);
            var crop=new Canvas{Width=width,Height=height,Clip=new RectangleGeometry(area,6,6)};
            FinderDesktop(crop,area);
            var work=new Rect(4,4,width-8,height-8);
            var size=opened?CornerStartVisual.Preferred(settings):StartPreviewFaceSize(settings);
            double previewWidth=StartPreviewWidth(settings,size,opened);
            double zoom=opened?Math.Min((work.Width-2)/previewWidth,(work.Height-2)/size.Height):.29;
            var anchor=CornerStartLayout.Position(work,zoom,previewWidth,size.Height,settings.StartMenuCorner);
            var sample=StartDrop(settings,size,opened?1:0,0,false,exposeIcon:!opened);
            PlaceFinderVisual(crop,sample,anchor,zoom);
            At(canvas,new PreviewSampleHost(crop,opened?"start-icon-scene-open":"start-icon-scene-closed",caption),new(x,4));
            Label(canvas,L(caption),new(x,109),9,Ink);
        }
    }

    private static FrameworkElement StartDrop(Settings settings,Size viewport,double progress,double hover,bool demoMotion,bool exposeIcon=true)
    {
        var palette=MayFinderAppearance.For(settings);
        string corner=settings.StartMenuCorner;
        bool left=CornerStartLayout.Left(corner),top=CornerStartLayout.Top(corner);
        var width=StartPreviewWidth(settings,viewport,progress>0);
        double lane=width-viewport.Width;
        double leftInset=left?lane:0,rightInset=left?0:lane;
        var root=new Grid{Width=width,Height=viewport.Height,ClipToBounds=true};
        var skin=new Path{StrokeThickness=1,IsHitTestVisible=false};CornerStartVisual.Color(skin,palette,settings);root.Children.Add(skin);
        var slide=new TranslateTransform();
        bool sparkIcon=UsesSparkStart(settings);
        var face=new Grid{Width=sparkIcon?CornerStartWindow.SparkLaneWidth:CornerStartVisual.FaceSize,
            Height=sparkIcon?CornerStartWindow.SparkLaneHeight:CornerStartVisual.FaceSize,RenderTransform=slide};
        var lid=new ScaleTransform(1,1);var tilt=new RotateTransform(-9);
        var startIcon=CornerStartIcon.Create(settings,sparkIcon?CornerStartIcon.SparkSize:34,palette.Ink);
        if(!exposeIcon)System.Windows.Automation.AutomationProperties.SetAutomationId(startIcon,"StartOpenedPreviewPet");
        face.Children.Add(startIcon);root.Children.Add(face);
        Grid? body=null;
        if(progress>0)
        {
            body=new Grid{Margin=new(leftInset,0,rightInset,0)};
            for(int row=0;row<4;row++)body.RowDefinitions.Add(new(){Height=row==3?new GridLength(1,GridUnitType.Star):GridLength.Auto});
            var header=CornerStartVisual.Header(UI.Caption(Localization.Text("Good evening.").TrimEnd('.'),21,palette.Ink),UI.Caption(DateTime.Now.ToString("dddd, d MMMM",Localization.DisplayCulture),11.5,palette.Muted),new(),new(1,1),palette,()=>{});
            body.Children.Add(header.Header);
            var (search,_)=CornerStartVisual.Search(UI.Input("Search MayBi Start","","Search pinned apps and tools"),palette);
            Grid.SetRow(search,1);body.Children.Add(search);
            var (footer,dock,_)=CornerStartVisual.Footer(palette,null,settings);
            dock.FlowDirection=CornerStartLayout.Left(corner)?FlowDirection.RightToLeft:FlowDirection.LeftToRight;
            Grid.SetRow(footer,2);body.Children.Add(footer);
            var list=new StackPanel();
            list.Children.Add(CornerStartWindow.PinnedPreview(settings,Math.Max(64,viewport.Width-87),palette));
            if(CornerStartWindow.StartContentVisual(startExamples,settings,palette) is {} recommendation)list.Children.Add(recommendation);
            list.Children.Add(StartMonitoringPreview(settings));
            var scroll=UI.Scroll(list);scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
            var chips=new Grid{Margin=new(0,10,0,0)};CornerStartWindow.FillChips(chips,palette,null);Grid.SetRow(chips,1);
            var column=new Grid();column.RowDefinitions.Add(new());column.RowDefinitions.Add(new(){Height=GridLength.Auto});column.Children.Add(scroll);column.Children.Add(chips);
            Grid.SetRow(column,3);body.Children.Add(column);
            CornerStartVisual.Layout(body,header.Header,search,footer,column);
            var photo=StartBackground.Surface(settings);photo.Margin=new(51+leftInset,0,rightInset,0);photo.VerticalAlignment=VerticalAlignment.Top;root.Children.Add(photo);
            root.Children.Add(body);
        }
        Paint(progress,hover);
        if(!demoMotion||settings.ReduceMotion||settings.AnimationMs<=0||MonitoringPolicy.SimplifyEffects(settings)||!SystemParameters.ClientAreaAnimation)
            return root;

        var timer=new DispatcherTimer(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(16)};
        var watch=new Stopwatch();
        bool shown=false;
        void Stop()
        {
            timer.Stop();watch.Stop();Paint(progress,hover);
            lid.BeginAnimation(ScaleTransform.ScaleYProperty,null);tilt.BeginAnimation(RotateTransform.AngleProperty,null);
        }
        timer.Tick+=(_,_)=>
        {
            double t=Math.Min(1,watch.Elapsed.TotalMilliseconds/(progress>0?360:180));
            double eased=1-Math.Pow(1-t,3);
            Paint(progress*eased,hover*eased);
            if(t>=1){timer.Stop();watch.Stop();}
        };
        void Start()
        {
            if(shown||!root.IsLoaded||!root.IsVisible)return;
            shown=true;Paint(0,0);watch.Restart();timer.Start();
            if(hover>0)CornerStartIcon.React(startIcon,settings);
        }
        root.Loaded+=(_,_)=>Start();
        root.IsVisibleChanged+=(_,_)=>{if(root.IsVisible)Start();else Stop();};
        root.Unloaded+=(_,_)=>Stop();
        return root;

        void Paint(double reveal,double localHover)
        {
            var contour=CornerStartVisual.Contour(viewport,reveal,localHover,corner);
            if(startIcon is CornerStartSpark spark)
            {
                if(leftInset>0)
                {
                    contour=contour.Clone();contour.Transform=new TranslateTransform(leftInset,0);
                }
                var clip=new GeometryGroup{FillRule=FillRule.Nonzero};
                clip.Children.Add(new RectangleGeometry(new Rect(left?0:width-face.Width,top?0:viewport.Height-face.Height,face.Width,face.Height)));
                if(reveal>0)clip.Children.Add(contour);
                root.Clip=clip;
                face.HorizontalAlignment=startIcon.HorizontalAlignment=left?HorizontalAlignment.Left:HorizontalAlignment.Right;
                face.VerticalAlignment=top?VerticalAlignment.Top:VerticalAlignment.Bottom;
                spark.SetPose(reveal>.45,left,false,false);
            }
            else
            {
                root.Clip=contour;
                CornerStartVisual.PlaceFace(face,slide,corner,reveal,localHover);
            }
            skin.Data=contour;skin.Opacity=Math.Clamp(reveal*5,0,1);
            if(body!=null)body.Opacity=Math.Clamp((reveal-.45)/.55,0,1);
        }
    }

    private static string DrawRecommendations(Canvas canvas,string key,Settings settings)
    {
        var palette=MayFinderAppearance.For(settings);
        var visible=StartContent.Visible(startExamples,settings);
        var content=CornerStartWindow.StartContentVisual(startExamples,settings,palette);
        StartContentCrop(canvas,settings,content);
        if(!settings.StartContentEnabled)return L("Hidden");
        if(key=="StartRecommendedRows"&&settings.StartContentMode!="Recommended")return L("Recent")+" · "+L("Recommended rows");
        return L(settings.StartContentMode)+" · "+visible.Length.ToString(CultureInfo.CurrentCulture);
    }

    private static string DrawStartWidget(Canvas canvas,string key,Settings settings,bool visible)
    {
        var visual=StartMonitoringPreview(settings);
        StartContentCrop(canvas,settings,visual is Panel {Children.Count:0}?null:visual);
        string id=key switch{"MayFinderCpuEnabled"=>"cpu","MayFinderRamEnabled"=>"ram","MayFinderGpuEnabled"=>"gpu",
            "MayFinderNetworkEnabled"=>"network",_=>"disk-activity"};
        return visible?MetricLabel(id)+" · "+MetricSample(id):MetricLabel(id)+" · "+L("Hidden");
    }

    private static FrameworkElement StartMonitoringPreview(Settings settings)
        =>MayFinderWidgets.StartWidgetsPreview(settings,id=>id=="network"?"↑ "+MayFinderRateText.Format(FixtureUpload):$"{MetricPercent(id):0}%",
            id=>id switch{"ram"=>"32 GB","network"=>"↓ "+MayFinderRateText.Format(FixtureDownload),"disk-activity"=>L("Active time"),_=>null});

    private static void StartContentCrop(Canvas canvas,Settings settings,FrameworkElement? section)
    {
        // The changing portion is shown at the native content width, with the
        // real search row immediately above it as context.
        var palette=MayFinderAppearance.For(settings);
        var display=StartDisplay(settings,FinderDisplays());
        double width=CornerStartVisual.Viewport(FinderMonitorArea(display,true),1,settings).Width;
        double zoom=Math.Min(.74,248/width);
        var panel=new StackPanel{Width=width-48,Margin=new(24,10,24,12)};
        var (search,_)=CornerStartVisual.Search(UI.Input("Search MayBi Start","","Search pinned apps and tools"),palette);
        panel.Children.Add(search);
        if(section!=null)panel.Children.Add(section);
        if(section==null)panel.Children.Add(CornerStartVisual.ToolsPreview(Math.Max(64,width-64),palette));
        var size=Measure(panel,new(width,double.PositiveInfinity));
        double height=Math.Max(160,size.Height);
        var stage=new Grid{Width=width,Height=height};
        var path=new Path{Data=CornerStartVisual.Contour(new(width,height),1,0,settings.StartMenuCorner),StrokeThickness=1};
        CornerStartVisual.Color(path,palette,settings);stage.Children.Add(path);stage.Children.Add(panel);
        stage.Clip=path.Data;
        canvas.Height=Math.Ceiling(height*zoom)+14;
        FinderDesktop(canvas,new(7,7,266,canvas.Height-14));
        PlaceFinderVisual(canvas,stage,new((280-width*zoom)/2,7),zoom);
    }

    private static void FinderDesktop(Canvas canvas,Rect area)
    {
        Brush fill=Accessibility.HighContrast?Wall:new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill,Opacity=.72};
        Box(canvas,area,fill,Edge,5);
    }

    private static void PlaceFinderVisual(Canvas canvas,FrameworkElement visual,Point at,double scale)
    {
        visual.Focusable=false;visual.IsHitTestVisible=false;
        KeyboardNavigation.SetTabNavigation(visual,KeyboardNavigationMode.None);
        visual.LayoutTransform=new ScaleTransform(scale,scale);
        At(canvas,visual,at);
    }

    private static string DrawStartSearch(Canvas canvas,string key,Settings settings,Control source)
    {
        Box(canvas,finderDesk,WindowFill,Edge,8);
        Box(canvas,new(17,17,245,16),Wall,Edge,4);
        Label(canvas,"Plan",new(23,20),9,Ink);
        if(key=="StartSearchEverything")
        {
            Label(canvas,L("Applications"),new(23,38),8,Ink);
            Label(canvas,"Plan Board",new(28,50),9,Ink);
            if(settings.StartSearchEverything)
            {
                Label(canvas,L("Files · Everything"),new(23,66),8,Ink);
                Label(canvas,"Plan.pdf",new(28,78),9,MayFinderAppearance.Ink);
            }
            return L(settings.StartSearchEverything?"Everything must be running to return files.":"Applications");
        }
        string url=StartWebSearch.Url(settings.StartSearchEngine,"Plan");
        string browser=source is ComboBox {SelectedItem:string item}?item:L("System default");
        Label(canvas,"Ctrl+Enter",new(23,40),9,Ink);
        Label(canvas,key=="StartSearchBrowser"?browser:settings.StartSearchEngine,new(23,55),10,Ink);
        return url;
    }


    private static string Journey(params string[] controls)=>string.Join(" → ",controls.Select(L));
    private static Rect Map(Rect bounds,Point origin,double scale)=>new(origin.X+bounds.X*scale,origin.Y+bounds.Y*scale,bounds.Width*scale,bounds.Height*scale);
    private static double MetricPercent(string id)=>id switch{"cpu"=>37,"ram"=>61,"gpu"=>23,"disk-activity"=>32,_=>68};
    private static string MetricLabel(string id)=>id switch
    {
        "cpu"=>"CPU","ram"=>L("Memory"),"gpu"=>"GPU","network"=>L("Network activity"),"disk-activity"=>L("Disk activity"),
        _=>MayFinderDrivePins.Caption(MayFinderDrivePins.FromPanel("widget-"+id)??"C:")
    };
    private static string MetricSample(string id)=>id=="network"?SlotSample("Network").Replace("\n"," · ",StringComparison.Ordinal):$"{MetricPercent(id):0}%";
}
