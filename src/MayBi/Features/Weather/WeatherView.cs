using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;
namespace MayBi;
internal sealed class WeatherView : UserControl
{
    private readonly App app;
    private readonly Settings settings;
    private readonly Action? stage;
    private readonly WeatherSummary? preview;
    private readonly Grid forecast=new();
    private readonly UniformGrid hours=new();
    private readonly Border current=new(){CornerRadius=new(20)};
    private readonly UniformGrid days=new();
    private WeatherAtmosphere? atmosphere;
    private string selectedStamp="";
    private readonly Button celsius,fahrenheit;
    // The containing panel owns vertical scrolling. Keep native text readable at narrow widths.
    internal void SetContentWidth(double width)
    {
        if(preview!=null)return;
        // The host has already removed PanelPadding from both sides, before scaling.
        double inset=IslandPageLayout.Inset(settings);
        page.Width=Math.Max(1,width-2*inset);
        bool wide=page.Width>=660;
        forecast.ColumnDefinitions[1].Width=wide?new GridLength(1.1,GridUnitType.Star):new GridLength(0);
        Grid.SetColumn(hourCard,wide?1:0);
        Grid.SetRow(hourCard,wide?0:1);
        hourCard.Margin=wide?new(12,0,0,0):new(0,12,0,0);
        hours.Columns=page.Width<226?2:!wide && page.Width>=550?8:4;
        ArrangeDays();
    }
    private void ArrangeDays()=>days.Columns=page.Width<510 || days.Children.Count<2?1:2;
    internal event Action? ContentSizeChanged;
    private readonly StackPanel page=new(),location=new(),results=new();
    private readonly Border hourCard;
    private readonly TextBlock city=UI.Text(Localization.Text(""),11,UI.Muted),status=UI.Text(Localization.Text(""),10,UI.Muted);
    private readonly TextBox search=UI.Input("Weather city search", "", "Search for your city");
    private readonly Button find,retry;
    private CancellationTokenSource? lifetime,searchRequest;
    private string shownKey="",firstHour="";
    private bool busy;
    private int revision;
    private DateTimeOffset checkedAt;
    private WeatherSnapshot? shown;
    // Settings pass a row builder so the page uses the v3 rows: icon, name and note, control on the right.
    internal delegate FrameworkElement SettingsRow(string title,string glyph,FrameworkElement control,FrameworkElement? detail);
    internal WeatherView(App app,bool configure=false,Settings? draft=null,Action? stage=null,SettingsRow? row=null)
    {
        this.app=app;settings=draft??app.Settings;this.stage=stage;
        AutomationProperties.SetAutomationId(this,"WeatherView");
        var choose=Icons.Button("settings","Choose weather city and units",()=>
        {
            location.Visibility=location.IsVisible?Visibility.Collapsed:Visibility.Visible;
            if(location.IsVisible)search.Focus();
        },false,32);
        choose.Margin=new(8,0,0,0);
        choose.Content=Icons.Create("settings",16,MayFinderAppearance.Ink);
        var title=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var heading=UI.Heading(Localization.Text(configure?"Location & forecast":"Weather summary"),16);
        heading.FontWeight=FontWeights.SemiBold;
        title.Children.Add(heading);
        city.Margin=new(0,3,0,0);
        city.FontWeight=FontWeights.Medium;
        city.TextTrimming=TextTrimming.CharacterEllipsis;
        city.TextWrapping=TextWrapping.NoWrap;
        title.Children.Add(city);
        var units=new StackPanel{Orientation=Orientation.Horizontal};
        celsius=UI.Button("°C",()=>ChangeUnits("Celsius"));fahrenheit=UI.Button("°F",()=>ChangeUnits("Fahrenheit"));
        foreach(var (button,unit) in new[]{(celsius,"Celsius"),(fahrenheit,"Fahrenheit")})
        {
            if(configure)button.Tag=new CornerRadius(14);
            else button.ClearValue(TagProperty);
            button.MinWidth=40;button.MinHeight=28;button.Margin=new(0);button.Padding=new(9,4,9,4);
            button.FontSize=12;button.FontWeight=FontWeights.SemiBold;
            AutomationProperties.SetAutomationId(button,"WeatherUnits:"+unit);
            UI.Named(button,Localization.Text(unit));
            units.Children.Add(button);
        }
        UpdateUnits();
        var selector=new Border{Child=units,CornerRadius=new(17),Padding=new(3),VerticalAlignment=VerticalAlignment.Center};
        selector.SetResourceReference(Border.BackgroundProperty,"ControlFill");
        var header=MinimalWidgets.Header(title,UI.Row(selector,choose));
        header.Margin=new(0,4,0,14);
        if(row==null)page.Children.Add(header);
        var searchRow=new DockPanel();
        find=UI.CaptionButton("Search",()=>_=Search());
        find.Tag=new CornerRadius(18);find.FontWeight=FontWeights.SemiBold;find.FontSize=12;
        find.Padding=new(15,6,15,6);find.MinHeight=36;find.Margin=new(8,0,0,0);
        DockPanel.SetDock(find,Dock.Right);searchRow.Children.Add(find);
        search.Margin=new(0);search.MaxLength=120;search.MinHeight=36;search.Padding=new(34,7,12,7);
        var searchHost=new Grid();
        searchHost.Children.Add(search);
        var glass=Icons.Create("search",15,UI.Muted);
        glass.HorizontalAlignment=HorizontalAlignment.Left;glass.Margin=new(12,0,0,0);
        searchHost.Children.Add(glass);
        var searchHint=UI.Caption("Search city or town…",12,UI.Muted);
        searchHint.FontWeight=FontWeights.Medium;searchHint.Margin=new(37,0,10,0);searchHint.IsHitTestVisible=false;
        searchHint.TextWrapping=TextWrapping.NoWrap;searchHint.TextTrimming=TextTrimming.CharacterEllipsis;
        searchHost.Children.Add(searchHint);
        search.TextChanged+=(_,_)=>searchHint.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        searchRow.Children.Add(searchHost);
        if(row==null)location.Children.Add(searchRow);
        else
        {
            title.Children.Remove(city);
            city.FontSize=12;city.FontWeight=FontWeights.Normal;city.Foreground=SettingsTheme.Quiet;city.TextWrapping=TextWrapping.Wrap;
            searchRow.Width=360;
            location.Children.Add(row("Weather city","weather",searchRow,city));
            page.Children.Add(row("Weather temperature units","sun",Detach(selector),null));
        }
        search.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){_=Search();e.Handled=true;}};
        var list=UI.Scroll(results);list.Tag="panel-content-scroll";list.MaxHeight=150;location.Children.Add(list);
        location.Margin=new(0,0,0,row==null?12:0);page.Children.Insert(row==null?page.Children.Count:0,location);
        if(row!=null)list.Margin=new(46,0,0,8);
        hourCard=UI.Card(null,ForecastLabel(Localization.Text("Hourly forecast"),15),hours);
        if(configure)
        {
            preview=new(settings);
            // The settings page already shows the forecast in its wide preview, so rows do not repeat it.
            if(row==null)page.Children.Add(preview);
        }
        else
        {
            page.HorizontalAlignment=HorizontalAlignment.Center;
            forecast.ColumnDefinitions.Add(new());forecast.ColumnDefinitions.Add(new());
            forecast.RowDefinitions.Add(new(){Height=GridLength.Auto});forecast.RowDefinitions.Add(new(){Height=GridLength.Auto});
            current.SetResourceReference(Border.BackgroundProperty,"ControlFill");
            AutomationProperties.SetAutomationId(current,"WeatherHero:Full");
            forecast.Children.Add(current);forecast.Children.Add(hourCard);
            AutomationProperties.SetAutomationId(forecast,"WeatherSummary:Full");
            UI.Named(forecast,Localization.Text("Weather summary"));
            hourCard.BorderThickness=new(0);hourCard.Padding=new(12,14,12,14);
            hours.Margin=new(-3,9,-3,-3);
            days.Margin=new(-5,7,-5,-5);
            page.Children.Add(forecast);page.Children.Add(days);
        }
        var footer=new DockPanel{Margin=new(0,10,0,4)};
        retry=Icons.Button("reset","Refresh weather",()=>_=Reload(true),false,30);
        retry.Content=Icons.Create("reset",15,MayFinderAppearance.Ink);
        retry.Margin=new(8,0,0,0);DockPanel.SetDock(retry,Dock.Right);footer.Children.Add(retry);
        var credit=UI.CaptionButton("Open-Meteo",()=>ShortcutService.Open(new(){Target="https://open-meteo.com/"}));
        credit.FontSize=10.5;credit.FontWeight=FontWeights.Medium;credit.Tag=new CornerRadius(15);
        credit.Padding=new(10,4,10,4);credit.MinHeight=30;credit.Margin=new(6,0,0,0);
        DockPanel.SetDock(credit,Dock.Right);footer.Children.Add(credit);
        status.FontSize=11;status.FontWeight=FontWeights.Medium;
        if(row==null){footer.Children.Add(status);page.Children.Add(footer);}
        else
        {
            footer.Children.Remove(retry);footer.Children.Remove(credit);
            retry.Margin=new(6,0,0,0);credit.Margin=new(0);
            status.FontSize=12;status.FontWeight=FontWeights.Normal;status.Foreground=SettingsTheme.Quiet;status.TextWrapping=TextWrapping.Wrap;
            page.Children.Add(row("Forecast source","link",UI.Row(credit,retry),status));
        }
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
    private static FrameworkElement Detach(FrameworkElement element)
    {
        if(element.Parent is Panel panel)panel.Children.Remove(element);
        else if(element.Parent is Decorator decorator)decorator.Child=null;
        return element;
    }
    internal void OpenLocationEditor(){location.Visibility=Visibility.Visible;}
    private void ChangeUnits(string unit)
    {if(settings.WeatherUnits==unit)return;settings.WeatherUnits=unit;UpdateUnits();SaveLocation();}
    private void UpdateUnits()
    {
        foreach(var (button,unit) in new[]{(celsius,"Celsius"),(fahrenheit,"Fahrenheit")})
        {
            bool selected=settings.WeatherUnits==unit;
            if(selected)button.SetResourceReference(Control.BackgroundProperty,"Accent");
            else button.Background=Brushes.Transparent;
            button.SetResourceReference(Control.ForegroundProperty,selected?"AccentText":"ControlText");
            AutomationProperties.SetItemStatus(button,Localization.Text(selected?"Selected":"Not selected"));
        }
    }
    private void LoadedView(object sender,RoutedEventArgs e)
    {
        if(preview==null)IslandPageLayout.ApplyLightGlass(this);
        lifetime?.Cancel();lifetime?.Dispose();lifetime=IsVisible?new():null;app.Updated+=Heartbeat;app.SettingsChanged+=Preferences;Watch(IsVisible);if(IsVisible)_=Reload();
    }
    private void UnloadedView(object sender,RoutedEventArgs e)
    {
        Watch(false);app.Updated-=Heartbeat;app.SettingsChanged-=Preferences;lifetime?.Cancel();lifetime?.Dispose();lifetime=null;searchRequest?.Cancel();searchRequest?.Dispose();searchRequest=null;revision++;busy=false;
    }
    private void Preferences()
    {
        UpdateUnits();
        preview?.RefreshMotion();
        if(atmosphere!=null)atmosphere.ReduceMotion=settings.ReduceMotion;
        foreach(var art in Artworks(page)){art.ReduceMotion=settings.ReduceMotion;art.RefreshMotion();}
        if(IsVisible && (stage!=null || shownKey!=WeatherService.Key(settings)))_=Reload();
    }
    private static IEnumerable<WeatherArtwork> Artworks(DependencyObject node)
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
                var button=UI.Button(place.Name,()=>{settings.WeatherCity=place.Name;settings.WeatherLatitude=place.Latitude;settings.WeatherLongitude=place.Longitude;location.Visibility=Visibility.Collapsed;SaveLocation();});
                button.ClearValue(TagProperty);button.Margin=new(0,5,0,0);
                button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                button.Content=new TextBlock{Text=place.Name,FontSize=12,FontWeight=FontWeights.Medium,TextTrimming=TextTrimming.CharacterEllipsis};
                button.ToolTip=place.Name;results.Children.Add(button);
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
        var now=DateTimeOffset.UtcNow;
        List<WeatherHour> upcoming=data==null?[]:WeatherSchedule.Upcoming(data,now,data.Hours.Count);
        firstHour=upcoming.FirstOrDefault()?.Stamp??"";
        if(preview!=null)preview.Update(data,settings.WeatherCity,now);
        else
        {
            hours.Children.Clear();days.Children.Clear();
            Grid.SetColumnSpan(current,data==null?2:1);
            hourCard.Visibility=data==null?Visibility.Collapsed:Visibility.Visible;
            if(data==null)
            {
                atmosphere=null;selectedStamp="";
                var empty=IslandPages.Empty("weather",Localization.Text(WeatherService.Key(settings).Length==0
                    ?"Choose a city in Weather":"No upcoming forecast hours"));
                empty.Margin=new(16,24,16,24);
                current.Child=empty;
                UI.Named(current,"");
            }
            else
            {
                RenderDays(data,now,upcoming);
                var readings=upcoming.Take(7).Prepend(new WeatherHour
                {
                    Time=Localization.Text("Now"),Temperature=data.Temperature,Code=data.Code,Day=data.Day,RainChance=data.RainChance
                }).ToArray();
                RenderHours(data,readings);
            }
            days.Visibility=days.Children.Count==0?Visibility.Collapsed:Visibility.Visible;
        }
        ContentSizeChanged?.Invoke();
    }
    private string Degrees(double value)=>WeatherPresentation.Temperature(value,settings.WeatherUnits);
    private static string Condition(WeatherHour hour)=>hour.Day && hour.Code==0?Localization.Text("Sunny"):WeatherService.Condition(hour.Code);
    private static TextBlock ForecastLabel(string text,double size,bool muted=false)
    {
        var label=UI.Text(text,size);
        label.SetResourceReference(TextBlock.ForegroundProperty,"ControlText");
        label.FontWeight=muted?FontWeights.Medium:FontWeights.SemiBold;
        if(muted && !Accessibility.HighContrast)label.Opacity=.72;
        return label;
    }
    private void RenderCurrent(WeatherSnapshot data,WeatherHour hour)
    {
        bool now=hour.Stamp.Length==0;
        string when=now?hour.Time:WeatherSchedule.LocalStamp(hour.Stamp)?.ToString("ddd, d MMM",Localization.DisplayCulture)+" · "+hour.Time;
        string condition=Condition(hour);
        UI.Named(current,settings.WeatherCity+" · "+when+" · "+Degrees(hour.Temperature)+" · "+condition);
        var scene=new Grid();
        current.Child=scene;
        atmosphere=new WeatherAtmosphere(hour.Code,false,settings.ReduceMotion);
        AutomationProperties.SetAutomationId(atmosphere,"WeatherAtmosphere:Full");
        scene.Children.Add(atmosphere);
        var panel=new StackPanel{Margin=new(18,16,18,16),VerticalAlignment=VerticalAlignment.Center};
        scene.Children.Add(panel);
        panel.Children.Add(ForecastLabel(when,12,true));
        var main=new Grid{Margin=new(0,4,0,4)};
        main.ColumnDefinitions.Add(new(){Width=new GridLength(1.6,GridUnitType.Star)});
        main.ColumnDefinitions.Add(new());
        var value=ForecastLabel(Degrees(hour.Temperature),56);
        value.TextWrapping=TextWrapping.NoWrap;
        main.Children.Add(new Viewbox{Child=value,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left});
        var art=new WeatherArtwork
        {
            Code=hour.Code,Day=hour.Day,Width=double.NaN,MaxWidth=112,Height=86,
            ReduceMotion=settings.ReduceMotion,DecorativeMotion=WeatherArtwork.ConditionAsset(hour.Code) is "sun" or "overcast"
        };
        AutomationProperties.SetAutomationId(art,"WeatherArtwork:Full");
        UI.Named(art,condition);Grid.SetColumn(art,1);main.Children.Add(art);panel.Children.Add(main);
        panel.Children.Add(ForecastLabel(condition,18));
        var detail=ForecastLabel(now?Localization.Format("Feels like {0}",Degrees(data.FeelsLike)):settings.WeatherCity,12,true);
        detail.TextWrapping=TextWrapping.NoWrap;detail.TextTrimming=TextTrimming.CharacterEllipsis;
        detail.Margin=new(0,4,0,0);panel.Children.Add(detail);
        var metrics=new UniformGrid{Columns=3,Margin=new(0,12,0,0)};
        void Metric(string key,string reading)
        {
            var cell=new DockPanel{Margin=new(0,2,4,2)};
            var number=ForecastLabel(reading,14);
            DockPanel.SetDock(number,Dock.Top);
            cell.Children.Add(number);
            cell.Children.Add(ForecastLabel(Localization.Text(key),11,true));
            metrics.Children.Add(cell);
        }
        Metric(now?"Wind":"Wind · now",Localization.Format("{0:0} km/h",data.Wind));
        Metric(now?"Humidity":"Humidity · now",Localization.Format("{0:0}%",data.Humidity));
        Metric("Precipitation",Localization.Format("{0:0}%",hour.RainChance));
        metrics.SizeChanged+=(_,e)=>
        {
            if(!e.WidthChanged)return;
            bool compact=e.NewSize.Width<(now?224:290);
            metrics.Columns=compact?1:3;
            foreach(DockPanel cell in metrics.Children)
                DockPanel.SetDock(cell.Children[0],compact?Dock.Right:Dock.Top);
        };
        var divider=new Border{Child=metrics,BorderThickness=new(0,1,0,0),Margin=new(0,16,0,0)};
        divider.SetResourceReference(Border.BorderBrushProperty,"ControlBorder");
        panel.Children.Add(divider);
    }
    private void RenderHours(WeatherSnapshot data,WeatherHour[] readings)
    {
        void Select(int index)
        {
            selectedStamp=readings[index].Stamp;
            RenderCurrent(data,readings[index]);
            for(int i=0;i<readings.Length;i++)
            {
                var button=(Button)hours.Children[i];
                button.SetResourceReference(BackgroundProperty,i==index?"Accent":"ControlFill");
                button.SetResourceReference(ForegroundProperty,i==index?"AccentText":"ControlText");
                AutomationProperties.SetItemStatus(button,Localization.Text(i==index?"Selected":"Not selected"));
            }
        }
        for(int i=0;i<readings.Length;i++)
        {
            int index=i;
            var hour=readings[i];
            string name=hour.Time+" · "+Degrees(hour.Temperature)+" · "+Condition(hour)+" · "+Localization.Format("{0:0}% rain",hour.RainChance);
            var button=UI.Button(name,()=>Select(index));
            AutomationProperties.SetAutomationId(button,"WeatherForecast:Full:"+i);
            button.ToolTip=name;button.Margin=new(3);button.Padding=new(2,10,2,10);button.Tag=new CornerRadius(16);
            var column=new StackPanel();
            column.Children.Add(new TextBlock{Text=hour.Time,FontWeight=FontWeights.Medium,FontSize=11,TextAlignment=TextAlignment.Center});
            column.Children.Add(new WeatherArtwork{Code=hour.Code,Day=hour.Day,Width=28,Height=28,Margin=new(0,8,0,8),ReduceMotion=true,DecorativeMotion=false});
            column.Children.Add(new TextBlock{Text=Degrees(hour.Temperature),FontWeight=FontWeights.SemiBold,FontSize=14,TextAlignment=TextAlignment.Center});
            button.Content=column;
            button.PreviewKeyDown+=(_,e)=>
            {
                int next=e.Key switch
                {
                    Key.Left=>Math.Max(0,index-1),Key.Right=>Math.Min(readings.Length-1,index+1),
                    Key.Home or Key.Escape=>0,Key.End=>readings.Length-1,_=>-1
                };
                if(next<0)return;
                Select(next);
                var target=(Button)hours.Children[next];
                target.Focus();target.BringIntoView();e.Handled=true;
            };
            hours.Children.Add(button);
        }
        Select(Math.Max(0,Array.FindIndex(readings,h=>h.Stamp==selectedStamp)));
    }
    private void RenderDays(WeatherSnapshot data,DateTimeOffset now,List<WeatherHour> upcoming)
    {
        var today=now.UtcDateTime.AddSeconds(data.UtcOffsetSeconds).Date;
        void Day(DateTime date,string period,double low,double high)
        {
            var labels=new StackPanel();
            labels.Children.Add(ForecastLabel(date.ToString("ddd, d MMM",Localization.DisplayCulture),13));
            var caption=ForecastLabel(period,11,true);caption.Margin=new(0,3,0,0);labels.Children.Add(caption);
            var range=ForecastLabel(Degrees(low)+" – "+Degrees(high),16);
            var row=new DockPanel();
            DockPanel.SetDock(labels,Dock.Left);
            range.HorizontalAlignment=HorizontalAlignment.Right;
            row.Children.Add(labels);row.Children.Add(range);
            row.SizeChanged+=(_,e)=>
            {
                if(!e.WidthChanged)return;
                bool compact=e.NewSize.Width<215;
                DockPanel.SetDock(labels,compact?Dock.Top:Dock.Left);
                range.HorizontalAlignment=compact?HorizontalAlignment.Left:HorizontalAlignment.Right;
                range.Margin=compact?new(0,6,0,0):new(0);
            };
            var card=UI.Card(null,row);
            card.BorderThickness=new(0);card.Margin=new(5);card.Padding=new(16,12,16,12);
            days.Children.Add(card);
        }
        // Only the fetch date has daily extrema. Other dates may cover just part of a day.
        var fetched=data.Updated.UtcDateTime.AddSeconds(data.UtcOffsetSeconds).Date;
        if(fetched==today)Day(today,Localization.Text("Today's range"),data.Low,data.High);
        foreach(var group in upcoming.GroupBy(h=>WeatherSchedule.LocalStamp(h.Stamp)!.Value.Date))
        {
            if(group.Key==fetched)continue;
            Day(group.Key,group.First().Time+" – "+group.Last().Time,group.Min(h=>h.Temperature),group.Max(h=>h.Temperature));
        }
        ArrangeDays();
    }
}
