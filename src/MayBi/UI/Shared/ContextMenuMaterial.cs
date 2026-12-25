using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// WPF ContextMenu owns a Popup HWND, not a Window. Give that HWND the same
// retained HostBackdrop used by MayFinder, without changing native app menus.
// Paint stays opaque until the compositor confirms its first frame.
internal static class ContextMenuMaterial
{
    // Inherited by MenuItems, including popup children. Classic retains the old template.
    public static readonly DependencyProperty GlassProperty=DependencyProperty.RegisterAttached(
        "Glass",typeof(bool),typeof(ContextMenuMaterial),new FrameworkPropertyMetadata(false,FrameworkPropertyMetadataOptions.Inherits));
    public static bool GetGlass(DependencyObject element)=>(bool)element.GetValue(GlassProperty);
    public static void SetGlass(DependencyObject element,bool value)=>element.SetValue(GlassProperty,value);
    public static readonly DependencyProperty PreviewStyleProperty=DependencyProperty.RegisterAttached(
        "PreviewStyle",typeof(string),typeof(ContextMenuMaterial),new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.Inherits));
    public static string? GetPreviewStyle(DependencyObject element)=>(string?)element.GetValue(PreviewStyleProperty);
    public static void SetPreviewStyle(DependencyObject element,string? value)=>element.SetValue(PreviewStyleProperty,value);
    // MayDock menus (mockup A) paint their own DockMenu* resources; see MayDockMenuLook.
    public static readonly DependencyProperty DockProperty=DependencyProperty.RegisterAttached(
        "Dock",typeof(bool),typeof(ContextMenuMaterial),new FrameworkPropertyMetadata(false,FrameworkPropertyMetadataOptions.Inherits));
    public static bool GetDock(DependencyObject element)=>(bool)element.GetValue(DockProperty);
    public static void SetDock(DependencyObject element,bool value)=>element.SetValue(DockProperty,value);
    internal sealed record Palette(string Fill,string Selection,string Style);
    private static readonly DependencyProperty PaletteProperty=DependencyProperty.RegisterAttached(
        "Palette",typeof(Palette),typeof(ContextMenuMaterial),new PropertyMetadata(null));
    internal static void UsePalette(Control menu,Palette palette)=>menu.SetValue(PaletteProperty,palette);

    // Shared with Theme.xaml (ContextMenu and submenu CornerRadius).
    internal const int Radius=14;
    public static readonly DependencyProperty EnabledProperty=DependencyProperty.RegisterAttached(
        "Enabled",typeof(bool),typeof(ContextMenuMaterial),new PropertyMetadata(false,Changed));
    public static bool GetEnabled(DependencyObject element)=>(bool)element.GetValue(EnabledProperty);
    public static void SetEnabled(DependencyObject element,bool value)=>element.SetValue(EnabledProperty,value);
    private static readonly ConditionalWeakTable<Control,State> states=new();
    private static void Changed(DependencyObject element,DependencyPropertyChangedEventArgs args)
    {
        if(element is not Control menu||menu is not (ContextMenu or MenuItem))return;
        if((bool)args.NewValue){if(!states.TryGetValue(menu,out _))states.Add(menu,new State(menu));}
        else if(states.TryGetValue(menu,out var state)){state.Dispose();states.Remove(menu);}
    }
    internal static bool Active(Control menu)=>states.TryGetValue(menu,out var state)&&state.Active;
    internal static IntPtr Handle(Control menu)=>states.TryGetValue(menu,out var state)?state.Handle:IntPtr.Zero;
    internal static IntPtr BackdropHandle(Control menu)=>states.TryGetValue(menu,out var state)?state.BackdropHandle:IntPtr.Zero;
    internal static string Status(Control menu)=>states.TryGetValue(menu,out var state)?state.Status:"Not attached";
    private static Brush MenuPaint(string hex)
    {
        var paint=UI.Brush(hex);
        // Match MayBi's global glass palette rather than reintroducing a fixed
        // blue tint in the otherwise neutral dock, island and library.
        return App.Current?.Settings?.MayFinderStyle=="Glass"?UI.Brush(GlassTransparency.Tone(paint.Color).ToString()):paint;
    }
    internal static Brush ReadingFill(bool light,bool highContrast,bool nativeActive)
        =>highContrast?SystemColors.WindowBrush:MenuPaint(light?"#F7F7F7":nativeActive?"#D9202020":"#202020");
    internal static void SuppressForDiagnostics(Control menu,bool suppressed)
    {
        if(!MayFinderGlass.Measure)throw new InvalidOperationException("Menu material probes require isolated diagnostics.");
        if(states.TryGetValue(menu,out var state))state.Suppress(suppressed);
    }
    internal static void NativeOpacityForDiagnostics(Control menu,double opacity)
    {
        if(!MayFinderGlass.Measure)throw new InvalidOperationException("Menu material probes require isolated diagnostics.");
        if(states.TryGetValue(menu,out var state))state.NativeOpacity(opacity);
    }

    private sealed class State:IDisposable
    {
        private readonly Control menu;
        private HwndSource? source;
        private HwndSourceHook? hook;
        private NativeSurfaceBackdrop? material;
        private App? owner;
        private bool queued,updating,attempted,suppressed;
        private int width,height,dpi;
        private double diagnosticOpacity=1;
        private (string Style,bool Simplified,SettingsBackdrop.Conditions Conditions)? policy;
        internal bool Active=>material?.MaterialActive==true&&!suppressed;
        internal IntPtr Handle=>source?.Handle??IntPtr.Zero;
        internal IntPtr BackdropHandle=>material?.Handle??IntPtr.Zero;
        internal string Status {get;private set;}="Menu is closed";
        private bool IsOpen=>menu is ContextMenu context?context.IsOpen:((MenuItem)menu).IsSubmenuOpen;
        private Palette? CustomPalette=>menu.GetValue(PaletteProperty) as Palette;
        private bool Dock=>GetDock(menu);
        private int CornerRadius=>Dock?(int)((menu.TryFindResource("DockMenuRounding") as double?)??16):GlassStyle?16:Radius;
        private bool GlassStyle=>!Accessibility.HighContrast&&(GetPreviewStyle(menu)??App.Current?.Settings?.ContextMenuStyle)=="Glass";
        private FrameworkElement? Surface=>menu is ContextMenu?menu:(menu.Template?.FindName("PART_Popup",menu) as Popup)?.Child as FrameworkElement;
        internal State(Control menu)
        {
            this.menu=menu;MayFinderAppearance.Preserve(menu);
            if(menu is ContextMenu context){context.Opened+=Opened;context.Closed+=Closed;}
            else if(menu is MenuItem item){item.SubmenuOpened+=Opened;item.SubmenuClosed+=Closed;item.Loaded+=PrepareSubmenu;if(item.IsLoaded)PrepareSubmenu(item,new RoutedEventArgs());}
            menu.Unloaded+=Unloaded;if(menu is ContextMenu)Paint();if(IsOpen)Opened(menu,new RoutedEventArgs());
        }
        private void Paint()
        {
            if(Dock){MayDockMenuLook.Paint(menu,Active);return;}
            bool high=Accessibility.HighContrast,light=MayFinderAppearance.Light;
            bool glass=GlassStyle;SetGlass(menu,glass);
            var palette=high?null:CustomPalette;
            var ink=high?SystemColors.WindowTextBrush:palette!=null?UI.ContrastText(palette.Fill):light?UI.Brush("#202331"):Brushes.White;
            var line=high?SystemColors.WindowTextBrush:palette!=null?TranslucentInk(ink,105):MenuPaint(light?"#A7A7A7":"#616161");
            // Local resources also protect MenuItem hover/check text from the
            // transparent parent panel's ControlFill and selection palette.
            menu.Resources["ControlText"]=ink;menu.Resources["ControlBorder"]=line;
            menu.Resources["SelectionFill"]=high?SystemColors.HighlightBrush:palette!=null?UI.Brush(palette.Selection):MenuPaint(glass?(light?"#D6E3DD":"#486156"):light?"#E3E3E3":"#414141");
            menu.Resources["SelectionText"]=high?SystemColors.HighlightTextBrush:palette!=null?UI.ContrastText(palette.Selection):ink;
            var fill=palette==null?(glass?MenuPaint(light?"#F0F5F1":Active?"#E31B2923":"#1B2923"):ReadingFill(light,high,Active)):UI.Brush(Active?"#E8"+palette.Fill[1..]:palette.Fill);
            menu.Resources["MenuAccent"]=high?SystemColors.HighlightBrush:
                App.Current==null&&Application.Current?.Resources["MenuAccent"] is SolidColorBrush standaloneAccent?standaloneAccent:
                SettingsTheme.AccentOn(ThemeSurface.Menus,light,ink);
            menu.Resources["ContextMenuFill"]=fill;menu.Resources["ContextMenuLine"]=line;
            if(menu is ContextMenu){menu.SetCurrentValue(Control.BackgroundProperty,fill);menu.SetCurrentValue(Control.ForegroundProperty,ink);menu.SetCurrentValue(Control.BorderBrushProperty,line);}
        }
        private static Brush TranslucentInk(Brush ink,byte alpha)=>ink is SolidColorBrush solid
            ? UI.Brush(Color.FromArgb(alpha,solid.Color.R,solid.Color.G,solid.Color.B).ToString()) : ink;
        private void Opened(object? sender,RoutedEventArgs args)
        {
            if(menu is MenuItem&&args.OriginalSource!=null&&!ReferenceEquals(args.OriginalSource,menu))return;
            if(menu is ContextMenu context)
            {
                AdjacentContextMenu.FitRoot(context,Dock?MayDockMenuShadow.Space:null);
                // Root menus open with the same soft scale-and-fade as submenus.
                if(context.Template?.FindName("MenuSurface",context) is Border {Child:FrameworkElement rootContent})
                {
                    MayFinderPopupMotion.Prepare(rootContent);
                    MayFinderPopupMotion.Open(rootContent,new Point(.5,0));
                }
            }
            if(menu is MenuItem item)
            {
                PrepareSubmenu(item,args);
                if(Surface is Border {Child:FrameworkElement content})
                {
                    MayFinderPopupMotion.Prepare(content);
                    MayFinderPopupMotion.Open(content,new Point(0,.2));
                }
            }
            Paint();if(!Dock)MenuItemIcons.Fill((ItemsControl)menu,menu.Resources["ControlText"] as Brush??menu.Foreground);menu.SizeChanged-=Sized;menu.SizeChanged+=Sized;
            if(owner==null&&Application.Current is App app){owner=app;owner.SettingsChanged+=SettingsChanged;}
            Schedule();
        }
        private void PrepareSubmenu(object sender,RoutedEventArgs args)
        {
            if(menu is MenuItem item&&item.Template?.FindName("PART_Popup",item) is Popup popup)
                AdjacentContextMenu.Configure(popup,item,Dock?MayDockMenuShadow.Space:null);
        }
        private void SettingsChanged(){ResetMaterial();Paint();Schedule();}
        private void Sized(object sender,SizeChangedEventArgs args)=>Schedule();
        private void Schedule()
        {
            if(queued)return;queued=true;
            menu.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>{queued=false;if(IsOpen)Update();});
        }
        private void Update()
        {
            if(updating||!IsOpen)return;updating=true;
            try
            {
                if(source==null)
                {
                    var surface=Surface;if(surface==null)return;
                    source=PresentationSource.FromVisual(surface) as HwndSource;if(source==null)return;
                    if(source.CompositionTarget is {} target)target.BackgroundColor=Colors.Transparent;
                    hook=(IntPtr hwnd,int message,IntPtr wp,IntPtr lp,ref bool handled)=>
                    {
                        if(message is 0x31E or 0x31A or 0x1A){ResetMaterial();Paint();Schedule();}
                        else if(message is 0x47 or 0x5 or 0x2E0)Schedule();
                        return IntPtr.Zero;
                    };
                    source.AddHook(hook);
                }
                var conditions=SettingsBackdrop.ReadConditions() with{HighContrast=Accessibility.HighContrast};
                string style=Dock?MayFinderAppearance.EffectiveStyle:CustomPalette?.Style??(GlassStyle?"Glass":owner?.Settings?.MayFinderStyle??"Dark");
                var next=(style,Motion.SimplifyEffects,conditions);
                if(policy!=next){ResetMaterial();policy=next;}
                bool allowed=!suppressed&&MayFinderGlass.NativeAllowed(style,true,Motion.SimplifyEffects,conditions,OperatingSystem.IsWindowsVersionAtLeast(10,0,22000));
                if(allowed&&!attempted)
                {
                    attempted=true;
                    material=new NativeSurfaceBackdrop(source.Handle,exception=>
                    {
                        Release();Paint();Status="Opaque readable menu fallback after composition failure: "+exception.Message;
                    },()=>{if(IsOpen){Paint();Status="Native Composition HostBackdrop with dense readable menu tint; desktop pixels require screen capture verification.";}});
                }
                if(!Native.GetWindowRect(source.Handle,out var rect))return;
                int w=Math.Max(1,rect.Right-rect.Left),h=Math.Max(1,rect.Bottom-rect.Top),resolution=(int)GetDpiForWindow(source.Handle);if(resolution<=0)resolution=96;
                // MayDock menus keep a transparent margin for their shadow:
                // the backdrop is clipped to the surface inside it, and the
                // window keeps its full size so the shadow is not cut off.
                Rect? inner=Dock?DockSurface(source):null;
                if(width!=w||height!=h||dpi!=resolution||inner!=dockSurface)
                {
                    width=w;height=h;dpi=resolution;double scale=dpi/96d;dockSurface=inner;
                    if(inner is Rect r)
                    {
                        dockContour=new RectangleGeometry(r,CornerRadius,CornerRadius);dockContour.Freeze();
                        var region=MayFinderGlass.RoundedRegion(Math.Max(1,(int)Math.Round(r.Width*scale)),Math.Max(1,(int)Math.Round(r.Height*scale)),CornerRadius,scale);
                        OffsetRgn(region,(int)Math.Round(r.X*scale),(int)Math.Round(r.Y*scale));
                        material?.CopyRegion(region);MayFinderGlass.DeleteObject(region);
                    }
                    else
                    {
                        dockContour=null;
                        var region=MayFinderGlass.RoundedRegion(w,h,CornerRadius,scale);
                        material?.CopyRegion(region);if(SetWindowRgn(source.Handle,region,true)==0)MayFinderGlass.DeleteObject(region);
                    }
                }
                material?.Update(width,height,CornerRadius,dpi/96d,1,dockContour);
                material?.Opacity(GlassTransparency.NativeOpacity()*diagnosticOpacity);material?.Enabled(allowed);material?.Sync();Paint();
                if(!allowed)Status="Opaque readable menu fallback; native blur disabled by theme, Eco or system policy.";
                else if(material?.MaterialActive!=true)Status="Opaque readable menu while native composition is unavailable or pending.";
            }
            catch(Exception ex)when(ex is COMException or PlatformNotSupportedException or InvalidCastException or InvalidOperationException or ArgumentException)
            {Release();Paint();Status="Opaque readable menu fallback: "+ex.Message;}
            finally{updating=false;}
        }
        private Rect? dockSurface;private RectangleGeometry? dockContour;
        // The menu surface inside the popup window, in DIPs from its top left.
        private Rect? DockSurface(HwndSource window)
        {
            var surface=menu is ContextMenu context?context.Template?.FindName("MenuSurface",context) as FrameworkElement:Surface;
            if(surface==null||window.RootVisual is not Visual root||!surface.IsDescendantOf(root)||surface.ActualWidth<1||surface.ActualHeight<1)return null;
            var r=surface.TransformToAncestor(root).TransformBounds(new Rect(surface.RenderSize));
            return new Rect(Math.Round(r.X,2),Math.Round(r.Y,2),Math.Round(r.Width,2),Math.Round(r.Height,2));
        }
        private void Release(){var old=material;material=null;old?.Dispose();}
        private void ResetMaterial(){Release();policy=null;attempted=false;width=height=dpi=0;dockSurface=null;dockContour=null;}
        internal void Suppress(bool value){suppressed=value;ResetMaterial();Paint();Schedule();}
        internal void NativeOpacity(double value){diagnosticOpacity=Math.Clamp(value,0,1);material?.Opacity(GlassTransparency.NativeOpacity()*diagnosticOpacity);}
        private void Closed(object? sender,RoutedEventArgs args){if(menu is ContextMenu||ReferenceEquals(args.OriginalSource,menu))Close();}
        private void Unloaded(object sender,RoutedEventArgs args)=>Close();
        private void Close()
        {
            menu.SizeChanged-=Sized;if(owner!=null){owner.SettingsChanged-=SettingsChanged;owner=null;}
            if(hook!=null&&source is {IsDisposed:false})source.RemoveHook(hook);hook=null;
            ResetMaterial();source=null;
            if(menu is ContextMenu)Paint();
            else
            {
                foreach(string key in new[]{"ControlText","ControlBorder","SelectionFill","SelectionText","ContextMenuFill","ContextMenuLine","MenuAccent"})menu.Resources.Remove(key);
                foreach(string key in MayDockMenuLook.ResourceKeys)menu.Resources.Remove(key);
            }
            Status="Menu is closed";
        }
        public void Dispose()
        {
            Close();if(menu is ContextMenu context){context.Opened-=Opened;context.Closed-=Closed;}
            else if(menu is MenuItem item){item.SubmenuOpened-=Opened;item.SubmenuClosed-=Closed;item.Loaded-=PrepareSubmenu;}
            menu.Unloaded-=Unloaded;
        }
    }
    [DllImport("user32.dll")]private static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll")]private static extern int SetWindowRgn(IntPtr window,IntPtr region,bool redraw);
    [DllImport("gdi32.dll")]private static extern int OffsetRgn(IntPtr region,int x,int y);
}
