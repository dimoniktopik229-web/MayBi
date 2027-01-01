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
    private readonly StackPanel privacyDots=new(){VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right,
        Margin=new(0,0,-11,0),Background=Brushes.Transparent,Opacity=0,IsHitTestVisible=false};
    private DeviceUser[] deviceUsers=[];
    private RegistrySignal? deviceSignal;
    private bool samplingDevices,devicesChanged;
    private int privacyVersion;

    private void InitializePrivacyDot(Grid header)
    {
        // Use the existing end padding. No auto column or space is taken from the clock or title.
        Grid.SetColumnSpan(privacyDots,header.ColumnDefinitions.Count);Panel.SetZIndex(privacyDots,200);
        header.Children.Add(privacyDots);
        ToolTipService.SetInitialShowDelay(privacyDots,100);
        ToolTipService.SetShowDuration(privacyDots,int.MaxValue);
        privacyDots.MouseEnter+=(_,_)=>hoverDelay.Stop();
        compact.MouseMove+=(_,_)=>{if(privacyDots.IsMouseOver)hoverDelay.Stop();};
        privacyTimer.Tick+=ReadDevices;
        Loaded+=(_,_)=>ConfigurePrivacy();
        app.SettingsChanged+=ConfigurePrivacy;
        Closed+=(_,_)=>{app.SettingsChanged-=ConfigurePrivacy;privacyTimer.Stop();deviceSignal?.Dispose();deviceSignal=null;privacyVersion++;};
    }

    // Isolated previews only: shows sample devices without reading the registry.
    internal ToolTip? DiagnosticDevices(DeviceUser[] users){ShowDevices(users,true);return privacyDots.ToolTip as ToolTip;}

    private void ConfigurePrivacy()
    {
        privacyVersion++;
        privacyTimer.Stop();
        if(!IsLoaded||DiagnosticRun||app.DiagnosticMode||!ContentPlaces.Uses(app.Settings,"mic"))
        {
            deviceSignal?.Dispose();deviceSignal=null;
            ShowDevices([],true);return;
        }
        ShowDevices(deviceUsers.Where(u=>u.Camera||app.Settings.PrivacyDotMicrophone)
            .Select(u=>u with{Microphone=u.Microphone&&app.Settings.PrivacyDotMicrophone}).ToArray(),true);
        // Windows tells at once when a device is taken or released. The timer stays for a program that went away without a word.
        if(deviceSignal is not {Working:true})
        {
            deviceSignal?.Dispose();
            deviceSignal=new(DeviceRecords,()=>Dispatcher.BeginInvoke(DispatcherPriority.Background,()=>ReadDevices(null,EventArgs.Empty)));
        }
        privacyTimer.Interval=TimeSpan.FromMilliseconds(deviceSignal.Working?10000:1500);
        privacyTimer.Start();ReadDevices(null,EventArgs.Empty);
    }
    private const string DeviceRecords=@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";

    private async void ReadDevices(object? sender,EventArgs args)
    {
        if(samplingDevices){devicesChanged=true;return;}
        if(!privacyTimer.IsEnabled)return;
        samplingDevices=true;devicesChanged=false;
        int version=privacyVersion;
        bool mic=app.Settings.PrivacyDotMicrophone;
        try
        {
            var users=await Task.Run(()=>PrivacyDotPolicy.Active(DeviceSamples(mic),mic,DeviceProcesses.Alive));
            if(version==privacyVersion&&!deviceUsers.SequenceEqual(users))ShowDevices(users,false);
        }
        finally{samplingDevices=false;}
        if(devicesChanged)ReadDevices(null,EventArgs.Empty);
    }

    private static List<DeviceUsage> DeviceSamples(bool microphone)
    {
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
        Read(DeviceRecords+"webcam",true);
        if(microphone)Read(DeviceRecords+"microphone",false);
        return result;
    }

    private void ShowDevices(DeviceUser[] users,bool immediate)
    {
        bool wasVisible=deviceUsers.Length!=0;
        deviceUsers=users;
        // Sent to the capsule, the same devices appear there and the dots stay away.
        bool capsule=ContentPlaces.Of(app.Settings,"mic")==ContentPlaces.Capsule;
        app.Tools?.DevicesInUse(capsule?users:[]);if(capsule)users=[];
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
                privacyDots.Children.Add(new Border{Width=8,Height=8,Margin=new(1),Background=ink,
                    BorderBrush=Accessibility.HighContrast?SystemColors.HighlightBrush:MayFinderAppearance.Surface,
                    BorderThickness=new(.8),CornerRadius=new(app.Settings.IslandStyle=="Graphite"?2:4)});
            }
            if(users.Any(u=>u.Camera))Dot(true);
            if(users.Any(u=>u.Microphone))Dot(false);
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
