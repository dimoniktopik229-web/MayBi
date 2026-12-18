using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static readonly string[] FrameGlowSwatches=["#7C5CFF","#22D3EE","#FF2BD6","#FF2D55","#FF8A3D","#FFD45C","#3BFFB0","#60A5FA","#FFFFFF"];
    private static readonly (string Id,string Title)[] FrameGlowColorTitles=[("Preset","Preset colors"),("Accent","Accent color"),("Music","From music"),("Custom","My colors")];
    private static readonly (string Id,string Title)[] FrameGlowPartTitles=[("Edge","Top edge"),("Island","Island"),("LeftCapsule","Left capsule"),("RightCapsule","Right capsule"),("Activities","Activity capsule")];

    // The frame glow page: a live preview of the top of the screen, a gallery of styles, what glows,
    // the colors, how bright and wide the light is, smoothness and when it steps aside.
    private void FrameGlowSettings()
    {
        var s=Draft;
        var body=new StackPanel();AutomationProperties.SetAutomationId(body,"frame-glow-page");
        var layout=new Grid();
        layout.ColumnDefinitions.Add(new());layout.ColumnDefinitions.Add(new());
        layout.RowDefinitions.Add(new(){Height=GridLength.Auto});layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var controls=new StackPanel();

        Color Accent()=>ThemePalette.LiveAccent(ThemeSurface.Island,s);
        CoverPalette Music()=>app.AmbientAudio?.CoverColors??default;
        var stage=new FrameGlowPreview{MinHeight=340};
        UI.LocalizedName(stage,"Frame glow preview");AutomationProperties.SetAutomationId(stage,"frame-glow-preview");
        var pill=new Border
        {
            CornerRadius=new(12),Padding=new(12,5,12,6),Margin=new(12),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,IsHitTestVisible=false,
            Background=new SolidColorBrush(Color.FromArgb(70,0,0,0)),BorderBrush=new SolidColorBrush(Color.FromArgb(46,255,255,255)),BorderThickness=new(.8),
            Child=new TextBlock{Text=SpacedTitle(Localization.Text("Frame glow")),FontFamily=SettingsTheme.Display,FontWeight=FontWeights.Bold,
                FontSize=10.5*Accessibility.TextScale,Foreground=Brushes.White}
        };
        var presetName=new TextBlock{FontFamily=SettingsTheme.Display,FontWeight=FontWeights.SemiBold,FontSize=12*Accessibility.TextScale,Foreground=Brushes.White,
            Margin=new(14),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,IsHitTestVisible=false};
        var card=new Border
        {
            CornerRadius=new(18),BorderThickness=new(1),BorderBrush=PreviewCardRim,Background=PreviewCardWallpaper,ClipToBounds=true,
            VerticalAlignment=VerticalAlignment.Top,Child=new Grid{Children={stage,pill,presetName}},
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
            var look=FrameGlowLook.From(s,Accent(),Music(),trying);
            stage.Configure(look,s.FrameGlowEdge,s.FrameGlowIsland,s.FrameGlowLeftCapsule,s.FrameGlowRightCapsule,s.FrameGlowActivities,s.FrameGlowEdgeSpan/100.0);
            presetName.Text=Localization.Text(look.Preset.Title);
            options.IsEnabled=s.FrameGlowEnabled;options.Opacity=s.FrameGlowEnabled?1:.5;
            stage.Opacity=s.FrameGlowEnabled||trying!=null?1:.55;
        }
        void Heading(Panel target,string text,bool first=false)
        {
            var label=UI.Caption(text,13,SettingsTheme.Bone);label.FontWeight=FontWeights.SemiBold;label.Margin=new(0,first?0:16,0,6);
            target.Children.Add(label);
        }
        Button Chip(string title,string automation,Action click)
        {
            var text=UI.Caption(title,12,SettingsTheme.Quiet);MayFinderAppearance.Preserve(text);
            var button=UI.CaptionButton(title,click);
            button.Content=text;button.Padding=new(12,4,12,5);button.MinHeight=28;button.Margin=new(0,0,6,6);button.Tag=new CornerRadius(14);
            button.BorderThickness=new(.7);button.BorderBrush=Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.Line;
            AutomationProperties.SetAutomationId(button,automation);MayFinderAppearance.Preserve(button);
            return button;
        }
        void PaintChip(Button button,bool on)
        {
            button.Background=on?(Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.Line):Brushes.Transparent;
            if(button.Content is TextBlock text)text.Foreground=on?(Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.Bone):SettingsTheme.Quiet;
            AutomationProperties.SetItemStatus(button,on?Localization.Text("Selected"):"");
        }

        var intro=UI.Caption("A soft light along the top edge of the screen that flows around the island. It is drawn under the island, never takes clicks and steps aside in games.",11.5,UI.Muted);
        intro.TextWrapping=TextWrapping.Wrap;intro.Margin=new(0,0,0,8);controls.Children.Add(intro);
        var toggle=Check("Light up the top edge",s.FrameGlowEnabled,v=>{s.FrameGlowEnabled=v;Preview();});
        AutomationProperties.SetAutomationId(toggle,nameof(Settings.FrameGlowEnabled));
        controls.Children.Add(toggle);
        controls.Children.Add(options);

        // Styles: each tile shows its own light; pointing at a tile tries it in the preview.
        Heading(options,"Styles");
        var presets=new WrapPanel();UI.LocalizedName(presets,"Styles");
        var presetTiles=new List<(Button Button,Image Image,string Id)>();
        void PaintPresets(bool pictures)
        {
            var accent=Accent();var music=Music();
            foreach(var (button,image,id) in presetTiles)
            {
                if(pictures)image.Source=FrameGlowPreview.Snapshot(FrameGlowLook.From(s,accent,music,id),92,46);
                bool on=id==s.FrameGlowPreset;
                button.BorderBrush=on?(Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.Bone):SettingsTheme.Line;
                button.BorderThickness=new(on?1.6:.7);
                AutomationProperties.SetItemStatus(button,on?Localization.Text("Selected"):"");
            }
        }
        foreach(var preset in FrameGlowPresets.All)
        {
            string id=preset.Id;
            var image=new Image{Width=92,Height=46,Stretch=Stretch.Uniform};
            var picture=new Border{CornerRadius=new(9),Background=UI.Brush("#661A1D24"),ClipToBounds=true,Child=image};
            var caption=UI.Caption(preset.Title,10.5,SettingsTheme.Quiet);caption.HorizontalAlignment=HorizontalAlignment.Center;caption.Margin=new(0,4,0,0);
            caption.TextTrimming=TextTrimming.CharacterEllipsis;
            var button=UI.CaptionButton(preset.Title,()=>{s.FrameGlowPreset=id;trying=null;PaintPresets(false);Preview();Save();});
            button.Content=new StackPanel{Children={picture,caption}};button.Width=106;button.Padding=new(6,7,6,6);button.Margin=new(0,0,6,6);button.Tag=new CornerRadius(12);
            button.Background=UI.Brush("#14FFFFFF");
            button.MouseEnter+=(_,_)=>{trying=id;Preview();};
            button.MouseLeave+=(_,_)=>{if(trying==id){trying=null;Preview();}};
            AutomationProperties.SetAutomationId(button,"frame-glow-preset-"+id);
            presetTiles.Add((button,image,id));presets.Children.Add(button);
        }
        options.Children.Add(presets);

        // What glows: the edge, the island and each capsule can be switched on their own.
        Heading(options,"What glows");
        var parts=new WrapPanel();UI.LocalizedName(parts,"What glows");
        var partChips=new List<(Button Button,string Id)>();
        bool PartOn(string id)=>id switch{"Edge"=>s.FrameGlowEdge,"Island"=>s.FrameGlowIsland,"LeftCapsule"=>s.FrameGlowLeftCapsule,"RightCapsule"=>s.FrameGlowRightCapsule,_=>s.FrameGlowActivities};
        void SetPart(string id,bool value)
        {
            switch(id){case "Edge":s.FrameGlowEdge=value;break;case "Island":s.FrameGlowIsland=value;break;case "LeftCapsule":s.FrameGlowLeftCapsule=value;break;case "RightCapsule":s.FrameGlowRightCapsule=value;break;default:s.FrameGlowActivities=value;break;}
        }
        void PaintParts(){foreach(var (button,id) in partChips)PaintChip(button,PartOn(id));}
        foreach(var (id,title) in FrameGlowPartTitles)
        {
            var button=Chip(title,"frame-glow-part-"+id,()=>{SetPart(id,!PartOn(id));PaintParts();Preview();Save();});
            partChips.Add((button,id));parts.Children.Add(button);
        }
        options.Children.Add(parts);
        var partNote=UI.Caption("Capsules glow while they are shown next to the island. The island glows when it sits near the top of the screen.",11,UI.Muted);
        partNote.TextWrapping=TextWrapping.Wrap;partNote.Margin=new(0,2,0,0);options.Children.Add(partNote);

        // Colors: the style's own, the accent (it follows "Colors from music" too), the album cover or two colors of your own.
        Heading(options,"Glow colors");
        var sources=new WrapPanel();UI.LocalizedName(sources,"Glow colors");
        var sourceChips=new List<(Button Button,string Id)>();
        var custom=new StackPanel{Margin=new(0,4,0,0)};
        var sourceNote=UI.Caption("",11,UI.Muted);sourceNote.TextWrapping=TextWrapping.Wrap;sourceNote.Margin=new(0,2,0,0);
        void PaintSources()
        {
            foreach(var (button,id) in sourceChips)PaintChip(button,id==s.FrameGlowColorSource);
            custom.Visibility=s.FrameGlowColorSource=="Custom"?Visibility.Visible:Visibility.Collapsed;
            sourceNote.Text=Localization.Text(s.FrameGlowColorSource switch
            {
                "Accent"=>"Follows the MayBi accent color, and the song while “Colors from music” is on.",
                "Music"=>"Takes the colors of the album cover while music plays. In silence the style’s own colors come back.",
                "Custom"=>"Two colors of your own flow into each other.",
                _=>"Each style has its own colors."
            });
        }
        foreach(var (id,title) in FrameGlowColorTitles)
        {
            var button=Chip(title,"frame-glow-colors-"+id,()=>{s.FrameGlowColorSource=id;PaintSources();PaintPresets(true);Preview();Save();});
            sourceChips.Add((button,id));sources.Children.Add(button);
        }
        options.Children.Add(sources);options.Children.Add(sourceNote);
        var swatchButtons=new List<(Button Button,string Hex,bool First)>();
        void PaintSwatches()
        {
            foreach(var (button,hex,first) in swatchButtons)
            {
                bool on=string.Equals(hex,first?s.FrameGlowColor1:s.FrameGlowColor2,StringComparison.OrdinalIgnoreCase);
                button.BorderBrush=on?(Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.Bone):SettingsTheme.Line;
                button.BorderThickness=new(on?2:.7);
                AutomationProperties.SetItemStatus(button,on?Localization.Text("Selected"):"");
            }
        }
        foreach(var (first,title) in new[]{(true,"First color"),(false,"Second color")})
        {
            var label=UI.Caption(title,11.5,SettingsTheme.Quiet);label.Margin=new(0,4,0,4);custom.Children.Add(label);
            var row=new WrapPanel();UI.LocalizedName(row,title);
            foreach(string hex in FrameGlowSwatches)
            {
                var color=FrameGlowPresets.ParseColor(hex)??Colors.White;
                var dot=new Border{Width=18,Height=18,CornerRadius=new(9),Background=new SolidColorBrush(color)};
                bool isFirst=first;string value=hex;
                var button=UI.CaptionButton(hex,()=>{if(isFirst)s.FrameGlowColor1=value;else s.FrameGlowColor2=value;PaintSwatches();PaintPresets(true);Preview();Save();});
                button.Content=dot;button.Width=30;button.Height=30;button.Padding=new(0);button.Margin=new(0,0,6,6);button.Tag=new CornerRadius(15);
                AutomationProperties.SetName(button,hex);AutomationProperties.SetAutomationId(button,"frame-glow-color"+(first?"1-":"2-")+hex.TrimStart('#'));
                swatchButtons.Add((button,hex,first));row.Children.Add(button);
            }
            custom.Children.Add(row);
        }
        options.Children.Add(custom);

        Heading(options,"Light");
        AddSlider(options,"Glow brightness",s.FrameGlowBrightness,20,100,v=>{s.FrameGlowBrightness=(int)v;Preview();},"%",5);
        AddSlider(options,"Glow size",s.FrameGlowSize,50,250,v=>{s.FrameGlowSize=(int)v;Preview();},"%",5);
        AddSlider(options,"Bright line at the edge",s.FrameGlowLine,0,200,v=>{s.FrameGlowLine=(int)v;Preview();},"%",5);
        AddSlider(options,"Edge length",s.FrameGlowEdgeSpan,20,100,v=>{s.FrameGlowEdgeSpan=(int)v;Preview();},"%",5);
        AddSlider(options,"Glow speed",s.FrameGlowSpeed,25,300,v=>{s.FrameGlowSpeed=(int)v;Preview();},"%",5);
        options.Children.Add(Check("Breathe with the music",s.FrameGlowMusic,v=>{s.FrameGlowMusic=v;Preview();}));
        // The same switch as on the activity capsules page: all glow settings now live together here.
        options.Children.Add(Check("Capsule lighting",s.CapsuleAmbient,v=>{s.CapsuleAmbient=v;Preview();}));

        Heading(options,"Smoothness");
        var rates=Settings.FrameGlowFrameRates;
        var (smooth,_)=Segmented("Glow smoothness",["Economy","Smooth"],Math.Max(0,Array.IndexOf(rates,s.FrameGlowFrameRate)),index=>{s.FrameGlowFrameRate=rates[index];Save();});
        smooth.HorizontalAlignment=HorizontalAlignment.Left;AutomationProperties.SetAutomationId(smooth,nameof(Settings.FrameGlowFrameRate));
        options.Children.Add(smooth);
        var rateNote=UI.Caption("Economy moves the light 30 times a second, Smooth 60. A still style draws once and then costs nothing.",11,UI.Muted);
        rateNote.TextWrapping=TextWrapping.Wrap;rateNote.Margin=new(0,6,0,0);options.Children.Add(rateNote);

        Heading(options,"When to step aside");
        options.Children.Add(Check("Hide in full-screen apps",s.FrameGlowPauseFullscreen,v=>s.FrameGlowPauseFullscreen=v));
        options.Children.Add(Check("Hide during games and in Gaming mode",s.FrameGlowPauseGames,v=>s.FrameGlowPauseGames=v));
        options.Children.Add(Check("Stand still on battery power",s.FrameGlowStillOnBattery,v=>s.FrameGlowStillOnBattery=v));
        options.Children.Add(Check("Hide the glow from screenshots and screen sharing",s.FrameGlowHideFromCapture,v=>s.FrameGlowHideFromCapture=v));

        string reason=app.FrameGlow?.PauseReason??"";
        if(app.Settings.FrameGlowEnabled&&reason.Length>0&&reason!="Off")
        {
            var status=UI.Caption(reason switch
            {
                "Game"=>"Hidden now: a game is running.","Fullscreen"=>"Hidden now: an app fills the screen.","Hidden"=>"Hidden now: the island is hidden.",
                "Contrast"=>"Hidden now: high contrast is on.","Empty"=>"Nothing is chosen to glow.",_=>"Hidden now."
            },11,UI.Muted);
            status.TextWrapping=TextWrapping.Wrap;status.Margin=new(0,10,0,0);controls.Children.Add(status);
        }
        else if(app.Settings.FrameGlowEnabled&&app.FrameGlow?.Still==true)
        {
            var status=UI.Caption("Standing still now: animations are off or the computer runs on battery.",11,UI.Muted);
            status.TextWrapping=TextWrapping.Wrap;status.Margin=new(0,10,0,0);controls.Children.Add(status);
        }

        page.Children.Add(body);
        PaintPresets(true);PaintParts();PaintSources();PaintSwatches();Preview();
    }
}

