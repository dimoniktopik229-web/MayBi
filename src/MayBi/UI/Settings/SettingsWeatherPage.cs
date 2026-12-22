using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// The Weather page of mockup v3-20: the city is found while typing, pictures show where the weather appears,
// and the hours of today stand below. The preview follows the draft with a sample rainy day.
public sealed partial class SettingsWindow
{
    private WeatherStage? weatherStage;

    private void WeatherSettingsPage()
    {
        var s=Draft;weatherStage=null;
        var hours=new Border();
        var status=UI.Caption("",12,SettingsTheme.Quiet);
        var refresh=StartPill("Refresh weather","Refresh",()=>{});
        // One request at a time; leaving the page forgets it, the service still saves what it downloads.
        var alive=new CancellationTokenSource();
        page.Children.Add(TaggedCard("Weather",PageCard("City¦weather",
            CardBlock("Where you are¦weather","Start typing and suggestions will appear.",CitySearch(s,()=>_=Load(false))),
            CardRow("Degrees¦weather","",WeatherUnits(s,()=>_=Load(false))))));

        page.Children.Add(TaggedCard("Weather places",PageCard("Where to show¦weather",
            CardBlock("What is outlined is on¦weather","Press a picture to switch it on or off.",StageTiles("Where weather shows",
                ("On the closed island¦weather","Icon and degrees",WeatherTile("closed"),()=>s.WeatherOnClosed,()=>s.WeatherOnClosed=!s.WeatherOnClosed),
                ("In the open panel¦weather","With the hourly forecast",WeatherTile("panel"),()=>s.ToolEnabled("weather"),()=>SwitchWeatherWidget(s)),
                ("Warn about rain¦weather","An hour before it starts",WeatherTile("rain"),()=>s.WeatherRainWarning,()=>s.WeatherRainWarning=!s.WeatherRainWarning))))));

        page.Children.Add(TaggedCard("Weather today",PageCard("Today¦weather",
            CardBlock("Hourly forecast¦weather","Rainy hours are highlighted.",hours),
            CardRow(RowLayout(LiveHeading("Refresh now¦weather",status),refresh)))));

        async Task Load(bool force)
        {
            string key=WeatherService.Key(s);
            bool live=key.Length>0&&key==WeatherService.Key(app.Settings);
            Show();
            refresh.IsEnabled=live;
            if(!live||alive.IsCancellationRequested)return;
            refresh.IsEnabled=false;
            try{await app.Weather.Get(app.Settings,force,alive.Token);}
            catch(OperationCanceledException){}
            catch(Exception ex) when(ex is HttpRequestException or InvalidOperationException or System.Text.Json.JsonException or System.IO.IOException){} // The service records failures and retries later.
            if(alive.IsCancellationRequested)return;
            refresh.IsEnabled=true;Show();
        }
        void Show()
        {
            var now=DateTimeOffset.UtcNow;
            bool chosen=WeatherService.Key(s).Length>0,applied=WeatherService.Key(s)==WeatherService.Key(app.Settings);
            var saved=chosen&&applied?app.Weather.Saved(s):null;
            var readings=saved==null?[]:WeatherHours(saved,now);
            hours.Child=HourRow(readings.Count>1?readings:RainyDay(s,now),s,true);
            status.Text=!chosen?Localization.Text("This is a sample. Choose a city to see your forecast."):
                !applied?Localization.Text("This is a sample. Your forecast appears after Apply."):
                Localization.Format("Data: Open-Meteo. {0}",WeatherSchedule.Status(now,saved?.Updated,app.Weather.UpdatingFor(s),app.Weather.FailedFor(s),s.Clock24Hour));
        }
        void Changed()=>Dispatcher.BeginInvoke(()=>{if(!alive.IsCancellationRequested)Show();});
        refresh.Click+=(_,_)=>_=Load(true);
        hours.Loaded+=(_,_)=>
        {
            if(alive.IsCancellationRequested)alive=new();
            app.Weather.Changed-=Changed;app.Weather.Changed+=Changed;
            _=Load(false);
        };
        hours.Unloaded+=(_,_)=>{app.Weather.Changed-=Changed;alive.Cancel();};
        Show();
    }

