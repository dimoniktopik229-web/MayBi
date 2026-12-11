using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;
namespace MayBi;
internal sealed class WeatherView : UserControl
{
    private readonly App app;
    private readonly Settings settings;
    private readonly Action? stage;
    private readonly WeatherSummary summary;
    private readonly Button celsius,fahrenheit;
    // The containing panel owns vertical scrolling. Keep native text readable at narrow widths.
    internal void SetContentWidth(double width)=>page.Width=Math.Max(1,width);
    internal event Action? ContentSizeChanged;
    private readonly StackPanel page=new(),content=new(),location=new(),results=new();
    private readonly TextBlock city=UI.Text(Localization.Text(""),11,UI.Muted),status=UI.Text(Localization.Text(""),10,UI.Muted);
    private readonly TextBox search=UI.Input("Weather city search", "", "Search for your city");
    private readonly Button find,retry;
    private CancellationTokenSource? lifetime,searchRequest;
    private string shownKey="",firstHour="";
    private bool busy;
    private readonly bool configure;
    private int revision;
    private DateTimeOffset checkedAt;
    private WeatherSnapshot? shown;
    internal WeatherView(App app,bool configure=false,Settings? draft=null,Action? stage=null)
    {
        this.app=app;settings=draft??app.Settings;this.configure=configure;this.stage=stage;summary=new(settings);
        AutomationProperties.SetAutomationId(this,"WeatherView");
        var header=new DockPanel{Margin=new(0,0,0,6)};
        var choose=Icons.Button("settings","Choose weather city and units",()=>location.Visibility=location.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible,false,28);choose.Background=Brushes.Transparent;choose.Margin=new(0);DockPanel.SetDock(choose,Dock.Right);header.Children.Add(choose);
        var title=new StackPanel();title.Children.Add(UI.Heading(configure?Localization.Text("Location & forecast"):Localization.Text("Weather summary"),16));city.Margin=new(0,1,0,0);city.TextTrimming=TextTrimming.CharacterEllipsis;city.TextWrapping=TextWrapping.NoWrap;title.Children.Add(city);header.Children.Add(title);page.Children.Add(header);
        var units=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,2,0,12)};
        celsius=UI.Button("°C",()=>ChangeUnits("Celsius"));fahrenheit=UI.Button("°F",()=>ChangeUnits("Fahrenheit"));
        foreach(var pair in new[]{(celsius,"Celsius"),(fahrenheit,"Fahrenheit")}){pair.Item1.MinWidth=42;pair.Item1.MinHeight=32;pair.Item1.Margin=new(0,0,4,0);pair.Item1.Padding=new(9,4,9,4);AutomationProperties.SetAutomationId(pair.Item1,"WeatherUnits:"+pair.Item2);UI.Named(pair.Item1,Localization.Text(pair.Item2));units.Children.Add(pair.Item1);}page.Children.Add(units);UpdateUnits();
        var searchRow=new DockPanel();find=UI.CaptionButton("Search",()=>_=Search());find.Padding=new(12,6,12,6);find.Margin=new(8,0,0,0);DockPanel.SetDock(find,Dock.Right);searchRow.Children.Add(find);search.Margin=new(0);search.MaxLength=120;var searchHost=new Grid();searchHost.Children.Add(search);var searchHint=UI.Text(Localization.Text("Search city or town…"),12,UI.Muted);searchHint.Margin=new(11,0,0,0);searchHint.IsHitTestVisible=false;searchHost.Children.Add(searchHint);search.TextChanged+=(_,_)=>searchHint.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;searchRow.Children.Add(searchHost);location.Children.Add(searchRow);
        search.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){_=Search();e.Handled=true;}};
        var list=UI.Scroll(results);list.Tag="panel-content-scroll";list.MaxHeight=150;location.Children.Add(list);location.Margin=new(0,0,0,8);page.Children.Add(location);page.Children.Add(content);
        var footer=new DockPanel{Margin=new(0,6,0,0)};retry=Icons.Button("reset","Refresh weather",()=>_=Reload(true),false,26);retry.Margin=new(0);retry.Background=Brushes.Transparent;DockPanel.SetDock(retry,Dock.Right);footer.Children.Add(retry);footer.Children.Add(status);page.Children.Add(footer);
        var credit=UI.CaptionButton("Open-Meteo",()=>ShortcutService.Open(new(){Target="https://open-meteo.com/"}));credit.FontSize=9;credit.Foreground=UI.Muted;credit.Background=Brushes.Transparent;credit.BorderThickness=new(0);credit.Padding=new(4,0,4,0);credit.MinHeight=20;credit.Margin=new(0);DockPanel.SetDock(credit,Dock.Right);footer.Children.Insert(1,credit);
        page.SizeChanged+=(_,_)=>ContentSizeChanged?.Invoke();
        Content=page;IsVisibleChanged+=(_,_)=>
        {
            if(!IsLoaded)return;
            Watch(IsVisible);
            if(IsVisible){lifetime??=new();_=Reload();}
            else{lifetime?.Cancel();lifetime?.Dispose();lifetime=null;searchRequest?.Cancel();searchRequest?.Dispose();searchRequest=null;revision++;busy=false;find.IsEnabled=true;}
        };Loaded+=LoadedView;Unloaded+=UnloadedView;location.Visibility=configure || WeatherService.Key(settings).Length==0?Visibility.Visible:Visibility.Collapsed;
        city.Text=settings.WeatherCity.Length>0?settings.WeatherCity:Localization.Text("Your daily outlook");Render(null);
    }
    internal void OpenLocationEditor(){location.Visibility=Visibility.Visible;}
    private void ChangeUnits(string unit)
    {if(settings.WeatherUnits==unit)return;settings.WeatherUnits=unit;UpdateUnits();SaveLocation();}
    private void UpdateUnits()
    {
        bool light=MayFinderAppearance.For(settings).Light;
        foreach(var (button,unit) in new[]{(celsius,"Celsius"),(fahrenheit,"Fahrenheit")})
        {
            bool selected=settings.WeatherUnits==unit;
            button.BorderThickness=new(1);
            button.BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:
                UI.Brush(selected?(light?"#657D92":"#A8BED1"):(light?"#CDD5DD":"#495563"));
            button.Background=Accessibility.HighContrast?(selected?SystemColors.HighlightBrush:SystemColors.WindowBrush):
                selected?UI.Brush(light?"#CBDCE8":"#374450"):Brushes.Transparent;
            // On the island the pair matches the chips of the other pages; Settings keeps its own look.
            if(!configure && !light && !Accessibility.HighContrast)
            {
                button.Tag=new CornerRadius(13);button.MinHeight=26;button.FontSize=11;
                if(selected){button.Background=button.BorderBrush=UI.Brush("#EDEEF2");button.Foreground=UI.Brush("#121317");}
                else{button.SetResourceReference(Control.BackgroundProperty,"ControlFill");button.SetResourceReference(Control.BorderBrushProperty,"ControlBorder");button.SetResourceReference(Control.ForegroundProperty,"ControlText");}
            }
            if(Accessibility.HighContrast)button.Foreground=selected?SystemColors.HighlightTextBrush:SystemColors.WindowTextBrush;
            AutomationProperties.SetItemStatus(button,Localization.Text(selected?"Selected":"Not selected"));
        }
    }
    private void LoadedView(object sender,RoutedEventArgs e)
    {
        lifetime?.Cancel();lifetime?.Dispose();lifetime=IsVisible?new():null;app.Updated+=Heartbeat;app.SettingsChanged+=Preferences;Watch(IsVisible);if(IsVisible)_=Reload();
    }
    private void UnloadedView(object sender,RoutedEventArgs e)
    {
        Watch(false);app.Updated-=Heartbeat;app.SettingsChanged-=Preferences;lifetime?.Cancel();lifetime?.Dispose();lifetime=null;searchRequest?.Cancel();searchRequest?.Dispose();searchRequest=null;revision++;busy=false;
    }
    private void Preferences()
    {
        UpdateUnits();
        summary.RefreshMotion();
        foreach(var art in Artworks(page)){art.ReduceMotion=settings.ReduceMotion;art.RefreshMotion();}
        if(IsVisible && (stage!=null || shownKey!=WeatherService.Key(settings)))_=Reload();
    }
    private static System.Collections.Generic.IEnumerable<WeatherArtwork> Artworks(DependencyObject node)
    {
        foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>()){if(child is WeatherArtwork art)yield return art;foreach(var nested in Artworks(child))yield return nested;}
    }
    private void Heartbeat()
    {
        if(!IsVisible || (app.CurrentUpdate&RuntimeChange.Clock)==0 || Window.GetWindow(this)?.WindowState==WindowState.Minimized || DateTimeOffset.UtcNow-checkedAt<TimeSpan.FromMinutes(1))return;
        checkedAt=DateTimeOffset.UtcNow;
        if(shown!=null && (WeatherSchedule.Upcoming(shown,checkedAt,1).FirstOrDefault()?.Stamp??"")!=firstHour)Render(shown);
        if(!busy && (stage==null || shownKey==WeatherService.Key(app.Settings)))ShowStatus();
    }
    private async Task Search()
    {
        if(lifetime==null || search.Text.Trim().Length<2){status.Text=Localization.Text("Enter at least two letters of your city.");return;}
        searchRequest?.Cancel();searchRequest?.Dispose();searchRequest=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);var request=searchRequest;find.IsEnabled=false;results.Children.Clear();status.Text=Localization.Text("Looking for cities…");
        try
        {
            var places=await app.Weather.Search(search.Text,request.Token);if(!IsLoaded || request!=searchRequest)return;
            foreach(var place in places)
            {
                var button=UI.Button(place.Name,()=>{settings.WeatherCity=place.Name;settings.WeatherLatitude=place.Latitude;settings.WeatherLongitude=place.Longitude;location.Visibility=Visibility.Collapsed;SaveLocation();});button.FontSize=11;button.Margin=new(0,2,0,2);button.HorizontalContentAlignment=HorizontalAlignment.Left;button.Content=new TextBlock{Text=place.Name,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=Brushes.White};results.Children.Add(button);
            }
            status.Text=places.Length==0?Localization.Text("No cities found. Try a nearby city or include the country."):Localization.Text("Choose your city above.");
        }
        catch(OperationCanceledException){}
        catch(Exception){if(IsLoaded)status.Text=Localization.Text("City search is unavailable. Please try again.");}
        finally{if(IsLoaded && request==searchRequest)find.IsEnabled=true;}
    }
    private void SaveLocation()
    {
        if(stage==null){app.ChangeSettings();return;}
        stage();_ = Reload();
    }
    private async Task Reload(bool force=false)
    {
        if(lifetime==null)return;string key=WeatherService.Key(settings);int version=++revision;shownKey=key;city.Text=settings.WeatherCity.Length>0?settings.WeatherCity:Localization.Text("Your daily outlook");
        if(key.Length==0){shown=null;busy=false;Render(null);status.Text=Localization.Text("Choose a city to see today's weather.");retry.IsEnabled=false;return;}
        if(stage!=null && key!=WeatherService.Key(app.Settings))
        {
            shown=WeatherPresentation.Sample(settings,DateTimeOffset.UtcNow);
            busy=false;Render(shown);status.Text=Localization.Text("Sample forecast. Apply to save weather settings.");retry.IsEnabled=false;return;
        }
        var saved=app.Weather.Saved(settings);if(shown?.Key!=key || !ReferenceEquals(saved,shown)){shown=saved;Render(shown);}
        busy=true;retry.IsEnabled=false;var token=lifetime.Token;
        try
        {
            var request=app.Weather.Get(settings,force,token);if(!request.IsCompleted)status.Text=Localization.Text("Updating weather…");
            var snapshot=await request;if(!IsLoaded || version!=revision)return;
            if(!ReferenceEquals(snapshot,shown)){shown=snapshot;Render(snapshot);}
        }
        catch(OperationCanceledException) when(token.IsCancellationRequested){}
        catch(Exception){} // The service records failures and applies bounded retry backoff.
        finally{if(IsLoaded && version==revision){busy=false;retry.IsEnabled=true;ShowStatus();}}
    }
    private void Watch(bool value)
    {
        app.Weather.SetVisible(this,value && stage==null);app.Weather.Changed-=ServiceChanged;
        if(value)app.Weather.Changed+=ServiceChanged;
    }
    private void ShowStatus()=>status.Text=WeatherSchedule.Status(DateTimeOffset.UtcNow,shown?.Updated,app.Weather.UpdatingFor(settings),app.Weather.FailedFor(settings),settings.Clock24Hour);
    private void ServiceChanged()
    {
        if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(ServiceChanged);return;}
        if(!IsLoaded || !IsVisible || lifetime==null || shownKey!=WeatherService.Key(settings) || shownKey!=WeatherService.Key(app.Settings))return;
        if(app.Weather.Saved(settings) is {} saved && !ReferenceEquals(saved,shown)){shown=saved;Render(saved);}
        if(!busy)ShowStatus();
    }
    private void Render(WeatherSnapshot? data)
    {
        content.Children.Clear();
        summary.Update(data,settings.WeatherCity);
        content.Children.Add(summary);
        firstHour=data==null?"":WeatherSchedule.Upcoming(data,DateTimeOffset.UtcNow,1).FirstOrDefault()?.Stamp??"";
        ContentSizeChanged?.Invoke();
    }
}
