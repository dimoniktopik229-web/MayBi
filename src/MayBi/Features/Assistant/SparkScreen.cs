using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

public sealed partial class Settings
{
    // Spark's eyes take the color of what just happened.
    public bool PetEyesFollowEvents {get;set;}=true;
    // Unread notices and system alerts take turns with the eyes on Spark's screen.
    public bool PetScreenCounts {get;set;}=true;
    // The weather takes the place of the eyes for a few seconds now and then.
    public bool PetScreenWeather {get;set;}=true;
    // Also "rain is coming", drawn with an arrow in front of the cloud.
    public bool PetScreenForecast {get;set;}=true;
    // One of SparkWeathers.Often.
    public string PetScreenWeatherOften {get;set;}="Sometimes";
}

internal enum SparkWeather { None,Sun,Cloud,Rain,Snow,Storm,RainSoon }
internal enum SparkFace { Calm,Notice,Ready,Alarm }

// What the small CRT shows now. Any count replaces the eyes; Alarm draws the warning sign.
internal readonly record struct SparkScreen(SparkFace Face,int Notices=0,int Alerts=0,SparkWeather Weather=SparkWeather.None,int Frame=0)
{
    internal bool ShowsCounts=>Notices>0||Alerts>0;
}

internal static class SparkScreens
{
    // Pictures for the settings page, in the order of the approved mockup.
    internal static readonly (string Id,SparkScreen Screen)[] Examples=
    [
        ("Calm",new(SparkFace.Calm)),("Notice",new(SparkFace.Notice)),("Ready",new(SparkFace.Ready)),("Alarm",new(SparkFace.Alarm)),
        ("Counts",new(SparkFace.Calm,3)),("CountsAndSystem",new(SparkFace.Calm,3,1))
    ];
    internal static AssistantOrb Picture(string id,double size,Settings settings)=>new()
    {
        PreviewSettings=settings,Character="Spark",PreviewMode=true,ReduceMotion=true,TrackPointerLocally=false,Width=size,Height=size,
        Screen=Examples.First(example=>example.Id==id).Screen
    };
    internal static bool IsAlert(string kind)=>kind is "smart-warning" or "failure" or "updates";
    internal static SparkFace FaceFor(string kind)=>kind switch
    {
        "smart-warning" or "failure"=>SparkFace.Alarm,
        "downloads" or "timer" or "focus" or "event-complete"=>SparkFace.Ready,
        _=>SparkFace.Notice
    };
    internal static (int Notices,int Alerts) Count(IEnumerable<NoticeEntry> history)
    {
        int notices=0,alerts=0;
        foreach(var entry in history)if(!entry.Read&&entry.SnoozedUntil==null){if(IsAlert(entry.Notice.Kind))alerts++;else notices++;}
        return (notices,alerts);
    }
}

internal static class SparkWeathers
{
    internal static readonly string[] Often=["Rare","Sometimes","Often"];
    // Pictures for the settings page, in the order of the approved mockup.
    internal static readonly SparkWeather[] Examples=[SparkWeather.Sun,SparkWeather.Cloud,SparkWeather.Rain,SparkWeather.Snow,SparkWeather.Storm,SparkWeather.RainSoon];
    internal static AssistantOrb Picture(SparkWeather weather,double size,Settings settings)=>new()
    {
        PreviewSettings=settings,Character="Spark",PreviewMode=true,ReduceMotion=true,TrackPointerLocally=false,Width=size,Height=size,
        Screen=new(SparkFace.Calm,Weather:weather)
    };
    internal static long Pause(string often)=>often switch{"Rare"=>15*60000L,"Often"=>2*60000L,_=>5*60000L};
    // There is no picture for a clear night: a sun at night would be wrong, so the eyes simply stay.
    internal static SparkWeather Now(WeatherSnapshot data)=>data.Code switch
    {
        0 or 1=>data.Day?SparkWeather.Sun:SparkWeather.None,
        >=71 and <=77 or 85 or 86=>SparkWeather.Snow,
        >=95=>SparkWeather.Storm,
        >=51=>SparkWeather.Rain,
        _=>SparkWeather.Cloud
    };
    internal static SparkWeather[] Shown(WeatherSnapshot data,DateTimeOffset now,bool forecast)
    {
        var current=Now(data);bool soon=forecast&&RainWarning.Coming(data,now)!=null;
        return new[]{current,soon?SparkWeather.RainSoon:SparkWeather.None}.Where(weather=>weather!=SparkWeather.None).ToArray();
    }
}