    private static Grid LiveHeading(string name,TextBlock status)
    {
        var heading=RowHeading(RowBadge(name),RowTitle(name),"");
        status.Margin=new(0,3,0,0);status.TextWrapping=TextWrapping.Wrap;
        ((Panel)heading.Children[1]).Children.Add(status);
        return heading;
    }

    private static void SwitchWeatherWidget(Settings s)
    {
        var widget=s.Widgets.FirstOrDefault(item=>item.Id=="weather");
        if(widget==null)s.Widgets.Add(widget=new(){Id="weather",Enabled=s.ToolEnabled("weather")});
        widget.Enabled=!widget.Enabled;
    }

    private Border WeatherUnits(Settings s,Action changed)
    {
        string[] units=["Celsius","Fahrenheit"];
        var (host,_)=Segmented("Weather temperature units",["°C","°F"],s.WeatherUnits=="Fahrenheit"?1:0,index=>
        {
            if(s.WeatherUnits==units[index])return;
            s.WeatherUnits=units[index];Save();changed();
        });
        foreach(var (button,unit) in ((Panel)host.Child).Children.OfType<Button>().Zip(units))
        {
            AutomationProperties.SetAutomationId(button,"WeatherUnits:"+unit);
            AutomationProperties.SetName(button,Localization.Text(unit));
        }
        return host;
    }

    // Suggestions come half a second after the last letter; arrows and Enter choose one, Escape puts the city back.
    private FrameworkElement CitySearch(Settings s,Action changed)
    {
        var input=UI.Input("Weather city search",s.WeatherCity,"Search for your city");
        input.MaxLength=120;input.MinHeight=38;input.Padding=new(38,8,12,8);input.Margin=new(0);input.Tag=new CornerRadius(12);
        var glass=Icons.Create("search",15,SettingsTheme.Quiet);
        glass.HorizontalAlignment=HorizontalAlignment.Left;glass.Margin=new(14,0,0,0);glass.IsHitTestVisible=false;
        var hint=UI.Caption("City or town",13,SettingsTheme.Quiet);
        hint.Margin=new(40,0,0,0);hint.VerticalAlignment=VerticalAlignment.Center;hint.IsHitTestVisible=false;
        var list=new StackPanel();
        var drop=new Border{Child=list,CornerRadius=new(12),BorderThickness=new(1),BorderBrush=SettingsTheme.Line,Background=SettingsTheme.CardRaised,Padding=new(4),Margin=new(0,6,0,0),Visibility=Visibility.Collapsed};
        MayFinderAppearance.Preserve(drop);
        var note=UI.Caption("",12,SettingsTheme.Quiet);note.Margin=new(10,7,10,7);
        AutomationProperties.SetLiveSetting(note,AutomationLiveSetting.Polite);
        var places=new List<(WeatherPlace Place,Button Row)>();
        int marked=0;bool setting=false;
        CancellationTokenSource? request=null;
        var wait=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};

