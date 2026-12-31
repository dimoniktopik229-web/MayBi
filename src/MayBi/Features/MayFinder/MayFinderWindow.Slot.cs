using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MayBi;

// Independent runtime producers must only invalidate the part of the capsule
// they actually drive. Clock remains the fallback for OS values without events.
internal static class MayFinderRuntimeRefreshPolicy
{
    internal static bool Shell(RuntimeChange change)=>(change&(RuntimeChange.Clock|RuntimeChange.Settings))!=0;
    internal static bool Monitoring(string source)=>source=="Network";
    internal static bool Slot(string source,RuntimeChange change)
    {
        if(source=="Hidden")return false;
        if((change&RuntimeChange.Settings)!=0)return true;
        RuntimeChange relevant=source switch
        {
            "Volume"=>RuntimeChange.Audio|RuntimeChange.Clock,
            "Focus" or "Timer"=>RuntimeChange.Countdown|RuntimeChange.Clock,
            "Media"=>RuntimeChange.Media,
            "Reminder"=>RuntimeChange.Calendar|RuntimeChange.Clock,
            "Clipboard"=>RuntimeChange.Productivity,
            "Quiet" or "Weather"=>RuntimeChange.Clock,
            "Battery"=>RuntimeChange.Clock|RuntimeChange.System,
            _=>0
        };
        return (change&relevant)!=0;
    }
}
internal sealed partial class MayFinderWindow
{
    private bool SlotVisible=>Strip||MayFinderSlotSettings.ActiveSource(app.Settings)!="Hidden";
    private string slotSource="Network";
    private bool watchingWeatherSlot;
    private Grid? slotBody;
    private Viewbox? controlsSizer;
    private bool BuildSlot(bool appearanceChanged)
    {
        string previousSource=slotSource;
        slotSource=MayFinderSlotSettings.ActiveSource(app.Settings);
        slotWheel.Configure(app.Settings.CapsuleLeftWheel);
        if(!watchingWeatherSlot)
        {
            watchingWeatherSlot=true;
            traffic.IsVisibleChanged+=(_,_)=>{WeatherSlotVisibility();if(!traffic.IsVisible)ResetSlotInput();else if(!disposed&&SlotVisible)RefreshSlot();};
            traffic.Closed+=(_,_)=>{ResetSlotInput();app.Weather.SetVisible(this,false);};
        }
        WeatherSlotVisibility();
        var outer=MayFinderCapsuleSizing.Left(app.Settings,slotSource);
        if(slotBody!=null&&!appearanceChanged)
        {
            if(previousSource!=slotSource){CancelSlotClick();pressedSlotInvoker=null;}
            MayFinderCapsuleVisual.SizeLeft(slotBody,rates,InnerSize());
            if(previousSource!=slotSource)
            {
                string caption=Localization.Text(MayFinderSlotSettings.Caption(slotSource));
                slotBody.ToolTip=caption;System.Windows.Automation.AutomationProperties.SetName(slotBody,caption);
                // Switching the source with the wheel or a click fades the new reading in.
                if(Motion.Enabled){slotBody.Opacity=.3;Motion.Fade(slotBody,1,180);}
            }
            return false;
        }
        var (capsule,text)=MayFinderCapsuleVisual.Left(InnerSize(),leftInk.Main,leftInk.Quiet);
        slotBody=capsule;rates=text;
        ConfigureLeftInteractions(capsule);capsule.ToolTip=Localization.Text(MayFinderSlotSettings.Caption(slotSource));
        System.Windows.Automation.AutomationProperties.SetName(capsule,Localization.Text(MayFinderSlotSettings.Caption(slotSource)));sources["widget-network"]=capsule;sources["slot"]=capsule;
        traffic.Content=MayFinderAppearance.Card(capsule,17,true);return true;

        Size InnerSize()=>new(outer.Width-MayFinderCapsuleSizing.HorizontalInset,outer.Height-MayFinderCapsuleSizing.VerticalInset);
    }
    private void FitCapsulesToMonitor(Rect monitor)
    {
        if(monitor.IsEmpty||monitor.Width<=0||monitor.Height<=0)return;
        if(traffic.MaxWidth!=monitor.Width)traffic.MaxWidth=monitor.Width;if(tools.MaxWidth!=monitor.Width)tools.MaxWidth=monitor.Width;
        if(slotBody!=null)
        {
            var desired=MayFinderCapsuleSizing.Content(MayFinderCapsuleSizing.Left(app.Settings,slotSource),monitor);
            MayFinderCapsuleVisual.SizeLeft(slotBody,rates,desired);
        }
        if(controlsSizer!=null)MayFinderCapsuleVisual.SizeRight(controlsSizer,app.Settings,monitor.Width);
    }
    private void WeatherSlotVisibility()=>app.Weather.SetVisible(this,slotSource=="Weather" && traffic.IsVisible);
    private void RefreshSlot()
    {
        if(Strip){if(diagnostics)DiagnosticSlotRefreshes++;RefreshStrip();return;}
        if(diagnostics)DiagnosticSlotRefreshes++;
        var now=DateTimeOffset.UtcNow;string caption=Localization.Text(MayFinderSlotSettings.Caption(slotSource));
        string Line(string detail)=>caption+"\n"+detail;
        string reading=slotSource switch
        {
            "Volume"=>Line(VolumeSlotText(app.Audio.Available,app.Audio.Volume)),
            "Network"=>$"↓ {Rate(Widgets.NetworkRates.Download)}\n↑ {Rate(Widgets.NetworkRates.Upload)}",
            "Focus"=>Line(app.Session.Focus.Remaining(now)>0?app.Session.Focus.Display(now):Localization.Text("No active session")),
            "Timer"=>Line(app.Session.Timer.Remaining(now)>0?app.Session.Timer.Display(now):Localization.Text("No active timer")),
            "Media"=>Line(app.Media.Available?app.Media.Title:Localization.Text("Nothing playing")),
            "Reminder"=>ReminderSlot(now),
            "Clipboard"=>Line(app.Productivity.ClipboardEnabled?Localization.Format("{0} saved items",app.Productivity.Clips.Count):Localization.Text("Capture is off")),
            "Quiet"=>Line(Localization.Text(NotificationPolicy.Quiet(app.Settings,now)?"On":"Off")),
            "Battery"=>Line(BatterySlot()),
            "Weather"=>WeatherSlot(),
            "QuickActions"=>Line(Localization.Text("Open control center")),
            _=>""
        };
        double? level=slotSource switch
        {
            "Volume" when app.Audio.Available=>app.Audio.Muted?0:app.Audio.Volume,
            "Focus" when app.Session.Focus.Remaining(now)>0=>app.Session.Focus.Progress(now),
            "Timer" when app.Session.Timer.Remaining(now)>0=>app.Session.Timer.Progress(now),
            "Battery" when BatteryLevel(System.Windows.Forms.SystemInformation.PowerStatus.BatteryChargeStatus,System.Windows.Forms.SystemInformation.PowerStatus.BatteryLifePercent) is {} charge=>charge,
            _=>null
        };
        if(slotBody!=null)MayFinderCapsuleVisual.Show(slotBody,slotSource,reading,level,app.Audio.Muted,slotSource=="Network"?Widgets.NetworkHistory:null);
        if(sources.TryGetValue("slot",out var slot)&&!Equals(slot.ToolTip,reading))slot.ToolTip=reading;
    }
    private string ReminderSlot(DateTimeOffset now)
    {
        var next=app.Calendar.Events.Where(e=>e.End>now).OrderBy(e=>e.Start).FirstOrDefault();
        return next==null?Localization.Text("Next reminder")+"\n"+Localization.Text("No upcoming events"):next.Start.ToLocalTime().ToString("ddd HH:mm")+"\n"+next.Title;
    }
    private static string BatterySlot()
    {
        var power=System.Windows.Forms.SystemInformation.PowerStatus;
        return BatterySlotText(power.BatteryChargeStatus,power.BatteryLifePercent);
    }
    // A desktop without a battery reports 100 %, which must not draw a full level line.
    internal static double? BatteryLevel(System.Windows.Forms.BatteryChargeStatus status,float value)=>
        status==System.Windows.Forms.BatteryChargeStatus.Unknown||status.HasFlag(System.Windows.Forms.BatteryChargeStatus.NoSystemBattery)||value is <0 or >1?null:value;
    internal static string BatterySlotText(System.Windows.Forms.BatteryChargeStatus status,float value)
    {
        if(status==System.Windows.Forms.BatteryChargeStatus.Unknown)return Localization.Text("Unavailable");
        if(status.HasFlag(System.Windows.Forms.BatteryChargeStatus.NoSystemBattery))return Localization.Text("No battery");
        return value is >=0 and <=1?Math.Round(value*100)+"%":Localization.Text("Unavailable");
    }
    internal static string VolumeSlotText(bool available,float value)=>available&&value is >=0 and <=1?
        Math.Round(value*100)+"%":Localization.Text("Unavailable");
    private string WeatherSlot()
    {
        var weather=app.Weather.Saved(app.Settings);string city=app.Settings.WeatherCity;
        if(weather==null)return Localization.Text("Weather")+"\n"+Localization.Text("Open to load forecast");
        string reading=WeatherPresentation.Temperature(weather.Temperature,app.Settings.WeatherUnits);
        string? stale=WeatherSchedule.StaleLabel(DateTimeOffset.UtcNow,weather.Updated);
        return reading+"\n"+(stale==null?city:WeatherSchedule.Age(DateTimeOffset.UtcNow,weather.Updated)==TimeSpan.MaxValue?stale:Localization.Format("Updated {0}",stale));
    }
    private void OpenSlot(FrameworkElement source)
    {
        switch(slotSource)
        {
            case "Volume":ShowPanel("sound",source);break;
            case "Network":ShowPanel("widget-network",source);break;
            case "Focus":app.OpenStartFeature("focus");break;
            case "Timer":app.OpenStartFeature("timer");break;
            case "Media":app.OpenStartFeature("media");break;
            case "Reminder":app.OpenStartFeature("calendar");break;
            case "Clipboard":app.OpenStartFeature("clips");break;
            case "Weather":app.OpenStartFeature("weather");break;
            case "Quiet":app.ShowSettings("Notifications");break;
            case "Battery":app.OpenStartFeature("battery");break;
            case "QuickActions":ShowPanel("control",source);break;
        }
    }
}
