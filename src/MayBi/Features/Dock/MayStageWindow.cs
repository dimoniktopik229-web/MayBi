using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Threading;

namespace MayBi;

// Each visible card is a native compositor relationship, not a capture loop.
// Nothing is copied here; the stills for rounded corners and stacks are in MayStageWindow.Stack.cs.
internal sealed class NativeDockThumbnail:IDisposable
{
    private IntPtr thumbnail;
    private Rect appliedDestination=Rect.Empty;
    private bool hidden=true;
    internal bool Active=>thumbnail!=IntPtr.Zero;
    internal bool Rendered {get;private set;}
    internal int PropertyWrites {get;private set;}
    internal Rect LastFit {get;private set;}
    internal Size SourceSize {get;private set;}
    internal NativeDockThumbnail(IntPtr destination,IntPtr source)
    {destinationWindow=destination;sourceWindow=source;if(destination!=IntPtr.Zero&&source!=IntPtr.Zero&&DwmRegisterThumbnail(destination,source,out var handle)==0)thumbnail=handle;}
    // The bands above and below the main picture, used only when the corners stay free.
    private IntPtr upper,lower;
    private readonly IntPtr destinationWindow,sourceWindow;
    private int appliedCorner;
    private Size appliedSource;
    // The compositor can only draw rectangles. With a corner size the picture is drawn as a cross that leaves its four
    // corners free, so that a rounded frame below shows there.
    internal bool Update(Rect target,double corner=0)
    {
        if(thumbnail==IntPtr.Zero||target.Width<1||target.Height<1){Hide();return false;}
        if(DwmQueryThumbnailSourceSize(thumbnail,out var size)!=0||size.Width<1||size.Height<1){Hide();return false;}
        SourceSize=new(size.Width,size.Height);var fit=Fit(target,size.Width,size.Height);LastFit=fit;
        var destination=new Rect(new Point(Math.Round(fit.Left),Math.Round(fit.Top)),new Point(Math.Round(fit.Right),Math.Round(fit.Bottom)));
        int c=(int)Math.Ceiling(corner);if(c<1||destination.Width<=2*c||destination.Height<=2*c)c=0;
        // DWM keeps the source live itself. A caption, focus or inventory
        // refresh does not require resending unchanged compositor properties.
        if(Rendered&&destination==appliedDestination&&c==appliedCorner&&SourceSize==appliedSource)return true;
        if(MayFinderGlass.Measure)PropertyWrites++;
        if(c>0&&upper==IntPtr.Zero&&DwmRegisterThumbnail(destinationWindow,sourceWindow,out var above)==0)upper=above;
        if(c>0&&lower==IntPtr.Zero&&DwmRegisterThumbnail(destinationWindow,sourceWindow,out var below)==0)lower=below;
        if(upper==IntPtr.Zero||lower==IntPtr.Zero)c=0;
        bool updated=Part(thumbnail,destination,new(destination.X,destination.Y+c,destination.Width,destination.Height-2*c));
        if(c>0)updated&=Part(upper,destination,new(destination.X+c,destination.Y,destination.Width-2*c,c))&Part(lower,destination,new(destination.X+c,destination.Bottom-c,destination.Width-2*c,c));
        else foreach(var band in new[]{upper,lower})Off(band);
        if(updated){Rendered=true;hidden=false;appliedDestination=destination;appliedCorner=c;appliedSource=SourceSize;}else Hide();return updated;
    }
    private bool Part(IntPtr picture,Rect whole,Rect part)
    {
        double x=SourceSize.Width/whole.Width,y=SourceSize.Height/whole.Height;
        static Native.Rect Whole(double l,double t,double r,double b)=>new(){Left=(int)Math.Round(l),Top=(int)Math.Round(t),Right=(int)Math.Round(r),Bottom=(int)Math.Round(b)};
        var properties=new Properties{Flags=1|2|4|8|16,Destination=Whole(part.Left,part.Top,part.Right,part.Bottom),
            Source=Whole((part.Left-whole.Left)*x,(part.Top-whole.Top)*y,(part.Right-whole.Left)*x,(part.Bottom-whole.Top)*y),Opacity=255,Visible=true};
        return DwmUpdateThumbnailProperties(picture,ref properties)==0;
    }
    private static bool Off(IntPtr picture)
    {if(picture==IntPtr.Zero)return true;var properties=new Properties{Flags=8,Visible=false};return DwmUpdateThumbnailProperties(picture,ref properties)==0;}
    internal static Rect Fit(Rect area,int width,int height)
    {
        double scale=Math.Min(area.Width/Math.Max(1,width),area.Height/Math.Max(1,height));
        double w=width*scale,h=height*scale;return new(area.X+(area.Width-w)/2,area.Y+(area.Height-h)/2,w,h);
    }
    internal void Hide()
    {Rendered=false;if(thumbnail!=IntPtr.Zero&&!hidden){if(MayFinderGlass.Measure)PropertyWrites++;var properties=new Properties{Flags=8,Visible=false};hidden=DwmUpdateThumbnailProperties(thumbnail,ref properties)==0&Off(upper)&Off(lower);}}
    public void Dispose()
    {
        foreach(var part in new[]{thumbnail,upper,lower})if(part!=IntPtr.Zero)DwmUnregisterThumbnail(part);
        thumbnail=upper=lower=IntPtr.Zero;
    }
    [StructLayout(LayoutKind.Sequential)]private struct SizeNative{public int Width,Height;}
    [StructLayout(LayoutKind.Sequential)]private struct Properties
    {
        public uint Flags;public Native.Rect Destination,Source;public byte Opacity;
        [MarshalAs(UnmanagedType.Bool)]public bool Visible;
        [MarshalAs(UnmanagedType.Bool)]public bool SourceClientAreaOnly;
    }
    [DllImport("dwmapi.dll")]private static extern int DwmRegisterThumbnail(IntPtr destination,IntPtr source,out IntPtr thumbnail);
    [DllImport("dwmapi.dll")]private static extern int DwmUnregisterThumbnail(IntPtr thumbnail);
    [DllImport("dwmapi.dll")]private static extern int DwmQueryThumbnailSourceSize(IntPtr thumbnail,out SizeNative size);
    [DllImport("dwmapi.dll")]private static extern int DwmUpdateThumbnailProperties(IntPtr thumbnail,ref Properties properties);
}

