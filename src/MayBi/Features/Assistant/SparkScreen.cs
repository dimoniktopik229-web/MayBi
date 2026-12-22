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
}

internal enum SparkFace { Calm,Notice,Ready,Alarm }

// What the small CRT shows now. Any count replaces the eyes; Alarm draws the warning sign.
internal readonly record struct SparkScreen(SparkFace Face,int Notices=0,int Alerts=0)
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

// Colored eyes first, then the counts; while something stays unread the counts
// return for a few seconds twice a minute, so Spark still looks like Spark.
internal sealed class SparkScreenSchedule
{
    internal const int FaceMs=10000,CountsFromMs=4000,CountsUntilMs=10000,RepeatMs=30000;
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
    private void InitializeSparkScreen(){sparkLastNotice=app.Notifications.History.FirstOrDefault();app.Notifications.Changed+=SparkNoticesChanged;}
    private void CleanupSparkScreen()=>app.Notifications.Changed-=SparkNoticesChanged;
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
        closedAssistant.Screen=peekAssistant.Screen=on?sparkScreen.At(Environment.TickCount64,app.Settings,SparkScreens.Count(app.Notifications.History)):default;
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
        var number=SparkNumber(value,9);double px=radius*(number.Length==1?.25:.2);
        DrawSparkNumber(dc,contrast?SystemColors.WindowBrush:sparkBadgeText,number,center.X-SparkNumberWidth(number,px)/2,center.Y-2.5*px,px);
    }
    // Positions are the approved mockup's, in the CRT's 34 x 26.6 area around (50, 48).
    private static void DrawSparkScreen(DrawingContext dc,SparkScreen shown,bool small)
    {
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
