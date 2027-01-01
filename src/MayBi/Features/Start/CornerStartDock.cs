using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Forms=System.Windows.Forms;

namespace MayBi;

public sealed partial class Settings
{
    // Where Start opens: "Corner" beside its corner icon, "Dock" from the Start icon of MayDock, "Finder" from its item on the MayFinder strip,
    // "Side" from a handle at the left or right edge of the screen.
    public string StartPlace {get;set;}="Corner";
    public string StartSide {get;set;}="Right";
    // How far down the edge the handle stands, in parts of the screen.
    public double StartSideAt {get;set;}=.5;
    // Whose Start the icon opens: "MayBi" or "Windows". Windows itself opens its own only at the left or in the middle of its taskbar.
    public string StartKind {get;set;}="MayBi";
    // Where Windows keeps its Start: "Keep" as the person had it, "Left" or "Middle".
    public string StartWindowsAlign {get;set;}="Keep";
    // The magnifier that stands beside the Start icon in the dock and on the MayFinder strip.
    public bool StartSearchBeside {get;set;}=true;
    // What only that search answers: the texts copied lately and a question to May Ai.
    public bool StartSearchClips {get;set;}=true;
    public bool StartSearchAi {get;set;}=true;
    // The icon the white one took the place of.
    public string StartMenuIconBefore {get;set;}="Concept10";
}

// Pixels of the dock that Start grows from.
internal readonly record struct StartDockAnchor(Rect Rail,Rect Icon,string Edge,string Monitor);

// The second approved place of Start: it grows out of the Start icon and stands centred
// over the dock. The numbers are DIPs; the dock's own rectangles arrive in pixels.
internal static class StartDockLayout
{
    internal static readonly string[] Places=["Corner","Dock","Finder","Side"];
    internal static readonly Size Size=new(790,464);
    internal const double Radius=32,Gap=12,Edge=8,Side=22,Travel=16,Shrink=.5,PinnedSize=54,OpenMs=460,PartMs=400,PartDelay=140,PartStep=35,PartRise=14;
    internal const int PinnedColumns=6;

    // The approved pane holds two readings; every further one makes it a row taller.
    internal const double ReadingRow=43;
    internal static double Extra(Settings settings)=>StartPinnedName.Extra(settings)+(settings.StartShowMonitoring?ReadingRow*Math.Max(0,MayFinderWidgets.StartReadings(settings)-2):0);
    internal static string Normalize(string? place)=>Places.Contains(place)?place!:"Corner";
    // Without the dock there is nothing to grow from, so the corner takes over.
    internal static bool InDock(Settings settings)=>settings.StartPlace=="Dock"&&settings.MayDockEnabled;
    internal static bool AtSide(Settings settings)=>settings.StartPlace=="Side";
    // Start that opens from a hot corner leaves no icon on the screen, neither in a corner nor at the side.
    internal static bool IconHidden(Settings settings)=>settings.StartPlace is "Corner" or "Side"&&settings.HotCornersEnabled&&!settings.HotCornersPerMonitor&&
        new[]{settings.HotCornerTopLeft,settings.HotCornerTopRight,settings.HotCornerBottomLeft,settings.HotCornerBottomRight,settings.HotCornerLeft,settings.HotCornerRight}.Contains("Start");
    internal static bool SearchInDock(Settings settings)=>InDock(settings)&&settings.StartSearchBeside;
    internal static bool Active(Settings settings)=>settings.StartPlace=="Dock"&&settings.MayDockEnabled||MayFinderLayout.StartHere(settings);

