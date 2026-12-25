using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// The page "Effects" of mockup v3-16 (mk22-16-effects): what falls over the wallpaper, what MayBi picks by itself,
// how it looks and when it rests; soft windows (mk27-16-admin) stand below with a preview of their own.
public sealed partial class SettingsWindow
{
    private static readonly (string Kind,string Label,string Load)[] EffectChoices=
    [
        ("None","No effect",""),("Snow","Snow","Light¦load"),("Rain","Rain","Medium¦load"),("Sakura","Sakura","Medium¦load"),
        ("Leaves","Leaves","Medium¦load"),("Fireflies","Fireflies","Light¦load"),("Stars","Stars","Light¦load"),("Fog","Fog","Heavy¦load")
    ];

    private EffectsStage? effectsStage;

    private void EffectsPage()
    {
        var s=Draft;effectsStage=null;windowMotionShown=false;
        var tiles=new List<(Button Tile,string Kind)>();
        var now=CardNote("");AutomationProperties.SetAutomationId(now,"effect-now");
        var tuning=PageCard("How it looks¦effects",
            EffectSlider("How many particles¦effects","Intensity",nameof(Settings.DesktopEffectIntensity),s.DesktopEffectIntensity,10,100,50,value=>s.DesktopEffectIntensity=value),
            EffectSlider("Speed¦effects","Speed",nameof(Settings.DesktopEffectSpeed),s.DesktopEffectSpeed,25,200,100,value=>s.DesktopEffectSpeed=value),
            EffectSlider("Size¦effects","Size",nameof(Settings.DesktopEffectSize),s.DesktopEffectSize,50,200,100,value=>s.DesktopEffectSize=value),
            EffectSlider("Wind¦effects","Wind",nameof(Settings.DesktopEffectWind),s.DesktopEffectWind,-100,100,0,value=>s.DesktopEffectWind=value));
        // Snow and rain come in three looks and may settle on windows (mockups mk45-settle, mk58-weload).
        var styles=new List<(Button Tile,string Style)>();
        Border weather=null!,rest=null!;
        var looks=new UniformGrid{Columns=3};UI.LocalizedName(looks,"Snow and rain look");
        foreach(var (style,label,note) in new[]{("Classic","As now¦effects","Dots and straight strokes¦effects"),("Soft","Soft¦effects","Higher load¦effects"),("Depth","With depth¦effects","Noticeably higher load¦effects")})
        {
            var tile=PetTile(WeatherStylePicture(style),label,note,false,()=>{s.DesktopEffectParticleStyle=style;Paint();Save();},captionLeft:true);
            AutomationProperties.SetAutomationId(tile,"effect-style-"+style);
            styles.Add((tile,style));looks.Children.Add(tile);
        }
        weather=PageCard("Snow and rain¦effects",
            CardBlock("How snow and rain look¦effects","",looks),
            CardRow("Snow settles on windows and the dock¦effects","Raindrops break against them.¦effects",GeneralSwitch(s.DesktopEffectSettle,on=>s.DesktopEffectSettle=on)));
        var pauses=new UniformGrid{Columns=2};UI.LocalizedName(pauses,"When the effect rests");
        pauses.Children.Add(PauseTile("Pause the effect in full-screen programs","A program on the whole screen¦effects","A film, a game, a presentation¦effects",PausePicture("film"),s.DesktopEffectPauseFullscreen,on=>s.DesktopEffectPauseFullscreen=on));
        pauses.Children.Add(PauseTile("Pause the effect during games and in Gaming mode","Games¦effects","And in Gaming mode¦effects",PausePicture("game"),s.DesktopEffectPauseGames,on=>s.DesktopEffectPauseGames=on));
        pauses.Children.Add(PauseTile("Pause the effect on battery power","On battery¦effects","When the laptop is not charging¦effects",PausePicture("battery"),s.DesktopEffectPauseBattery,on=>s.DesktopEffectPauseBattery=on));
        pauses.Children.Add(PauseTile("Pause the effect under a maximized window","A maximized window¦effects","The desktop is covered anyway¦effects",PausePicture("window"),s.DesktopEffectPauseMaximized,on=>s.DesktopEffectPauseMaximized=on));
        rest=PageCard("When to rest¦effects",CardBlock("Stop the effect¦effects","",pauses));

        void Paint()
        {
            foreach(var (tile,kind) in tiles)
            {
                MarkTile(tile,kind==s.DesktopEffect);
                AutomationProperties.SetItemStatus(tile,kind==s.DesktopEffect?Localization.Text("Selected"):"");
            }
            foreach(var (tile,style) in styles)
            {
                MarkTile(tile,style==s.DesktopEffectParticleStyle);
                AutomationProperties.SetItemStatus(tile,style==s.DesktopEffectParticleStyle?Localization.Text("Selected"):"");
            }
            string falls=EffectNow(s);
            now.Text=s.DesktopEffect switch
            {
                "Seasons"=>Localization.Format("Now: {0}.",Localization.Text(EffectName(falls))),
                "Weather" when WeatherService.Key(s).Length==0=>Localization.Format("Choose a city on the Weather page to follow it. Until then: {0}.",Localization.Text(EffectName(falls))),
                "Weather" when falls=="None"=>Localization.Text("Nothing is falling outside right now."),
                "Weather"=>Localization.Format("Now: {0}.",Localization.Text(EffectName(falls))),
                _=>""
            };
            now.Visibility=now.Text.Length>0?Visibility.Visible:Visibility.Collapsed;
            foreach(var card in new[]{tuning,weather,rest})DependRows(card,s.DesktopEffect!="None","","Effects","Effect","effect-Seasons","Choose an effect first¦need");
            effectsStage?.Show(s,EffectNow(s));
        }
        Button Tile(string kind,string label,string? note,FrameworkElement art)
        {
            var tile=PetTile(art,label,note,false,()=>{s.DesktopEffect=kind;Paint();Save();},captionLeft:true);
            AutomationProperties.SetAutomationId(tile,"effect-"+kind);
            // The tile under the pointer plays on the preview; the choice itself waits for a click.
            void Try(bool on){if(on)ShowSoftWindows(false);effectsStage?.Try(on?kind:null);}
            tile.MouseEnter+=(_,_)=>Try(true);tile.MouseLeave+=(_,_)=>Try(false);
            tile.GotKeyboardFocus+=(_,_)=>Try(true);tile.LostKeyboardFocus+=(_,_)=>Try(false);
            tiles.Add((tile,kind));
            return tile;
        }
        var choices=new UniformGrid{Columns=4};UI.LocalizedName(choices,"Effect");
        foreach(var (kind,label,load) in EffectChoices)choices.Children.Add(Tile(kind,label,null,EffectPicture(112,load,kind)));
        var picks=new UniformGrid{Columns=2};UI.LocalizedName(picks,"Automatic effect");
        picks.Children.Add(Tile("Seasons","By season","Snow in winter, sakura in spring, leaves in autumn",EffectPicture(112,"","Snow","Sakura","Fireflies","Leaves")));
        string city=s.WeatherCity.Split(',')[0].Trim();
        var outside=EffectPicture(112,"","Rain");
        var place=CardScene.Chip(Localization.Format("{0}, rain¦effects",city.Length>0?city:Localization.Text("Your city¦effects")));
        var sky=new WeatherArtwork{Code=61,DecorativeMotion=false,Width=20,Height=20,Margin=new(-3,0,7,0),IsHitTestVisible=false};
        var words=(UIElement)place.Child;place.Child=null;place.Child=new StackPanel{Orientation=Orientation.Horizontal,Children={sky,words}};
        place.HorizontalAlignment=HorizontalAlignment.Center;place.VerticalAlignment=VerticalAlignment.Center;((Grid)outside.Child).Children.Add(place);
        picks.Children.Add(Tile("Weather","As outside","By the weather in your city",outside));

        page.Children.Add(TaggedCard("Effect",PageCard("Effect¦effects",CardBlock("What falls on the desktop¦effects","Point at a tile and the effect plays on the preview. The badge shows the load.",choices))));
        page.Children.Add(TaggedCard("Automatic effect",PageCard("Let MayBi choose¦effects",CardBlock("Instead of your own choice¦effects","",picks),now)));
        page.Children.Add(TaggedCard("Effect look",tuning));
        page.Children.Add(TaggedCard("Effect look",weather));
        page.Children.Add(TaggedCard("Pause",rest));
        var soft=SoftWindowsCards(s);
        foreach(var part in new[]{choices,(FrameworkElement)picks,tuning,weather,rest})part.MouseEnter+=(_,_)=>ShowSoftWindows(false);
        page.Children.Add(TaggedCard("Soft windows",soft));
        page.Children.Add(TaggedCard("Soft windows",AdminWindowsCard(s)));
        Paint();

        Border EffectSlider(string title,string label,string key,int value,double min,double max,double usual,Action<int> change)
            =>CardRow(title,"",TrackNumber(label,key,value,min,max,usual," %",number=>{change((int)Math.Round(number));effectsStage?.Show(s,EffectNow(s));}));
    }

