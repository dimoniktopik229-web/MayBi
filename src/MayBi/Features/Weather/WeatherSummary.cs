using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
namespace MayBi;
// Pure presentation shared by the live panel, hover card and settings preview. No network or writes.
internal sealed class WeatherSummary : UserControl
{
    private readonly Settings settings;
    private readonly bool compact;
    private readonly Grid board=new();
    private readonly Border hero=new(),forecast=new();
    private readonly UniformGrid hourGrid=new();
    private readonly List<Button> hourButtons=new();
    private WeatherSnapshot? snapshot;
    private List<WeatherHour> hours=new();
    private string city="",selectedStamp="";
    private bool wide;
    private bool narrow;
    private WeatherAtmosphere? atmosphere;
    internal int SelectedHour {get;private set;}
    private string Variant=>compact?"Compact":"Full";
    private static readonly LinearGradientBrush ForecastBar=CreateForecastBar();
    private static LinearGradientBrush CreateForecastBar()
    {
        var brush=new LinearGradientBrush(Color.FromRgb(134,175,186),Color.FromRgb(66,97,116),90);
        brush.Freeze();
        return brush;
    }
    private Brush Ink=>Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#F7FBFF");
    private Brush Quiet=>Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#D8E7F1");
    internal WeatherSummary(Settings settings,bool compact=false)
    {
        this.settings=settings;this.compact=compact;
        AutomationProperties.SetAutomationId(this,"WeatherSummary:"+Variant);
        AutomationProperties.SetAutomationId(hero,"WeatherHero:"+Variant);
        AutomationProperties.SetName(this,Localization.Text(compact?"Compact weather widget":"Weather summary"));
        board.Children.Add(hero);if(!compact)board.Children.Add(forecast);Content=board;
        if(compact){Height=125;MaxWidth=275;HorizontalAlignment=HorizontalAlignment.Stretch;}
        SizeChanged+=(_,_)=>ArrangeBoard();ArrangeBoard();
    }
    internal void Update(WeatherSnapshot? data,string city,DateTimeOffset? now=null)
    {
        snapshot=data;this.city=city;
        hours=data==null?new():WeatherSchedule.Upcoming(data,now??DateTimeOffset.UtcNow,7);
        if(data!=null)hours.Insert(0,new WeatherHour{Time=Localization.Text("Now"),Temperature=data.Temperature,Code=data.Code,Day=data.Day,RainChance=data.RainChance});
        SelectedHour=selectedStamp.Length==0?0:hours.FindIndex(hour=>hour.Stamp==selectedStamp);
        if(SelectedHour<0){SelectedHour=0;selectedStamp="";}
        RenderHero();RenderForecast();ArrangeBoard();
    }
    internal void SelectHour(int index)
    {
        if(index < -1 || index>=hours.Count)return;
        bool restoreFocus=hourButtons.Any(button=>button.IsKeyboardFocusWithin);
        SelectedHour=Math.Max(0,index);selectedStamp=index<=0?"":hours[index].Stamp;
        RenderHero();RenderForecast();
        if(restoreFocus && hourButtons.Count>SelectedHour)hourButtons[SelectedHour].Focus();
    }
    private static string ConditionLabel(int code,bool day)=>day&&code==0?Localization.Text("Sunny"):WeatherService.Condition(code);
    private string Degrees(double value)=>value.ToString("0",Localization.DisplayCulture)+(settings.WeatherUnits=="Fahrenheit"?"°F":"°C");
    private static TextBlock Label(string text,double size,Brush ink)
    {var result=UI.Text(text,size,ink);result.TextWrapping=TextWrapping.NoWrap;result.TextTrimming=TextTrimming.CharacterEllipsis;return result;}
    private static void Identify(DependencyObject element,string id,string name)
    {AutomationProperties.SetAutomationId(element,id);AutomationProperties.SetName(element,name);}
    internal void RefreshMotion()
    {if(atmosphere!=null){atmosphere.ReduceMotion=settings.ReduceMotion;atmosphere.RefreshMotion();}}
    private void RenderHero()
    {
        atmosphere=null;
        hero.CornerRadius=new(compact?13:20);hero.BorderThickness=new(1);hero.BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#22FFFFFF");
        var scene=new Grid();ThemeInk.SetTone(scene,Tone.Fixed);hero.Child=scene;
        if(snapshot==null)
        {
            if(Accessibility.HighContrast)hero.Background=SystemColors.WindowBrush;else hero.SetResourceReference(Border.BackgroundProperty,"ControlFill");
            var empty=IslandPages.Empty("weather",Localization.Text("Choose a city in Weather"));empty.VerticalAlignment=VerticalAlignment.Center;empty.Margin=new(8);scene.Children.Add(empty);return;
        }
        var data=snapshot;var selected=SelectedHour>0?hours[SelectedHour]:null;
        int code=selected?.Code??data.Code;bool day=selected?.Day??data.Day;
        double temp=selected?.Temperature??data.Temperature;
        if(!Accessibility.HighContrast)
        {
            scene.Children.Add(new WeatherSky{Code=code,Day=day});
            atmosphere=new WeatherAtmosphere(code,compact,settings.ReduceMotion);
            Identify(atmosphere,"WeatherAtmosphere:"+Variant,"");scene.Children.Add(atmosphere);
        }
        else hero.Background=SystemColors.WindowBrush;
        var panel=new Grid{Margin=compact?new(12,9,12,9):new(20,20,20,14)};
        panel.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});panel.RowDefinitions.Add(new(){Height=GridLength.Auto});scene.Children.Add(panel);
        var top=new Grid();top.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});top.ColumnDefinitions.Add(new(){Width=new GridLength(compact?50:narrow?85:126)});panel.Children.Add(top);
        var readings=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        string time=selected==null?Localization.Text("Now"):selected.Time;
        var place=Label((city.Length>0?city:Localization.Text("Weather"))+" · "+time,compact?10:13,Quiet);place.FontWeight=FontWeights.SemiBold;place.ToolTip=city;readings.Children.Add(place);
        var temperature=Label(Degrees(temp),compact?25:narrow?52:72,Ink);temperature.FontWeight=FontWeights.SemiBold;temperature.Margin=new(0,compact?2:9,0,0);
        var condition=Label(ConditionLabel(code,day),compact?11:20,Ink);condition.FontWeight=compact?FontWeights.Normal:FontWeights.SemiBold;condition.Margin=new(0,compact?0:6,0,0);condition.ToolTip=ConditionLabel(code,day);
        if(!compact){condition.TextWrapping=TextWrapping.Wrap;condition.TextTrimming=TextTrimming.None;condition.MaxHeight=54;}
        if(compact)
        {
            var headline=new Grid();
            headline.ColumnDefinitions.Add(new(){Width=GridLength.Auto});headline.ColumnDefinitions.Add(new());
            condition.Margin=new(6,4,0,0);
            condition.VerticalAlignment=VerticalAlignment.Center;
            Grid.SetColumn(condition,1);headline.Children.Add(temperature);headline.Children.Add(condition);readings.Children.Add(headline);
        }
        else
        {
            readings.Children.Add(temperature);
            readings.Children.Add(condition);
        }
        if(!compact && selected==null){var feels=Label(Localization.Format("Feels like {0}",Degrees(data.FeelsLike)),13,Quiet);feels.Margin=new(0,6,0,0);readings.Children.Add(feels);}
        top.Children.Add(readings);
        var art=new WeatherArtwork{Code=code,Day=day,Width=compact?42:narrow?80:126,Height=compact?42:narrow?94:150,ReduceMotion=settings.ReduceMotion,DecorativeMotion=!compact && WeatherArtwork.ConditionAsset(code) is "sun" or "overcast",VerticalAlignment=VerticalAlignment.Center};
        Identify(art,"WeatherArtwork:"+Variant,ConditionLabel(code,day));Grid.SetColumn(art,1);top.Children.Add(art);
        if(compact)
        {
            var strip=new UniformGrid{Columns=5,Rows=1,Margin=new(0,5,0,0)};
            int i=0;foreach(var hour in hours.Skip(1).Take(5))
            {
                var column=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};column.Children.Add(Label(hour.Time,9,Quiet));var value=Label(Degrees(hour.Temperature),10,Ink);value.FontWeight=FontWeights.SemiBold;value.HorizontalAlignment=HorizontalAlignment.Center;column.Children.Add(value);
                Identify(column,"WeatherForecast:Compact:"+i++,hour.Time+" · "+Degrees(hour.Temperature)+" · "+ConditionLabel(hour.Code,hour.Day));strip.Children.Add(column);
            }
            var divider=new Border{BorderBrush=UI.Brush("#46E5F3FF"),BorderThickness=new(0,1,0,0),Child=strip};Grid.SetRow(divider,1);panel.Children.Add(divider);
        }
        else
        {
            var metrics=new UniformGrid{Columns=2,Rows=2,Margin=new(0,12,0,0)};
            void Metric(string name,string value){var p=new StackPanel{Margin=new(0,0,6,10)};p.Children.Add(Label(Localization.Text(name),11,Quiet));var v=Label(value,13,Ink);v.FontWeight=FontWeights.SemiBold;v.Margin=new(0,3,0,0);p.Children.Add(v);metrics.Children.Add(p);}
            Metric(selected==null?"Wind":"Wind · now",Localization.Format("{0:0} km/h",data.Wind));Metric(selected==null?"Humidity":"Humidity · now",Localization.Format("{0:0}%",data.Humidity));Metric("Precipitation",Localization.Format("{0:0}%",selected?.RainChance??data.RainChance));Metric("Today's range",Degrees(data.Low)+" – "+Degrees(data.High));
            var divider=new Border{BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#46E5F3FF"),BorderThickness=new(0,1,0,0),Child=metrics,Margin=new(0,18,0,0)};Grid.SetRow(divider,1);panel.Children.Add(divider);
        }
        AutomationProperties.SetName(hero,(city.Length>0?city+" · ":"")+time+" · "+Degrees(temp)+" · "+ConditionLabel(code,day));
    }
    private void RenderForecast()
    {
        if(compact)return;
        hourButtons.Clear();hourGrid.Children.Clear();if(hourGrid.Parent is Panel old)old.Children.Remove(hourGrid);
        forecast.CornerRadius=new(20);forecast.Padding=new(16);forecast.BorderThickness=new(1);forecast.SetResourceReference(Border.BorderBrushProperty,"ControlBorder");forecast.SetResourceReference(Border.BackgroundProperty,"ControlFill");
        var panel=new Grid();panel.RowDefinitions.Add(new(){Height=GridLength.Auto});panel.RowDefinitions.Add(new());forecast.Child=panel;
        var title=UI.Caption("Hourly forecast",17);title.FontWeight=FontWeights.SemiBold;title.Margin=new(0,2,0,12);panel.Children.Add(title);
        if(hours.Count==0){var hint=UI.Caption("No upcoming forecast hours",12,UI.Muted);Grid.SetRow(hint,1);panel.Children.Add(hint);return;}
        Grid.SetRow(hourGrid,1);panel.Children.Add(hourGrid);
        double min=hours.Min(h=>h.Temperature),max=hours.Max(h=>h.Temperature),range=Math.Max(4,max-min);
        for(int i=0;i<hours.Count;i++)
        {
            int index=i;var hour=hours[i];bool active=SelectedHour==i;
            var button=UI.Button("",()=>SelectHour(index));button.Padding=new(3,9,3,9);button.Margin=new(1,0,1,0);button.Tag=new CornerRadius(9);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.VerticalContentAlignment=VerticalAlignment.Stretch;
            button.Background=active?UI.Brush("#30353B"):Brushes.Transparent;button.BorderBrush=active?UI.Brush("#D8E7F1"):Brushes.Transparent;button.BorderThickness=new(1);
            var column=new Grid();for(int row=0;row<4;row++)column.RowDefinitions.Add(new(){Height=row==3?new GridLength(1,GridUnitType.Star):GridLength.Auto});
            var time=Label(hour.Time,10,UI.Brush("#F2F3F5"));time.HorizontalAlignment=HorizontalAlignment.Center;column.Children.Add(time);
            var art=new WeatherArtwork{Code=hour.Code,Day=hour.Day,Width=22,Height=22,Margin=new(0,7,0,7),ReduceMotion=true,DecorativeMotion=false};Grid.SetRow(art,1);column.Children.Add(art);
            var value=Label(Degrees(hour.Temperature),12,UI.Brush("#F2F3F5"));value.FontWeight=FontWeights.SemiBold;value.HorizontalAlignment=HorizontalAlignment.Center;Grid.SetRow(value,2);column.Children.Add(value);
            var bar=new Border{Width=23,Height=30+Math.Max(0,(hour.Temperature-min)/range)*55,CornerRadius=new(5,5,2,2),Background=ForecastBar,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(0,9,0,0)};ThemeInk.SetTone(bar,Tone.Fixed);Grid.SetRow(bar,3);column.Children.Add(bar);button.Content=column;
            string name=hour.Time+" · "+Degrees(hour.Temperature)+" · "+ConditionLabel(hour.Code,hour.Day)+" · "+Localization.Format("{0:0}% rain",hour.RainChance);
            Identify(button,"WeatherForecast:Full:"+i,name);AutomationProperties.SetItemStatus(button,Localization.Text(active?"Selected":"Not selected"));button.ToolTip=name;button.PreviewKeyDown+=(_,e)=>HourKey(index,e);hourButtons.Add(button);hourGrid.Children.Add(button);
        }
        ThemeInk.Refresh(forecast);
    }
    private void HourKey(int index,KeyEventArgs e)
    {
        int next=e.Key switch{Key.Left=>Math.Max(0,index-1),Key.Right=>Math.Min(hours.Count-1,index+1),Key.Home=>0,Key.End=>hours.Count-1,_=>-1};
        if(e.Key==Key.Escape){SelectHour(-1);e.Handled=true;return;}
        if(next<0)return;
        SelectHour(next);
        hourButtons[next].Focus();
        hourButtons[next].BringIntoView();
        e.Handled=true;
    }
    private void ArrangeBoard()
    {
        if(compact)return;bool next=ActualWidth>=680;wide=next;
        bool slim=ActualWidth<(wide?740:430);if(slim!=narrow){narrow=slim;RenderHero();}
        board.ColumnDefinitions.Clear();board.RowDefinitions.Clear();
        if(wide)
        {
            board.ColumnDefinitions.Add(new(){Width=new GridLength(.88,GridUnitType.Star)});board.ColumnDefinitions.Add(new(){Width=new GridLength(1.12,GridUnitType.Star)});
            board.RowDefinitions.Add(new());Grid.SetRow(forecast,0);Grid.SetColumn(forecast,1);hero.Margin=new(0,0,6,0);forecast.Margin=new(6,0,0,0);hero.MinHeight=355;forecast.MinHeight=355;hourGrid.Columns=8;hourGrid.Rows=1;
        }
        else
        {
            board.ColumnDefinitions.Add(new());board.RowDefinitions.Add(new(){Height=GridLength.Auto});board.RowDefinitions.Add(new(){Height=GridLength.Auto});Grid.SetColumn(forecast,0);Grid.SetRow(forecast,1);hero.Margin=new(0,0,0,12);forecast.Margin=new(0);hero.MinHeight=300;forecast.MinHeight=245;hourGrid.Columns=ActualWidth<430?4:8;hourGrid.Rows=hourGrid.Columns==4?2:1;
        }
    }
}
