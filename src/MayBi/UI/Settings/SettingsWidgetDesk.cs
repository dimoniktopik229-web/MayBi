using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace MayBi;

// The large picture of the Widgets page (mockup mk23-19): the widgets of one screen on the person's own wallpaper.
// Everything on it can be dragged; a widget drawn faded is hidden or not finished yet.
internal sealed class WidgetDesk
{
    private const double FieldHeight=320,Edge=14;
    private static readonly DateTime Moment=new(2026,12,22,12,30,0);
    private readonly Canvas field=new(){Height=FieldHeight,Background=Brushes.Transparent};
    private readonly Canvas lines=new(){IsHitTestVisible=false};
    private readonly Canvas things=new();
    private readonly TextBlock where=UI.Text("",13,Brushes.White);
    private readonly Border chip;
    private readonly Action changed;
    private readonly Action<CustomWidgetDefinition> picked;
    private Settings settings=new();
    private CustomWidgetDefinition? selected;
    internal CardScene Scene {get;}
    internal string Screen="";

    internal WidgetDesk(Action changed,Action<CustomWidgetDefinition> picked)
    {
        this.changed=changed;this.picked=picked;
        field.Children.Add(lines);field.Children.Add(things);
        var fit=new Viewbox{Child=field,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
        where.FontWeight=FontWeights.SemiBold;where.TextWrapping=TextWrapping.NoWrap;
        var dot=new System.Windows.Shapes.Ellipse{Width=6,Height=6,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,7,0)};
        dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,"Accent");where.FontSize=12;
        chip=new Border{Child=new StackPanel{Orientation=Orientation.Horizontal,Children={dot,where}},CornerRadius=new(11),Padding=new(12,6,12,7),Margin=new(10),LayoutTransform=new ScaleTransform(.65,.65),IsHitTestVisible=false,
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Background=UI.Brush("#D815181D"),BorderBrush=UI.Brush("#2EFFFFFF"),BorderThickness=new(.8)};
        MayFinderAppearance.Preserve(chip);MayFinderAppearance.Preserve(field);
        Scene=new CardScene(fit,chip){Background=Brushes.Transparent,OwnCaption=true};
        AutomationProperties.SetAutomationId(Scene,"settings-widgets-preview");
        AutomationProperties.SetAutomationId(where,"widget-desk-screen");
        Scene.Stage.SizeChanged+=(_,e)=>
        {
            double width=e.NewSize.Width*FieldHeight/CardScene.DesignHeight;
            fit.Height=CardScene.DesignHeight;
            if(Math.Abs(field.Width-width)<.5)return;
            field.Width=width;Paint(settings,selected);
        };
    }

    // Forms names a screen \\.\DISPLAY1; people count them.
    internal static string ScreenName(Forms.Screen screen)
    {
        int index=Array.FindIndex(Forms.Screen.AllScreens,item=>item.DeviceName==screen.DeviceName)+1;
        return Localization.Format(screen.Primary?"Screen {0}, main":"Screen {0}",Math.Max(1,index));
    }
    private Forms.Screen Shown=>Forms.Screen.AllScreens.FirstOrDefault(screen=>screen.DeviceName==Screen)??Forms.Screen.PrimaryScreen??Forms.Screen.AllScreens[0];

    internal static IEnumerable<(string Id,string Title,double Percent)> Minis(Settings s)
    {
        yield return ("cpu","Processor¦mini",34);yield return ("ram","Memory¦mini",61);yield return ("gpu","Graphics card¦mini",18);
        yield return ("network","Network¦mini",50);yield return ("disk-activity","Disk load¦mini",8);
        foreach(string drive in MayFinderDrivePins.Available().Concat(["C:"]).Concat(MayFinderDrivePins.Selected(s)).Distinct(StringComparer.OrdinalIgnoreCase))
            yield return (MayFinderMonitoringPlacement.PinIdForDrive(drive),Localization.Format("Disk {0}",drive),72);
        yield return ("battery","Battery¦mini",80);yield return ("clock","Clock¦mini",100);
    }
    internal static string Drive(string id)=>id=="disk"?"C:":id["disk:".Length..];
    internal static bool Enabled(Settings s,string id)=>id switch
    {
        "cpu"=>s.MayFinderEdgeCpuEnabled,"ram"=>s.MayFinderEdgeRamEnabled,"gpu"=>s.MayFinderEdgeGpuEnabled,"network"=>s.MayFinderEdgeNetworkEnabled,
        "disk-activity"=>s.MayFinderEdgeDiskActivityEnabled,"battery"=>s.MayFinderEdgeBatteryEnabled,"clock"=>s.MayFinderEdgeClockEnabled,_=>MayFinderDrivePins.Enabled(s,Drive(id))
    };
    internal static void Enable(Settings s,string id,bool on)
    {
        switch(id)
        {
            case "cpu":s.MayFinderEdgeCpuEnabled=on;break;
            case "ram":s.MayFinderEdgeRamEnabled=on;break;
            case "gpu":s.MayFinderEdgeGpuEnabled=on;break;
            case "network":s.MayFinderEdgeNetworkEnabled=on;break;
            case "disk-activity":s.MayFinderEdgeDiskActivityEnabled=on;break;
            case "battery":s.MayFinderEdgeBatteryEnabled=on;break;
            case "clock":s.MayFinderEdgeClockEnabled=on;break;
            default:MayFinderDrivePins.Set(s,Drive(id),on);break;
        }
    }
    // The approved picture draws the squares a little larger than life, so they can be read and dragged.
    private const double MiniZoom=1.3;
    internal static FrameworkElement Mini(Settings s,string id,double percent)
    {
        string label=MayFinderMonitoringPlacement.IsCapacity(id)?MayFinderDrivePins.Caption(Drive(id)):id;
        var pin=MayFinderEdgeMonitoring.PinPreview(s,id,label,percent,200*1024,1024*1024,now:Moment);
        pin.IsHitTestVisible=false;return pin;
    }

    internal void Paint(Settings s,CustomWidgetDefinition? chosen)
    {
        settings=s;selected=chosen;where.FontFamily=SettingsTheme.Body;
        double width=field.Width;
        if(!double.IsFinite(width)||width<200)return;
        var screen=Shown;
        where.Text=Localization.Text("Desktop grid")+"  ·  "+ScreenName(screen);
        lines.Children.Clear();things.Children.Clear();
        if(s.MayFinderMonitoringSnapToGrid&&!Accessibility.HighContrast)
        {
            var ink=UI.Brush("#1EFFFFFF");
            for(double x=48;x<width;x+=48)lines.Children.Add(new System.Windows.Shapes.Line{X1=x,X2=x,Y2=FieldHeight,Stroke=ink,StrokeThickness=1});
            for(double y=48;y<FieldHeight;y+=48)lines.Children.Add(new System.Windows.Shapes.Line{X2=width,Y1=y,Y2=y,Stroke=ink,StrokeThickness=1});
        }

        // The small squares: those moved by hand stand where they were left, the rest line up in the Start corner.
        var home=Forms.Screen.AllScreens.FirstOrDefault(item=>item.DeviceName==s.StartMenuMonitor)??Forms.Screen.PrimaryScreen;
        bool right=s.StartMenuCorner.EndsWith("Right",StringComparison.Ordinal),top=s.StartMenuCorner.StartsWith("Top",StringComparison.Ordinal),row=s.MayFinderMonitoringDirection=="Horizontal";
        double along=0,across=0,thick=0;
        foreach(var (id,title,percent) in Minis(s).Where(item=>Enabled(s,item.Id)))
        {
            var size=MayFinderMonitoringPlacement.Size(s,id);size=new(size.Width*MiniZoom,size.Height*MiniZoom);
            Point at;
            if(s.MayFinderMonitoringPositions.TryGetValue(id,out var own)&&MayFinderMonitoringPlacement.Valid(own))
            {
                var target=Forms.Screen.AllScreens.FirstOrDefault(item=>item.DeviceName==own.Monitor)??home;
                if(target?.DeviceName!=screen.DeviceName)continue;
                at=Spot(own,size);
            }
            else
            {
                if(home?.DeviceName!=screen.DeviceName)continue;
                double length=row?size.Width:size.Height,room=(row?width:FieldHeight)-Edge*2-(top?34:0);
                if(along>0&&along+length>room){across+=thick+8;along=0;thick=0;}
                double x=Edge+(row?along:across),y=Edge+(row?across:along);
                along+=length+8;thick=Math.Max(thick,row?size.Height:size.Width);
                at=new(right?width-x-size.Width:x,top?y+34:FieldHeight-y-size.Height);
            }
            string pin=id;
            var mini=Mini(s,id,percent);mini.LayoutTransform=new ScaleTransform(MiniZoom,MiniZoom);
            Place(mini,at,size,title,"widget-desk-mini:"+id,false,1,null,spot=>s.MayFinderMonitoringPositions[pin]=spot);
        }
        foreach(var widget in s.CustomIslandWidgets.Where(item=>item.Enabled&&!ReferenceEquals(item,chosen)))Draw(widget,false);
        if(chosen is {Blocks.Count:>0})Draw(chosen,true);
        // The name of the screen steps down when something stands in its corner.
        chip.Measure(new(double.PositiveInfinity,double.PositiveInfinity));
        double share=FieldHeight/CardScene.DesignHeight;
        var corner=new Rect(0,0,chip.DesiredSize.Width*share,chip.DesiredSize.Height*share);
        bool taken=things.Children.OfType<FrameworkElement>().Any(part=>corner.IntersectsWith(new(Canvas.GetLeft(part)+5,Canvas.GetTop(part)+5,part.Width-10,part.Height-10)));
        chip.HorizontalAlignment=taken?HorizontalAlignment.Right:HorizontalAlignment.Left;chip.VerticalAlignment=taken?VerticalAlignment.Bottom:VerticalAlignment.Top;

        void Draw(CustomWidgetDefinition widget,bool mark)
        {
            if(CustomWidgetWindow.Target(s,widget).DeviceName!=screen.DeviceName)return;
            var card=CustomWidgetBuilderPreview.Card(s,widget);
            card.Measure(new(double.PositiveInfinity,double.PositiveInfinity));
            var size=card.DesiredSize;
            bool draft=!s.CustomIslandWidgets.Contains(widget);
            Place(card,Spot(widget.Position,size),size,string.IsNullOrWhiteSpace(widget.Name)?"Custom widget":widget.Name,"widget-desk-widget:"+widget.Id,mark,widget.Enabled&&!draft?1:.55,
                ()=>picked(widget),spot=>widget.Position=spot);
        }
    }

    private Point Spot(MonitoringPinPosition position,Size size)=>new(Math.Clamp(position.X,0,1)*Math.Max(0,field.Width-size.Width),Math.Clamp(position.Y,0,1)*Math.Max(0,FieldHeight-size.Height));

    private void Place(FrameworkElement part,Point at,Size size,string title,string id,bool mark,double opacity,Action? click,Action<MonitoringPinPosition> move)
    {
        part.Opacity=opacity;part.IsHitTestVisible=false;
        var frame=new Border{Width=size.Width+10,Height=size.Height+10,CornerRadius=new(20),BorderThickness=new(2),BorderBrush=mark?SettingsTheme.NeutralAccent:Brushes.Transparent,
            Background=Brushes.Transparent,Child=part,Cursor=Cursors.SizeAll,Focusable=true};
        part.HorizontalAlignment=HorizontalAlignment.Center;part.VerticalAlignment=VerticalAlignment.Center;
        AutomationProperties.SetName(frame,Localization.Text(title));AutomationProperties.SetAutomationId(frame,id);
        frame.ToolTip=Localization.Text("Drag to move¦widgets");
        Canvas.SetLeft(frame,at.X-5);Canvas.SetTop(frame,at.Y-5);
        Point? grab=null;bool moved=false;
        frame.MouseLeftButtonDown+=(_,e)=>{grab=e.GetPosition(frame);moved=false;frame.CaptureMouse();e.Handled=true;};
        frame.MouseMove+=(_,e)=>
        {
            if(grab is not Point from||e.LeftButton!=MouseButtonState.Pressed)return;
            var point=e.GetPosition(field);double x=point.X-from.X,y=point.Y-from.Y;
            if(!moved&&Math.Abs(x-Canvas.GetLeft(frame))+Math.Abs(y-Canvas.GetTop(frame))<4)return;
            moved=true;Canvas.SetLeft(frame,Math.Clamp(x,-5,field.Width-size.Width-5));Canvas.SetTop(frame,Math.Clamp(y,-5,FieldHeight-size.Height-5));
        };
        void Drop()
        {
            if(grab==null)return;
            grab=null;frame.ReleaseMouseCapture();
            if(moved)Commit(new(Canvas.GetLeft(frame)+5,Canvas.GetTop(frame)+5));
            else click?.Invoke();
        }
        void Commit(Point spot){move(Real(spot,size));changed();}
        frame.MouseLeftButtonUp+=(_,e)=>{Drop();e.Handled=true;};
        frame.LostMouseCapture+=(_,_)=>Drop();
        frame.KeyDown+=(_,e)=>
        {
            var step=e.Key switch{Key.Left=>new Vector(-16,0),Key.Right=>new Vector(16,0),Key.Up=>new Vector(0,-16),Key.Down=>new Vector(0,16),_=>new Vector()};
            if(step.LengthSquared>0){Commit(at+step);e.Handled=true;}
            else if(e.Key==Key.Enter&&click!=null){click();e.Handled=true;}
        };
        things.Children.Add(frame);
    }

    // The place in the picture as the desktop keeps it: shares of the free space, on the grid of the real screen.
    private MonitoringPinPosition Real(Point spot,Size size)
    {
        var screen=Shown;double scale=Native.Scale(screen);
        var work=new Rect(screen.WorkingArea.X,screen.WorkingArea.Y,screen.WorkingArea.Width,screen.WorkingArea.Height);
        var place=new MonitoringPinPosition{Monitor=screen.DeviceName,X=Math.Clamp(spot.X/Math.Max(1,field.Width-size.Width),0,1),Y=Math.Clamp(spot.Y/Math.Max(1,FieldHeight-size.Height),0,1)};
        if(!settings.MayFinderMonitoringSnapToGrid)return place;
        var real=MayFinderMonitoringPlacement.Restore(work,scale,size,place);
        return MayFinderMonitoringPlacement.Save(screen.DeviceName,work,MayFinderMonitoringPlacement.ClampAndSnap(work,scale,size,real.TopLeft,true,settings.MayFinderMonitoringGridSize));
    }
}
