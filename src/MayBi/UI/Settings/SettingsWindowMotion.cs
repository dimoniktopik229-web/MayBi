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

public sealed partial class SettingsWindow
{
    // Soft windows: the preview shows a little window that can be dragged and thrown with the real engine;
    // it also shows itself off when left alone. The kinds of motion and the pauses are rare settings.
    private Grid? windowMotionStage;
    private bool windowMotionShown;

    private void ShowSoftWindows(bool on)
    {
        if(windowMotionShown==on||current!="Effects")return;
        windowMotionShown=on;ShowEffectsStage();
    }

    private Border SoftWindowsCards(Settings s)
    {
        var motion=new WindowMotionPreview(WindowMotionTuning.From(s));
        UI.LocalizedName(motion,"Soft windows preview");AutomationProperties.SetAutomationId(motion,"window-motion-preview");
        var hint=CardScene.Chip("Drag the little window and let go, or throw it.");
        hint.HorizontalAlignment=HorizontalAlignment.Left;hint.VerticalAlignment=VerticalAlignment.Top;hint.Margin=new(12,10,0,0);
        windowMotionStage=new CardScene(motion,hint){Background=Brushes.Transparent,OwnCaption=true};
        ((CardScene)windowMotionStage).Steady(hint);

        Action preview=()=>{};
        Border edges=CardRow("Bounce off the screen edges¦motion","",GestureSwitch("Bounce off the screen edges",s.WindowMotionEdgeBounce,on=>{s.WindowMotionEdgeBounce=on;preview();}));
        var about=CardNote("");AutomationProperties.SetAutomationId(about,"window-motion-description");
        void Preview()
        {
            motion.Tuning=WindowMotionTuning.From(s);
            var style=WindowMotionStyles.Find(s.WindowMotionStyle);
            about.Text=Localization.Text(style.Description);
            edges.Visibility=style.Id=="Throw"?Visibility.Visible:Visibility.Collapsed;
        }
        preview=Preview;
        var kinds=StartChoice("Kind of motion",WindowMotionStyles.All.Select(style=>style.Title).ToArray(),Math.Max(0,Array.FindIndex(WindowMotionStyles.All,style=>style.Id==s.WindowMotionStyle)),index=>
        {
            s.WindowMotionStyle=WindowMotionStyles.All[index].Id;Preview();ShowSoftWindows(true);motion.Replay();
        });
        var pauses=new UniformGrid{Columns=2};UI.LocalizedName(pauses,"When windows keep still");
        pauses.Children.Add(PauseTile("Keep windows still in full-screen apps","A program on the whole screen¦motion","Windows keep still¦motion",PausePicture("film"),s.WindowMotionPauseFullscreen,on=>s.WindowMotionPauseFullscreen=on));
        pauses.Children.Add(PauseTile("Keep windows still during games","Games¦motion","Windows keep still¦motion",PausePicture("game"),s.WindowMotionPauseGames,on=>s.WindowMotionPauseGames=on));
        pauses.Children.Add(PauseTile("Keep windows still on battery power","On battery¦motion","Windows keep still¦motion",PausePicture("battery"),s.WindowMotionPauseBattery,on=>s.WindowMotionPauseBattery=on));

        var main=PageCard("Soft windows",CardRow("Soft windows when dragged¦motion","The window sways a little when you let it go.",
            GestureSwitch("Soft windows when you drag them",s.WindowMotionEnabled,on=>{s.WindowMotionEnabled=on;ShowSoftWindows(true);})));
        string reason=app.WindowMotion?.PauseReason??"";
        if(app.Settings.WindowMotionEnabled&&reason.Length>0&&reason!="Off"&&main.Child is Panel rows)
            rows.Children.Add(CardNote(reason switch
            {
                "Game"=>"Paused now: a game is running.","Fullscreen"=>"Paused now: an app fills the screen.","Battery"=>"Paused now: running on battery.",
                "Motion"=>"Paused now: animations are turned off in Windows.","Contrast"=>"Paused now: high contrast is on.",_=>"Paused now."
            }));
        var rare=RareSettings("Rare settings of soft windows","6 rare settings: kind of motion, strength, when windows keep still",
            PageCard(null,CardRow("Kind of motion¦motion","",kinds),about,edges,
                CardRow("Strength¦motion","",TrackNumber("Motion strength",nameof(Settings.WindowMotionStrength),s.WindowMotionStrength,25,200,100," %",value=>{s.WindowMotionStrength=(int)value;Preview();},5)),
                CardRow("Springiness¦motion","",TrackNumber("Springiness",nameof(Settings.WindowMotionBounce),s.WindowMotionBounce,0,100,50," %",value=>{s.WindowMotionBounce=(int)value;Preview();},5)),
                CardBlock("When windows keep still¦motion","Windows of programs run as administrator always keep still.",pauses)));
        var body=new Border{Background=Brushes.Transparent,Child=new StackPanel{Children={main,rare}}};
        AutomationProperties.SetAutomationId(body,"window-motion");
        body.MouseEnter+=(_,_)=>ShowSoftWindows(true);
        body.IsKeyboardFocusWithinChanged+=(_,args)=>{if(args.NewValue is true)ShowSoftWindows(true);};
        Preview();
        return body;
    }
}

