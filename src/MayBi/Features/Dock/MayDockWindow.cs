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
    internal static Brush ForOpacity(int opacity,Settings? draft=null)
    {
        string style=draft==null?MayFinderAppearance.EffectiveStyle:MayFinderAppearance.ResolveStyle(draft.MayFinderStyle,ThemeInk.SystemLight);
        bool simplify=draft==null?Motion.SimplifyEffects:MonitoringPolicy.SimplifyEffects(draft);
        if(style!="Glass"||simplify||Accessibility.HighContrast)
            return draft==null?MayFinderAppearance.Surface:GlassTransparency.Apply(SurfaceMaterial.Resolve(draft.MayFinderStyle,Accessibility.HighContrast),draft);
        opacity=Math.Clamp(opacity,65,100);
        if(surfaces.TryGetValue(opacity,out var found))return GlassTransparency.Apply(found,draft);
        byte first=(byte)Math.Round(255*opacity/100d);
        // Keep the lower graphite stop open to the material. At maximum
        // opacity both stops are opaque, as requested by the slider.
        byte last=(byte)Math.Round(first-Math.Min(12,(255-first)/3d));
        var brush=new LinearGradientBrush(Color.FromArgb(first,45,47,49),Color.FromArgb(last,26,28,30),45);brush.Freeze();surfaces[opacity]=brush;return GlassTransparency.Apply(brush,draft);
    }
    internal static Brush RailOutline(Settings? draft=null)=>Accessibility.HighContrast?SystemColors.WindowTextBrush:GlassTransparency.Apply(UI.Brush("#50C5C9CB"),draft);
    internal static Brush Surface=>ForOpacity(86);
    internal const double BackdropBlur=.55;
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
    private FrameworkElement? separatorItem;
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
    internal bool DiagnosticHasReflow=>coordinator.Fixture&&motionItems.Any(m=>Math.Abs(m.ReflowOffset)>.25);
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
        if(liquid?.Active==true)
        {
            var tint=DockMaterial.ForOpacity(s.MayDockOpacity).Clone();tint.Opacity=LiquidGlass.Tint;tint.Freeze();
            rail.Fill=tint;
        }
        else rail.Fill=DockMaterial.ForOpacity(s.MayDockOpacity);
    }
    internal void Configure()
    {
        var s=SurfaceSettings;horizontal=DockPlacement.Horizontal(s.MayDockEdge);iconSize=s.MayDockIconSize;
        line.Orientation=horizontal?Orientation.Horizontal:Orientation.Vertical;
        line.VerticalAlignment=horizontal?(s.MayDockEdge=="Top"?VerticalAlignment.Top:VerticalAlignment.Bottom):VerticalAlignment.Center;
        line.HorizontalAlignment=horizontal?HorizontalAlignment.Center:(s.MayDockEdge=="Left"?HorizontalAlignment.Left:HorizontalAlignment.Right);
        scroll.HorizontalScrollBarVisibility=horizontal?ScrollBarVisibility.Hidden:ScrollBarVisibility.Disabled;scroll.VerticalScrollBarVisibility=horizontal?ScrollBarVisibility.Disabled:ScrollBarVisibility.Hidden;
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
        string style=string.Join(",",entries.Where(e=>unread.ContainsKey(e.Id)&&e.Windows.Length>1).Select(e=>e.Id))+"/"+DockPanelOptions.Signature(s)+"/"+DockAppearancePolicy.Signature(s)+"/"+string.Join("|",s.MayDockCustomNames.Select(x=>x.Key+"="+x.Value))+"/"+string.Join("|",s.MayDockCustomIcons.Select(x=>x.Key+"="+x.Value))+$"/{s.MayDockEdge}/{s.MayDockIconSize}/{s.MayDockSpacing}/{s.MayDockShowNames}/{s.MayDockMagnify}/{s.MayDockMagnification}/{s.MayDockIconStyle}/{app.Settings.MayDockSharedAppIcons}/{app.Settings.GlassOpacity}/{GlassTransparency.PaletteKey(app.Settings)}/{Motion.SimplifyEffects}/{MayFinderAppearance.EffectiveStyle}/{Accessibility.HighContrast}";
        string key=string.Join("|",entries.Select(e=>e.Id+"#"+e.Shortcut.Name+"#"+e.Shortcut.Target+"#"+e.Shortcut.AppId+"#"+e.Pinned))+"/"+string.Join("|",s.MayDockItemOrder)+"/"+string.Join("|",s.MayDockHiddenUtilities)+$"/{app.Settings.MayDockLibraryEnabled}/{s.MayDockSeparateRunning}/"+DockAppGroupPolicy.Signature(app.Settings)+"/"+style;
        if(key==layoutKey)return false;
        bool reset=style!=layoutStyleKey;layoutKey=key;layoutStyleKey=style;
        bool animate=!reset&&IsVisible&&Motion.Enabled&&!Motion.SimplifyEffects&&(!Dragging&&!dragOver||dropReflowId.Length>0)&&CanReflow();
        var previous=animate?motionItems.ToDictionary(m=>m.Element,m=>RestAxis(m.Center)+m.CurrentOffset(horizontal)*Scale):null;
        // Membership changes must not destroy the other icons or cancel a
        // preview just because an unrelated app opens or closes.
        if(reset)
        {
            ClosePreview();hovered=null;line.Children.Clear();tiles.Clear();utilityItems.Clear();groupItems.Clear();motionItems.Clear();idleArtwork.Clear();separatorItem=null;customDividers.Clear();
        }
        var items=new Dictionary<string,FrameworkElement>(StringComparer.OrdinalIgnoreCase);
        void AddUtility(string id,string glyph,string caption,Action action)
        {
            if(s.MayDockHiddenUtilities.Contains(id,StringComparer.OrdinalIgnoreCase))return;
            if(!utilityItems.TryGetValue(id,out var element))utilityItems[id]=element=Utility(id,glyph,caption,action);
            items[id]=element;
        }
        AddUtility("utility:start","nav-tools","MayBi Start",coordinator.OpenStart);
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
                tiles[entry.Id]=tile=new DockTile(this,entry,iconSize*(entry.Pinned?s.MayDockPinnedSizePercent:s.MayDockRunningSizePercent)/100d,s.MayDockShowNames);
            }
            items[ItemId(entry)]=tile.Root;tile.Update(entry,active);
        }
        FrameworkElement? add=null;
        AddUtility("utility:add","plus","Add item to MayDock",()=>OpenAddMenu(add!));
        items.TryGetValue("utility:add",out add);
        AddUtility("utility:recycle","trash","Recycle bin",coordinator.OpenRecycleBin);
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
        var desired=new List<FrameworkElement>(visibleOrder.Length+1);
        for(int i=0;i<visibleOrder.Length;i++)
        {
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
        double length=kind switch{MayDockDividerKind.SmallSpace=>settings.MayDockSeparatorSize,MayDockDividerKind.LargeSpace=>settings.MayDockSeparatorSize*2,_=>1};
        double depth=kind is null or MayDockDividerKind.Line?iconSize*.48:1;
        double margin=kind==MayDockDividerKind.Line?6:0;
        return new Border{Width=horizontal?length:depth,Height=horizontal?depth:length,
            Margin=horizontal?new Thickness(margin,0,margin,0):new Thickness(0,margin,0,margin),
            Background=kind is null or MayDockDividerKind.Line?ink:Brushes.Transparent,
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
        restLength=0;restCross=0;
        foreach(FrameworkElement child in line.Children)
        {
            var margin=child.Margin;
            double length=horizontal?child.Width+margin.Left+margin.Right:child.Height+margin.Top+margin.Bottom;
            var item=motionItems.First(x=>ReferenceEquals(x.Element,child));item.Center=restLength+length/2;item.Length=length;restLength+=length;
            restCross=Math.Max(restCross,horizontal?child.Height+margin.Top+margin.Bottom:child.Width+margin.Left+margin.Right);
        }
        double maximum=Magnification;
        // A stable, invisible reserve accommodates the neighboring icons'
        // displacement. The resting native input contour excludes this area.
        reserve=8+Math.Ceiling(iconSize*maximum*2.2);
        restLength=Math.Max(64,restLength);restCross=Math.Max(24,restCross);
        double maximumLength=AvailableLength(s.MayDockMonitor,horizontal,s.MayDockRespectTaskbar)*s.MayDockZonePercent/100d;
        double longSize=Math.Min(restLength+2*reserve,maximumLength);
        double cross=restCross+8+Math.Ceiling(iconSize*maximum)+4;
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
    private FrameworkElement Utility(string id,string glyph,string caption,Action clicked)
    {
        double size=iconSize*.82*SurfaceSettings.MayDockUtilitySizePercent/100d;
        var button=CreateButton(ItemName(id,caption),size+5,size+6);
        bool rounded=SurfaceSettings.MayDockIconStyle!="Original";var icon=DockIconVisual.Create(size,rounded,glyph,MayFinderAppearance.Ink);
        icon.Child=DockUtilityArtwork.Create(id,size);
        button.Tag=id;
        idleArtwork[button]=icon;var iconHost=new Grid{Width=size,Height=size};iconHost.Children.Add(icon);button.Content=iconHost;DockAppearancePolicy.ApplyArtwork(icon,DockAppearancePolicy.Get(SurfaceSettings,id),horizontal);bool suppressed=false;
        button.Click+=(_,_)=>{if(!suppressed)clicked();suppressed=false;};SetTooltip(button,ItemName(id,caption));RegisterMotion(button,iconHost,size);
        WireDrag(button,id,icon,()=>suppressed=true,()=>suppressed=false);
        button.PreviewMouseRightButtonUp+=(_,e)=>{UtilityMenu(button,id,caption,clicked);e.Handled=true;};
        bool artworkReady=false,artworkPending=false;
        button.Loaded+=async(_,_)=>{if(artworkReady||artworkPending)return;artworkPending=true;try{if(DockPersonalization.Icon(SurfaceSettings,id) is {} custom&&await DockFiles.Icon(custom,256) is {} image&&button.IsLoaded){DockIconVisual.SetImage(icon,image,size,rounded);DockAppearancePolicy.ApplyArtwork(icon,DockAppearancePolicy.Get(SurfaceSettings,id),horizontal);DockIconVisual.SetIdle(icon,iconsIdle,0);artworkReady=true;}}catch{}finally{artworkPending=false;}};
        return button;
    }
    private static string GroupSignature(MayDockAppGroup group)=>group.Name+"#"+group.Kind+"#"+string.Join(";",group.Items.Select(a=>DockPinPolicy.Identity(a)+"#"+a.Name));
    private FrameworkElement GroupTile(MayDockAppGroup group)
    {
        double size=iconSize*SurfaceSettings.MayDockPinnedSizePercent/100d;
        string id=DockAppGroupPolicy.Identity(group),caption=DockPersonalization.Name(SurfaceSettings,id,group.Name);
        var button=CreateButton(caption,size+(horizontal?4:10),size+(horizontal?10:4)+(SurfaceSettings.MayDockShowNames?15:0));button.Tag=GroupSignature(group);
        var stack=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        var frame=DockAppGroupArtwork.Create(app,group,size,SurfaceSettings);var groupHost=new Grid{Width=size,Height=size};groupHost.Children.Add(frame);stack.Children.Add(groupHost);idleArtwork[button]=frame;DockAppearancePolicy.ApplyArtwork(frame,DockAppearancePolicy.Get(SurfaceSettings,id),horizontal);
        if(SurfaceSettings.MayDockShowNames){var label=UI.Text(caption,10,MayFinderAppearance.Ink);label.Width=size+12;label.TextAlignment=TextAlignment.Center;label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;stack.Children.Add(label);}
        button.Content=stack;bool suppressed=false;
        button.Click+=(_,_)=>{if(!suppressed)coordinator.OpenAppGroup(this,id);suppressed=false;};
        button.PreviewMouseRightButtonUp+=(_,e)=>{GroupMenu(button,group);e.Handled=true;};
        SetAppGroupTooltip(button,group,caption);
        RegisterMotion(button,groupHost,size);WireDrag(button,id,frame,()=>suppressed=true,()=>suppressed=false);return button;
    }
    private void GroupMenu(FrameworkElement anchor,MayDockAppGroup group)
    {
        string id=DockAppGroupPolicy.Identity(group);var menu=new ContextMenu();
        menu.Items.Add(Menu(group.Kind==MayDockAppGroupKind.Folder?"Open application folder":"Launch app set",()=>coordinator.OpenAppGroup(this,id)));
        menu.Items.Add(Menu("Edit app group",()=>coordinator.EditAppGroup(this,group.Kind,id)));
        menu.Items.Add(PersonalizeMenu(id,group.Name,group.Kind==MayDockAppGroupKind.Folder));menu.Items.Add(PositionMenu(id));
        menu.Items.Add(Menu("Remove group from MayDock",()=>{group.ShowInDock=false;app.ChangeSettings();}));
        menu.Items.Add(Menu("Delete app group",()=>coordinator.RemoveAppGroup(id)));
        if(GlassDockMenus)OrganizeGlassItemMenu(menu,ItemName(id,group.Name),"Edit app group","Appearance","Position");
        PresentMenu(anchor,menu);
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
        button.ToolTipOpening+=(_,_)=>PlaceTooltip(button);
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
        if(button.ToolTip is not string current||current!=text)button.ToolTip=text;
        ToolTipService.SetInitialShowDelay(button,220);ToolTipService.SetBetweenShowDelay(button,100);
        ToolTipService.SetPlacement(button,SurfaceSettings.MayDockEdge switch{"Top"=>System.Windows.Controls.Primitives.PlacementMode.Bottom,"Left"=>System.Windows.Controls.Primitives.PlacementMode.Right,"Right"=>System.Windows.Controls.Primitives.PlacementMode.Left,_=>System.Windows.Controls.Primitives.PlacementMode.Top});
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
        foreach(var item in motionItems)
        {
            item.FrameScale=DockMotionMath.Sample(item.CurrentScale,item.TargetScale,blend,.001);
            item.FrameOpacity=DockMotionMath.Sample(item.Element.Opacity,targetOpacity,blend,.003);
            item.ReflowOffset=DockMotionMath.Sample(item.ReflowOffset,0,blend,.25);
            settled&=item.FrameScale==item.TargetScale&&item.FrameOpacity==targetOpacity&&item.ReflowOffset==0;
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
        double stretch=railWidth>0?Math.Max(1,Math.Min(railWidth+sum,available)/railWidth):1;
        double railX=horizontal?stretch:1,railY=horizontal?1:stretch;
        if(railScale.ScaleX!=railX)railScale.ScaleX=railX;if(railScale.ScaleY!=railY)railScale.ScaleY=railY;
        double opacity=DockMotionMath.Sample(rail.Opacity,railOpacity,blend,.003);
        if(rail.Opacity!=opacity){rail.Opacity=railHost.Opacity=opacity;MayFinderGlass.Opacity(this,opacity);}
        RefreshRailBackdrop();
        settled&=railHost.Opacity==railOpacity;
        // Keep hit testing expanded until the icons have actually contracted.
        if(!hot&&(settled||immediate)&&expanded){expanded=false;MayFinderGlass.QueueShape(this);}
        return settled;
    }
    private void Activate(DockTile tile)
    {
        var entry=tile.Entry;
        bool launch=entry.Windows.Length==0&&!(SurfaceSettings.MayDockFolderStacks&&DockPinPolicy.IsFolder(entry.Shortcut));
        UiSounds.Current?.Play(launch?UiSoundEvents.DockLaunch:UiSoundEvents.DockSwitch);
        if(entry.Windows.Length==0)
        {
            ClosePreview();
            if(SurfaceSettings.MayDockFolderStacks&&DockPinPolicy.IsFolder(entry.Shortcut))FolderMenu(tile.Root,entry.Shortcut);
            else coordinator.Open(entry.Shortcut);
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
        previewDelay.Stop();previewLeave.Stop();previewTile=tile;manualPreview=manual;MenuOpen=true;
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
        var menu=new ContextMenu();menu.Items.Add(Menu("Open folder",()=>coordinator.Open(shortcut)));menu.Items.Add(new System.Windows.Controls.Separator());
        var hint=new MenuItem{Header=Localization.Text("Loading folder…"),IsEnabled=false};menu.Items.Add(hint);PresentMenu(anchor,menu);
        try
        {
            var paths=await DockFiles.Folder(shortcut.Target);
            if(!menu.IsOpen)return;menu.Items.Remove(hint);
            if(paths.Length==0)menu.Items.Add(new MenuItem{Header=Localization.Text("This folder is empty."),IsEnabled=false});
            foreach(var item in paths)
            {
                string path=item;var name=Path.GetFileName(path);
                var row=new MenuItem{Header=name.Length>60?name[..57]+"…":name,ToolTip=name,Icon=Icons.Create(Directory.Exists(path)?"folder":"file-text",14,MayFinderAppearance.Ink)};
                row.Click+=(_,_)=>coordinator.Open(new(){Name=name,Target=path});menu.Items.Add(row);
            }
        }
        catch{if(menu.IsOpen)hint.Header=Localization.Text("Folder could not be read.");}
    }
    private MenuItem Menu(string caption,Action action)
    {var menu=new MenuItem{Header=Localization.Text(caption)};menu.Click+=(_,_)=>action();return menu;}
    private MenuItem PersonalizeMenu(string id,string caption,bool folder=false)
    {
        var submenu=new MenuItem{Header=Localization.Text("Appearance")};
        submenu.Items.Add(Menu("Customize colors, size and shape…",()=>DockSelectedCustomizationUi.EditAppearance(this,app,SurfaceSettings,id,ItemName(id,caption),folder)));
        submenu.Items.Add(Menu("Rename…",()=>{if(!coordinator.Fixture)DockPersonalization.Rename(this,app,id,caption,surface:SurfaceSettings);}));
        submenu.Items.Add(Menu("Choose custom icon…",()=>{if(!coordinator.Fixture)DockPersonalization.ChooseIcon(this,app,id,surface:SurfaceSettings);}));
        submenu.Items.Add(Menu("Search for icon online…",()=>{if(!coordinator.Fixture)DockPersonalization.SearchIcon(ItemName(id,caption));}));
        if(SurfaceSettings.MayDockCustomNames.ContainsKey(id))submenu.Items.Add(Menu("Restore original name",()=>DockPersonalization.ResetName(app,id,surface:SurfaceSettings)));
        if(DockPersonalization.Icon(SurfaceSettings,id)!=null)submenu.Items.Add(Menu("Restore default dock icon",()=>DockPersonalization.ResetIcon(app,id,surface:SurfaceSettings)));
        return submenu;
    }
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
    private void UtilityMenu(FrameworkElement anchor,string id,string caption,Action clicked)
    {
        var menu=new ContextMenu();menu.Items.Add(Menu("Open",clicked));menu.Items.Add(PersonalizeMenu(id,caption));menu.Items.Add(PositionMenu(id));
        menu.Items.Add(Menu("Hide from MayDock",()=>{if(!SurfaceSettings.MayDockHiddenUtilities.Contains(id,StringComparer.OrdinalIgnoreCase))SurfaceSettings.MayDockHiddenUtilities.Add(id);app.ChangeSettings();}));
        if(GlassDockMenus)OrganizeGlassItemMenu(menu,Localization.Text(caption),"Appearance","Position","Hide from MayDock");
        PresentMenu(anchor,menu);
    }
    private string DockItemCaption(string id)
    {
        if(entries.FirstOrDefault(e=>ItemId(e).Equals(id,StringComparison.OrdinalIgnoreCase)) is {} entry)return ItemName(id,entry.Shortcut.Name);
        if(app.Settings.MayDockAppGroups.FirstOrDefault(g=>DockAppGroupPolicy.Identity(g).Equals(id,StringComparison.OrdinalIgnoreCase)) is {} group)return ItemName(id,group.Name);
        string fallback=id switch{"utility:start"=>"MayBi Start","utility:library"=>"Application library","utility:add"=>"Add item to MayDock","utility:recycle"=>"Recycle bin","utility:settings"=>"MayDock settings",_=>id};
        return ItemName(id,fallback);
    }
    private ContextMenu CreateDockMenu()
    {
        var menu=new ContextMenu();var add=new MenuItem{Header=Localization.Text("Add to MayDock")};
        add.Items.Add(Menu("Add installed app",()=>coordinator.PickApp(this,source:this)));add.Items.Add(Menu("Add file or application",()=>coordinator.PickFile(this,source:this)));add.Items.Add(Menu("Add folder",()=>coordinator.PickFolder(this,source:this)));menu.Items.Add(add);
        menu.Items.Add(Menu("New application folder",()=>coordinator.EditAppGroup(this,MayDockAppGroupKind.Folder)));
        menu.Items.Add(Menu("New launch set",()=>coordinator.EditAppGroup(this,MayDockAppGroupKind.LaunchSet)));
        menu.Items.Add(Menu("Manage app folders and launch sets",()=>coordinator.ManageAppGroups(this)));
        var utilities=new MenuItem{Header=Localization.Text("Utility icons")};
        foreach(var item in new[]{("utility:start","MayBi Start"),("utility:library","Application library"),("utility:add","Add item to MayDock"),("utility:recycle","Recycle bin"),("utility:settings","MayDock settings")})
        {
            string id=item.Item1;var toggle=new MenuItem{Header=Localization.Text(item.Item2),IsCheckable=true,IsChecked=!SurfaceSettings.MayDockHiddenUtilities.Contains(id,StringComparer.OrdinalIgnoreCase)&&(id!="utility:library"||app.Settings.MayDockLibraryEnabled),StaysOpenOnClick=true};
            toggle.Click+=(_,_)=>{if(toggle.IsChecked){SurfaceSettings.MayDockHiddenUtilities.RemoveAll(x=>x.Equals(id,StringComparison.OrdinalIgnoreCase));if(id=="utility:library")app.Settings.MayDockLibraryEnabled=true;}else if(!SurfaceSettings.MayDockHiddenUtilities.Contains(id,StringComparer.OrdinalIgnoreCase))SurfaceSettings.MayDockHiddenUtilities.Add(id);app.ChangeSettings();};utilities.Items.Add(toggle);
        }
        menu.Items.Add(utilities);
        menu.Items.Add(PanelOptionsMenu());
        menu.Items.Add(Menu("Edit multiple dock icons…",()=>DockSelectedCustomizationUi.Batch(this,app,SurfaceSettings,visibleOrder.Select(id=>(id,DockItemCaption(id))))));
        menu.Items.Add(Menu("Saved dock layouts…",()=>DockSelectedCustomizationUi.Layouts(this,app,SurfaceSettings)));
        menu.Items.Add(DockSelectedCustomizationUi.StageRestoreMenu(app,SurfaceSettings));
        var separate=new MenuItem{Header=Localization.Text("Separate running applications"),IsCheckable=true,IsChecked=SurfaceSettings.MayDockSeparateRunning};separate.Click+=(_,_)=>{SurfaceSettings.MayDockSeparateRunning=separate.IsChecked;app.ChangeSettings();};menu.Items.Add(separate);
        var running=new MenuItem{Header=Localization.Text("Show running applications"),IsCheckable=true,IsChecked=SurfaceSettings.MayDockShowRunning};running.Click+=(_,_)=>{SurfaceSettings.MayDockShowRunning=running.IsChecked;app.ChangeSettings();};menu.Items.Add(running);
        menu.Items.Add(new System.Windows.Controls.Separator());menu.Items.Add(Menu("MayDock settings",()=>coordinator.OpenSettings(this)));return menu;
    }
    private void OpenDockMenu(FrameworkElement anchor)
    {
        var menu=CreateDockMenu();
        if(GlassDockMenus)OrganizeGlassDockMenu(menu);
        PresentMenu(anchor,menu);
    }
    private void OpenAddMenu(FrameworkElement anchor)
    {
        var menu=new ContextMenu();menu.Items.Add(Menu("Add installed app",()=>coordinator.PickApp(this,source:this)));
        menu.Items.Add(Menu("Add file or application",()=>coordinator.PickFile(this,source:this)));menu.Items.Add(Menu("Add folder",()=>coordinator.PickFolder(this,source:this)));
        menu.Items.Add(Menu("New application folder",()=>coordinator.EditAppGroup(this,MayDockAppGroupKind.Folder)));
        menu.Items.Add(Menu("New launch set",()=>coordinator.EditAppGroup(this,MayDockAppGroupKind.LaunchSet)));
        menu.Items.Add(Menu("Manage app folders and launch sets",()=>coordinator.ManageAppGroups(this)));
        menu.Items.Add(new System.Windows.Controls.Separator());menu.Items.Add(Menu("MayDock settings",()=>coordinator.OpenSettings(this)));if(GlassDockMenus)OrganizeGlassItemMenu(menu,Localization.Text("Add item to MayDock"),"Manage app folders and launch sets","MayDock settings");PresentMenu(anchor,menu);
    }
    private void WindowMenu(FrameworkElement anchor,DockEntry entry)
    {
        var menu=new ContextMenu();string id=ItemId(entry);bool launchable=DockPinPolicy.Valid(entry.Shortcut);
        if(launchable)menu.Items.Add(Menu(entry.Windows.Length>0?"Open new instance":"Open",()=>coordinator.Open(entry.Shortcut)));
        if(entry.Windows.Length>1)
        {
            var windows=new MenuItem{Header=Localization.Format("{0} open windows",entry.Windows.Length)};
            foreach(var win in entry.Windows)
            {var window=win;var row=new MenuItem{Header=window.Title.Length>60?window.Title[..57]+"…":window.Title,ToolTip=window.Title};row.Click+=(_,_)=>coordinator.SelectWindow(window,genie:GenieAnchor(anchor));windows.Items.Add(row);}
            menu.Items.Add(windows);
        }
        else if(entry.Windows.Length==1)menu.Items.Add(Menu("Activate window",()=>coordinator.SelectWindow(entry.Windows[0],genie:GenieAnchor(anchor))));
        if(entry.Pinned)menu.Items.Add(Menu("Remove from MayDock",()=>coordinator.RemovePin(entry.Id,source:this)));
        else if(launchable)menu.Items.Add(Menu("Keep in MayDock",()=>coordinator.AddPin(entry.Shortcut,source:this)));
        if(launchable){menu.Items.Add(PersonalizeMenu(id,entry.Shortcut.Name,DockPinPolicy.IsFolder(entry.Shortcut)));menu.Items.Add(PositionMenu(id));menu.Items.Add(AddToGroupMenu(entry.Shortcut));
            string stageId=entry.Windows.FirstOrDefault(w=>DockPinPolicy.Valid(w.Shortcut)) is {} window?DockPinPolicy.Identity(window.Shortcut):id;
            if(entry.Windows.Length>0||entry.Shortcut.AppId!=null||entry.Shortcut.Target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))menu.Items.Add(DockSelectedCustomizationUi.StageMenu(app,SurfaceSettings,stageId));}
        string path=Environment.ExpandEnvironmentVariables(entry.Shortcut.Target);
        if(entry.Shortcut.AppId==null&&Path.IsPathFullyQualified(path)&&Path.GetDirectoryName(path) is {} directory&&Directory.Exists(directory))
            menu.Items.Add(Menu("Open containing folder",()=>coordinator.Open(new(){Name=Path.GetFileName(directory),Target=directory})));
        if(entry.Windows.Length==1)
        {
            menu.Items.Add(new System.Windows.Controls.Separator());menu.Items.Add(Menu("Minimize window",()=>coordinator.Minimize(entry.Windows[0],GenieAnchor(anchor))));menu.Items.Add(Menu("Close window",()=>coordinator.CloseWindow(entry.Windows[0])));menu.Items.Add(EndApplicationMenu(entry.Windows[0]));
        }
        else if(entry.Windows.Length>1)
        {
            var minimize=new MenuItem{Header=Localization.Text("Minimize window")};var close=new MenuItem{Header=Localization.Text("Close window")};var end=new MenuItem{Header=Localization.Text("End application")};
            foreach(var win in entry.Windows){var w=win;var m=new MenuItem{Header=w.Title};m.Click+=(_,_)=>coordinator.Minimize(w,GenieAnchor(anchor));minimize.Items.Add(m);var c=new MenuItem{Header=w.Title};c.Click+=(_,_)=>coordinator.CloseWindow(w);close.Items.Add(c);var terminate=EndApplicationMenu(w);terminate.Header=w.Title;end.Items.Add(terminate);}
            menu.Items.Add(new System.Windows.Controls.Separator());menu.Items.Add(minimize);menu.Items.Add(close);menu.Items.Add(end);
        }
        if(GlassDockMenus)OrganizeGlassItemMenu(menu,ItemName(id,entry.Shortcut.Name),"Appearance","Position","Add to app folder or launch set","MayStage application preference","Open containing folder");
        PresentMenu(anchor,menu);
    }
    private MenuItem EndApplicationMenu(DockWindow window)
    {
        var item=Menu("End application",()=>coordinator.EndApplication(window));
        item.ToolTip=Localization.Text("Forcibly ends this window's process. Unsaved changes in its windows will be lost.");
        item.IsEnabled=coordinator.Fixture||window.ProcessCreated!=0&&DockProcessTermination.Allowed(window.Pid,window.Path,Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        return item;
    }
    private void PresentMenu(FrameworkElement anchor,ContextMenu menu)
    {if(menu.CustomPopupPlacementCallback==null)menu.Placement=DockPlacement.InwardPopup(SurfaceSettings.MayDockEdge);CloseFolderTooltips();ClosePreview();openMenu=menu;menu.Closed+=(_,_)=>{if(ReferenceEquals(openMenu,menu))openMenu=null;};ShowMenu(anchor,menu);}
    private bool InsideSurface(Point point)=>point.X>=0&&point.Y>=0&&point.X<=surface.ActualWidth&&point.Y<=surface.ActualHeight;
    private int DropSlot(Point point,out double mark)
    {
        double axis=horizontal?point.X:point.Y;
        var slots=motionItems.Where(x=>x.Size>0).ToArray();
        double Center(DockMotionItem item)=>item.Center+(externalHover?item.CurrentOffset(horizontal):0);
        double Length(DockMotionItem item)=>item.Length+(externalHover?item.Size*(item.CurrentScale-1):0);
        int index=Array.FindIndex(slots,item=>axis<Center(item));
        if(index<0)index=slots.Length;
        mark=slots.Length==0?restLength/2:index==slots.Length?Center(slots[^1])+Length(slots[^1])/2:Center(slots[index])-Length(slots[index])/2;
        return index;
    }
    private void BeginExternalDrag(bool revealMagnification)
    {
        if(!dragOver){dragOver=true;if(!Dragging){Dragging=true;externalDragHeld=true;}ClosePreview();}
        externalHover=revealMagnification&&externalDragHeld;
    }
    private void DragOverDock(object sender,DragEventArgs e)
    {
        bool internalItem=e.Data.GetDataPresent(ItemFormat),files=e.Data.GetDataPresent(DataFormats.FileDrop),libraryPin=e.Data.GetDataPresent(MayDockLibraryWindow.PinDragFormat);
        e.Effects=internalItem?DragDropEffects.Move:files||libraryPin?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;
        var point=e.GetPosition(line);bool launcher=files&&e.Data.GetData(DataFormats.FileDrop) is string[] paths&&DockExternalDragPolicy.LauncherDrop(paths);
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
        _=DropSlot(e.GetPosition(line),out var axis);
        var location=line.TranslatePoint(horizontal?new Point(axis,0):new Point(0,axis),surface);
        var depth=Math.Max(18,restCross-8);
        dropMarker.Width=horizontal?3:depth;dropMarker.Height=horizontal?depth:3;
        Canvas.SetLeft(dropMarker,horizontal?location.X-1.5:location.X+(restCross-depth)/2);
        Canvas.SetTop(dropMarker,horizontal?location.Y+(restCross-depth)/2:location.Y-1.5);
        dropMarker.Visibility=Visibility.Visible;
        if(appTarget!=null||groupTarget!=null&&member!=null||e.Data.GetDataPresent(DataFormats.FileDrop)&&OverLibrary(e.GetPosition(line)))dropMarker.Visibility=Visibility.Collapsed;
        // Auto-scroll while holding a drag at either end of a dense dock.
        double position=horizontal?e.GetPosition(surface).X:e.GetPosition(surface).Y,length=horizontal?surface.ActualWidth:surface.ActualHeight;
        double delta=position<24?-8:position>length-24?8:0;
        if(delta!=0){if(horizontal)scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset+delta);else scroll.ScrollToVerticalOffset(scroll.VerticalOffset+delta);}
    }
    private void EndExternalDrag()
    {
        if(fileDropTarget!=null){fileDropTarget.Root.Background=Brushes.Transparent;fileDropTarget=null;}
        if(!dragOver)return;
        dragOver=false;externalHover=false;if(externalDragHeld){externalDragHeld=false;Dragging=false;}dropMarker.Visibility=Visibility.Collapsed;
        UpdateMagnification(!Dragging&&IsMouseOver?Mouse.GetPosition(line):null);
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
            dragging=Dragging=true;suppress();
            try{ClosePreview();DockDragGhost.Run(button,new DataObject(ItemFormat,id),DragDropEffects.Move,artwork,()=>UpdateMagnification(null));}
            finally{dragging=Dragging=false;armed=false;EndExternalDrag();UpdateMagnification(IsMouseOver?Mouse.GetPosition(line):null);}
            e.Handled=true;
        };
    }
    protected override void BeforeHide(){pendingMouseActivation=null;if(openMenu!=null)openMenu.IsOpen=false;CloseFolderTooltips();ClosePreview();hovered=null;if(fileDropTarget!=null){fileDropTarget.Root.Background=Brushes.Transparent;fileDropTarget=null;}dragOver=externalDragHeld=externalHover=false;Dragging=false;dropMarker.Visibility=Visibility.Collapsed;UpdateMagnification(null,true);}
    internal override void DisposeSurface(){BeforeHide();windowPreview?.Dispose();windowPreview=null;base.DisposeSurface();}
    internal sealed class DockTile
    {
        private readonly MayDockWindow? owner;
        private readonly IMayDockSurfaceSettings settings;
        private readonly string? sampleCaption;
        private readonly Settings themeSettings;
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
        internal DockTile(MayDockWindow owner,DockEntry entry,double size,bool names)
            :this(owner,owner.app.Settings,owner.SurfaceSettings,entry,size,names,null) { }

        internal DockTile(Settings draft,IMayDockSurfaceSettings settings,DockEntry sample,double size,string caption)
            :this(null,draft,settings,sample,size,settings.MayDockShowNames,caption) { }

        private DockTile(MayDockWindow? owner,Settings themeSettings,IMayDockSurfaceSettings settings,DockEntry entry,double size,bool names,string? sampleCaption)
        {
            this.owner=owner;this.themeSettings=themeSettings;this.settings=settings;this.sampleCaption=sampleCaption;Entry=entry;
            bool horizontal=DockPlacement.Horizontal(settings.MayDockEdge);
            double width=size+(horizontal?4:10),height=size+(horizontal?10:4)+(names?15:0);
            string indicatorStyle=settings.MayDockIndicatorStyle;
            if(entry.Windows.Length>1&&owner?.unread.ContainsKey(entry.Id)==true)indicatorStyle="Count";
            if(indicatorStyle=="Count")
            {
                double countWidth=DockPanelOptions.CountWidth(settings);
                if(horizontal){width=Math.Max(width,countWidth+4);height+=DockPanelOptions.CountHeight(settings)-2;}
                else width+=countWidth-2;
            }
            string id=ItemId(entry),caption=owner?.ItemName(id,entry.Shortcut.Name)??sampleCaption??entry.Shortcut.Name;
            Root=owner?.CreateButton(caption,width,height,IsActiveToggleTarget)??CreateTileButton(caption,width,height,horizontal,settings.MayDockSpacing);
            var stack=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            iconHost=new Grid{Width=size,Height=size};
            var lifted=new Grid{RenderTransform=hop};
            iconHost.Children.Add(lifted);
            lifted.Children.Add(attention);Panel.SetZIndex(attention,2);
            bool rounded=settings.MayDockIconStyle!="Original";
            var frame=DockIconVisual.Create(size,rounded,entry.Shortcut.Target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||entry.Shortcut.AppId!=null?"nav-launch":"folder",MayFinderAppearance.Ink);
            Artwork=frame;lifted.Children.Add(frame);if(owner!=null)owner.idleArtwork[Root]=frame;var appearance=DockAppearancePolicy.Get(settings,id);DockAppearancePolicy.ApplyArtwork(frame,appearance,horizontal);
            if(indicatorStyle=="Halo")
            {
                halo=new Border{CornerRadius=new(9),Visibility=Visibility.Collapsed,IsHitTestVisible=false};
                lifted.Children.Add(halo);
            }
            count=UI.Text("",10,MayFinderAppearance.Ink);count.FontWeight=FontWeights.SemiBold;
            var badge=new Border{CornerRadius=new(7),Background=MayFinderAppearance.Surface,BorderBrush=MayFinderAppearance.Line,BorderThickness=new(.7),Padding=new(4,1,4,1),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Child=count};lifted.Children.Add(badge);count.Text="";badge.Visibility=Visibility.Collapsed;CountBadge=badge;
            var edge=settings.MayDockEdge;
            indicator=new Border{Width=horizontal?8:2,Height=horizontal?2:8,Margin=edge switch{"Top"=>new(0,0,0,4),"Left"=>new(0,0,4,0),"Right"=>new(4,0,0,0),_=>new(0,4,0,0)},CornerRadius=new(1),Background=MayFinderAppearance.Muted,Opacity=0,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            if(indicatorStyle=="Count")
            {
                edgeCount=UI.Text("",9,MayFinderAppearance.Ink);edgeCount.FontWeight=FontWeights.SemiBold;edgeCount.HorizontalAlignment=HorizontalAlignment.Center;edgeCount.VerticalAlignment=VerticalAlignment.Center;
                indicator.Child=edgeCount;indicator.Background=MayFinderAppearance.Surface;indicator.BorderThickness=new(.8);
            }
            TextBlock? name=null;
            if(names){name=UI.Text(caption,9,MayFinderAppearance.Ink);name.TextAlignment=TextAlignment.Center;name.TextTrimming=TextTrimming.CharacterEllipsis;name.TextWrapping=TextWrapping.NoWrap;name.Width=size;}
            if(horizontal)
            {
                if(edge=="Top"){if(name!=null)stack.Children.Add(name);stack.Children.Add(indicator);stack.Children.Add(iconHost);}
                else{stack.Children.Add(iconHost);stack.Children.Add(indicator);if(name!=null)stack.Children.Add(name);}
                Root.Content=stack;MotionItem=new(Root,iconHost,size,edge);
            }
            else
            {
                stack.Children.Add(iconHost);if(name!=null)stack.Children.Add(name);
                var side=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
                if(edge=="Left")side.Children.Add(indicator);side.Children.Add(stack);if(edge=="Right")side.Children.Add(indicator);
                Root.Content=side;MotionItem=new(Root,side,size+(names?15:0),edge);
            }
            if(owner==null)return;
            owner.motionItems.Add(MotionItem);
            Root.Click+=(_,_)=>{if(!suppressClick)owner.Activate(this);suppressClick=false;};
            Root.MouseEnter+=(_,_)=>owner.SchedulePreview(this);Root.MouseLeave+=(_,_)=>owner.LeavePreview(this);
            Root.PreviewMouseRightButtonUp+=(_,e)=>{owner.WindowMenu(Root,Entry);e.Handled=true;};
            if(DockPinPolicy.Valid(entry.Shortcut))owner.WireDrag(Root,id,frame,()=>suppressClick=true,()=>suppressClick=false);
            bool artworkReady=false,artworkPending=false;
            Root.Loaded+=async(_,_)=>{if(artworkReady||artworkPending)return;artworkPending=true;try
            {
                BitmapSource? source=null;if(DockPersonalization.Icon(settings,id) is {} custom)source=await DockFiles.Icon(custom,256);
                bool customArtwork=source!=null;
                if(source==null&&appearance.FolderStyle!="Mosaic"&&DockPinPolicy.IsFolder(entry.Shortcut)){DockAppearancePolicy.FolderArtwork(frame,appearance.FolderStyle,size);DockAppearancePolicy.ApplyArtwork(frame,appearance,horizontal);artworkReady=true;return;}
                source??=await MayDockLibraryIcons.GetAsync(entry.Shortcut,256,entry.Pinned?null:entry.Windows.FirstOrDefault()?.Path);
                if(source!=null&&Root.IsLoaded)
                {
                    bool shared=owner.app.Settings.MayDockSharedAppIcons&&DockIconVisual.SharedAppEligible(entry.Shortcut,customArtwork,appearance);
                    DockIconVisual.SetImage(frame,source,size,rounded,shared);DockAppearancePolicy.ApplyArtwork(frame,appearance,horizontal);DockIconVisual.SetIdle(frame,owner.iconsIdle,0);artworkReady=true;
                }
            }catch{}finally{artworkPending=false;}};
        }
        private bool IsActiveToggleTarget(DockWindowIdentity foreground)=>settings.MayDockClickMinimize&&Entry.Windows.Length==1&&
            foreground.Matches(Entry.Windows[0]);

        private Border CountBadge{get;}
        private (int Count,bool Active,bool Preview,string Caption,Color? Accent,int Unread,bool Attention)? lastVisual;
        internal void Update(DockEntry item,IntPtr foreground)
        {
            Entry=item;int n=item.Windows.Length;bool active=item.Windows.Any(w=>w.Handle==foreground);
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
            if(edgeCount!=null&&settings.MayDockIndicatorStyle!="Count")
            {
                indicator.Width=DockPanelOptions.CountWidth(settings);indicator.Height=DockPanelOptions.CountHeight(settings);
                indicator.CornerRadius=new(indicator.Height/2);indicator.Opacity=1;
                if(halo!=null)halo.Visibility=Visibility.Collapsed;
            }
            var accent=ThemePalette.LiveAccentBrush(ThemeSurface.Dock,themeSettings);
            Brush highlight=Accessibility.HighContrast?SystemColors.HighlightBrush:accent;
            attention.Background=highlight;attention.Visibility=flash?Visibility.Visible:Visibility.Collapsed;
            if(!flash||themeSettings.ReduceMotion)
            {
                hop.BeginAnimation(TranslateTransform.XProperty,null);hop.BeginAnimation(TranslateTransform.YProperty,null);
            }
            CountBadge.Background=messages>0?highlight:MayFinderAppearance.Surface;
            count.Foreground=messages==0?MayFinderAppearance.Ink:Accessibility.HighContrast?SystemColors.HighlightTextBrush:UI.ContrastText(accent.Color.ToString());
            count.Text=messages>0?DockAttention.Label(messages):n>1?n.ToString():"";
            CountBadge.Visibility=messages>0||n>1&&edgeCount==null?Visibility.Visible:Visibility.Collapsed;
            ToolTipService.SetIsEnabled(Root,n==0||!settings.MayDockHoverPreviews);owner?.SetTooltip(Root,caption+(n>0?" · "+Localization.Format("{0} open windows",n):""));
            UI.Named(Root,caption);
        }
    }
    internal sealed class DockMotionItem
    {
        internal FrameworkElement Element{get;}
        internal double Size{get;}
        internal double Center,Length,FrameScale=1,FrameOpacity=1,TargetScale=1,ReflowOffset;
        private readonly TranslateTransform translate=new();
        private readonly ScaleTransform scale=new(1,1);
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

internal static class DockMotionMath
{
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