        void Hint()=>hint.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        void Forget(){wait.Stop();request?.Cancel();request?.Dispose();request=null;}
        void Close(){Forget();places.Clear();list.Children.Clear();drop.Visibility=Visibility.Collapsed;}
        void Put(string text){setting=true;input.Text=text;input.CaretIndex=text.Length;setting=false;Hint();}
        void Say(string text){places.Clear();list.Children.Clear();note.Text=Localization.Text(text);list.Children.Add(note);drop.Visibility=Visibility.Visible;}
        void Mark(int index)
        {
            marked=index;
            for(int i=0;i<places.Count;i++)
            {
                places[i].Row.Background=i==marked?SettingsTheme.Line:Brushes.Transparent;
                AutomationProperties.SetItemStatus(places[i].Row,i==marked?Localization.Text("Selected"):"");
            }
        }
        void Choose(WeatherPlace place)
        {
            s.WeatherCity=place.Name;s.WeatherLatitude=place.Latitude;s.WeatherLongitude=place.Longitude;
            Put(place.Name);Close();Save();changed();
        }
        async Task Find()
        {
            Forget();
            string text=input.Text.Trim();
            if(text.Length<2){Close();return;}
            var current=request=new CancellationTokenSource();
            try
            {
                var found=await app.Weather.Search(text,current.Token);
                if(request!=current)return;
                if(found.Length==0){Say("No such city. Try a nearby one.");return;}
                places.Clear();list.Children.Clear();
                foreach(var place in found.Take(5))
                {
                    string[] parts=place.Name.Split(", ",2);
                    var words=new TextBlock{TextTrimming=TextTrimming.CharacterEllipsis,FontSize=13,Foreground=SettingsTheme.Bone};
                    words.Inlines.Add(new Run(parts[0]){FontWeight=FontWeights.SemiBold});
                    if(parts.Length>1)words.Inlines.Add(new Run("   "+parts[1]){Foreground=SettingsTheme.Quiet});
                    var row=UI.CaptionButton(place.Name,()=>Choose(place));
                    row.Content=words;row.BorderThickness=new(0);row.Margin=new(0);row.Padding=new(10,8,10,9);row.Tag=new CornerRadius(9);
                    row.HorizontalContentAlignment=HorizontalAlignment.Left;row.Focusable=false;
                    MayFinderAppearance.Preserve(row);
                    int index=places.Count;
                    row.MouseEnter+=(_,_)=>Mark(index);
                    places.Add((place,row));list.Children.Add(row);
                }
                drop.Visibility=Visibility.Visible;Mark(0);
            }
            catch(OperationCanceledException){}
            catch(Exception ex) when(ex is HttpRequestException or System.Text.Json.JsonException)
            {
                if(request==current)Say("City search is unavailable. Check the connection.");
            }
        }