// Colored eyes first, then the counts; while something stays unread the counts
// return for a few seconds twice a minute, so Spark still looks like Spark.
internal sealed class SparkScreenSchedule
{
    internal const int FaceMs=10000,CountsFromMs=4000,CountsUntilMs=10000,RepeatMs=30000;
    internal const int WeatherMs=3200,WeatherFrameMs=160;
    // Weather waits for its own part of the half minute, so it never meets the counts.
    private const int WeatherFromMs=14000,WeatherLatestMs=24000;
    private long weatherAt=long.MinValue;
    internal bool WeatherDue(long now,Settings settings)=>weatherAt==long.MinValue||now-weatherAt>=SparkWeathers.Pause(settings.PetScreenWeatherOften);
    internal SparkScreen WeatherAt(long now,Settings settings,SparkWeather[] weather,bool still)
    {
        if(!settings.PetScreenWeather||weather.Length==0)return default;
        long shown=now-weatherAt,turn=Math.Max(0,now-anchor)%RepeatMs;
        if(WeatherDue(now,settings))
        {
            if(turn<WeatherFromMs||turn>WeatherLatestMs)return default;
            weatherAt=now;shown=0;
        }
        int part=(int)Math.Min(int.MaxValue,shown/WeatherMs);
        return part<weather.Length?new(SparkFace.Calm,Weather:weather[part],Frame:still?0:(int)(shown%WeatherMs/WeatherFrameMs)):default;
    }
    private SparkFace face;
    private long anchor;
    internal void Arrived(string kind,long now){face=SparkScreens.FaceFor(kind);anchor=now;}
    internal SparkScreen At(long now,Settings settings,(int Notices,int Alerts) unread)
    {
        long elapsed=Math.Max(0,now-anchor),turn=elapsed%RepeatMs;
        if(settings.PetScreenCounts&&(unread.Notices>0||unread.Alerts>0)&&turn>=CountsFromMs&&turn<CountsUntilMs)
            return new(SparkFace.Calm,unread.Notices,unread.Alerts);
        return new(settings.PetEyesFollowEvents&&elapsed<FaceMs?face:SparkFace.Calm);
    }
}