    // Pane and Window share the DIP coordinates of the work area; Origin is the point the pane grows from.
    internal readonly record struct Frame(Rect Pane,Rect Window,Point Origin);
    internal static Frame Place(Rect work,double scale,StartDockAnchor? anchor,string edge,double extra=0,Size? size=null,double? lead=null)
    {
        Rect Dips(Rect r)=>new((r.X-work.X)/scale,(r.Y-work.Y)/scale,r.Width/scale,r.Height/scale);
        var most=size??Size;double areaWidth=work.Width/scale,areaHeight=work.Height/scale;
        bool across=edge is "Bottom" or "Top";
        // A dock that is not on screen yet still has its edge.
        var rail=anchor is {} found?Dips(found.Rail):edge switch
        {
            "Top"=>new(areaWidth/2,0,0,0),"Left"=>new(0,areaHeight/2,0,0),"Right"=>new(areaWidth,areaHeight/2,0,0),_=>new Rect(areaWidth/2,areaHeight,0,0)
        };
        var icon=anchor is {Icon.IsEmpty:false} placed?Dips(placed.Icon):rail;
        double freeWidth=across?areaWidth-2*Edge:(edge=="Left"?areaWidth-rail.Right:rail.Left)-Gap-Edge;
        double freeHeight=!across?areaHeight-2*Edge:(edge=="Top"?areaHeight-rail.Bottom:rail.Top)-Gap-Edge;
        double w=Math.Min(most.Width,Math.Max(160,freeWidth)),h=Math.Min(most.Height+extra,Math.Max(160,freeHeight));
        double x=Math.Clamp(rail.X+rail.Width/2-(lead??w/2),Edge,Math.Max(Edge,areaWidth-Edge-w)),y=Math.Clamp(rail.Y+rail.Height/2-h/2,Edge,Math.Max(Edge,areaHeight-Edge-h));
        var center=new Point(icon.X+icon.Width/2,icon.Y+icon.Height/2);
        switch(edge)
        {
            case "Top":y=rail.Bottom+Gap;break;
            case "Left":x=rail.Right+Gap;break;
            case "Right":x=rail.Left-Gap-w;break;
            default:y=rail.Top-Gap-h;break;
        }
        var pane=new Rect(x,y,w,h);
        // Half the way to the icon plus the slide: that much of the growing pane lies between it and the dock.
        double reach=edge switch{"Top"=>pane.Top-center.Y,"Left"=>pane.Left-center.X,"Right"=>center.X-pane.Right,_=>center.Y-pane.Bottom};
        reach=Math.Max(0,reach);double room=Math.Ceiling(reach*(1-Shrink)+Travel)+2;
        var window=pane;
        switch(edge)
        {
            case "Top":window=new(x,y-room,w,h+room);break;
            case "Left":window=new(x-room,y,w+room,h);break;
            case "Right":window=new(x,y,w+room,h);break;
            default:window=new(x,y,w,h+room);break;
        }
        var origin=across?new Point(Math.Clamp(center.X,pane.Left,pane.Right),edge=="Top"?pane.Top-reach:pane.Bottom+reach)
            :new Point(edge=="Left"?pane.Left-reach:pane.Right+reach,Math.Clamp(center.Y,pane.Top,pane.Bottom));
        return new(pane,window,origin);
    }
    // From half size at the icon to the full pane, sliding the last step away from the dock.
    internal static Matrix Growth(Point origin,double progress,string edge)
    {
        double s=Shrink+(1-Shrink)*progress,slide=Travel*(1-progress);var m=Matrix.Identity;m.ScaleAt(s,s,origin.X,origin.Y);
        m.Translate(edge=="Left"?-slide:edge=="Right"?slide:0,edge=="Top"?-slide:edge is "Left" or "Right"?0:slide);return m;
    }
}

