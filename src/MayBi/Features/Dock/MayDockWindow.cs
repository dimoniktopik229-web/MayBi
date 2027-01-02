using System;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MayBi;

internal static class DockMaterial
{
    // A controlled dark tint preserves white labels and utility icons even on
    // bright wallpaper. The real shared HostBackdrop still supplies blur.
    private static readonly Dictionary<int,Brush> surfaces=new();
    internal static Brush ForOpacity(int opacity,Settings? draft=null,string material="Glass")
    {
        string style=draft==null?MayFinderAppearance.EffectiveStyle:MayFinderAppearance.ResolveStyle(draft.MayFinderStyle,ThemeInk.SystemLight);
        bool simplify=draft==null?Motion.SimplifyEffects:MonitoringPolicy.SimplifyEffects(draft);
        if(simplify||Accessibility.HighContrast)
            return draft==null?MayFinderAppearance.Surface:MayFinderAppearance.For(draft).Surface;
        opacity=Math.Clamp(opacity,65,100);
        if(material is "Acrylic" or "Solid")
        {
            bool acrylic=material=="Acrylic";
            var color=style=="Light"?(acrylic?Color.FromRgb(225,231,238):Colors.White)
                :acrylic?Color.FromRgb(62,67,74):Color.FromRgb(26,28,30);
            var fill=new SolidColorBrush(color){Opacity=opacity/100d};fill.Freeze();
            return acrylic?GlassTransparency.Apply(fill,draft):fill;
        }
        if(style!="Glass")return draft==null?MayFinderAppearance.Surface:MayFinderAppearance.For(draft).Surface;
        if(surfaces.TryGetValue(opacity,out var found))return GlassTransparency.Apply(found,draft);
        byte first=(byte)Math.Round(255*opacity/100d);
        // Keep the lower graphite stop open to the material. At maximum
        // opacity both stops are opaque, as requested by the slider.
        byte last=(byte)Math.Round(first-Math.Min(12,(255-first)/3d));
        var brush=new LinearGradientBrush(Color.FromArgb(first,45,47,49),Color.FromArgb(last,26,28,30),45);brush.Freeze();surfaces[opacity]=brush;return GlassTransparency.Apply(brush,draft);
    }
    private static readonly Dictionary<int,Brush> rails=new();
    private static bool Glass(Settings? draft)=>!Accessibility.HighContrast&&(draft==null?MayFinderAppearance.EffectiveStyle:MayFinderAppearance.ResolveStyle(draft.MayFinderStyle,ThemeInk.SystemLight))=="Glass"
        &&!(draft==null?Motion.SimplifyEffects:MonitoringPolicy.SimplifyEffects(draft));
    // Light glass of the mockup dk-look: a white sheen over the blurred wallpaper. The opacity slider puts
    // graphite behind it: a breath at the usual 86 %, solid at 100 %.
    internal static Brush Rail(int opacity,Settings? draft=null,string material="Glass")
    {
        if(material is "Acrylic" or "Solid")return ForOpacity(opacity,draft,material);
        if(!Glass(draft))return ForOpacity(opacity,draft);
        // A colour that was picked for the glass covers the dock as it covers the island.
        if((draft??App.Current?.Settings)?.GlassPalette=="Paint")return GlassTransparency.Apply(SurfaceMaterial.GlassIsland,draft);
        opacity=Math.Clamp(opacity,65,100);
        if(!rails.TryGetValue(opacity,out var found))
        {
            double shade=opacity<=86?.12*(opacity-65)/21:.12+.88*(opacity-86)/14;
            Color Stop(double white)
            {
                double alpha=white+shade*(1-white);if(alpha<=0)return Color.FromArgb(0,255,255,255);
                byte Channel(double dark)=>(byte)Math.Round((255*white+dark*shade*(1-white))/alpha);
                return Color.FromArgb((byte)Math.Round(255*alpha),Channel(34),Channel(36),Channel(38));
            }
            var brush=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=new(0,1)};
            brush.GradientStops.Add(new(Stop(.18),0));brush.GradientStops.Add(new(Stop(.08),.45));brush.GradientStops.Add(new(Stop(.11),1));
            brush.Freeze();rails[opacity]=found=brush;
        }
        return GlassTransparency.Apply(found,draft);
    }
    private static readonly Brush railEdge=CreateRailEdge();
    private static Brush CreateRailEdge()
    {
        var brush=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=new(0,1)};
        foreach(var (alpha,at) in new[]{(0x78,0d),(0x30,.12),(0x24,1d)})brush.GradientStops.Add(new(Color.FromArgb((byte)alpha,255,255,255),at));
        brush.Freeze();return brush;
    }
    internal static Brush RailOutline(Settings? draft=null)=>Accessibility.HighContrast?SystemColors.WindowTextBrush:Glass(draft)?railEdge:GlassTransparency.Apply(UI.Brush("#50C5C9CB"),draft);
    internal static Brush Surface=>ForOpacity(86);
    internal const double BackdropBlur=1;
    internal static double RailDepth(double itemDepth)=>Math.Max(16,itemDepth+6);
}

