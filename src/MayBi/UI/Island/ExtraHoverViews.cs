using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MayBi;
public sealed partial class OverlayWindow
{
    private readonly Dictionary<string,TextBlock> extraPeekLabels=new();
    private Slider? extraPeekVolume;
    private bool syncingExtraPeekVolume;
    private FrameworkElement BuildExtraPeek(string id)
    {
        if(id=="weather")return new WeatherGlance(app);
        var(page,detail)=IslandPanelPresentation.HoverHeading(id);extraPeekLabels[id]=detail;
        if(id=="volume")
        {
            var slider=new Slider{Minimum=0,Maximum=100,Height=26,Margin=new(0,4,0,4)};extraPeekVolume=slider;UI.LocalizedName(slider,"Hover output volume");slider.ValueChanged+=(_,_)=>{if(!syncingExtraPeekVolume)app.Audio.SetVolume(slider.Value/100);};
            page.IsVisibleChanged+=(_,_)=>{if(page.IsVisible)SyncExtraPeekVolume(slider);};page.Children.Add(slider);
        }
        else if(id=="shortcuts")
        {
            var apps=new WrapPanel();foreach(var shortcut in app.Settings.Shortcuts.Take(4)){var target=shortcut;var b=PlainPeekButton("Launch "+target.Name,()=>ShortcutService.Open(target));b.Content=UI.Text(target.Name,11);b.Padding=new(7,3,7,3);apps.Children.Add(b);}page.Children.Add(apps);
        }
        var open=PlainPeekButton("Open "+PeekName(id),OpenPeekPage);open.Content=Localization.Text("Open ")+Localization.Text(PeekName(id));open.FontSize=11;open.Foreground=UI.Muted;open.HorizontalAlignment=HorizontalAlignment.Left;page.Children.Add(open);return page;
    }
    private void UpdateExtraPeek()
    {
        // Keep hidden previews dormant; values update when their page is selected.
        if(!extraPeekLabels.TryGetValue(peekId,out var label))return;
        if(peekId=="volume" && extraPeekVolume is {} slider)SyncExtraPeekVolume(slider);
        string text=peekId switch
        {
            "clock"=>DateTime.Now.ToString(app.Settings.Clock24Hour?"HH:mm":"h:mm tt"),
            "volume"=>app.Audio.Available?$"{app.Audio.Volume*100:0}% · {Localization.Text(app.Audio.Muted?"Muted":"Output volume")}":Localization.Text("No output device"),
            "battery"=>System.Windows.Forms.SystemInformation.PowerStatus.BatteryChargeStatus.HasFlag(System.Windows.Forms.BatteryChargeStatus.NoSystemBattery)?Localization.Text("Connected to power"):Localization.Format("{0}% battery",(System.Windows.Forms.SystemInformation.PowerStatus.BatteryLifePercent*100).ToString("0")),
            "shortcuts"=>Localization.Text("Your favorite apps, one click away"),
            "power"=>Localization.Text("Open to choose a Windows power plan"),
            "awake"=>Localization.Text("Keep your computer awake while you work"),
            "links"=>Localization.Text("Remove tracking parameters from a link"),
            "voice"=>Localization.Text(app.Assistant.VoiceConnected?"Voice session active":"A dedicated space to talk with May Ai"),
            _=>""
        };
        Motion.Text(label,text);
    }
    private void SyncExtraPeekVolume(Slider slider)
    {
        slider.IsEnabled=app.Audio.Available;
        if(!slider.IsMouseCaptureWithin && !slider.IsKeyboardFocusWithin)
        {
            // OS/device buttons can change volume while this preview is open.
            // Reflect the sample without writing it back to the audio endpoint.
            syncingExtraPeekVolume=true;
            try{slider.Value=app.Audio.Volume*100;}finally{syncingExtraPeekVolume=false;}
        }
    }
}

internal sealed class WeatherGlance : UserControl
{
    private readonly App app;
    private readonly WeatherSummary summary;
    private System.Threading.CancellationTokenSource? lifetime;
    private DateTimeOffset checkedAt;
    private int revision;
    internal WeatherGlance(App app)
    {
        this.app=app;summary=new WeatherSummary(app.Settings,compact:true);Content=summary;Render();
        Loaded+=(_,_)=>{app.Updated+=Update;app.SettingsChanged+=Changed;VisibilityChanged();};
        Unloaded+=(_,_)=>{app.Updated-=Update;app.SettingsChanged-=Changed;StopWatching();};
        IsVisibleChanged+=(_,_)=>{if(IsLoaded)VisibilityChanged();};
    }
    private void VisibilityChanged()
    {
        StopWatching();if(!IsVisible)return;
        lifetime=new();app.Weather.SetVisible(this,true);app.Weather.Changed+=ServiceChanged;Changed();
    }
    private void StopWatching()
    {
        app.Weather.SetVisible(this,false);app.Weather.Changed-=ServiceChanged;
        lifetime?.Cancel();lifetime?.Dispose();lifetime=null;revision++;
    }
    private void Update()
    {
        if(!IsVisible || (app.CurrentUpdate&RuntimeChange.Clock)==0 || DateTimeOffset.UtcNow-checkedAt<TimeSpan.FromMinutes(1))return;
        checkedAt=DateTimeOffset.UtcNow;Render();
    }
    private void ServiceChanged()
    {
        if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(ServiceChanged);return;}
        if(IsLoaded && IsVisible)Render();
    }
    private async void Changed()
    {
        if(!IsVisible || lifetime==null)return;int version=++revision;Render();
        if(WeatherService.Key(app.Settings).Length==0)return;var token=lifetime.Token;
        try{await app.Weather.Get(app.Settings,false,token);}
        catch(System.OperationCanceledException) when(token.IsCancellationRequested){}
        catch(Exception){} // The shared service retains the saved outlook and failure state.
        finally{if(IsLoaded && IsVisible && version==revision)Render();}
    }
    private void Render()
    {
        var data=app.Weather.Saved(app.Settings);
        summary.Update(data,app.Settings.WeatherCity);
        summary.ToolTip=data==null?Localization.Text(WeatherService.Key(app.Settings).Length==0?"Choose a city in Weather":app.Weather.UpdatingFor(app.Settings)?"Updating weather…":"Open Weather for your outlook"):
            WeatherSchedule.Status(DateTimeOffset.UtcNow,data.Updated,app.Weather.UpdatingFor(app.Settings),app.Weather.FailedFor(app.Settings),app.Settings.Clock24Hour);
    }
}