// The preview stage: a little window on a little desktop, moved by the real engine. Drag it with the
// mouse and let go; left alone, it is dragged and dropped by itself every few seconds. For Magnet a
// second window stands on the right to snap against.
internal sealed class WindowMotionPreview:FrameworkElement
{
    private const double Scale=.6,Inset=14;
    private readonly System.Diagnostics.Stopwatch clock=new();
    private readonly List<(double Time,Point Position)> samples=new();
    private WindowMotionEngine? engine;
    private WindowMotionTuning tuning;
    private Point position,grab,dropAt,scriptFrom,scriptTo;
    private bool running,dragging,placed;
    private double lastFrame=-1,idleSince,scriptStart=-1,scriptLength;
    private int demo;

    internal WindowMotionPreview(WindowMotionTuning tuning)
    {
        this.tuning=tuning;
        ClipToBounds=true;Focusable=false;Cursor=Cursors.Hand;
        Loaded+=(_,_)=>Start();Unloaded+=(_,_)=>Stop();
        IsVisibleChanged+=(_,_)=>{if(IsVisible)Start();else Stop();};
        MouseLeftButtonDown+=(_,args)=>
        {
            var point=args.GetPosition(this);
            if(!Mock().Contains(point))return;
            engine=null;scriptStart=-1;dragging=true;grab=point-(Vector)position;samples.Clear();samples.Add((Now(),position));dropAt=position;
            CaptureMouse();args.Handled=true;
        };
        MouseMove+=(_,args)=>
        {
            if(!dragging)return;
            var point=args.GetPosition(this)-(Vector)grab;
            position=Clamp(point);samples.Add((Now(),position));
            if(samples.Count>24)samples.RemoveRange(0,samples.Count-24);
            InvalidateVisual();
        };
        MouseLeftButtonUp+=(_,args)=>
        {
            if(!dragging)return;
            dragging=false;ReleaseMouseCapture();
            Release(Velocity(Now()));args.Handled=true;
        };
        LostMouseCapture+=(_,_)=>{if(dragging){dragging=false;Release(new Vector());}};
    }

    internal WindowMotionTuning Tuning{get=>tuning;set{tuning=value;InvalidateVisual();}}

    // Shows the chosen motion straight away.
    internal void Replay(){if(!dragging){engine=null;scriptStart=-1;idleSince=Now()-10;}}

    private double Now()=>clock.Elapsed.TotalSeconds;
    private Size WindowSize=>new(Math.Clamp(ActualWidth*.32,120,190),Math.Clamp(ActualHeight*.36,84,128));
    private Rect Desk=>new(Inset,Inset+28,Math.Max(0,ActualWidth-Inset*2),Math.Max(0,ActualHeight-Inset*2-28));
    private Rect Mock()=>new(position,WindowSize);
    private Rect Neighbour()
    {
        var desk=Desk;var size=WindowSize;
        return new(desk.Right-size.Width*.8,desk.Top+desk.Height*.28,size.Width*.8,size.Height*1.05);
    }
    private bool ShowsNeighbour=>tuning.Style=="Magnet";

    private Point Clamp(Point point)
    {
        var desk=Desk;var size=WindowSize;
        return new(Math.Clamp(point.X,desk.Left,Math.Max(desk.Left,desk.Right-size.Width)),Math.Clamp(point.Y,desk.Top,Math.Max(desk.Top,desk.Bottom-size.Height)));
    }

    private Vector Velocity(double now)
    {
        if(samples.Count<2||now-samples[^1].Time>.08)return new Vector();
        var last=samples[^1];var first=last;
        for(int i=samples.Count-1;i>=0;i--){if(last.Time-samples[i].Time>.1)break;first=samples[i];}
        double seconds=last.Time-first.Time;
        return seconds<.012?new Vector():(last.Position-first.Position)/seconds;
    }

    private void Release(Vector velocity)
    {
        var drop=new WindowMotionDrop(Mock(),velocity,position-dropAt,Desk,ShowsNeighbour?new[]{Neighbour()}:null,Scale);
        engine=WindowMotionEngine.Start(tuning,drop);
        dropAt=position;idleSince=Now();
        InvalidateVisual();
    }

    private void Start()
    {
        if(running||!IsVisible)return;
        running=true;clock.Start();
        CompositionTarget.Rendering+=Frame;
    }

    private void Stop()
    {
        if(!running)return;
        running=false;clock.Stop();
        CompositionTarget.Rendering-=Frame;
    }

