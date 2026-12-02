using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// A local ComboBox skin retains WPF selection, search, scrolling and keyboard
// handling. Its separate Popup HWND owns its own native material and reading fill.
internal static class MayFinderDevicePicker
{
    private static readonly ConditionalWeakTable<ComboBox,State> states=new();
    private static readonly HashSet<State> open=new();
    internal static void DismissForHost(Window owner)
    {foreach(var state in new List<State>(open))state.Dismiss(owner);}
    internal static ComboBox Create(string caption,string displayMember="",string selectedValue="")
    {
        var picker=new ComboBox{MinHeight=34,Margin=new(0,4,0,8),DisplayMemberPath=displayMember,SelectedValuePath=selectedValue};
        UI.LocalizedName(picker,caption);Apply(picker);return picker;
    }
    internal static void Apply(ComboBox picker)
    {
        if(states.TryGetValue(picker,out _))return;
        string display=picker.DisplayMemberPath;picker.DisplayMemberPath="";TextSearch.SetTextPath(picker,display);
        picker.FontSize=12;picker.Foreground=MayFinderAppearance.Ink;picker.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        var text=new FrameworkElementFactory(typeof(TextBlock));text.SetBinding(TextBlock.TextProperty,display.Length==0?new Binding():new Binding(display));
        text.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);text.SetValue(TextBlock.FontSizeProperty,12d);text.SetValue(TextBlock.LineHeightProperty,17d);
        picker.ItemTemplate=new DataTemplate{VisualTree=text};
        picker.ItemContainerStyle=(Style)XamlReader.Parse("""
        <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="ComboBoxItem">
          <Setter Property="Foreground" Value="{DynamicResource MayFinderPickerInk}"/>
          <Setter Property="Padding" Value="9,8"/><Setter Property="MinHeight" Value="35"/>
          <Setter Property="HorizontalContentAlignment" Value="Stretch"/>
          <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ComboBoxItem">
            <Border x:Name="Item" Background="Transparent" CornerRadius="7" Padding="{TemplateBinding Padding}">
              <ContentPresenter HorizontalAlignment="Stretch"/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property="IsHighlighted" Value="True"><Setter TargetName="Item" Property="Background" Value="{DynamicResource MayFinderPickerSelection}"/></Trigger>
              <Trigger Property="IsSelected" Value="True"><Setter TargetName="Item" Property="Background" Value="{DynamicResource MayFinderPickerSelection}"/></Trigger>
              <Trigger Property="IsHighlighted" Value="True"><Setter Property="Foreground" Value="{DynamicResource MayFinderPickerSelectionInk}"/></Trigger>
              <Trigger Property="IsSelected" Value="True"><Setter Property="Foreground" Value="{DynamicResource MayFinderPickerSelectionInk}"/></Trigger>
              <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.5"/></Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate></Setter.Value></Setter>
        </Style>
        """);
        picker.Template=(ControlTemplate)XamlReader.Parse("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="ComboBox">
          <Grid>
            <ToggleButton Focusable="False" IsChecked="{Binding IsDropDownOpen,RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}" ClickMode="Press">
              <ToggleButton.Template><ControlTemplate><Border Background="{DynamicResource ControlFill}" BorderBrush="{DynamicResource ControlBorder}" BorderThickness="0.7" CornerRadius="9">
                <Path Data="M1,1 L5,5 9,1" Width="9" Height="5" Stroke="{DynamicResource MayFinderPickerInk}" StrokeThickness="1.2" Margin="0,0,12,0" HorizontalAlignment="Right" VerticalAlignment="Center"/>
              </Border></ControlTemplate></ToggleButton.Template>
            </ToggleButton>
            <TextBlock Text="{Binding __SELECTED__,RelativeSource={RelativeSource TemplatedParent}}" TextWrapping="NoWrap" TextTrimming="CharacterEllipsis" Foreground="{TemplateBinding Foreground}" Margin="11,7,32,7" VerticalAlignment="Center" IsHitTestVisible="False"/>
            <Popup x:Name="PART_Popup" Placement="Bottom" IsOpen="{TemplateBinding IsDropDownOpen}" AllowsTransparency="True" Focusable="False" PopupAnimation="None">
              <Border x:Name="PopupFrame" Width="{Binding ActualWidth,RelativeSource={RelativeSource TemplatedParent}}" MaxHeight="300" Background="{DynamicResource MayFinderPickerFill}" BorderBrush="{DynamicResource MayFinderPickerLine}" BorderThickness="0.7" CornerRadius="12" Padding="4">
                <ScrollViewer x:Name="PickerScroll" VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled" CanContentScroll="True" Padding="0">
                  <ItemsPresenter KeyboardNavigation.DirectionalNavigation="Contained"/>
                </ScrollViewer>
              </Border>
            </Popup>
          </Grid>
          <ControlTemplate.Triggers><Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.45"/></Trigger></ControlTemplate.Triggers>
        </ControlTemplate>
        """.Replace("__SELECTED__","SelectedItem"+(display.Length==0?"":"."+display)));
        var state=new State(picker);states.Add(picker,state);
    }
    internal static bool ContainsScreenPoint(Point point)
    {
        foreach(var state in open)if(state.Contains(point))return true;return false;
    }
    internal static FrameworkElement? PopupSurface(ComboBox picker)=>states.TryGetValue(picker,out var state)?state.Surface:null;
    internal static IntPtr PopupHandle(ComboBox picker)=>states.TryGetValue(picker,out var state)?state.Handle:IntPtr.Zero;
    internal static IntPtr BackdropHandle(ComboBox picker)=>states.TryGetValue(picker,out var state)?state.BackdropHandle:IntPtr.Zero;
    internal static bool MaterialActive(ComboBox picker)=>states.TryGetValue(picker,out var state)&&state.MaterialActive;
    internal static string MaterialStatus(ComboBox picker)=>states.TryGetValue(picker,out var state)?state.Status:"Not attached";
    internal static void SetMaterialForDiagnostics(ComboBox picker,bool enabled)
    {
        if(!Array.Exists(Environment.GetCommandLineArgs(),argument=>argument=="--isolated-diagnostics"))throw new InvalidOperationException("Material probes require isolated diagnostics.");
        if(states.TryGetValue(picker,out var state))state.SetDiagnosticMaterial(enabled);
    }
    internal static Brush ReadingFill=>Accessibility.HighContrast?SystemColors.WindowBrush:MayFinderAppearance.Light?Brushes.White:MayFinderAppearance.EffectiveStyle=="Dark"?SurfaceMaterial.Dark:GlassTransparency.Apply(UI.Brush("#D217242B"),minimumAlpha:.65);

    private sealed class State
    {
        private readonly ComboBox picker;
        private Popup? popup;
        private Border? surface;
        private HwndSource? source;
        private HwndSourceHook? hook;
        private NativeSurfaceBackdrop? material;
        private bool updating,scheduled,diagnosticSuppressed;
        private int width,height,dpi;
        private Geometry? contour;
        internal FrameworkElement? Surface=>surface;
        internal IntPtr Handle=>source?.Handle??IntPtr.Zero;
        internal IntPtr BackdropHandle=>material?.Handle??IntPtr.Zero;
        internal bool MaterialActive=>material?.MaterialActive==true;
        internal string Status {get;private set;}="Dropdown is closed";
        internal void Dismiss(Window owner){if(Window.GetWindow(picker)==owner)picker.IsDropDownOpen=false;}
        internal State(ComboBox picker)
        {
            this.picker=picker;
            Resources();
            picker.DropDownOpened+=Opened;picker.DropDownClosed+=(_,_)=>Close();
            picker.Unloaded+=(_,_)=>{picker.IsDropDownOpen=false;Close();};
        }
        private void Opened(object? sender,EventArgs args)
        {
            Resources();picker.ApplyTemplate();popup=picker.Template.FindName("PART_Popup",picker) as Popup;
            if(popup?.Child is not Border frame)return;
            surface=frame;MayFinderAppearance.Preserve(frame);frame.Background=ReadingFill;
            var point=picker.PointToScreen(new Point(picker.ActualWidth/2,picker.ActualHeight/2));
            var monitor=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)point.X,(int)point.Y));
            frame.MaxHeight=Math.Min(300,Math.Max(40,monitor.WorkingArea.Height/Native.Scale(monitor)-16));
            frame.SizeChanged+=SizeChanged;open.Add(this);Schedule();
        }
        private void Resources()
        {
            picker.Resources["MayFinderPickerFill"]=ReadingFill;picker.Resources["MayFinderPickerLine"]=MayFinderAppearance.Line;
            picker.Resources["MayFinderPickerInk"]=MayFinderAppearance.Ink;
            picker.Resources["MayFinderPickerSelection"]=Accessibility.HighContrast?SystemColors.HighlightBrush:MayFinderAppearance.Light?UI.Brush("#DFE7F0"):UI.Brush("#FF384A58");
            picker.Resources["MayFinderPickerSelectionInk"]=Accessibility.HighContrast?SystemColors.HighlightTextBrush:MayFinderAppearance.Ink;
        }
        private void SizeChanged(object sender,SizeChangedEventArgs args)=>Schedule();
        private void Schedule()
        {
            if(scheduled)return;scheduled=true;
            picker.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>{scheduled=false;if(picker.IsDropDownOpen)Update();});
        }
        private void Update()
        {
            if(updating||!picker.IsDropDownOpen||surface==null)return;
            updating=true;
            try
            {
                if(source==null)
                {
                    source=PresentationSource.FromVisual(surface) as HwndSource;if(source==null)return;
                    if(source.CompositionTarget is {} target)target.BackgroundColor=Colors.Transparent;
                    hook=(IntPtr h,int message,IntPtr wp,IntPtr lp,ref bool handled)=>{if(message is 0x47 or 0x5 or 0x2E0)Schedule();return IntPtr.Zero;};
                    source.AddHook(hook);
                    var conditions=SettingsBackdrop.ReadConditions();
                    bool allowed=!Motion.SimplifyEffects&&App.Current.Settings.MayFinderStyle=="Glass"&&!conditions.HighContrast&&conditions.Transparency&&!conditions.EnergySaver&&!conditions.Remote&&OperatingSystem.IsWindowsVersionAtLeast(10,0,22000);
                    try
                    {
                        if(allowed)material=new NativeSurfaceBackdrop(source.Handle,exception=>
                        {
                            // The dense WPF reading surface remains usable.
                            // Reopening the dropdown creates a fresh native target.
                            var failed=material;material=null;failed?.Dispose();Status="Dense readable dropdown fallback after initial composition failure: "+exception.Message;
                        });
                        Status=allowed?"Native Composition HostBackdrop on separate dropdown HWND with dense reading fill.":"Dense readable dropdown fallback; native blur disabled by theme or system policy.";
                    }
                    catch(Exception ex)when(ex is COMException or PlatformNotSupportedException or InvalidCastException)
                    {Status="Dense readable dropdown fallback: "+ex.Message;}
                }
                if(!Native.GetWindowRect(source.Handle,out var rect))return;
                int w=Math.Max(1,rect.Right-rect.Left),h=Math.Max(1,rect.Bottom-rect.Top),resolution=(int)GetDpiForWindow(source.Handle);if(resolution<=0)resolution=96;
                if(w!=width||h!=height||resolution!=dpi)
                {
                    width=w;height=h;dpi=resolution;double scale=dpi/96d;
                    contour=new RectangleGeometry(new Rect(0,0,width/scale,height/scale),12,12);contour.Freeze();
                    var region=MayFinderGlass.RoundedRegion(width,height,12,scale);
                    material?.CopyRegion(region);if(SetWindowRgn(source.Handle,region,true)==0)MayFinderGlass.DeleteObject(region);
                    material?.Update(width,height,12,scale,1,contour);
                }
                material?.Opacity(GlassTransparency.NativeOpacity());material?.Enabled(!diagnosticSuppressed&&!Motion.SimplifyEffects);material?.Sync();
            }
            finally{updating=false;}
        }
        internal bool Contains(Point point)
        {
            if(!picker.IsDropDownOpen||source==null||!Native.IsWindowVisible(source.Handle)||!Native.GetWindowRect(source.Handle,out var rect))return false;
            return point.X>=rect.Left&&point.X<rect.Right&&point.Y>=rect.Top&&point.Y<rect.Bottom;
        }
        internal void SetDiagnosticMaterial(bool enabled){diagnosticSuppressed=!enabled;material?.Enabled(enabled);}
        private void Close()
        {
            open.Remove(this);if(surface!=null)surface.SizeChanged-=SizeChanged;
            if(hook!=null&&source is {IsDisposed:false})source.RemoveHook(hook);hook=null;
            material?.Dispose();material=null;source=null;surface=null;popup=null;contour=null;width=height=dpi=0;Status="Dropdown is closed";
        }
    }
    [DllImport("user32.dll")]private static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll")]private static extern int SetWindowRgn(IntPtr window,IntPtr region,bool redraw);
}