        wait.Tick+=(_,_)=>_=Find();
        input.TextChanged+=(_,_)=>{Hint();if(setting)return;Forget();if(input.Text.Trim().Length<2)Close();else wait.Start();};
        input.GotKeyboardFocus+=(_,_)=>input.Dispatcher.BeginInvoke(input.SelectAll);
        input.PreviewKeyDown+=(_,e)=>
        {
            if(e.Key==Key.Enter){if(places.Count>0)Choose(places[marked].Place);else _=Find();e.Handled=true;}
            else if(e.Key==Key.Escape&&(drop.Visibility==Visibility.Visible||input.Text!=s.WeatherCity)){Put(s.WeatherCity);Close();e.Handled=true;}
            else if(e.Key is Key.Down or Key.Up&&places.Count>0){Mark((marked+(e.Key==Key.Down?1:places.Count-1))%places.Count);e.Handled=true;}
        };
        // Leaving without a choice keeps the city that is really used.
        input.LostKeyboardFocus+=(_,_)=>{if(!drop.IsMouseOver){Put(s.WeatherCity);Close();}};
        input.Unloaded+=(_,_)=>Close();
        Hint();
        return new StackPanel{Children={new Grid{Children={input,glass,hint}},drop}};
    }

    // ---- Pictures

    // A day with rain in a few hours, so every part of the page has something to show.
    private static List<WeatherHour> RainyDay(Settings s,DateTimeOffset now)
    {
        (double Degrees,int Code,bool Day,double Rain)[] day=[(22,2,true,0),(23,2,true,10),(21,3,true,30),(18,61,true,80),(16,61,true,90),(15,3,true,35),(14,1,false,5),(13,1,false,0)];
        var from=now.ToLocalTime();
        return day.Select((hour,index)=>new WeatherHour
        {
            Time=index==0?Localization.Text("Now"):from.AddHours(index).ToString("HH",Localization.DisplayCulture)+":00",
            Temperature=WeatherPresentation.FromCelsius(hour.Degrees,s.WeatherUnits),Code=hour.Code,Day=hour.Day,RainChance=hour.Rain
        }).ToList();
    }

    internal static WeatherSnapshot SampleForecast(Settings s)
    {
        var day=RainyDay(s,DateTimeOffset.UtcNow);
        return new()
        {
            Updated=DateTimeOffset.UtcNow,Temperature=day[0].Temperature,Code=day[0].Code,Day=true,RainChance=day[0].RainChance,Hours=day.Skip(1).Select((h,i)=>new WeatherHour{Time=h.Time,Stamp=DateTime.UtcNow.AddHours(i+1).ToString("yyyy-MM-dd'T'HH:mm",System.Globalization.CultureInfo.InvariantCulture),Temperature=h.Temperature,Code=h.Code,Day=h.Day,RainChance=h.RainChance}).ToList(),
            FeelsLike=WeatherPresentation.FromCelsius(21,s.WeatherUnits),Wind=11,Humidity=58,High=day.Max(h=>h.Temperature),Low=day.Min(h=>h.Temperature)
        };
    }

    private static List<WeatherHour> WeatherHours(WeatherSnapshot data,DateTimeOffset now)
        =>WeatherSchedule.Upcoming(data,now,7).Prepend(new WeatherHour{Time=Localization.Text("Now"),Temperature=data.Temperature,Code=data.Code,Day=data.Day,RainChance=data.RainChance}).ToList();

    private static string Degrees(double value)=>Math.Round(value).ToString("0",Localization.DisplayCulture)+"°";
    private static bool Rainy(WeatherHour hour)=>WeatherArtwork.ConditionAsset(hour.Code) is "rain" or "storm"||hour.RainChance>=60;

    private static UniformGrid HourRow(IReadOnlyList<WeatherHour> hours,Settings s,bool large)
    {
        var row=new UniformGrid{Rows=1,Columns=hours.Count,Margin=new(large?-3:-2,0,large?-3:-2,0)};
        Brush ink=large?SettingsTheme.Bone:Brushes.White;
        foreach(var hour in hours)
        {
            TextBlock Words(string text,double size,Brush brush,bool strong)
                =>new(){Text=text,FontSize=size,Foreground=brush,FontWeight=strong?FontWeights.SemiBold:FontWeights.Medium,TextAlignment=TextAlignment.Center};
            var percent=Words(hour.RainChance>0?Localization.Format("{0:0}%",hour.RainChance):" ",large?11:8.5,UI.Brush(large&&MayFinderAppearance.Light&&!Rainy(hour)?"#2F6FB5":"#8FC4FF"),true);
            var art=new WeatherArtwork{Code=hour.Code,Day=hour.Day,Width=large?30:19,Height=large?28:17,Margin=new(0,large?6:4,0,large?5:3),ReduceMotion=true,DecorativeMotion=false};
            Brush over=Rainy(hour)?Brushes.White:ink;
            var cell=new Border
            {
                CornerRadius=new(large?12:9),Margin=new(large?3:2,0,large?3:2,0),Padding=new(0,large?9:6,0,large?8:5),
                Background=Rainy(hour)?UI.Brush(large?"#2E4767":"#1C3658"):large?SettingsTheme.CardRaised:UI.Brush("#15181D"),
                Child=new StackPanel{Children={Words(hour.Time,large?11.5:8.5,over,false),art,Words(Degrees(hour.Temperature),large?14:11,over,true),percent}}
            };
            MayFinderAppearance.Preserve(cell);
            AutomationProperties.SetName(cell,hour.Time+" · "+Degrees(hour.Temperature)+" · "+WeatherService.Condition(hour.Code)+" · "+Localization.Format("{0:0}% rain",hour.RainChance));
            row.Children.Add(cell);
        }
        return row;
    }

    // The real closed island of the draft with the weather in its place next to the clock.
    private static (Grid Island,Size Size) ClosedWeatherIsland(Settings settings,bool weather,bool assistant,bool character)
    {
        var s=PreferenceReset.CloneOf(settings);
        s.WeatherOnClosed=weather;s.DockEdge="Top";if(s.Preset!="Mac"){s.AlwaysTucked=false;s.SetIslandShape("Drop");}
        var size=new Size(Math.Clamp(s.Width,190,300),Math.Clamp(s.Height,30,44));
        var surface=new IslandSurface{IsHitTestVisible=false,SharedMaterial=true,Width=size.Width,Height=size.Height};
        IslandProfilePreview.ApplySurface(surface,s,true,"Top");
        surface.BeginUpdate();surface.SurfaceWidth=size.Width;surface.SurfaceHeight=size.Height;surface.EndUpdate();surface.Refresh();
        var content=new IslandProfilePreview(s,false,assistant,character).Closed(size.Width,size.Height,s.PanelWidth,surface.Notch,(width,height,slender)=>new ActivityVisual{Width=width,Height=height,WaveOnly=true,Slender=slender});
        content.Clip=surface.Contour;
        return(new Grid{Width=size.Width,Height=size.Height,IsHitTestVisible=false,Children={surface,content}},size);
    }

    // The island of the draft, opened to the given size around a page.
    private static Grid OpenWeatherIsland(Settings settings,Size size,FrameworkElement body)
    {
        var s=PreferenceReset.CloneOf(settings);
        s.DockEdge="Top";if(s.Preset!="Mac"){s.AlwaysTucked=false;s.SetIslandShape("Drop");}
        var surface=new IslandSurface{IsHitTestVisible=false,SharedMaterial=true,Width=size.Width,Height=size.Height};
        IslandProfilePreview.ApplySurface(surface,s,false,"Top");
        surface.BeginUpdate();surface.SurfaceWidth=size.Width;surface.SurfaceHeight=size.Height;surface.EndUpdate();surface.Refresh();
        return new(){Width=size.Width,Height=size.Height,IsHitTestVisible=false,Children={surface,body}};
    }

    private static WeatherArtwork WeatherArt(int code,double size)=>new(){Code=code,Width=size,Height=size*.9,ReduceMotion=true,DecorativeMotion=false,VerticalAlignment=VerticalAlignment.Center};

    private static Border RainNotice(double scale,string? detail)
    {
        TextBlock Words(string text,double size,double opacity)=>new(){Text=text,FontSize=size*scale,Foreground=Brushes.White,Opacity=opacity,FontWeight=opacity<1?FontWeights.Normal:FontWeights.SemiBold,TextWrapping=TextWrapping.NoWrap};
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(10*scale,0,0,0),Children={Words(Localization.Text("Rain within an hour"),12,1)}};
        if(detail!=null)words.Children.Add(Words(detail,10.5,.78));
        return new Border{CornerRadius=new(detail==null?20*scale:16),Padding=new(12*scale,8*scale,16*scale,8*scale),BorderThickness=new(1),BorderBrush=UI.Brush("#5A6FB4F5"),Background=UI.Brush("#F20A0E15"),IsHitTestVisible=false,
            Child=new StackPanel{Orientation=Orientation.Horizontal,Children={WeatherArt(61,28*scale),words}}};
    }

    private Border WeatherTile(string kind)
    {
        var body=new Canvas{Width=220};
        void Center(FrameworkElement part,double width,double y)=>Put(body,part,110-width/2,y);
        if(kind=="closed")
        {
            var (island,size)=ClosedWeatherIsland(Draft,true,false,false);
            double scale=Math.Min(.9,196/size.Width);
            island.LayoutTransform=new ScaleTransform(scale,scale);Center(island,size.Width*scale,0);
        }
        else if(kind=="panel")
        {
            var glyphs=new StackPanel{Orientation=Orientation.Horizontal};
            foreach(var hour in RainyDay(Draft,DateTimeOffset.UtcNow).Skip(1).Take(5)){var art=WeatherArt(hour.Code,19);art.Margin=new(0,0,7,0);glyphs.Children.Add(art);}
            var degrees=new TextBlock{Text=Degrees(WeatherPresentation.FromCelsius(22,Draft.WeatherUnits)),FontSize=24,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,Margin=new(9,0,0,0),VerticalAlignment=VerticalAlignment.Center};
            var content=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Children=
                {new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,0,0,7),Children={WeatherArt(2,32),degrees}},glyphs}};
            Center(OpenWeatherIsland(Draft,new(172,82),content),172,0);
        }
        else
        {
            var notice=RainNotice(1,null);notice.Measure(new(double.PositiveInfinity,double.PositiveInfinity));
            double scale=Math.Min(1,206/notice.DesiredSize.Width);
            notice.LayoutTransform=new ScaleTransform(scale,scale);Center(notice,notice.DesiredSize.Width*scale,34);
        }
        return MotionArt(body,112,false);
    }

    // ---- Preview

    private void ShowWeatherStage()
    {
        weatherStage??=new(app,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter);
        weatherStage.Show(Draft);
        weatherStage.Scene.Height=CardSceneHeight;
        desktopOverviewScene=weatherStage.Scene;
        appearancePreviewBody.Child=weatherStage.Scene;
        appearancePreviewName.Text=desktopOverviewTitle=Localization.Text("Weather");
        appearancePreviewValue.Text="";
    }

    private sealed class WeatherStage
    {
        private const double PanelWidth=690;
        private readonly App app;
        private readonly bool assistant,character;
        private readonly Canvas desk=new();
        private readonly DesktopEffectLayer rain=new(new("Rain",70,100,100,12),1080);
        private Settings shown=new();
        internal CardScene Scene {get;}

        internal WeatherStage(App app,bool assistant,bool character)
        {
            this.app=app;this.assistant=assistant;this.character=character;
            Scene=new CardScene(new Border{Background=UI.Brush("#6B0B1026")},rain,desk){Background=Brushes.Transparent,OwnCaption=true};
            AutomationProperties.SetAutomationId(Scene,"settings-weather-preview");
            Scene.Stage.SizeChanged+=(_,e)=>{if(e.WidthChanged)Draw();};
        }

        internal void Show(Settings s)
        {
            shown=s;rain.Visibility=s.ReduceMotion?Visibility.Collapsed:Visibility.Visible;
            Draw();
        }

        private void Draw()
        {
            double width=Scene.Stage.ActualWidth;if(width<100)return;
            desk.Children.Clear();
            var day=RainyDay(shown,DateTimeOffset.UtcNow);
            var (island,size)=ClosedWeatherIsland(shown,shown.WeatherOnClosed,assistant,character);
            double scale=Math.Min(1,Math.Min(width*.27,220)/size.Width),left=width*.02;
            island.LayoutTransform=new ScaleTransform(scale,scale);
            Put(desk,island,left,0);
            if(shown.WeatherRainWarning)
            {
                var notice=RainNotice(1,Localization.Format("From {0}, take an umbrella",day[3].Time));
                notice.Measure(new(double.PositiveInfinity,double.PositiveInfinity));
                double fit=Math.Min(1,width*.27/notice.DesiredSize.Width);
                notice.LayoutTransform=new ScaleTransform(fit,fit);
                Put(desk,notice,left,84);
            }
            if(shown.ToolEnabled("weather"))
            {
                // The buttons of the preview keep the right corner.
                double open=Math.Min(500,width*.55),inner=open-60;
                var panel=Panel(inner);
                panel.Measure(new(open,double.PositiveInfinity));
                Put(desk,OpenWeatherIsland(shown,new(open,panel.DesiredSize.Height+14),panel),width*.31,0);
            }
        }

        // The island's own weather page: the same cards, laid out at their real size and scaled down.
        private FrameworkElement Panel(double width)
        {
            var view=WeatherView.Sample(app,shown,SampleForecast(shown),PanelWidth);
            double scale=width/PanelWidth;
            view.LayoutTransform=new ScaleTransform(scale,scale);
            view.HorizontalAlignment=HorizontalAlignment.Center;view.Margin=new(0,14,0,0);
            return view;
        }
    }
}
