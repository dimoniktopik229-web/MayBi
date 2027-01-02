using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using NAudio.CoreAudioApi;
using Windows.Devices.Radios;

namespace MayBi;
internal sealed partial class MayFinderPanels : IDisposable
{
    private readonly MayFinderSystem system;
    private readonly MayFinderDisplay display;
    private readonly MayFinderProjection projection;
    private readonly MayFinderWindowActions windowActions;
    private readonly MayFinderDesktop desktop;
    private readonly App desktopApp;
    private readonly Lazy<DesktopIconLayouts> desktopIconLayouts;
    private readonly PeripheralBatteryReminder peripheralBattery;
    private readonly Action openWallpapers;
    private readonly Func<IntPtr> targetWindow;
    private readonly Action<string> navigate;
    private CancellationTokenSource lifetime=new();
    private DispatcherTimer? meterTimer;
    private MMDevice? meterDevice;
    private NAudio.CoreAudioApi.WasapiCapture? meterCapture;
    private bool disposed;
    private MayFinderNeighbourPane? neighbour;
    private Action? refreshControlRadios;
    private int pairingOperations;
    internal bool PairingInProgress=>pairingOperations>0;
    internal bool Diagnostics=>system.Diagnostics;
    internal int NativeWriteCount=>system.NativeWriteCount+display.NativeWriteCount+projection.NativeWriteCount+windowActions.NativeWriteCount+desktop.NativeWriteCount;
    internal MayFinderPanels(App app,bool diagnostics,Action<string> navigate,PeripheralBatteryReminder peripheralBattery,Func<IntPtr>? targetWindow=null)
    {system=new(diagnostics,app.Settings);display=new(diagnostics);projection=new(diagnostics);windowActions=new(diagnostics);desktop=new(diagnostics);desktopApp=app;desktopIconLayouts=new(()=>new(app.Store,diagnostics?new SyntheticDesktopIconLayout():new ShellDesktopIconLayout()));openWallpapers=()=>{if(!diagnostics)app.ShowSettings("Wallpapers");};this.navigate=navigate;this.peripheralBattery=peripheralBattery;this.targetWindow=targetWindow??(()=>IntPtr.Zero);}
    internal void Activate()=>refreshControlRadios?.Invoke();
    internal void Deactivate(){refreshControlRadios=null;neighbour?.Dispose();neighbour=null;lifetime.Cancel();lifetime.Dispose();lifetime=new();StopMeter();display.Revert();projection.Revert();}
    public void Dispose(){if(disposed)return;disposed=true;Deactivate();lifetime.Dispose();display.Dispose();projection.Dispose();}
    internal FrameworkElement Build(string id)
    {
        Deactivate();var p=new StackPanel{MinWidth=0};
        switch(id){case "wifi":Wifi(p);break;case "bluetooth":Bluetooth(p);break;case "display":Display(p);break;case "sound":Audio(p,false);break;case "microphone":Audio(p,true);break;case "focus":LinkPanel(p,Localization.Text("Focus assist"),Localization.Text("Focus sessions and notification rules are configured in Windows."),"quiethours");break;case "windows":WindowsPanel(p);break;case "mirror":ProjectionPanel(p);break;case "desktop":DesktopPanel(p);break;default:Control(p);break;}
        MayFinderAppearance.Apply(p);return p;
    }
    private static TextBlock Text(string text,double size=12,bool muted=false)=>new(){Text=text,FontSize=size,Foreground=muted?MayFinderAppearance.Muted:MayFinderAppearance.Ink,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,5)};
    private static Border Card(UIElement child)=>new(){Child=child,Background=MayFinderAppearance.Tile,CornerRadius=new CornerRadius(15),Padding=new Thickness(10),Margin=new Thickness(0,3,0,5)};
    private static Button Button(string caption,Action action)
    {
        var b=new Button{Content=Text(caption),HorizontalContentAlignment=HorizontalAlignment.Left,Padding=new Thickness(8,5,8,5),Margin=new Thickness(0,2,0,2),Background=MayFinderAppearance.Tile,Foreground=MayFinderAppearance.Ink,BorderThickness=new Thickness(0),MinHeight=32};Motion.Button(b);UI.Named(b,caption);b.Click+=(_,_)=>action();return b;
    }
    private static void Add(Panel panel,params UIElement[] items){foreach(var item in items)panel.Children.Add(item);}
    private void LinkPanel(Panel p,string title,string body,string page){var section=new StackPanel();Add(section,Text(title,13),Text(body,11,true));Add(p,Card(section),BorderedAction("settings",Localization.Text("Open Windows settings"),()=>system.Settings(page)));}
    internal static FrameworkElement Symbol(string name,double size=18,Brush? ink=null)
    {
        ink??=MayFinderAppearance.Ink;if(name is not ("windows" or "projection" or "wifi" or "bluetooth" or "headphones" or "keyboard" or "disconnect" or "ethernet" or "check" or "info" or "lock"))return Icons.Create(name,size,ink);
        string data=name switch{"windows"=>"M3,3 H21 V21 H3 Z M3,8 H21 M11,8 V21","projection"=>"M8,4 H22 V17 H13 M2,12 A10,10 0 0 1 12,22 M2,17 A5,5 0 0 1 7,22 M2,21 L3,22","wifi"=>"M2,8 Q12,-1 22,8 M5,12 Q12,5 19,12 M8,16 Q12,12 16,16 M12,20 L12.01,20","headphones"=>"M3,14 V11 A9,9 0 0 1 21,11 V14 M3,12 H7 V21 H3 Z M17,12 H21 V21 H17 Z","keyboard"=>"M2,5 H22 V19 H2 Z M6,9 H7 M11,9 H12 M16,9 H17 M6,13 H7 M11,13 H12 M16,13 H17 M8,16 H16","disconnect"=>"M8,4 L4,8 9,13 13,9 Z M16,11 L11,16 16,21 21,16 Z M2,2 L22,22","ethernet"=>"M3,4 H21 V17 H16 V21 H8 V17 H3 Z M7,8 V12 M11,8 V12 M15,8 V12 M19,8 V12","check"=>"M4,12 L9,17 20,6","info"=>"M12,2 A10,10 0 1 1 11.99,2 M12,10 V17 M12,6 L12.01,6","lock"=>"M5,10 H19 V22 H5 Z M8,10 V6 A4,4 0 0 1 16,6 V10 M12,14 V18",_=>"M12,2 V22 L19,16 5,6 M5,18 L19,8 12,2"};
        var canvas=new Canvas{Width=24,Height=24};canvas.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(data),Stroke=ink,StrokeThickness=1.7,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round});return new Viewbox{Width=size,Height=size,Child=canvas,IsHitTestVisible=false};
    }
    private static Button IconRow(string icon,string title,string? detail,Action action,bool vertical=false)
    {
        var b=Button("",action);UI.Named(b,title);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=new Thickness(6);b.Background=Brushes.Transparent;
        var row=new StackPanel{Orientation=vertical?Orientation.Vertical:Orientation.Horizontal};var symbol=Symbol(icon,vertical?21:17);symbol.Margin=new Thickness(vertical?0:2,2,vertical?0:9,vertical?5:0);symbol.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(symbol);
        var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};var titleBlock=Text(title,vertical?10:12);titleBlock.Margin=new Thickness(0,1,0,1);if(vertical)titleBlock.TextAlignment=TextAlignment.Center;labels.Children.Add(titleBlock);if(detail!=null){var secondary=Text(detail,11,true);secondary.Margin=new Thickness(0,2,0,0);labels.Children.Add(secondary);}row.Children.Add(labels);b.Content=row;return b;
    }
    private static Button SystemLink(string title,Action action)=>IconRow("chevron-right",title,null,action);
    private static Button ControlTile(string icon,string title,string? detail,Action action,double size=12)
    {
        var button=Button("",action);UI.Named(button,title);button.Padding=new Thickness(5,8,5,8);button.Margin=new Thickness(0);button.MinHeight=42;button.Background=Brushes.Transparent;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        var row=new Grid();row.ColumnDefinitions.Add(new(){Width=new GridLength(27)});row.ColumnDefinitions.Add(new(){Width=new GridLength(8)});row.ColumnDefinitions.Add(new());
        var disc=new Border{Width=27,Height=27,CornerRadius=new(13.5),Background=Accessibility.HighContrast?SystemColors.ControlBrush:UI.Brush("#50626E74"),VerticalAlignment=VerticalAlignment.Center,Child=Symbol(icon,15)};MayFinderAppearance.Preserve(disc);row.Children.Add(disc);
        var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(labels,2);var name=Text(title,size);name.Margin=new Thickness(0);name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;labels.Children.Add(name);
        if(detail!=null){var secondary=Text(detail,11,true);secondary.Margin=new Thickness(0,2,0,0);secondary.TextWrapping=TextWrapping.NoWrap;secondary.TextTrimming=TextTrimming.CharacterEllipsis;labels.Children.Add(secondary);}row.Children.Add(labels);button.Content=row;return button;
    }
    private void Control(Panel p)
    {
        var controlStatus=Text("",11,true);
        var top=new Grid();top.ColumnDefinitions.Add(new ColumnDefinition());top.ColumnDefinitions.Add(new ColumnDefinition());
        var connections=new Grid{MinHeight=115};connections.RowDefinitions.Add(new());connections.RowDefinitions.Add(new());var wifi=ControlTile("wifi","Wi-Fi",Localization.Text("Checking…"),()=>navigate("wifi"));var bluetooth=ControlTile("bluetooth","Bluetooth",Localization.Text("Checking…"),()=>navigate("bluetooth"));Grid.SetRow(bluetooth,1);connections.Children.Add(wifi);connections.Children.Add(bluetooth);
        void RadioTile(Button tile,string icon,MayFinderRadio state)
        {
            if(tile.Content is not Grid row)return;var disc=row.Children.OfType<Border>().First();disc.Background=state.Enabled?UI.Brush("#2479EE"):MayFinderAppearance.Tile;disc.Child=Symbol(icon,15,state.Enabled?Brushes.White:MayFinderAppearance.Ink);
            if(row.Children.OfType<StackPanel>().FirstOrDefault() is StackPanel labels&&labels.Children.Count>1)((TextBlock)labels.Children[1]).Text=!state.Available?Localization.Text("Unavailable"):state.Enabled?Localization.Text("On"):Localization.Text("Off");
        }
        int radioGeneration=0;
        void RefreshRadios()
        {
            int request=++radioGeneration;
            Run(()=>system.RadioInfo(RadioKind.WiFi),state=>{if(request==radioGeneration)RadioTile(wifi,"wifi",state);},controlStatus);
            Run(()=>system.RadioInfo(RadioKind.Bluetooth),state=>{if(request==radioGeneration)RadioTile(bluetooth,"bluetooth",state);},controlStatus);
        }
        refreshControlRadios=RefreshRadios;RefreshRadios();
        var left=Card(connections);left.CornerRadius=new(17);left.Padding=new Thickness(5);left.Margin=new Thickness(0,0,4,0);top.Children.Add(left);
        var right=new UniformGrid{Columns=2,Rows=2,Margin=new Thickness(4,0,0,0)};Grid.SetColumn(right,1);top.Children.Add(right);
        foreach(var (icon,caption,id) in new[]{("windows",Localization.Text("Windows"),"windows"),("projection",Localization.Text("Projection"),"mirror"),("focus",Localization.Text("Focus assist"),"focus"),("screen",Localization.Text("Desktop"),"desktop")})
        {
            var action=IconRow(icon,caption,null,()=>navigate(id),true);action.Padding=new Thickness(2);action.MinHeight=46;action.ToolTip=caption;
            if(action.Content is StackPanel content && content.Children.OfType<StackPanel>().FirstOrDefault() is StackPanel labels && labels.Children.OfType<TextBlock>().FirstOrDefault() is TextBlock label){label.Text=id switch{"focus"=>Localization.Text("Focus"),"desktop"=>Localization.Text("Desk"),_=>caption};label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;}
            var tile=Card(action);tile.CornerRadius=new(17);tile.Padding=new Thickness(2);tile.Margin=new Thickness(id is "windows" or "focus"?0:4,id is "focus" or "desktop"?4:0,id is "windows" or "focus"?4:0,id is "windows" or "mirror"?4:0);right.Children.Add(tile);
        }
        p.Children.Add(top);
        Grid LevelCard(string caption,Action open,bool microphone,out TextBlock output)
        {
            var body=new StackPanel();var header=new Grid{Margin=new Thickness(0,0,0,5)};header.ColumnDefinitions.Add(new());header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            var link=UI.CaptionButton(caption,open);link.Background=Brushes.Transparent;link.Margin=new Thickness(0);link.Padding=new Thickness(0);link.MinHeight=22;link.HorizontalAlignment=HorizontalAlignment.Left;var label=new StackPanel{Orientation=Orientation.Horizontal};var text=Text(caption,12);text.Margin=new Thickness(0);label.Children.Add(text);var arrow=Icons.Create("chevron-right",12,MayFinderAppearance.Ink);arrow.Margin=new Thickness(5,0,0,0);label.Children.Add(arrow);link.Content=label;header.Children.Add(link);
            output=Text("—",11,true);output.Margin=new Thickness(0);output.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(output,1);header.Children.Add(output);body.Children.Add(header);
            var row=new Grid{MinHeight=21};row.ColumnDefinitions.Add(new());if(microphone){row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});var mic=Icons.Button("mic",Localization.Text("Microphone"),()=>navigate("microphone"),false,25);mic.Width=25;mic.Height=25;mic.MinHeight=0;mic.Padding=new Thickness(5);mic.Margin=new Thickness(7,0,0,0);mic.Background=Brushes.Transparent;mic.Content=Symbol("mic",15);Grid.SetColumn(mic,1);row.Children.Add(mic);}body.Children.Add(row);
            var card=Card(body);card.CornerRadius=new(17);card.Margin=new Thickness(0,8,0,0);p.Children.Add(card);return row;
        }
        var brightnessRow=LevelCard(Localization.Text("Display"),()=>navigate("display"),false,out var brightnessOutput);
        Run(()=>system.ReadBrightness(),result=>{if(result.Supported&&result.Value is double value)brightnessRow.Children.Add(ControlSlider(value,v=>Run(()=>system.SetBrightness(v,result.Display),ok=>{if(!ok)controlStatus.Text=Localization.Text("Could not change the monitor brightness.");},controlStatus),brightnessOutput,Localization.Text("Screen brightness")));else brightnessRow.Children.Add(Text(Localization.Text(result.Status),11,true));},controlStatus);
        var soundRow=LevelCard(Localization.Text("Sound"),()=>navigate("sound"),true,out var soundOutput);
        Run(()=>Task.Run<double?>(()=>{if(system.Diagnostics)return .65;using var e=new MMDeviceEnumerator();if(!e.HasDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia))return null;using var d=e.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);return (double)d.AudioEndpointVolume.MasterVolumeLevelScalar;}),level=>soundRow.Children.Add(level is not double loud?Text(Localization.Text("No audio device"),11,true):ControlSlider(loud*100,v=>{if(system.Diagnostics)return;try{using var e=new MMDeviceEnumerator();using var d=e.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);system.Write(()=>d.AudioEndpointVolume.MasterVolumeLevelScalar=(float)(v/100));}catch(Exception ex){controlStatus.Text=ex.Message;}},soundOutput,Localization.Text("Master volume"))),controlStatus);
        p.Children.Add(controlStatus);
    }
    internal static Slider ControlSlider(double value,Action<double> write,TextBlock output,string? caption=null)
    {
        var slider=Slider(value,write);UI.Named(slider,caption??Localization.Text("Level"));slider.Height=21;slider.Margin=new Thickness(0);slider.VerticalAlignment=VerticalAlignment.Center;
        slider.Resources["MayFinderLevelTrack"]=Accessibility.HighContrast?SystemColors.ControlBrush:UI.Brush("#4098A8B5");slider.Resources["MayFinderLevelFill"]=Accessibility.HighContrast?SystemColors.HighlightBrush:MayFinderAppearance.Ink;slider.Resources["MayFinderLevelThumb"]=Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White;
        slider.Template=XamlTemplates.Control("""
        <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Slider">
          <Grid Height="21" Background="Transparent">
            <Border Height="19" CornerRadius="9.5" Background="{DynamicResource MayFinderLevelTrack}" VerticalAlignment="Center"/>
            <Track x:Name="PART_Track" Minimum="{TemplateBinding Minimum}" Maximum="{TemplateBinding Maximum}" Value="{TemplateBinding Value}" IsDirectionReversed="False">
              <Track.DecreaseRepeatButton><RepeatButton Command="Slider.DecreaseLarge" Focusable="False"><RepeatButton.Template><ControlTemplate TargetType="RepeatButton"><Border Height="19" CornerRadius="9.5" Background="{DynamicResource MayFinderLevelFill}"/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
              <Track.Thumb><Thumb Width="21" Height="21"><Thumb.Template><ControlTemplate TargetType="Thumb"><Border CornerRadius="10.5" Background="{DynamicResource MayFinderLevelThumb}" BorderBrush="#A0FFFFFF" BorderThickness="1"/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
              <Track.IncreaseRepeatButton><RepeatButton Command="Slider.IncreaseLarge" Focusable="False"><RepeatButton.Template><ControlTemplate TargetType="RepeatButton"><Border Background="Transparent"/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>
            </Track>
          </Grid>
          <ControlTemplate.Triggers><Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.4"/></Trigger></ControlTemplate.Triggers>
        </ControlTemplate>
        """);
        MayFinderAppearance.Preserve(slider);void RefreshOutput()=>output.Text=$"{slider.Value:0}%";slider.ValueChanged+=(_,_)=>RefreshOutput();RefreshOutput();return slider;
    }
    private Action<bool> LocalTabs(Panel p,string second,Panel overview,Panel detail,Action? selectDetail=null)
    {
        var select=SegmentedTabs(p,(Localization.Text("Overview"),overview,null),(second,detail,selectDetail));return details=>select(details?1:0);
    }
    private void Display(Panel p)
    {
        var status=Text("",11,true);
        var monitors=MayFinderDevicePicker.Create("Display monitor");monitors.Margin=new(0,3,0,8);
        Add(p,Text(Localization.Text("Monitor"),11,true),monitors);
        var overview=new StackPanel();var screen=new StackPanel();var placement=new StackPanel();
        SegmentedTabs(p,(Localization.Text("Overview"),overview,null),(Localization.Text("Screen"),screen,null),(Localization.Text("Arrangement"),placement,null));
        var brightness=new StackPanel();overview.Children.Add(Card(brightness));
        var color=new StackPanel();overview.Children.Add(Card(color));
        var summary=Text(Localization.Text("Checking monitor…"),11,true);overview.Children.Add(Card(summary));
        var preferences=new StackPanel();var theme=Text(Localization.Text("Reading Windows theme…"),11,true);
        Add(preferences,theme,Text(Localization.Text("Switching the theme and night light from MayBi is not available yet. Windows does not report the night light state to this app."),11,true));
        overview.Children.Add(MayFinderDisclosure.Create(Localization.Text("Windows theme and night light"),preferences));Run(()=>Task.Run(display.ThemeStatus),value=>theme.Text=value,status);

        var current=Text("",11,true);var modes=MayFinderDevicePicker.Create("Display mode");var orientation=MayFinderDevicePicker.Create("Display orientation");
        orientation.ItemsSource=new[]{Localization.Text("Landscape orientation"),Localization.Text("Portrait · 90°"),Localization.Text("Landscape · 180°"),Localization.Text("Portrait · 270°")};
        MayFinderDisplayMonitor[] screens=[];int selectionRequest=0,shownRequest=0,brightnessRequest=0;string shownDevice="";
        Button? confirm=null,revert=null,preview=null,move=null;
        void Pending()
        {
            var visible=display.PreviewActive?Visibility.Visible:Visibility.Collapsed;
            if(confirm!=null)confirm.Visibility=visible;if(revert!=null)revert.Visibility=visible;
        }
        // Modes and colour belong to one monitor and one answer. Until the answer for the current choice arrives nothing here may act.
        bool Shown(string device)=>shownRequest==selectionRequest&&(monitors.SelectedItem as MayFinderDisplayMonitor)?.Device==device;
        void Restored(){status.Text=display.LastRestoreStatus;Pending();RefreshSelected();}
        void ReadBrightness(string device)
        {
            int request=++brightnessRequest;brightness.Children.Clear();brightness.Children.Add(Text(Localization.Text("Reading brightness…"),11,true));
            Run(()=>system.ReadBrightness(device),result=>
            {
                if(request!=brightnessRequest)return;brightness.Children.Clear();
                var heading=new Grid();heading.ColumnDefinitions.Add(new());heading.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
                heading.Children.Add(Text(Localization.Text("Brightness"),12));var value=Text("",11,true);Grid.SetColumn(value,1);heading.Children.Add(value);brightness.Children.Add(heading);
                if(result.Supported&&result.Value is double level)
                {
                    var slider=ControlSlider(level,v=>Run(()=>system.SetBrightness(v,result.Display),ok=>{if(!ok)status.Text=Localization.Text("Could not change the monitor brightness.");},status),value);
                    UI.Named(slider,Localization.Text("Screen brightness"));brightness.Children.Add(slider);
                }
                else brightness.Children.Add(Text(Localization.Text(result.Status),11,true));
            },status);
        }
        void RenderColor(MayFinderDisplayMonitor monitor,MayFinderColorState state)
        {
            color.Children.Clear();string caption=state.HdrSpecific?"HDR":Localization.Text("Advanced color · HDR / WCG");
            if(state.CanChange)
            {
                var toggle=CompactToggle(caption,state.Enabled,_=>{});bool updating=false;
                toggle.Click+=(_,_)=>{if(updating)return;if(!Shown(monitor.Device)){toggle.IsChecked=state.Enabled;return;}toggle.IsEnabled=false;status.Text=display.SetColor(monitor.Device,toggle.IsChecked==true);var actual=display.Color(monitor.Device);updating=true;toggle.IsChecked=actual.Enabled;updating=false;toggle.IsEnabled=actual.CanChange;Pending();RenderColor(monitor,actual);};
                color.Children.Add(ToggleLine(caption,toggle));
            }
            else color.Children.Add(Text(caption,12));
            color.Children.Add(Text(state.Status,11,true));
        }
        var anchors=MayFinderDevicePicker.Create("Reference display");var sides=MayFinderDevicePicker.Create("Display position");
        sides.ItemsSource=new[]{Localization.Text("Right"),Localization.Text("Left"),Localization.Text("Top"),Localization.Text("Bottom")};sides.SelectedIndex=0;
        var coordinates=Text("",11,true);var placementHelp=Text("",11,true);
        void RefreshSelected()
        {
            int request=++selectionRequest;modes.IsEnabled=orientation.IsEnabled=color.IsEnabled=false;if(preview!=null)preview.IsEnabled=false;
            if(monitors.SelectedItem is not MayFinderDisplayMonitor monitor)return;
            ReadBrightness(monitor.Device);
            if(monitor.Device!=shownDevice)
            {
                shownDevice="";modes.ItemsSource=null;current.Text=Localization.Text("Checking monitor…");summary.Text=monitor+"\n"+current.Text+"\n"+Localization.Text("Interface scale")+" · "+monitor.Scale.ToString("0")+"%";
                if(color.Children.Count>0&&color.Children[^1] is TextBlock old)old.Text=current.Text;
            }
            Run(()=>Task.Run(()=>(display.CurrentMode(monitor.Device),display.Modes(monitor.Device),display.Color(monitor.Device))),result=>
            {
                if(request!=selectionRequest)return;shownRequest=request;shownDevice=monitor.Device;color.IsEnabled=true;
                var active=result.Item1;current.Text=active?.ToString()??Localization.Text("Mode unavailable");
                summary.Text=monitor+"\n"+current.Text+"\n"+Localization.Text("Interface scale")+" · "+monitor.Scale.ToString("0")+"%";
                modes.ItemsSource=result.Item2;modes.SelectedItem=result.Item2.FirstOrDefault(m=>m.ToString()==active?.ToString())??result.Item2.FirstOrDefault();
                modes.IsEnabled=result.Item2.Length>0;orientation.IsEnabled=active!=null;orientation.SelectedIndex=active?.Native.DisplayOrientation??0;if(preview!=null)preview.IsEnabled=active!=null&&result.Item2.Length>0;
                RenderColor(monitor,result.Item3);
            },status);
            anchors.ItemsSource=screens.Where(s=>s.Device!=monitor.Device).ToArray();anchors.SelectedIndex=0;
            coordinates.Text=Localization.Text("Position")+": X "+monitor.X+" · Y "+monitor.Y+" · "+monitor.Width+" × "+monitor.Height;
            bool movable=!monitor.Primary && screens.Length>1;
            anchors.IsEnabled=sides.IsEnabled=movable;if(move!=null)move.IsEnabled=movable;
            placementHelp.Text=screens.Length<2?Localization.Text("Arrangement needs a second connected screen."):monitor.Primary?Localization.Text("The primary screen is the reference point. Choose a secondary screen to move it."):Localization.Text("The screen will sit flush against the chosen side, aligned to the top or left edge. The change can be undone.");
        }
        preview=Button(Localization.Text("Try this mode for 15 seconds"),()=>
        {
            if(modes.SelectedItem is not MayFinderDisplayMode mode || !Shown(mode.Device))return;
            Run(()=>display.Preview(MayFinderDisplay.Oriented(mode,Math.Max(0,orientation.SelectedIndex)),Restored),message=>{status.Text=message;Pending();},status);
        });preview.IsEnabled=false;
        Add(screen,current,Text(Localization.Text("Resolution and refresh rate"),11,true),modes,Text(Localization.Text("Orientation"),11,true),orientation,preview,
            MayFinderDisclosure.Create(Localization.Text("Interface scale"),Text(Localization.Text("The current scale is shown in the overview. Changing the scale from MayBi is not available yet."),11,true)));
        move=Button(Localization.Text("Try this arrangement for 15 seconds"),()=>
        {
            if(monitors.SelectedItem is not MayFinderDisplayMonitor monitor || anchors.SelectedItem is not MayFinderDisplayMonitor anchor)return;
            Run(()=>display.PreviewPlacement(monitor,anchor,(MayFinderDisplaySide)Math.Max(0,sides.SelectedIndex),Restored),message=>{status.Text=message;Pending();},status);
        });move.IsEnabled=false;
        Add(placement,coordinates,placementHelp,Text(Localization.Text("Relative to screen"),11,true),anchors,Text(Localization.Text("Side"),11,true),sides,move);
        confirm=Button(Localization.Text("Keep the new mode"),()=>{status.Text=display.Confirm();Pending();if(!display.PreviewActive)RefreshScreens();});
        revert=Button(Localization.Text("Revert to the previous mode"),()=>{display.Revert();Restored();});
        confirm.Visibility=revert.Visibility=Visibility.Collapsed;Add(p,confirm,revert,status,IconRow("reset",Localization.Text("Refresh screens"),null,RefreshScreens));
        void RefreshScreens()
        {
            string? selected=(monitors.SelectedItem as MayFinderDisplayMonitor)?.Device;
            if(display.PreviewActive){display.Revert();status.Text=display.LastRestoreStatus;Pending();}
            Run(()=>Task.Run(display.Snapshot),items=>
            {
                screens=items;monitors.ItemsSource=items;monitors.SelectedItem=items.FirstOrDefault(s=>s.Device==selected)??items.FirstOrDefault();
                if(items.Length==0){current.Text=summary.Text=Localization.Text("No screens connected");brightness.Children.Clear();color.Children.Clear();modes.ItemsSource=null;preview.IsEnabled=move.IsEnabled=false;}
            },status);
        }
        monitors.SelectionChanged+=(_,_)=>{display.Revert();Pending();RefreshSelected();};
        RefreshScreens();
    }
    private static Slider Slider(double value,Action<double> write)
    {
        var slider=new Slider{Minimum=0,Maximum=100,Value=Math.Clamp(value,0,100),Margin=new Thickness(0,5,0,9),IsMoveToPointEnabled=true};
        // Commit when an explicit gesture ends; construction and refresh never write to the OS.
        ControlFeedback.SetEnabled(slider,true);slider.PreviewMouseLeftButtonUp+=(_,_)=>write(slider.Value);slider.PreviewKeyUp+=(_,e)=>{if(e.Key is System.Windows.Input.Key.Left or System.Windows.Input.Key.Right or System.Windows.Input.Key.Up or System.Windows.Input.Key.Down or System.Windows.Input.Key.Home or System.Windows.Input.Key.End or System.Windows.Input.Key.PageUp or System.Windows.Input.Key.PageDown)write(slider.Value);};return slider;
    }
    private async void Run<T>(Func<Task<T>> work,Action<T> apply,TextBlock status)
    {
        var token=lifetime.Token;try{var result=await work();if(!token.IsCancellationRequested && !disposed)apply(result);}catch(Exception ex){if(!token.IsCancellationRequested && !disposed)status.Text=Localization.Text("Unavailable")+": "+ex.Message;}
    }
    private void StopMeter(){meterTimer?.Stop();meterTimer=null;var capture=meterCapture;meterCapture=null;if(capture!=null){try{capture.StopRecording();}catch{}capture.Dispose();}meterDevice?.Dispose();meterDevice=null;}
}