// The preview card: the top of a screen with the island and the capsules, lit by the real glow.
internal sealed class FrameGlowPreview:FrameworkElement
{
    private static readonly Brush Glass=Frozen(new LinearGradientBrush(Color.FromRgb(20,21,26),Color.FromRgb(2,3,5),90));
    private static readonly Pen Rim=Frozen(new Pen(new SolidColorBrush(Color.FromArgb(40,255,255,255)),.8));
    private readonly FrameGlowScene scene=new();
    private readonly System.Diagnostics.Stopwatch clock=new();
    private FrameGlowLook? look;
    private bool edge=true,island=true,left,right,activities,running,dirty=true;
    private double span=1,lastFrame=-1;
    private Size built;
    private readonly List<Geometry> shapes=new();

    internal FrameGlowPreview()
    {
        ClipToBounds=true;Focusable=false;IsHitTestVisible=false;
        Loaded+=(_,_)=>Start();Unloaded+=(_,_)=>Stop();
        IsVisibleChanged+=(_,_)=>{if(IsVisible)Start();else Stop();};
    }

    private static T Frozen<T>(T value) where T:Freezable{value.Freeze();return value;}

    internal void Configure(FrameGlowLook look,bool edge,bool island,bool left,bool right,bool activities,double span)
    {
        this.look=look;this.edge=edge;this.island=island;this.left=left;this.right=right;this.activities=activities;this.span=span;
        dirty=true;InvalidateVisual();
    }

