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
    private static readonly string[] CursorTrailSwatches=["#3CF0FF","#7C5CFF","#FF4FD8","#FF2D55","#FF8A3D","#FFD45C","#3BFFB0","#FFFFFF"];
    private static readonly (string Id,string Title)[] CursorTrailClickTitles=
        [("Preset","From the set¦cursors"),("Ring","Ring"),("Ripple","Circles¦click"),("Burst","Burst¦click"),("Pulse","Pulse¦click"),("None","None¦click")];

    // The trail group of the Cursors page: every trail as a picture, its color, its size, the click effect
    // and, among the rare settings, when the trail steps aside.
    private StackPanel CursorTrailCards(Settings s,Action describe,Action<string?> preview)
    {
        var accent=CursorController.Accent(s);
        var pointer=CursorPicture(s,"Arrow",64);
        Border Scene(string id,double width,double height,bool clicks=false)
        {
            var picture=new Image{Source=CursorTrailEngine.Snapshot(CursorTrailLook.From(s,accent,id),(int)width,(int)height,clicks:clicks),Width=width,Height=height,Stretch=Stretch.Uniform};
            // The arrow stands where the drawn stroke ends.
            var tip=CursorImage(pointer,24);
            return PetScene(Color.FromRgb(58,62,84),height,(picture,0,0),(tip,width*.82-width/2+9,9));
        }

        var options=new List<UIElement>();
        var presetTiles=new List<(Button Tile,string Id)>();
        void Available()
        {
            foreach(var part in options)
                foreach(var row in SettingTree(part).Prepend(part).OfType<Border>().Where(found=>found.Padding.Top==10&&found.Padding.Bottom==10))
                    Depend(row,s.CursorTrailEnabled,"Show a trail behind the pointer","Cursors","Cursor trail",nameof(Settings.CursorTrailEnabled));
            describe();
        }

        var presets=new System.Windows.Controls.Primitives.UniformGrid{Columns=5};UI.LocalizedName(presets,"Presets");
        foreach(var preset in CursorTrailPresets.All)
        {
            string id=preset.Id;
            var tile=PetTile(Scene(id,130,92,id=="ClicksOnly"),id=="Accent"?"The accent¦trail":preset.Title,null,id==s.CursorTrailPreset,()=>
            {
                Draft.CursorTrailPreset=id;Save();foreach(var item in presetTiles)MarkTile(item.Tile,item.Id==id);describe();
            },captionLeft:true);
            // Pointing at a tile plays this trail on the podium.
            tile.MouseEnter+=(_,_)=>preview(id);tile.MouseLeave+=(_,_)=>preview(null);
            AutomationProperties.SetAutomationId(tile,"cursor-trail-preset-"+id);
            presetTiles.Add((tile,id));presets.Children.Add(tile);
        }

        var colors=new WrapPanel();UI.LocalizedName(colors,"Trail color");
        void Pick(string id){Draft.CursorTrailColor=id;Save();QueueAppearanceRebuild();}
        foreach(var (id,title) in new[]{("","From the set¦cursors"),("Accent","Accent color")})
        {
            bool on=id==s.CursorTrailColor;
            var chip=PagePill(title,()=>Pick(id));chip.Margin=new(0,0,8,4);chip.MinHeight=30;chip.Padding=new(14,4,14,5);chip.Tag=new CornerRadius(15);
            if(on&&!Accessibility.HighContrast){chip.Background=SettingsTheme.NeutralAccent;chip.Foreground=new SolidColorBrush(Color.FromRgb(58,32,22));}
            AutomationProperties.SetItemStatus(chip,on?Localization.Text("Selected"):"");
            AutomationProperties.SetAutomationId(chip,"cursor-trail-color-"+(id.Length==0?"preset":id));colors.Children.Add(chip);
        }
        foreach(string hex in CursorTrailSwatches)
        {
            bool on=string.Equals(hex,s.CursorTrailColor,StringComparison.OrdinalIgnoreCase);
            var button=UI.CaptionButton(hex,()=>Pick(hex));
            button.Content=new Border{Width=26,Height=26,CornerRadius=new(13),Background=new SolidColorBrush(CursorTrailPresets.ParseColor(hex)??Colors.White)};
            button.Width=button.Height=34;button.Padding=new(0);button.Margin=new(0,0,3,4);button.Tag=new CornerRadius(17);button.Background=Brushes.Transparent;
            button.BorderThickness=new(on?2:0);button.BorderBrush=SettingsTheme.NeutralAccent;MayFinderAppearance.Preserve(button);
            AutomationProperties.SetItemStatus(button,on?Localization.Text("Selected"):"");
            AutomationProperties.SetName(button,hex);AutomationProperties.SetAutomationId(button,"cursor-trail-color-"+hex.TrimStart('#'));
            colors.Children.Add(button);
        }

        var clicks=new System.Windows.Controls.Primitives.UniformGrid{Columns=6};UI.LocalizedName(clicks,"Click effect");
        var clickTiles=new List<(Button Tile,string Id)>();
        foreach(var (id,title) in CursorTrailClickTitles)
        {
            var tile=PetTile(PetScene(Color.FromRgb(58,62,84),64,(new CursorClickPicture(id=="Preset"?PresetClick(s):id,s,accent){Width=100,Height=64},0,0),(CursorImage(pointer,24),9,9)),title,null,id==s.CursorTrailClick,()=>
            {
                Draft.CursorTrailClick=id;Save();foreach(var item in clickTiles)MarkTile(item.Tile,item.Id==id);describe();
            });
            AutomationProperties.SetAutomationId(tile,"cursor-trail-click-"+id);
            clickTiles.Add((tile,id));clicks.Children.Add(tile);
        }

        Border Track(string name,string key,double value,double min,double max,double usual,Action<double> change)=>
            CardRow(name,"",TrackNumber(name,key,value,min,max,usual,"%",v=>{change(v);describe();},5));
        var toggle=GestureSwitch("Show a trail behind the pointer",s.CursorTrailEnabled,v=>{s.CursorTrailEnabled=v;Available();});
        AutomationProperties.SetAutomationId(toggle,nameof(Settings.CursorTrailEnabled));
        var kind=CardBlock("Which trail¦cursors","Point at a tile and the trail plays on the big picture.",presets);
        var color=CardBlock("Color¦trail","",colors);
        var tune=PageCard("Trail settings¦cursors",
            Track("Trail length",nameof(Settings.CursorTrailLength),s.CursorTrailLength,25,300,100,v=>s.CursorTrailLength=(int)v),
            Track("Trail thickness",nameof(Settings.CursorTrailSize),s.CursorTrailSize,50,250,100,v=>s.CursorTrailSize=(int)v),
            Track("Trail opacity",nameof(Settings.CursorTrailOpacity),s.CursorTrailOpacity,20,100,new Settings().CursorTrailOpacity,v=>s.CursorTrailOpacity=(int)v),
            CardBlock("Click effect¦cursors","What appears where you click.",clicks),
            CardRow("Hide on screenshots and streams","",GestureSwitch("Hide the trail from screenshots and screen sharing",s.CursorTrailHideFromCapture,v=>s.CursorTrailHideFromCapture=v)));
        var rates=Settings.CursorTrailFrameRates;
        var smooth=StartChoice("Trail smoothness",["Economy","Smooth","Maximum"],Math.Max(0,Array.IndexOf(rates,s.CursorTrailFrameRate)),index=>s.CursorTrailFrameRate=rates[index]);
        AutomationProperties.SetAutomationId(smooth,nameof(Settings.CursorTrailFrameRate));
        var rare=RareSettings("Rare settings of the trail","5 rare settings: smoothness, amount and when the trail stops",PageCard(null,
            Track("Particle amount",nameof(Settings.CursorTrailDensity),s.CursorTrailDensity,25,200,100,v=>s.CursorTrailDensity=(int)v),
            CardRow("Trail smoothness","30, 60 or up to 120 frames a second. Drawn only while the pointer moves.",smooth),
            CardRow("Pause in full-screen apps","",GestureSwitch("Pause in full-screen apps",s.CursorTrailPauseFullscreen,v=>s.CursorTrailPauseFullscreen=v)),
            CardRow("Pause during games and in Gaming mode","",GestureSwitch("Pause during games and in Gaming mode",s.CursorTrailPauseGames,v=>s.CursorTrailPauseGames=v)),
            CardRow("Pause on battery power","",GestureSwitch("Pause on battery power",s.CursorTrailPauseBattery,v=>s.CursorTrailPauseBattery=v))));
        options.AddRange([kind,color,tune,rare]);

        string reason=app.CursorTrail?.PauseReason??"";
        string paused=app.Settings.CursorTrailEnabled&&reason.Length>0&&reason!="Off"?reason switch
        {
            "Game"=>"Paused now: a game is running.","Fullscreen"=>"Paused now: an app fills the screen.","Battery"=>"Paused now: running on battery.",
            "Motion"=>"Paused now: animations are turned off in Windows.","Contrast"=>"Paused now: high contrast is on.",_=>"Paused now."
        }:"";
        Available();
        return new StackPanel{Children={PageCard("Trail behind the cursor¦cursors",CardRow("Show a trail behind the pointer",paused,toggle),kind,color),tune,rare}};
    }

    private static string PresetClick(Settings s)=>CursorTrailPresets.For(s.CursorTrailPreset).Click.ToString();
}