// Keep a single non-layered compositor destination for all previews, but give
// it the union of just the individual card shapes. The space between cards
// is genuinely outside the HWND (and not an opaque or input-blocking rail).
internal sealed partial class MayStageWindow:DockSurface
{
    internal const double CardGap=12,ShadowRoom=18,ShadowTop=10,PageWidth=104,PageHeight=27,ActiveChipSize=32;
    private StageLook look=StageLook.Default;
    internal StageLook Look=>look;
    private readonly Dictionary<IntPtr,long> recentUse=[];
    private long recentClock;
    private readonly StackPanel root=new(){HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
    private readonly Grid cardHost=new();
    private readonly Canvas groupFrames=new(){IsHitTestVisible=false};
    private readonly Canvas cards=new();
    private readonly Border pageBar;
    private readonly TextBlock total;
    private readonly StackPanel pageDots;
    private readonly Button previous,next;
    private readonly StageCardButton activeButton;
    private readonly Border activeBadge;
    private readonly Grid activeBadgeContent;
    private DockWindow? activeEntry;
    private readonly Dictionary<IntPtr,StageCard> visual=[];
    private readonly Dictionary<IntPtr,NativeDockThumbnail> thumbnails=[];
    private readonly Dictionary<IntPtr,(DockWindow Window,Size Size)> sourceSizes=[];
    private DockWindow[] entries=[];
    private IntPtr active;
    private string signature="";
    private string presentationSignature="";
    private string contourSignature="";
    private string groupFrameSignature="";
    private Geometry contour=Geometry.Empty;
    private int page;
    private int[] pageStarts=[0];
    private bool queued,closed;
    private DockWindowIdentity beforeMouseActivation;
    private DockWindowPress nativeMousePress;
    private DockWindowIdentity confirmedActivation;
    private DockWindowIdentity nativeTarget;
    private bool nativeTargetIsChip;
    private long mouseActivationTime;
    private long mousePressTime;
    internal int DiagnosticNativePressCount {get;private set;}
    internal int WindowCount=>entries.Length-(activeEntry!=null?1:0);
    internal bool HasStageContent=>entries.Length>0||activeEntry!=null;
    internal int NativeThumbnailCount=>thumbnails.Values.Count(t=>t.Active&&t.Rendered);
    internal int VisibleCardCount=>visual.Count;
    // The live pictures on the cards, in pixels of this window, for the flight in the quick setup.
    internal IEnumerable<(IntPtr Window,Rect At)> SetupCards()=>thumbnails.Where(t=>t.Value.Rendered).Select(t=>(t.Key,t.Value.LastFit));
    internal int DiagnosticPropertyWrites=>coordinator.Fixture?thumbnails.Values.Sum(t=>t.PropertyWrites):0;
    internal FrameworkElement? DiagnosticCardRoot(IntPtr source)=>coordinator.Fixture&&visual.TryGetValue(source,out var card)?card.Root:null;
    internal FrameworkElement? DiagnosticActiveChip(IntPtr source)=>coordinator.Fixture&&activeEntry?.Handle==source?activeButton:null;
    protected override Geometry SurfaceContour()=>contour;
    internal void CaptureMouseActivation(IntPtr messageInfo)
    {
        // Only a left-button activation belongs to a Stage card press. A
        // right-click menu or another surface must not supply its identity.
        beforeMouseActivation=((messageInfo.ToInt64()>>16)&0xffff) is 0x201 or 0x203?DockWindowCatalog.Identity(Native.GetForegroundWindow()):default;
        mouseActivationTime=Environment.TickCount64;
        StageClickTrace.Press("activate-message",new WindowInteropHelper(this).Handle,default,beforeMouseActivation);
    }
    internal void ObserveForeground(IntPtr foreground)
    {
        var surface=new WindowInteropHelper(this).Handle;
        // A different actual foreground invalidates the previous confirmed
        // activation, including another window belonging to the same PID.
        if(foreground!=IntPtr.Zero&&foreground!=surface&&foreground!=confirmedActivation.Handle)confirmedActivation=default;
        ObserveStageMenuForeground(foreground,surface);
    }
    internal void ConfirmSelection(DockWindow window,DockWindowActionStatus status)
    {
        if(status==DockWindowActionStatus.Activated&&DockWindowCatalog.Valid(window)&&!Native.IsIconic(window.Handle)&&Native.GetForegroundWindow()==window.Handle)
            confirmedActivation=new(window.Handle,window.Pid);
        else if(confirmedActivation.Matches(window))confirmedActivation=default;
    }
    private readonly record struct ClickTarget(DockWindow Window,bool IsChip);
    private ClickTarget? CardAt(IntPtr clientPoint)
    {
        long packed=clientPoint.ToInt64();var dpi=VisualTreeHelper.GetDpi(this);
        var point=new Point((short)(packed&0xffff)/dpi.DpiScaleX,(short)((packed>>16)&0xffff)/dpi.DpiScaleY);
        if(!IsVisible||!MayFinderGlass.Contains(this,point))return null;
        foreach(var card in visual.Values)
        {
            if(!card.Root.IsLoaded)continue;
            var origin=card.Root.TranslatePoint(new Point(0,0),this);
            if(new Rect(origin.X,origin.Y,card.Root.ActualWidth,card.Root.ActualHeight).Contains(point))return new(card.Window,false);
        }
        if(activeEntry is {} selected&&activeButton.IsLoaded&&activeButton.IsVisible)
        {
            var origin=activeButton.TranslatePoint(new Point(0,0),this);
            if(new Rect(origin.X,origin.Y,activeButton.ActualWidth,activeButton.ActualHeight).Contains(point))return new(selected,true);
        }
        return null;
    }
    internal bool CaptureMouseDown(IntPtr surface,IntPtr position)
    {
        CloseStageMenu();
        CancelNativePress();
        var before=Environment.TickCount64-mouseActivationTime<=250?beforeMouseActivation:default;
        beforeMouseActivation=default;
        var live=DockWindowCatalog.Identity(Native.GetForegroundWindow());
        ObserveForeground(live.Handle);
        if(CardAt(position) is not {} card){StageClickTrace.Press("native-down-miss",surface,default,live);return false;}
        nativeTarget=new(card.Window.Handle,card.Window.Pid);
        nativeTargetIsChip=card.IsChip;
        nativeMousePress=DockWindowPress.Capture(surface,live,before,confirmedActivation);
        BeginNativeDrag(surface,position);
        mousePressTime=Environment.TickCount64;
        Pressing=true;
        var tracking=new MouseTrack{Size=Marshal.SizeOf<MouseTrack>(),Flags=2,Window=surface};TrackMouseEvent(ref tracking);
        StageClickTrace.Press("native-down",surface,nativeTarget,live,nativeMousePress.Foreground);
        // No ButtonBase capture or keyboard focus on a physically pressed
        // surface. Only the native release over this exact task can commit.
        return true;
    }
    internal bool CaptureMouseUp(IntPtr surface,IntPtr position)
    {
        if(nativeTarget.Handle==IntPtr.Zero)return false;
        var press=nativeMousePress;var target=nativeTarget;bool chip=nativeTargetIsChip;var card=CardAt(position);
        bool grouped=CompleteNativeDrag(card?.Window);CancelNativePress();
        if(grouped)return true;
        bool selected=card is {} hit&&target.Matches(hit.Window)&&chip==hit.IsChip;
        StageClickTrace.Press(selected?"native-up":"native-up-cancel",surface,target,DockWindowCatalog.Identity(Native.GetForegroundWindow()),press.Foreground);
        if(selected)
        {
            if(coordinator.Fixture)DiagnosticNativePressCount++;
            SelectTarget(card!.Value.Window,chip,press);
        }
        return true;
    }
    internal void TrackNativePress(IntPtr position,bool leftDown)
    {
        if(TrackGroupDrag(position,leftDown))return;
        if(nativeTarget.Handle!=IntPtr.Zero&&(!leftDown||CardAt(position) is not {} card||!nativeTarget.Matches(card.Window)||nativeTargetIsChip!=card.IsChip))CancelNativePress();
    }
    internal void CancelNativePress()
    {
        if(nativeTarget.Handle==IntPtr.Zero)return;
        nativeTarget=default;nativeTargetIsChip=false;nativeMousePress=default;Pressing=false;EndNativeDrag();
    }
    private void SelectTarget(DockWindow window,bool activeChip,DockWindowPress press)
    {
        if(activeChip)coordinator.SelectActiveStageWindow(window,press);
        else if(ToggleCollection(window))return;
        else coordinator.SelectWindow(window,true,press);
    }
    [StructLayout(LayoutKind.Sequential)]private struct MouseTrack {public int Size;public uint Flags;public IntPtr Window;public uint HoverTime;}
    [DllImport("user32.dll")]private static extern bool TrackMouseEvent(ref MouseTrack tracking);
    private DockWindowPress BeginCardPress()
    {
        var surface=new WindowInteropHelper(this).Handle;
        var before=Environment.TickCount64-mousePressTime<=250&&nativeMousePress.Surface==surface?nativeMousePress.Foreground:
            Environment.TickCount64-mouseActivationTime<=250?beforeMouseActivation:default;
        nativeMousePress=default;beforeMouseActivation=default;
        var live=DockWindowCatalog.Identity(Native.GetForegroundWindow());ObserveForeground(live.Handle);
        var press=DockWindowPress.Capture(surface,live,before,confirmedActivation);
        StageClickTrace.Press("wpf-down",surface,default,live,press.Foreground);
        return press;
    }
    internal bool DiagnosticTransparentGap()
    {
        if(!coordinator.Fixture||cards.Children.Count<2)return false;
        var first=cards.Children.OfType<FrameworkElement>().OrderBy(Canvas.GetTop).First();
        var origin=first.TranslatePoint(new Point(0,0),this);
        return !MayFinderGlass.Contains(this,new Point(origin.X+first.ActualWidth/2,origin.Y+first.ActualHeight+CardGap/2));
    }
    internal Point? DiagnosticThumbnailPoint(IntPtr source)
    {
        if(!coordinator.Fixture||!thumbnails.TryGetValue(source,out var thumbnail)||!thumbnail.Rendered)return null;
        var r=thumbnail.LastFit;var dpi=VisualTreeHelper.GetDpi(this);
        return PointToScreen(new((r.X+r.Width*.88)/dpi.DpiScaleX,(r.Y+r.Height*.79)/dpi.DpiScaleY));
    }
    internal MayStageWindow(MayDockCoordinator coordinator,App app,IMayDockSurfaceSettings? surfaceSettings=null):base(coordinator,app,false,7,false,surfaceSettings)
    {
        Title="MayStage";Background=Brushes.Transparent;
        pageBar=CreateNavigation(Page,out previous,out next,out total,out pageDots);
        pageBar.Visibility=Visibility.Collapsed;
        activeBadgeContent=new Grid();
        activeBadge=CreateActiveBadge(activeBadgeContent);
        activeButton=new StageCardButton(this){Width=ActiveChipSize,Height=ActiveChipSize,Content=activeBadge,Padding=new(0),BorderThickness=new(0),Background=Brushes.Transparent,Cursor=Cursors.Hand,HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch,Visibility=Visibility.Collapsed};
        activeButton.Template=new ControlTemplate(typeof(Button)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))};
        activeButton.Click+=(_,_)=>{if(activeEntry is {} selected)SelectTarget(selected,true,activeButton.ClickPress??new DockWindowPress(new WindowInteropHelper(this).Handle,default));};
        activeButton.Unloaded+=(_,_)=>activeButton.CancelPress();
        cardHost.Children.Add(groupFrames);cardHost.Children.Add(cards);
        root.Children.Add(cardHost);root.Children.Add(pageBar);root.Children.Add(activeButton);
        // On a canvas: a window one pixel too narrow would otherwise cut the shadows along the cards.
        Content=new Canvas{Children={root}};
        PreviewMouseWheel+=(_,e)=>{Page(e.Delta<0?1:-1);e.Handled=true;};
        IsVisibleChanged+=(_,_)=>{if(IsVisible){MayFinderGlass.QueueShape(this);QueueNative();}else{CloseStageMenu();ReleaseThumbnails();}};
        SizeChanged+=(_,_)=>QueueNative();
        SourceInitialized+=(_,_) =>
        {
            var handle=new WindowInteropHelper(this).Handle;
            EnableCompositedClient(handle);
            HwndSource.FromHwnd(handle)?.AddHook(CompositionChanged);
            QueueNative();
        };
        InitializeCollections();
        Configure();
    }
    internal static Border CreateNavigation(Action<int> page,out Button previous,out Button next,out TextBlock total)
        =>CreateNavigation(page,out previous,out next,out total,out _);
    internal static Border CreateNavigation(Action<int> page,out Button previous,out Button next,out TextBlock total,out StackPanel dots)
    {
        previous=Icons.Button("back","Previous windows",()=>page(-1),false,24);
        next=Icons.Button("chevron-right","Next windows",()=>page(1),false,24);
        var navigation=new DockPanel{Margin=new(3,0,3,0),LastChildFill=true};
        DockPanel.SetDock(previous,Dock.Left);DockPanel.SetDock(next,Dock.Right);navigation.Children.Add(previous);navigation.Children.Add(next);
        total=UI.Text("",11,MayFinderAppearance.Muted);total.TextAlignment=TextAlignment.Center;total.VerticalAlignment=VerticalAlignment.Center;
        // A few pages read best as dots; many pages fall back to "3/9".
        dots=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Visibility=Visibility.Collapsed,IsHitTestVisible=false};
        var center=new Grid();center.Children.Add(total);center.Children.Add(dots);
        navigation.Children.Add(center);
        return new Border{Width=PageWidth,Height=PageHeight,HorizontalAlignment=HorizontalAlignment.Center,CornerRadius=new(10),BorderThickness=new(.7),BorderBrush=MayFinderAppearance.Line,Background=CardMaterial,Child=navigation};
    }
    internal const int MaximumPageDots=5;
    internal static void ShowPages(TextBlock total,StackPanel dots,int page,int pages)
    {
        total.Text=$"{page+1}/{pages}";
        bool useDots=pages>1&&pages<=MaximumPageDots;
        dots.Visibility=useDots?Visibility.Visible:Visibility.Collapsed;
        total.Visibility=useDots?Visibility.Hidden:Visibility.Visible;
        if(!useDots){dots.Children.Clear();return;}
        while(dots.Children.Count>pages)dots.Children.RemoveAt(dots.Children.Count-1);
        while(dots.Children.Count<pages)dots.Children.Add(new Border{Height=5,CornerRadius=new(2.5),Margin=new(2,0,2,0)});
        for(int i=0;i<pages;i++)
        {
            var dot=(Border)dots.Children[i];bool current=i==page;
            dot.Width=current?13:5;
            dot.Background=current?ActiveOutline:MayFinderAppearance.Muted;
            dot.Opacity=current?1:.55;
        }
        AutomationPropertiesName(total,dots,page,pages);
    }
    private static void AutomationPropertiesName(TextBlock total,StackPanel dots,int page,int pages)
        =>System.Windows.Automation.AutomationProperties.SetName(dots,Localization.Format("Page {0} of {1}",page+1,pages));

    internal static Border CreateActiveBadge(UIElement content)
        =>new(){CornerRadius=new(9),BorderThickness=new(1),Background=CardMaterial,BorderBrush=ActiveOutline,Child=content};

    // Frozen brushes are shared until contrast, theme or glass settings change.
    private static string materialKey="";
    private static Brush? cardMaterial,previewMaterial,cardEdge,previewOutlineMaterial,activeOutline;
    private static Brush Frozen(Brush brush){if(brush.CanFreeze&&!brush.IsFrozen)brush.Freeze();return brush;}
    private static void RefreshMaterials()
    {
        string key=$"{Accessibility.HighContrast}/{Motion.SimplifyEffects}/{App.Current?.Settings?.MayFinderStyle}/{MayFinderAppearance.Light}/{GlassTransparency.Level()}/{GlassTransparency.PaletteKey()}";
        if(key==materialKey&&cardMaterial!=null)return;
        materialKey=key;
        cardMaterial=Frozen(Accessibility.HighContrast?SystemColors.WindowBrush:MayFinderAppearance.Light?UI.Brush("#F0F4F6"):GlassTransparency.Apply(UI.Brush("#EE20272F"),minimumAlpha:.65));
        previewMaterial=Frozen(Accessibility.HighContrast?SystemColors.WindowBrush:MayFinderAppearance.Light?UI.Brush("#DDE5EA"):GlassTransparency.Apply(UI.Brush("#151B21"),minimumAlpha:.65));
        cardEdge=Frozen(Accessibility.HighContrast?SystemColors.WindowTextBrush:MayFinderAppearance.Light?UI.Brush("#C7D2DA"):UI.Brush("#507E8B96"));
        previewOutlineMaterial=Frozen(Accessibility.HighContrast?SystemColors.WindowTextBrush:MayFinderAppearance.Light?UI.Brush("#94A4B0"):GlassTransparency.Apply(UI.Brush("#A78997A2"),minimumAlpha:.6));
        activeOutline=Frozen(Accessibility.HighContrast?SystemColors.HighlightBrush:MayFinderAppearance.Light?UI.Brush("#356A85"):GlassTransparency.Apply(UI.Brush("#8AC7D7")));
    }
    private static Brush CardMaterial{get{RefreshMaterials();return cardMaterial!;}}
    private static Brush PreviewMaterial{get{RefreshMaterials();return previewMaterial!;}}
    private static Brush CardEdge{get{RefreshMaterials();return cardEdge!;}}
    private static Brush PreviewOutlineMaterial{get{RefreshMaterials();return previewOutlineMaterial!;}}
    private static Brush ActiveOutline{get{RefreshMaterials();return activeOutline!;}}
    private static void EnableCompositedClient(IntPtr handle)
    {
        // The Stage must remain a regular HWND for DWM thumbnails. A full
        // client frame lets the WPF contour blend with the desktop instead of
        // exposing the HWND's opaque pixels around each rounded card.
        var margins=new FrameMargins{Left=-1,Right=-1,Top=-1,Bottom=-1};
        DwmExtendFrameIntoClientArea(handle,ref margins);
    }
    private static IntPtr CompositionChanged(IntPtr handle,int message,IntPtr wparam,IntPtr lparam,ref bool handled)
    {
        if(message==0x31E)EnableCompositedClient(handle); // WM_DWMCOMPOSITIONCHANGED
        return IntPtr.Zero;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct FrameMargins { public int Left,Right,Top,Bottom; }
    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr handle,ref FrameMargins margins);
    internal void Configure()
    {
        // Privacy/material changes must not leave an older live drag surface.
        CancelNativePress();
        if(!MayStagePolicy.Stacks(app.Settings,SurfaceSettings)){collectionHover?.Stop();pendingCollection="";expandedCollections.Clear();}
        look=StageLook.From(app.Settings);
        if(MayStagePolicy.Order(app.Settings,SurfaceSettings)!="Recent")recentUse.Clear();
        total.Foreground=MayFinderAppearance.Muted;
        MayFinderAppearance.Apply(pageBar);pageBar.Background=CardMaterial;pageBar.BorderBrush=CardEdge;
        activeBadge.Background=CardMaterial;activeBadge.BorderBrush=ActiveOutline;
        Rebuild();MayFinderGlass.Apply(this);
    }
    internal void SetWindows(DockWindow[] all,IntPtr foreground)
    {
        // Retain a window's position on a page while its caption or active
        // state changes. New windows append; closed windows disappear.
        var s=SurfaceSettings;
        // Foreground changes publish before the asynchronous catalog refresh.
        // Re-read native state here so a restored/minimized app never keeps the
        // previous catalog's opposite state during that fast path.
        var current=coordinator.Fixture?all:all.Select(DockWindowCatalog.RefreshState).OfType<DockWindow>().ToArray();
        string targetMonitor=s.MayStageMonitor.Length==0?"":coordinator.ResolveDisplay(s.MayStageMonitor).Id;
        var chosen=current.Where(w=>MayStagePolicy.Shows(app.Settings,s,w)&&(targetMonitor.Length==0||w.Monitor.Equals(targetMonitor,StringComparison.OrdinalIgnoreCase))).ToArray();
        var map=chosen.ToDictionary(w=>w.Handle);var stable=entries.Where(w=>map.ContainsKey(w.Handle)).Select(w=>map[w.Handle]).ToList();
        foreach(var item in chosen)if(!stable.Any(x=>x.Handle==item.Handle))stable.Add(item);
        if(MayStagePolicy.Order(app.Settings,SurfaceSettings)=="Recent")
        {
            // Most recently used windows come first, the way Stage Manager
            // keeps the previous app within reach. Pinned and priority rules still lead.
            var task=coordinator.Fixture?foreground:DockWindowCatalog.ResolveTaskForeground(stable,foreground);
            if(task!=IntPtr.Zero&&stable.Any(w=>w.Handle==task)&&(!recentUse.TryGetValue(task,out var stamp)||stamp!=recentClock))recentUse[task]=++recentClock;
            foreach(var gone in recentUse.Keys.Where(h=>!stable.Any(w=>w.Handle==h)).ToArray())recentUse.Remove(gone);
            stable=RecentOrder(stable,recentUse).ToList();
        }
        entries=DockAppearancePolicy.StageOrder(s,stable);active=coordinator.Fixture?foreground:DockWindowCatalog.ResolveTaskForeground(entries,foreground);Rebuild();
    }
    internal static DockWindow[] RecentOrder(IEnumerable<DockWindow> windows,IReadOnlyDictionary<IntPtr,long> used)
        =>windows.OrderByDescending(w=>used.TryGetValue(w.Handle,out var stamp)?stamp:0).ToArray();
    private void Page(int step)
    {int updated=Math.Clamp(page+step,0,pageStarts.Length-1);if(updated==page)return;page=updated;Rebuild();}
    private void Rebuild()
    {
        var s=SurfaceSettings;double available=AvailableLength(s.MayStageMonitor,false);
        look=StageLook.From(app.Settings);
        var selected=ActivePreviewToHide(entries,active,coordinator.ResolveDisplay(s.MayStageMonitor).Id,s.MayStageHideActive);
        UpdateActiveChip(selected);
        var previewEntries=PresentCollections(entries.Where(w=>selected==null||w.Handle!=selected.Handle).ToArray());
        bool chip=selected!=null;
        double availableForCards=Math.Max(1,available-(chip?ActiveChipSize+CardGap:0)-PageHeight-CardGap);
        double availableWidth=AvailableLength(s.MayStageMonitor,true);
        double maxSize=MayStagePolicy.AdaptiveSize(Math.Min(s.MayStagePreviewSize,availableWidth),availableForCards,Math.Min(previewEntries.Length,s.MayStageMaxCards),app.Settings.MayStageAutoSize);
        double groupWidth=Math.Min(availableWidth,Math.Max(272,maxSize*1.65+2*GroupPadding+GroupCardGap));
        double groupPreviewSize=Math.Max(1,Math.Min(maxSize*.82,(groupWidth-2*GroupPadding-GroupCardGap)/2));
        var windowGroups=previewEntries.Select(VisibleCollection).ToArray();
        var dimensions=previewEntries.Select((window,index)=>
        {
            var size=sourceSizes.TryGetValue(window.Handle,out var known)&&SameSource(known.Window,window)
                ?known.Size:new Size(window.SourceWidth,window.SourceHeight);
            bool beside=windowGroups[index]!=null,collapsed=Collapsed(window);
            double cardHeight=beside?Math.Max(1,availableForCards-GroupPadding-GroupHeaderHeight):availableForCards;
            bool pinnedTitle=s.MayStageShowWindowTitle||beside||collapsed;int stacked=collapsed?collections[window.Handle].Windows.Length:0;
            var layout=CardLayout.Create(beside?groupPreviewSize:maxSize,s.MayStageEdge=="Left",size.Width,size.Height,cardHeight-CardLayout.Room(maxSize,stacked),true);
            return layout with{Stack=collapsed,StackCount=stacked,GroupFrame=beside,TitleOnHover=!pinnedTitle&&look.TitlesOnHover,TitleWidth=beside?Math.Min(112,(groupWidth-2*GroupPadding-GroupCardGap)/2):128};
        }).ToArray();
        foreach(var stale in sourceSizes.Keys.Where(h=>!entries.Any(w=>w.Handle==h)).ToArray())sourceSizes.Remove(stale);
        var rows=StageRows(dimensions,windowGroups,groupWidth,s.MayStageMaxCards);
        pageStarts=PaginateRows(rows,availableForCards,s.MayStageMaxCards);
        int pages=pageStarts.Length;page=Math.Clamp(page,0,pages-1);
        int rowStart=pageStarts[page],rowEnd=page+1<pages?pageStarts[page+1]:rows.Length;
        int start=rowStart<rows.Length?rows[rowStart].Start:0,end=rowEnd<rows.Length?rows[rowEnd].Start:previewEntries.Length;
        bool navigation=pages>1;pageBar.Visibility=navigation?Visibility.Visible:Visibility.Collapsed;
        ShowPages(total,pageDots,page,pages);previous.IsEnabled=page>0;next.IsEnabled=page+1<pages;
        var shown=previewEntries.Skip(start).Take(end-start).ToArray();var layouts=dimensions.Skip(start).Take(shown.Length).ToArray();
        if(openMenu!=null&&!shown.Any(menuWindow.Matches))CloseStageMenu();
        bool left=s.MayStageEdge=="Left";
        var layoutPage=PlaceStageRows(rows[rowStart..rowEnd],dimensions,left,Math.Max(chip?ActiveChipSize:1,navigation?PageWidth:1));
        string geometryKey=string.Join("|",layouts.Select((d,i)=>$"{d.PreviewWidth:R},{d.PreviewHeight:R},{d.Width:R},{d.Height:R},{layoutPage.Positions[i].X:R},{layoutPage.Positions[i].Y:R}/{d.ShowTitle}/{d.TitleOnHover}/{d.StackCount}/{d.GroupFrame}"))+
            $"/{s.MayStageEdge}/{navigation}/{chip}/{look}/"+string.Join("|",layoutPage.Groups.Select(g=>$"{g.Bounds}"));
        string presentationKey=$"{s.MayStageLivePreviews}/{MayFinderAppearance.EffectiveStyle}/{Accessibility.HighContrast}/{GlassTransparency.PaletteKey(app.Settings)}/{app.Settings.GlassOpacity}/{look}";
        string key=string.Join("|",shown.Select(w=>w.Handle.ToInt64()+":"+w.Pid))+geometryKey+"/"+presentationKey+"/"+CollectionPresentationKey(shown);
        if(key!=signature)
        {
            bool retainPresentation=presentationKey==presentationSignature;signature=key;presentationSignature=presentationKey;
            // Keep compositor registrations for retained windows while their
            // measured ratio or layout changes; avoid a blank preview flash.
            foreach(var stale in thumbnails.Keys.Where(h=>!shown.Any(w=>w.Handle==h)||visual.TryGetValue(h,out var old)&&shown.Any(w=>w.Handle==h&&w.Pid!=old.Window.Pid)).ToArray()){thumbnails[stale].Dispose();thumbnails.Remove(stale);}
            foreach(var stale in visual.Keys.Where(h=>!shown.Any(w=>w.Handle==h)).ToArray())
            {cards.Children.Remove(visual[stale].Root);visual.Remove(stale);}
            for(int i=0;i<shown.Length;i++)
            {
                var window=shown[i];
                if(!visual.TryGetValue(window.Handle,out var card)||card.Window.Pid!=window.Pid)
                {
                    if(card!=null)cards.Children.Remove(card.Root);
                    card=new StageCard(this,window,layouts[i]);visual[window.Handle]=card;
                    cards.Children.Add(card.Root);
                }
                else card.Configure(window,layouts[i],!retainPresentation);
                // Canvas placement keeps unchanged card roots in the visual tree.
                card.Root.TabIndex=i;
                Canvas.SetLeft(card.Root,layoutPage.Positions[i].X);Canvas.SetTop(card.Root,layoutPage.Positions[i].Y);
            }
        }
        foreach(var window in shown)visual[window.Handle].Update(window,active==window.Handle);
        double width=layoutPage.Width;
        double previewHeight=layoutPage.Height+(navigation?CardGap+PageHeight:0);
        double height=Math.Max(1,previewHeight+(chip?ActiveChipSize+(previewHeight>0?CardGap:0):0));
        activeButton.HorizontalAlignment=left?HorizontalAlignment.Left:HorizontalAlignment.Right;
        activeButton.Margin=new(0,previewHeight>0?CardGap:0,0,0);
        root.Width=width;root.Margin=new(ShadowRoom,ShadowTop,ShadowRoom,0);cardHost.Height=layoutPage.Height;
        pageBar.Margin=new(0,CardGap,0,0);
        string frameKey=geometryKey+"/"+presentationKey+"/"+string.Join("|",layoutPage.Groups.Select(g=>$"{g.Group.Id}/{g.Group.Name}/{g.Group.Windows.Length}"));
        if(frameKey!=groupFrameSignature){groupFrameSignature=frameKey;RenderGroupFrames(layoutPage.Groups);}
        // Unused width and the space between separate groups stay click-through.
        if(geometryKey!=contourSignature)
        {
            contourSignature=geometryKey;var shape=new GeometryGroup{FillRule=FillRule.Nonzero};
            void Add(Rect rect,double radius){rect.X+=ShadowRoom;rect.Y+=ShadowTop;shape.Children.Add(new RectangleGeometry(rect,radius,radius));}
            foreach(var group in layoutPage.Groups)Add(group.Bounds,10);
            for(int i=0;i<layouts.Length;i++)
            {
                var layout=layouts[i];var location=layoutPage.Positions[i];
                Rect Shift(Rect rect)=>new(rect.X+location.X,rect.Y+location.Y,rect.Width,rect.Height);
                // The outline ring sits one pixel outside the preview frame.
                Add(Shift(layout.Outline),look.Radius+1);
                if(!layout.GroupFrame&&!Accessibility.HighContrast)Add(Shift(layout.Shade),look.Radius+ShadowRoom);
                if(!Accessibility.HighContrast)foreach(var layer in layout.Layers)Add(Shift(CardLayout.Shadow(layer)),look.Radius+ShadowRoom);
                Add(Shift(layout.Badge),look.BadgeRadius);
                foreach(var layer in layout.Layers)Add(Shift(layer),look.Radius);
                if(layout.ShowTitle&&layout.Title.Width>0)Add(Shift(layout.Title),look.TitleRadius);
            }
            if(navigation)Add(new((width-PageWidth)/2,previewHeight-PageHeight,PageWidth,PageHeight),10);
            if(chip)Add(new(left?0:width-ActiveChipSize,height-ActiveChipSize,ActiveChipSize,ActiveChipSize),9);
            shape.Freeze();contour=shape;MayFinderGlass.QueueShape(this);
        }
        var previousPlacement=DesiredPixels;
        Layout(s.MayStageMonitor,s.MayStageEdge,width+2*ShadowRoom,height+ShadowTop);
        if(s.MayStageVisibility=="Smart"&&previousPlacement!=DesiredPixels)coordinator.RequestStageVisibility();
        if(openMenu!=null&&!Monitor.Equals(menuMonitor,StringComparison.OrdinalIgnoreCase))CloseStageMenu();
        QueueNative();
    }
    internal static DockWindow? ActivePreviewToHide(IEnumerable<DockWindow> windows,IntPtr foreground,string monitor,bool enabled)
        =>enabled?windows.FirstOrDefault(w=>w.Handle==foreground&&!w.Minimized&&w.Monitor.Equals(monitor,StringComparison.OrdinalIgnoreCase)):null;
    private void UpdateActiveChip(DockWindow? selected)
    {
        var previous=activeEntry;activeEntry=selected;activeButton.Visibility=selected!=null?Visibility.Visible:Visibility.Collapsed;
        if(selected==null){if(previous!=null)activeButton.CancelPress();return;}
        string label=Localization.Text("Minimize active window");activeButton.ToolTip=$"{label}\n{selected.Name}";UI.Named(activeButton,$"{label} · {selected.Name}");
        if(previous is {} prior&&prior.Handle==selected.Handle&&prior.Pid==selected.Pid)return;
        activeButton.CancelPress();activeBadgeContent.Children.Clear();
        var icon=new Grid{Width=22,Height=22,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        icon.Children.Add(Icons.Create("screen",19,MayFinderAppearance.Ink));activeBadgeContent.Children.Add(icon);
        // A small minus marker makes this distinct from a full preview card.
        activeBadgeContent.Children.Add(new Border{Width=9,Height=3,CornerRadius=new(1.5),Background=ActiveOutline,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(0,0,2,2)});
        _=LoadActiveIcon(selected,icon);
    }
    private async System.Threading.Tasks.Task LoadActiveIcon(DockWindow window,Grid icon)
    {
        try{var image=await AppIconCache.GetAsync(window.Shortcut,64);if(image!=null&&activeEntry is {} current&&current.Handle==window.Handle&&current.Pid==window.Pid&&activeBadgeContent.Children.Contains(icon)){icon.Children.Clear();icon.Children.Add(new Image{Source=image,Width=22,Height=22});}}catch{}
    }
    internal static int[] Paginate(IReadOnlyList<CardLayout> layouts,double available,int maximum)
        =>PaginateRows(layouts.Select((layout,index)=>new StageRow(index,1,layout.Width,layout.Height,null)).ToArray(),available,maximum);
    private void QueueNative()
    {
        if(!SurfaceSettings.MayStageLivePreviews){ReleaseThumbnails();return;}if(queued||closed||!IsVisible)return;queued=true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{queued=false;if(!closed&&IsVisible)UpdateNative();}));
    }
    private void UpdateNative()
    {
        if(!SurfaceSettings.MayStageLivePreviews){ReleaseThumbnails();return;}var destination=new WindowInteropHelper(this).Handle;if(destination==IntPtr.Zero)return;
        foreach(var stale in thumbnails.Keys.Where(h=>!visual.ContainsKey(h)).ToArray()){thumbnails[stale].Dispose();thumbnails.Remove(stale);}
        double dpi=VisualTreeHelper.GetDpi(this).DpiScaleX,dpiY=VisualTreeHelper.GetDpi(this).DpiScaleY;
        bool resize=false;
        foreach(var (hwnd,card) in visual)
        {
            if(MayStagePolicy.Private(app.Settings,card.Window)){if(thumbnails.Remove(hwnd,out var privatePreview))privatePreview.Dispose();card.PreviewAvailable(false);continue;}
            if(!MayStageLiveSource(card.Window))
            {if(thumbnails.Remove(hwnd,out var stale))stale.Dispose();card.PreviewAvailable(false);continue;}
            if(!thumbnails.TryGetValue(hwnd,out var native))
            {native=new(destination,hwnd);if(native.Active)thumbnails[hwnd]=native;else{native.Dispose();card.PreviewAvailable(false);continue;}}
            try
            {
                var origin=card.Preview.TranslatePoint(new(0,0),this);
                double width=card.Preview.ActualWidth,height=card.Preview.ActualHeight;
                bool available=native.Update(new(origin.X*dpi,origin.Y*dpiY,width*dpi,height*dpiY),look.Radius*Math.Max(dpi,dpiY));card.PreviewAvailable(available);
                if(!available&&card.Preview.ActualWidth>=1&&card.Preview.ActualHeight>=1)
                {native.Dispose();thumbnails.Remove(hwnd);continue;} // retry a failed relationship at the next catalog/geometry refresh
                if(available&&native.SourceSize.Width>0&&native.SourceSize.Height>0&&(!sourceSizes.TryGetValue(hwnd,out var known)||known.Size!=native.SourceSize||!SameSource(known.Window,card.Window)))
                {sourceSizes[hwnd]=(card.Window,native.SourceSize);resize=true;}
            }
            catch(InvalidOperationException){card.PreviewAvailable(false);}
        }
        UpdateStills();
        if(resize)Rebuild();
    }
    internal static bool SameSource(DockWindow a,DockWindow b)=>a.Pid==b.Pid&&a.SourceWidth==b.SourceWidth&&a.SourceHeight==b.SourceHeight&&a.Minimized==b.Minimized;
    private static bool MayStageLiveSource(DockWindow window)
        =>!window.Minimized&&DockWindowCatalog.Valid(window)&&!Native.IsIconic(window.Handle)&&
            (!GetWindowDisplayAffinity(window.Handle,out var affinity)||affinity==0);
    [DllImport("user32.dll")]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowDisplayAffinity(IntPtr window,out uint affinity);
    private void ReleaseThumbnails(){foreach(var thumb in thumbnails.Values)thumb.Dispose();thumbnails.Clear();foreach(var card in visual.Values)card.PreviewAvailable(false);ReleaseStills();}
    protected override void OnHideStarted()=>CloseStageMenu();
    protected override void BeforeHide(){CloseStageMenu();foreach(var card in visual.Values)card.Root.CancelPress();activeButton.CancelPress();CancelNativePress();beforeMouseActivation=default;nativeMousePress=default;confirmedActivation=default;ReleaseThumbnails();}
    internal override void DisposeSurface(){closed=true;collectionHover?.Stop();CancelNativePress();ReleaseThumbnails();base.DisposeSurface();}
    internal void WindowMenu(StageCard card)
    {
        var window=card.Window;var menu=new ContextMenu{Placement=DockPlacement.InwardPopup(SurfaceSettings.MayStageEdge)};
        void Item(string name,Action action){var item=new MenuItem{Header=Localization.Text(name)};item.Click+=(_,_)=>{CloseStageMenu();action();};menu.Items.Add(item);}
        Item("Open window",()=>coordinator.SelectWindow(window));Item("Minimize window",()=>coordinator.Minimize(window));
        menu.Items.Add(WindowPins.Item(app,window,close:CloseStageMenu));
        AppendCollectionMenu(menu,window);
        AppendArrangeMenu(menu,window);
        if(DockPinPolicy.Valid(window.Shortcut)){Item("Keep in MayDock",()=>coordinator.AddPin(window.Shortcut,source:this));menu.Items.Add(DockSelectedCustomizationUi.StageMenu(app,SurfaceSettings,DockPinPolicy.Identity(window.Shortcut)));}
        menu.Items.Add(DockSelectedCustomizationUi.StageRestoreMenu(app,SurfaceSettings));
        Item("MayStage settings",()=>coordinator.OpenStageSettings(this));
        Item("Close window",()=>coordinator.CloseWindow(window));
        PresentStageMenu(card,menu);
    }
    // The app badge is just outside the thumbnail rectangle. DWM paints on
    // top of WPF, so overlapping visual pixels would otherwise lose the icon.
    internal readonly record struct CardLayout(double Size,bool BadgeLeft,double PreviewWidth,double PreviewHeight,bool ShowTitle,bool Stack=false)
    {
        internal double TitleWidth {get;init;}=128;
        internal bool GroupFrame {get;init;}
        internal bool TitleOnHover {get;init;}
        // The mockup lifts every window of a stack by a fifteenth of the card, up and towards the desktop.
        internal const double CaptionGap=11;
        internal int StackCount {get;init;}=3;
        internal static double Step(double size)=>Math.Clamp(Math.Round(size*.067),8,18);
        internal static double Room(double size,int windows)=>windows<2?0:Step(size)*Math.Min(2,windows-1);
        private double Lift=>Stack?Room(Size,StackCount):0;
        internal double LayerStep=>Step(Size);
        internal static CardLayout Create(double size,bool left,double sourceWidth,double sourceHeight,double availableHeight,bool title=false)
        {
            if(sourceWidth<=0||sourceHeight<=0){sourceWidth=16;sourceHeight=10;}
            double badge=Math.Clamp(Math.Round(size*.126),28,36),limit=Math.Max(1,availableHeight-badge-CaptionGap);
            double factor=Math.Min(size/Math.Max(sourceWidth,sourceHeight),limit/sourceHeight);
            return new(size,left,sourceWidth*factor,sourceHeight*factor,title);
        }
        internal double Width=>Math.Max(PreviewWidth+Lift,ShowTitle?Math.Max(TitleWidth,BadgeSize):BadgeSize);
        internal double BadgeSize=>Math.Clamp(Math.Round(Size*.126),28,36);
        internal double Height=>PreviewHeight+CaptionGap+BadgeSize+Lift;
        internal Rect Frame=>new(BadgeLeft?0:Width-PreviewWidth,Lift,PreviewWidth,PreviewHeight);
        internal Rect Outline{get{var bounds=Frame;bounds.Inflate(1,1);return bounds;}}
        internal Rect Shade=>Shadow(Frame);
        internal static Rect Shadow(Rect picture)=>new(picture.X-ShadowRoom,picture.Y-ShadowTop,picture.Width+2*ShadowRoom,picture.Height+ShadowTop+ShadowRoom);
        internal Rect Badge=>new(BadgeLeft?0:Width-BadgeSize,PreviewHeight+CaptionGap+Lift,BadgeSize,BadgeSize);
        internal Rect Title=>new(BadgeLeft?BadgeSize+5:0,PreviewHeight+CaptionGap+Lift,Math.Max(0,Width-BadgeSize-5),BadgeSize);
        internal Rect[] Layers=>Stack?Enumerable.Range(1,Math.Clamp(StackCount-1,1,2)).Reverse().Select(Layer).ToArray():[]; // the farthest first
        private Rect Layer(int depth){var front=Frame;front.Offset((BadgeLeft?1:-1)*depth*LayerStep,-depth*LayerStep);return front;}
    }
    internal sealed class StageCard
    {
        private readonly MayStageWindow? owner;
        private readonly IMayDockSurfaceSettings settings;
        private readonly FrameworkElement? sampleBody;
        private readonly TextBlock windowTitle;
        private readonly Border pinBadge=WindowPins.Badge();
        private readonly Border badge;
        private readonly Border marker;
        private readonly StackPanel fallback;
        private readonly Canvas content;
        private readonly Border titleBackground;
        private readonly Border previewOutline;
        private readonly Border[] layers;
        private readonly Border shade,edge,count;
        private readonly Border[] dims;
        private Brush? still;
        private bool live;
        private readonly TextBlock countText;
        private readonly Grid caption=new();
        private readonly Grid mini,largeIcon;
        private readonly TextBlock unavailable;
        private readonly StackPanel? mockPreview;
        private bool isActive,updated,highlighted,bare;
        private StageLook look;
        internal DockWindow Window {get;private set;}
        internal CardLayout Dimensions {get;private set;}
        internal StageCardButton Root {get;}
        internal Border Preview {get;}
        internal StageCard(MayStageWindow owner,DockWindow window,CardLayout dimensions)
            :this(owner,owner.SurfaceSettings,window,dimensions,null,null,owner.look) { }

        internal StageCard(IMayDockSurfaceSettings settings,DockWindow sample,CardLayout dimensions,FrameworkElement sampleBody,ImageSource icon,StageLook? look=null)
            :this(null,settings,sample,dimensions,sampleBody,icon,look??StageLook.Default) { }

        private StageCard(MayStageWindow? owner,IMayDockSurfaceSettings settings,DockWindow window,CardLayout dimensions,FrameworkElement? sampleBody,ImageSource? sampleIcon,StageLook look)
        {
            this.owner=owner;this.settings=settings;this.sampleBody=sampleBody;this.look=look;Window=window;Dimensions=dimensions;
            double size=dimensions.PreviewWidth;content=new Canvas{Width=dimensions.Width,Height=dimensions.Height};
            void Place(FrameworkElement element,Rect rectangle)
            {element.Width=rectangle.Width;element.Height=rectangle.Height;Canvas.SetLeft(element,rectangle.X);Canvas.SetTop(element,rectangle.Y);content.Children.Add(element);}
            dims=new[]{.28,.14}.Select(dark=>new Border{Background=Brushes.Black,Opacity=dark}).ToArray();
            layers=dims.Select(dim=>new Border{Background=CardMaterial,BorderBrush=EdgeLight,BorderThickness=new(1),CornerRadius=new(look.Radius),Visibility=Visibility.Collapsed,Child=dim,Effect=Accessibility.HighContrast?null:Shadow()}).ToArray();
            foreach(var layer in layers)content.Children.Add(layer);
            // A soft shadow and a hair-thin light edge under the picture.
            shade=new Border{Background=Brushes.Black,IsHitTestVisible=false,Effect=Shadow()};
            edge=new Border{BorderBrush=EdgeLight,BorderThickness=new(1),IsHitTestVisible=false};
            Place(shade,Under(dimensions.Frame));Place(edge,dimensions.Outline);
            Preview=new Border{Background=PreviewMaterial,CornerRadius=new(look.Radius),ClipToBounds=true};
            fallback=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
            largeIcon=new Grid{Width=29,Height=29};largeIcon.Children.Add(Icons.Create("screen",22,MayFinderAppearance.Muted));fallback.Children.Add(largeIcon);
            bool privatePreview=owner!=null&&MayStagePolicy.Private(owner.app.Settings,window);
            unavailable=UI.Caption(privatePreview?"Private preview":settings.MayStageLivePreviews?"Preview unavailable":"Live preview disabled",11,MayFinderAppearance.Muted);unavailable.Margin=new(0,5,0,0);fallback.Children.Add(unavailable);Preview.Child=fallback;
            if(owner?.coordinator.Headless==true)
            {
                var mock=new StackPanel{Margin=new(9)};mock.Children.Add(UI.Caption("Synthetic preview",10,Brushes.White));
                mock.Children.Add(new Border{Height=6,Width=size*.38,HorizontalAlignment=HorizontalAlignment.Left,Background=UI.Brush("#A9D0D8"),CornerRadius=new(3),Margin=new(0,9,0,0)});
                mock.Children.Add(new Border{Height=6,Width=size*.55,HorizontalAlignment=HorizontalAlignment.Left,Background=UI.Brush("#5E7D89"),CornerRadius=new(3),Margin=new(0,6,0,0)});
                var details=new Grid{Margin=new(0,8,0,0)};details.ColumnDefinitions.Add(new());details.ColumnDefinitions.Add(new());details.ColumnDefinitions.Add(new());for(int i=0;i<3;i++){var cell=new Border{Height=24,CornerRadius=new(4),Background=UI.Brush(i==0?"#4F7182":"#314C5D"),Margin=new(0,0,4,0)};Grid.SetColumn(cell,i);details.Children.Add(cell);}mock.Children.Add(details);
                mockPreview=mock;Preview.Child=privatePreview?fallback:mock;
            }
            Place(Preview,dimensions.Frame);
            // DWM draws above WPF inside Frame. Keep this outline just outside it.
            previewOutline=new Border{BorderBrush=PreviewOutlineMaterial,BorderThickness=new(1),IsHitTestVisible=false};
            Place(previewOutline,dimensions.Outline);
            windowTitle=UI.Text(window.Title,16,MayFinderAppearance.Ink);windowTitle.FontFamily=MayDockMenuLook.CardFont;windowTitle.FontWeight=FontWeights.Bold;windowTitle.TextWrapping=TextWrapping.NoWrap;windowTitle.TextTrimming=TextTrimming.CharacterEllipsis;windowTitle.VerticalAlignment=VerticalAlignment.Center;windowTitle.Margin=new(3,0,0,0);
            countText=UI.Text("",13,Brushes.White);countText.FontFamily=MayDockMenuLook.CardFont;countText.FontWeight=FontWeights.Bold;countText.VerticalAlignment=VerticalAlignment.Center;countText.HorizontalAlignment=HorizontalAlignment.Center;
            count=new Border{Child=countText,MinWidth=22,Height=22,Padding=new(6,0,6,0),CornerRadius=new(11),Background=UI.Brush("#2EFFFFFF"),Margin=new(8,0,0,0),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,Visibility=Visibility.Collapsed};
            caption.ColumnDefinitions.Add(new(){Width=GridLength.Auto});caption.ColumnDefinitions.Add(new(){Width=GridLength.Auto});caption.HorizontalAlignment=dimensions.BadgeLeft?HorizontalAlignment.Left:HorizontalAlignment.Right;
            Grid.SetColumn(count,1);caption.Children.Add(windowTitle);caption.Children.Add(count);
            titleBackground=new Border{CornerRadius=new(look.TitleRadius),Background=CardMaterial,BorderBrush=CardEdge,BorderThickness=new(.7),Child=caption};
            Place(titleBackground,dimensions.Title);
            var badgeLayout=new Grid();mini=new Grid{Width=dimensions.BadgeSize-4,Height=dimensions.BadgeSize-4,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            mini.Children.Add(Icons.Create("screen",17,MayFinderAppearance.Ink));badgeLayout.Children.Add(mini);
            marker=new Border{Width=6,Height=6,CornerRadius=new(3),Background=ActiveOutline,VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,0,2,2),Visibility=Visibility.Collapsed};badgeLayout.Children.Add(marker);
            badgeLayout.Children.Add(pinBadge);
            badge=new Border{CornerRadius=new(look.BadgeRadius),Background=CardMaterial,BorderBrush=CardEdge,BorderThickness=new(.8),Child=badgeLayout};Place(badge,dimensions.Badge);
            Root=new StageCardButton(owner){Content=content,Background=Brushes.Transparent,BorderThickness=new(0),Padding=new(0),Width=dimensions.Width,Height=dimensions.Height,HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch,Cursor=Cursors.Hand};
            var template=new ControlTemplate(typeof(Button)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))};Root.Template=template;
            if(owner!=null)
            {
                Root.Click+=(_,_)=>owner.SelectTarget(Window,false,Root.ClickPress??new DockWindowPress(new WindowInteropHelper(owner).Handle,default));Root.PreviewMouseRightButtonUp+=(_,e)=>{owner.WindowMenu(this);e.Handled=true;};
                Root.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Apps||e.Key==Key.F10&&Keyboard.Modifiers==ModifierKeys.Shift){owner.WindowMenu(this);e.Handled=true;}};
                Root.MouseEnter+=(_,_)=>{UpdateOutline(true);owner.HoverCollection(Window);owner.RefreshStill(Window);};Root.MouseLeave+=(_,_)=>UpdateOutline(Root.IsKeyboardFocused);
                Root.GotKeyboardFocus+=(_,_)=>UpdateOutline(true);Root.LostKeyboardFocus+=(_,_)=>UpdateOutline(Root.IsMouseOver);
                Root.Unloaded+=(_,_)=>Root.CancelPress();
                Root.Loaded+=async(_,_)=>{try{var source=await AppIconCache.GetAsync(window.Shortcut,64);if(source!=null&&Root.IsLoaded){mini.Children.Clear();mini.Children.Add(new Image{Source=source,Width=Dimensions.BadgeSize-4,Height=Dimensions.BadgeSize-4});largeIcon.Children.Clear();largeIcon.Children.Add(new Image{Source=source,Width=29,Height=29});}}catch{}};
            }
            if(sampleIcon!=null)
            {
                mini.Children.Clear();mini.Children.Add(new Image{Source=sampleIcon,Width=dimensions.BadgeSize-4,Height=dimensions.BadgeSize-4});
                largeIcon.Children.Clear();largeIcon.Children.Add(new Image{Source=sampleIcon,Width=29,Height=29});
            }
            Configure(window,dimensions,true);
            Update(window,false);
        }
        internal void Configure(DockWindow window,CardLayout dimensions,bool materialChanged)
        {
            if(owner!=null&&owner.look!=look){look=owner.look;updated=false;Dimensions=default;}
            ApplyLook();
            // A surviving HWND keeps its Button, artwork and compositor link.
            // Count/adaptive-size/group changes only reposition existing parts.
            if(Dimensions!=dimensions||!updated)
            {
                Dimensions=dimensions;content.Width=Root.Width=dimensions.Width;content.Height=Root.Height=dimensions.Height;
                static void Position(FrameworkElement element,Rect rectangle)
                {element.Width=rectangle.Width;element.Height=rectangle.Height;Canvas.SetLeft(element,rectangle.X);Canvas.SetTop(element,rectangle.Y);}
                Position(Preview,dimensions.Frame);Position(badge,dimensions.Badge);Position(titleBackground,dimensions.Title);
                count.Visibility=dimensions.Stack?Visibility.Visible:Visibility.Collapsed;countText.Text=dimensions.StackCount.ToString();
                caption.HorizontalAlignment=dimensions.BadgeLeft?HorizontalAlignment.Left:HorizontalAlignment.Right;
                windowTitle.MaxWidth=Math.Max(0,dimensions.Title.Width-(dimensions.Stack?36:0)-6);Position(shade,Under(dimensions.Frame));Position(edge,dimensions.Outline);
                Preview.Clip=Rounded(dimensions.Frame.Size,look.Radius);
                edge.Visibility=shade.Visibility=dimensions.GroupFrame||Accessibility.HighContrast?Visibility.Collapsed:Visibility.Visible;
                titleBackground.Visibility=dimensions.ShowTitle?Visibility.Visible:Visibility.Collapsed;
                var rectangles=dimensions.Layers;
                for(int i=0;i<layers.Length;i++){layers[i].Visibility=i<rectangles.Length?Visibility.Visible:Visibility.Collapsed;if(i<rectangles.Length)Position(layers[i],rectangles[i]);}
                mini.Width=mini.Height=dimensions.BadgeSize-4;
                foreach(var image in mini.Children.OfType<Image>())image.Width=image.Height=dimensions.BadgeSize-4;
                if(mockPreview!=null)
                {
                    if(mockPreview.Children[1] is Border first)first.Width=dimensions.PreviewWidth*.38;
                    if(mockPreview.Children[2] is Border second)second.Width=dimensions.PreviewWidth*.55;
                }
            }
            bool privatePreview=owner!=null&&MayStagePolicy.Private(owner.app.Settings,window);
            Preview.Child=privatePreview?fallback:settings.MayStageLivePreviews&&sampleBody!=null?sampleBody:mockPreview??(FrameworkElement)fallback;
            if(materialChanged)
            {
                for(int i=0;i<layers.Length;i++)if(i>=pictures.Length||pictures[i]==null)layers[i].Background=CardMaterial;
                unavailable.Foreground=MayFinderAppearance.Muted;
            }
            // The icon and the name stand on the wallpaper itself; inside a group frame they stand on the frame.
            bool plate=Accessibility.HighContrast,framed=dimensions.GroupFrame;
            badge.Background=titleBackground.Background=plate?CardMaterial:Brushes.Transparent;badge.BorderThickness=new(plate?.8:0);titleBackground.BorderThickness=new(plate?.7:0);titleBackground.BorderBrush=CardEdge;
            windowTitle.Foreground=plate||framed?MayFinderAppearance.Ink:Brushes.White;
            caption.Effect=plate||framed?null:new System.Windows.Media.Effects.DropShadowEffect{Color=Colors.Black,Opacity=.8,BlurRadius=5,ShadowDepth=1,Direction=270};
            updated=false;
            UpdateOutline(highlighted);
        }
        // A drawing in Settings keeps only the thumbnail: no program mark, no name strip, no second outline.
        internal void Bare(){bare=true;badge.Visibility=titleBackground.Visibility=previewOutline.Visibility=Visibility.Collapsed;Preview.Background=Brushes.Transparent;}
        private void ApplyLook()
        {
            shade.CornerRadius=Preview.CornerRadius=new(look.Radius);edge.CornerRadius=new(look.Radius+1);
            foreach(var dim in dims)dim.CornerRadius=new(Math.Max(0,look.Radius-1));
            titleBackground.CornerRadius=new(look.TitleRadius);badge.CornerRadius=new(look.BadgeRadius);
            foreach(var layer in layers)layer.CornerRadius=new(look.Radius);
        }
        /// The ring just outside the live preview: always shown for groups and
        /// the framed style, accent-coloured for the window in front, and
        /// lit under the pointer. Titles shown on hover fade with it.
        internal static (bool Visible,bool Accent,double Thickness) Ring(StageLook look,bool group,bool active,bool highlighted)
        {
            bool accent=active&&look.HighlightActive;
            return (group||look.AlwaysOutline||accent||highlighted,accent,accent||highlighted?look.OutlineThickness:1);
        }
        private void UpdateOutline(bool highlighted)
        {
            this.highlighted=highlighted;
            badge.BorderBrush=isActive?ActiveOutline:highlighted?MayFinderAppearance.Ink:CardEdge;
            var ring=Ring(look,Dimensions.GroupFrame,isActive,highlighted);
            previewOutline.Visibility=ring.Visible&&!bare?Visibility.Visible:Visibility.Collapsed;
            // The live picture covers everything inside the frame, so a thicker ring grows outwards.
            var around=Dimensions.Frame;around.Inflate(ring.Thickness,ring.Thickness);previewOutline.Width=around.Width;previewOutline.Height=around.Height;Canvas.SetLeft(previewOutline,around.X);Canvas.SetTop(previewOutline,around.Y);
            previewOutline.CornerRadius=new(look.Radius+ring.Thickness);previewOutline.BorderThickness=new(ring.Thickness);
            previewOutline.BorderBrush=ring.Accent?ActiveOutline:highlighted?MayFinderAppearance.Ink:PreviewOutlineMaterial;
            if(Dimensions.ShowTitle)titleBackground.Opacity=!Dimensions.TitleOnHover||highlighted||isActive&&look.HighlightActive?1:0;
        }
        /// Lets settings previews show the hover state without a pointer.
        internal void Highlight(bool on)=>UpdateOutline(on);
        internal void Update(DockWindow current,bool active)
        {
            pinBadge.Visibility=owner?.app.PinnedWindows?.Pinned(current)==true?Visibility.Visible:Visibility.Collapsed;
            if(updated&&Window==current&&isActive==active)return;updated=true;
            Window=current;isActive=active;windowTitle.Text=owner?.CardName(current)??(Dimensions.Stack||Dimensions.GroupFrame||Dimensions.TitleOnHover||settings.MayStageShowWindowTitle?current.Title:current.Name);
            string state=Localization.Text(current.Minimized?"Minimized window state":active?"Active window state":"Opened window state");
            bool privatePreview=owner!=null&&MayStagePolicy.Private(owner.app.Settings,current);
            string caption=privatePreview?current.Name:current.Title;
            unavailable.Text=Localization.Text(privatePreview?"Private preview":current.Minimized?"Minimized window state":settings.MayStageLivePreviews?"Preview unavailable":"Live preview disabled");
            Root.ToolTip=$"{current.Name}\n{caption}\n{state}";UI.Named(Root,$"{owner?.CardCaption(current)??windowTitle.Text} · {state}");
            marker.Visibility=active||current.Minimized?Visibility.Visible:Visibility.Collapsed;marker.Background=active?ActiveOutline:MayFinderAppearance.Muted;
            UpdateOutline(Root.IsMouseOver||Root.IsKeyboardFocused);
        }
        internal FrameworkElement DragFallback(double width,double height)
        {
            var icon=new Grid{Width=36,Height=36};
            if(largeIcon.Children.OfType<Image>().FirstOrDefault()?.Source is {} source)
                icon.Children.Add(new Image{Source=source,Width=32,Height=32});
            else icon.Children.Add(Icons.Create("screen",28,MayFinderAppearance.Ink));
            return new Border{Width=width,Height=height,CornerRadius=new(6),Background=CardMaterial,BorderBrush=MayFinderAppearance.Line,BorderThickness=new(1),Child=icon};
        }
        internal Border? Layer(int index)=>index<Dimensions.Layers.Length?layers[index]:null;
        private Brush?[] pictures=[];
        internal int LayerPictures=>pictures.Count(picture=>picture!=null);
        // Stills of this window, for its rounded corners, and of the windows behind it, the farthest first.
        internal void Pictures(Brush? front,Brush?[] behind)
        {
            still=front;pictures=behind;PreviewAvailable(live);
            for(int i=0;i<layers.Length;i++){var wanted=i<behind.Length&&behind[i] is {} picture?picture:CardMaterial;if(!ReferenceEquals(layers[i].Background,wanted))layers[i].Background=wanted;}
        }
        internal void PreviewAvailable(bool available)
        {
            live=available;fallback.Visibility=available?Visibility.Hidden:Visibility.Visible;
            var wanted=available&&still!=null?still:PreviewMaterial;if(!ReferenceEquals(Preview.Background,wanted))Preview.Background=wanted;
        }
        private static readonly Brush EdgeLight=UI.Brush("#2BFFFFFF");
        private static System.Windows.Media.Effects.DropShadowEffect Shadow()=>new(){Color=Colors.Black,Opacity=.55,BlurRadius=22,ShadowDepth=7,Direction=270};
        // Half a pixel smaller than the picture, so that no black shows around its rounded corners.
        private static Rect Under(Rect frame){if(frame.Width>2&&frame.Height>2)frame.Inflate(-1,-1);return frame;}
        private static Geometry Rounded(Size size,double radius){var shape=new RectangleGeometry(new Rect(size),radius,radius);shape.Freeze();return shape;}
    }
    // WPF ButtonBase normally calls Focus() on mouse-down, even on a
    // MA_NOACTIVATE window. Keep the real foreground app instead, while
    // retaining normal Button keyboard and automation invocation.
    internal sealed class StageCardButton(MayStageWindow? owner):Button
    {
        private DockWindowPress? heldPress;
        internal DockWindowPress? ClickPress {get;private set;}
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            if(owner==null){base.OnMouseLeftButtonDown(e);return;}
            e.Handled=true;
            if(!IsEnabled||e.ButtonState!=MouseButtonState.Pressed)return;
            CancelPress();
            var press=owner.BeginCardPress();
            // A background HWND may have restricted mouse capture. A release
            // over this card is still a valid gesture if it never left it.
            CaptureMouse();heldPress=press;owner.Pressing=true;
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if(owner==null){base.OnMouseLeftButtonUp(e);return;}
            e.Handled=true;
            if(heldPress is not {} press)return;
            var point=e.GetPosition(this);
            bool click=IsEnabled&&new Rect(0,0,ActualWidth,ActualHeight).Contains(point)&&MayFinderGlass.Contains(owner,e.GetPosition(owner));
            CancelPress();
            if(!click)return;
            StageClickTrace.Press("wpf-up",press.Surface,default,DockWindowCatalog.Identity(Native.GetForegroundWindow()),press.Foreground);
            ClickPress=press;try{OnClick();}finally{ClickPress=null;}
        }
        protected override void OnLostMouseCapture(MouseEventArgs e)
        {heldPress=null;if(owner!=null)owner.Pressing=false;base.OnLostMouseCapture(e);}
        protected override void OnMouseLeave(MouseEventArgs e)
        {if(heldPress!=null&&!IsMouseOver)CancelPress();base.OnMouseLeave(e);}
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if(heldPress!=null&&(e.LeftButton!=MouseButtonState.Pressed||!new Rect(0,0,ActualWidth,ActualHeight).Contains(e.GetPosition(this))))CancelPress();
            base.OnMouseMove(e);
        }
        internal void CancelPress()
        {if(heldPress==null&&!IsMouseCaptured)return;heldPress=null;if(owner!=null)owner.Pressing=false;if(IsMouseCaptured)ReleaseMouseCapture();}
    }
}
