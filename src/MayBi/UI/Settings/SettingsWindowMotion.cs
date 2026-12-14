using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    // The soft windows section of the Effects page: a card where a little window can be dragged and
    // thrown with the real engine (it also shows itself off when left alone), the five motions,
    // strength, springiness and when windows keep still.
    private void WindowMotionSection(StackPanel body)
    {
        var s=Draft;
        var heading=new TextBlock{Text=Localization.Text("Soft windows"),FontFamily=SettingsTheme.Display,FontWeight=FontWeights.Bold,
            FontSize=17*Accessibility.TextScale,Foreground=SettingsTheme.Bone,Margin=new(2,28,0,4)};
        var intro=UI.Caption("Windows spring, wobble or glide on when you drag them and let go. MayBi moves the window the way Windows does, so apps keep working as usual.",11.5,UI.Muted);
        intro.TextWrapping=TextWrapping.Wrap;intro.Margin=new(2,0,0,12);
        body.Children.Add(heading);body.Children.Add(intro);

        var layout=new Grid();
        layout.ColumnDefinitions.Add(new());layout.ColumnDefinitions.Add(new());
        layout.RowDefinitions.Add(new(){Height=GridLength.Auto});layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var controls=new StackPanel();
        AutomationProperties.SetAutomationId(layout,"window-motion");

        var stage=new WindowMotionPreview(WindowMotionTuning.From(s)){MinHeight=300};
        UI.LocalizedName(stage,"Soft windows preview");AutomationProperties.SetAutomationId(stage,"window-motion-preview");
        var hint=new Border{CornerRadius=new(10),Padding=new(10,5,10,6),Margin=new(0,0,0,14),Background=new SolidColorBrush(Color.FromArgb(0x99,0,0,0)),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,IsHitTestVisible=false,
            Child=UI.Caption("Drag the little window and let go, or throw it.",11.5,Brushes.White)};
        var pill=new Border
        {
            CornerRadius=new(12),Padding=new(12,5,12,6),Margin=new(12),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false,
            Background=new SolidColorBrush(Color.FromArgb(70,0,0,0)),BorderBrush=new SolidColorBrush(Color.FromArgb(46,255,255,255)),BorderThickness=new(.8),
            Child=new TextBlock{Text=SpacedTitle(Localization.Text("Soft windows")),FontFamily=SettingsTheme.Display,FontWeight=FontWeights.Bold,
                FontSize=10.5*Accessibility.TextScale,Foreground=Brushes.White}
        };
        var styleName=new TextBlock{FontFamily=SettingsTheme.Display,FontWeight=FontWeights.SemiBold,FontSize=12*Accessibility.TextScale,Foreground=Brushes.White,
            Margin=new(14),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false};
        var card=new Border
        {
            CornerRadius=new(18),BorderThickness=new(1),BorderBrush=PreviewCardRim,Background=PreviewCardWallpaper,ClipToBounds=true,
            VerticalAlignment=VerticalAlignment.Top,Child=new Grid{Children={stage,hint,pill,styleName}},
            Effect=Accessibility.HighContrast?null:new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=28,ShadowDepth=6,Direction=270,Opacity=.32,Color=Colors.Black}
        };
        var panel=new Border{CornerRadius=new(18),BorderThickness=new(1),BorderBrush=SettingsTheme.Line,Background=SettingsTheme.CardRaised,
            Padding=new(18,14,18,16),VerticalAlignment=VerticalAlignment.Top,Child=controls};
        layout.Children.Add(card);layout.Children.Add(panel);body.Children.Add(layout);
        void Arrange()
        {
            bool wide=layout.ActualWidth>=770*Accessibility.TextScale;
            layout.ColumnDefinitions[0].Width=new GridLength(wide?1.35:1,GridUnitType.Star);
            layout.ColumnDefinitions[1].Width=wide?new GridLength(1,GridUnitType.Star):new GridLength(0);
            Grid.SetColumn(panel,wide?1:0);Grid.SetRow(panel,wide?0:1);
            panel.Margin=wide?new Thickness(16,0,0,0):new Thickness(0,16,0,0);
        }
        layout.SizeChanged+=(_,args)=>{if(args.WidthChanged)Arrange();};
        Arrange();

        var options=new StackPanel();
        var description=UI.Caption("",11,UI.Muted);description.TextWrapping=TextWrapping.Wrap;description.Margin=new(0,2,0,0);
        AutomationProperties.SetAutomationId(description,"window-motion-description");
        CheckBox edges=null!;
        edges=Check("Bounce off the screen edges",s.WindowMotionEdgeBounce,v=>{s.WindowMotionEdgeBounce=v;Preview();});
        AutomationProperties.SetAutomationId(edges,nameof(Settings.WindowMotionEdgeBounce));
        void Preview()
        {
            stage.Tuning=WindowMotionTuning.From(s);
            var style=WindowMotionStyles.Find(s.WindowMotionStyle);
            styleName.Text=Localization.Text(style.Title);
            description.Text=Localization.Text(style.Description);
            edges.Visibility=style.Id=="Throw"?Visibility.Visible:Visibility.Collapsed;
            options.IsEnabled=s.WindowMotionEnabled;options.Opacity=s.WindowMotionEnabled?1:.5;
            stage.Opacity=s.WindowMotionEnabled?1:.6;
        }
        void Heading(Panel target,string text,bool first=false)
        {
            var label=UI.Caption(text,13,SettingsTheme.Bone);label.FontWeight=FontWeights.SemiBold;label.Margin=new(0,first?0:16,0,6);
            target.Children.Add(label);
        }
        var toggle=Check("Soft windows when you drag them",s.WindowMotionEnabled,v=>{s.WindowMotionEnabled=v;Preview();});
        AutomationProperties.SetAutomationId(toggle,nameof(Settings.WindowMotionEnabled));
        controls.Children.Add(toggle);
        controls.Children.Add(options);

        Heading(options,"Motion");
        var chips=new WrapPanel{Margin=new(0,0,0,4)};UI.LocalizedName(chips,"Motion");
        var styleChips=new List<(Button Button,string Id)>();
        void PaintChips()
        {
            foreach(var (button,id) in styleChips)
            {
                bool on=id==s.WindowMotionStyle;
                button.Background=on?(Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.Line):Brushes.Transparent;
                if(button.Content is TextBlock text)text.Foreground=on?(Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.Bone):SettingsTheme.Quiet;
                AutomationProperties.SetItemStatus(button,on?Localization.Text("Selected"):"");
            }
        }
        foreach(var style in WindowMotionStyles.All)
        {
            string id=style.Id;
            var text=UI.Caption(style.Title,12,SettingsTheme.Quiet);MayFinderAppearance.Preserve(text);
            var button=UI.CaptionButton(style.Title,()=>{s.WindowMotionStyle=id;PaintChips();Preview();stage.Replay();Save();});
            button.Content=text;button.Padding=new(12,4,12,5);button.MinHeight=28;button.Margin=new(0,0,6,6);button.Tag=new CornerRadius(14);
            button.BorderThickness=new(.7);button.BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Line;
            button.ToolTip=Localization.Text(style.Description);
            AutomationProperties.SetAutomationId(button,"window-motion-"+id);MayFinderAppearance.Preserve(button);
            styleChips.Add((button,id));chips.Children.Add(button);
        }
        options.Children.Add(chips);
        options.Children.Add(description);
        options.Children.Add(edges);

        Heading(options,"Feel");
        AddSlider(options,"Motion strength",s.WindowMotionStrength,25,200,v=>{s.WindowMotionStrength=(int)v;Preview();},"%",5);
        AutomationProperties.SetAutomationId(SettingTree(options).OfType<Slider>().Last(),nameof(Settings.WindowMotionStrength));
        AddSlider(options,"Springiness",s.WindowMotionBounce,0,100,v=>{s.WindowMotionBounce=(int)v;Preview();},"%",5);
        AutomationProperties.SetAutomationId(SettingTree(options).OfType<Slider>().Last(),nameof(Settings.WindowMotionBounce));

        Heading(options,"When to keep still");
        options.Children.Add(Check("Pause during games and in Gaming mode",s.WindowMotionPauseGames,v=>s.WindowMotionPauseGames=v));
        options.Children.Add(Check("Pause in full-screen apps",s.WindowMotionPauseFullscreen,v=>s.WindowMotionPauseFullscreen=v));
        options.Children.Add(Check("Pause on battery power",s.WindowMotionPauseBattery,v=>s.WindowMotionPauseBattery=v));
        var note=UI.Caption("Resizing, snapping and maximizing work as usual. Windows of apps running as administrator, and MayBi's own windows, keep still.",11,UI.Muted);
        note.TextWrapping=TextWrapping.Wrap;note.Margin=new(0,10,0,0);options.Children.Add(note);

        string reason=app.WindowMotion?.PauseReason??"";
        if(app.Settings.WindowMotionEnabled&&reason.Length>0&&reason!="Off")
        {
            var status=UI.Caption(reason switch
            {
                "Game"=>"Paused now: a game is running.","Fullscreen"=>"Paused now: an app fills the screen.","Battery"=>"Paused now: running on battery.",
                "Motion"=>"Paused now: animations are turned off in Windows.","Contrast"=>"Paused now: high contrast is on.",_=>"Paused now."
            },11,UI.Muted);
            status.TextWrapping=TextWrapping.Wrap;status.Margin=new(0,10,0,0);controls.Children.Add(status);
        }

        PaintChips();Preview();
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