public sealed partial class OverlayWindow
{
    private readonly SparkScreenSchedule sparkScreen=new();
    private NoticeEntry? sparkLastNotice;
    // Runs only during the few seconds the weather is on the screen: drops, flakes and lightning move.
    private readonly System.Windows.Threading.DispatcherTimer sparkWeatherTick=new(){Interval=TimeSpan.FromMilliseconds(SparkScreenSchedule.WeatherFrameMs)};
    private SparkScreen SparkWeatherScreen()
    {
        var s=app.Settings;
        if(!s.PetScreenWeather||s.PetCharacter!="Spark"||app.WindowsSessionLocked||!(closedAssistant.IsVisible||peekAssistant.IsVisible))return default;
        return app.Weather?.Saved(s) is {} data?sparkScreen.WeatherAt(Environment.TickCount64,s,SparkWeathers.Shown(data,DateTimeOffset.UtcNow,s.PetScreenForecast),!Motion.Enabled||s.ReduceMotion):default;
    }
    private void InitializeSparkScreen(){sparkLastNotice=app.Notifications.History.FirstOrDefault();app.Notifications.Changed+=SparkNoticesChanged;sparkWeatherTick.Tick+=(_,_)=>RefreshSparkScreen();}
    private void CleanupSparkScreen(){app.Notifications.Changed-=SparkNoticesChanged;sparkWeatherTick.Stop();}
    private void SparkNoticesChanged()
    {
        if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(SparkNoticesChanged);return;}
        var newest=app.Notifications.History.FirstOrDefault();
        // Removing or restoring a row can also change the first one: only a fresh arrival counts.
        if(newest!=null&&!ReferenceEquals(newest,sparkLastNotice)&&DateTimeOffset.UtcNow-newest.At<TimeSpan.FromSeconds(3)&&!SparkScreenQuiet)
            sparkScreen.Arrived(newest.Notice.Kind,Environment.TickCount64);
        sparkLastNotice=newest;RefreshSparkScreen();
    }
    internal void DiagnosticSparkScreen(SparkScreen shown)=>closedAssistant.Screen=peekAssistant.Screen=shown;
    private bool SparkScreenQuiet=>app.Settings.NotificationDelivery=="Off"||NotificationPolicy.Quiet(app.Settings,DateTimeOffset.UtcNow);
    private void RefreshSparkScreen()
    {
        bool on=app.Settings.PetCharacter=="Spark"&&!SparkScreenQuiet&&(app.Settings.PetEyesFollowEvents||app.Settings.PetScreenCounts);
        var shown=on?sparkScreen.At(Environment.TickCount64,app.Settings,SparkScreens.Count(app.Notifications.History)):default;
        if(shown==default)shown=SparkWeatherScreen();
        closedAssistant.Screen=peekAssistant.Screen=shown;
        if(shown.Weather==SparkWeather.None)sparkWeatherTick.Stop();else if(!sparkWeatherTick.IsEnabled)sparkWeatherTick.Start();
    }
}

