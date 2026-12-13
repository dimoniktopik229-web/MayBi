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
        [("Preset","From preset"),("Ring","Ring"),("Ripple","Ripples"),("Burst","Burst"),("Pulse","Pulse"),("None","No click effect")];

    // The trail section of the Cursors page: a live preview that draws the trail along a figure
    // eight (or behind the real pointer while it is over the card), a gallery of presets, colors,
    // sizes, the click effect, smoothness and when the trail steps aside.
    private void CursorTrailSection(StackPanel body)
    {
        var s=Draft;
        var heading=new TextBlock{Text=Localization.Text("Cursor trail"),FontFamily=SettingsTheme.Display,FontWeight=FontWeights.Bold,
            FontSize=17*Accessibility.TextScale,Foreground=SettingsTheme.Bone,Margin=new(2,28,0,4)};
        var intro=UI.Caption("Neon, stars, smoke and more follow the pointer. The pointer itself never slows down: the trail is drawn on top and fades away when you stop.",11.5,UI.Muted);
        intro.TextWrapping=TextWrapping.Wrap;intro.Margin=new(2,0,0,12);
        body.Children.Add(heading);body.Children.Add(intro);

        var layout=new Grid();
        layout.ColumnDefinitions.Add(new());layout.ColumnDefinitions.Add(new());
        layout.RowDefinitions.Add(new(){Height=GridLength.Auto});layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var controls=new StackPanel();
        AutomationProperties.SetAutomationId(layout,"cursor-trail");

        // Preview: the same engine that draws on the desktop, in a card.
        var stage=new CursorTrailPreview(CursorTrailLook.From(s,CursorController.Accent(s))){MinHeight=300};
        UI.LocalizedName(stage,"Cursor trail preview");
        var hint=new Border{CornerRadius=new(10),Padding=new(10,5,10,6),Margin=new(0,0,0,14),Background=new SolidColorBrush(Color.FromArgb(0x99,0,0,0)),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,IsHitTestVisible=false,
            Child=UI.Caption("Move the pointer here and click to try it.",11.5,Brushes.White)};
        var pill=new Border
        {
            CornerRadius=new(12),Padding=new(12,5,12,6),Margin=new(12),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false,
            Background=new SolidColorBrush(Color.FromArgb(70,0,0,0)),BorderBrush=new SolidColorBrush(Color.FromArgb(46,255,255,255)),BorderThickness=new(.8),
            Child=new TextBlock{Text=SpacedTitle(Localization.Text("Cursor trail")),FontFamily=SettingsTheme.Display,FontWeight=FontWeights.Bold,
                FontSize=10.5*Accessibility.TextScale,Foreground=Brushes.White}
        };
        var presetName=new TextBlock{FontFamily=SettingsTheme.Display,FontWeight=FontWeights.SemiBold,FontSize=12*Accessibility.TextScale,Foreground=Brushes.White,
            Margin=new(14),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false};
        var card=new Border
        {
            CornerRadius=new(18),BorderThickness=new(1),BorderBrush=PreviewCardRim,Background=PreviewCardWallpaper,ClipToBounds=true,
            VerticalAlignment=VerticalAlignment.Top,Child=new Grid{Children={stage,hint,pill,presetName}},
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
        string? trying=null;
        void Preview()
        {
            var look=CursorTrailLook.From(s,CursorController.Accent(s),trying);
            stage.Look=look;
            presetName.Text=Localization.Text(look.Preset.Title);
            options.IsEnabled=s.CursorTrailEnabled;options.Opacity=s.CursorTrailEnabled?1:.5;
            stage.Opacity=s.CursorTrailEnabled||trying!=null?1:.55;
        }
        void Heading(Panel target,string text,bool first=false)
        {
            var label=UI.Caption(text,13,SettingsTheme.Bone);label.FontWeight=FontWeights.SemiBold;label.Margin=new(0,first?0:16,0,6);
            target.Children.Add(label);
        }
        var toggle=Check("Show a trail behind the pointer",s.CursorTrailEnabled,v=>{s.CursorTrailEnabled=v;Preview();});
        AutomationProperties.SetAutomationId(toggle,nameof(Settings.CursorTrailEnabled));
        controls.Children.Add(toggle);
        controls.Children.Add(options);

        // Presets: each tile shows its own trail; pointing at a tile tries it in the preview.
        Heading(options,"Presets");
        var presets=new WrapPanel();UI.LocalizedName(presets,"Presets");
        var presetTiles=new List<(Button Button,Image Image,string Id)>();
        void PaintPresets(bool pictures)
        {
            var accent=CursorController.Accent(s);
            foreach(var (button,image,id) in presetTiles)
            {
                if(pictures)image.Source=CursorTrailEngine.Snapshot(CursorTrailLook.From(s,accent,id),92,46);
                bool on=id==s.CursorTrailPreset;
                button.BorderBrush=on?(Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.Bone):SettingsTheme.Line;
                button.BorderThickness=new(on?1.6:.7);
                AutomationProperties.SetItemStatus(button,on?Localization.Text("Selected"):"");
            }
        }
        foreach(var preset in CursorTrailPresets.All)
        {
            string id=preset.Id;
            var image=new Image{Width=92,Height=46,Stretch=Stretch.Uniform};
            var picture=new Border{CornerRadius=new(9),Background=UI.Brush("#661A1D24"),ClipToBounds=true,Child=image};
            var caption=UI.Caption(preset.Title,10.5,SettingsTheme.Quiet);caption.HorizontalAlignment=HorizontalAlignment.Center;caption.Margin=new(0,4,0,0);
            caption.TextTrimming=TextTrimming.CharacterEllipsis;
            var button=UI.CaptionButton(preset.Title,()=>{s.CursorTrailPreset=id;trying=null;PaintPresets(false);Preview();Save();});
            button.Content=new StackPanel{Children={picture,caption}};button.Width=106;button.Padding=new(6,7,6,6);button.Margin=new(0,0,6,6);button.Tag=new CornerRadius(12);
            button.Background=UI.Brush("#14FFFFFF");
            button.MouseEnter+=(_,_)=>{trying=id;Preview();};
            button.MouseLeave+=(_,_)=>{if(trying==id){trying=null;Preview();}};
            AutomationProperties.SetAutomationId(button,"cursor-trail-preset-"+id);
            presetTiles.Add((button,image,id));presets.Children.Add(button);
        }
        options.Children.Add(presets);

        // Colors: the preset's own, the accent color, or one color for everything.
        Heading(options,"Trail color");
        var colors=new WrapPanel();UI.LocalizedName(colors,"Trail color");
        var colorButtons=new List<(Button Button,string Id)>();
        void PaintColors()
        {
            foreach(var (button,id) in colorButtons)
            {
                bool on=string.Equals(id,s.CursorTrailColor,StringComparison.OrdinalIgnoreCase);
                button.BorderBrush=on?(Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.Bone):SettingsTheme.Line;
                button.BorderThickness=new(on?2:.7);
                AutomationProperties.SetItemStatus(button,on?Localization.Text("Selected"):"");
            }
        }
        void Pick(string id){s.CursorTrailColor=id;PaintColors();PaintPresets(true);Preview();Save();}
        foreach(var (id,title) in new[]{("","Preset colors"),("Accent","Accent color")})
        {
            var text=UI.Caption(title,12,SettingsTheme.Quiet);MayFinderAppearance.Preserve(text);
            var button=UI.CaptionButton(title,()=>Pick(id));
            button.Content=text;button.Padding=new(12,4,12,5);button.MinHeight=30;button.Margin=new(0,0,6,6);button.Tag=new CornerRadius(15);
            AutomationProperties.SetAutomationId(button,"cursor-trail-color-"+(id.Length==0?"preset":id));MayFinderAppearance.Preserve(button);
            colorButtons.Add((button,id));colors.Children.Add(button);
        }
        foreach(string hex in CursorTrailSwatches)
        {
            var color=CursorTrailPresets.ParseColor(hex)??Colors.White;
            var dot=new Border{Width=18,Height=18,CornerRadius=new(9),Background=new SolidColorBrush(color)};
            var button=UI.CaptionButton(hex,()=>Pick(hex));
            button.Content=dot;button.Width=30;button.Height=30;button.Padding=new(0);button.Margin=new(0,0,6,6);button.Tag=new CornerRadius(15);
            AutomationProperties.SetName(button,hex);AutomationProperties.SetAutomationId(button,"cursor-trail-color-"+hex.TrimStart('#'));
            colorButtons.Add((button,hex));colors.Children.Add(button);
        }
        options.Children.Add(colors);

        Heading(options,"Size and length");
        AddSlider(options,"Trail length",s.CursorTrailLength,25,300,v=>{s.CursorTrailLength=(int)v;Preview();},"%",5);
        AddSlider(options,"Trail thickness",s.CursorTrailSize,50,250,v=>{s.CursorTrailSize=(int)v;Preview();},"%",5);
        AddSlider(options,"Trail opacity",s.CursorTrailOpacity,20,100,v=>{s.CursorTrailOpacity=(int)v;Preview();},"%",5);
        AddSlider(options,"Particle amount",s.CursorTrailDensity,25,200,v=>{s.CursorTrailDensity=(int)v;Preview();},"%",5);

        Heading(options,"Click effect");
        var clicks=new WrapPanel();UI.LocalizedName(clicks,"Click effect");
        var clickChips=new List<(Button Button,string Id)>();
        void PaintClicks()
        {
            foreach(var (button,id) in clickChips)
            {
                bool on=id==s.CursorTrailClick;
                button.Background=on?(Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.Line):Brushes.Transparent;
                if(button.Content is TextBlock text)text.Foreground=on?(Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.Bone):SettingsTheme.Quiet;
                AutomationProperties.SetItemStatus(button,on?Localization.Text("Selected"):"");
            }
        }
        foreach(var (id,title) in CursorTrailClickTitles)
        {
            var text=UI.Caption(title,12,SettingsTheme.Quiet);MayFinderAppearance.Preserve(text);
            var button=UI.CaptionButton(title,()=>{s.CursorTrailClick=id;PaintClicks();Preview();Save();});
            button.Content=text;button.Padding=new(12,4,12,5);button.MinHeight=28;button.Margin=new(0,0,6,6);button.Tag=new CornerRadius(14);
            button.BorderThickness=new(.7);button.BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Line;
            AutomationProperties.SetAutomationId(button,"cursor-trail-click-"+id);MayFinderAppearance.Preserve(button);
            clickChips.Add((button,id));clicks.Children.Add(button);
        }
        options.Children.Add(clicks);

        Heading(options,"Smoothness");
        var rates=Settings.CursorTrailFrameRates;
        var (smooth,_)=Segmented("Trail smoothness",["Economy","Smooth","Maximum"],Math.Max(0,Array.IndexOf(rates,s.CursorTrailFrameRate)),index=>{s.CursorTrailFrameRate=rates[index];Save();});
        smooth.HorizontalAlignment=HorizontalAlignment.Left;AutomationProperties.SetAutomationId(smooth,nameof(Settings.CursorTrailFrameRate));
        options.Children.Add(smooth);
        var rateNote=UI.Caption("Economy draws 30 frames a second, Smooth 60 and Maximum up to 120 on fast displays. The trail only draws while the pointer moves.",11,UI.Muted);
        rateNote.TextWrapping=TextWrapping.Wrap;rateNote.Margin=new(0,6,0,0);options.Children.Add(rateNote);

        Heading(options,"When to step aside");
        options.Children.Add(Check("Pause in full-screen apps",s.CursorTrailPauseFullscreen,v=>s.CursorTrailPauseFullscreen=v));
        options.Children.Add(Check("Pause during games and in Gaming mode",s.CursorTrailPauseGames,v=>s.CursorTrailPauseGames=v));
        options.Children.Add(Check("Pause on battery power",s.CursorTrailPauseBattery,v=>s.CursorTrailPauseBattery=v));
        options.Children.Add(Check("Hide the trail from screenshots and screen sharing",s.CursorTrailHideFromCapture,v=>s.CursorTrailHideFromCapture=v));

        string reason=app.CursorTrail?.PauseReason??"";
        if(app.Settings.CursorTrailEnabled&&reason.Length>0&&reason!="Off")
        {
            var status=UI.Caption(reason switch
            {
                "Game"=>"Paused now: a game is running.","Fullscreen"=>"Paused now: an app fills the screen.","Battery"=>"Paused now: running on battery.",
                "Motion"=>"Paused now: animations are turned off in Windows.","Contrast"=>"Paused now: high contrast is on.",_=>"Paused now."
            },11,UI.Muted);
            status.TextWrapping=TextWrapping.Wrap;status.Margin=new(0,10,0,0);controls.Children.Add(status);
        }

        PaintPresets(true);PaintColors();PaintClicks();Preview();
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