// One moment of a click effect, drawn by the engine that plays it on the desktop.
internal sealed class CursorClickPicture:FrameworkElement
{
    private readonly CursorTrailEngine? engine;
    internal CursorClickPicture(string click,Settings settings,Color accent)
    {
        IsHitTestVisible=false;
        if(click=="None")return;
        engine=new CursorTrailEngine(CursorTrailLook.From(new Settings{CursorTrailPreset="ClicksOnly",CursorTrailClick=click,
            CursorTrailColor=settings.CursorTrailColor.Length==0?CursorTrailPresets.For(settings.CursorTrailPreset).Colors[0] is var first&&first!="Accent"?first:"Accent":settings.CursorTrailColor},accent),7);
    }
    protected override void OnRender(DrawingContext dc)
    {
        if(engine==null)return;
        engine.Click(new Point(ActualWidth/2,ActualHeight/2),0,1,false);
        for(int frame=0;frame<=18;frame++)engine.Step(frame/120.0);
        engine.Render(dc,.15);
    }
}

// The preview stage: draws the trail with the real engine. Without the pointer over it, an invisible
// pointer traces a figure eight and clicks now and then; with the pointer over it, the trail follows the pointer.
internal sealed class CursorTrailPreview:FrameworkElement
{
    private readonly CursorTrailEngine engine;
    private readonly System.Diagnostics.Stopwatch clock=new();
    private bool running;
    private double lastFrame=-1,nextClick=1.2,hoverUntil;

