using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MayBi;

public sealed partial class OverlayWindow
{
    private readonly DispatcherTimer privacyTimer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(1500)};
    private readonly TranslateTransform privacyPlace=new();
    private readonly StackPanel privacyDots=new(){VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left,
        Background=Brushes.Transparent,Opacity=0,IsHitTestVisible=false};
    private DeviceUser[] deviceUsers=[];
    private bool samplingDevices;
    private int privacyVersion;

    private void InitializePrivacyDot()
    {
        // Above the closed row, the preview and the panel, so the dots never fade with one of them.
        // They use the existing side padding; no space is taken from the clock, title or pages.
        Panel.SetZIndex(privacyDots,200);privacyDots.RenderTransform=privacyPlace;
        visuals.Children.Add(privacyDots);
        surface.ContourChanged+=PlacePrivacyDots;
        ToolTipService.SetInitialShowDelay(privacyDots,100);
        ToolTipService.SetShowDuration(privacyDots,int.MaxValue);
        privacyDots.MouseEnter+=(_,_)=>hoverDelay.Stop();
        privacyDots.MouseMove+=(_,_)=>hoverDelay.Stop();
        // On the closed island the dots are part of the row: a click still opens the panel.
        privacyDots.MouseLeftButtonUp+=(_,e)=>
        {
            if(expanded||peeking||e.Handled)return;
            e.Handled=true;compact.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent,compact));
        };
        privacyTimer.Tick+=ReadDevices;
        Loaded+=(_,_)=>ConfigurePrivacy();
        IsVisibleChanged+=(_,_)=>SyncPrivacyWatch();
        app.SettingsChanged+=ConfigurePrivacy;
        Closed+=(_,_)=>{app.SettingsChanged-=ConfigurePrivacy;privacyTimer.Stop();privacyVersion++;};
    }

    private void PlacePrivacyDots()
    {
        if(deviceUsers.Length==0)return;
        bool open=expanded||peeking||assistantPeeking;
        var place=PrivacyDotPolicy.Place(surface.ActualWidth,surface.SurfaceWidth,app.Settings.Height,surface.Notch,open,privacyDots.Children.Count);
        privacyPlace.X=place.X;privacyPlace.Y=place.Y;
    }

    // Isolated previews only: shows sample devices without reading the registry.
    internal ToolTip? DiagnosticDevices(DeviceUser[] users){ShowDevices(users,true);return privacyDots.ToolTip as ToolTip;}

    // Devices are read only while the dots can be seen: not while the island is hidden,
    // tucked away or masked by a game or fullscreen video.
    private bool PrivacyWatched=>IsLoaded&&!DiagnosticRun&&!app.DiagnosticMode&&app.Settings.PrivacyDotEnabled&&PrivacyDotPolicy.Watched(IsVisible,userHidden,gameSuppressed||fullscreenMasked,IsTucked);
    private void SyncPrivacyWatch(){if(PrivacyWatched!=privacyTimer.IsEnabled)ConfigurePrivacy();}

    private void ConfigurePrivacy()
    {
        privacyVersion++;
        privacyTimer.Stop();
        // Leaving also clears the dots, so the island never comes back with an old one.
        if(!PrivacyWatched)
        {
            ShowDevices([],true);return;
        }
        ShowDevices(deviceUsers.Where(u=>u.Camera||app.Settings.PrivacyDotMicrophone)
            .Select(u=>u with{Microphone=u.Microphone&&app.Settings.PrivacyDotMicrophone}).ToArray(),true);
        privacyTimer.Start();ReadDevices(null,EventArgs.Empty);
    }

    private async void ReadDevices(object? sender,EventArgs args)
    {
        if(samplingDevices||!privacyTimer.IsEnabled)return;
        samplingDevices=true;
        int version=privacyVersion;
        bool mic=app.Settings.PrivacyDotMicrophone;
        try
        {
            var users=await Task.Run(()=>PrivacyDotPolicy.Active(DeviceSamples(mic),mic,DeviceProcesses.Alive));
            if(version==privacyVersion&&!deviceUsers.SequenceEqual(users))ShowDevices(users,false);
        }
        finally{samplingDevices=false;}
        // The island came back or a setting changed during this read: its result was dropped, read again now.
        if(version!=privacyVersion)ReadDevices(null,EventArgs.Empty);
    }

    private static List<DeviceUsage> DeviceSamples(bool microphone)
    {
        const string root=@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";
        var result=new List<DeviceUsage>();
        void Read(string path,bool camera,bool nested=false)
        {
            try
            {
                using var parent=Registry.CurrentUser.OpenSubKey(path,writable:false);
                if(parent==null)return;
                foreach(string key in parent.GetSubKeyNames())
                {
                    if(!nested&&key.Equals("NonPackaged",StringComparison.OrdinalIgnoreCase)){Read(path+@"\"+key,camera,true);continue;}
                    try
                    {
                        using var child=parent.OpenSubKey(key,writable:false);
                        if(child?.GetValue("LastUsedTimeStart") is long start&&child.GetValue("LastUsedTimeStop") is long stop)
                            result.Add(new(key,start,stop,camera));
                    }
                    catch(Exception ex) when(Inaccessible(ex)){}
                }
            }
            catch(Exception ex) when(Inaccessible(ex)){}
        }
        static bool Inaccessible(Exception e)=>e is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException or ArgumentException;
        Read(root+"webcam",true);
        if(microphone)Read(root+"microphone",false);
        return result;
    }

    // A slow breath, never fully dark, so the dot can be seen at any moment.
    private void BlinkMicrophone(Border dot)
    {
        if(DiagnosticRun||app.DiagnosticMode||!Motion.Enabled||app.Settings.ReduceMotion||Accessibility.HighContrast)return;
        var blink=new DoubleAnimation(1,.35,TimeSpan.FromSeconds(1)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
        Timeline.SetDesiredFrameRate(blink,20);dot.BeginAnimation(OpacityProperty,blink);
    }

    private void ShowDevices(DeviceUser[] users,bool immediate)
    {
        bool wasVisible=deviceUsers.Length!=0;
        deviceUsers=users;
        foreach(UIElement dot in privacyDots.Children)dot.BeginAnimation(OpacityProperty,null);
        bool visible=users.Length!=0;
        privacyDots.IsHitTestVisible=visible;
        if(privacyDots.ToolTip is ToolTip old)old.IsOpen=false;
        privacyDots.ToolTip=null;
        if(visible)
        {
            privacyDots.Children.Clear();
            void Dot(bool camera)
            {
                var ink=Accessibility.HighContrast?SystemColors.HighlightTextBrush:new SolidColorBrush(PrivacyDotPolicy.ColorFor(camera));
                var dot=new Border{Width=8,Height=8,Margin=new(1),Background=ink,
                    BorderBrush=Accessibility.HighContrast?SystemColors.HighlightBrush:MayFinderAppearance.Surface,
                    BorderThickness=new(.8),CornerRadius=new(app.Settings.IslandStyle=="Graphite"?2:4)};
                privacyDots.Children.Add(dot);if(!camera)BlinkMicrophone(dot);
            }
            if(users.Any(u=>u.Camera))Dot(true);
            if(users.Any(u=>u.Microphone))Dot(false);
            PlacePrivacyDots();
            var list=new StackPanel();
            var labels=new List<string>();
            foreach(var user in users)
            {
                string device=Localization.Text(user.Camera?user.Microphone?"Camera and microphone":"Camera":"Microphone");
                string label=user.Name+" · "+device;labels.Add(label);
                var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(4,3,4,3)};
                var icon=new Grid{Width=16,Height=16};
                icon.Children.Add(Icons.Create(user.Camera?"settings-capture":"mic",14,MayFinderAppearance.Ink));
                // Resolve only local desktop artwork, lazily when the tooltip is visible.
                if(user.Executable is {} path)icon.Loaded+=async(_,_)=>
                {
                    try
                    {
                        if(await AppIconCache.GetAsync(new Shortcut{Target=path},32) is {} image&&icon.IsLoaded)
                        {
                            icon.Children.Clear();
                            icon.Children.Add(new Image{Source=image,Width=16,Height=16});
                        }
                    }
                    catch(Exception){ /* The device glyph remains available for missing apps. */ }
                };
                row.Children.Add(icon);
                var text=UI.Text(label,12,MayFinderAppearance.Ink);text.Margin=new(7,0,0,0);text.MaxWidth=330;text.TextWrapping=TextWrapping.Wrap;
                row.Children.Add(text);list.Children.Add(row);
            }
            AutomationProperties.SetName(privacyDots,string.Join(", ",labels));
            var card=MayFinderAppearance.Card(list,12);card.Padding=new(6,4,6,4);
            privacyDots.ToolTip=new ToolTip{Content=card,Focusable=false,Placement=PlacementMode.Bottom,HasDropShadow=false,
                Padding=new(0),BorderThickness=new(0),Background=Brushes.Transparent};
        }
        else AutomationProperties.SetName(privacyDots,"");
        double from=privacyDots.Opacity,to=visible?1:0;
        privacyDots.BeginAnimation(OpacityProperty,null);privacyDots.Opacity=to;
        if(!immediate&&visible!=wasVisible&&Motion.Enabled&&!app.Settings.ReduceMotion&&!Accessibility.HighContrast)
            privacyDots.BeginAnimation(OpacityProperty,new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(180)){FillBehavior=FillBehavior.Stop});
    }
}
