using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class IslandWeatherDiagnostics
{
    private sealed record Scene(string Id,int Code,int Temperature,int FeelsLike,int Wind,int Humidity,int Chance,int[] Curve)
    {
        internal string Caption=>Id switch
        {
            "sun"=>"Солнечно","cloud"=>"Пасмурно","rain"=>"Дождь","snow"=>"Снег","storm"=>"Гроза",_=>"Туман"
        };
        internal int HourCode(int index)=>Id switch
        {
            "storm" when index>=5=>3,
            "storm" when index>=3=>61,
            "fog" when index>=4=>0,
            _=>Code
        };
    }

    private static readonly Scene[] Scenes=
    [
        new("sun",0,18,18,7,37,0,[0,1,2,2,1,0,-1,-2]),
        new("cloud",3,12,10,11,58,15,[0,0,1,0,0,-1,-2,-2]),
        new("rain",63,9,7,14,89,90,[0,-1,-1,0,0,1,1,0]),
        new("snow",73,-3,-7,9,76,80,[0,-1,0,1,0,-1,-2,-3]),
        new("storm",95,13,11,24,88,95,[0,-1,-2,-2,-1,-1,0,0]),
        new("fog",45,6,5,3,96,10,[0,0,1,2,3,4,4,5])
    ];
    private static Scene current=Scenes[0];
    private static readonly List<string> Requests=new();

    internal static async Task<string> Fetch(string url,CancellationToken token)
    {
        var snapshot=current;
        if(!url.StartsWith("https://api.open-meteo.com/v1/forecast?",StringComparison.Ordinal))
            throw new InvalidOperationException("The weather fixture supports only the forecast call.");
        Requests.Add(url.Contains("temperature_unit=fahrenheit",StringComparison.Ordinal)?"Fahrenheit":"Celsius");
        await Task.Yield();
        token.ThrowIfCancellationRequested();
        bool imperial=url.Contains("temperature_unit=fahrenheit",StringComparison.Ordinal);
        double Convert(int value)=>imperial?value*1.8+32:value;
        const int offset=5;
        var local=DateTime.UtcNow.AddHours(offset);
        var start=local.Date.AddHours(local.Hour+1);
        string Stamp(DateTime time)=>time.ToString("yyyy-MM-dd'T'HH:mm",CultureInfo.InvariantCulture);
        var indexes=Enumerable.Range(0,snapshot.Curve.Length).ToArray();
        return JsonSerializer.Serialize(new
        {
            utc_offset_seconds=offset*3600,
            current=new
            {
                time=Stamp(local),temperature_2m=Convert(snapshot.Temperature),apparent_temperature=Convert(snapshot.FeelsLike),
                relative_humidity_2m=snapshot.Humidity,is_day=1,weather_code=snapshot.Code,wind_speed_10m=snapshot.Wind
            },
            hourly=new
            {
                time=indexes.Select(i=>Stamp(start.AddHours(i))).ToArray(),
                temperature_2m=indexes.Select(i=>Convert(snapshot.Temperature+snapshot.Curve[i])).ToArray(),
                weather_code=indexes.Select(snapshot.HourCode).ToArray(),is_day=indexes.Select(_=>1).ToArray(),
                precipitation_probability=indexes.Select(i=>Math.Clamp(snapshot.Chance-i*3,0,100)).ToArray()
            },
            daily=new
            {
                temperature_2m_max=new[]{Convert(snapshot.Temperature+snapshot.Curve.Max())},
                temperature_2m_min=new[]{Convert(snapshot.Temperature+snapshot.Curve.Min())},
                precipitation_probability_max=new[]{snapshot.Chance},
                sunrise=new[]{Stamp(local.Date.AddHours(7))},sunset=new[]{Stamp(local.Date.AddHours(17))}
            }
        });
    }

    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode || !Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Weather diagnostics need an isolated profile.");
        var settings=app.Settings;
        settings.CompactLayout=true;settings.PanelAutoHeight=false;settings.PanelWidth=820;settings.PanelMaxHeight=560;
        settings.HoverWidth=440;settings.HoverHeight=238;settings.HoverPeek=true;settings.HoverFollowsWidgets=false;
        settings.HoverViews=[new(){Id="weather",Enabled=true}];
        settings.HideFullscreen=settings.HideMaximized=settings.AlwaysTucked=false;
        settings.SmartActivities=false;settings.NotificationDelivery="Off";settings.PanelScale=1;
        settings.ReduceMotion=true;settings.Clock24Hour=true;settings.MayFinderStyle="Dark";
        settings.WeatherCity="Ташкент";settings.WeatherLatitude=41.31;settings.WeatherLongitude=69.28;settings.WeatherUnits="Celsius";
        settings.Widgets.Single(widget=>widget.Id=="weather").Enabled=true;
        app.ChangeSettings();
        try
        {
            foreach(var scene in Scenes)
            {
                current=scene;
                await app.Weather.Get(settings,true,CancellationToken.None);
                var full=await ShowFull();
                var fullArt=Require<WeatherArtwork>(full,"WeatherArtwork:Full");
                check(scene.Id+": the full weather artwork displays the selected weather condition",fullArt.Code==scene.Code);
                check(scene.Id+": the full current reading has the correct temperature, unit and localized condition",
                    HasTemperature(full,scene.Temperature,"C")&&AutomationProperties.GetName(Require<Border>(full,"WeatherHero:Full")).Contains(scene.Caption,StringComparison.Ordinal));
                check(scene.Id+": the full view exposes eight accessible hourly positions",
                    Forecast(full,"Full").Length==8&&Forecast(full,"Full").OfType<Button>().All(button=>button.Focusable&&
                        !string.IsNullOrWhiteSpace(AutomationProperties.GetName(button))));
                StartVisualDiagnostics.Save(island,Path.Combine(directory,scene.Id+"-summary-c.png"),1,UI.Brush("#161A22"));

                var compact=await ShowCompact();
                var compactArt=Require<WeatherArtwork>(compact,"WeatherArtwork:Compact");
                check(scene.Id+": the compact view displays the same weather condition and unit",compactArt.Code==scene.Code&&HasTemperature(compact,scene.Temperature,"C"));
                var size=new Rect(compact.RenderSize);
                var upcoming=Forecast(compact,"Compact");
                check(scene.Id+": all five upcoming readings fit inside the full 275 by 125 DIP weather tile",
                    upcoming.Length==5&&Math.Abs(size.Width-275)<1&&Math.Abs(size.Height-125)<1&&
                    upcoming.All(item=>size.Contains(item.TransformToAncestor(compact).TransformBounds(new Rect(item.RenderSize)))));
                SaveCompact(compact,scene.Id+"-compact-c.png");
            }

            current=Scenes.Single(scene=>scene.Id=="storm");
            await app.Weather.Get(settings,true,CancellationToken.None);
            var summary=await ShowFull();
            var sixth=Require<Button>(summary,"WeatherForecast:Full:6");
            Click(sixth);await Settle();
            summary=await WaitFor<FrameworkElement>("WeatherSummary:Full");
            check("Selecting a later forecast hour changes the actual summary artwork",Require<WeatherArtwork>(summary,"WeatherArtwork:Full").Code==3);
            StartVisualDiagnostics.Save(island,Path.Combine(directory,"storm-selected-hour.png"),1,UI.Brush("#161A22"));
            Click(Require<Button>(summary,"WeatherForecast:Full:0"));await Settle();
            summary=await WaitFor<FrameworkElement>("WeatherSummary:Full");
            check("Returning to the current hour restores thunderstorm art",Require<WeatherArtwork>(summary,"WeatherArtwork:Full").Code==95);

            int beforeUnits=Requests.Count;
            Click(Require<Button>(island,"WeatherUnits:Fahrenheit"));await Settle();
            summary=await WaitFor<FrameworkElement>("WeatherSummary:Full",item=>HasTemperature(item,55,"F"));
            check("Fahrenheit is persisted by the full view switch",settings.WeatherUnits=="Fahrenheit"&&app.Store.Load<Settings>("settings").WeatherUnits=="Fahrenheit");
            check("The Fahrenheit switch also converts temperatures in the hourly forecast",Forecast(summary,"Full").All(item=>ContainsUnit(item,"F")));
            StartVisualDiagnostics.Save(island,Path.Combine(directory,"summary-fahrenheit.png"),1,UI.Brush("#161A22"));
            var glance=await ShowCompact();
            check("Collapsed weather uses the same Fahrenheit preference in current and hourly readings",HasTemperature(glance,55,"F")&&Forecast(glance,"Compact").All(item=>ContainsUnit(item,"F")));
            SaveCompact(glance,"compact-fahrenheit.png");

            await ShowFull();
            Click(Require<Button>(island,"WeatherUnits:Celsius"));await Settle();
            summary=await WaitFor<FrameworkElement>("WeatherSummary:Full",item=>HasTemperature(item,13,"C"));
            check("Returning to Celsius preserves the readings and does not download another forecast",settings.WeatherUnits=="Celsius"&&Requests.Count==beforeUnits&&
                Forecast(summary,"Full").All(item=>ContainsUnit(item,"C")));

            settings.MayFinderStyle="Light";settings.PanelWidth=320;app.ChangeSettings();summary=await ShowFull();
            var scroll=(ScrollViewer)typeof(OverlayWindow).GetField("scroll",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(island)!;
            check("At 320 DIP the light weather view retains all eight forecast positions and has no horizontal scrolling",
                Forecast(summary,"Full").Length==8&&scroll.ScrollableWidth<1&&island.PaintedWidth<=321);
            StartVisualDiagnostics.Save(island,Path.Combine(directory,"summary-light-narrow.png"),1,UI.Brush("#DCE2EA"));

            settings.MayFinderStyle="Dark";settings.PanelWidth=720;settings.ReduceMotion=false;app.ChangeSettings();
            summary=await ShowFull();var atmosphere=Require<WeatherAtmosphere>(summary,"WeatherAtmosphere:Full");
            check("Storm particles animate with normal motion in the full view",Motion.Enabled&&atmosphere.IsAnimated);
            var compactAnimated=await ShowCompact();
            check("Compact storm ambience animates and leaving the full panel stops its particles",
                Require<WeatherAtmosphere>(compactAnimated,"WeatherAtmosphere:Compact").IsAnimated&&!atmosphere.IsAnimated);
            settings.ReduceMotion=true;app.ChangeSettings();summary=await ShowFull();
            atmosphere=Require<WeatherAtmosphere>(summary,"WeatherAtmosphere:Full");
            check("Reduced motion stops full weather particles while the summary is visible",!atmosphere.IsAnimated);
            var compactReduced=await ShowCompact();
            check("Reduced motion keeps compact weather particles and artwork static",
                !Require<WeatherAtmosphere>(compactReduced,"WeatherAtmosphere:Compact").IsAnimated&&
                !Require<WeatherArtwork>(compactReduced,"WeatherArtwork:Compact").RenderTransform.HasAnimatedProperties);

            settings.PanelAutoHeight=true;settings.PanelWidth=320;app.ChangeSettings();await ShowFull();
            summary=await WaitFor<FrameworkElement>("WeatherSummary:Full",item=>item.ActualWidth>=680);
            check("Automatic island sizing uses the wider two-panel weather summary on the test display",
                summary.ActualWidth>=680&&Forecast(summary,"Full").Length==8);
            StartVisualDiagnostics.Save(island,Path.Combine(directory,"summary-auto-layout.png"),1,UI.Brush("#161A22"));
            if(Environment.GetCommandLineArgs().Contains("--weather-uia-probe"))
            {
                var hwnd=new WindowInteropHelper(island).Handle;
                File.WriteAllText(Path.Combine(directory,"weather-uia-ready.json"),JsonSerializer.Serialize(new{Process=Environment.ProcessId,Hwnd=hwnd.ToInt64()}));
                await Task.Delay(6900);
            }
        }
        finally
        {
            File.WriteAllText(Path.Combine(directory,"weather-provider-requests.json"),JsonSerializer.Serialize(Requests));
            island.Collapse();
        }

        void SaveCompact(FrameworkElement compact,string file)
        {
            // Render the whole native host before cropping. Rendering the
            // centered child in isolation retains its parent visual offset.
            island.UpdateLayout();
            var bounds=compact.TransformToAncestor(island).TransformBounds(new Rect(compact.RenderSize));
            var image=new RenderTargetBitmap((int)Math.Ceiling(island.ActualWidth),(int)Math.Ceiling(island.ActualHeight),96,96,PixelFormats.Pbgra32);
            if(!new Rect(0,0,image.PixelWidth,image.PixelHeight).Contains(bounds))
                throw new InvalidOperationException("The compact weather tile is outside its native host.");
            image.Render(island);
            var clipped=new CroppedBitmap(image,new Int32Rect((int)Math.Round(bounds.X),(int)Math.Round(bounds.Y),
                (int)Math.Round(bounds.Width),(int)Math.Round(bounds.Height)));
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(clipped));
            using var stream=File.Create(Path.Combine(directory,file));png.Save(stream);
        }

        async Task<FrameworkElement> ShowFull()
        {
            island.Show();island.Reveal(false);island.ShowTools("weather",false);
            return await WaitFor<FrameworkElement>("WeatherSummary:Full",item=>Find<WeatherArtwork>(item,"WeatherArtwork:Full")!=null);
        }

        async Task<FrameworkElement> ShowCompact()
        {
            island.Collapse();island.PreviewActivity();island.SelectPeek("weather");
            return await WaitFor<FrameworkElement>("WeatherSummary:Compact",item=>Find<WeatherArtwork>(item,"WeatherArtwork:Compact")!=null);
        }

        async Task<T> WaitFor<T>(string id,Func<T,bool>? ready=null) where T:FrameworkElement
        {
            for(int attempt=0;attempt<48;attempt++)
            {
                await Task.Delay(28);island.UpdateLayout();
                if(Find<T>(island,id) is {} item&&item.IsVisible&&item.ActualWidth>0&&(ready==null||ready(item)))return item;
            }
            throw new InvalidOperationException("Native weather element did not settle: "+id);
        }
        async Task Settle(){await Task.Delay(155);island.UpdateLayout();}
    }

    private static bool HasTemperature(FrameworkElement parent,int degrees,string unit)=>
        Diagnostics.Descendants(parent).OfType<TextBlock>().Any(item=>item.Text.Trim().Replace('−','-')==degrees.ToString(CultureInfo.InvariantCulture)+"°"+unit);
    private static bool ContainsUnit(FrameworkElement parent,string unit)=>
        AutomationProperties.GetName(parent).Contains("°"+unit,StringComparison.Ordinal)||
        Diagnostics.Descendants(parent).OfType<TextBlock>().Any(item=>item.Text.Contains("°"+unit,StringComparison.Ordinal));
    private static FrameworkElement[] Forecast(FrameworkElement parent,string variant)=>
        Diagnostics.Descendants(parent).OfType<FrameworkElement>().Where(item=>AutomationProperties.GetAutomationId(item)
            .StartsWith("WeatherForecast:"+variant+":",StringComparison.Ordinal)).ToArray();
    private static T? Find<T>(DependencyObject parent,string id) where T:FrameworkElement=>
        Diagnostics.Descendants(parent).OfType<T>().FirstOrDefault(item=>AutomationProperties.GetAutomationId(item)==id&&item.IsVisible);
    private static T Require<T>(DependencyObject parent,string id) where T:FrameworkElement=>
        Find<T>(parent,id)??throw new InvalidOperationException("Missing weather control "+id);
    private static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
}