    internal CursorTrailPreview(CursorTrailLook look)
    {
        engine=new CursorTrailEngine(look,11);
        ClipToBounds=true;Focusable=false;
        // Transparent, not null, so the stage sees the pointer.
        Loaded+=(_,_)=>Start();Unloaded+=(_,_)=>Stop();
        IsVisibleChanged+=(_,_)=>{if(IsVisible)Start();else Stop();};
        MouseMove+=(_,args)=>{hoverUntil=Now()+1.2;engine.Move(args.GetPosition(this),Now(),1);};
        MouseLeave+=(_,_)=>engine.Lift();
        MouseDown+=(_,args)=>{hoverUntil=Now()+1.2;engine.Click(args.GetPosition(this),Now(),1,args.ChangedButton==MouseButton.Right);};
    }

    internal CursorTrailLook Look{get=>engine.Look;set=>engine.Look=value;}

    private double Now()=>clock.Elapsed.TotalSeconds;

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
        lastFrame=now;
        double width=ActualWidth,height=ActualHeight;
        if(width<10||height<10)return;
        if(now>hoverUntil&&!IsMouseOver)
        {
            // A figure eight across the card.
            double t=now*.85;
            var point=new Point(width*.5+Math.Sin(t)*width*.32,height*.48+Math.Sin(t*2)*height*.22);
            engine.Move(point,now,1);
            if(now>=nextClick){engine.Click(point,now,1,false);nextClick=now+2.4;}
        }
        engine.Step(now);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,ActualWidth,ActualHeight));
        engine.Render(dc,Now());
    }
}
