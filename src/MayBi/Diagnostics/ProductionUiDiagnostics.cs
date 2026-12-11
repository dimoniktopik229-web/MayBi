using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Runs only in an isolated diagnostic profile. No device, location or provider request.
internal static class ProductionUiDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check,bool weatherOnly=false)
    {
        var s=app.Settings;island.Hide();
        if(!weatherOnly)
        {
            string language=s.UiLanguage;double textScale=s.AccessibilityTextScale;bool contrast=s.AccessibilityHighContrast;
            try
            {
                foreach(string code in new[]{"en","ru","es","id"})foreach(double scale in new[]{1d,1.5})
                {
                    s.UiLanguage=code;s.AccessibilityTextScale=scale;s.AccessibilityHighContrast=scale==1.5;Localization.Configure(s);UI.ApplyControlTheme(s);
                    var window=new SettingsWindow(app){ShowActivated=false,Width=600,Height=650};
                    try
                    {
                        window.Show();Diagnostics.NavigateSettings(window,"Application");await Task.Delay(70);window.UpdateLayout();
                        check($"Production UI localized Settings {code}/{scale}",window.Title==Localization.Text("MayBi · Settings") && Diagnostics.CurrentSettingsCategory(window)=="Application");
                        var form=Diagnostics.Descendants(window).OfType<ScrollViewer>().Single(v=>AutomationProperties.GetName(v)==Localization.Text("Settings form viewport"));
                        check($"Production UI General usable viewport {code}/{scale}",form.ActualWidth>=300 && form.ActualHeight>=80);
                        window.OpenSettingsSearchResult(new("Interface language","Application","Language & accessibility","general-control:language",""));
                        await Task.Delay(40);window.UpdateLayout();
                        var lang=Diagnostics.Descendants(window).OfType<ComboBox>().Single(c=>UI.Identity(c)=="general-control:language");
                        var editor=Diagnostics.Descendants(window).OfType<ScrollViewer>().Single(v=>UI.Identity(v)=="settings-editor-viewport");
                        lang.BringIntoView();await Task.Delay(20);window.UpdateLayout();
                        var bounds=lang.TransformToAncestor(editor).TransformBounds(new Rect(lang.RenderSize));
                        check($"Production UI language control is reachable and keyboard accessible {code}/{scale}",lang.IsEnabled && lang.Focusable && lang.IsTabStop && bounds.Left>=-.5 && bounds.Right<=editor.ActualWidth+.5 && bounds.Top>=-.5 && bounds.Bottom<=editor.ActualHeight+.5);
                        Capture(window,$"production-settings-{code}-{scale:0.0}");
                        var sample=UI.Caption("Scale once",12);var host=new Window{Content=sample,Width=240,Height=100,ShowActivated=false};
                        try
                        {
                            host.Show();await Task.Delay(10);double once=sample.FontSize;host.Content=null;host.Content=sample;await Task.Delay(10);
                            check($"Production UI text is scaled exactly once on reload {code}/{scale} (once={once}, current={sample.FontSize}, configured={Accessibility.TextScale}, loaded={sample.IsLoaded}, source={DependencyPropertyHelper.GetValueSource(sample,TextBlock.FontSizeProperty).BaseValueSource})",Math.Abs(once-12*scale)<.01 && Math.Abs(sample.FontSize-once)<.01);
                            check($"Production UI high contrast follows preference {code}/{scale} (foreground={sample.Foreground}, expected={SystemColors.WindowTextBrush}, enabled={Accessibility.HighContrast})",!s.AccessibilityHighContrast || Accessibility.HighContrast && sample.Foreground==SystemColors.WindowTextBrush);
                        }
                        finally{host.Close();}
                    }
                    finally{window.Close();}
                }
            }
            finally{s.UiLanguage=language;s.AccessibilityTextScale=textScale;s.AccessibilityHighContrast=contrast;Localization.Configure(s);UI.ApplyControlTheme(s);}
        }

        s.ReduceMotion=false;s.PanelAutoHeight=false;s.PanelScale=1;s.PanelPadding=26;s.PanelMaxHeight=417;s.HideFullscreen=s.HideMaximized=s.AlwaysTucked=false;s.SmartActivities=false;
        s.WeatherCity="Synthetic forecast";s.WeatherLatitude=0;s.WeatherLongitude=0;s.Widgets.Single(w=>w.Id=="weather").Enabled=true;
        foreach(var state in new[]{(Name:"day",Day:true,Code:0),(Name:"night",Day:false,Code:0),(Name:"rain",Day:true,Code:63)})
        {
            var now=DateTimeOffset.UtcNow;
            var start=now.UtcDateTime.Date.AddHours(now.UtcDateTime.Hour+1);
            var weather=new WeatherSnapshot{Key=WeatherService.Key(s),Updated=now,Temperature=26,FeelsLike=28,High=30,Low=22,Humidity=65,Wind=8,
                RainChance=state.Code==63?80:10,Day=state.Day,Code=state.Code,
                Hours=Enumerable.Range(0,7).Select(i=>new WeatherHour{Time=start.AddHours(i).ToString("HH:mm"),Stamp=start.AddHours(i).ToString("yyyy-MM-dd'T'HH:mm",System.Globalization.CultureInfo.InvariantCulture),
                    Temperature=25+i%3,Day=state.Day,Code=state.Code}).ToList()};
            typeof(WeatherService).GetProperty(nameof(WeatherService.Cached),BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(app.Weather,weather);
            foreach(double width in new[]{526d,300d})
            {
                s.PanelWidth=width;app.ChangeSettings();island.Show();island.Reveal(false);island.ShowTools("weather",false);await Task.Delay(300);island.UpdateLayout();
                var view=Diagnostics.Descendants(island).OfType<WeatherView>().Single(v=>v.IsVisible);
                var scroll=(ScrollViewer)typeof(OverlayWindow).GetField("scroll",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(island)!;
                var lastHour=Diagnostics.Descendants(view).OfType<Button>().Single(button=>AutomationProperties.GetAutomationId(button)=="WeatherForecast:Full:7");
                check($"Production UI forecast keeps readable hours inside the panel width {state.Name}/{width}",
                    island.PaintedWidth<=width+1&&scroll.ScrollableWidth<1&&lastHour.ActualWidth>=46&&view.ActualHeight>120);
                Rect bounds=Rect.Empty;
                for(int attempt=0;attempt<15;attempt++)
                {
                    lastHour=Diagnostics.Descendants(view).OfType<Button>().Single(button=>AutomationProperties.GetAutomationId(button)=="WeatherForecast:Full:7");
                    lastHour.BringIntoView();
                    await Task.Delay(35);island.UpdateLayout();
                    bounds=lastHour.TransformToAncestor(scroll).TransformBounds(new Rect(lastHour.RenderSize));
                    if(bounds.Top>=-2&&bounds.Bottom<=scroll.ActualHeight+2)break;
                }
                check($"Production UI final forecast hour is reachable by vertical layout or scrolling {state.Name}/{width}",
                    lastHour.IsVisible&&bounds.Top>=-2&&bounds.Bottom<=scroll.ActualHeight+2);
                var art=Diagnostics.Descendants(view).OfType<WeatherArtwork>().Single(a=>a.IsVisible&&AutomationProperties.GetAutomationId(a)=="WeatherArtwork:Full");
                var atmosphere=Diagnostics.Descendants(view).OfType<WeatherAtmosphere>().SingleOrDefault(a=>a.IsVisible);
                bool WeatherAnimated()=>art.RenderTransform.HasAnimatedProperties||atmosphere?.IsAnimated==true;
                check($"Production UI weather motion remains active {state.Name}/{width}",!Motion.Enabled||WeatherAnimated());
                Capture(island,$"production-weather-{state.Name}-{width}");
                island.Hide();await Task.Delay(20);check($"Production UI hidden weather releases animation {state.Name}/{width}",!WeatherAnimated());
            }
        }
        check("Production UI weather uses only synthetic cached data",app.Weather.LastAttempt==default);
        check("Production UI never starts voice or desktop sharing",!app.Assistant.VoiceConnected && !app.Assistant.Desktop.Sharing);

        void Capture(FrameworkElement element,string name)
        {
            element.UpdateLayout();var image=new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth),(int)Math.Ceiling(element.ActualHeight),96,96,PixelFormats.Pbgra32);image.Render(element);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));using var file=File.Create(Path.Combine(directory,name+".png"));encoder.Save(file);
        }
    }
}
