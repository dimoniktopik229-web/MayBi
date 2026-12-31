using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

// Static, local examples of the controls in this section. Repaint values without rebuilding editors.
internal sealed class SettingsScene : FrameworkElement
{
    internal static readonly string[] Sections={"MayBi updates","What’s new","Weather","Cinema mode","Desktop widget starters","Desktop monitoring widgets","Utility icons","Pinned items","Start mascot","Start background","Profiles and local rules","Widget builder","Local activity history","Saved notification history","Downloads and PC status","Theme","Appearance packs","Media sources","Activity capsules","Smart warnings","Screen recording","Text from screen","Floating notes","Microphone ducking","File to phone","Capsule sizes","Pet appearance","Floating widget visibility","Monitoring placement","MayFinder appearance","Left capsule","Traffic counting by app","Edge monitoring","Start monitoring","Refresh frequency","Interface effects","Advanced rendering","Wallpapers","MayBi Start","Start sections","Start position","Start search","Search phrases","Independent displays","MayDock","MayStage","Stage placement and visibility","Stage thumbnails","Always on top","Stage look","Window arranging","Stage groups","MayStage app rules","Application library","Hot corners","Original Windows taskbars","Other apps","Feature usage","Your setup","Ambient light","Notification presentation","Visualizer","Lyrics","Move & resize","Completion sound","AI companion","Shape","Settings material","Color & material","Surface","Controls & outlines","Typography","Text and navigation","Motion","Animation performance","Dock placement","Display","Closed island","Open panel","Hover preview","Hover & swipe","Enabled widgets & order","Quick access tiles","Function icons","Individual tools","Hover pages","Clipboard history","Focus sessions","Stopwatch","Automatic tucking","Island hide shortcuts","Manual tuck shortcut","Panel navigation","Drag to Island","Detachable previews","Closed cover gestures","Automatic activity","Notch gestures","Global hotkey","Hide or show the island","Closed media display","Waveform source","Live signal","Live feedback","Volume mixer","Audio behavior","Header wheel","Clock","Monitor details","Launch display","Shortcuts","Layout profile","Notifications","Progress on the island","Updates","Reset preferences","Behavior","Local storage","Language & accessibility","Private diagnostics","About MayBi","General","Activity capsule on the right","Background","Blur","Color","Cursor trail","Effect","Effect on top","Glow colors","Image","Light","Pause","Save","Shapes","Soft windows","Sound pack","Style","Styles","What glows","When to stay quiet","When to step aside","Which sounds play"};
    private readonly string kind;
    internal string Section=>kind;
    private readonly Settings s;
    internal SettingsScene(string kind,Settings settings){if(!Sections.Contains(kind))throw new ArgumentException("Unknown Settings example: "+kind);this.kind=kind;s=settings;ClipToBounds=true;IsHitTestVisible=false;}
    internal sealed record WidgetTile(Rect Bounds,FormattedText Label);
    internal static WidgetTile[] WidgetTiles(Settings settings,double pixelsPerDip=1)
    {
        var labels=settings.Widgets.Where(widget=>widget.Enabled).Select(widget=>new FormattedText(Localization.Text(Settings.Names[widget.Id]),CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),10,UI.Brush("#F3F4F6"),pixelsPerDip){MaxTextWidth=60,Trimming=TextTrimming.None}).ToArray();
        var result=new WidgetTile[labels.Length];double y=15;
        for(int row=0;row<labels.Length;row+=5)
        {
            double height=Math.Max(28,labels.Skip(row).Take(5).Max(label=>label.Height)+12);
            for(int column=0;column<5 && row+column<labels.Length;column++)result[row+column]=new(new Rect(16+column*79,y,72,height),labels[row+column]);
            y+=height+7;
        }
        return result;
    }
    protected override Size MeasureOverride(Size available)
    {
        double height=126;
        if(kind=="Enabled widgets & order"){var tiles=WidgetTiles(s,VisualTreeHelper.GetDpi(this).PixelsPerDip);height=Math.Max(height,(tiles.LastOrDefault()?.Bounds.Bottom??15)+44);}
        double width=double.IsInfinity(available.Width)?420:available.Width;
        return new(width,height*Math.Min(1,width/420));
    }
    protected override void OnRender(DrawingContext dc)
    {
        if(ActualWidth<=0)return;
        double scale=Math.Min(1,ActualWidth/420);dc.PushTransform(new ScaleTransform(scale,scale));
        var white=UI.Brush("#F2F3F5");var muted=UI.Brush("#ADB3BD");var fill=UI.Brush("#24272D");var line=new Pen(UI.Brush("#626874"),1);var edge=new Pen(UI.Brush("#16FFFFFF"),.75);edge.Freeze();
        void Box(double x,double y,double w,double h,Brush? brush=null,double r=8)=>dc.DrawRoundedRectangle(brush??fill,w>=28 && h>=22?edge:null,new Rect(x,y,w,h),r,r);
        void Text(string value,double x,double y,double size=12,bool bold=false,Brush? brush=null,double maxWidth=400)
        {var t=new FormattedText(Localization.Text(value),CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,bold?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal),size,brush??white,VisualTreeHelper.GetDpi(this).PixelsPerDip){MaxTextWidth=Math.Max(10,Math.Min(maxWidth,405-x)),MaxTextHeight=42,Trimming=TextTrimming.CharacterEllipsis};dc.DrawText(t,new Point(x,y));}
        void Line(double x,double y,double xx,double yy)=>dc.DrawLine(line,new Point(x,y),new Point(xx,yy));
        void Toggle(double x,double y,bool on){Box(x,y,30,16,on?white:fill,8);dc.DrawEllipse(on?fill:muted,null,new Point(x+(on?22:8),y+8),5,5);}
        void Bar(double x,double y,double w,double value){Box(x,y,w,3,fill,1);Box(x,y,Math.Max(1,w*Math.Clamp(value,0,1)),3,white,1);}
        void Keys(string key,double x,double y,double w=90){Box(x,y,w,30);Text(key,x+10,y+7,11);}
        void Silhouette(double x,double y,double w,double h,bool notch)
        {
            var geometry=IslandGeometry.Create(w,h,s.Radius,notch);dc.PushTransform(new TranslateTransform(x,y));
            dc.DrawGeometry(UI.Brush(s.Background),edge,geometry);
            if(s.GlassStyle && !MonitoringPolicy.SimplifyEffects(s)){dc.PushOpacity(s.GlassStrength*.5);dc.DrawGeometry(IslandSurface.GlassMaterial,null,geometry);dc.Pop();}
            dc.Pop();
        }
        void Island(double x=105,double y=20,double w=210,double h=34){Silhouette(x,y,w,h,s.Preset=="Mac");Text(Localization.Text("Music"),x+20,y+9,11,true);Text(Localization.Text("12:45"),x+w-54,y+9,11,true);}
        void Wave(double x,double y){for(int i=0;i<25;i++){double h=4+15*Math.Pow(Math.Sin(i*.37+1),2)*(.7+.3*Math.Cos(i*.13));Box(x+i*3.6,y-h/2,1.5,h,white,1);}}
        void Cover(double x,double y,double size)
        {
            if(System.Windows.Application.Current is App app && app.Media?.Artwork is ImageSource artwork){dc.PushClip(new RectangleGeometry(new Rect(x,y,size,size),5,5));dc.DrawImage(artwork,new Rect(x,y,size,size));dc.Pop();}
            else {Box(x,y,size,size,UI.Brush("#737D8C"),5);dc.DrawEllipse(null,new Pen(white,1),new Point(x+size/2,y+size/2),size*.27,size*.27);}
        }
        void Note(string message)=>Text(message,14,99,11,false,muted);
        var widgetTiles=kind=="Enabled widgets & order"?WidgetTiles(s,VisualTreeHelper.GetDpi(this).PixelsPerDip):Array.Empty<WidgetTile>();
        double widgetBottom=widgetTiles.LastOrDefault()?.Bounds.Bottom??15;
        Box(0,0,420,kind=="Enabled widgets & order"?Math.Max(124,widgetBottom+42):124,UI.Brush("#191C21"),10);
        switch(kind)
        {
            case "Weather":
                Box(27,20,366,85);Text("Weather",42,31,12,true);
                Text(s.WeatherUnits=="Fahrenheit"?"64 °F":"18 °C",42,52,25,true);
                Text("Cloudy",225,54,12,false,muted);
                break;
            case "Profiles and local rules":
                Text("Work",24,16,11,true);Text("Game",150,16,11,true);Text("Rest",276,16,11,true);
                for(int i=0;i<3;i++){Box(22+i*126,40,116,37);Toggle(32+i*126,50,ModeProfile.Active(s)==ModeProfile.Ids[i]);}
                Note("Apply a profile without changing your island layout.");break;
            case "Widget builder":
                Box(24,14,164,75,MayFinderAppearance.Capsule,14);Text("Clock",38,24,13,true);Text("CPU",38,49,11);Bar(78,58,78,.37);
                Text("Widget builder",206,26,13,true);Text("Quick access",206,49,11);Note("Create and arrange your own desktop monitoring cards.");break;
            case "Local activity history":
                Text("Local activity history",22,16,13,true);Toggle(367,16,s.LocalActivityHistory);
                Text("Keep local app usage totals",22,45,11);Toggle(367,45,s.LocalAppUsageHistory);
                Text("Activity history retention",22,76,11);Text(s.LocalActivityRetentionDays.ToString(),374,76,11);break;
            case "Saved notification history":
                Text("Save notification history on this PC",22,16,12,true);Toggle(367,16,s.PersistNotificationHistory);
                Box(24,44,370,34);Text("Search notifications",38,52,11,false,muted);Note("Notification history retention");break;
            case "Downloads and PC status":
                Box(24,21,177,59);Text("Downloads",38,34,13,true);Bar(38,61,137,.5);
                Box(218,21,177,59);Text("PC status",232,34,13,true);Bar(232,61,137,.25);break;
            case "General":
            case "Activity capsule on the right":
            case "Activity capsules":
                Island(24,39,180,34);for(int i=0;i<3;i++){dc.PushOpacity(i==1?1:.5);Box(250,7+i*30,96,26,MayFinderAppearance.Capsule,10);Text(new[]{"00:18","04:59","68%"}[i],274,12+i*30,11,true);dc.Pop();}Note("Click: carousel. Scroll up or down: another activity.");break;
            case "Smart warnings":
                Box(27,15,366,36,Brushes.Black,13);Text("Memory almost full",44,22,13,true);Text(Localization.Format("Memory usage above, %")+" "+s.SmartRamPercent,28,64,11);Text(Localization.Text("Free space below, GB")+" "+s.SmartDiskFreeGb.ToString("0.#"),235,64,11);Note("Warnings appear inside the island. The cooldown applies separately to each reason.");break;
            case "Screen recording":
                Box(24,15,174,72,UI.Brush("#334D5A"),5);Box(37,29,146,44,UI.Brush("#DDE8ED"),3);Box(45,37,45,29,UI.Brush("#7894A3"),2);Line(102,43,170,43);Line(102,52,157,52);Text(s.CaptureRecording720p?"720p":"Source resolution",221,23,14,true);Text(s.CaptureRecordingFps+" FPS",221,49,12);Toggle(340,52,s.CaptureRecordingMicrophone);Note("MP4 · H.264 · hardware encoding when available");break;
            case "Cinema mode":
                Box(24,15,174,72,Brushes.Black,5);Box(37,29,146,44,UI.Brush("#26343E"),3);Island(250,30,110,30);Text("Cinema mode",250,70,12,true);break;
            case "Text from screen":
                Box(24,15,170,72,UI.Brush("#26343E"),5);Text("Meeting notes",35,26,13,true);Text("Selected text",35,50,11);dc.DrawRectangle(null,new Pen(white,1),new Rect(31,44,148,23));Line(209,51,235,51);Text("Recognized text",250,26,13,true);Keys("Copy text",250,51,126);Note("Text recognition stays on this device.");break;
            case "Floating notes":
                Box(25,24,158,57,MayFinderAppearance.Capsule,12);Text("Floating note",38,34,13,true);Text("Drag to align",38,57,11);Text("Auto-hide floating notes",216,22,12);Toggle(351,47,s.FloatingNoteAutoHide);Text("Align notes to widget grid",216,72,11);Note("Pinned and focused notes stay visible.");break;
            case "Microphone ducking":
                Text("Music app",24,20,13,true);Bar(24,54,162,.72);Text("72%",24,68,12);Text("Music volume during speech",229,20,12);Bar(229,54,162,s.MusicDuckingPercent/100d);Text(s.MusicDuckingPercent+"%",229,68,12);Note("Only selected app sessions are changed. Microphone peak detection does not record or save audio.");break;
            case "File to phone":
                Box(25,23,100,52);Text("Report.pdf",36,39,12,true);Line(143,49,229,49);Line(217,41,229,49);Line(217,57,229,49);dc.DrawRoundedRectangle(null,line,new Rect(255,13,48,77),8,8);Text("Phone transfer",319,28,11);Text(s.PhoneTransferExpiryMinutes+" min",319,53,11);Note("Example only · no file is sent");break;
            case "Capsule sizes":
                Text(Localization.Text("Left capsule size"),24,18,13,true);Text(Localization.Text("Right capsule size"),224,18,13,true);
                Text(s.MayFinderLeftCapsuleWidth>0||s.MayFinderLeftCapsuleHeight>0?$"{s.MayFinderLeftCapsuleWidth:0} × {s.MayFinderLeftCapsuleHeight:0}":Localization.Text("Default"),24,52,14);
                Text(s.MayFinderRightCapsuleWidth>0||s.MayFinderRightCapsuleHeight>0?$"{s.MayFinderRightCapsuleWidth:0} × {s.MayFinderRightCapsuleHeight:0}":Localization.Text("Default"),224,52,14);Note(Localization.Text("Capsule sizes"));break;
            case "Pet appearance":
                Text(Localization.Text("Pet reactions"),24,18,15,true);Toggle(350,20,s.PetLiveReactions);Text(Localization.Format("{0}%",s.PetReactionChance),24,52,13);Text(Localization.Text("Timer appearance")+" · "+Localization.Text(s.PowerTimerAppearance),144,52,11);Note(Localization.Text("Preview pet animations"));break;
            case "Floating widget visibility":
                Text(Localization.Text("MayBi Start"),24,18,12,true);Toggle(170,18,s.StartMenuAutoHide);Text(Localization.Text("MayFinder"),230,18,12,true);Toggle(360,18,s.MayFinderControlsAutoHide);Text(Localization.Text("Left capsule"),24,56,12);Toggle(170,56,s.MayFinderLeftCapsuleAutoHide);Text(Localization.Text("Edge monitoring"),230,56,12);Toggle(360,56,s.MayFinderMonitoringAutoHide);break;
            case "Desktop widget starters":
                for(int i=0;i<3;i++){Box(22+i*126,18,116,60,MayFinderAppearance.Capsule,12);Text(new[]{"Clock","Notes","Media"}[i],36+i*126,30,12,true);Text("+",36+i*126,52,13,false,muted);}
                Note("Start from a ready widget and edit it later.");break;
            case "Desktop monitoring widgets":
                var desktopMonitors=new[]{("CPU",.37),("RAM",.58),("GPU",.21)};
                for(int i=0;i<desktopMonitors.Length;i++){Box(22+i*126,18,116,60,MayFinderAppearance.Capsule,12);Text(desktopMonitors[i].Item1,36+i*126,30,12,true);Bar(36+i*126,58,88,desktopMonitors[i].Item2);}
                Note("Monitoring cards stay on the desktop under your windows.");break;
            case "Utility icons":
                Box(40,30,340,46,MayFinderAppearance.Capsule,16);for(int i=0;i<5;i++)Box(58+i*64,40,28,28,UI.Brush("#5C7A8C"),8);
                Note("Utility icons sit next to your pinned apps in MayDock.");break;
            case "Pinned items":
                Box(40,30,340,46,MayFinderAppearance.Capsule,16);for(int i=0;i<6;i++)Box(56+i*53,40,28,28,i==2?UI.Brush("#8FB3C7"):UI.Brush("#5C7A8C"),8);
                Note("Drag to reorder pinned items.");break;
            case "Start mascot":
                Box(24,18,120,64,UI.Brush("#26343E"),14);Text("Spark",40,40,13,true);
                Text("Start mascot",170,26,13,true);Text("Shown in MayBi Start",170,50,11,false,muted);break;
            case "Start background":
                Box(24,14,180,74,UI.Brush("#334D5A"),12);Box(36,26,156,50,UI.Brush("#DDE8ED"),8);
                Text("Start background",224,26,13,true);Text("Blur and tint behind MayBi Start",224,50,11,false,muted);break;
            case "Monitoring placement":
                Text(Localization.Text("Move monitoring pins"),24,18,14,true);Toggle(350,20,s.MayFinderMonitoringMoveEnabled);Text(Localization.Text("Monitoring grid size")+" · "+s.MayFinderMonitoringGridSize+" px",24,55,12);Toggle(350,55,s.MayFinderMonitoringSnapToGrid);Note(Localization.Text("Reset monitoring positions"));break;
            case "Appearance packs":
            case "Theme":
            case "MayFinder appearance":
                Text(Localization.Text("MayFinder appearance"),24,18,15,true);Text(Localization.Text(s.MayFinderStyle switch{"Dark"=>"Black theme","Light"=>"White theme","System"=>"Follow Windows",_=>"Liquid glass"}),24,52,13);Note(Localization.Text("MayFinder"));break;
            case "Media sources":
                Text(Localization.Text("Switch to the app that starts playing"),24,18,12,true,null,305);Toggle(350,20,s.MediaFollowsPlayback);Text(Localization.Text("Exclude browser media sessions"),24,55,12,false,null,305);Toggle(350,56,s.ExcludeBrowserMedia);break;
            case "Left capsule":
                Box(24,22,164,46,Brushes.Black,18);Text(Localization.Text(MayFinderSlotSettings.Caption(MayFinderSlotSettings.ActiveSource(s))),36,37,12,true,null,140);Island(210,27,188,36);Note(Localization.Text("Left capsule content"));break;
            case "Traffic counting by app":
                Box(24,20,170,50,Brushes.Black,14);Text("↓ 4,2 MB/s",38,28,11,true);Text("↑ 820 KB/s",38,46,11);Text(Localization.Text("MayBi service"),220,30,13,true);Toggle(350,30,s.NetworkCountersAutomatic);Note(Localization.Text("Traffic counting by app"));break;
            case "Start monitoring":
                var startMonitors=new[]{("CPU",s.MayFinderCpuEnabled),("RAM",s.MayFinderRamEnabled),("GPU",s.MayFinderGpuEnabled),("Network",s.MayFinderNetworkEnabled),("Disk activity",s.MayFinderDiskActivityEnabled)};
                for(int i=0;i<startMonitors.Length;i++){double x=22+i%3*133,y=17+i/3*38;Text(Localization.Text(startMonitors[i].Item1),x,y,11,true,null,116);Toggle(x,y+17,startMonitors[i].Item2);}Note(Localization.Text("MayBi Start"));break;
            case "Edge monitoring":
                Text(Localization.Text("Edge monitoring"),24,18,15,true);var pinnedDisks=MayFinderDrivePins.Selected(s);Text(pinnedDisks.Length>0?string.Join(" · ",pinnedDisks.Select(MayFinderDrivePins.Caption)):Localization.Text("Hidden"),24,51,12);Toggle(350,22,s.MayFinderEdgeCpuEnabled||s.MayFinderEdgeRamEnabled||s.MayFinderEdgeGpuEnabled||s.MayFinderEdgeNetworkEnabled||pinnedDisks.Length>0);Note(Localization.Text("MayFinder"));break;
            case "Refresh frequency":
                var streams=new[]{("CPU",MonitoringStream.Cpu),("RAM",MonitoringStream.Ram),("GPU",MonitoringStream.Gpu),("Network",MonitoringStream.Network),("Disk",MonitoringStream.Disk)};
                for(int row=0;row<streams.Length;row++)
                {
                    double y=12+row*16;int interval=MonitoringPolicy.Interval(s,streams[row].Item2);
                    Text(streams[row].Item1,22,y,10,true);Text(Localization.Format("{0} seconds",interval),108,y,10);
                    for(int second=0;second<=10;second++)if(second%interval==0)Box(190+second*18,y+4,4,6,white,1);
                }
                Note(Localization.Text("Shared schedule · visible widgets only"));break;
            // Studio pages draw their own live stage; their sections share the effects example here.
            case "Background":
            case "Blur":
            case "Color":
            case "Cursor trail":
            case "Effect":
            case "Effect on top":
            case "Glow colors":
            case "Image":
            case "Light":
            case "Pause":
            case "Save":
            case "Shapes":
            case "Soft windows":
            case "Sound pack":
            case "Style":
            case "Styles":
            case "What glows":
            case "When to stay quiet":
            case "When to step aside":
            case "Which sounds play":
            case "Interface effects":
                bool simplified=MonitoringPolicy.SimplifyEffects(s);
                Silhouette(24,24,150,45,s.Preset=="Mac");
                Text(Localization.Text("Economy mode"),202,20,13,true);Toggle(352,22,s.EcoMode);
                Text(simplified?Localization.Text("Simplified effects"):Localization.Text("Your selected effects"),202,52,11);
                Note(Localization.Text("Monitoring intervals remain independent"));break;
            case "Advanced rendering":
                bool compatibility=s.InterfaceRenderMode=="SoftwareOnly";
                Box(22,17,175,64);Box(220,17,175,64);
                Text(Localization.Text("Automatic"),34,28,12,!compatibility);Text(Localization.Text("Compatibility (CPU)"),232,28,12,compatibility);
                Toggle(34,53,!compatibility);Toggle(232,53,compatibility);
                Note(Localization.Text("Rendering choice applies after restart"));break;
            case "Wallpapers":
                dc.DrawRoundedRectangle(null,line,new Rect(24,18,160,66),5,5);dc.DrawRoundedRectangle(null,line,new Rect(216,18,160,66),5,5);
                Line(104,84,104,92);Line(80,92,128,92);Line(296,84,296,92);Line(272,92,320,92);
                Text(Localization.Format("Library: {0}",s.WallpaperLibrary.Count),37,30,12,true);
                Text(Localization.Format("Displays: {0}",s.WallpaperAssignments.Count),230,30,12,true);
                Text(Localization.Text("Image · video · Wallpaper Engine"),37,57,10,false,null,130);
                Note(Localization.Text("Apply wallpapers separately to each display"));break;
            case "Independent displays":
                Box(18,13,180,92,UI.Brush("#35434D"),12);Box(222,13,180,92,UI.Brush("#35434D"),12);
                for(int i=0;i<4;i++){Box(44+i*30,79,23,20,UI.Brush("#687783"),6);Box(239+i*29,79,22,20,UI.Brush("#687783"),6);}
                Box(161,30,26,38,UI.Brush("#667581"),5);Box(365,30,26,38,UI.Brush("#667581"),5);
                Note(Localization.Text("Independent displays"));break;
            case "MayDock":
                Box(25,34,370,54,UI.Brush("#35434D"),17);for(int i=0;i<7;i++){double x=38+i*50;Box(x,44,34,32,UI.Brush("#687783"),9);if(i<4)Bar(x+10,80,14,1);}Note("Pinned and running apps");break;
            case "Application library":
                Box(16,7,389,103,UI.Brush("#24313B"),14);for(int i=0;i<8;i++){double x=42+i%4*84,y=19+i/4*40;Box(x,y,32,30,UI.Brush("#4D6170"),8);}Note("Arrange and search installed apps");break;
            case "Original Windows taskbars":
                Box(20,12,378,94,UI.Brush("#24313B"),12);if(!s.WindowsTaskbarHideEnabled){Box(26,82,365,17,UI.Brush("#57636C"),4);for(int i=0;i<5;i++)Box(160+17*i,85,12,11,UI.Brush("#CED5DA"),3);}Text(s.WindowsTaskbarHotkeyModifiers+"+"+s.WindowsTaskbarHotkeyKey,48,34,13,true);Note(Localization.Text("Hide / show Windows taskbars"));break;
            case "MayStage":
                for(int i=0;i<3;i++){double x=15+i*133;Box(x,12,122,78,UI.Brush("#35434D"),10);Box(x+7,18,108,49,UI.Brush("#667581"),5);Text("Window",x+12,71,10);}Note("Live window previews");break;
            case "Stage placement and visibility":
                Box(20,12,380,91,UI.Brush("#35434D"),10);Box(113,21,194,72,UI.Brush("#424F59"),5);
                if(s.MayStageEnabled&&s.MayStageVisibility!="Hover")Box(s.MayStageEdge=="Left"?26:348,22,46,67,UI.Brush("#687783"),5);
                Note(Localization.Text("MayStage side")+" · "+Localization.Text(s.MayStageEdge));break;
            case "Stage thumbnails":
                for(int i=0;i<2;i++){double x=32+i*173;Box(x,16,149,75,UI.Brush("#35434D"),9);if(s.MayStageLivePreviews){Box(x+8,23,133,45,UI.Brush("#667581"),5);Line(x+23,52,x+100,52);}else Box(x+62,33,24,24,white,6);if(s.MayStageShowWindowTitle)Text("Window",x+9,70,10);}
                Note(Localization.Text("Preview size")+" · "+s.MayStagePreviewSize+" px");break;
            case "Always on top":
            {
                var pinColor=WindowPinPolicy.ColorFor(s,ThemePalette.LiveAccent(ThemeSurface.Island,s));
                Brush disc=Accessibility.HighContrast?SystemColors.HighlightBrush:new SolidColorBrush(pinColor);
                dc.DrawRoundedRectangle(SettingsTheme.Card,null,new Rect(95,26,230,68),8,8);
                if(s.HighlightPinnedWindows){dc.DrawEllipse(UI.Brush("#F2221E1C"),null,new Point(305,20),13,13);dc.DrawEllipse(disc,null,new Point(305,20),10,10);}
                Text("Always on top",114,50,13,true);
                Note(Localization.Text("Highlight pinned windows"));break;
            }
            case "Hot corners":
            {
                dc.DrawRoundedRectangle(SettingsTheme.Card,null,new Rect(100,22,220,128),10,10);
                // The six places of the screen; the ones with an action are lit.
                foreach(var (action,x,y) in new[]{(s.HotCornerTopLeft,100d,22d),(s.HotCornerTopRight,320d,22d),(s.HotCornerBottomLeft,100d,150d),(s.HotCornerBottomRight,320d,150d),(s.HotCornerLeft,100d,86d),(s.HotCornerRight,320d,86d)})
                    dc.DrawEllipse(s.HotCornersEnabled&&action is {Length:>0} and not "None"?UI.Brush("#EFA27E"):UI.Brush("#55FFFFFF"),null,new Point(x,y),7,7);
                Note(Localization.Text("Run actions in screen corners"));break;
            }
            case "Stage look":
            {
                double radius=s.MayStageCardStyle switch{"Soft"=>11,"Framed"=>7,_=>5};
                for(int i=0;i<3;i++)
                {
                    double x=24+i*128;Box(x,14,112,66,UI.Brush("#35434D"),radius+3);Box(x+6,20,100,48,UI.Brush("#667581"),radius);
                    bool ring=i==0&&s.MayStageHighlightActive||s.MayStageCardStyle=="Framed";
                    if(ring)dc.DrawRoundedRectangle(null,new Pen(i==0&&s.MayStageHighlightActive?white:muted,i==0?2:1),new Rect(x+5,19,102,50),radius+1,radius+1);
                    if(!s.MayStageTitlesOnHover||i==1)Text("Window",x+8,70,10);
                }
                Note(Localization.Text("Stage card style")+" · "+Localization.Text(s.MayStageCardStyle+" cards"));break;
            }
            case "Window arranging":
            {
                Box(20,12,380,84,UI.Brush("#24313B"),10);Box(352,20,40,68,UI.Brush("#687783"),6);
                double gap=Math.Clamp(s.MayStageArrangeGap,0,48)/4;
                var window=s.MayStageArrange switch
                {
                    "Aside"=>new Rect(212,26,126,58),"Center"=>new Rect(122,26,150,58),
                    "Fill"=>new Rect(26+gap,18+gap,320-2*gap,72-2*gap),_=>new Rect(270,26,126,58)
                };
                Box(window.X,window.Y,window.Width,window.Height,UI.Brush("#667581"),6);Line(window.X+10,window.Y+14,window.X+window.Width-10,window.Y+14);
                Note(Localization.Text("Arrange opened windows")+" · "+Localization.Text(s.MayStageArrange switch{"Aside"=>"Move beside MayStage","Center"=>"Center in free space","Fill"=>"Fill free space",_=>"Leave in place"}));break;
            }
            case "Stage groups":
                if(s.MayStageGroupByApp)Box(24,12,255,78,UI.Brush("#35434D"),9);
                if(s.MayStageGroupByApp&&s.MayStageCompactStack){Box(48,26,121,51,UI.Brush("#475966"),6);Box(38,19,121,50,UI.Brush("#667581"),6);}
                else{Box(38,20,100,52,UI.Brush("#667581"),6);Box(s.MayStageGroupByApp?151:180,20,100,52,UI.Brush("#65707C"),6);}
                Note("Group windows of the same app");break;
            case "MayStage app rules":
                Text("Stage · pinned first",23,16,11);Text("Stage · priority",23,44,11);Text("Stage · excluded",23,72,11);
                Note(s.MayStageAppPreferences.Count==0?"No custom MayStage app rules.":"MayStage app rules");break;
            case "Search phrases":
                var sample=s.StartCommandAliases.FirstOrDefault();
                var target=sample==null?null:StartUniversalSearch.MatchAlias(s.StartCommandAliases,sample.Phrase);
                Box(20,14,380,42,SettingsTheme.CardRaised,10);
                Text(sample?.Phrase??Localization.Text("my shelf"),32,27,13,true,null,350);
                Box(20,67,380,37,SettingsTheme.FloatingSurface,10);
                Text(Localization.Text(target?.Title??"Downloads"),32,77,13,true,null,350);
                break;
            case "MayBi Start":
            case "Start sections":
            case "Start position":
            case "Start search":
                Box(240,12,165,96,Brushes.Black,22);Text(Localization.Text("MayBi Start"),258,25,14,true);Text(Localization.Text("Notes"),258,52,11);Text(Localization.Text("Timer"),334,52,11);Text(Localization.Text("Screen corner"),24,32,13);Note(Localization.Text("Hover to wink · click to open"));break;
            case "Feature usage":
                Text(Localization.Text("Choose what runs"),24,18,18,true);Text(s.Widgets.Count(w=>w.Enabled)+Localization.Text(" enabled widgets"),24,51,12);Note(Localization.Text("Essentials or Custom · background switches stay explicit"));break;
            case "Your setup":
                Text(Localization.Text("Your next step"),24,18,18,true);Text(Localization.Text("Music · AI · Voice · Lyrics · Weather"),24,51,12);Note(Localization.Text("Saved settings and verified connections have distinct statuses"));break;
            case "AI companion":
                dc.DrawEllipse(UI.Brush("#23262D"),new Pen(UI.Brush("#777D88"),1),new Point(53,51),24,24);dc.DrawRoundedRectangle(white,null,new Rect(42,37,7,16),3.5,3.5);dc.DrawRoundedRectangle(white,null,new Rect(57,37,7,16),3.5,3.5);Text(Localization.Text("Connect your AI"),94,24,15,true);Text(Localization.Text("Provider → model → chat / voice"),94,51,12);Keys(Localization.Text("Local key"),298,23,95);Note(Localization.Text("Optional · keys in Windows Credential Manager · session capture controls"));break;
            case "Shape":
                Silhouette(28,22,160,36,true);Silhouette(228,22,160,36,false);Text(Localization.Text("Notch · attached to edge"),30,69,11);Text(Localization.Text("Pill · floating"),230,69,11);Note(Localization.Text("Current: ")+(s.Preset=="Mac"?"Notch":"Pill"));break;
            case "Settings material":
                Box(22,18,168,65,IslandSurface.GlassMaterial);Text(Localization.Text("Settings window"),34,31,13,true);Text(SettingsBackdrop.Requested(s),34,55,11);Text(Localization.Text("Island stays independent"),210,32,11);Note(Localization.Text("Schematic only - actual status appears below"));break;
            case "Color & material":
                Box(22,19,216,68,UI.Brush(s.Background));Box(36,33,34,34,ThemePalette.AccentBrush(ThemeSurface.Island, s));Text(Localization.Text("Song title"),82,34,14,true,UI.ContrastText(s.Background));Text(s.GlassStyle?Localization.Text("Black glass"):Localization.Text("Solid surface"),82,57,11,false,UI.ContrastText(s.Background));Text(Localization.Format("Opacity {0:0}%", s.Opacity*100),256,28);Text(Localization.Format("Glass {0:0}%", s.GlassStrength*100),256,52);Note(Localization.Text("Your island color and material"));break;
            case "Surface":
                var glass=new LinearGradientBrush(UI.Brush(s.Background).Color,UI.Brush("#3E424A").Color,90){Opacity=.25+s.GlassStrength*.6};
                Box(24,18,176,61,Brushes.Black);Box(224,18,176,61,glass);Text(Localization.Text("Solid"),39,38,14,true);Text(Localization.Text("Glass"),240,38,14,true);Note(Localization.Format("Glass intensity {0:0}% · black glass {1}", s.GlassStrength*100, (s.GlassStyle?"on":"off")));break;
            case "Controls & outlines":
                Box(18,24,112,34,UI.Brush(s.ControlFill));Text(Localization.Text("Button"),36,33,12,false,UI.ContrastText(s.ControlFill));dc.DrawRoundedRectangle(null,new Pen(UI.Brush(s.ControlBorder),1),new Rect(146,24,122,34),6,6);Text(Localization.Text("Input field"),158,33);Box(284,24,116,34,UI.Brush(s.SelectionFill));Text(Localization.Text("Selected tab"),296,33,12,false,UI.ContrastText(s.SelectionFill));Note(Localization.Text("Button fill · input outline · selected state"));break;
            case "Typography":
                Text(Localization.Text("Song title"),24,23,21,s.BoldMediaTitle);Text(Localization.Text("Artist name"),24,54,12,false,muted);Text(Localization.Text("Panel heading"),232,27,16,s.BoldHeadings);Text(Localization.Text("Body text stays regular"),232,56,11,false,muted);Note(Localization.Text("Current title weights; body text stays the same"));break;
            case "Text and navigation":
                foreach(var item in new[]{("Media",22d),("Focus",112d),("Status",202d),("Tools",292d)}){Box(item.Item2,22,76,46);if(s.CategoryStyle=="Dots"){dc.DrawEllipse(white,null,new Point(item.Item2+38,44),3,3);continue;}if(s.CategoryStyle!="Text")dc.DrawEllipse(null,new Pen(white,1.4),new Point(item.Item2+38,36),6,6);if(s.CategoryStyle!="Icons")Text(item.Item1,item.Item2+14,s.CategoryStyle=="Text"?38:49,11);}Note(Localization.Text("Navigation · ")+s.CategoryStyle.Replace("IconsLabels","Icons + labels"));break;
            case "Motion":
                Box(23,28,68,22,Brushes.Black);Text(Localization.Text("Music"),34,33,9);Line(108,40,176,40);Box(193,16,135,63,Brushes.Black);Cover(203,25,22);Text(Localization.Text("Song title"),234,28,10,true);Bar(204,65,112,.4);Text(s.ReduceMotion?Localization.Text("Instant state change"):Localization.Format("{0:0} ms transition", s.AnimationMs),23,78,11);Text(Localization.Text("Closed → open"),193,87,11,false,muted);break;
            case "Animation performance":
                Text(Localization.Text("Eco"),24,16,12,true);Text(Localization.Text("Auto"),24,42,12,true);Text(Localization.Text("Maximum"),24,68,12,true);for(int row=0;row<3;row++)for(int i=0;i<(row+1)*8;i++)Box(120+i*10,20+row*26,3,12,white,1);Note(Localization.Text("Illustrative update cadence · your display sets the visible limit"));break;
            case "Dock placement":
                Box(110,12,205,76,UI.Brush("#14171D"),7);dc.DrawRoundedRectangle(null,line,new Rect(110,12,205,76),7,7);
                var marker=s.DockEdge switch{"Left"=>new Rect(111,36,10,30),"Right"=>new Rect(304,36,10,30),"Bottom"=>new Rect(182,77,62,9),"Floating"=>new Rect(182,45,62,12),_=>new Rect(182,14,62,9)};
                dc.DrawRoundedRectangle(white,null,marker,4,4);Note(s.DockEdge+Localization.Text(" · ")+s.DockInset.ToString("0")+Localization.Text(" px inset · panels remain upright"));break;
            case "Display":
                dc.DrawRoundedRectangle(null,line,new Rect(24,17,166,67),5,5);dc.DrawRoundedRectangle(null,line,new Rect(220,17,166,67),5,5);Box(s.DisplayMode is "Follow" or "Selected"?266:70,18,76,12,white,3);if(s.DisplayMode=="Follow"){Line(318,39,332,48);Line(318,39,321,54);Text(Localization.Text("250 ms"),242,39,10);}
                Text(Localization.Text("Primary display"),50,66,11);Text(Localization.Text("Other display"),250,66,11);Note(s.DisplayMode=="Follow"?Localization.Text("Follow cursor · move after 250 ms · waits during interaction"):s.DisplayMode=="Selected"?Localization.Text("Selected display: ")+s.Monitor:Localization.Text("Primary display"));break;
            case "Closed island":
                Island(90,18,240,34);Line(90,69,330,69);Line(90,63,90,75);Line(330,63,330,75);Text(Localization.Format("{0:0} × {1:0} px · radius {2:0} px", s.Width, s.Height, s.Radius),115,77,11);Note(Localization.Format("Horizontal position {0:0}% · top offset {1:0} px", s.Horizontal, s.Top));break;
            case "Open panel":
                Box(24,12,210,76,Brushes.Black);Box(37,23,35,14);Text(Localization.Text("Media"),86,25,10);Text(Localization.Text("Song title"),42,48,13,true);Bar(42,73,172,.4);Text(Localization.Format("{0:0} px wide", s.PanelWidth),253,24);Text(Localization.Format("Inset {0:0} px", s.PanelPadding),253,47,11);Text(Localization.Format("Text {0:0}%", s.PanelScale*100),253,67,11);Note(Localization.Format("Maximum height {0:0} px · spacing {1:0} px", s.PanelMaxHeight, s.SectionGap));break;
            case "Hover preview":case "Hover & swipe":
                Island(20,18,126,27);Line(159,37,199,37);Box(212,12,186,73,Brushes.Black);Text(Localization.Text("Song title"),226,24,13,true);Bar(226,61,156,.35);Text(Localization.Text("Hover"),45,63,11);Note(kind=="Hover & swipe"?Localization.Format("Preview after {0} ms · detail after {1} ms", s.HoverDelayMs, s.HoverDetailDelayMs):Localization.Format("Preview {0:0} × {1:0} px", s.HoverWidth, s.HoverHeight));break;
            case "Enabled widgets & order":
                foreach(var tile in widgetTiles){var bounds=tile.Bounds;Box(bounds.X,bounds.Y,bounds.Width,bounds.Height);dc.DrawText(tile.Label,new Point(bounds.X+6,bounds.Y+6));}Text(Localization.Text("Visible panels, in your chosen order"),14,Math.Max(99,widgetBottom+12),11,false,muted);break;
            case "Function icons":
                int gi=0;foreach(var glyph in FunctionIconCatalog.Icons.Take(8)){double gx=16+gi%4*100,gy=10+gi/4*40;Box(gx,gy,92,32);Text(glyph.Caption,gx+8,gy+7,10,false,null,76);gi++;}Note("Choose function");break;
            case "Quick access tiles":
                int qi=0;foreach(var tile in s.QuickAccessTiles.Where(tile=>tile.Enabled).Take(8)){var entry=QuickAccessCatalog.Find(tile.Id);if(entry==null)continue;double x=16+qi%4*100,y=10+qi/4*40;Box(x,y,92,32);Text(entry.Title,x+6,y+6,10,false,null,80);qi++;}if(qi==0)Text("No quick access tiles selected",24,38,12);Note("Your selected tools, in your chosen order");break;
            case "Individual tools":
                int ti=0;foreach(var item in s.Tools.Take(7)){double x=16+ti%4*100,y=10+ti/4*40;Text(Settings.ToolNames[item.Id],x,y,10,false,item.Enabled?white:muted,92);Toggle(x,y+18,item.Enabled);ti++;}Note(Localization.Text("Disabled tools disappear; their saved data stays"));break;
            case "Hover pages":
                var available=HoverPagePolicy.Pages(s);var enabled=available.Take(4).ToArray();for(int i=0;i<enabled.Length;i++)
                {
                    double x=18+i*99;string id=enabled[i];Box(x,12,88,72,Brushes.Black);
                    Text(id switch{"media"=>Localization.Text("Music"),"files"=>Localization.Text("Shelf"),"notes"=>Localization.Text("Notes"),"clips"=>Localization.Text("Clipboard"),_=>CultureInfo.InvariantCulture.TextInfo.ToTitleCase(id)},x+8,20,10,true,null,72);
                    switch(id)
                    {
                        case "media":Cover(x+8,41,22);Bar(x+36,44,42,.7);Bar(x+36,53,32,.5);Bar(x+8,72,71,.35);break;
                        case "timer":Text(Localization.Text("05:00"),x+10,40,18,true);Bar(x+10,69,67,.45);break;
                        case "focus":dc.DrawEllipse(null,new Pen(muted,2),new Point(x+21,53),10,10);Text(Localization.Text("25:00"),x+37,47,11,true,null,45);Text(Localization.Text("Work session"),x+9,69,9);break;
                        case "calendar":Text(Localization.Text("16"),x+11,39,21,true);Text(Localization.Text("OCT"),x+43,48,10);Bar(x+10,73,66,.6);break;
                        case "tasks":for(int j=0;j<3;j++){dc.DrawRectangle(null,line,new Rect(x+10,42+j*12,6,6));Bar(x+23,45+j*12,50,.7);}break;
                        case "files":for(int j=0;j<3;j++)Box(x+11+j*11,49-j*4,28,25,UI.Brush(j==2?"#737D8C":"#353B45"),3);break;
                        case "system":Text(Localization.Text("CPU   RAM"),x+9,42,9);Bar(x+9,59,69,.3);Bar(x+9,70,69,.6);break;
                        default:Bar(x+10,45,65,.9);Bar(x+10,56,65,.6);Bar(x+10,67,65,.75);break;
                    }
                }Note(Localization.Format("{0} available pages · first {1} shown in this example", available.Length, enabled.Length));break;
            case "Clipboard history":
                Text(Localization.Text("Text"),22,20,12,true);Text(Localization.Text("Copied thought"),22,42,11,false,muted);Text(Localization.Text("Link"),158,20,12,true);Text(Localization.Text("example.com"),158,42,11,false,muted);Box(296,18,40,40);dc.DrawEllipse(muted,null,new Point(324,28),3,3);Line(301,50,312,35);Line(312,35,331,52);Text(Localization.Text("Image"),346,30,11);Toggle(22,74,s.ClipboardHistory);Text(s.ClipboardHistory?Localization.Text("History enabled"):Localization.Text("History off"),64,74,11);Note(Localization.Text("Example items · turning history off deletes saved items"));break;
            case "Stopwatch":
                Text(Localization.Text("Stopwatch"),28,13,12,true);Text(Localization.Text("00:00"),28,33,28,true);Keys(Localization.Text("Start"),205,29,78);Keys(Localization.Text("Reset"),292,29,78);Note(Localization.Text("Start → Pause → Resume · Reset clears elapsed time"));break;
            case "Focus sessions":
                Text(s.FocusMinutes+Localization.Text(":00"),28,20,28,true);Text(Localization.Text("Focus"),30,59,12,false,muted);Line(170,25,170,77);Text(s.BreakMinutes+Localization.Text(":00"),224,20,28,true);Text(Localization.Text("Break"),226,59,12,false,muted);Note(Localization.Text("Used when the next session starts"));break;
            case "Automatic tucking":
                Box(20,18,112,35,Brushes.Black);Text(Localization.Text("Visible"),45,66,11);Box(154,18,112,s.TuckEdge,Brushes.Black,2);Text(Localization.Format("Tucked · {0:0} DIP", s.TuckEdge),164,66,11);dc.DrawRoundedRectangle(null,line,new Rect(288,18,112,35),8,8);Text(Localization.Text("Hidden"),320,66,11);Note(s.AlwaysTucked?Localization.Text("Always tucked · hover the edge for a preview"):Localization.Text("Automatic rules · manual hide removes the whole island"));break;
            case "Island hide shortcuts":
            case "Manual tuck shortcut":
                Keys(s.TuckHotkeyModifiers,24,24,130);Keys(s.TuckHotkeyKey,166,24,40);Text(Localization.Text("Tuck / automatic"),232,30,13,true);Note(Localization.Text("First press tucks · second returns to automatic rules"));break;
            case "Panel navigation":
                Box(20,15,146,68,Brushes.Black);Text(Localization.Text("Media"),35,28,14,true);Line(182,48,234,48);Box(252,15,146,68,Brushes.Black);Text(Localization.Text("Status"),268,28,14,true);Note(Localization.Text("Swipe empty space · Shift + wheel · Ctrl + Tab"));break;
            case "Drag to Island":
                for(int i=0;i<3;i++){Box(28+i*12,34-i*8,42,44,UI.Brush(i==2?"#737D8C":"#3C424C"),4);}Line(110,48,198,48);Box(218,19,180,64,Brushes.Black);Text(Localization.Text("Drop files here"),239,32,14,true);Text(Localization.Text("References · originals stay"),230,59,11);Note(s.DropReveal?Localization.Text("Dragging reveals the drop area"):Localization.Text("Drop reveal disabled"));break;
            case "Detachable previews":
                Box(18,15,151,68,Brushes.Black);Bar(79,24,30,1);Text(Localization.Text("Island preview"),33,49,12);Line(185,48,224,61);Box(244,31,151,57,Brushes.Black);Text(Localization.Text("Mini window"),260,49,12,true);Note(Localization.Text("Drag the grip to position · or use Detach"));break;
            case "Closed cover gestures":
                Cover(22,22,38);Text(Localization.Text("Click"),80,21,13,true);Text(Localization.Text("Play / pause"),80,43,11);Text(Localization.Text("Hold 500 ms"),240,21,13,true);Text(Localization.Text("Choose media session"),240,43,11);Note(s.CoverGestures?Localization.Text("Enabled when the closed icon uses album artwork"):Localization.Text("Cover gestures disabled"));break;
            case "Automatic activity":
                Text(Localization.Text("New song / session ending"),24,20,14,true);Island(26,51,225,30);Text(Localization.Text("Brief preview"),274,57,11);Note(s.SmartActivities?Localization.Text("Appears without taking keyboard focus"):Localization.Text("Automatic previews disabled"));break;
            case "Notch gestures":
                Text(Localization.Text("Mouse wheel"),24,22,13,true);Text(s.WheelAction switch{"volume"=>Localization.Text("Volume"),"pages"=>Localization.Text("Switch tabs"),_=>Localization.Text("Off")},24,49,14);Text(Localization.Text("Middle click"),232,22,13,true);Text(s.MiddleAction switch{"toggle"=>Localization.Text("Play / pause"),"microphone"=>Localization.Text("Mute microphone"),_=>Localization.Text("Off")},232,49,14);Note(Localization.Text("Hover previews always use the wheel to browse"));break;
            case "Global hotkey":case "Hide or show the island":
                bool hide=kind=="Hide or show the island";Keys(hide?s.VisibilityHotkeyModifiers:s.HotkeyModifiers,24,24,130);Keys(hide?s.VisibilityHotkeyKey:s.HotkeyKey,166,24,40);Text(hide?Localization.Text("Hide / show"):Localization.Text("Open / close panel"),232,30,13,true);Note(Localization.Text("Works while another app is focused"));break;
            case "Closed media display":
                Silhouette(32,22,352,40,s.Preset=="Mac");if(s.ClosedMediaIcon=="Artwork")Cover(46,31,22);else Wave(46,42);if(s.ClosedMediaContent=="Waveform")Wave(158,42);else Text(Localization.Text("Song title"),160,34,13,true);Text(Localization.Text("12:45"),334,36,11,true);Note(Localization.Text("Current closed media layout · example title and artwork"));break;
            case "Visualizer":case "Waveform source":case "Live signal":
                Text(s.WaveformSource=="Spectrum"?Localization.Text("Bass → mids → treble"):Localization.Text("Amplitude history"),22,18,13,true);Wave(125,62);Text(s.WaveformSensitivity.ToString("0.##")+Localization.Text("× sensitivity"),270,38,12);Note(s.WaveformSource=="Spectrum"?Localization.Text("Real frequency bands · selected media output mix"):Localization.Text("Measured selected-app amplitude · fast attack, smooth release"));break;
            case "Lyrics":
                Text(Localization.Text("A little closer to the music"),24,17,11,false,muted);Text(Localization.Text("One line, right on time"),24,42,22,true);Text(Localization.Text("Slide     Focus     Karaoke"),24,77,11,false,muted);Toggle(355,20,s.LyricsEnabled);Note(s.LyricsAnimation+Localization.Text(" · Synced lyrics via LRCLIB · no key required"));break;
            case "Move & resize":
                Island(95,22,220,36);Line(88,18,66,18);Line(66,18,66,83);Line(66,83,88,83);Text(Localization.Text("↔"),180,70,20);Toggle(352,28,s.DockUnlocked);Note(Localization.Text("Drag the top grip to move · lower corners resize each state"));break;
            case "Progress on the island":
                Silhouette(24,22,208,34,s.Preset=="Mac");Text("63% · "+ProgressText.Speed(18_900_000),48,31,11,true);Bar(40,52,176,.63);Toggle(352,28,s.ProgressSteam||s.ProgressBrowser||s.ProgressCopy);Note(Localization.Text("Steam, browser downloads and Explorer copies"));break;
            case "Completion sound":
                Text(s.CountdownSound=="Off"?Localization.Text("Silent"):Localization.Text("♪"),25,18,28,true);Wave(119,50);Text(s.CountdownSound,264,25,16,true);Text((s.CountdownSoundVolume*100).ToString("0")+Localization.Text("%"),264,53,12,false,muted);Note(Localization.Text("Timer & Focus · audible without Windows notifications"));break;
            case "Live feedback":
                Island(24,23,208,34);Bar(54,47,146,.66);Text(Localization.Text("Volume / brightness"),252,27,12);Text(Localization.Text("Temporary feedback"),252,50,11,false,muted);Note(Localization.Format("Volume {0} · brightness {1} · quiet motion {2}", (s.VolumeFeedback?"on":"off"), (s.BrightnessFeedback?"on":"off"), (s.WaveformIdleMotion?"on":"off")));break;
            case "Volume mixer":case "Audio behavior":
                Text(Localization.Text("Apps"),24,18,13,true);Text(Localization.Text("Output"),246,18,13,true);Text(Localization.Text("Music app"),24,46,11);Bar(96,55,114,.7);Text(Localization.Text("Windows default"),246,46,11);Text(Localization.Text("Mute or set volume"),24,75,11,false,muted);Note(Localization.Text("Illustrative controls · open the mixer to adjust real audio"));break;
            case "Header wheel":
                Text(Localization.Text("One wheel step"),24,22,15,true);Text(Localization.Format("+{0}%", s.VolumeStep),264,20,26,true);Bar(24,73,365,.6);Note(Localization.Text("Volume change per notch when wheel action is Volume"));break;
            case "Clock":
                Text(s.Clock24Hour?Localization.Text("14:35")+(s.ClockSeconds?":08":""):Localization.Text("2:35")+(s.ClockSeconds?":08":"")+Localization.Text(" PM"),26,18,30,true);Text(s.ShowDate?Localization.Text("Friday, 16 October"):Localization.Text("Date hidden"),27,60,12,false,muted);Note(Localization.Text("Format example · seconds appear in Status"));break;
            case "Monitor details":
                Text(Localization.Text("CPU · Memory"),24,20,14,true);Text(Localization.Text("Always in Overview"),24,47,11,false,muted);Text(Localization.Text("Network   ")+(s.MonitorNetwork?"On":"Off"),244,17,11);Text(Localization.Text("Storage     ")+(s.MonitorStorage?"On":"Off"),244,39,11);Text(Localization.Text("Processes  ")+(s.MonitorProcesses?"On":"Off"),244,61,11);Note(Localization.Text("Additional details are available in their Status tabs"));break;
            case "Launch display":
                Text(Localization.Text("Launch"),24,18,16,true);Text(Localization.Text("Current style: ")+s.LaunchStyle.Replace("IconsLabels","Icons + labels"),24,50,13);Note(Localization.Text("Saved apps and shortcuts use this display style"));break;
            case "Shortcuts":
                Text(Localization.Text("Launch"),24,18,15,true);Text(s.Shortcuts.Count+Localization.Text(" saved shortcuts"),250,22,11,false,muted);int si=0;foreach(var item in s.Shortcuts.Take(3)){Box(24+si*128,49,116,29);Text(item.Name,32+si++*128,57,11,false,null,100);}if(si==0)Text(Localization.Text("Add an app, folder or website below"),24,56,12);Note(Localization.Text("Only your saved shortcuts appear in Launch"));break;
            case "Layout profile":
                Text(Localization.Text("Appearance + layout"),24,22,16,true);Text(Localization.Text("Content order + gestures"),24,50,12);Keys(Localization.Text("Export / Import"),250,27,143);Note(Localization.Text("Excludes notes, clipboard items, app targets and startup"));break;
            case "Ambient light":
                Box(36,12,348,82,Brushes.Black,16);dc.PushClip(new RectangleGeometry(new Rect(36,12,348,82),16,16));
                var ambientPalette=(System.Windows.Application.Current as App)?.AmbientAudio?.CoverColors??default;
                var ambientColors=AmbientPolicy.ColorsFor(s,ambientPalette);
                if(s.CoverAmbient){var light=new DrawingGroup{OpacityMask=AmbientPaint.BottomFade(s.AmbientSpread,AmbientLook.From(s))};light.Children.Add(new GeometryDrawing(AmbientPaint.ColorBand(ambientColors,s.AmbientStrength,AmbientLook.From(s)),null,new RectangleGeometry(new Rect(36,12,348,82))));dc.DrawDrawing(light);}dc.Pop();Cover(51,28,36);Text(s.AmbientScope,102,30,15,true);Text(s.AmbientAudioResponse+Localization.Text(" · ")+(int)(s.AmbientStrength*100)+Localization.Text("%"),102,56,11);Note(s.AmbientColorSource+Localization.Text(" · ")+s.AmbientMotion+Localization.Text(" · audio-reactive"));break;
            case "Notification presentation":
                Box(46,10,328,77,Brushes.Black,16);Text(Localization.Text("Focus complete"),68,25,16,true);Text(Localization.Text("Time for a short break"),68,52,11,false,muted);Text(Localization.Text("2 queued"),286,28,10,false,muted);Bar(68,73,280,.65);Note(s.NotificationAnimation+Localization.Text(" · ")+s.NotificationSeconds+Localization.Text(" sec · ")+(s.QuietHours?"quiet hours on":"quiet hours off"));break;
            case "Notifications":
                Box(36,18,215,34,Brushes.Black,17);Text(Localization.Text("Timer finished"),53,29,11,true);Keys(s.NotificationDelivery,274,20,110);Note(Localization.Text("Notch / Windows / Both / Off · hidden island uses Windows"));break;
            case "Other apps":
                Box(24,18,42,47);Text(Localization.Text("C"),38,26,20,true);Text(Localization.Text("Claude"),83,22,14,true);Text(Localization.Text("Your answer is ready"),83,49,11,false,muted);Toggle(350,25,s.ExternalNotifications);Note(Localization.Text("Example only · alerts other apps show in Windows"));break;
            case "MayBi updates":
                Text(Localization.Text("MayBi ")+OfficialUpdates.InstalledVersion,22,15,13,true);Text(Localization.Text("MayBi updates"),24,49,15,true);Text(Localization.Text("Installs new releases for you"),24,76,12);Note(Localization.Text("Example only · updates come from the MayBi release page"));break;
            case "What’s new":
                Text(Localization.Text("What’s new"),22,15,13,true);Line(22,44,196,44);Text(Localization.Text("Release notes from GitHub"),22,56,12);Note(Localization.Text("Example only · notes come with each MayBi release"));break;
            case "Updates":
                Text(Localization.Text("MayBi ")+OfficialUpdates.InstalledVersion,22,15,13,true);Text(Localization.Text("MayBi updates"),24,49,15,true);Text(Localization.Text("Install new MayBi builds manually"),24,76,12);Note(Localization.Text("No upstream update checks, downloads or installation"));break;
            case "Reset preferences":
                Keys(Localization.Text("Your preferences"),20,24,128);Line(158,39,196,39);Keys(Localization.Text("Backup saved"),208,24,120);Text(Localization.Text("Reset selected category"),22,71,12,true);Note(Localization.Text("Notes, Tasks, startup and clipboard capture stay intact"));break;
            case "Behavior":
                Text(Localization.Text("Windows sign-in"),24,23,15,true);Line(163,41,217,41);Text(Localization.Text("MayBi"),240,23,15,true);Toggle(244,60,s.AutoStart);Text(s.AutoStart?Localization.Text("Starts automatically"):Localization.Text("Start manually"),24,68,12,false,muted);break;
            case "Local storage":
                Text(Localization.Text("Saved on this PC"),24,21,17,true);Text(Localization.Text("Preferences · Notes · Tasks"),24,51,12);Text(Localization.Text("No account required"),24,77,11,false,muted);break;
            case "About MayBi":
                Text(Localization.Text("MayBi"),24,20,23,true);Text(Localization.Text("Windows 11 · x64"),24,60,12,false,muted);Text(Localization.Text("Version ")+typeof(App).Assembly.GetName().Version!.ToString(3),250,31,12);break;
            case "Language & accessibility":
                Text(Localization.Text("Language"),24,18,12,true);Keys(s.UiLanguage=="es"?Localization.Text("Español"):s.UiLanguage=="id"?Localization.Text("Bahasa Indonesia"):Localization.Text("English"),210,12,176);
                Text(Localization.Text("Text size"),24,55,12,true);Text((s.AccessibilityTextScale*100).ToString("0",CultureInfo.InvariantCulture)+Localization.Text("%"),218,55,12);Toggle(350,55,s.AccessibilityHighContrast);Note(Localization.Text("Language · text size · contrast · Windows motion preferences"));break;
            case "Private diagnostics":
                Text(Localization.Text("Review before sharing"),24,18,16,true);Text(Localization.Text("App version · service status · controlled events"),24,48,11,false,muted);Keys(Localization.Text("Copy"),24,73,95);Keys(Localization.Text("Export"),133,73,95);Note(Localization.Text("No automatic upload · conversations and credentials excluded"));break;
            default:throw new InvalidOperationException("Missing Settings example: "+kind);
        }
        dc.Pop();
    }
}