internal sealed partial class CornerStartWindow
{
    private StartDockLayout.Frame dockFrame;
    private string dockEdge="Bottom";
    private Rect dockIconPixels=Rect.Empty;
    private readonly MatrixTransform dockGrowth=new(),photoGrowth=new();
    private Grid? dockPair;
    private bool dressedForDock;
    // The wide pane of the dock and the strip.
    private bool FromDock=>StartDockLayout.Active(app.Settings);
    // The pane grows out of an icon of another window; at the side it keeps the looks it has in the corner.
    private bool FromIcon=>FromDock||StartDockLayout.AtSide(app.Settings);
    private double Side=>FromDock?StartDockLayout.Side:CornerStartVisual.Side;
    // While Start hangs over the dock, an auto-hiding dock stays with it.
    internal bool HoldsDock(string monitor)=>opened&&FromDock&&app.Settings.StartPlace=="Dock"&&screen.DeviceName==monitor;
    internal bool OpenFromDock=>opened&&FromIcon;
    internal StartDockLayout.Frame DockFrame=>dockFrame;
    internal double HomeOverflow=>searchScroll?.ScrollableHeight??0;

    private void MeasureDock()
    {
        var wanted=Forms.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==app.Settings.StartMenuMonitor)??Forms.Screen.PrimaryScreen??Forms.Screen.AllScreens[0];
        bool finder=MayFinderLayout.StartHere(app.Settings);if(finder)wanted=Native.ChooseScreen(app.Settings);
        bool side=StartDockLayout.AtSide(app.Settings);if(side)PlaceSideHandle(wanted);
        var anchor=side?sideHandle?.Anchor:finder?app.MayFinder?.StartAnchor():app.DesktopDock?.StartAnchor(wanted.DeviceName);
        screen=Forms.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==anchor?.Monitor)??wanted;
        dockEdge=anchor?.Edge??(side?app.Settings.StartSide:finder?"Top":app.Settings.MayDockEdge);dockIconPixels=anchor?.Icon??Rect.Empty;
        var bounds=screen.WorkingArea;double scale=Native.Scale(screen);workArea=new(bounds.X,bounds.Y,bounds.Width,bounds.Height);positionScale=scale;
        dockFrame=side?StartDockLayout.Place(workArea,scale,anchor,dockEdge,0,CornerStartVisual.Viewport(workArea,scale,app.Settings))
            :StartDockLayout.Place(workArea,scale,anchor,dockEdge,StartDockLayout.Extra(app.Settings));
        viewportWidth=dockFrame.Pane.Width;viewportHeight=dockFrame.Pane.Height;
        content.Margin=new(dockFrame.Pane.X-dockFrame.Window.X,dockFrame.Pane.Y-dockFrame.Window.Y,dockFrame.Window.Right-dockFrame.Pane.Right,dockFrame.Window.Bottom-dockFrame.Pane.Bottom);
        if(startPhoto!=null)startPhoto.Margin=StartPhotoMargin;
        Width=dockFrame.Window.Width;Height=dockFrame.Window.Height;
        phoneFits=workArea.Width/scale>=viewportWidth+StartCompanionPanel.PanelWidth+StartCompanionPanel.Gap+2*StartDockLayout.Edge;
    }

    private void PaintDock(double p)
    {
        var pane=new Rect(content.Margin.Left,content.Margin.Top,viewportWidth,viewportHeight);
        var origin=new Point(dockFrame.Origin.X-dockFrame.Window.X,dockFrame.Origin.Y-dockFrame.Window.Y);
        var growth=StartDockLayout.Growth(origin,p,dockEdge);
        // Closed, the window keeps no surface: neither paint nor clicks.
        // The grown outline is a rounded rectangle again; without a transform of its own the glass behind it only changes its numbers.
        double radius=StartDockLayout.Radius*growth.M11;
        Geometry shape=p<=0?new RectangleGeometry(new Rect(-20,-20,1,1)):new RectangleGeometry(Rect.Transform(pane,growth),radius,radius);
        shape.Freeze();skin.Data=shape;root.Clip=shape;contour=Offset(shape,0,visibilitySlide.Y);
        MayFinderGlass.SetMaterialContour(this,contour);
        skin.Opacity=Math.Clamp(p*1.7,0,1);MayFinderGlass.Opacity(this,skin.Opacity);MayFinderGlass.Shape(this);
        dockGrowth.Matrix=Around(pane.TopLeft);content.Opacity=skin.Opacity;
        if(startPhoto!=null){startPhoto.RenderTransform=photoGrowth;photoGrowth.Matrix=Around(new(startPhoto.Margin.Left,startPhoto.Margin.Top));startPhoto.Opacity=content.Opacity;}
        content.IsHitTestVisible=opened&&p>.9;PlaceResizeGrips(false);PositionCompanion();
        // The element's own corner is the zero point of its transform.
        Matrix Around(Point corner){var m=Matrix.Identity;m.Translate(corner.X,corner.Y);m.Append(growth);m.Translate(-corner.X,-corner.Y);return m;}
    }

    // Both places share one tree; only sizes and the order of the parts differ.
    private void DressPlace()
    {
        bool dock=FromDock;trigger.Visibility=FromIcon||StartDockLayout.IconHidden(app.Settings)?Visibility.Collapsed:Visibility.Visible;
        content.RenderTransform=FromIcon?dockGrowth:contentSlide;
        if(!FromIcon&&startPhoto!=null)startPhoto.RenderTransform=null;
        if(startHeader==null||startSearch is not Border pill||dressedForDock==dock)return;
        dressedForDock=dock;
        pill.Height=dock?58:46;pill.CornerRadius=new(pill.Height/2);pill.Padding=new(dock?22:18,0,dock?22:18,0);search.FontSize=dock?20:16;
        if(pill.Child is DockPanel row)foreach(var part in row.Children)
            if(part is Border {Tag:"StartLineIcon"} glyph)glyph.Width=glyph.Height=dock?24:19;
            else if(part is Grid field)foreach(var words in field.Children.OfType<TextBlock>())words.FontSize=search.FontSize;
        if(HeaderButtons is not {} buttons)return;
        buttons.Margin=dock?new(0):new(0,-2,-6,0);buttons.VerticalAlignment=dock?VerticalAlignment.Center:VerticalAlignment.Top;
        foreach(var button in buttons.Children.OfType<Button>())
        {
            button.Width=button.Height=dock?46:30;button.Tag=new CornerRadius(dock?23:9);button.Margin=dock?new(9,0,0,0):new(2,0,2,0);
            if(button.Content is Border {Tag:"StartLineIcon"} icon)icon.Width=icon.Height=dock?20:18;
        }
    }
    private StackPanel? HeaderButtons=>pinStartButton is {} pin?LogicalTreeHelper.GetParent(pin) as StackPanel:null;
    private void ColorHeaderButtons()
    {
        if(HeaderButtons is not {} buttons)return;
        foreach(var button in buttons.Children.OfType<Button>())if(!ReferenceEquals(button,pinStartButton)||!startPinned)
            button.Background=FromDock?StartCards.Raised(MayFinderAppearance.Live):Brushes.Transparent;
    }

    // The buttons stand beside the search box, with the recent files and the readings side by side below the pins.
    private void ArrangeDock(Grid list)
    {
        foreach(var element in new[]{startHeader,startSearch,entries,recentApart,finderStartWidgets,startChips,dockPair})
            if(element?.Parent is Panel owner)owner.Children.Remove(element);
        Grid.SetRow(startHeader!,0);Grid.SetRow(startSearch!,0);content.Children.Add(startSearch!);content.Children.Add(startHeader!);
        if(dropFace!=null)dropFace.Visibility=Visibility.Collapsed;
        startListBody!.Children.Add(entries);
        dockPair??=new Grid();dockPair.ColumnDefinitions.Clear();dockPair.Children.Clear();
        bool readings=finderStartWidgets!=null&&app.Settings.StartShowMonitoring;
        dockPair.ColumnDefinitions.Add(new(){Width=new(1.35,GridUnitType.Star)});dockPair.Children.Add(recentApart);
        if(readings)
        {
            dockPair.ColumnDefinitions.Add(new(){Width=new(StartCards.Gap)});dockPair.ColumnDefinitions.Add(new());
            Grid.SetColumn(finderStartWidgets!,2);dockPair.Children.Add(finderStartWidgets!);
        }
        startListBody.Children.Add(dockPair);BalanceDockPair();
        Grid.SetRow(startChips!,1);list.Children.Add(startChips!);
        if(finderStartWidgets!=null)finderStartWidgets.Visibility=!searchMode&&readings?Visibility.Visible:Visibility.Collapsed;
        PlaceDockSearch();ShowSearchBox();
    }
    private void PlaceDockSearch()
    {
        double beside=searchMode?0:3*(46+9);
        startSearch!.Margin=new(Side,Side,Side+beside,0);startHeader!.Margin=new(Side,Side,Side,0);
        startHeader.HorizontalAlignment=HorizontalAlignment.Right;startHeader.VerticalAlignment=VerticalAlignment.Center;
    }
    // Without recent files the readings take the whole row, and the two cards end on one line.
    private void BalanceDockPair()
    {
        if(dockPair==null||!FromDock)return;
        bool recent=recentApart.Children.Count>0;
        if(dockPair.ColumnDefinitions.Count==3)
        {
            dockPair.ColumnDefinitions[0].Width=recent?new(1.35,GridUnitType.Star):new(0);dockPair.ColumnDefinitions[1].Width=new(recent?StartCards.Gap:0);
        }
        dockPair.Visibility=searchMode?Visibility.Collapsed:Visibility.Visible;
        dockPair.LayoutUpdated-=LevelDockCards;dockPair.LayoutUpdated+=LevelDockCards;
    }
    private void LevelDockCards(object? sender,EventArgs e)
    {
        if(!FromDock||dockPair is not {IsVisible:true}||recentApart.Children.OfType<Border>().FirstOrDefault() is not {} left||finderStartWidgets is not Panel readings||readings.Children.OfType<Border>().FirstOrDefault() is not {} right)return;
        double height=Math.Max(left.DesiredSize.Height,right.DesiredSize.Height)-left.Margin.Top-left.Margin.Bottom;
        if(height<=0)return;
        if(Math.Abs(left.MinHeight-height)>.5)left.MinHeight=height;if(Math.Abs(right.MinHeight-height)>.5)right.MinHeight=height;
    }

    // The parts follow the pane one after another.
    private void RaiseDockParts()
    {
        if(!Motion.Enabled||startSearch==null||startListBody==null)return;
        var parts=new FrameworkElement?[]{startSearch,startHeader}.Concat(entries.Children.OfType<FrameworkElement>()).Append(dockPair).Append(startChips).Where(e=>e is {Visibility:Visibility.Visible}).ToArray();
        int step=0;
        foreach(var part in parts)
        {
            if(ReferenceEquals(part,startHeader))step=0;
            double delay=StartDockLayout.PartDelay+StartDockLayout.PartStep*step++;
            var slide=ReferenceEquals(part,startSearch)?searchSlide:part!.RenderTransform as TranslateTransform;
            if(slide==null||slide.IsFrozen)part!.RenderTransform=slide=new TranslateTransform();
            slide.BeginAnimation(TranslateTransform.YProperty,Part(StartDockLayout.PartRise,0,delay));part!.BeginAnimation(OpacityProperty,Part(0,1,delay));
        }
        static DoubleAnimationUsingKeyFrames Part(double from,double to,double delay)
        {
            var end=TimeSpan.FromMilliseconds(delay+StartDockLayout.PartMs);
            var motion=new DoubleAnimationUsingKeyFrames{Duration=end,FillBehavior=FillBehavior.Stop};StartMotion.Pace(motion);
            motion.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.Zero)));motion.KeyFrames.Add(new LinearDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay))));
            motion.KeyFrames.Add(new EasingDoubleKeyFrame(to,KeyTime.FromTimeSpan(end),new QuarticEase{EasingMode=EasingMode.EaseOut}));return motion;
        }
    }
}