    // The island and capsules as they sit at the top of a screen of the given width.
    internal static (Geometry Island,Geometry Left,Geometry Right,Geometry Activities) Layout(double width,double unit=1)
    {
        double islandWidth=176*unit,islandHeight=36*unit,center=width/2;
        var islandShape=IslandGeometry.Create(islandWidth,islandHeight,16*unit,true,center-islandWidth/2);
        Geometry Pill(double x,double w,double h,double r)=>Frozen(new RectangleGeometry(new Rect(x,6*unit,w,h),r,r));
        double gap=12*unit,capsule=88*unit;
        return (islandShape,Pill(center-islandWidth/2-gap-capsule,capsule,32*unit,16*unit),Pill(center+islandWidth/2+gap,capsule,32*unit,16*unit),Pill(center+islandWidth/2+gap*2+capsule,64*unit,28*unit,12*unit));
    }

    private void Rebuild(Size size)
    {
        dirty=false;built=size;shapes.Clear();
        if(look==null||size.Width<20||size.Height<20){scene.Build(Geometry.Empty,Rect.Empty,1,look??FrameGlowLook.From(new Settings(),Colors.White),0);return;}
        var (islandShape,leftShape,rightShape,activityShape)=Layout(size.Width);
        if(island)shapes.Add(islandShape);
        if(left)shapes.Add(leftShape);
        if(right)shapes.Add(rightShape);
        if(activities)shapes.Add(activityShape);
        var region=FrameGlowShape.Build(new Rect(0,0,size.Width,size.Height),edge,span,size.Width/2,1,shapes);
        var band=edge?FrameGlowShape.Band(new Rect(0,0,size.Width,size.Height),span,size.Width/2,1,island?islandShape.Bounds:Rect.Empty,shapes):null;
        scene.Build(region,new Rect(0,0,size.Width,size.Height),1,look,18,band);
        // Parts that don't glow are still drawn, so the picture stays a real screen.
        shapes.Clear();shapes.Add(islandShape);shapes.Add(leftShape);shapes.Add(rightShape);shapes.Add(activityShape);
    }