    // Seasons and weather show what they would draw today.
    private string EffectNow(Settings s)=>DesktopEffectPolicy.Resolve(s,DateTimeOffset.UtcNow,DateTime.Now,app.Weather?.Saved(s));

    private static string EffectName(string kind)=>kind switch
    {
        "Snow"=>"snow","Rain"=>"rain","Sakura"=>"sakura","Leaves"=>"autumn leaves","Fireflies"=>"fireflies","Stars"=>"stars","Fog"=>"fog",_=>"no effect"
    };

    // The same wallpaper on every tile with the real particles on it, standing still.
    // One style as it looks: snow above, rain below, over our own drawn mountain.
    private static Border WeatherStylePicture(string style)
    {
        var both=new UniformGrid{Columns=1,Rows=2,Height=232};
        foreach(var (kind,label) in new[]{("Snow","Snow"),("Rain","Rain")})
        {
            var scene=new Grid{ClipToBounds=true,Margin=new(0,0,0,kind=="Snow"?2:0),
                Background=new ImageBrush(new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/Art/maybi-mountain.jpg"))){Stretch=Stretch.UniformToFill}};
            scene.Children.Add(new DesktopEffectLayer(new(kind,90,100,130,kind=="Rain"?12:0,style),420){Still=true});
            var chip=new Border{Child=UI.Text(Localization.Text(label),10.5,Brushes.White),CornerRadius=new(8),Padding=new(8,2,8,3),Background=UI.Brush("#8C101218"),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new(8,8,0,0),LayoutTransform=Transform.Identity};
            ((TextBlock)chip.Child).Margin=new(0);
            scene.Children.Add(chip);both.Children.Add(scene);
        }
        var picture=new Border{Child=both,CornerRadius=new(14),IsHitTestVisible=false};
        picture.SizeChanged+=(_,_)=>picture.Clip=new RectangleGeometry(new(0,0,picture.ActualWidth,picture.ActualHeight),14,14);
        MayFinderAppearance.Preserve(picture);
        return picture;
    }

    private static Border EffectPicture(double height,string load,params string[] kinds)
    {
        var scene=new Grid();
        var strips=new UniformGrid{Rows=1};
        foreach(string kind in kinds)
        {
            var strip=new Grid{ClipToBounds=true};
            if(kind is "Fireflies" or "Stars")strip.Children.Add(new Border{Background=UI.Brush("#8C060B1C")});
            // A still tile is too small to catch the drifting clouds, so the haze itself is laid over it (mockup v3-16).
            if(kind=="Fog")strip.Children.Add(new Border{Background=new LinearGradientBrush(new GradientStopCollection{new(Color.FromArgb(40,220,228,236),0),new(Color.FromArgb(170,224,231,238),.72),new(Color.FromArgb(120,224,231,238),1)},90)});
            if(DesktopEffectLayer.Draws(kind))strip.Children.Add(new DesktopEffectLayer(new(kind,kind switch{"Fog"=>100,"Fireflies"=>900,"Leaves"=>300,_=>150},100,kind=="Leaves"?100:kinds.Length>1?110:130,kind=="Rain"?12:0),420){Still=true});
            strips.Children.Add(strip);
        }
        scene.Children.Add(strips);
        if(load.Length>0)
        {
            string color=load.StartsWith("Light",StringComparison.Ordinal)?"#5BE07F":load.StartsWith("Medium",StringComparison.Ordinal)?"#FFC04D":"#FF6B5E";
            var words=UI.Caption(load,11,Brushes.White);words.FontWeight=FontWeights.SemiBold;words.VerticalAlignment=VerticalAlignment.Center;MayFinderAppearance.Preserve(words);
            scene.Children.Add(new Border{CornerRadius=new(9),Padding=new(8,3,9,4),Margin=new(8,8,0,0),Background=UI.Brush("#C814161C"),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
                Child=new StackPanel{Orientation=Orientation.Horizontal,Children={new Ellipse{Width=7,Height=7,Fill=UI.Brush(color),Margin=new(0,1,6,0),VerticalAlignment=VerticalAlignment.Center},words}}});
        }
        var frame=new Border{Child=scene,Height=height,ClipToBounds=true,CornerRadius=new(16,16,0,0),Background=PreviewCardWallpaper,IsHitTestVisible=false};
        frame.SizeChanged+=(_,_)=>scene.Clip=new RectangleGeometry(new Rect(0,0,frame.ActualWidth,height+16),16,16);
        return frame;
    }

    // ---- Preview

    private void ShowEffectsStage()
    {
        if(windowMotionShown&&windowMotionStage!=null)
        {
            windowMotionStage.Height=CardSceneHeight;
            PublishEffectsScene(windowMotionStage,"Soft windows");
            return;
        }
        effectsStage??=new();
        effectsStage.Scene.Height=CardSceneHeight;
        effectsStage.Show(Draft,EffectNow(Draft));
        PublishEffectsScene(effectsStage.Scene,"Effects");
    }

    private void PublishEffectsScene(FrameworkElement scene,string title)
    {
        desktopOverviewScene=scene;appearancePreviewBody.Child=scene;
        appearancePreviewName.Text=desktopOverviewTitle=Localization.Text(title);
        appearancePreviewValue.Text="";
    }

    // The effect falls behind an ordinary window, exactly as on the desktop.
    private sealed class EffectsStage
    {
        private readonly DesktopEffectLayer layer=new(new("None",50,100,100,0),1080);
        private readonly TextBlock name=UI.Text("",12.5,Brushes.White),load=UI.Text("",12.5,UI.Brush("#B9BDC7"));
        private readonly Border chip;
        private Settings shown=new();
        private string kind="None";
        private string? tried;
        internal CardScene Scene {get;}

        internal EffectsStage()
        {
            name.FontWeight=FontWeights.SemiBold;name.Margin=new(0,0,8,0);name.FontSize=load.FontSize=12;name.FontFamily=load.FontFamily=SettingsTheme.Body;
            foreach(var words in new[]{name,load}){words.TextWrapping=TextWrapping.NoWrap;words.VerticalAlignment=VerticalAlignment.Center;MayFinderAppearance.Preserve(words);}
            chip=new Border{LayoutTransform=new ScaleTransform(.75,.75),CornerRadius=new(11),Padding=new(11,6,12,7),Margin=new(14,14,0,0),Background=UI.Brush("#D815181D"),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false,
                Child=new StackPanel{Orientation=Orientation.Horizontal,Children={new Ellipse{Width=6,Height=6,Fill=SettingsTheme.NeutralAccent,Margin=new(0,1,8,0),VerticalAlignment=VerticalAlignment.Center},name,load}}};
            UI.LocalizedName(layer,"Effects preview");
            Scene=new CardScene(layer,ProgramWindow(),chip){Background=Brushes.Transparent,OwnCaption=true};
            AutomationProperties.SetAutomationId(Scene,"effects-preview");
        }

        internal string Playing=>layer.Current.Kind;

        internal void Show(Settings s,string kind){shown=s;this.kind=kind;Draw();}
        internal void Try(string? kind){tried=kind;Draw();}

        private void Draw()
        {
            string plays=tried is null or "Seasons" or "Weather"?tried=="Weather"?"Rain":tried=="Seasons"&&!DesktopEffectLayer.Draws(kind)?"Snow":kind:tried;
            layer.Configure(DesktopEffectLayer.Look.From(shown) with {Kind=plays});
            var choice=EffectChoices.FirstOrDefault(item=>item.Kind==plays);
            name.Text=Localization.Text(choice.Label??"No effect");load.Text=string.IsNullOrEmpty(choice.Load)?"":Localization.Text(choice.Load);
            name.Margin=new(0,0,load.Text.Length>0?8:0,0);
        }

        internal static Border ProgramWindow()
        {
            var title=UI.Caption("Program window¦effects",11.5,UI.Brush("#E9EBF0"));title.FontWeight=FontWeights.SemiBold;title.VerticalAlignment=VerticalAlignment.Center;MayFinderAppearance.Preserve(title);
            var buttons=new Path{Data=Geometry.Parse("M0,4 h8 M20,0 h8 v8 h-8 z M40,0 l8,8 M48,0 l-8,8"),Stroke=UI.Brush("#9BA0AC"),StrokeThickness=1,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,4,0)};
            var head=new DockPanel{Height=28,LastChildFill=true};
            var dot=new Ellipse{Width=9,Height=9,Fill=UI.Brush("#3D8BE8"),Margin=new(0,0,8,0),VerticalAlignment=VerticalAlignment.Center};
            DockPanel.SetDock(dot,Dock.Left);DockPanel.SetDock(buttons,Dock.Right);head.Children.Add(dot);head.Children.Add(buttons);head.Children.Add(title);
            var body=new StackPanel{Margin=new(0,4,0,0)};
            foreach(double length in new[]{270d,330,300,210})body.Children.Add(new Border{Height=6,Width=length,CornerRadius=new(3),Background=UI.Brush("#2BFFFFFF"),HorizontalAlignment=HorizontalAlignment.Left,Margin=new(0,5,0,5)});
            return new Border{Width=400,Height=138,CornerRadius=new(12),Background=UI.Brush("#FA1D2026"),BorderBrush=UI.Brush("#33FFFFFF"),BorderThickness=new(1),Padding=new(13,2,13,0),
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(0,0,0,28),IsHitTestVisible=false,Child=new StackPanel{Children={head,body}}};
        }
    }
}
