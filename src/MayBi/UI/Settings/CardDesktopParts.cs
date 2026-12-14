using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

// Page elements for the preview card's desktop, drawn at real size on a screen-sized canvas.
// Each element carries "card-part:<category>" so a click in the card opens its settings.
internal static partial class PanelSettingPreviewScene
{
    internal const string CardPartPrefix="card-part:";

    private static DockDisplaySnapshot CardDisplay(Canvas canvas)
    {
        var area=new Rect(0,0,canvas.Width,canvas.Height);
        return new("MayBiCard",area,area,1,true);
    }

    private static void CardPart(Canvas canvas,FrameworkElement visual,Point at,string category)
    {
        AutomationProperties.SetAutomationId(visual,CardPartPrefix+category);
        PlaceFinderVisual(canvas,visual,at,1);
    }

    internal static void DrawStageOn(Canvas canvas,Settings shared,IMayDockSurfaceSettings surface,double scale=.75)
    {
        DrawStage(canvas,"MayStageEnabled",shared,surface,drawDesktop:false,previewScale:scale,sampleWindow:false);
        foreach(var child in canvas.Children.OfType<FrameworkElement>())
            if(AutomationProperties.GetAutomationId(child)=="MayStageSettingsCards")
                AutomationProperties.SetAutomationId(child,CardPartPrefix+"MayStage");
    }

    internal static void DrawStartOn(Canvas canvas,Settings s)
    {
        if(!s.StartMenuEnabled)return;
        var size=StartPreviewFaceSize(s);
        var at=CornerStartLayout.Position(new Rect(0,0,canvas.Width,canvas.Height),1,StartPreviewWidth(s,size,false),size.Height,s.StartMenuCorner);
        CardPart(canvas,StartDrop(s,size,0,0,false),at,"StartMenu");
    }

    // Start as it looks when opened from its corner: the pet sits in the menu's lane.
    internal static void DrawStartOpenOn(Canvas canvas,Settings s)
    {
        if(!s.StartMenuEnabled)return;
        var size=CornerStartVisual.MaximumViewport;
        double width=StartPreviewWidth(s,size,true);
        double zoom=Math.Min(1,Math.Min(canvas.Height*.78/size.Height,canvas.Width*.55/width));
        var at=CornerStartLayout.Position(new Rect(0,0,canvas.Width,canvas.Height),zoom,width,size.Height,s.StartMenuCorner);
        var drop=StartDrop(s,size,1,0,false);
        AutomationProperties.SetAutomationId(drop,CardPartPrefix+"StartPet");
        PlaceFinderVisual(canvas,drop,at,zoom);
    }

