using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Path=System.Windows.Shapes.Path;
using Forms=System.Windows.Forms;

namespace MayBi;

// The rail and freely placed presentation windows share exactly one widget
// scheduler/cache. No individual pin owns a sampler or background timer.
internal sealed partial class MayFinderEdgeMonitoring:StableWindow,IDisposable
{
    private sealed class Pin(string id,MayFinderEdgeDemand demand,Button button,Grid wrapper,Border? fill,TextBlock? upload,TextBlock? download)
    {
        internal readonly string Id=id;internal readonly MayFinderEdgeDemand Demand=demand;
        internal readonly Button Button=button;internal readonly Grid Wrapper=wrapper;
        internal readonly Border? Fill=fill;internal readonly TextBlock? Upload=upload,Download=download;
        internal readonly Brush? SurfaceBackground=PinSurface(button)?.Background,SurfaceBorderBrush=PinSurface(button)?.BorderBrush;
        internal readonly Thickness SurfaceBorderThickness=PinSurface(button)?.BorderThickness??new Thickness();
        internal WidgetVectorMeter? Ring;internal TextBlock? Number,Caption;internal bool Tile;
        internal readonly TranslateTransform Slide=new();internal readonly PinFade Fade=new();internal MayFinderFloatingPin? Host;internal bool Tucked,SuppressClick,PointerNearby,CustomPosition,GameSuppressed,FullscreenMasked;internal Point RestOffset;internal int HideGeneration;
        internal Rect PointerBounds=Rect.Empty;internal MonitoringPinHidePlan HidePlan=new(MonitoringPinHideMode.Fade,new());internal bool PendingRestore;
        internal (Point Origin,Size Viewport,Vector Translation,Point RailOffset)? ContourKey;
        internal Geometry CachedContour=Geometry.Empty;
        // The part of the contour that keeps the blurred glass behind it: none under a dark square or a number.
        internal Geometry CachedMaterial=Geometry.Empty;
        internal bool SplitMaterial=>Tile||Caption!=null;
    }
    private readonly App app;private readonly MayFinderWidgets widgets;private readonly Action<string,FrameworkElement?> navigate;private readonly bool diagnostics;private readonly VisibilityCoordinator visibility;
    private readonly Grid root=new(){ClipToBounds=true};private readonly List<Pin> pins=new();
    private Geometry contour=Geometry.Empty;private HwndSource? source;private CornerStartWindow? observedStart;
    private bool disposed,refreshQueued;private MayFinderEdgeDemand configured;private string signature="",appearanceSignature="";
    private (Rect Work,double Scale,string Corner)? fixture;private Rect lastBounds=Rect.Empty;
    internal Geometry Contour=>contour;
    internal bool? DiagnosticVisibilityEngaged {get;set;}
    internal IReadOnlyDictionary<string,bool> AutomaticTuckStates=>pins.ToDictionary(pin=>pin.Id,pin=>pin.Tucked);
    internal MayFinderEdgeDemand VisibleDemand=>pins.Where(pin=>pin.Wrapper.IsVisible&&!pin.Tucked&&!pin.GameSuppressed&&!pin.FullscreenMasked).Aggregate(MayFinderEdgeDemand.None,(value,pin)=>value|pin.Demand)&~MayFinderEdgePolicy.Unsampled;
    internal IReadOnlyList<Window> FloatingWindows=>pins.Where(pin=>pin.Host!=null).Select(pin=>(Window)pin.Host!).ToArray();
    internal MayFinderEdgeMonitoring(App app,MayFinderWidgets widgets,Action<string,FrameworkElement?> navigate,bool diagnostics)
    {
        this.app=app;this.widgets=widgets;this.navigate=navigate;this.diagnostics=diagnostics;visibility=VisibilityCoordinator.For(app);visibility.Changed+=SharedPinVisibilityChanged;
        Title=Localization.Text("Edge monitoring");WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=true;
        Content=root;MayFinderGlass.Attach(this,12,()=>contour);
        SourceInitialized+=(_,_)=>{var handle=new WindowInteropHelper(this).Handle;Native.SetWindowLong(handle,-20,Native.GetWindowLong(handle,-20)|0x08000080);source=HwndSource.FromHwnd(handle);source?.AddHook(Message);};
        app.SettingsChanged+=Rebuild;app.Updated+=RefreshRuntime;widgets.Updated+=UpdateValues;app.DesktopLibraryVisibilityChanged+=LibraryVisibilityChanged;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplaysChanged;Rebuild();
    }
    private void DisplaysChanged(object? sender,EventArgs e)=>Dispatcher.BeginInvoke(new Action(()=>Refresh(true)));
    private void BindStart()
    {
        var current=app.StartMenu;if(ReferenceEquals(current,observedStart))return;
        if(observedStart!=null){observedStart.Activated-=StartChanged;observedStart.Deactivated-=StartChanged;observedStart.IsVisibleChanged-=StartVisibilityChanged;}
        observedStart=current;
        if(current!=null){current.Activated+=StartChanged;current.Deactivated+=StartChanged;current.IsVisibleChanged+=StartVisibilityChanged;}
    }
    private void StartChanged(object? sender,EventArgs e)=>QueueRefresh();
    private void StartVisibilityChanged(object sender,DependencyPropertyChangedEventArgs e)=>QueueRefresh();
    private void QueueRefresh(){if(disposed||refreshQueued)return;refreshQueued=true;Dispatcher.BeginInvoke(new Action(()=>{refreshQueued=false;Refresh();}));}
    private void Rebuild()
    {
        if(disposed)return;configured=fixture.HasValue?fixtureDemand:MayFinderEdgePolicy.Configured(app.Settings);
        string next=System.Text.Json.JsonSerializer.Serialize(new{MayFinderAppearance.EffectiveStyle,Accessibility.HighContrast,Motion.SimplifyEffects,app.Settings.GlassOpacity,Palette=GlassTransparency.PaletteKey(app.Settings),app.Settings.MayFinderMonitoringMoveEnabled,app.Settings.MayFinderMonitoringDirection,app.Settings.MayFinderMonitoringJoined,app.Settings.MiniWidgetLook,app.Settings.MiniWidgetValuesBelow,app.Settings.MiniWidgetSize,Scale=app.Settings.MayFinderMonitoringScaleOverrides.OrderBy(pair=>pair.Key),Move=app.Settings.MayFinderMonitoringMoveOverrides.OrderBy(pair=>pair.Key),Visual=app.Settings.MayFinderMonitoringAppearance.OrderBy(pair=>pair.Key)});
        bool rebuild=appearanceSignature!=next;appearanceSignature=next;MayFinderGlass.Apply(this);Refresh(rebuild);
    }
    private void LibraryVisibilityChanged(){CancelDrag();ClosePinMenu();Refresh();}
    private void RefreshRuntime(){if((app.CurrentUpdate&(RuntimeChange.Clock|RuntimeChange.System|RuntimeChange.Settings))!=0)Refresh();}
    private void Refresh()=>Refresh(false);
    private void Refresh(bool rebuild)
    {
        if(disposed)return;BindStart();if(dragPin!=null&&!rebuild){UpdateValues();return;}
        var screen=DefaultScreen();double scale=fixture?.Scale??Native.Scale(screen);
        var pixels=fixture?.Work??Work(screen);var work=new Rect(pixels.X/scale,pixels.Y/scale,pixels.Width/scale,pixels.Height/scale);string corner=fixture?.Corner??app.Settings.StartMenuCorner;
        var options=RailOptions(configured,fixture.HasValue?fixtureDrives:MayFinderDrivePins.Selected(app.Settings));
        bool Custom(string id)=>(!fixture.HasValue||fixtureFreePlacement)&&app.Settings.MayFinderMonitoringPositions.TryGetValue(id,out var position)&&MayFinderMonitoringPlacement.Valid(position);
        var layout=MayFinderEdgePolicy.RailLayout(work,corner,options.Where(option=>!Custom(option.Id)).Select(option=>option.Id).ToArray(),PinSize,app.Settings.MayFinderMonitoringDirection,app.Settings.MayFinderMonitoringJoined);
        var selected=options.Where(option=>Custom(option.Id)||layout.Pins.Any(pin=>pin.Id==option.Id)).ToArray();
        string next=string.Join("|",selected.Select(option=>option.Id+":"+(Custom(option.Id)?"free":layout.Pins.Single(pin=>pin.Id==option.Id).Bounds.ToString(System.Globalization.CultureInfo.InvariantCulture))));
        if(rebuild||signature!=next){CancelDrag();signature=next;BuildPins(selected,layout.Pins,Custom);}
        bool available=!app.DesktopLibraryVisible&&(fixture.HasValue||app.Settings.StartMenuEnabled&&app.StartMenu!=null);
        bool railVisible=available&&!visibility.Current.GameOn(screen)&&(fixture.HasValue||app.StartMenu is {IsOpen:false,RevealProgress:<=.001})&&!layout.Bounds.IsEmpty;
        if(railVisible)
        {
            Width=layout.Bounds.Width;Height=layout.Bounds.Height;var handle=new WindowInteropHelper(this).EnsureHandle();
            var target=new Rect(Math.Round(layout.Bounds.X*scale),Math.Round(layout.Bounds.Y*scale),Math.Ceiling(layout.Bounds.Width*scale),Math.Ceiling(layout.Bounds.Height*scale));
            if(target!=lastBounds){Native.SetWindowPos(handle,new IntPtr(-1),(int)target.X,(int)target.Y,(int)target.Width,(int)target.Height,0x10);lastBounds=target;MayFinderGlass.Shape(this);}
            if(!IsVisible)Show();
        }
        else if(IsVisible)Hide();
        foreach(var pin in pins.Where(pin=>pin.Host!=null))
        {
            if(!available||!pin.CustomPosition&&!railVisible){pin.Host!.Hide();continue;}
            var targetScreen=pin.CustomPosition?FindScreen(app.Settings.MayFinderMonitoringPositions[pin.Id].Monitor):screen;
            if(visibility.Current.GameOn(targetScreen)){pin.Host!.Hide();continue;}
            double targetScale=Native.Scale(targetScreen);
            var rest=pin.CustomPosition?MayFinderMonitoringPlacement.Restore(Work(targetScreen),targetScale,PinSize(pin.Id),app.Settings.MayFinderMonitoringPositions[pin.Id]):new Rect(lastBounds.X+pin.RestOffset.X*scale,lastBounds.Y+pin.RestOffset.Y*scale,PinSize(pin.Id).Width*scale,PinSize(pin.Id).Height*scale);
            var display=Display(targetScreen);var hide=MayFinderMonitoringHide.Plan(display,rest,targetScale,PinSize(pin.Id));
            pin.Host!.Place(rest,PinSize(pin.Id),hide,display,targetScale);if(pin.SplitMaterial)ShapePin(pin);
        }
        UpdateVisibility();widgets.RegisterEdgeDemand(VisibleDemand);UpdateValues();
    }
    private Forms.Screen DefaultScreen()=>Forms.Screen.AllScreens.FirstOrDefault(screen=>screen.DeviceName==app.Settings.StartMenuMonitor)??Forms.Screen.PrimaryScreen??Forms.Screen.AllScreens[0];
    private Forms.Screen FindScreen(string id)=>Forms.Screen.AllScreens.FirstOrDefault(screen=>screen.DeviceName==id)??DefaultScreen();
    private static Rect Work(Forms.Screen screen)=>new(screen.WorkingArea.X,screen.WorkingArea.Y,screen.WorkingArea.Width,screen.WorkingArea.Height);
    private Size PinSize(string id)=>MayFinderMonitoringPlacement.Size(app.Settings,id);
    private bool WakeEnabled(string id)=>MayFinderMonitoringPlacement.AutoHide(app.Settings,id)||MonitoringWidgetAppearance.Get(app.Settings,id).ShowWhen!="Always";
    private static readonly (string Id,MayFinderEdgeDemand Demand,string Label)[] Options=
    {
        ("cpu",MayFinderEdgeDemand.Cpu,"CPU"),("ram",MayFinderEdgeDemand.Ram,"Memory"),("gpu",MayFinderEdgeDemand.Gpu,"GPU"),
        ("network",MayFinderEdgeDemand.Network,"Internet"),("disk-activity",MayFinderEdgeDemand.DiskActivity,"Disk activity"),("disk",MayFinderEdgeDemand.Disk,"Disk C:"),
        ("battery",MayFinderEdgeDemand.Battery,"Battery"),("clock",MayFinderEdgeDemand.Clock,"Clock")
    };
    internal static (string Id,MayFinderEdgeDemand Demand,string Label)[] RailOptions(MayFinderEdgeDemand demand,IEnumerable<string> drives)
        =>Options.Where(option=>option.Id!="disk"&&(demand&option.Demand)!=0)
            .Concat(drives.Select(drive=>(MayFinderMonitoringPlacement.PinIdForDrive(drive),MayFinderEdgeDemand.Disk,MayFinderDrivePins.Caption(drive))))
            .ToArray();
    private string[] fixtureDrives=["C:"];private MayFinderEdgeDemand fixtureDemand=(MayFinderEdgeDemand)31;private bool fixtureFreePlacement;
    private void BuildPins((string Id,MayFinderEdgeDemand Demand,string Label)[] selected,(string Id,Rect Bounds)[] positions,Func<string,bool> custom)
    {
        ClosePinMenu();StopPointerObserver();foreach(var pin in pins){VisibilityTransition.Cancel(pin.Slide,TranslateTransform.XProperty);VisibilityTransition.Cancel(pin.Slide,TranslateTransform.YProperty);VisibilityTransition.Cancel(pin.Fade,PinFade.ValueProperty);pin.Fill?.BeginAnimation(HeightProperty,null);pin.Host?.Close();}root.Children.Clear();pins.Clear();CreateRailBackdrop();
        foreach(var item in selected)
        {
            bool floating=custom(item.Id);var position=floating?new Rect(new Point(),PinSize(item.Id)):positions.Single(pin=>pin.Id==item.Id).Bounds;
            var pin=CreatePin(item,position);pin.CustomPosition=floating;pin.RestOffset=position.TopLeft;pins.Add(pin);
            if(floating){pin.Wrapper.ClipToBounds=false;pin.Host=new(pin.Wrapper,()=>PinContour(pin,false));}else{SetRailSurface(pin,app.Settings.MayFinderMonitoringJoined);root.Children.Add(pin.Wrapper);}
            AttachDrag(pin);AttachPinMenu(pin);pin.Wrapper.MouseEnter+=(_,_)=>Refresh();pin.Wrapper.MouseLeave+=(_,_)=>QueueRefresh();
            pin.Slide.Changed+=(_,_)=>ShapePin(pin);
            pin.Fade.Changed+=(_,_)=>{pin.Wrapper.Opacity=pin.Fade.Value;pin.Host?.FadeBackdrop(pin.Fade.Value);ShapePin(pin);};
        }
        RefreshContour();UpdateValues();
    }
    private Pin CreatePin((string Id,MayFinderEdgeDemand Demand,string Label) item,Rect position)
    {
        var (button,fill,up,down,ring,number,caption)=BuildPinVisual(app.Settings,item.Id,item.Label,MayFinderAppearance.Live);
        var size=PinSize(item.Id);
        var wrapper=new Grid{Width=size.Width,Height=size.Height,Margin=new(position.X,position.Y,0,0),ClipToBounds=true,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};wrapper.Children.Add(button);
        var pin=new Pin(item.Id,item.Demand,button,wrapper,fill,up,down){Ring=ring,Number=number,Caption=caption,Tile=MiniWidgets.IsTile(app.Settings,item.Id)};button.RenderTransform=pin.Slide;
        button.Click+=(_,e)=>{if(pin.SuppressClick){pin.SuppressClick=false;e.Handled=true;return;}navigate(PinPanel(pin.Id),button);};
        System.Windows.Automation.AutomationProperties.SetAutomationId(button,"EdgePin:"+item.Id);
        System.Windows.Automation.AutomationProperties.SetHelpText(button,Localization.Text("Drag to move. Click to open details."));return pin;
    }
    private static (Button Button,Border? Fill,TextBlock? Up,TextBlock? Down,WidgetVectorMeter? Ring,TextBlock? Number,TextBlock? Caption)
        BuildPinVisual(Settings settings,string id,string label,MayFinderAppearance.Palette palette)
    {
        if(MiniWidgets.IsTile(settings,id))return BuildTileVisual(settings,id,label,palette);
        bool numeric=id=="network",move=MayFinderMonitoringPlacement.MoveEnabled(settings,id);double scale=MayFinderMonitoringPlacement.Scale(settings,id),width=numeric?MayFinderEdgePolicy.NetworkWidth:MayFinderEdgePolicy.Size;var size=MayFinderMonitoringPlacement.Size(settings,id);
        var body=new Grid{Width=width,Height=MayFinderEdgePolicy.Size,Clip=new RectangleGeometry(new Rect(0,0,width,MayFinderEdgePolicy.Size),12/scale,12/scale)};Border? fill=null;TextBlock? up=null,down=null,number=null;WidgetVectorMeter? ring=null;var visual=MonitoringWidgetAppearance.Get(settings,id);
        string style=MiniWidgets.Style(settings,id);bool glassFill=style=="GlassFill",caption=MiniWidgets.HasCaption(settings,id);
        bool glassIcon=style=="GlassIcon";
        string meter=glassFill?"Fill":glassIcon?"Icon":visual.Meter;
        if(numeric)
        {
            var rates=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};up=UI.Text("↑ —",9,palette.Ink);down=UI.Text("↓ —",9,palette.Ink);
            up.TextWrapping=down.TextWrapping=TextWrapping.NoWrap;up.Margin=down.Margin=new(0);rates.Children.Add(up);rates.Children.Add(down);body.Children.Add(rates);
        }
        else
        {
            fill=new Border{Height=0,VerticalAlignment=VerticalAlignment.Bottom,Background=palette.Light?UI.Brush("#554F9EB0"):UI.Brush("#586CD0E8"),IsHitTestVisible=false};System.Windows.Automation.AutomationProperties.SetAutomationId(fill,"MonitoringFill:"+id);body.Children.Add(fill);
            if(visual.Tint!="Default"&&WidgetPresentation.Tint(visual.Tint) is SolidColorBrush tint)fill.Background=UI.Brush(Color.FromArgb(100,tint.Color.R,tint.Color.G,tint.Color.B).ToString());
            var icon=MetricIcon(id,palette.Ink);body.Children.Add(icon);
            if(Settings.ValidColor(visual.FillColor)&&UI.Brush(visual.FillColor) is SolidColorBrush customFill)
                fill.Background=UI.Brush(Color.FromArgb(100,customFill.Color.R,customFill.Color.G,customFill.Color.B).ToString());
            if(glassFill&&fill.Background is SolidColorBrush selectedFill)
            {
                var color=selectedFill.Color;
                var ink=((SolidColorBrush)palette.Ink).Color;
                var backing=((SolidColorBrush)palette.Tile).Color;
                byte alpha=175;
                while(alpha>40&&ThemeInk.Contrast(ink,IslandPalette.Composite(Color.FromArgb(alpha,color.R,color.G,color.B),backing))<4.5)
                    alpha-=15;
                var gradient=new LinearGradientBrush(Color.FromArgb(alpha,color.R,color.G,color.B),Color.FromArgb((byte)(alpha*.56),color.R,color.G,color.B),90);
                gradient.Freeze();
                fill.Background=gradient;
            }
            if(meter!="Fill")fill.Visibility=Visibility.Collapsed;
            if(meter=="Ring"){ring=new WidgetVectorMeter(true){HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Width=29,Height=29};body.Children.Add(ring);icon.Visibility=Visibility.Collapsed;}
            if(meter=="Numbers"||visual.ShowValue&&!glassIcon&&!caption){number=UI.Text("—",meter=="Numbers"?11:8,glassFill||visual.Tint=="Default"?palette.Ink:WidgetPresentation.Tint(visual.Tint));number.SetValue(TextBlock.TextWrappingProperty,TextWrapping.NoWrap);number.HorizontalAlignment=HorizontalAlignment.Center;number.VerticalAlignment=meter is "Ring" or "Numbers"?VerticalAlignment.Center:VerticalAlignment.Bottom;number.Margin=new(0,0,0,3);if(meter=="Numbers")icon.Visibility=Visibility.Collapsed;else if(meter=="Fill")icon.Margin=new(0,0,0,10);body.Children.Add(number);}
            if(MayFinderMonitoringPlacement.IsCapacity(id))
            {
                // Inset the drive letter beyond the rounded 12 DIP corner,
                // and give it room by moving only the capacity glyph upwards.
                // Leave enough room for the drive letter without widening the pin.
                icon.Width=icon.Height=16;
                icon.Margin=new(0,0,10,8);
                var letter=UI.Text(id=="disk"?"C":id[5..6],9,palette.Ink);
                letter.Margin=new(0,0,8,6);letter.HorizontalAlignment=HorizontalAlignment.Right;letter.VerticalAlignment=VerticalAlignment.Bottom;body.Children.Add(letter);
            }
        }
        var surface=palette.Card(body,12/scale);
        surface.BorderThickness=new(move?1/scale:0);
        surface.Padding=new(0);
        surface.LayoutTransform=new ScaleTransform(scale,scale);
        if(!move&&(glassFill||glassIcon))
        {
            if(palette.Style=="Dark")surface.Background=palette.Tile;
            var outline=new Border{CornerRadius=new(12/scale),BorderBrush=palette.Line,
                BorderThickness=new(.8/scale),IsHitTestVisible=false};
            System.Windows.Automation.AutomationProperties.SetAutomationId(outline,"MonitoringPinOutline");body.Children.Add(outline);
        }
        if(move)surface.BorderBrush=palette.Ink;
        var button=UI.CaptionButton(label,()=>{});button.Content=surface;button.Width=size.Width;button.Height=size.Height;button.MinWidth=0;button.MinHeight=0;button.Padding=new(0);button.Margin=new(0);
        button.Background=Brushes.Transparent;button.BorderThickness=new(0);button.Template=ButtonTemplate;button.Foreground=palette.Ink;button.Cursor=move?Cursors.SizeAll:Cursors.Hand;
        return(button,fill,up,down,ring,number,caption?AddPinCaption(button,scale):null);
    }
    internal static FrameworkElement PinPreview(Settings settings,string id,string label,double percent,double upload,double download,bool joined=false,DateTime? now=null)
    {
        var palette=MayFinderAppearance.For(settings);
        var (button,fill,up,down,ring,number,caption)=BuildPinVisual(settings,id,label,palette);
        if(joined&&!MiniWidgets.IsTile(settings,id))ClearJoinedPinSurface(button);
        if(caption!=null)caption.Text=MiniWidgets.Caption(id,percent,upload,download,now??DateTime.Now,settings.Clock24Hour);
        if(id=="network")percent=MiniWidgets.NetworkLevel(upload,download)??0;else if(id=="clock")percent=100;
        if(up!=null)up.Text="↑ "+MayFinderRateText.Format(upload);
        if(down!=null)down.Text="↓ "+MayFinderRateText.Format(download);
        if(number!=null)number.Text=$"{percent:0}%";
        if(fill is {Visibility:Visibility.Visible})fill.Height=MayFinderEdgePolicy.FillHeight(percent,Accessibility.HighContrast);
        if(ring!=null){var visual=MonitoringWidgetAppearance.Get(settings,id);ring.Update(percent,visual.Tint=="Default"?palette.Ink:WidgetPresentation.Tint(visual.Tint));}
        return button;
    }
    private Geometry PinContour(Pin pin,bool rail)
    {
        if(pin.GameSuppressed||pin.FullscreenMasked||pin.Fade.Value<=.000001)return Geometry.Empty;
        var origin=rail?new Point():pin.Host?.RestOrigin??new Point();var viewport=rail?PinSize(pin.Id):pin.Host?.PresentationSize??PinSize(pin.Id);
        if(viewport.Width<=0||viewport.Height<=0)viewport=PinSize(pin.Id);
        // MayFinderGlass retains the native region by geometry identity. A
        // fresh equivalent geometry on every sample defeated that cache.
        var key=(origin,viewport,new Vector(pin.Slide.X,pin.Slide.Y),rail?new Point(pin.Wrapper.Margin.Left,pin.Wrapper.Margin.Top):new Point());
        if(pin.ContourKey==key)return pin.CachedContour;
        var size=PinSize(pin.Id);double tile=pin.Caption==null?size.Height:size.Width;
        var body=new Rect(origin.X+pin.Slide.X,origin.Y+pin.Slide.Y,size.Width,tile);
        Geometry Clip(Geometry shape)
        {
            var clipped=Geometry.Combine(shape,new RectangleGeometry(new Rect(new Point(),viewport)),GeometryCombineMode.Intersect,null);
            if(rail)clipped.Transform=new TranslateTransform(pin.Wrapper.Margin.Left,pin.Wrapper.Margin.Top);
            clipped.Freeze();return clipped;
        }
        Geometry shifted=new RectangleGeometry(body,12,12);
        pin.CachedMaterial=pin.Tile?Geometry.Empty:pin.Caption!=null?Clip(shifted):Geometry.Empty;
        if(pin.Caption!=null)shifted=Geometry.Combine(shifted,new RectangleGeometry(new Rect(body.X,body.Bottom,size.Width,size.Height-tile)),GeometryCombineMode.Union,null);
        pin.ContourKey=key;return pin.CachedContour=Clip(shifted);
    }
    private void ShapePin(Pin pin)
    {
        if(pin.Host==null){RefreshContour();return;}
        if(pin.SplitMaterial){bool shown=!PinContour(pin,false).IsEmpty();MayFinderGlass.SetMaterialContour(pin.Host,shown?pin.CachedMaterial:Geometry.Empty);}
        MayFinderGlass.Shape(pin.Host);
    }
    private void RefreshContour()
    {
        var children=pins.Where(pin=>pin.Host==null).Select(pin=>PinContour(pin,true)).ToArray();
        var shared=RefreshRailBackdrop();
        if(!railContourDirty&&retainedPinContours.SequenceEqual(children)&&ReferenceEquals(shared,railBackdropContour))return;
        railContourDirty=false;
        retainedPinContours=children;railBackdropContour=shared;
        var hits=new GeometryGroup{FillRule=FillRule.Nonzero};foreach(var child in children)hits.Children.Add(child);hits.Freeze();pinHitContour=hits;
        var group=new GeometryGroup{FillRule=FillRule.Nonzero};group.Children.Add(hits);if(!shared.IsEmpty())group.Children.Add(shared);
        group.Freeze();contour=group;
        // Numbers and dark squares stand on the desktop without the glass that the other tiles keep.
        bool split=pins.Any(pin=>pin.Host==null&&pin.SplitMaterial);
        if(split||railMaterialSplit)
        {
            railMaterialSplit=true;Geometry material=group;
            if(split)
            {
                var glass=new GeometryGroup{FillRule=FillRule.Nonzero};
                foreach(var (pin,shape) in pins.Where(pin=>pin.Host==null).Zip(children))
                {
                    var part=!pin.SplitMaterial||shape.IsEmpty()?shape:pin.CachedMaterial;
                    if(!part.IsEmpty())glass.Children.Add(part);
                }
                if(!shared.IsEmpty())glass.Children.Add(shared);
                glass.Freeze();material=glass.Children.Count==0?Geometry.Empty:glass;
            }
            MayFinderGlass.SetMaterialContour(this,material);
        }
        MayFinderGlass.Shape(this);
    }
    private void UpdateVisibility()
    {
        if(app.DesktopLibraryVisible){foreach(var pin in pins){pin.PointerNearby=false;pin.PointerBounds=Rect.Empty;}StopPointerObserver();return;}
        if(!diagnostics&&!visibility.IsDispatching){visibility.Request();return;}
        var snapshot=visibility.Current;Rect frame=snapshot.Frame;
        foreach(var pin in pins)
        {
            bool enabled=MayFinderMonitoringPlacement.AutoHide(app.Settings,pin.Id),engaged=diagnosticPointerOnly?pin.PointerNearby:diagnostics&&DiagnosticVisibilityEngaged.HasValue?DiagnosticVisibilityEngaged.Value:pin.Wrapper.IsMouseOver||pin.PointerNearby||pinMenu?.IsOpen==true&&menuPinId==pin.Id||MayFinderMonitoringPlacement.MoveEnabled(app.Settings,pin.Id)||dragPin==pin||app.MayFinder?.MonitoringInteractionActive==true;
            Rect rect=PinPixelBounds(pin),display=Rect.Empty;double scale=1;bool covering=false,game=false;
            bool wasMasked=pin.FullscreenMasked;pin.FullscreenMasked=false;
            if(!rect.IsEmpty)
            {
                var screen=Forms.Screen.FromPoint(new System.Drawing.Point((int)(rect.X+rect.Width/2),(int)(rect.Y+rect.Height/2)));
                display=Display(screen);scale=Native.Scale(screen);
                covering=snapshot.Covers(screen,app.Settings.HideFullscreen,app.Settings.HideMaximized);game=snapshot.GameOn(screen);
                bool here=snapshot.FullscreenManaged&&snapshot.Monitor==screen.DeviceName;
                engaged|=here&&snapshot.FullscreenRevealed;pin.FullscreenMasked=here&&!snapshot.FullscreenRevealed;
            }
            if(wasMasked!=pin.FullscreenMasked)ShapePin(pin);
            if(pin.GameSuppressed!=game)
            {
                pin.GameSuppressed=game;pin.PointerNearby=false;
                if(game){VisibilityTransition.Cancel(pin.Slide,TranslateTransform.XProperty);VisibilityTransition.Cancel(pin.Slide,TranslateTransform.YProperty);VisibilityTransition.Cancel(pin.Fade,PinFade.ValueProperty);pin.Fill?.BeginAnimation(HeightProperty,null);}
                ShapePin(pin);
            }
            if(game){pin.PointerBounds=Rect.Empty;continue;}
            // Coverage, tuck plan, and pointer corridor are decisions for the
            // same physical rectangle. Reuse the sampled display/DPI instead
            // of querying WPF/native placement separately for each decision.
            var presentation=MonitoringWidgetAppearance.Get(app.Settings,pin.Id);bool styleHidden=presentation.ShowWhen=="Hover"&&!engaged||presentation.ShowWhen=="Desktop"&&snapshot.Eligible&&!engaged;
            ApplyPinHide(pin,styleHidden||(!diagnostics||snapshot.Sequence>0)&&MayFinderHidePolicy.Hide(enabled,engaged,covering,rect,frame),rect,display,scale);
            pin.PointerBounds=PointerWakeBounds(pin,rect,display,scale);
        }
        UpdatePointerObserver();
        RefreshContour();
    }
    private Rect PinPixelBounds(Pin pin)
    {
        var bounds=MayFinderWindow.ScreenBounds(pin.Wrapper);if(!bounds.IsEmpty)return bounds;
        // Settings may replace children before WPF delivers their Loaded/layout
        // pass. Their host already has an exact native placement; use it rather
        // than treating a newly rebuilt pin as uncovered for a whole decision.
        if(pin.Host!=null)return pin.Host.PixelBounds;
        if(lastBounds.IsEmpty)return Rect.Empty;
        double scale=fixture?.Scale??Native.Scale(DefaultScreen());var size=PinSize(pin.Id);
        return new(lastBounds.X+pin.Wrapper.Margin.Left*scale,lastBounds.Y+pin.Wrapper.Margin.Top*scale,size.Width*scale,size.Height*scale);
    }
    private string gameMonitor="";
    private void SharedPinVisibilityChanged(VisibilitySnapshot snapshot)
    {
        if(disposed)return;string next=snapshot.Game&&snapshot.Eligible&&!snapshot.FullscreenManaged?snapshot.Monitor:"";
        if(next!=gameMonitor){gameMonitor=next;CancelDrag();Refresh();return;}
        if(dragPin!=null)return;UpdateVisibility();widgets.RegisterEdgeDemand(VisibleDemand);
    }
    internal void DiagnosticSetTucked(string id,bool tucked)
    {
        if(!diagnostics||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Tuck fixtures require isolated diagnostics.");
        var pin=pins.Single(pin=>pin.Id==id);var rest=PinPixelBounds(pin);
        var screen=rest.IsEmpty?null:Forms.Screen.FromPoint(new((int)(rest.X+rest.Width/2),(int)(rest.Y+rest.Height/2)));
        ApplyPinHide(pin,tucked,rest,screen==null?Rect.Empty:Display(screen),screen==null?1:Native.Scale(screen));widgets.RegisterEdgeDemand(VisibleDemand);
    }
    private void UpdateValues()
    {
        if(disposed)return;var metrics=widgets.EdgeMetrics;var activity=widgets.DiskActivitySummary;
        foreach(var pin in pins)
        {
            string? drive=MayFinderDrivePins.FromPanel("widget-"+pin.Id);var disk=drive==null?null:widgets.DriveMetric(drive);
            double? value=pin.Id switch{"cpu"=>metrics.CpuPercent,"ram"=>metrics.RamPercent,"gpu"=>metrics.GpuPercent,"disk-activity"=>activity.Active,"network"=>pin.Tile?MiniWidgets.NetworkLevel(metrics.Upload,metrics.Download):null,"battery"=>diagnostics?80:CustomWidgetWindow.Battery(),"clock"=>100,_ when drive!=null=>disk?.Percent,_=>null};
            string label=drive!=null?MayFinderDrivePins.Caption(drive):Localization.Text(Options.First(option=>option.Id==pin.Id).Label),status=value is double percent?$"{percent:0}%":Localization.Text("No data");
            if(pin.Id=="network"&&pin.Tile)status="↑ "+MayFinderRateText.Format(metrics.Upload)+" · ↓ "+MayFinderRateText.Format(metrics.Download);
            if(pin.Id=="clock")status=DateTime.Now.ToString("dddd, d MMMM",Localization.DisplayCulture)+", "+DateTime.Now.ToString(app.Settings.Clock24Hour?"HH:mm":"h:mm tt",Localization.DisplayCulture);
            if(pin.Caption!=null){string under=MiniWidgets.Caption(pin.Id,value,metrics.Upload,metrics.Download,DateTime.Now,app.Settings.Clock24Hour);if(pin.Caption.Text!=under)pin.Caption.Text=under;}
            if(pin.Id=="disk-activity")status=activity.Active.HasValue?DiskActivityText.Percent(activity.Active):Localization.Text("No data");
            if(pin.Upload!=null&&pin.Download!=null){string up="↑ "+MayFinderRateText.Format(metrics.Upload),down="↓ "+MayFinderRateText.Format(metrics.Download);if(pin.Upload.Text!=up)pin.Upload.Text=up;if(pin.Download.Text!=down)pin.Download.Text=down;status=up+" · "+down;}
            if(pin.Id=="disk-activity")status=Localization.Text("Active time")+": "+status+" · "+Localization.Text("Read")+": "+MayFinderRateText.Format(activity.Read)+" · "+Localization.Text("Write")+": "+MayFinderRateText.Format(activity.Write);
            if(drive!=null){status=Localization.Text("Used space")+": "+status;if(disk?.Percent.HasValue==true&&disk is {Free:long free,Total:long total})status+=" · "+Localization.Format("Free {0} of {1}",CapacityText(free),CapacityText(total));}
            string accessible=label+" · "+status;
            if(!Equals(pin.Button.ToolTip,accessible))pin.Button.ToolTip=accessible;
            if(System.Windows.Automation.AutomationProperties.GetName(pin.Button)!=accessible)System.Windows.Automation.AutomationProperties.SetName(pin.Button,accessible);
            var visual=MonitoringWidgetAppearance.Get(app.Settings,pin.Id);pin.Ring?.Update(value,visual.Tint=="Default"?MayFinderAppearance.Ink:WidgetPresentation.Tint(visual.Tint));if(pin.Number!=null){string text=pin.Id=="clock"?DateTime.Now.ToString(app.Settings.Clock24Hour?"HH:mm":"h:mm",Localization.DisplayCulture):value.HasValue?$"{value.Value:0}%":"—";if(pin.Number.Text!=text)pin.Number.Text=text;}
            if(pin.Fill==null||pin.Fill.Visibility==Visibility.Collapsed)continue;double height=MayFinderEdgePolicy.FillHeight(value,Accessibility.HighContrast);double old=pin.Fill.Height;
            // The base height is the current animation destination, rather
            // than the interpolated height displayed in this frame.
            if(Math.Abs((double)pin.Fill.GetAnimationBaseValue(HeightProperty)-height)<.01)continue;
            pin.Fill.BeginAnimation(HeightProperty,null);pin.Fill.Height=height;if(Motion.Enabled&&value.HasValue)pin.Fill.BeginAnimation(HeightProperty,new DoubleAnimation(old,height,TimeSpan.FromMilliseconds(450)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
        }
    }
    private static string CapacityText(long value)=>MayFinderRateText.Capacity(value);
    private static FrameworkElement MetricIcon(string id,Brush ink)
    {
        string geometry=id switch
        {
            "cpu"=>"M6,6 H18 V18 H6 Z M9,9 H15 V15 H9 Z M9,2 V6 M15,2 V6 M9,18 V22 M15,18 V22 M2,9 H6 M2,15 H6 M18,9 H22 M18,15 H22",
            "ram"=>"M3,6 H21 V16 H3 Z M6,9 H10 V13 H6 Z M14,9 H18 V13 H14 Z M5,16 V20 M9,16 V20 M15,16 V20 M19,16 V20",
            // A board, cooling fan, bracket and PCIe contacts: not a monitor glyph.
            "gpu"=>"M3,5 H21 V17 H3 Z M1,3 V20 H4 M6,17 V20 M9,17 V20 M12,17 V20 M16,17 V20 M19,17 V20 M12,7 A4,4 0 1 1 11.99,7 M12,9 V13 M10,11 H14 M18,8 V14",
            "battery"=>"M3,7 H18 V17 H3 Z M20,10 V14 M6,10 V14 M9,10 V14 M12,10 V14",
            "clock"=>"M12,3 A9,9 0 1 1 11.99,3 M12,7 V12 L15.5,14",
            "disk-activity"=>"M2,12 H6 L9,5 L12,19 L15,8 L18,12 H22",
            _=>"M4,4 H20 V20 H4 Z M4,15 H20 M15,17 H17 M7,17 H8 M7,7 H17"
        };
        return new Path{Data=Geometry.Parse(geometry),Stroke=ink,StrokeThickness=1.5,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Width=19,Height=19,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
    }
    private static readonly ControlTemplate ButtonTemplate=(ControlTemplate)System.Windows.Markup.XamlReader.Parse("""
    <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Button">
      <Grid><ContentPresenter/><Border x:Name="Hover" CornerRadius="12" Margin="{TemplateBinding Padding}" Background="{TemplateBinding Foreground}" Opacity="0" IsHitTestVisible="False"/><Border x:Name="Focus" CornerRadius="12" Margin="{TemplateBinding Padding}" BorderThickness="1" BorderBrush="{TemplateBinding Foreground}" Visibility="Collapsed" IsHitTestVisible="False"/></Grid>
      <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="Hover" Property="Opacity" Value="0.09"/></Trigger><Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="Focus" Property="Visibility" Value="Visible"/></Trigger><Trigger Property="IsPressed" Value="True"><Setter TargetName="Hover" Property="Opacity" Value="0.18"/></Trigger></ControlTemplate.Triggers>
    </ControlTemplate>
    """);
    private IntPtr Message(IntPtr handle,int message,IntPtr wp,IntPtr lp,ref bool handled)
    {if(message==0x21){handled=true;return new IntPtr(3);}if(message==0x84){long packed=lp.ToInt64();var point=PointFromScreen(new Point((short)(packed&0xffff),(short)((packed>>16)&0xffff)));if(!pinHitContour.FillContains(point,.05,ToleranceType.Absolute)){handled=true;return new IntPtr(-1);}}return IntPtr.Zero;}
    internal bool ContainsScreenPoint(Point point)=>(IsVisible&&pinHitContour.FillContains(PointFromScreen(point),.05,ToleranceType.Absolute))||pins.Any(pin=>pin.Host?.ContainsScreenPoint(point)==true)||dragGhost?.ContainsScreenPoint(point)==true||pinMenu is {} menu&&WidgetMenuDismissal.Contains(menu,point);
    internal void DiagnosticShow(Rect workPixels,double scale,string corner,string[]? drives=null,MayFinderEdgeDemand demand=(MayFinderEdgeDemand)31,bool freePlacement=false)
    {
        if(!diagnostics||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Edge monitoring fixtures require isolated diagnostics.");
        fixtureDrives=drives??["C:"];fixtureDemand=demand;fixtureFreePlacement=freePlacement;fixture=(workPixels,scale,corner);Rebuild();
    }
    public void Dispose()
    {
        if(disposed)return;disposed=true;ClosePinMenu();StopPointerObserver();CancelDrag();visibility.Changed-=SharedPinVisibilityChanged;app.SettingsChanged-=Rebuild;app.Updated-=RefreshRuntime;widgets.Updated-=UpdateValues;app.DesktopLibraryVisibilityChanged-=LibraryVisibilityChanged;Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplaysChanged;
        if(observedStart!=null){observedStart.Activated-=StartChanged;observedStart.Deactivated-=StartChanged;observedStart.IsVisibleChanged-=StartVisibilityChanged;}
        widgets.RegisterEdgeDemand(MayFinderEdgeDemand.None);source?.RemoveHook(Message);foreach(var pin in pins){VisibilityTransition.Cancel(pin.Slide,TranslateTransform.XProperty);VisibilityTransition.Cancel(pin.Slide,TranslateTransform.YProperty);VisibilityTransition.Cancel(pin.Fade,PinFade.ValueProperty);pin.Fill?.BeginAnimation(HeightProperty,null);pin.Host?.Close();}Close();
    }
}