internal sealed partial class MayDockWindow:DockSurface
{
    private readonly Grid surface=new(){Background=Brushes.Transparent};
    private readonly Grid railHost=new();
    private readonly System.Windows.Shapes.Path rail=new(){IsHitTestVisible=false,StrokeThickness=.65,Stretch=Stretch.None};
    private LiquidShapeLayer? liquid;
    private readonly ScaleTransform railScale=new(1,1);
    private readonly Canvas dragOverlay=new(){IsHitTestVisible=false};
    private readonly Border dropMarker=new(){Background=GlassTransparency.Apply(UI.Brush("#85D8ED")),CornerRadius=new(2),Visibility=Visibility.Collapsed};
    private readonly ScrollViewer scroll;
    private readonly StackPanel line=new();
    private readonly Dictionary<FrameworkElement,Border> idleArtwork=new();
    private readonly Dictionary<string,FrameworkElement> utilityItems=new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,FrameworkElement> groupItems=new(StringComparer.OrdinalIgnoreCase);
    private FrameworkElement? separatorItem,leadingLine,trailingLine;
    private readonly Dictionary<string,FrameworkElement> customDividers=new(StringComparer.OrdinalIgnoreCase);
    private bool iconsIdle;
    private readonly Dictionary<string,DockTile> tiles=new(StringComparer.OrdinalIgnoreCase);
    private readonly List<DockMotionItem> motionItems=[];
    private DockEntry[] entries=[];
    private string layoutKey="",layoutStyleKey="";
    private IntPtr active;
    private (Button Tile,DockWindowIdentity Foreground,long Time)? pendingMouseActivation;
    private ContextMenu? openMenu;
    private MayDockPreviewWindow? windowPreview;
    private DockTile? hovered,previewTile;
    private readonly DispatcherTimer previewDelay,previewLeave;
    private Point? magnifierPointer;
    private bool magnifierSubscribed,magnifierHot,magnifierCanExpand,magnifierTargetsDirty=true;
    private long magnifierTick;
    private int magnifierFrameLimit=60,displayRefresh=60;
    private string refreshMonitor="",dropReflowId="";
    private DockMotionItem? dragItem;
    // Free room past the grown icon, enough for the launch hop.
    internal const double HopRoom=14;
    private bool manualPreview;
    private const string ItemFormat="MayBi.LocalDock.Item";
    private bool horizontal=true;
    private double iconSize=46;
    private double restLength,restCross,reserve,railWidth,railCross;
    private bool expanded,dragOver,externalDragHeld,externalHover;
    private DockTile? fileDropTarget;
    private (Rect Bounds,double Radius)? contourKey;
    private Geometry contour=Geometry.Empty;
    private (Geometry Source,Matrix Transform)? railBackdropKey;
    private string[] visibleOrder=[];
    internal int TileCount=>tiles.Count;
    internal string[] DiagnosticVisibleOrder()=>coordinator.Fixture?visibleOrder.ToArray():[];
    internal FrameworkElement? DiagnosticTileRoot(string id)=>coordinator.Fixture&&tiles.TryGetValue(id,out var tile)?tile.Root:null;
    // How far the icon centres stray from one line, and the room between the icons and both long sides of the rail.
    internal (double Spread,double Inner,double Outer) DiagnosticIconLine()
    {
        if(!coordinator.Fixture)throw new InvalidOperationException();
        var icons=idleArtwork.Values.Where(icon=>icon.IsVisible).Select(icon=>icon.TransformToAncestor(surface).TransformBounds(new Rect(icon.RenderSize))).ToArray();
        var body=rail.TransformToAncestor(surface).TransformBounds(new Rect(rail.RenderSize));
        double Centre(Rect r)=>horizontal?r.Y+r.Height/2:r.X+r.Width/2;
        double low=horizontal?icons.Min(r=>r.Y)-body.Y:icons.Min(r=>r.X)-body.X,high=horizontal?body.Bottom-icons.Max(r=>r.Bottom):body.Right-icons.Max(r=>r.Right);
        bool near=SurfaceSettings.MayDockEdge is "Top" or "Left";
        return(icons.Max(Centre)-icons.Min(Centre),near?high:low,near?low:high);
    }
    internal bool DiagnosticHasReflow=>coordinator.Fixture&&motionItems.Any(m=>Math.Abs(m.ReflowOffset)>.25);
    // Where the dock will stand once it is out, also while it is still hidden.
    internal StartDockAnchor? StartAnchor(string id=DockLayoutPolicy.Start)
    {
        if(DesiredPixels.IsEmpty||rail.ActualWidth<=0||Content is not Visual root)return null;
        Rect Pixels(FrameworkElement element)
        {
            if(!element.IsDescendantOf(root))return Rect.Empty;
            var r=element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));
            return new(DesiredPixels.X+r.X*Scale,DesiredPixels.Y+r.Y*Scale,r.Width*Scale,r.Height*Scale);
        }
        return new(Pixels(rail),utilityItems.TryGetValue(id,out var icon)?Pixels(icon):Rect.Empty,SurfaceSettings.MayDockEdge,Monitor);
    }
    internal Rect DiagnosticTooltipAnchor(Button button)
    {
        if(!coordinator.Fixture)throw new InvalidOperationException();
        PlaceTooltip(button);
        return ToolTipService.GetPlacementRectangle(button);
    }
    internal IReadOnlyDictionary<string,Button> DiagnosticProfileTiles()
        =>coordinator.Fixture?tiles.Values.ToDictionary(tile=>ItemId(tile.Entry),tile=>tile.Root,StringComparer.OrdinalIgnoreCase):
            new Dictionary<string,Button>();
    internal (double Rail,double Scale) DiagnosticLook(bool hover,string? utility=null)
    {
        if(!coordinator.Fixture)throw new InvalidOperationException();
        var item=motionItems.FirstOrDefault(x=>x.Size>0&&(utility==null||x.Element.Tag as string==utility));
        UpdateMagnification(hover&&item!=null?(horizontal?new Point(item.Center,0):new Point(0,item.Center)):null,true);
        return (railHost.Opacity,item?.CurrentScale??1);
    }
    // Holds an icon (or a new item, from -1) over a place and returns how far each icon stepped aside.
    internal double[] DiagnosticPart(int from,int slot)
    {
        if(!coordinator.Fixture)throw new InvalidOperationException();
        var icons=motionItems.Where(m=>m.Size>0).ToArray();
        dragItem=from<0?null:icons[from];dragOver=slot>=0;
        PartIcons(from>=0,slot);UpdateMagnification(null,true);if(slot<0)foreach(var item in icons)item.Element.Opacity=1;
        return icons.Select(m=>m.ReflowOffset).ToArray();
    }
    internal void DiagnosticAnimate(bool hover)
    {
        if(!coordinator.Fixture)throw new InvalidOperationException();
        var item=motionItems.FirstOrDefault(x=>x.Size>0);
        UpdateMagnification(hover&&item!=null?(horizontal?new Point(item.Center,0):new Point(0,item.Center)):null);
    }
    internal void DiagnosticExternalHover(bool hover)
    {
        if(!coordinator.Fixture)throw new InvalidOperationException();
        if(!hover){EndExternalDrag();UpdateMagnification(null);return;}
        var item=motionItems.FirstOrDefault(x=>x.Size>0);if(item==null)return;
        BeginExternalDrag(true);UpdateMagnification(horizontal?new Point(item.Center,0):new Point(0,item.Center));
    }
    internal (double Scale,bool Animating,bool Expanded) DiagnosticMotion()
    {
        if(!coordinator.Fixture)throw new InvalidOperationException();
        return(motionItems.FirstOrDefault(x=>x.Size>0)?.CurrentScale??1,magnifierSubscribed,expanded);
    }
    internal MayDockWindow(MayDockCoordinator coordinator,App app,IMayDockSurfaceSettings? surfaceSettings=null):base(coordinator,app,true,22,surfaceSettings:surfaceSettings)
    {
        Title="MayDock";
        coordinator.ListenForAttention(this);
        MayFinderGlass.Blur(this,DockMaterial.BackdropBlur);
        MayFinderGlass.Opacity(this,0);MayFinderGlass.SetMaterialContour(this,Geometry.Empty);
        rail.LayoutUpdated+=(_,_)=>RefreshRailBackdrop();
        previewDelay=new(DispatcherPriority.Background,Dispatcher){Interval=TimeSpan.FromMilliseconds(350)};
        previewDelay.Tick+=(_,_)=>{previewDelay.Stop();if(IsVisible&&hovered is {} tile&&tile.Root.IsMouseOver&&openMenu==null){if(tile.Entry.Windows.Length>0)OpenPreview(tile,false);else if(SurfaceSettings.MayDockFolderHoverPreview&&DockPinPolicy.IsFolder(tile.Entry.Shortcut))FolderMenu(tile.Root,tile.Entry.Shortcut,true);}};
        nameDelay.Tick+=NameDelayElapsed;
        previewLeave=new(DispatcherPriority.Background,Dispatcher){Interval=TimeSpan.FromMilliseconds(320)};
        previewLeave.Tick+=(_,_)=>{previewLeave.Stop();if(windowPreview?.IsMouseOver!=true&&previewTile?.Root.IsMouseOver!=true)ClosePreview();};
        railHost.RenderTransformOrigin=new(.5,.5);railHost.RenderTransform=railScale;railHost.Opacity=0;
        rail.RenderTransformOrigin=new(.5,.5);rail.RenderTransform=railScale;rail.Opacity=0;
        scroll=new ScrollViewer{Content=line,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false,Padding=new(0),PanningMode=PanningMode.None,HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch};
        // The general settings ScrollViewer reserves a vertical gutter even
        // for a disabled bar. Dock uses an invisible, two-axis viewport.
        var viewport=new FrameworkElementFactory(typeof(ScrollContentPresenter),"PART_ScrollContentPresenter");
        viewport.SetBinding(ContentPresenter.ContentProperty,new System.Windows.Data.Binding("Content"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        viewport.SetValue(ScrollContentPresenter.CanContentScrollProperty,false);
        scroll.Template=new ControlTemplate(typeof(ScrollViewer)){VisualTree=viewport};ScrollChrome.SetEnabled(scroll,false);
        scroll.ScrollChanged+=(_,_)=>{if(SurfaceSettings.MayDockSegmented)UpdateSegmentedRail();};
        dragOverlay.Children.Add(dropMarker);
        liquid=new LiquidShapeLayer(rail,"Dock",()=>Math.Min(railCross/2,SurfaceSettings.MayDockCornerRadius));
        liquid.ActiveChanged+=_=>PaintRail();
        surface.Children.Add(liquid);surface.Children.Add(rail);surface.Children.Add(scroll);surface.Children.Add(railHost);surface.Children.Add(dragOverlay);
        Content=surface;AllowDrop=true;PreviewDrop+=ExternalDrop;PreviewDragOver+=DragOverDock;
        DragLeave+=(_,e)=>{if(!InsideSurface(e.GetPosition(surface)))EndExternalDrag();};
        PreviewMouseWheel+=(_,e)=>{double delta=-e.Delta/120d*(iconSize+15)*2;if(horizontal)scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset+delta);else scroll.ScrollToVerticalOffset(scroll.VerticalOffset+delta);e.Handled=true;};
        MouseLeave+=(_,_)=>{if(!Dragging&&!dragOver)UpdateMagnification(null);};
        surface.MouseEnter+=(_,e)=>{if(!Dragging&&!dragOver)UpdateMagnification(e.GetPosition(line));};
        surface.MouseMove+=(_,e)=>{if(!Dragging&&!dragOver)UpdateMagnification(e.GetPosition(line));};
        surface.MouseRightButtonUp+=(_,e)=>{if(!e.Handled){OpenDockMenu(surface);e.Handled=true;}};
        QuickSettingsMenu.AltClick(this,()=>app.Settings.AltClickSettings,()=>{if(!coordinator.Fixture)coordinator.OpenSettings(this);});
        Configure();
        TrackColorDriver.EngagementChanged+=TrackColorsChanged;Closed+=(_,_)=>TrackColorDriver.EngagementChanged-=TrackColorsChanged;
    }
    // Running indicators switch to the song's live color, and back, without waiting for the next window scan.
    private void TrackColorsChanged()
    {
        foreach(var item in entries)if(tiles.TryGetValue(item.Id,out var tile))tile.Update(item,active);
    }
    // With liquid glass under it the rail keeps only a light tint, so the bent wallpaper shows through.
    private void PaintRail()
    {
        var s=SurfaceSettings;
        rail.Stroke=DockMaterial.RailOutline();
        if(s.MayDockMaterial=="Glass"&&liquid?.Active==true)
        {
            var tint=DockMaterial.Rail(s.MayDockOpacity).Clone();tint.Opacity=LiquidGlass.Tint;tint.Freeze();
            rail.Fill=tint;
        }
        else rail.Fill=DockMaterial.Rail(s.MayDockOpacity,material:s.MayDockMaterial);
    }
    internal void Configure()
    {
        var s=SurfaceSettings;horizontal=DockPlacement.Horizontal(s.MayDockEdge);iconSize=s.MayDockIconSize;
        line.Orientation=horizontal?Orientation.Horizontal:Orientation.Vertical;
        line.VerticalAlignment=horizontal?(s.MayDockEdge=="Top"?VerticalAlignment.Top:VerticalAlignment.Bottom):VerticalAlignment.Center;
        line.HorizontalAlignment=horizontal?HorizontalAlignment.Center:(s.MayDockEdge=="Left"?HorizontalAlignment.Left:HorizontalAlignment.Right);
        scroll.HorizontalScrollBarVisibility=horizontal?ScrollBarVisibility.Hidden:ScrollBarVisibility.Disabled;scroll.VerticalScrollBarVisibility=horizontal?ScrollBarVisibility.Disabled:ScrollBarVisibility.Hidden;
        MayFinderGlass.Blur(this,s.MayDockMaterial switch{"Solid"=>0,"Acrylic"=>1,_=>DockMaterial.BackdropBlur});
        if(liquid!=null)liquid.Visibility=s.MayDockMaterial=="Glass"?Visibility.Visible:Visibility.Collapsed;
        PaintRail();liquid?.Refresh();
        if(!s.MayDockHoverPreviews&&!manualPreview)ClosePreview();
        if(!RebuildIfNeeded())
            foreach(var item in entries)if(tiles.TryGetValue(item.Id,out var tile))tile.Update(item,active);
        PlaceLayout();
        foreach(var button in groupItems.Values.OfType<Button>())if(button.ToolTip is ToolTip)SetFolderTooltipDelay(button);
        UpdateMagnification(expanded&&IsMouseOver?Mouse.GetPosition(line):null,!motionItems.Any(m=>Math.Abs(m.ReflowOffset)>.25),true);MayFinderGlass.Apply(this);
    }
    private Dictionary<string,int> unread=new();
    internal void Bounce(IntPtr handle)
    {
        if(!IsVisible)return;
        foreach(var tile in tiles.Values)
            if(tile.Entry.Windows.Any(w=>w.Handle==handle))tile.Bounce();
    }
    internal void SetEntries(DockEntry[] next,IntPtr foreground)
    {
        entries=next;active=foreground;
        unread=coordinator.Counts(next);
        if(!RebuildIfNeeded())
            foreach(var item in next)if(tiles.TryGetValue(item.Id,out var tile))tile.Update(item,foreground);
        if(previewTile!=null){if(!tiles.ContainsKey(previewTile.Entry.Id)||previewTile.Entry.Windows.Length==0)ClosePreview();else if(windowPreview?.IsVisible==true)PresentPreview(previewTile);}
    }
    private bool RebuildIfNeeded()
    {
        var s=SurfaceSettings;
        string style=DockPanelOptions.Signature(s)+"/"+DockAppearancePolicy.Signature(s)+"/"+string.Join("|",s.MayDockCustomNames.Select(x=>x.Key+"="+x.Value))+"/"+string.Join("|",s.MayDockCustomIcons.Select(x=>x.Key+"="+x.Value))+$"/{s.MayDockEdge}/{s.MayDockIconSize}/{s.MayDockSpacing}/{s.MayDockLabelMode}/{s.MayDockMagnify}/{s.MayDockMagnification}/{s.MayDockIconStyle}/{s.MayDockIconColor}/{DockIconVisual.TintAccent(app.Settings)}/{app.Settings.MayDockSharedAppIcons}/{app.Settings.GlassOpacity}/{GlassTransparency.PaletteKey(app.Settings)}/{Motion.SimplifyEffects}/{MayFinderAppearance.EffectiveStyle}/{Accessibility.HighContrast}/{app.Settings.StartMenuIconStyle}/{StartDockLayout.InDock(app.Settings)}/{StartDockLayout.SearchInDock(app.Settings)}";
        string key=string.Join("|",entries.Select(e=>e.Id+"#"+e.Shortcut.Name+"#"+e.Shortcut.Target+"#"+e.Shortcut.AppId+"#"+e.Pinned))+"/"+string.Join("|",s.MayDockItemOrder)+"/"+string.Join("|",s.MayDockHiddenUtilities)+$"/{app.Settings.MayDockLibraryEnabled}/{s.MayDockSeparateRunning}/"+DockAppGroupPolicy.Signature(app.Settings)+"/"+style;
        if(key==layoutKey)return false;
        bool reset=style!=layoutStyleKey;layoutKey=key;layoutStyleKey=style;
        bool animate=!reset&&IsVisible&&Motion.Enabled&&!Motion.SimplifyEffects&&(!Dragging&&!dragOver||dropReflowId.Length>0)&&CanReflow();
        var previous=animate?motionItems.ToDictionary(m=>m.Element,m=>RestAxis(m.Center)+m.CurrentOffset(horizontal)*Scale):null;
        // Membership changes must not destroy the other icons or cancel a
        // preview just because an unrelated app opens or closes.
        if(reset)
        {
            ClosePreview();hovered=null;line.Children.Clear();tiles.Clear();utilityItems.Clear();groupItems.Clear();motionItems.Clear();idleArtwork.Clear();separatorItem=leadingLine=trailingLine=null;customDividers.Clear();
        }
        var items=new Dictionary<string,FrameworkElement>(StringComparer.OrdinalIgnoreCase);
        void AddUtility(string id,string glyph,string caption,Action action)
        {
            if(s.MayDockHiddenUtilities.Contains(id,StringComparer.OrdinalIgnoreCase))return;
            if(!utilityItems.TryGetValue(id,out var element))utilityItems[id]=element=Utility(id,glyph,caption,action);
            items[id]=element;
        }
        AddUtility("utility:start","nav-tools","MayBi Start",coordinator.OpenStart);
        if(StartDockLayout.SearchInDock(app.Settings))AddUtility(DockLayoutPolicy.Search,"search","Search",()=>app.ToggleFind(StartAnchor(DockLayoutPolicy.Search)));
        if(app.Settings.MayDockLibraryEnabled)AddUtility("utility:library","nav-launch","Application library",()=>coordinator.OpenLibrary(this));
        // A group has its own typed identity and collection. Original pins
        // remain independent and continue to show their running windows.
        foreach(var group in app.Settings.MayDockAppGroups.Where(g=>g.ShowInDock))
        {
            string id=DockAppGroupPolicy.Identity(group);
            if(!groupItems.TryGetValue(id,out var element)||element.Tag is not string signature||signature!=GroupSignature(group))
                groupItems[id]=element=GroupTile(group);
            items[id]=element;
        }
        foreach(var stale in groupItems.Keys.Where(id=>!items.ContainsKey(id)).ToArray())groupItems.Remove(stale);
        foreach(var entry in entries)
        {
            if(!tiles.TryGetValue(entry.Id,out var tile)||!SameTile(tile.Entry,entry))
            {
                if(ReferenceEquals(previewTile,tile))ClosePreview();
                if(ReferenceEquals(hovered,tile)){hovered=null;previewDelay.Stop();}
                tiles[entry.Id]=tile=new DockTile(this,entry,iconSize*(entry.Pinned?s.MayDockPinnedSizePercent:s.MayDockRunningSizePercent)/100d);
            }
            items[ItemId(entry)]=tile.Root;tile.Update(entry,active);
        }
        FrameworkElement? add=null;
        AddUtility("utility:add","plus","Add item to MayDock",()=>OpenAddMenu(add!));
        items.TryGetValue("utility:add",out add);
        AddUtility("utility:recycle","trash","Recycle bin",OpenBinCard);
        AddUtility("utility:settings","settings","MayDock settings",()=>coordinator.OpenSettings(this));
        foreach(var stale in utilityItems.Keys.Where(id=>!items.ContainsKey(id)).ToArray())utilityItems.Remove(stale);
        var entryIds=entries.Select(e=>e.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(string stale in tiles.Keys.Where(id=>!entryIds.Contains(id)).ToArray())
        {
            if(ReferenceEquals(previewTile,tiles[stale]))ClosePreview();
            if(ReferenceEquals(hovered,tiles[stale])){hovered=null;previewDelay.Stop();}
            tiles.Remove(stale);
        }
        var running=entries.Where(e=>!e.Pinned).Select(ItemId).ToArray();
        visibleOrder=DockGroupingLayout.Arrange(DockLayoutPolicy.Arrange(s.MayDockItemOrder,items.Keys),running,s.MayDockSeparateRunning);
        int separator=DockGroupingLayout.SeparatorIndex(visibleOrder,running,s.MayDockSeparateRunning);
        var (leading,trailing)=DockGroupingLayout.UtilityEdges(visibleOrder,StartDockLayout.InDock(app.Settings));
        var desired=new List<FrameworkElement>(visibleOrder.Length+1);
        for(int i=0;i<visibleOrder.Length;i++)
        {
            if((i==leading||i==trailing)&&i!=separator&&!s.MayDockDividers.ContainsKey(visibleOrder[i]))
            {
                // A thin line keeps the MayBi buttons apart from the apps.
                var edge=i==leading?leadingLine??=CreateDockSeparator(s,horizontal,iconSize):trailingLine??=CreateDockSeparator(s,horizontal,iconSize);
                if(!motionItems.Any(m=>ReferenceEquals(m.Element,edge)))RegisterMotion(edge,null,0);
                desired.Add(edge);
            }
            if(i==separator&&!s.MayDockDividers.ContainsKey(visibleOrder[i]))
            {
                separatorItem??=CreateDockSeparator(s,horizontal,iconSize);
                if(!motionItems.Any(m=>ReferenceEquals(m.Element,separatorItem)))RegisterMotion(separatorItem,null,0);
                desired.Add(separatorItem);
            }
            string itemId=visibleOrder[i];
            if(s.MayDockDividers.TryGetValue(itemId,out var kind))
            {
                if(!customDividers.TryGetValue(itemId,out var custom))
                {
                    custom=CreateDockSeparator(s,horizontal,iconSize,kind);
                    customDividers[itemId]=custom;
                }
                if(!motionItems.Any(m=>ReferenceEquals(m.Element,custom)))RegisterMotion(custom,null,0);
                desired.Add(custom);
            }
            desired.Add(items[itemId]);
        }
        if(separator<0)separatorItem=null;
        foreach(var stale in customDividers.Keys.Where(id=>!visibleOrder.Contains(id,StringComparer.OrdinalIgnoreCase)).ToArray())customDividers.Remove(stale);
        var retained=desired.ToHashSet();
        for(int i=line.Children.Count-1;i>=0;i--)if(line.Children[i] is FrameworkElement old&&!retained.Contains(old))line.Children.RemoveAt(i);
        motionItems.RemoveAll(m=>!retained.Contains(m.Element));foreach(var stale in idleArtwork.Keys.Where(e=>!retained.Contains(e)).ToArray())idleArtwork.Remove(stale);
        for(int i=0;i<desired.Count;i++)
        {
            if(i<line.Children.Count&&ReferenceEquals(line.Children[i],desired[i]))continue;
            int current=line.Children.IndexOf(desired[i]);if(current>=0)line.Children.RemoveAt(current);
            line.Children.Insert(i,desired[i]);
        }
        motionItems.Sort((a,b)=>line.Children.IndexOf(a.Element).CompareTo(line.Children.IndexOf(b.Element)));
        PlaceLayout();
        bool reflow=previous!=null&&CanReflow();
        if(reflow)
        {
            items.TryGetValue(dropReflowId,out var droppedElement);
            double sum=motionItems.Sum(m=>m.Size*(m.CurrentScale-1)),shift=-sum/2;
            foreach(var item in motionItems)
            {
                double growth=item.Size*(item.CurrentScale-1),hoverShift=shift+growth/2;shift+=growth;
                // The dragged icon is already at the destination in its
                // cursor image; do not animate it back from the old slot.
                if(ReferenceEquals(item.Element,droppedElement))item.ReflowOffset=0;
                else if(previous!.TryGetValue(item.Element,out double origin))
                    item.ReflowOffset=Math.Clamp((origin-RestAxis(item.Center))/Scale-hoverShift,-reserve,reserve);
                else{item.ReflowOffset=0;item.Element.Opacity=0;}
            }
            if(!expanded){expanded=true;MayFinderGlass.QueueShape(this);}
        }
        Point? point=coordinator.Fixture?magnifierPointer:expanded&&IsMouseOver?Mouse.GetPosition(line):null;
        UpdateMagnification(point,!reflow,true);
        if(reflow)ApplyMagnifier(0,false);
        return true;
    }
    internal static Border CreateDockSeparator(IMayDockSurfaceSettings settings,bool horizontal,double iconSize,MayDockDividerKind? kind=null)
    {
        var ink=MayFinderAppearance.Muted.CloneCurrentValue();ink.Opacity=Accessibility.HighContrast?1:kind==null?.4:.65;ink.Freeze();
        double length=kind switch{MayDockDividerKind.SmallSpace=>settings.MayDockSeparatorSize,MayDockDividerKind.LargeSpace=>settings.MayDockSeparatorSize*2,_=>1.5};
        bool line=kind is null or MayDockDividerKind.Line;
        double depth=line?iconSize*.66:1,margin=line?6:0;
        // The line fades out at both ends (approved mockup dk-group).
        Brush fill=Brushes.Transparent;
        if(line&&Accessibility.HighContrast)fill=ink;
        else if(line)
        {
            var strong=MayFinderAppearance.Ink is SolidColorBrush solid?solid.Color:Colors.White;strong.A=0x73;var none=strong;none.A=0;
            var fade=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=horizontal?new(0,1):new(1,0)};
            foreach(var (color,at) in new[]{(none,0d),(strong,.25),(strong,.75),(none,1d)})fade.GradientStops.Add(new(color,at));
            fade.Freeze();fill=fade;
        }
        return new Border{Width=horizontal?length:depth,Height=horizontal?depth:length,
            Margin=horizontal?new Thickness(margin,0,margin,0):new Thickness(0,margin,0,margin),
            Background=fill,
            VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,IsHitTestVisible=false};
    }

    private static bool SameTile(DockEntry a,DockEntry b)=>a.Pinned==b.Pinned&&a.Shortcut.Name==b.Shortcut.Name&&a.Shortcut.Target==b.Shortcut.Target&&a.Shortcut.AppId==b.Shortcut.AppId;
    private bool CanReflow()=>!DesiredPixels.IsEmpty&&Scale>0&&restLength+2*reserve<=(horizontal?DesiredPixels.Width:DesiredPixels.Height)/Scale+1;
    private double RestAxis(double center)
    {
        double start=horizontal?DesiredPixels.X:DesiredPixels.Y,length=horizontal?DesiredPixels.Width:DesiredPixels.Height;
        return start+(length-restLength*Scale)/2+center*Scale;
    }
    private void PlaceLayout()
    {
        var s=SurfaceSettings;
        restLength=0;restCross=0;double inner=0,outer=0;
        foreach(FrameworkElement child in line.Children)
        {
            var margin=child.Margin;
            double length=horizontal?child.Width+margin.Left+margin.Right:child.Height+margin.Top+margin.Bottom;
            var item=motionItems.First(x=>ReferenceEquals(x.Element,child));item.Center=restLength+length/2;item.Length=length;restLength+=length;
            var air=item.CrossRoom(horizontal);inner=Math.Max(inner,air.Inner);outer=Math.Max(outer,air.Outer);
        }
        restCross=inner+outer;
        // Every icon centre lies on one line, whatever stands below or above the icon.
        foreach(var item in motionItems)
        {
            var child=item.Element;var margin=child.Margin;double lift=outer-item.CrossRoom(horizontal).Outer;
            child.Margin=s.MayDockEdge switch{"Top"=>new(margin.Left,lift,margin.Right,0),"Left"=>new(lift,margin.Top,0,margin.Bottom),
                "Right"=>new(0,margin.Top,lift,margin.Bottom),_=>new(margin.Left,0,margin.Right,lift)};
            if(horizontal)child.VerticalAlignment=s.MayDockEdge=="Top"?VerticalAlignment.Top:VerticalAlignment.Bottom;
            else child.HorizontalAlignment=s.MayDockEdge=="Left"?HorizontalAlignment.Left:HorizontalAlignment.Right;
        }
        double maximum=Magnification;
        // A stable, invisible reserve accommodates the neighboring icons'
        // displacement. The resting native input contour excludes this area.
        reserve=8+Math.Ceiling(iconSize*maximum*2.2);
        restLength=Math.Max(64,restLength);restCross=Math.Max(24,restCross);
        double maximumLength=AvailableLength(s.MayDockMonitor,horizontal,s.MayDockRespectTaskbar)*s.MayDockZonePercent/100d;
        double longSize=Math.Min(restLength+2*reserve,maximumLength);
        double cross=restCross+HopRoom+Math.Ceiling(iconSize*maximum)+4;
        line.Margin=horizontal?new(reserve,s.MayDockEdge=="Top"?4:0,reserve,s.MayDockEdge=="Bottom"?4:0):new(s.MayDockEdge=="Left"?4:0,reserve,s.MayDockEdge=="Right"?4:0,reserve);
        scroll.Margin=new(0);
        railWidth=Math.Max(1,Math.Min(restLength+8,longSize));
        railCross=DockMaterial.RailDepth(restCross);
        foreach(var element in new FrameworkElement[]{rail,railHost})
        {
            double depth=railCross;
            element.Width=horizontal?railWidth:depth;element.Height=horizontal?depth:railWidth;
            element.HorizontalAlignment=horizontal?HorizontalAlignment.Center:s.MayDockEdge=="Left"?HorizontalAlignment.Left:HorizontalAlignment.Right;
            element.VerticalAlignment=horizontal?s.MayDockEdge=="Top"?VerticalAlignment.Top:VerticalAlignment.Bottom:VerticalAlignment.Center;
            element.Margin=horizontal?new(0,s.MayDockEdge=="Top"?1:0,0,s.MayDockEdge=="Bottom"?1:0):new(s.MayDockEdge=="Left"?1:0,0,s.MayDockEdge=="Right"?1:0,0);
        }
        Layout(s.MayDockMonitor,s.MayDockEdge,horizontal?longSize:cross,horizontal?cross:longSize,s.MayDockRespectTaskbar,s.MayDockOffsetX,s.MayDockOffsetY);
        UpdateSegmentedRail();
        MayFinderGlass.QueueShape(this);
    }
    private double Magnification=>SurfaceSettings.MayDockMagnify&&Motion.Enabled&&!Motion.SimplifyEffects?SurfaceSettings.MayDockMagnification/100d:0;
    private double IdleOpacity=>Accessibility.HighContrast?1:SurfaceSettings.MayDockIdleOpacity/100d;
    protected override Geometry SurfaceContour()
    {
        double width=ActualWidth>0?ActualWidth:Width,height=ActualHeight>0?ActualHeight:Height;
        if(!double.IsFinite(width)||!double.IsFinite(height))return Geometry.Empty;
        double longSize=horizontal?width:height,cross=horizontal?height:width;
        double axis=expanded?longSize:Math.Min(longSize,restLength+12),depth=expanded?cross:Math.Min(cross,restCross+7);
        double start=(longSize-axis)/2,edge=SurfaceSettings.MayDockEdge is "Bottom" or "Right"?cross-depth:0;
        var bounds=horizontal?new Rect(start,edge,axis,depth):new Rect(edge,start,depth,axis);
        var key=(bounds,Math.Min(12,depth/4));
        if(contourKey!=key)
        {
            contourKey=key;
            contour=new RectangleGeometry(bounds,key.Item2,key.Item2);
            contour.Freeze();
        }
        return contour;
    }
    private void RefreshRailBackdrop()
    {
        if(rail.Opacity<=0||rail.ActualWidth<=0||rail.ActualHeight<=0||rail.Data is not {} data)
        {
            railBackdropKey=null;MayFinderGlass.SetMaterialContour(this,Geometry.Empty);return;
        }
        // The input surface also contains free space for enlarged icons. Only
        // the actual rail, including its dividers, has glass.
        var origin=rail.TranslatePoint(new Point(),this);
        var matrix=new Matrix(railScale.ScaleX,0,0,railScale.ScaleY,origin.X,origin.Y);
        var key=(data,matrix);
        if(railBackdropKey==key)return;
        railBackdropKey=key;
        var geometry=data.Clone();
        var transform=geometry.Transform?.Value??Matrix.Identity;transform.Append(matrix);
        geometry.Transform=new MatrixTransform(transform);geometry.Freeze();
        MayFinderGlass.SetMaterialContour(this,geometry);
    }
    private static string ItemId(DockEntry entry)=>DockPinPolicy.Valid(entry.Shortcut)?DockPinPolicy.Identity(entry.Shortcut):entry.Id;
    private string ItemName(string id,string fallback)=>DockPersonalization.Name(SurfaceSettings,id,Localization.Text(fallback));
    // On tiles the MayBi buttons are as large as the apps; plain artwork stays a little smaller.
    internal static double UtilitySize(IMayDockSurfaceSettings s)=>s.MayDockIconSize*(s.MayDockIconStyle=="Original"?.82:1)*s.MayDockUtilitySizePercent/100d;
    internal void MarkFind(bool open)
    {
        const string id=DockLayoutPolicy.Search;
        if(DockPersonalization.Icon(SurfaceSettings,id)!=null||!utilityItems.TryGetValue(id,out var button)||!idleArtwork.TryGetValue(button,out var icon))return;
        DockIconVisual.SetUtility(icon,open?DockUtilityArtwork.OpenSearch:id,UtilitySize(SurfaceSettings),DockIconVisual.Tiled(SurfaceSettings.MayDockIconStyle!="Original",DockAppearancePolicy.Get(SurfaceSettings,id)));
    }
    private FrameworkElement Utility(string id,string glyph,string caption,Action clicked)
    {
        bool rounded=SurfaceSettings.MayDockIconStyle!="Original";double size=UtilitySize(SurfaceSettings);
        var button=CreateButton(ItemName(id,caption),size+5,size+6);
        string shape=SurfaceSettings.MayDockIconStyle;var icon=DockIconVisual.Create(size,shape,glyph,MayFinderAppearance.Ink);bool tiled=DockIconVisual.Tiled(rounded,DockAppearancePolicy.Get(SurfaceSettings,id));
        DockIconVisual.SetUtility(icon,DockUtilityArtwork.Face(id,app.Settings),size,tiled);
        button.Tag=id;
        idleArtwork[button]=icon;var iconHost=new Grid{Width=size,Height=size};iconHost.Children.Add(icon);button.Content=iconHost;DockAppearancePolicy.ApplyArtwork(icon,DockAppearancePolicy.Get(SurfaceSettings,id),horizontal);bool suppressed=false;
        button.Click+=(_,_)=>{if(!suppressed)clicked();suppressed=false;};SetTooltip(button,ItemName(id,caption));RegisterMotion(button,iconHost,size);
        WireDrag(button,id,icon,()=>suppressed=true,()=>suppressed=false);
        button.PreviewMouseRightButtonUp+=(_,e)=>{UtilityMenu(button,id,caption,clicked);e.Handled=true;};
        bool artworkReady=false,artworkPending=false;
        button.Loaded+=async(_,_)=>{if(artworkReady||artworkPending)return;artworkPending=true;try{if(DockPersonalization.Icon(SurfaceSettings,id) is {} custom&&await DockFiles.Icon(custom,256) is {} image&&button.IsLoaded){DockIconVisual.SetImage(icon,image,size,shape,false,SurfaceSettings.MayDockIconColor,DockIconVisual.TintAccent(app.Settings),tile:tiled);DockAppearancePolicy.ApplyArtwork(icon,DockAppearancePolicy.Get(SurfaceSettings,id),horizontal);DockIconVisual.SetIdle(icon,iconsIdle,0);artworkReady=true;}}catch{}finally{artworkPending=false;}};
        return button;
    }
    private static string GroupSignature(MayDockAppGroup group)=>group.Name+"#"+group.Kind+"#"+string.Join(";",group.Items.Select(a=>DockPinPolicy.Identity(a)+"#"+a.Name));
    internal static TextBlock DockLabel(Button button,string caption,double width,double fontSize,string mode,bool previewHover=false)
    {
        var label=UI.Text(caption,fontSize,MayFinderAppearance.Ink);
        label.Width=width;label.TextAlignment=TextAlignment.Center;label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;
        if(mode=="Hover"&&!previewHover)
        {
            // Reserve the same slot while hidden so hovering never shifts neighbouring tiles.
            label.Visibility=Visibility.Hidden;
            button.MouseEnter+=(_,_)=>label.Visibility=Visibility.Visible;
            button.MouseLeave+=(_,_)=>label.Visibility=Visibility.Hidden;
        }
        return label;
    }
    private FrameworkElement GroupTile(MayDockAppGroup group)
    {
        double size=iconSize*SurfaceSettings.MayDockPinnedSizePercent/100d;
        string id=DockAppGroupPolicy.Identity(group),caption=DockPersonalization.Name(SurfaceSettings,id,group.Name);
        var button=CreateButton(caption,DockTileAir.Width(SurfaceSettings,size),DockTileAir.Height(SurfaceSettings,size));button.Tag=GroupSignature(group);
        var frame=DockAppGroupArtwork.Create(app,group,size,SurfaceSettings);DockIconVisual.ApplyShape(frame,size,SurfaceSettings.MayDockIconStyle);var groupHost=new Grid{Width=size,Height=size};groupHost.Children.Add(frame);idleArtwork[button]=frame;DockAppearancePolicy.ApplyArtwork(frame,DockAppearancePolicy.Get(SurfaceSettings,id),horizontal);
        button.Content=DockTileAir.Group(SurfaceSettings,groupHost,size,caption,button);bool suppressed=false;
        button.Click+=(_,_)=>{if(!suppressed){if(group.Kind==MayDockAppGroupKind.Folder)OpenFolderCard(button,id);else coordinator.OpenAppGroup(this,id);}suppressed=false;};
        button.PreviewMouseRightButtonUp+=(_,e)=>{GroupMenu(button,group);e.Handled=true;};
        SetAppGroupTooltip(button,group,caption);
        RegisterMotion(button,groupHost,size);motionItems[^1].SetCrossRoom(DockTileAir.Room(SurfaceSettings));WireDrag(button,id,frame,()=>suppressed=true,()=>suppressed=false);return button;
    }
    private MenuItem AddToGroupMenu(Shortcut item)
    {
        var groups=new MenuItem{Header=Localization.Text("Add to app folder or launch set")};
        foreach(var group in app.Settings.MayDockAppGroups)
        {
            string id=DockAppGroupPolicy.Identity(group);var option=new MenuItem{Header=DockPersonalization.Name(SurfaceSettings,id,group.Name),IsEnabled=!group.Items.Any(a=>DockPinPolicy.Identity(a).Equals(DockPinPolicy.Identity(item),StringComparison.OrdinalIgnoreCase))&&group.Items.Count<DockAppGroupPolicy.MaxItems};
            option.Click+=(_,_)=>coordinator.AddToAppGroup(id,item);groups.Items.Add(option);
        }
        if(groups.Items.Count>0)groups.Items.Add(new Separator());
        groups.Items.Add(Menu("New application folder",()=>coordinator.EditAppGroup(this,MayDockAppGroupKind.Folder,seed:item)));
        groups.Items.Add(Menu("New launch set",()=>coordinator.EditAppGroup(this,MayDockAppGroupKind.LaunchSet,seed:item)));return groups;
    }
    private Button CreateButton(string caption,double width,double height,Func<DockWindowIdentity,bool>? keepForeground=null)
    {
        var button=CreateTileButton(caption,width,height,horizontal,SurfaceSettings.MayDockSpacing,keepForeground,
            keepForeground==null?null:BeginTilePress);
        button.ToolTipOpening+=(_,_)=>PlaceTooltip(button);WireName(button);
        // The dock plays its own launch and switch sounds from Activate, so the tile's click stays silent.
        UiSounds.SetSilent(button,true);
        return button;
    }
    internal static Button CreateTileButton(string caption,double width,double height,bool horizontal,double spacing,
        Func<DockWindowIdentity,bool>? keepForeground=null,Func<Button,DockWindowPress>? beginPress=null)
    {
        var button=new DockTileButton(keepForeground,beginPress){Width=width,Height=height,Padding=new(0),Margin=horizontal?new(spacing/2d,0,spacing/2d,0):new(0,spacing/2d,0,spacing/2d),
            Background=Brushes.Transparent,BorderThickness=new(0),Foreground=MayFinderAppearance.Ink,HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,Focusable=true,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Cursor=Cursors.Hand};
        var frame=new FrameworkElementFactory(typeof(Border));frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(12));frame.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);frame.AppendChild(presenter);
        var template=new ControlTemplate(typeof(Button)){VisualTree=frame};
        var focus=new Trigger{Property=IsKeyboardFocusedProperty,Value=true};focus.Setters.Add(new Setter(BackgroundProperty,MayFinderAppearance.Tile));template.Triggers.Add(focus);button.Template=template;
        UI.Named(button,caption);return button;
    }
    internal bool CaptureMouseActivation(IntPtr handle,IntPtr messageInfo)
    {
        pendingMouseActivation=null;
        if(((messageInfo.ToInt64()>>16)&0xffff) is not (0x201 or 0x203)||!Native.GetCursorPos(out var pointer))return false;

        var hit=InputHitTest(PointFromScreen(new Point(pointer.X,pointer.Y))) as DependencyObject;
        for(var visual=hit as Visual;visual!=null;visual=VisualTreeHelper.GetParent(visual) as Visual)
        {
            if(visual is not DockTileButton button)continue;
            var foreground=Native.GetForegroundWindow();
            var live=DockWindowCatalog.Identity(foreground);
            var observed=foreground==IntPtr.Zero?coordinator.ObservedForegroundForDockPress():default;
            var target=MouseActivationTarget(live,observed,button.KeepsForeground);
            StageClickTrace.Press("dock-mouse-activate",handle,target,live,observed);
            if(target.Handle==IntPtr.Zero)return false;
            pendingMouseActivation=(button,target,Environment.TickCount64);
            return true;
        }
        return false;
    }
    internal static DockWindowIdentity MouseActivationTarget(DockWindowIdentity live,DockWindowIdentity observed,
        Func<DockWindowIdentity,bool> matchesTarget)
    {
        var candidate=live.Handle==IntPtr.Zero?observed:live;
        return matchesTarget(candidate)?candidate:default;
    }
    private DockWindowPress BeginTilePress(Button button)
    {
        var handle=new System.Windows.Interop.WindowInteropHelper(this).Handle;
        var before=pendingMouseActivation is {} sample&&ReferenceEquals(sample.Tile,button)&&Environment.TickCount64-sample.Time<=250
            ?sample.Foreground:default;
        pendingMouseActivation=null;
        var live=DockWindowCatalog.Identity(Native.GetForegroundWindow());
        var press=DockWindowPress.Capture(handle,live,before);
        StageClickTrace.Press("dock-down",handle,default,live,press.Foreground);
        return press;
    }
    private sealed class DockTileButton(Func<DockWindowIdentity,bool>? keepForeground,Func<Button,DockWindowPress>? beginPress):Button
    {
        private bool preventMouseFocus;
        private DockWindowPress? heldPress;
        // A pressed icon sinks a little and comes back.
        protected override void OnIsPressedChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnIsPressedChanged(e);
            if(VisualTreeHelper.GetChildrenCount(this)==0||VisualTreeHelper.GetChild(this,0) is not FrameworkElement body)return;
            if(body.RenderTransform is not ScaleTransform press||press.IsFrozen){body.RenderTransformOrigin=new(.5,.5);body.RenderTransform=press=new ScaleTransform(1,1);}
            int duration=!Motion.Enabled||Motion.SimplifyEffects?0:IsPressed?70:140;double value=IsPressed&&Motion.Enabled?.95:1;
            foreach(var axis in new[]{ScaleTransform.ScaleXProperty,ScaleTransform.ScaleYProperty})
                press.BeginAnimation(axis,new DoubleAnimation(value,TimeSpan.FromMilliseconds(duration)));
        }
        internal DockWindowPress? ClickPress {get;private set;}
        internal bool KeepsForeground(DockWindowIdentity foreground)=>IsEnabled&&keepForeground?.Invoke(foreground)==true;

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            heldPress=beginPress?.Invoke(this);
            preventMouseFocus=heldPress is {} press&&KeepsForeground(press.Foreground);
            try{base.OnMouseLeftButtonDown(e);}
            finally{preventMouseFocus=false;}
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            ClickPress=heldPress;heldPress=null;
            try{base.OnMouseLeftButtonUp(e);}
            finally{ClickPress=null;}
        }
        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            heldPress=null;
            base.OnLostMouseCapture(e);
        }
        protected override void OnPreviewGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
        {
            base.OnPreviewGotKeyboardFocus(e);
            // Preserve ButtonBase capture and click handling. Veto only the
            // keyboard focus that ButtonBase requests as part of mouse-down.
            if(preventMouseFocus)e.Handled=true;
        }
    }
    private void PlaceTooltip(Button button)
    {
        const double clearance=4;
        var origin=button.TranslatePoint(new Point(),surface);
        // The tile's layout slot stays at rest while its artwork expands.
        // Anchor along that tile, but clear the whole reserved dock depth.
        var anchor=horizontal
            ?new Rect(0,-origin.Y-clearance,button.ActualWidth,surface.ActualHeight+2*clearance)
            :new Rect(-origin.X-clearance,0,surface.ActualWidth+2*clearance,button.ActualHeight);
        ToolTipService.SetPlacementRectangle(button,anchor);
    }
    private void SetTooltip(Button button,string text)
    {
        names.AddOrUpdate(button,text);
        if(ReferenceEquals(namedButton,button)&&nameCapsule?.Shown==true&&nameCapsule.Text!=text)PresentName(button);
    }
    // The icons in their order, for the quick setup: it moves pictures of them from the taskbar of Windows to here.
    internal IEnumerable<(string Key,string Name,FrameworkElement Icon)> SetupIcons()=>motionItems.Where(item=>item.Size>0&&item.Element.IsVisible)
        .Select(item=>(item.Element.Tag as string??"",System.Windows.Automation.AutomationProperties.GetName(item.Element),item.Element));
    // The quick setup shows the magnifier once: it runs along the icons as if the pointer did, unless the pointer is already there.
    private Stopwatch? sweep;
    internal void SetupSweep()
    {
        if(sweep!=null||!IsVisible||IsMouseOver||Dragging||dragOver||!Motion.Enabled||Motion.SimplifyEffects)return;
        sweep=Stopwatch.StartNew();CompositionTarget.Rendering+=Step;
        void Step(object? sender,EventArgs e)
        {
            double at=sweep.Elapsed.TotalSeconds/1.25;
            if(at<1&&IsVisible&&!IsMouseOver&&!Dragging){double way=(horizontal?line.ActualWidth:line.ActualHeight)*at;UpdateMagnification(horizontal?new Point(way,0):new Point(0,way));return;}
            CompositionTarget.Rendering-=Step;sweep=null;
            if(!IsMouseOver&&!Dragging&&!dragOver)UpdateMagnification(null);
        }
    }
    private void RegisterMotion(FrameworkElement element,FrameworkElement? icon,double size)
    {
        var item=new DockMotionItem(element,icon,size,SurfaceSettings.MayDockEdge);motionItems.Add(item);
    }
    private void UpdateMagnification(Point? point,bool immediate=false,bool invalidate=false)
    {
        bool hot=point.HasValue||dragOver||Dragging,canExpand=point.HasValue&&(!Dragging&&!dragOver||externalHover);
        if(!immediate&&!invalidate&&point==magnifierPointer&&hot==magnifierHot&&canExpand==magnifierCanExpand)return;
        magnifierPointer=point;magnifierHot=hot;magnifierCanExpand=canExpand;magnifierTargetsDirty=true;
        int duration=immediate||!Motion.Enabled||Motion.SimplifyEffects?0:SurfaceSettings.MayDockHoverAnimationMs;
        bool idle=!hot&&SurfaceSettings.MayDockIdleMonochrome&&!Accessibility.HighContrast;
        if(iconsIdle!=idle||immediate){iconsIdle=idle;foreach(var art in idleArtwork.Values)DockIconVisual.SetIdle(art,idle,duration);}
        if(hot&&!expanded){expanded=true;MayFinderGlass.QueueShape(this);}
        if(duration==0)
        {
            StopMagnifier();
            ApplyMagnifier(1,true);
            return;
        }
        // Pointer updates are often much faster than the monitor's refresh
        // rate. Store just the most recent target. One frame updates all
        // scales and derives neighboring offsets from those actual scales.
        if(magnifierSubscribed)return;
        if(!refreshMonitor.Equals(Monitor,StringComparison.OrdinalIgnoreCase))
        {
            refreshMonitor=Monitor;var display=System.Windows.Forms.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName.Equals(Monitor,StringComparison.OrdinalIgnoreCase));
            displayRefresh=display==null?60:(int)Native.RefreshRate(display);
        }
        magnifierFrameLimit=DockDragGeometry.FrameRate(app.Settings.Performance,displayRefresh,System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus==System.Windows.Forms.PowerLineStatus.Offline,app.Usage.cpu);
        magnifierTick=Stopwatch.GetTimestamp();magnifierSubscribed=true;
        CompositionTarget.Rendering+=MagnifierFrame;
    }
    private void StopMagnifier()
    {
        if(!magnifierSubscribed)return;
        magnifierSubscribed=false;CompositionTarget.Rendering-=MagnifierFrame;
    }
    private void MagnifierFrame(object? sender,EventArgs e)
    {
        var now=Stopwatch.GetTimestamp();
        double elapsed=Stopwatch.GetElapsedTime(magnifierTick,now).TotalSeconds;
        if(!IsVisible||!Motion.Enabled||Motion.SimplifyEffects){ApplyMagnifier(1,true);StopMagnifier();return;}
        // Respect the user's configured frame limit and avoid duplicate render
        // callbacks for the same composition frame.
        if(elapsed<.85/Math.Clamp(magnifierFrameLimit,30,240))return;
        magnifierTick=now;
        double blend=DockMotionMath.Blend(elapsed,SurfaceSettings.MayDockHoverAnimationMs);
        if(ApplyMagnifier(blend,false))StopMagnifier();
    }
    private bool ApplyMagnifier(double blend,bool immediate)
    {
        var point=magnifierPointer;bool hot=point.HasValue||dragOver||Dragging;
        double sum=0,targetOpacity=hot?1:IdleOpacity;
        bool settled=true;
        if(magnifierTargetsDirty||immediate)
        {
            magnifierTargetsDirty=false;
            double maximum=magnifierCanExpand?Magnification:0;
            double cursor=point.HasValue?(horizontal?point.Value.X:point.Value.Y):0,spread=Math.Max(12,iconSize*SurfaceSettings.MayDockWaveWidth/100d);
            foreach(var item in motionItems)
            {
                item.TargetScale=item.Size>0?DockMotionMath.TargetScale(cursor,item.Center,spread,maximum):1;
                // Order depends on the pointer target, not each intermediate
                // animated size. This avoids repeatedly invalidating z-order
                // while the pointer sits still and the scales settle.
                int z=(int)Math.Round((item.TargetScale-1)*100);
                if(Panel.GetZIndex(item.Element)!=z)Panel.SetZIndex(item.Element,z);
            }
        }
        // Icons step aside for a dragged one a little slower than they grow.
        double reflowBlend=(Dragging||dragOver)&&blend<1?1-Math.Pow(1-blend,Math.Min(1,SurfaceSettings.MayDockHoverAnimationMs/ReflowMs)):blend;
        foreach(var item in motionItems)
        {
            double wanted=ReferenceEquals(item,dragItem)?0:targetOpacity;
            item.FrameScale=DockMotionMath.Sample(item.CurrentScale,item.TargetScale,blend,.001);
            item.FrameOpacity=DockMotionMath.Sample(item.Element.Opacity,wanted,blend,.003);
            item.ReflowOffset=DockMotionMath.Sample(item.ReflowOffset,item.TargetReflow,reflowBlend,.25);
            settled&=item.FrameScale==item.TargetScale&&item.FrameOpacity==wanted&&item.ReflowOffset==item.TargetReflow;
            sum+=item.Size*(item.FrameScale-1);
        }
        double accumulated=-sum/2;
        foreach(var item in motionItems)
        {
            double growth=item.Size*(item.FrameScale-1),shift=accumulated+growth/2;accumulated+=growth;
            item.SetFrame(shift+item.ReflowOffset,horizontal);
        }
        double railOpacity=hot||Accessibility.HighContrast?1:SurfaceSettings.MayDockIdleRail||motionItems.Count==0 ? .52 : 0;
        double available=horizontal?Width:Height;
        // The panel grows with the gap for a new icon, so the outer icons stay on it.
        double parted=motionItems.Count==0?0:Math.Max(0,motionItems[^1].ReflowOffset-motionItems[0].ReflowOffset);
        double stretch=railWidth>0?Math.Max(1,Math.Min(railWidth+sum+parted,available)/railWidth):1;
        double railX=horizontal?stretch:1,railY=horizontal?1:stretch;
        if(railScale.ScaleX!=railX)railScale.ScaleX=railX;if(railScale.ScaleY!=railY)railScale.ScaleY=railY;
        double opacity=DockMotionMath.Sample(rail.Opacity,railOpacity,blend,.003);
        if(rail.Opacity!=opacity){rail.Opacity=railHost.Opacity=opacity;MayFinderGlass.Opacity(this,opacity);}
        RefreshRailBackdrop();
        settled&=railHost.Opacity==railOpacity;
        nameCapsule?.Nudge();
        // Keep hit testing expanded until the icons have actually contracted.
        if(!hot&&(settled||immediate)&&expanded){expanded=false;MayFinderGlass.QueueShape(this);}
        return settled;
    }
    private void Activate(DockTile tile,bool middle=false)
    {
        var entry=tile.Entry;
        var click=DockTileClicks.Read(Keyboard.Modifiers,middle,entry.Windows.Length,DockPinPolicy.Valid(entry.Shortcut));
        if(click is DockTileClick.NewWindow or DockTileClick.Administrator)
        {
            UiSounds.Current?.Play(UiSoundEvents.DockLaunch);ClosePreview();tile.Hop();
            if(click==DockTileClick.Administrator)coordinator.OpenAsAdministrator(entry.Shortcut);else OpenAnother(entry);
            return;
        }
        if(middle)return;
        if(click==DockTileClick.NextWindow)
        {
            UiSounds.Current?.Play(UiSoundEvents.DockSwitch);ClosePreview();
            coordinator.SelectWindow(DockTileClicks.Next(entry.Windows,(tile.Root as DockTileButton)?.ClickPress?.Foreground.Handle??IntPtr.Zero),genie:GenieAnchor(tile.Root));
            return;
        }
        bool launch=entry.Windows.Length==0&&!(SurfaceSettings.MayDockFolderStacks&&DockPinPolicy.IsFolder(entry.Shortcut));
        UiSounds.Current?.Play(launch?UiSoundEvents.DockLaunch:UiSoundEvents.DockSwitch);
        if(entry.Windows.Length==0)
        {
            ClosePreview();
            if(SurfaceSettings.MayDockFolderStacks&&DockPinPolicy.IsFolder(entry.Shortcut))FolderMenu(tile.Root,entry.Shortcut);
            else{tile.Hop();coordinator.Open(entry.Shortcut);}
        }
        else if(entry.Windows.Length==1)
        {
            var window=entry.Windows[0];
            bool toggle=SurfaceSettings.MayDockClickMinimize;
            var press=toggle?(tile.Root as DockTileButton)?.ClickPress:null;
            bool activeAtPress=toggle&&press is {} down&&down.Foreground.Matches(window)&&!window.Minimized;
            ClosePreview();
            coordinator.SelectWindow(window,toggle,press,minimizeOnly:activeAtPress,genie:GenieAnchor(tile.Root));
        }
        else OpenPreview(tile,true);
    }
    private DockGenieAnchor? GenieAnchor(FrameworkElement icon)
    {
        if(!coordinator.Settings.MayDockGenieAnimationEnabled||!icon.IsLoaded||icon.ActualWidth<1||icon.ActualHeight<1)return null;
        try
        {
            var rect=new Rect(icon.PointToScreen(new Point()),icon.PointToScreen(new Point(icon.ActualWidth,icon.ActualHeight)));
            return new DockGenieAnchor(rect,ScreenPixels,Monitor,SurfaceSettings.MayDockEdge);
        }
        catch(InvalidOperationException){return null;}
    }
    private void SchedulePreview(DockTile tile)
    {
        hovered=tile;previewLeave.Stop();
        if(windowPreview?.IsVisible==true&&ReferenceEquals(previewTile,tile))return;
        previewDelay.Stop();if(!(SurfaceSettings.MayDockHoverPreviews&&tile.Entry.Windows.Length>0||SurfaceSettings.MayDockFolderHoverPreview&&DockPinPolicy.IsFolder(tile.Entry.Shortcut))){if(windowPreview?.IsVisible==true)previewLeave.Start();return;}
        previewDelay.Interval=TimeSpan.FromMilliseconds(SurfaceSettings.MayDockPreviewDelayMs);previewDelay.Start();
    }
    private void LeavePreview(DockTile tile)
    {
        if(ReferenceEquals(hovered,tile)){hovered=null;previewDelay.Stop();}
        if(windowPreview?.IsVisible==true)SchedulePreviewClose();
    }
    private void SchedulePreviewClose(){previewLeave.Stop();previewLeave.Start();}
    private void OpenPreview(DockTile tile,bool manual)
    {
        if(!IsVisible||tile.Entry.Windows.Length==0||coordinator.Fixture)return;
        if(openMenu!=null)openMenu.IsOpen=false;
        HideName(false);previewDelay.Stop();previewLeave.Stop();previewTile=tile;manualPreview=manual;MenuOpen=true;
        if(windowPreview==null){windowPreview=new(coordinator,ClosePreview,window=>coordinator.SelectWindow(window,genie:previewTile is {} origin?GenieAnchor(origin.Root):null));windowPreview.Entered+=()=>previewLeave.Stop();windowPreview.Exited+=SchedulePreviewClose;}
        PresentPreview(tile);
    }
    private void PresentPreview(DockTile tile)
    {
        if(windowPreview==null||!tile.Root.IsLoaded)return;
        try
        {
            var a=tile.Root.PointToScreen(new(0,0));var b=tile.Root.PointToScreen(new(tile.Root.ActualWidth,tile.Root.ActualHeight));
            windowPreview.Present(tile.Entry,ScreenPixels,DesiredPixels,new Rect(a,b),SurfaceSettings.MayDockEdge,Scale);
        }
        catch(InvalidOperationException){ClosePreview();}
    }
    private void ClosePreview()
    {
        previewDelay.Stop();previewLeave.Stop();windowPreview?.Conceal();previewTile=null;manualPreview=false;if(openMenu?.IsOpen!=true)MenuOpen=false;
    }
    private async void FolderMenu(FrameworkElement anchor,Shortcut shortcut,bool preview=false)
    {
        var menu=MayDockMenuLook.Menu();
        menu.Items.Add(MayDockMenuLook.Row("menu-folder",Localization.Text("Open folder"),()=>coordinator.Open(shortcut),"MenuAccent"));
        menu.Items.Add(MayDockMenuLook.Line());
        var hint=MayDockMenuLook.Caption(Localization.Text("Loading folder…"));menu.Items.Add(hint);PresentMenu(anchor,menu);
        try
        {
            var paths=await DockFiles.Folder(shortcut.Target);
            if(!menu.IsOpen)return;menu.Items.Remove(hint);
            if(paths.Length==0)menu.Items.Add(MayDockMenuLook.Caption(Localization.Text("This folder is empty.")));
            // Asked away from the interface: a slow disk must not hold the open menu.
            var folders=await System.Threading.Tasks.Task.Run(()=>paths.Where(Directory.Exists).ToHashSet());
            if(!menu.IsOpen)return;
            foreach(var item in paths)
            {
                string path=item;var name=Path.GetFileName(path);
                var row=MayDockMenuLook.Row(folders.Contains(path)?"menu-folder":"menu-doc",name,()=>coordinator.Open(new(){Name=name,Target=path}));
                row.ToolTip=name;menu.Items.Add(row);
            }
        }
        catch{if(menu.IsOpen)hint.Header=Localization.Text("Folder could not be read.");}
    }
    private MenuItem Menu(string caption,Action action)
    {var menu=new MenuItem{Header=Localization.Text(caption)};menu.Click+=(_,_)=>action();return menu;}
    private MenuItem PositionMenu(string id)
    {
        int index=Array.FindIndex(visibleOrder,x=>x.Equals(id,StringComparison.OrdinalIgnoreCase));
        var position=new MenuItem{Header=Localization.Text("Position"),IsEnabled=index>=0};
        bool Running(string item)=>entries.Any(e=>!e.Pinned&&ItemId(e).Equals(item,StringComparison.OrdinalIgnoreCase));
        bool SameGroup(string item)=>!SurfaceSettings.MayDockSeparateRunning||Running(item)==Running(id);
        var earlier=Menu("Move earlier",()=>{SurfaceSettings.MayDockItemOrder=DockLayoutPolicy.Move(SurfaceSettings.MayDockItemOrder,visibleOrder,id,index-1);app.ChangeSettings();});earlier.IsEnabled=index>0&&SameGroup(visibleOrder[index-1]);
        var later=Menu("Move later",()=>{SurfaceSettings.MayDockItemOrder=DockLayoutPolicy.Move(SurfaceSettings.MayDockItemOrder,visibleOrder,id,index+2);app.ChangeSettings();});later.IsEnabled=index>=0&&index<visibleOrder.Length-1&&SameGroup(visibleOrder[index+1]);
        position.Items.Add(earlier);position.Items.Add(later);position.Items.Add(DockSelectedCustomizationUi.DividerMenu(app,SurfaceSettings,id));return position;
    }
    private string DockItemCaption(string id)
    {
        if(entries.FirstOrDefault(e=>ItemId(e).Equals(id,StringComparison.OrdinalIgnoreCase)) is {} entry)return ItemName(id,entry.Shortcut.Name);
        if(app.Settings.MayDockAppGroups.FirstOrDefault(g=>DockAppGroupPolicy.Identity(g).Equals(id,StringComparison.OrdinalIgnoreCase)) is {} group)return ItemName(id,group.Name);
        string fallback=id switch{"utility:start"=>"MayBi Start",DockLayoutPolicy.Search=>"Search","utility:library"=>"Application library","utility:add"=>"Add item to MayDock","utility:recycle"=>"Recycle bin","utility:settings"=>"MayDock settings",_=>id};
        return ItemName(id,fallback);
    }
    private void PresentMenu(FrameworkElement anchor,ContextMenu menu)
    {
        if(menu.CustomPopupPlacementCallback==null)
        {
            // Dock menus keep transparent room for their shadow; place the
            // visible surface where the plain menu used to be.
            if(ContextMenuMaterial.GetDock(menu)){string edge=SurfaceSettings.MayDockEdge;var dpi=VisualTreeHelper.GetDpi(anchor);menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Custom;menu.CustomPopupPlacementCallback=(popup,target,_)=>MayDockMenuLook.Place(popup,target,edge,dpi);}
            else menu.Placement=DockPlacement.InwardPopup(SurfaceSettings.MayDockEdge);
        }
        HideName(false);CloseFolderTooltips();ClosePreview();openMenu=menu;menu.Closed+=(_,_)=>{if(ReferenceEquals(openMenu,menu))openMenu=null;};ShowMenu(anchor,menu);}
    private bool InsideSurface(Point point)=>point.X>=0&&point.Y>=0&&point.X<=surface.ActualWidth&&point.Y<=surface.ActualHeight;
    private int DropSlot(Point point,out double mark)
    {
        double axis=horizontal?point.X:point.Y;
        var slots=motionItems.Where(x=>x.Size>0).ToArray();
        // The gap that opens for the item is left out, or the drop place would chase itself.
        double Center(DockMotionItem item)=>item.Center+(externalHover?item.CurrentOffset(horizontal)-item.ReflowOffset:0);
        double Length(DockMotionItem item)=>item.Length+(externalHover?item.Size*(item.CurrentScale-1):0);
        int index=Array.FindIndex(slots,item=>axis<Center(item));
        if(index<0)index=slots.Length;
        // An icon of this dock takes the place under the pointer: its new
        // neighbour gives way as soon as the pointer enters that place.
        if(dragItem!=null&&!externalHover&&Array.IndexOf(slots,dragItem) is >=0 and var from)index=DockDragReflow.Slot(slots.Select(item=>(item.Center,item.Length)).ToArray(),from,axis);
        mark=slots.Length==0?restLength/2:index==slots.Length?Center(slots[^1])+Length(slots[^1])/2:Center(slots[index])-Length(slots[index])/2;
        return index;
    }
    private void BeginExternalDrag(bool revealMagnification)
    {
        if(!dragOver){dragOver=true;HideName(false);if(!Dragging){Dragging=true;externalDragHeld=true;}ClosePreview();}
        externalHover=revealMagnification&&externalDragHeld;
    }
    private void DragOverDock(object sender,DragEventArgs e)
    {
        bool internalItem=e.Data.GetDataPresent(ItemFormat),files=e.Data.GetDataPresent(DataFormats.FileDrop),libraryPin=e.Data.GetDataPresent(MayDockLibraryWindow.PinDragFormat);
        e.Effects=internalItem?DragDropEffects.Move:files||libraryPin?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;
        var point=e.GetPosition(line);bool launcher=files&&e.Data.GetData(DataFormats.FileDrop) is string[] paths&&DockExternalDragPolicy.LauncherDrop(paths);
        HoldOver(internalItem||libraryPin||launcher?null:AppAt(point));
        var appTarget=files&&!launcher?AppAt(point):null;
        if(appTarget!=null)e.Effects=SurfaceSettings.MayDockFileDropEnabled&&DockFileDropPolicy.Candidate(appTarget.Entry.Shortcut)?DragDropEffects.Copy:DragDropEffects.None;
        string? groupTarget=GroupAt(point);var member=DraggedApp(e.Data);
        if(groupTarget!=null&&member!=null)e.Effects=DockAppGroupPolicy.Find(app.Settings,groupTarget) is {} group&&group.Items.Count<DockAppGroupPolicy.MaxItems?DragDropEffects.Copy:DragDropEffects.None;
        if(e.Effects==DragDropEffects.None){EndExternalDrag();return;}
        BeginExternalDrag(!internalItem&&(files||libraryPin));UpdateMagnification(externalHover?point:null);
        if(!ReferenceEquals(fileDropTarget,appTarget))
        {
            if(fileDropTarget!=null)fileDropTarget.Root.Background=Brushes.Transparent;
            fileDropTarget=appTarget;if(fileDropTarget!=null)fileDropTarget.Root.Background=MayFinderAppearance.Tile;
        }
        int slot=DropSlot(e.GetPosition(line),out var axis);
        bool covered=appTarget!=null||groupTarget!=null&&member!=null||files&&OverLibrary(point);
        bool parted=PartIcons(internalItem,covered?-1:slot);
        var location=line.TranslatePoint(horizontal?new Point(axis,0):new Point(0,axis),surface);
        var depth=Math.Max(18,restCross-8);
        dropMarker.Width=horizontal?3:depth;dropMarker.Height=horizontal?depth:3;
        Canvas.SetLeft(dropMarker,horizontal?location.X-1.5:location.X+(restCross-depth)/2);
        Canvas.SetTop(dropMarker,horizontal?location.Y+(restCross-depth)/2:location.Y-1.5);
        // The line shows the place only where the icons cannot step aside.
        dropMarker.Visibility=covered||parted?Visibility.Collapsed:Visibility.Visible;
        // Auto-scroll while holding a drag at either end of a dense dock.
        double position=horizontal?e.GetPosition(surface).X:e.GetPosition(surface).Y,length=horizontal?surface.ActualWidth:surface.ActualHeight;
        double delta=position<24?-8:position>length-24?8:0;
        if(delta!=0){if(horizontal)scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset+delta);else scroll.ScrollToVerticalOffset(scroll.VerticalOffset+delta);}
    }
    private DockTile? heldTile;
    private long heldSince,heldSeen;
    // Something held over the icon of a running app brings its window forward, as on the Windows taskbar, so it can be dropped inside.
    private void HoldOver(DockTile? tile)
    {
        long now=Environment.TickCount64;
        if(!ReferenceEquals(tile,heldTile)||now-heldSeen>400){heldTile=tile;heldSince=now;}
        else if(tile?.Entry.Windows.Length>0&&heldSince!=0&&now-heldSince>=600){heldSince=0;coordinator.Raise(tile.Entry.Windows);}
        heldSeen=now;
    }
    private const double ReflowMs=300;
    // The icons part to show where the dragged one lands (approved mockup dk-drag).
    private bool PartIcons(bool internalItem,int slot)
    {
        bool able=Motion.Enabled&&!Motion.SimplifyEffects&&CanReflow()&&(!internalItem||dragItem!=null);
        double gap=iconSize+SurfaceSettings.MayDockSpacing;
        if(!internalItem&&gap/2>reserve)able=false;
        var offsets=!able||slot<0?new double[motionItems.Count]:DockDragReflow.Offsets(motionItems.Select(m=>(m.Length,m.Size>0)).ToArray(),internalItem?motionItems.IndexOf(dragItem!):-1,slot,gap);
        bool changed=false;
        for(int i=0;i<motionItems.Count;i++){if(Math.Abs(motionItems[i].TargetReflow-offsets[i])>.01){motionItems[i].TargetReflow=offsets[i];changed=true;}}
        if(changed)UpdateMagnification(magnifierPointer,false,true);
        return able&&slot>=0;
    }
    private void EndExternalDrag()
    {
        foreach(var item in motionItems)item.TargetReflow=0;
        if(fileDropTarget!=null){fileDropTarget.Root.Background=Brushes.Transparent;fileDropTarget=null;}
        if(!dragOver)return;
        dragOver=false;externalHover=false;if(externalDragHeld){externalDragHeld=false;Dragging=false;}dropMarker.Visibility=Visibility.Collapsed;
        UpdateMagnification(!Dragging&&IsMouseOver?Mouse.GetPosition(line):null,false,true);
    }
    private void ExternalDrop(object sender,DragEventArgs e)
    {
        var point=e.GetPosition(line);bool library=OverLibrary(point);bool launcher=e.Data.GetDataPresent(DataFormats.FileDrop)&&e.Data.GetData(DataFormats.FileDrop) is string[] launcherPaths&&DockExternalDragPolicy.LauncherDrop(launcherPaths);
        var appTarget=launcher?null:AppAt(point);string? groupTarget=GroupAt(point);var member=DraggedApp(e.Data);int slot=DropSlot(point,out _);var before=visibleOrder.ToArray();EndExternalDrag();
        if(groupTarget!=null&&member!=null)
        {
            coordinator.AddToAppGroup(groupTarget,member);e.Effects=DragDropEffects.Copy;e.Handled=true;return;
        }
        if(e.Data.GetDataPresent(DataFormats.FileDrop)&&e.Data.GetData(DataFormats.FileDrop) is string[] files&&appTarget!=null)
        {
            bool supported=SurfaceSettings.MayDockFileDropEnabled&&DockFileDropPolicy.Candidate(appTarget.Entry.Shortcut);
            if(supported)coordinator.OpenFilesWithApp(appTarget.Entry.Shortcut,files,SurfaceSettings.MayDockFileDropEnabled);
            e.Effects=supported?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;return;
        }
        if(e.Data.GetDataPresent(ItemFormat)&&e.Data.GetData(ItemFormat) is string id&&before.Contains(id,StringComparer.OrdinalIgnoreCase))
        {
            SurfaceSettings.MayDockItemOrder=DockLayoutPolicy.Move(SurfaceSettings.MayDockItemOrder,before,id,slot);
            var running=entries.Where(entry=>!entry.Pinned).Select(ItemId).ToArray();
            var entry=entries.FirstOrDefault(item=>!item.Pinned&&ItemId(item).Equals(id,StringComparison.OrdinalIgnoreCase));
            bool pin=entry!=null&&DockPinPolicy.Valid(entry.Shortcut)&&SurfaceSettings.MayDockPins.Count<60&&
                !SurfaceSettings.MayDockPins.Any(existing=>DockPinPolicy.Identity(existing).Equals(id,StringComparison.OrdinalIgnoreCase))&&
                DockGroupingLayout.DropPinsRunning(before,running,SurfaceSettings.MayDockSeparateRunning,id,slot);
            // Commit order and optional pin together. A running-to-pinned drop
            // is explicit; reordering within the running group stays temporary.
            dropReflowId=id;try{if(pin)coordinator.AddPin(entry!.Shortcut,source:this);else app.ChangeSettings();}finally{dropReflowId="";}
            e.Effects=DragDropEffects.Move;e.Handled=true;
        }
        else if(e.Data.GetDataPresent(DataFormats.FileDrop)&&e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            if(library){coordinator.AddPathsToLibrary(paths);e.Effects=DragDropEffects.Copy;e.Handled=true;return;}
            var previous=SurfaceSettings.MayDockPins.Select(DockPinPolicy.Identity).ToHashSet(StringComparer.OrdinalIgnoreCase);coordinator.AddPaths(paths,source:this);
            var added=SurfaceSettings.MayDockPins.Select(DockPinPolicy.Identity).Where(x=>!previous.Contains(x)).ToArray();
            PlaceAddedItems(before,added,slot);e.Effects=added.Length>0?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;
        }
        else if(e.Data.GetDataPresent(MayDockLibraryWindow.PinDragFormat)&&e.Data.GetData(MayDockLibraryWindow.PinDragFormat) is string libraryId)
        {
            if(MayDockLibraryPolicy.Find(app.Settings,libraryId)==null){e.Effects=DragDropEffects.None;e.Handled=true;return;}
            coordinator.PinLibraryApp(libraryId,source:this);bool pinned=SurfaceSettings.MayDockPins.Any(x=>DockPinPolicy.Identity(x).Equals(libraryId,StringComparison.OrdinalIgnoreCase));if(pinned)PlaceAddedItems(before,[libraryId],slot);e.Effects=pinned?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;
        }
    }
    private DockTile? AppAt(Point point)=>tiles.Values.FirstOrDefault(tile=>Contains(tile.Root,point));
    private string? GroupAt(Point point)=>groupItems.FirstOrDefault(item=>Contains(item.Value,point)).Key;
    private bool Contains(FrameworkElement element,Point point)
    {
        if(!element.IsVisible||element.ActualWidth<=0||element.ActualHeight<=0)return false;
        var local=line.TranslatePoint(point,element);return local.X>=0&&local.Y>=0&&local.X<=element.ActualWidth&&local.Y<=element.ActualHeight;
    }
    private Shortcut? DraggedApp(IDataObject data)
    {
        if(data.GetDataPresent(MayDockLibraryWindow.PinDragFormat)&&data.GetData(MayDockLibraryWindow.PinDragFormat) is string libraryId)return MayDockLibraryPolicy.Find(app.Settings,libraryId);
        if(data.GetDataPresent(ItemFormat)&&data.GetData(ItemFormat) is string id)return entries.FirstOrDefault(e=>ItemId(e).Equals(id,StringComparison.OrdinalIgnoreCase))?.Shortcut;
        return null;
    }
    private bool OverLibrary(Point point)
    {
        foreach(var button in line.Children.OfType<Button>())if(button.Tag is string id&&id=="utility:library")
        {
            var local=line.TranslatePoint(point,button);
            return local.X>=0&&local.Y>=0&&local.X<=button.ActualWidth&&local.Y<=button.ActualHeight;
        }
        return false;
    }
    private void PlaceAddedItems(string[] before,string[] added,int slot)
    {
        if(added.Length==0)return;var current=before.ToList();
        foreach(string id in added)
        {
            SurfaceSettings.MayDockItemOrder=DockLayoutPolicy.Move(SurfaceSettings.MayDockItemOrder,current,id,slot);
            current=DockLayoutPolicy.Arrange(SurfaceSettings.MayDockItemOrder,current.Append(id)).ToList();slot=current.FindIndex(x=>x.Equals(id,StringComparison.OrdinalIgnoreCase))+1;
        }
        app.ChangeSettings();
    }
    private void WireDrag(Button button,string id,FrameworkElement artwork,Action suppress,Action arm)
    {
        Point start=default;bool armed=false,dragging=false;
        button.PreviewMouseLeftButtonDown+=(_,e)=>{start=e.GetPosition(surface);armed=true;arm();};
        button.PreviewMouseLeftButtonUp+=(_,_)=>armed=false;
        button.LostMouseCapture+=(_,_)=>{if(!dragging)armed=false;};
        button.PreviewMouseMove+=(_,e)=>
        {
            if(!armed||dragging||e.LeftButton!=MouseButtonState.Pressed)return;
            var point=e.GetPosition(surface);if(Math.Abs(point.X-start.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(point.Y-start.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            dragging=Dragging=true;suppress();HideName(false);
            try{ClosePreview();DockDragGhost.Run(button,new DataObject(ItemFormat,id),DragDropEffects.Move,artwork,()=>{dragItem=motionItems.FirstOrDefault(m=>ReferenceEquals(m.Element,button));UpdateMagnification(null,false,true);},lift:true);}
            finally{dragging=Dragging=false;armed=false;if(dragItem!=null){dragItem.Element.Opacity=1;dragItem=null;}EndExternalDrag();UpdateMagnification(IsMouseOver?Mouse.GetPosition(line):null,false,true);}
            e.Handled=true;
        };
    }
    protected override void BeforeHide(){pendingMouseActivation=null;HideName(true);dragItem=null;foreach(var item in motionItems)item.TargetReflow=0;if(openMenu!=null)openMenu.IsOpen=false;CloseFolderTooltips();ClosePreview();hovered=null;if(fileDropTarget!=null){fileDropTarget.Root.Background=Brushes.Transparent;fileDropTarget=null;}dragOver=externalDragHeld=externalHover=false;Dragging=false;dropMarker.Visibility=Visibility.Collapsed;UpdateMagnification(null,true);}
    internal override void DisposeSurface(){BeforeHide();windowPreview?.Dispose();windowPreview=null;base.DisposeSurface();}
    internal sealed class DockTile
    {
        private readonly MayDockWindow? owner;
        private readonly IMayDockSurfaceSettings settings;
        private readonly string? sampleCaption;
        private readonly Settings themeSettings;
        private readonly Border pinBadge=WindowPins.Badge();
        private readonly TranslateTransform hop=new();
        private readonly Border attention=new(){Width=6,Height=6,CornerRadius=new(3),HorizontalAlignment=HorizontalAlignment.Left,
            VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false,Visibility=Visibility.Collapsed};
        internal void Bounce()
        {
            var edge=settings.MayDockEdge;
            var property=DockPlacement.Horizontal(edge)?TranslateTransform.YProperty:TranslateTransform.XProperty;
            double offset=Math.Min(iconHost.Width*.18,8)*(edge is "Left" or "Top"?1:-1);
            hop.BeginAnimation(property,new DoubleAnimation(0,offset,TimeSpan.FromMilliseconds(180))
            {
                EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},AutoReverse=true,
                RepeatBehavior=new RepeatBehavior(2),FillBehavior=FillBehavior.Stop
            });
        }
        // One soft hop when an app starts (approved mockup dk-move): up and
        // down once in 0.62 s, inside the room above the grown icon.
        internal void Hop()
        {
            if(!Motion.Enabled||Motion.SimplifyEffects)return;
            var edge=settings.MayDockEdge;
            var property=DockPlacement.Horizontal(edge)?TranslateTransform.YProperty:TranslateTransform.XProperty;
            double height=Math.Min(iconHost.Width*.26,(HopRoom+3)/MotionItem.CurrentScale)*(edge is "Left" or "Top"?1:-1);
            var frames=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromMilliseconds(DockMotionMath.HopMs),FillBehavior=FillBehavior.Stop};
            for(int i=0;i<=24;i++)frames.KeyFrames.Add(new LinearDoubleKeyFrame(height*DockMotionMath.Hop(i/24d),KeyTime.FromPercent(i/24d)));
            hop.BeginAnimation(property,frames);
        }
        private readonly Grid iconHost;
        internal Border Artwork {get;}
        internal DockMotionItem MotionItem {get;}
        private readonly Border indicator;
        private readonly Border? halo;
        private readonly TextBlock? edgeCount;
        private readonly TextBlock count;
        private bool suppressClick;
        internal double ArtworkWidth=>iconHost.Width;
        internal double IndicatorOpacity=>indicator.Opacity;
        internal double IndicatorWidth=>indicator.Width;
        internal double IndicatorHeight=>indicator.Height;
        internal (string? Count,int Windows,bool Halo,bool TopBadge) IndicatorPresentation=>(edgeCount?.Text,Entry.Windows.Length,halo?.Visibility==Visibility.Visible,CountBadge.Visibility==Visibility.Visible);
        internal Button Root {get;}
        internal DockEntry Entry {get;private set;}
        internal DockTile(MayDockWindow owner,DockEntry entry,double size)
            :this(owner,owner.app.Settings,owner.SurfaceSettings,entry,size,false,null) { }

        internal DockTile(Settings draft,IMayDockSurfaceSettings settings,DockEntry sample,double size,string caption,bool previewHover=false)
            :this(null,draft,settings,sample,size,previewHover,caption) { }

        private DockTile(MayDockWindow? owner,Settings themeSettings,IMayDockSurfaceSettings settings,DockEntry entry,double size,bool previewHover,string? sampleCaption)
        {
            this.owner=owner;this.themeSettings=themeSettings;this.settings=settings;this.sampleCaption=sampleCaption;Entry=entry;
            bool horizontal=DockPlacement.Horizontal(settings.MayDockEdge);
            bool names=settings.MayDockLabelMode!="Never";
            double width=DockTileAir.Width(settings,size),height=DockTileAir.Height(settings,size);
            string indicatorStyle=settings.MayDockIndicatorStyle;
            if(indicatorStyle=="Count")
            {
                double countWidth=DockPanelOptions.CountWidth(settings);
                if(horizontal)width=Math.Max(width,countWidth+4);
            }
            string id=ItemId(entry),caption=owner?.ItemName(id,entry.Shortcut.Name)??sampleCaption??entry.Shortcut.Name;
            Root=owner?.CreateButton(caption,width,height,IsActiveToggleTarget)??CreateTileButton(caption,width,height,horizontal,settings.MayDockSpacing);
            var stack=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            iconHost=new Grid{Width=size,Height=size};
            var lifted=new Grid{RenderTransform=hop};
            iconHost.Children.Add(lifted);
            lifted.Children.Add(attention);Panel.SetZIndex(attention,2);
            string shape=settings.MayDockIconStyle;bool rounded=shape!="Original";
            var frame=DockIconVisual.Create(size,shape,entry.Shortcut.Target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||entry.Shortcut.AppId!=null?"nav-launch":"folder",MayFinderAppearance.Ink);
            Artwork=frame;lifted.Children.Add(frame);if(owner!=null)owner.idleArtwork[Root]=frame;var appearance=DockAppearancePolicy.Get(settings,id);DockAppearancePolicy.ApplyArtwork(frame,appearance,horizontal);
            if(indicatorStyle=="Halo")
            {
                halo=new Border{CornerRadius=new(9),Visibility=Visibility.Collapsed,IsHitTestVisible=false};
                lifted.Children.Add(halo);
            }
            count=UI.Text("",10,MayFinderAppearance.Ink);count.FontWeight=FontWeights.SemiBold;
            var badge=new Border{CornerRadius=new(7),Background=MayFinderAppearance.Surface,BorderBrush=MayFinderAppearance.Line,BorderThickness=new(.7),Padding=new(4,1,4,1),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Child=count};lifted.Children.Add(badge);count.Text="";badge.Visibility=Visibility.Collapsed;CountBadge=badge;
            lifted.Children.Add(pinBadge);
            var edge=settings.MayDockEdge;
            indicator=new Border{Width=horizontal?8:2,Height=horizontal?2:8,CornerRadius=new(1),Background=MayFinderAppearance.Muted,Opacity=0,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            if(indicatorStyle=="Count")
            {
                edgeCount=UI.Text("",9,MayFinderAppearance.Ink);edgeCount.FontWeight=FontWeights.SemiBold;edgeCount.HorizontalAlignment=HorizontalAlignment.Center;edgeCount.VerticalAlignment=VerticalAlignment.Center;
                indicator.Child=edgeCount;indicator.Background=MayFinderAppearance.Surface;indicator.BorderThickness=new(.8);
            }
            var name=names?DockLabel(Root,caption,size,9,settings.MayDockLabelMode,previewHover):null;
            if(name!=null)name.Height=DockTileAir.NameHeight;
            var band=DockTileAir.Band(settings,size,indicator);
            if(horizontal)
            {
                iconHost.Margin=DockTileAir.Margin(settings,size,false);
                if(edge=="Top"){if(name!=null)stack.Children.Add(name);stack.Children.Add(band);stack.Children.Add(iconHost);}
                else{stack.Children.Add(iconHost);stack.Children.Add(band);if(name!=null)stack.Children.Add(name);}
                Root.Content=stack;MotionItem=new(Root,iconHost,size,edge);
            }
            else
            {
                stack.Children.Add(iconHost);if(name!=null)stack.Children.Add(name);
                var side=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
                stack.Margin=DockTileAir.Margin(settings,size,false);
                if(edge=="Left")side.Children.Add(band);side.Children.Add(stack);if(edge=="Right")side.Children.Add(band);
                Root.Content=side;MotionItem=new(Root,stack,size+(names?15:0),edge);
            }
            MotionItem.SetCrossRoom(DockTileAir.Room(settings));
            if(owner==null)return;
            owner.motionItems.Add(MotionItem);
            Root.Click+=(_,_)=>{if(!suppressClick)owner.Activate(this);suppressClick=false;};
            Root.MouseUp+=(_,e)=>{if(e.ChangedButton==MouseButton.Middle&&Root.IsMouseOver){e.Handled=true;owner.Activate(this,true);}};
            owner.WireLook(Root,()=>Entry.Shortcut);
            Root.MouseEnter+=(_,_)=>owner.SchedulePreview(this);Root.MouseLeave+=(_,_)=>owner.LeavePreview(this);
            Root.PreviewMouseRightButtonUp+=(_,e)=>{owner.WindowMenu(Root,Entry);e.Handled=true;};
            if(DockPinPolicy.Valid(entry.Shortcut))owner.WireDrag(Root,id,frame,()=>suppressClick=true,()=>suppressClick=false);
            bool artworkReady=false,artworkPending=false;
            Root.Loaded+=async(_,_)=>{if(artworkReady||artworkPending)return;artworkPending=true;try
            {
                BitmapSource? source=null;if(DockPersonalization.Icon(settings,id) is {} custom)source=await DockFiles.Icon(custom,256);
                bool customArtwork=source!=null;
                if(source==null&&appearance.FolderStyle!="Mosaic"&&await System.Threading.Tasks.Task.Run(()=>DockPinPolicy.IsFolder(entry.Shortcut))){DockAppearancePolicy.FolderArtwork(frame,appearance.FolderStyle,size,DockIconVisual.Tiled(rounded,appearance));DockAppearancePolicy.ApplyArtwork(frame,appearance,horizontal);artworkReady=true;return;}
                source??=await MayDockLibraryIcons.GetAsync(entry.Shortcut,256,entry.Pinned?null:entry.Windows.FirstOrDefault()?.Path);
                if(source!=null&&Root.IsLoaded)
                {
                    bool shared=owner.app.Settings.MayDockSharedAppIcons&&DockIconVisual.SharedAppEligible(entry.Shortcut,customArtwork,appearance);
                    DockIconVisual.SetImage(frame,source,size,shape,shared,settings.MayDockIconColor,DockIconVisual.TintAccent(owner.app.Settings),tile:DockIconVisual.Tiled(rounded,appearance),kind:DockTileLook.Kind(entry.Shortcut));DockAppearancePolicy.ApplyArtwork(frame,appearance,horizontal);DockIconVisual.SetIdle(frame,owner.iconsIdle,0);artworkReady=true;
                }
            }catch{}finally{artworkPending=false;}};
        }
        private bool IsActiveToggleTarget(DockWindowIdentity foreground)=>settings.MayDockClickMinimize&&Entry.Windows.Length==1&&
            foreground.Matches(Entry.Windows[0]);

        private Border CountBadge{get;}
        private (int Count,bool Active,bool Preview,string Caption,Color? Accent,int Unread,bool Attention)? lastVisual;
        internal void Update(DockEntry item,IntPtr foreground)
        {
            Entry=item;int n=item.Windows.Length;
            pinBadge.Visibility=owner?.app.PinnedWindows is {} pins&&item.Windows.Any(pins.Pinned)?Visibility.Visible:Visibility.Collapsed;
            bool active=item.Windows.Any(w=>w.Handle==foreground);
            string caption=owner?.ItemName(ItemId(item),item.Shortcut.Name)??sampleCaption??item.Shortcut.Name;
            var palette=Accessibility.HighContrast||ThemePalette.UsesDefault(ThemeSurface.Dock,themeSettings)&&!ThemePalette.FollowsMusic(ThemeSurface.Dock,themeSettings)
                ?null:ThemePalette.LiveAccentBrush(ThemeSurface.Dock,themeSettings);
            int messages=owner?.unread.GetValueOrDefault(item.Id)??0;
            bool flash=owner!=null&&item.Windows.Any(owner.coordinator.Attention);
            var current=(n,active,settings.MayDockHoverPreviews,caption,palette?.Color,messages,flash);
            if(lastVisual==current)return;lastVisual=current;
            DockPanelOptions.ApplyIndicator(indicator,settings,DockPlacement.Horizontal(settings.MayDockEdge),n,active);
            var appearance=DockAppearancePolicy.Get(settings,ItemId(item));
            Brush tint=DockAppearancePolicy.Brush(appearance.Indicator)??DockAppearancePolicy.Brush(appearance.Accent)??palette??
                (active?(Accessibility.HighContrast?SystemColors.HighlightBrush:GlassTransparency.Apply(UI.Brush("#88DBE8"))):MayFinderAppearance.Ink);
            if(edgeCount!=null){edgeCount.Text=n>99?"99+":n>0?n.ToString():"";indicator.BorderBrush=tint;}
            else indicator.Background=tint;
            if(halo!=null)DockPanelOptions.ApplyHalo(halo,settings,n,active,tint);
            var accent=ThemePalette.LiveAccentBrush(ThemeSurface.Dock,themeSettings);
            Brush highlight=Accessibility.HighContrast?SystemColors.HighlightBrush:accent;
            attention.Background=highlight;attention.Visibility=flash?Visibility.Visible:Visibility.Collapsed;
            if(!flash||themeSettings.ReduceMotion)
            {
                hop.BeginAnimation(TranslateTransform.XProperty,null);hop.BeginAnimation(TranslateTransform.YProperty,null);
            }
            CountBadge.Background=messages>0?highlight:MayFinderAppearance.Surface;
            count.Foreground=messages==0?MayFinderAppearance.Ink:Accessibility.HighContrast?SystemColors.HighlightTextBrush:UI.ContrastText(accent.Color.ToString());
            // Unread messages take the corner badge; the tile keeps its size so the dock never jumps when they arrive.
            count.Text=messages>0?DockAttention.Label(messages):n>1?n.ToString():"";
            CountBadge.Visibility=messages>0||n>1&&edgeCount==null?Visibility.Visible:Visibility.Collapsed;
            owner?.SetTooltip(Root,caption);
            UI.Named(Root,caption);
        }
    }
    internal sealed class DockMotionItem
    {
        internal FrameworkElement Element{get;}
        internal double Size{get;}
        internal double Center,Length,FrameScale=1,FrameOpacity=1,TargetScale=1,ReflowOffset,TargetReflow;
        private readonly TranslateTransform translate=new();
        private readonly ScaleTransform scale=new(1,1);
        private (double Inner,double Outer)? crossRoom;
        internal void SetCrossRoom((double Inner,double Outer) room)=>crossRoom=room;
        // How far the item reaches from its icon's centre towards the desktop and towards the screen edge.
        internal (double Inner,double Outer) CrossRoom(bool horizontal)
        {
            if(crossRoom is {} room)return room;
            double half=(horizontal?Element.Height:Element.Width)/2;return(half,half);
        }
        internal double CurrentScale=>scale.ScaleX;
        internal double CurrentOffset(bool horizontal)=>horizontal?translate.X:translate.Y;
        internal DockMotionItem(FrameworkElement element,FrameworkElement? icon,double size,string edge)
        {
            Element=element;Size=size;element.RenderTransform=translate;
            if(icon==null)return;
            icon.RenderTransformOrigin=edge switch{"Top"=>new(.5,0),"Left"=>new(0,.5),"Right"=>new(1,.5),_=>new(.5,1)};
            icon.RenderTransform=scale;
        }
        internal void SetFrame(double offset,bool horizontal)
        {
            if(Element.Opacity!=FrameOpacity)Element.Opacity=FrameOpacity;
            double x=horizontal?offset:0,y=horizontal?0:offset;
            if(translate.X!=x)translate.X=x;if(translate.Y!=y)translate.Y=y;
            if(Size>0&&scale.ScaleX!=FrameScale){scale.ScaleX=FrameScale;scale.ScaleY=FrameScale;}
        }
        internal static void Animate(IAnimatable target,DependencyProperty property,double value,int duration)
        {
            var obj=(DependencyObject)target;
            double previous=(double)obj.GetValue(property),original=(double)target.GetAnimationBaseValue(property);
            if(duration>0&&Math.Abs(original-value)<.012)return;
            target.BeginAnimation(property,null);obj.SetValue(property,value);
            if(duration>0&&Math.Abs(previous-value)>.012)
                target.BeginAnimation(property,new DoubleAnimation(previous,value,TimeSpan.FromMilliseconds(duration)){EasingFunction=new ExponentialEase{Exponent=4,EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
        }
    }
}

/// Room around a dock tile (approved mockup mk38-look): a fifth of the icon on the
/// desktop side, almost a third on the screen edge side, with the running mark centred in it.
internal static class DockTileAir
{
    internal const double RailRim=3,NameHeight=15;
    private static bool Horizontal(IMayDockSurfaceSettings s)=>DockPlacement.Horizontal(s.MayDockEdge);
    internal static double Inner(double icon)=>Math.Max(2,Math.Round(icon*.21)-RailRim);
    internal static double Outer(IMayDockSurfaceSettings s)
        =>Math.Max(Math.Round(s.MayDockIconSize*.31)-RailRim,MarkDepth(s)+RailRim+2);
    private static double MarkDepth(IMayDockSurfaceSettings s)=>s.MayDockIndicatorStyle switch
    {
        "None" or "Halo"=>0,
        "Count"=>Horizontal(s)?DockPanelOptions.CountHeight(s):DockPanelOptions.CountWidth(s),
        "Dot" or "Square"=>Math.Max(4,s.MayDockIndicatorThickness+2),
        _=>s.MayDockIndicatorThickness
    };
    internal static (double Inner,double Outer) Room(IMayDockSurfaceSettings s)
        =>(s.MayDockIconSize/2d+Inner(s.MayDockIconSize),s.MayDockIconSize/2d+Outer(s)+(Horizontal(s)&&s.MayDockLabelMode!="Never"?NameHeight:0));
    private static double Depth(IMayDockSurfaceSettings s){var room=Room(s);return room.Inner+room.Outer;}
    internal static double Width(IMayDockSurfaceSettings s,double size)=>Horizontal(s)?size+4:Depth(s);
    internal static double Height(IMayDockSurfaceSettings s,double size)=>Horizontal(s)?Depth(s):size+4+(s.MayDockLabelMode!="Never"?NameHeight:0);
    // A smaller tile keeps its centre on the common line, so it gets half the difference on both sides.
    internal static Thickness Margin(IMayDockSurfaceSettings s,double size,bool outside)
    {
        double rest=(s.MayDockIconSize-size)/2,inner=Inner(s.MayDockIconSize)+rest,outer=outside?Outer(s)+rest:0;
        return s.MayDockEdge switch{"Top"=>new(0,outer,0,inner),"Left"=>new(outer,0,inner,0),"Right"=>new(inner,0,outer,0),_=>new(0,inner,0,outer)};
    }
    internal static Grid Band(IMayDockSurfaceSettings s,double size,FrameworkElement mark)
    {
        double rest=(s.MayDockIconSize-size)/2,depth=Outer(s)+rest,near=RailRim+rest;
        var band=new Grid();if(Horizontal(s))band.Height=depth;else band.Width=depth;
        // The rail reaches RailRim past the tile; the mark stands in the middle of the whole space.
        mark.Margin=s.MayDockEdge switch{"Top"=>new(0,0,0,near),"Left"=>new(0,0,near,0),"Right"=>new(near,0,0,0),_=>new(0,near,0,0)};
        band.Children.Add(mark);return band;
    }
    internal static StackPanel Group(IMayDockSurfaceSettings s,FrameworkElement icon,double size,string caption,Button button,bool previewHover=false)
    {
        var stack=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        icon.Margin=Margin(s,size,true);stack.Children.Add(icon);
        if(s.MayDockLabelMode!="Never")
        {
            var label=MayDockWindow.DockLabel(button,caption,size,9,s.MayDockLabelMode,previewHover);label.Height=NameHeight;
            if(s.MayDockEdge=="Top")stack.Children.Insert(0,label);else stack.Children.Add(label);
        }
        return stack;
    }
}

internal static class DockMotionMath
{
    internal const double HopMs=620;
    // Height of the launch hop at a moment from 0 to 1: a quicker rise than fall.
    internal static double Hop(double moment)=>Math.Max(0,Math.Sin(Math.PI*Math.Pow(Math.Clamp(moment,0,1),.8)));
    internal static double TargetScale(double cursor,double center,double spread,double maximum)
    {
        double distance=(cursor-center)/spread;
        return 1+maximum*Math.Exp(-distance*distance);
    }
    internal static double Blend(double elapsed,int durationMs)=>durationMs<=0?1:1-Math.Exp(-Math.Clamp(elapsed,0,.1)*4800/durationMs);
    internal static double Sample(double current,double target,double blend,double epsilon)
    {
        double value=current+(target-current)*Math.Clamp(blend,0,1);
        return Math.Abs(value-target)<=epsilon?target:value;
    }
}