    private void Start()
    {
        if(running||!IsVisible)return;
        running=true;clock.Start();
        System.Windows.Media.CompositionTarget.Rendering+=Frame;
    }

    private void Stop()
    {
        if(!running)return;
        running=false;clock.Stop();
        System.Windows.Media.CompositionTarget.Rendering-=Frame;
    }

    // A made-up beat, so "Breathe with the music" can be seen without music.
    private static double Beat(double time)=>.35+.65*Math.Pow(Math.Abs(Math.Sin(time*3.2)),4);

    private void Frame(object? sender,EventArgs e)
    {
        double now=clock.Elapsed.TotalSeconds;
        if(now-lastFrame<1/60.0*.8)return;
        lastFrame=now;
        if(dirty||built!=RenderSize){InvalidateVisual();return;}
        scene.Animate(now,look?.Music>0?Beat(now):null,!Motion.Enabled);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var size=RenderSize;
        dc.DrawRectangle(Brushes.Transparent,null,new Rect(size));
        if(dirty||built!=size)Rebuild(size);
        scene.Animate(clock.Elapsed.TotalSeconds,look?.Music>0?Beat(clock.Elapsed.TotalSeconds):null,!Motion.Enabled);
        if(!scene.Empty)dc.DrawDrawing(scene.Drawing);
        foreach(var shape in shapes)dc.DrawGeometry(Glass,Rim,shape);
    }

    // A small picture of a style for its tile.
    internal static BitmapSource Snapshot(FrameGlowLook look,int width,int height)
    {
        const double Scale=2;
        var scene=new FrameGlowScene();
        var islandShape=IslandGeometry.Create(40,13,6,true,width/2.0-20);
        var region=FrameGlowShape.Build(new Rect(0,0,width,height),true,1,width/2.0,.45,[islandShape]);
        var band=FrameGlowShape.Band(new Rect(0,0,width,height),1,width/2.0,.45,islandShape.Bounds,[islandShape]);
        scene.Build(region,new Rect(0,0,width,height),.45,look,7,band);
        scene.Animate(1.7,null,false);
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(Scale,Scale));
            dc.DrawDrawing(scene.Drawing);
            dc.DrawGeometry(Glass,null,islandShape);
            dc.Pop();
        }
        var bitmap=new RenderTargetBitmap((int)(width*Scale),(int)(height*Scale),96,96,PixelFormats.Pbgra32);
        bitmap.Render(visual);bitmap.Freeze();
        return bitmap;
    }
}