    // History and downloads: the journal opens under the island, a finished download arrives in the corner.
    internal static void DrawHistoryOn(Canvas canvas,Settings s,Rect island)
    {
        var palette=MayFinderAppearance.For(s);
        var glass=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(0xC8,0x14,0x16,0x1A));
        var rim=UI.Brush("#33FFFFFF");
        var white=System.Windows.Media.Brushes.White;var quiet=UI.Brush("#B8FFFFFF");
        StackPanel Column(string title,bool on,int days,(string Time,string Icon,string Text)[] rows)
        {
            var column=new StackPanel{Width=196,Margin=new(0,0,14,0)};
            var head=new DockPanel{Margin=new(0,0,0,8)};
            var badge=new Border{CornerRadius=new(8),Padding=new(7,1,7,2),Background=UI.Brush(on?"#2E7CE38A":"#22FFFFFF"),
                Child=UI.Text(on?Localization.Format("Keep for {0} days",days):Localization.Text("Off"),10,on?UI.Brush("#9FF0B8"):quiet)};
            DockPanel.SetDock(badge,Dock.Right);head.Children.Add(badge);
            var name=UI.Text(Localization.Text(title),12,white);name.FontWeight=FontWeights.SemiBold;head.Children.Add(name);
            column.Children.Add(head);
            foreach(var (time,icon,text) in rows)
            {
                var row=new DockPanel{Margin=new(0,0,0,6),Opacity=on?1:.38};
                var glyph=Icons.Create(icon,13,quiet);((FrameworkElement)glyph).Margin=new(0,0,7,0);DockPanel.SetDock(glyph,Dock.Left);row.Children.Add(glyph);
                var clock=UI.Text(time,10,quiet);DockPanel.SetDock(clock,Dock.Right);row.Children.Add(clock);
                var label=UI.Text(Localization.Text(text),11,white);label.TextTrimming=TextTrimming.CharacterEllipsis;label.TextWrapping=TextWrapping.NoWrap;row.Children.Add(label);
                column.Children.Add(row);
            }
            return column;
        }
        var columns=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(16,14,2,10)};
        columns.Children.Add(Column("Local activity history",s.LocalActivityHistory,s.LocalActivityRetentionDays,
            [("12:30","settings-film","Screen recording"),("12:12","clipboard","Clipboard"),("11:48","settings-capture","Screenshot")]));
        columns.Children.Add(Column("Saved notification history",s.PersistNotificationHistory,s.NotificationHistoryRetentionDays,
            [("12:05","bell","MayBi reminder"),("11:40","timer","Timer"),("11:02","downloads","Download arrivals")]));
        var journal=new Border{Child=columns,Background=glass,BorderBrush=rim,BorderThickness=new(1),CornerRadius=new(Math.Clamp(s.Radius,8,22))};
        var size=Measure(journal,new Size(canvas.Width,canvas.Height));
        double top=island.IsEmpty?40:island.Bottom+12;
        AutomationProperties.SetAutomationId(journal,CardPartPrefix+"OrganizationTools");
        PlaceFinderVisual(canvas,journal,new(Math.Max(8,(canvas.Width-size.Width)/2),top),1);
        if(!s.DownloadsEnabled)return;
        var toastText=new StackPanel{Children={UI.Text(Localization.Text("Download arrivals"),11,white),UI.Text("report.pdf · 2,4 MB",10,quiet)}};
        var toastIcon=Icons.Create("downloads",18,UI.Brush("#9FD3FF"));((FrameworkElement)toastIcon).Margin=new(0,0,9,0);
        var toast=new Border{Background=glass,BorderBrush=rim,BorderThickness=new(1),CornerRadius=new(12),Padding=new(11,8,14,9),
            Child=new StackPanel{Orientation=Orientation.Horizontal,Children={toastIcon,toastText}}};
        var toastSize=Measure(toast,new Size(canvas.Width,canvas.Height));
        AutomationProperties.SetAutomationId(toast,CardPartPrefix+"OrganizationTools");
        PlaceFinderVisual(canvas,toast,new(canvas.Width-toastSize.Width-18,canvas.Height-toastSize.Height-70),1);
    }

    // Application: one "About MayBi" glass card with the choices this page makes.
    internal static void DrawAppOn(Canvas canvas,Settings s,Rect island)
    {
        var white=System.Windows.Media.Brushes.White;var quiet=UI.Brush("#B8FFFFFF");
        var body=new StackPanel{Width=300,Margin=new(18,16,18,14)};
        var head=new DockPanel{Margin=new(0,0,0,12)};
        var version=UI.Text(Localization.Text("Version ")+typeof(App).Assembly.GetName().Version!.ToString(3),10,quiet);
        version.VerticalAlignment=VerticalAlignment.Bottom;DockPanel.SetDock(version,Dock.Right);head.Children.Add(version);
        var name=UI.Text("MayBi",20,white);name.FontWeight=FontWeights.SemiBold;head.Children.Add(name);
        body.Children.Add(head);
        string language=s.UiLanguage switch{"ru"=>"Русский","es"=>"Español","id"=>"Bahasa Indonesia",_=>"English"};
        string startup=StartupTransition.Normalize(s.StartupMode) switch
        {
            "Registry"=>"Current-user registry (Run)","Service"=>"MayBi startup service",_=>"Startup folder shortcut"
        };
        foreach(var (icon,label,value) in new[]
        {
            ("chat","Language",language),
            ("search","Text size",$"{s.AccessibilityTextScale*100:0}%"),
            ("restart","Updates",Localization.Text(s.AutoInstallMayBiUpdates?"Automatic":"Manual")),
            ("power","Startup",Localization.Text(startup))
        })
        {
            var row=new DockPanel{Margin=new(0,0,0,8)};
            var glyph=Icons.Create(icon,14,quiet);((FrameworkElement)glyph).Margin=new(0,0,9,0);DockPanel.SetDock(glyph,Dock.Left);row.Children.Add(glyph);
            var right=UI.Text(value,11,white);right.FontWeight=FontWeights.SemiBold;right.TextTrimming=TextTrimming.CharacterEllipsis;right.MaxWidth=170;
            DockPanel.SetDock(right,Dock.Right);row.Children.Add(right);
            row.Children.Add(UI.Text(Localization.Text(label),11,quiet));
            body.Children.Add(row);
        }
        var card=new Border{Child=body,CornerRadius=new(Math.Clamp(s.Radius,8,22)),BorderThickness=new(1),BorderBrush=UI.Brush("#33FFFFFF"),
            Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(0xC8,0x14,0x16,0x1A))};
        var size=Measure(card,new Size(canvas.Width,canvas.Height));
        AutomationProperties.SetAutomationId(card,CardPartPrefix+"Application");
        double top=island.IsEmpty?40:island.Bottom+14;
        PlaceFinderVisual(canvas,card,new((canvas.Width-size.Width)/2,top),1);
    }

    // Notifications: where an alert really lands — a banner under the island, a Windows toast in the corner, or both.
    internal static void DrawNotificationsOn(Canvas canvas,Settings s,Rect island)
    {
        var white=System.Windows.Media.Brushes.White;var quiet=UI.Brush("#B8FFFFFF");
        var glass=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(0xD0,0x12,0x14,0x18));
        bool notch=s.NotificationDelivery is "Notch" or "Both",windows=s.NotificationDelivery is "Windows" or "Both";
        bool hushed=NotificationPolicy.Quiet(s,DateTimeOffset.Now);
        FrameworkElement Alert(string icon,string title,string text,double width,double radius)
        {
            var glyph=Icons.Create(icon,18,UI.Brush("#9FD3FF"));((FrameworkElement)glyph).Margin=new(0,0,10,0);((FrameworkElement)glyph).VerticalAlignment=VerticalAlignment.Top;
            var heading=UI.Text(Localization.Text(title),12,white);heading.FontWeight=FontWeights.SemiBold;
            var line=UI.Text(Localization.Text(text),11,quiet);line.TextTrimming=TextTrimming.CharacterEllipsis;line.TextWrapping=TextWrapping.NoWrap;
            return new Border{Width=width,Background=glass,BorderBrush=UI.Brush("#33FFFFFF"),BorderThickness=new(1),CornerRadius=new(radius),Padding=new(12,10,12,11),
                Opacity=hushed?.45:1,Child=new DockPanel{Children={glyph,new StackPanel{Children={heading,line}}}}};
        }
        if(notch)
        {
            var banner=Alert("timer","Timer","The timer has finished.",Math.Max(260,island.Width+60),Math.Clamp(s.Radius,10,22));
            var size=Measure(banner,new Size(canvas.Width,canvas.Height));
            AutomationProperties.SetAutomationId(banner,CardPartPrefix+"Notifications");
            PlaceFinderVisual(canvas,banner,new((canvas.Width-size.Width)/2,(island.IsEmpty?30:island.Bottom)+10),1);
        }
        if(windows)
        {
            var toast=Alert("bell","MayBi","Download arrivals",300,8);
            var size=Measure(toast,new Size(canvas.Width,canvas.Height));
            AutomationProperties.SetAutomationId(toast,CardPartPrefix+"Notifications");
            PlaceFinderVisual(canvas,toast,new(canvas.Width-size.Width-18,canvas.Height-size.Height-70),1);
        }
        if(hushed||s.NotificationDelivery=="Off")
        {
            var chip=new Border{Background=glass,CornerRadius=new(12),Padding=new(10,5,12,6),BorderBrush=UI.Brush("#33FFFFFF"),BorderThickness=new(1),
                Child=UI.Text(Localization.Text(hushed?"Quiet hours":"Notifications are off"),11,white)};
            var size=Measure(chip,new Size(canvas.Width,canvas.Height));
            PlaceFinderVisual(canvas,chip,new(canvas.Width-size.Width-18,(island.IsEmpty?30:island.Top)+4),1);
        }
    }

    // Windows integration: the original taskbar while it is kept, and whose volume indicator the keys raise.
    internal static void DrawWindowsOn(Canvas canvas,Settings s,Rect island)
    {
        var white=System.Windows.Media.Brushes.White;var quiet=UI.Brush("#B8FFFFFF");
        var glass=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(0xD0,0x12,0x14,0x18));
        if(!s.WindowsTaskbarHideEnabled)
        {
            var icons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            var logo=new System.Windows.Controls.Primitives.UniformGrid{Rows=2,Columns=2,Width=14,Height=14,Margin=new(0,0,12,0)};
            for(int i=0;i<4;i++)logo.Children.Add(new Border{Background=UI.Brush("#4CC2FF"),Margin=new(.7)});
            icons.Children.Add(logo);
            foreach(string name in new[]{"search","folder","settings","screen"})
            {
                var glyph=Icons.Create(name,15,quiet);((FrameworkElement)glyph).Margin=new(0,0,12,0);icons.Children.Add(glyph);
            }
            var bar=new Border{Width=canvas.Width,Height=34,Background=UI.Brush("#E01C1C1E"),BorderBrush=UI.Brush("#22FFFFFF"),BorderThickness=new(0,1,0,0),
                Child=new Grid{Children={icons,new TextBlock{Text="12:30",FontSize=10,Foreground=white,HorizontalAlignment=HorizontalAlignment.Right,
                    VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,14,0)}}}};
            AutomationProperties.SetAutomationId(bar,CardPartPrefix+"WindowsIntegration");
            PlaceFinderVisual(canvas,bar,new(0,canvas.Height-34),1);
        }
        // The indicator the standard volume keys raise: MayBi's capsule under the island, or Windows' own flyout.
        var level=new Border{Width=120,Height=4,CornerRadius=new(2),Background=UI.Brush("#33FFFFFF"),VerticalAlignment=VerticalAlignment.Center,
            Child=new Border{Width=67,CornerRadius=new(2),Background=white,HorizontalAlignment=HorizontalAlignment.Left}};
        var volumeIcon=Icons.Create("volume",15,white);((FrameworkElement)volumeIcon).Margin=new(0,0,10,0);
        var volume=new Border{Background=glass,BorderBrush=UI.Brush("#33FFFFFF"),BorderThickness=new(1),CornerRadius=new(s.ReplaceSystemVolumeKeys?16:8),
            Padding=new(14,8,14,8),Child=new StackPanel{Orientation=Orientation.Horizontal,Children={volumeIcon,level,UI.Text("  56",11,quiet)}}};
        var size=Measure(volume,new Size(canvas.Width,canvas.Height));
        AutomationProperties.SetAutomationId(volume,CardPartPrefix+"WindowsIntegration");
        var at=s.ReplaceSystemVolumeKeys?new Point((canvas.Width-size.Width)/2,(island.IsEmpty?30:island.Bottom)+10)
            :new Point(canvas.Width-size.Width-18,canvas.Height-size.Height-(s.WindowsTaskbarHideEnabled?20:48));
        PlaceFinderVisual(canvas,volume,at,1);
    }

    private static Border CardGlass(UIElement child,double radius=14,double opacity=1)=>new()
    {
        Child=child,CornerRadius=new(radius),BorderThickness=new(1),BorderBrush=UI.Brush("#33FFFFFF"),Opacity=opacity,
        Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(0xD0,0x12,0x14,0x18))
    };

    private static FrameworkElement CardLine(string icon,string title,string text,bool on=true,string accent="#9FD3FF")
    {
        var glyph=Icons.Create(icon,17,UI.Brush(on?accent:"#80FFFFFF"));((FrameworkElement)glyph).Margin=new(0,1,10,0);((FrameworkElement)glyph).VerticalAlignment=VerticalAlignment.Top;
        var heading=UI.Text(title,12,System.Windows.Media.Brushes.White);heading.FontWeight=FontWeights.SemiBold;
        var line=UI.Text(text,11,UI.Brush("#B8FFFFFF"));line.TextWrapping=TextWrapping.Wrap;
        return new DockPanel{Opacity=on?1:.42,Children={glyph,new StackPanel{Children={heading,line}}}};
    }

    private static void PlaceCard(Canvas canvas,FrameworkElement card,Point at,string category)
    {
        AutomationProperties.SetAutomationId(card,CardPartPrefix+category);
        PlaceFinderVisual(canvas,card,at,1);
    }

    // Performance: a media card under the island in the material economy mode leaves, glass or solid.
    internal static void DrawEconomyOn(Canvas canvas,Settings s,Rect island)
    {
        bool simple=s.EcoMode;
        var title=UI.Text(Localization.Text("Quiet road"),13,System.Windows.Media.Brushes.White);title.FontWeight=FontWeights.SemiBold;
        var artist=UI.Text(Localization.Text("North wind"),11,UI.Brush("#B8FFFFFF"));
        var cover=new Border{Width=40,Height=40,CornerRadius=new(8),Margin=new(0,0,11,0),Background=CoverArt()};
        var progress=new Border{Height=3,CornerRadius=new(2),Margin=new(0,10,0,0),Background=UI.Brush("#33FFFFFF"),
            Child=new Border{Width=110,CornerRadius=new(2),Background=System.Windows.Media.Brushes.White,HorizontalAlignment=HorizontalAlignment.Left}};
        var note=UI.Text(Localization.Text(simple?"Simpler material and motion":"Glass, blur and animated transitions"),10,UI.Brush("#B8FFFFFF"));note.Margin=new(0,9,0,0);
        var body=new StackPanel{Width=260,Margin=new(14,12,14,12),Children={new DockPanel{Children={cover,new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={title,artist}}}},progress,note}};
        var card=CardGlass(body,Math.Clamp(s.Radius,10,22));
        if(simple)card.Background=UI.Brush("#FF23292A");
        else card.Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(0x88,0x2A,0x3F,0x49));
        var size=Measure(card,new Size(canvas.Width,canvas.Height));
        PlaceCard(canvas,card,new((canvas.Width-size.Width)/2,BelowIsland(island)),"Performance");
    }

    // A small artwork stand-in: the card already shows the wallpaper, so clips use a soft gradient.
    private static System.Windows.Media.Brush CoverArt()=>new System.Windows.Media.LinearGradientBrush(
        System.Windows.Media.Color.FromRgb(0x6F,0x9C,0xA8),System.Windows.Media.Color.FromRgb(0x2B,0x3B,0x4A),45);

    private static double BelowIsland(Rect island)=>(island.IsEmpty?30:island.Bottom)+12;

    // Smart warnings: the alerts as they arrive under the island; a reason that is off stays dim.
    internal static void DrawWarningsOn(Canvas canvas,Settings s,Rect island)
    {
        var rule=SmartWarningOptions.Read(s);
        var list=new StackPanel{Width=330,Margin=new(14,12,14,6)};
        foreach(var line in new[]
        {
            CardLine("warning-triangle",Localization.Text("Low disk space"),Localization.Format("Free: {0} GB. Threshold: {1} GB.",7,rule.DiskThreshold),rule.Disks,"#FFC56B"),
            CardLine("settings-ram",Localization.Text("Memory almost full"),Localization.Format("Memory usage: {0}%. Threshold: {1}%.",91,rule.RamThreshold),rule.Ram,"#FF8A80"),
            CardLine("timer",Localization.Text("App not responding"),Localization.Format("Sample window: no response for {0} s. Threshold: {1} s.",20,rule.HungSeconds),rule.Hungs,"#9FD3FF")
        })
        {((FrameworkElement)line).Margin=new(0,0,0,8);list.Children.Add(line);}
        var card=CardGlass(list,Math.Clamp(s.Radius,10,22));
        var size=Measure(card,new Size(canvas.Width,canvas.Height));
        PlaceCard(canvas,card,new((canvas.Width-size.Width)/2,BelowIsland(island)),"SmartWarnings");
    }

    // Clipboard: the history panel with a text, a color and an image clip.
    internal static void DrawClipboardOn(Canvas canvas,Settings s,Rect island)
    {
        bool on=s.ClipboardHistory;
        var tiles=new StackPanel{Orientation=Orientation.Horizontal};
        FrameworkElement Tile(UIElement content,string caption)
        {
            var label=UI.Text(Localization.Text(caption),10,UI.Brush("#B8FFFFFF"));label.Margin=new(2,5,0,0);
            return new StackPanel{Margin=new(0,0,10,0),Children={new Border{Width=96,Height=58,CornerRadius=new(9),ClipToBounds=true,Background=UI.Brush("#1FFFFFFF"),Child=content},label}};
        }
        tiles.Children.Add(Tile(new TextBlock{Text="MayBi",Foreground=System.Windows.Media.Brushes.White,FontSize=14,Margin=new(9,8,0,0)},"Text"));
        tiles.Children.Add(Tile(new Border{Background=UI.Brush("#62858B"),Child=new TextBlock{Text="#62858B",FontSize=11,Foreground=System.Windows.Media.Brushes.White,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}},"Color"));
        tiles.Children.Add(Tile(new Border{Background=CoverArt()},"Image"));
        var head=new DockPanel{Margin=new(0,0,0,9)};
        var badge=new Border{CornerRadius=new(8),Padding=new(7,1,7,2),Background=UI.Brush(on?"#2E7CE38A":"#22FFFFFF"),
            Child=UI.Text(Localization.Text(on?"On":"Off"),10,UI.Brush(on?"#9FF0B8":"#B8FFFFFF"))};
        DockPanel.SetDock(badge,Dock.Right);head.Children.Add(badge);
        var title=UI.Text(Localization.Text("Clipboard history"),12,System.Windows.Media.Brushes.White);title.FontWeight=FontWeights.SemiBold;head.Children.Add(title);
        tiles.Opacity=on?1:.4;
        var card=CardGlass(new StackPanel{Margin=new(14,12,4,10),Children={head,tiles}},Math.Clamp(s.Radius,10,22));
        var size=Measure(card,new Size(canvas.Width,canvas.Height));
        PlaceCard(canvas,card,new((canvas.Width-size.Width)/2,BelowIsland(island)),"Clipboard");
    }

    // Desktop tools: floating notes on the desktop, faded while auto-hide keeps them out of the way.
    internal static void DrawNotesOn(Canvas canvas,Settings s)
    {
        if(!s.FloatingNoteEnabled)return;
        (string Title,string Body,double X,double Y)[] notes=
        [
            (Localization.Text("Note"),"MayBi · 12:30",canvas.Width-230,70),
            (Localization.Text("Floating notes"),"",canvas.Width-230,178)
        ];
        int index=0;
        foreach(var (title,body,x,y) in notes)
        {
            var heading=UI.Text(title,12,System.Windows.Media.Brushes.White);heading.FontWeight=FontWeights.SemiBold;
            var card=CardGlass(new StackPanel{Width=180,Margin=new(12,10,12,12),Children={heading,body.Length>0?UI.Text(body,11,UI.Brush("#B8FFFFFF")):NoteLines()}},12,
                s.FloatingNoteAutoHide&&index==1?.35:1);
            card.Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(0xC8,0x3A,0x33,0x1E));
            PlaceCard(canvas,card,new(x,y),"DesktopTools");
            index++;
        }
    }

    private static FrameworkElement NoteLines()
    {
        var lines=new StackPanel{Margin=new(0,6,0,0)};
        foreach(double w in new[]{.9,.7,.8})lines.Children.Add(new Border{Height=4,Width=156*w,CornerRadius=new(2),Background=UI.Brush("#55FFFFFF"),
            Margin=new(0,0,0,6),HorizontalAlignment=HorizontalAlignment.Left});
        return lines;
    }

    internal static void DrawFinderOn(Canvas canvas,Settings s,Rect island)
    {
        var palette=MayFinderAppearance.For(s);
        var work=new Rect(0,0,canvas.Width,canvas.Height);
        string source=MayFinderSlotSettings.ActiveSource(s);
        var left=FinderPreviewLeft(s,work,source,palette);
        var right=FinderPreviewRight(s,work,palette);
        var positions=MayFinderCapsulePlacement.Place(island,work,Measure(left,work.Size),Measure(right,work.Size));
        if(source!="Hidden")CardPart(canvas,left,positions.Traffic,"MayFinder");
        if(s.MayFinderRightCapsuleEnabled)CardPart(canvas,right,positions.Tools,"MayFinder");
        var display=CardDisplay(canvas);
        foreach(var pin in FinderPreviewPins(s,display,[display]))
            CardPart(canvas,ExamplePin(s,pin.Id),pin.Bounds.TopLeft,"MayFinder");
    }
}
