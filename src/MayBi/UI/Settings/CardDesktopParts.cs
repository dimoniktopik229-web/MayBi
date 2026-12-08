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
        string language=s.UiLanguage=="ru"?"Русский":"English";
        string startup=StartupTransition.Normalize(s.StartupMode) switch
        {
            "Registry"=>"Current-user registry (Run)","Service"=>"MayBi startup service",_=>"Startup folder shortcut"
        };
        foreach(var (icon,label,value) in new[]
        {
            ("chat","Language",language),
            ("search","Text size",$"{s.AccessibilityTextScale*100:0}%"),
            ("restart","Updates",Localization.Text(s.AutoCheckUpdates?"Automatic":"Manual")),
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