    private void Frame(object? sender,EventArgs e)
    {
        double now=Now();
        if(now-lastFrame<1/62.0)return;
        double seconds=lastFrame<0?0:Math.Min(now-lastFrame,.05);
        lastFrame=now;
        if(ActualWidth<80||ActualHeight<80)return;
        var desk=Desk;
        if(!placed){position=Clamp(new Point(desk.Left+desk.Width*.3,desk.Top+desk.Height*.3));placed=true;idleSince=now;}
        if(dragging){idleSince=now;return;}
        if(scriptStart>=0)
        {
            // The demo drags the window with a growing speed, as a hand would before letting go.
            double t=Math.Min(1,(now-scriptStart)/scriptLength);
            position=scriptFrom+(scriptTo-scriptFrom)*(t*t);
            if(t>=1){scriptStart=-1;Release((scriptTo-scriptFrom)*(2/scriptLength));}
            InvalidateVisual();return;
        }
        if(engine!=null)
        {
            engine.Step(seconds);
            position=Clamp(dropAt+engine.Offset);
            if(engine.Done){dropAt=position;engine=null;idleSince=now;}
            InvalidateVisual();return;
        }
        if(!IsMouseOver&&now-idleSince>1.6)Script();
    }

    // Picks the next demo drag for the chosen motion.
    private void Script()
    {
        var desk=Desk;var size=WindowSize;
        double left=desk.Left,right=desk.Right-size.Width,top=desk.Top,bottom=desk.Bottom-size.Height;
        bool toRight=position.X<(left+right)/2;demo++;
        Point target;double length=.42;
        switch(tuning.Style)
        {
            case "Throw":
                target=new(position.X+(toRight?1:-1)*Math.Min(110,desk.Width*.2),position.Y+(demo%2==0?-18:18));length=.3;break;
            case "Magnet":
            {
                var neighbour=Neighbour();
                // Stop a little short of the screen edge or the other window; the magnet does the rest.
                target=demo%2==0?new(left+12,top+desk.Height*.18):new(neighbour.Left-size.Width-10,neighbour.Top+8);
                break;
            }
            case "Landing":
                target=new(toRight?left+(right-left)*.62:left+(right-left)*.2,top+(bottom-top)*(demo%2==0?.35:.6));length=.55;break;
            default:
                target=new(toRight?left+(right-left)*.66:left+(right-left)*.22,top+(bottom-top)*(demo%2==0?.3:.55));break;
        }
        scriptFrom=position;scriptTo=Clamp(target);scriptLength=length;scriptStart=Now();dropAt=position;
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,ActualWidth,ActualHeight));
        if(ActualWidth<80||ActualHeight<80)return;
        if(ShowsNeighbour)DrawWindow(dc,Neighbour(),false);
        DrawWindow(dc,Mock(),true);
    }

    private static readonly Brush Shadow=Frozen(new SolidColorBrush(Color.FromArgb(70,0,0,0)));
    private static readonly Brush Body=Frozen(new SolidColorBrush(Color.FromArgb(235,30,33,41)));
    private static readonly Brush Dim=Frozen(new SolidColorBrush(Color.FromArgb(150,30,33,41)));
    private static readonly Brush Bar=Frozen(new SolidColorBrush(Color.FromArgb(255,44,48,58)));
    private static readonly Brush Line=Frozen(new SolidColorBrush(Color.FromArgb(60,255,255,255)));
    private static readonly Pen Rim=Frozen(new Pen(new SolidColorBrush(Color.FromArgb(70,255,255,255)),1));
    private static readonly Brush[] Dots=[Frozen(new SolidColorBrush(Color.FromRgb(255,95,87))),Frozen(new SolidColorBrush(Color.FromRgb(254,188,46))),Frozen(new SolidColorBrush(Color.FromRgb(40,200,64)))];
    private static T Frozen<T>(T value) where T:Freezable{value.Freeze();return value;}

    private static void DrawWindow(DrawingContext dc,Rect frame,bool active)
    {
        if(active)dc.DrawRoundedRectangle(Shadow,null,new Rect(frame.X+2,frame.Y+6,frame.Width,frame.Height),10,10);
        dc.DrawRoundedRectangle(active?Body:Dim,Rim,frame,10,10);
        dc.PushClip(new RectangleGeometry(frame,10,10));
        dc.DrawRectangle(active?Bar:Dim,null,new Rect(frame.X,frame.Y,frame.Width,18));
        dc.Pop();
        if(active)for(int i=0;i<3;i++)dc.DrawEllipse(Dots[i],null,new Point(frame.X+11+i*10,frame.Y+9),3.2,3.2);
        double y=frame.Y+30;
        foreach(double share in new[]{.72,.54,.63,.4})
        {
            if(y+6>frame.Bottom-6)break;
            dc.DrawRoundedRectangle(Line,null,new Rect(frame.X+12,y,(frame.Width-24)*share,5),2.5,2.5);
            y+=13;
        }
    }
}