internal sealed partial class AssistantOrb
{
    private SparkScreen screen;
    internal SparkScreen Screen {get=>screen;set{if(screen==value)return;screen=value;InvalidateVisual();}}
    private static readonly Brush sparkBlue=Ink("#7FB6FF"),sparkGreen=Ink("#7FE0A0"),sparkAlarm=Ink("#FF6F61"),sparkNoticeBadge=Ink("#F2A07C"),sparkSystemBadge=Ink("#FF8D7E"),sparkBadgeText=Ink("#2A150C");
    private static readonly string[] sparkBell=["0011100","0111110","0111110","0111110","1111111","0001000"];
    private static readonly string[] sparkWarning=["00000100000","00001110000","00001010000","00011011000","00011011000","00111011100","00111111100","01111011110","11111111111"];
    private static readonly string[][] sparkDigits=
    [
        ["111","101","101","101","111"],["010","110","010","010","111"],["111","001","111","100","111"],["111","001","111","001","111"],["101","101","111","001","001"],
        ["111","100","111","001","111"],["111","100","111","101","111"],["111","001","010","010","010"],["111","101","111","101","111"],["111","101","111","001","111"]
    ];
    private static readonly string[] sparkPlus=["000","010","111","010","000"];
    private static readonly string[] sparkCloud=["000011110000","000111111000","011111111110","111111111111","111111111111","011111111110"];
    private static readonly string[] sparkSun=["00000100000","01000000010","00001110000","00011111000","10011111001","00011111000","00001110000","01000000010","00000100000"];
    private static readonly string[] sparkBolt=["00000110000","00001100000","00011111000","00000110000","00001100000"];
    private static readonly string[] sparkForecast=["1100","0110","0011","0110","1100"];
    // The same drops and flakes, one row lower in every next picture.
    private static readonly string[][] sparkDrops=Falling("010001000100","010001000100","000100010000","000100010000"),sparkFlakes=Falling("010000100001","000100000100","010000100001","000000000000");
    private static string[][] Falling(params string[] rows)=>Enumerable.Range(0,rows.Length).Select(shift=>rows.Select((_,row)=>rows[(row-shift+rows.Length)%rows.Length]).ToArray()).ToArray();
    private static readonly Brush sparkCloudInk=Ink("#DDE6F2"),sparkStormInk=Ink("#AEB9CC"),sparkSunInk=Ink("#FFC64D"),sparkRainInk=Ink("#63B4FF"),sparkSnowInk=Ink("#FFFFFF"),sparkBoltInk=Ink("#FFD24A");
    // Pixel pictures of the approved mockup, in the same CRT area as the counts.
    private static void DrawSparkWeather(DrawingContext dc,SparkWeather weather,int frame)
    {
        const double px=1.75,left=50-6*px,top=38.3;
        void Pixels(Brush ink,string[] rows,double x,double y,double size)=>SparkPixels(dc,Accessibility.HighContrast?SystemColors.WindowTextBrush:ink,rows,x,y,size);
        switch(weather)
        {
            case SparkWeather.Sun:Pixels(sparkSunInk,sparkSun,50-5.5*2.1,48-4.5*2.1,2.1);break;
            case SparkWeather.Cloud:Pixels(sparkSunInk,sparkSun,49.2,36.2,px);Pixels(sparkCloudInk,sparkCloud,left-1.5,45.2,px);break;
            case SparkWeather.Rain:Pixels(sparkCloudInk,sparkCloud,left,top,px);Pixels(sparkRainInk,sparkDrops[frame%4],left,top+6.8*px,px);break;
            case SparkWeather.Snow:Pixels(sparkCloudInk,sparkCloud,left,top,px);Pixels(sparkSnowInk,sparkFlakes[frame/2%4],left,top+7*px,px);break;
            case SparkWeather.Storm:
                Pixels(sparkStormInk,sparkCloud,left,top,px);
                if(frame%10 is not (4 or 6 or 7))Pixels(sparkBoltInk,sparkBolt,left+.5*px,top+5.2*px,px);
                break;
            case SparkWeather.RainSoon:
                Pixels(sparkNoticeBadge,sparkForecast,35.8,44.2,1.6);
                dc.PushTransform(new MatrixTransform(.72,0,0,.72,21.5,13.4));DrawSparkWeather(dc,SparkWeather.Rain,frame);dc.Pop();
                break;
        }
    }
    // Below this size a badge would be two pixels wide, so plain large digits are drawn instead.
    internal const double SparkBadgeSize=40;
    private static Brush SparkFaceInk(SparkFace face)=>face switch{SparkFace.Notice=>sparkBlue,SparkFace.Ready=>sparkGreen,SparkFace.Alarm=>sparkAlarm,_=>sparkAmber};
    private static readonly Dictionary<string[],Geometry> sparkGlyphs=new(ReferenceEqualityComparer.Instance);
    // One geometry per glyph: separate rows would leave hairlines between scaled pixels.
    private static Geometry SparkGlyph(string[] rows)
    {
        if(sparkGlyphs.TryGetValue(rows,out var known))return known;
        var shape=new StreamGeometry{FillRule=FillRule.Nonzero};
        using(var path=shape.Open())for(int row=0;row<rows.Length;row++)for(int from=0;from<rows[row].Length;from++)
        {
            if(rows[row][from]!='1')continue;
            int to=from+1;while(to<rows[row].Length&&rows[row][to]=='1')to++;
            path.BeginFigure(new(from,row),true,true);path.PolyLineTo([new(to,row),new(to,row+1),new(from,row+1)],false,false);from=to;
        }
        shape.Freeze();return sparkGlyphs[rows]=shape;
    }
    private static void SparkPixels(DrawingContext dc,Brush ink,string[] rows,double x,double y,double px)
    {dc.PushTransform(new MatrixTransform(px,0,0,px,x,y));dc.DrawGeometry(ink,null,SparkGlyph(rows));dc.Pop();}
    private static string[][] SparkNumber(int value,int limit)
    {
        if(value>limit)return limit<10?[sparkDigits[9],sparkPlus]:[sparkDigits[9],sparkDigits[9]];
        return value.ToString(System.Globalization.CultureInfo.InvariantCulture).Select(c=>sparkDigits[c-'0']).ToArray();
    }
    private static double SparkNumberWidth(string[][] number,double px)=>(number.Length*4-1)*px;
    private static void DrawSparkNumber(DrawingContext dc,Brush ink,string[][] number,double x,double y,double px)
    {foreach(var digit in number){SparkPixels(dc,ink,digit,x,y,px);x+=4*px;}}
    private static void DrawSparkBadge(DrawingContext dc,Brush fill,int value,Point center,double radius)
    {
        bool contrast=Accessibility.HighContrast;
        dc.DrawEllipse(contrast?SystemColors.WindowTextBrush:fill,null,center,radius,radius);
        var number=new FormattedText(value>9?"9+":value.ToString(System.Globalization.CultureInfo.InvariantCulture),System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal),radius*(value>9?1.15:1.5),contrast?SystemColors.WindowBrush:sparkBadgeText,1);
        dc.DrawText(number,new(center.X-number.Width/2,center.Y-number.Height/2));
    }
    // Positions are the approved mockup's, in the CRT's 34 x 26.6 area around (50, 48).
    private static void DrawSparkScreen(DrawingContext dc,SparkScreen shown,bool small)
    {
        if(shown.Weather!=SparkWeather.None){DrawSparkWeather(dc,shown.Weather,shown.Frame);return;}
        bool contrast=Accessibility.HighContrast;
        Brush amber=contrast?SystemColors.WindowTextBrush:sparkAmber,red=contrast?SystemColors.WindowTextBrush:sparkSystemBadge;
        if(!shown.ShowsCounts){SparkPixels(dc,contrast?SystemColors.WindowTextBrush:sparkAlarm,sparkWarning,39.5,38.6,1.9);return;}
        bool both=shown.Notices>0&&shown.Alerts>0;
        if(both&&!small)
        {
            SparkPixels(dc,amber,sparkBell,36,45,1.35);DrawSparkBadge(dc,sparkNoticeBadge,shown.Notices,new(47,42.5),4);
            SparkPixels(dc,red,sparkWarning,52.6,45.2,.92);DrawSparkBadge(dc,sparkSystemBadge,shown.Alerts,new(63,42.5),3.4);return;
        }
        if(both)
        {
            SparkPixels(dc,amber,sparkBell,34.6,44.5,1.15);DrawSparkNumber(dc,amber,SparkNumber(Math.Min(9,shown.Notices),9),43.6,43.7,1.7);
            SparkPixels(dc,red,sparkWarning,51.2,44.6,.75);DrawSparkNumber(dc,red,SparkNumber(Math.Min(9,shown.Alerts),9),60.3,43.7,1.7);return;
        }
        bool system=shown.Alerts>0;int count=system?shown.Alerts:shown.Notices;Brush ink=system?red:amber;string[] icon=system?sparkWarning:sparkBell;
        if(!small)
        {
            SparkPixels(dc,ink,icon,system?36:37.5,system?41.5:42,system?1.35:1.7);DrawSparkBadge(dc,system?sparkSystemBadge:sparkNoticeBadge,count,new(57,44.5),5.2);return;
        }
        var number=SparkNumber(count,99);double iconPx=system?1.2:1.85,digit=number.Length==1?2.4:1.9,iconWidth=icon[0].Length*iconPx,width=iconWidth+2+SparkNumberWidth(number,digit),x=50-width/2;
        SparkPixels(dc,ink,icon,x,48-icon.Length*iconPx/2,iconPx);DrawSparkNumber(dc,ink,number,x+iconWidth+2,48-2.5*digit,digit);
    }
}
