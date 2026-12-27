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

// The Frame glow page of mockup v3-13: the kind of light, its colors and the parts that glow are picked
// on pictures drawn by the real glow, and pointing at a picture tries it in the preview.
public sealed partial class SettingsWindow
{
    private static readonly string[] FrameGlowSwatches=["#7C5CFF","#22D3EE","#FF2BD6","#FF2D55","#FF8A3D","#FFD45C","#3BFFB0","#60A5FA","#FFFFFF"];
    private static readonly string[] FrameGlowOwnColors=["#7C5CFF","#22D3EE","#3BFFB0","#FF2D55","#FFD45C","#FFFFFF"];
    private static readonly string[] FrameGlowParts=["Edge","Island","LeftCapsule","RightCapsule","Activities"];
    private FrameGlowStage? frameGlowStage;

    private FrameGlowLook GlowLook(Settings s,string? preset=null,string? form=null)
    {
        // In silence the sample cover shows what the colors of a song would give.
        var music=app.AmbientAudio?.CoverColors??default;
        if(music.Primary.A==0)music=SampleCover;
        if(form!=null){s=PreferenceReset.CloneOf(s);s.FrameGlowForm=form;}
        return FrameGlowLook.From(s,ThemePalette.LiveAccent(ThemeSurface.Island,s),music,preset);
    }

    private static bool GlowPart(Settings s,string part)=>part switch
        {"Edge"=>s.FrameGlowEdge,"Island"=>s.FrameGlowIsland,"LeftCapsule"=>s.FrameGlowLeftCapsule,"RightCapsule"=>s.FrameGlowRightCapsule,_=>s.FrameGlowActivities};

    private void FrameGlowSettings()
    {
        var s=Draft;frameGlowStage=null;
        var cards=new List<Border>();
        var forms=Settings.FrameGlowForms;
        var formPictures=forms.Select(_=>new Image{Stretch=Stretch.UniformToFill}).ToArray();
        var stylePictures=FrameGlowPresets.All.Select(_=>new Image{Stretch=Stretch.UniformToFill}).ToArray();
        var partPictures=FrameGlowParts.Select(_=>new Image{Stretch=Stretch.UniformToFill}).ToArray();
        void Paint()
        {
            for(int i=0;i<forms.Length;i++)formPictures[i].Source=FrameGlowPreview.Picture(GlowLook(s,form:forms[i]),new(560,126),1,FrameGlowParts,s.FrameGlowEdgeSpan/100d);
            for(int i=0;i<stylePictures.Length;i++)stylePictures[i].Source=FrameGlowPreview.Picture(GlowLook(s,FrameGlowPresets.All[i].Id),new(180,76),.62,["Edge","Island","LeftCapsule","RightCapsule"],1);
            for(int i=0;i<partPictures.Length;i++)partPictures[i].Source=FrameGlowPreview.Picture(GlowLook(s),new(180,76),.62,[FrameGlowParts[i]],1,whole:true);
        }
        void ShowState()
        {
            foreach(var card in cards)DependRows(card,s.FrameGlowEnabled,"Frame glow is on¦row","FrameGlow","Glow view","Light up the top edge");
        }

        var reason=UI.Caption(FrameGlowReason(),12,SettingsTheme.Quiet);
        var kinds=StageTiles("Glow view",new[]
            {("Aura¦frameglow","A thin line at the edge and a soft halo"),("Silk¦frameglow","Ribbons of color flow around the island and the capsules"),("Dawn¦frameglow","Wide soft light from above"),("Lights¦frameglow","Spots of light drift and gather at the island")}
            .Select((item,index)=>(item.Item1,item.Item2,(FrameworkElement)GlowPictureFrame(formPictures[index],90),(Func<bool>)(()=>s.FrameGlowForm==forms[index]),(Action)(()=>{s.FrameGlowForm=forms[index];Paint();}))).ToArray());
        kinds.Columns=2;
        Try(kinds,index=>frameGlowStage?.Try(null,forms[index]));
        var view=CardBlock("How the top edge glows¦frameglow","Point at a picture and the light changes in the preview.",kinds);
        page.Children.Add(TaggedCard("Glow view",PageCard("Glow view¦card",
            CardRow(RowLayout(LiveHeading("Frame glow is on¦row",reason),GestureSwitch("Light up the top edge",s.FrameGlowEnabled,on=>{s.FrameGlowEnabled=on;ShowState();}))),view)));
        cards.Add(view);

        var styles=StageTiles("Styles",FrameGlowPresets.All.Select((preset,index)=>(preset.Title+"¦frameglow",(string?)null,(FrameworkElement)GlowPictureFrame(stylePictures[index],62),
            (Func<bool>)(()=>s.FrameGlowPreset==preset.Id),(Action)(()=>{s.FrameGlowPreset=preset.Id;Paint();}))).ToArray());
        styles.Columns=5;
        Try(styles,index=>frameGlowStage?.Try(FrameGlowPresets.All[index].Id,null));
        Border own=null!;
        void ShowOwn(){own.IsEnabled=s.FrameGlowColorSource=="Custom";own.Opacity=own.IsEnabled?1:.45;}
        var sources=Settings.FrameGlowColorSources;
        own=CardRow("First and second color¦frameglow","They work when “Own” is chosen.",new StackPanel{Orientation=Orientation.Horizontal,Children=
        {
            GlowSwatches("First color",()=>s.FrameGlowColor1,value=>{s.FrameGlowColor1=value;Paint();}),
            GlowSwatches("Second color",()=>s.FrameGlowColor2,value=>{s.FrameGlowColor2=value;Paint();})
        }});
        var tint=TaggedCard("Glow colors",PageCard("Colors¦frameglow",
            CardBlock("Ready combinations¦frameglow","",styles),
            CardRow("Where the color comes from¦frameglow","",StartChoice("Glow colors",["Ready¦frameglow","Accent¦frameglow","From the cover¦frameglow","Own¦frameglow"],Math.Max(0,Array.IndexOf(sources,s.FrameGlowColorSource)),index=>{s.FrameGlowColorSource=sources[index];ShowOwn();Paint();})),
            own));
        ShowOwn();page.Children.Add(tint);cards.Add(tint);

        void SetPart(string part)
        {
            bool on=!GlowPart(s,part);
            switch(part){case "Edge":s.FrameGlowEdge=on;break;case "Island":s.FrameGlowIsland=on;break;case "LeftCapsule":s.FrameGlowLeftCapsule=on;break;case "RightCapsule":s.FrameGlowRightCapsule=on;break;default:s.FrameGlowActivities=on;break;}
        }
        string[] partTitles=["Screen edge¦frameglow","Island¦frameglow","Left capsule¦frameglow","Right capsule¦frameglow","Activities¦frameglow"];
        var what=StageTiles("What glows",FrameGlowParts.Select((part,index)=>
        {
            var mark=new CheckDot(GlowPart(s,part)){HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(0,0,7,6)};
            var frame=GlowPictureFrame(partPictures[index],62);((Grid)frame.Child).Children.Add(mark);
            return (partTitles[index],(string?)null,(FrameworkElement)frame,(Func<bool>)(()=>GlowPart(s,part)),(Action)(()=>{SetPart(part);mark.Set(GlowPart(s,part));}));
        }).ToArray());
        var parts=TaggedCard("What glows",PageCard("What glows¦card",CardBlock("Tick what you need¦frameglow","",what)));
        page.Children.Add(parts);cards.Add(parts);

        FrameworkElement Percent(string label,string key,int value,double min,double max,double usual,Action<int> change)
            =>TrackNumber(label,key,value,min,max,usual," %",number=>change((int)Math.Round(number)),5);
        var rates=Settings.FrameGlowFrameRates;
        var light=TaggedCard("Light",PageCard("Light¦frameglow",
            CardRow("Brightness¦frameglow","",Percent("Glow brightness","frame-glow-brightness",s.FrameGlowBrightness,20,100,80,value=>s.FrameGlowBrightness=value)),
            CardRow("Size of the glow¦frameglow","",Percent("Glow size","frame-glow-size",s.FrameGlowSize,50,250,100,value=>s.FrameGlowSize=value)),
            CardRow("Bright line at the edge¦frameglow","",Percent("Bright line at the edge","frame-glow-line",s.FrameGlowLine,0,200,100,value=>s.FrameGlowLine=value)),
            CardRow("Length along the edge¦frameglow","",Percent("Edge length","frame-glow-span",s.FrameGlowEdgeSpan,20,100,100,value=>s.FrameGlowEdgeSpan=value)),
            CardRow("Speed¦frameglow","",Percent("Glow speed","frame-glow-speed",s.FrameGlowSpeed,25,300,100,value=>s.FrameGlowSpeed=value)),
            CardRow("Breathe with the music¦frameglow","",GestureSwitch("Breathe with the music",s.FrameGlowMusic,on=>s.FrameGlowMusic=on)),
            CardRow("Smoothness¦frameglow","Economy moves the light 30 times a second, smooth 60.",StartChoice("Glow smoothness",["Economy¦frameglow","Smooth¦frameglow"],Math.Max(0,Array.IndexOf(rates,s.FrameGlowFrameRate)),index=>s.FrameGlowFrameRate=rates[index]))));
        page.Children.Add(light);cards.Add(light);

        var pauses=new UniformGrid{Columns=2};
        UI.LocalizedName(pauses,"When to step aside");
        pauses.Children.Add(PauseTile("Hide in full-screen apps","Program on the whole screen¦frameglow","The light hides",PausePicture("film"),s.FrameGlowPauseFullscreen,on=>s.FrameGlowPauseFullscreen=on));
        pauses.Children.Add(PauseTile("Hide during games and in Gaming mode","Games¦frameglow","The light hides",PausePicture("game"),s.FrameGlowPauseGames,on=>s.FrameGlowPauseGames=on));
        pauses.Children.Add(PauseTile("Stand still on battery power","On battery¦frameglow","The light stands still but stays on",PausePicture("battery"),s.FrameGlowStillOnBattery,on=>s.FrameGlowStillOnBattery=on));
        pauses.Children.Add(PauseTile("Hide the glow from screenshots and screen sharing","Screenshots and screen sharing¦frameglow","There will be no light on them",PausePicture("shot"),s.FrameGlowHideFromCapture,on=>s.FrameGlowHideFromCapture=on));
        var aside=TaggedCard("When to step aside",PageCard("When not to disturb¦frameglow",CardBlock("Hide or stop the light¦frameglow","",pauses),
            CardBlock("In these programs too¦frameglow","",ProgramChips("Add a program the light hides in",s.FrameGlowExcludedApps,
                shortcut=>shortcut.AppId!=null?null:WorkspaceService.MatchExecutable(shortcut.Target),program=>(ProgramTitle(program),new Shortcut{Name=ProgramTitle(program),Target=program})))));
        page.Children.Add(aside);cards.Add(aside);
        Paint();ShowState();

        void Try(UniformGrid grid,Action<int> show)
        {
            var tiles=grid.Children.OfType<Button>().ToArray();
            for(int i=0;i<tiles.Length;i++)
            {
                int index=i;
                tiles[i].MouseEnter+=(_,_)=>show(index);
                tiles[i].MouseLeave+=(_,_)=>frameGlowStage?.Try(null,null);
            }
        }
    }

    private string FrameGlowReason()
    {
        if(!app.Settings.FrameGlowEnabled)return "A soft light flows around the island and the capsules.";
        return app.FrameGlow?.PauseReason switch
        {
            "Game"=>"Hidden now: a game is running.","Fullscreen"=>"Hidden now: an app fills the screen.","Hidden"=>"Hidden now: the island is hidden.",
            "Contrast"=>"Hidden now: high contrast is on.","Empty"=>"Nothing is chosen to glow.",
            _=>app.FrameGlow?.Still==true?"Standing still now: animations are off or the computer runs on battery.":"A soft light flows around the island and the capsules."
        };
    }

    // ---- Parts of the page

    // A tick in a circle for pictures of which several can be on.
    private sealed class CheckDot:Border
    {
        private readonly Path tick=new(){Data=Geometry.Parse("M0,3.6 L3.2,6.8 9,0"),Stroke=UI.Brush("#33190D"),StrokeThickness=1.8,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
            StrokeLineJoin=PenLineJoin.Round,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        internal CheckDot(bool on)
        {
            Width=Height=20;CornerRadius=new(10);BorderThickness=new(1.4);IsHitTestVisible=false;Child=tick;
            MayFinderAppearance.Preserve(this);Set(on);
        }
        internal void Set(bool on)
        {
            tick.Visibility=on?Visibility.Visible:Visibility.Collapsed;
            Background=on?SettingsTheme.NeutralAccent:UI.Brush("#30000000");BorderBrush=on?SettingsTheme.NeutralAccent:UI.Brush("#80FFFFFF");
        }
    }

    // A small picture beside its name; the outline and the tick say whether it is on.
    private Button PauseTile(string identity,string title,string note,FrameworkElement picture,bool value,Action<bool> change)
    {
        bool on=value;
        var mark=new CheckDot(on){VerticalAlignment=VerticalAlignment.Center,Margin=new(10,0,10,0)};
        var name=UI.Caption(title,13,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.Wrap;
        var hint=UI.Caption(note,11,SettingsTheme.Quiet);hint.TextWrapping=TextWrapping.Wrap;hint.Margin=new(0,2,0,0);
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(12,0,0,0),Children={name,hint}};
        var body=new DockPanel{MinHeight=54};
        DockPanel.SetDock(picture,Dock.Left);DockPanel.SetDock(mark,Dock.Right);
        body.Children.Add(picture);body.Children.Add(mark);body.Children.Add(words);
        var tile=UI.CaptionButton(identity,()=>{});
        tile.Content=body;tile.Padding=new(6);tile.Margin=new(0,0,8,8);tile.Tag=new CornerRadius(14);tile.Background=SettingsTheme.CardRaised;tile.Cursor=System.Windows.Input.Cursors.Hand;
        tile.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        UI.LocalizedName(tile,identity);
        void Mark(){MarkTile(tile,on);mark.Set(on);AutomationProperties.SetItemStatus(tile,Localization.Text(on?"On":"Off"));}
        tile.Click+=(_,_)=>{on=!on;change(on);Mark();Save();};
        Mark();MayFinderAppearance.Preserve(tile);
        return tile;
    }

    private static Border PausePicture(string kind)
    {
        var scene=new Grid{Width=78,Height=52};
        var white=Brushes.White;
        Path Glyph(string data,double size,Brush fill)=>new(){Data=Geometry.Parse(data),Fill=fill,Width=size,Height=size,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        if(kind=="film")
        {
            scene.Children.Add(new Ellipse{Width=26,Height=26,Fill=UI.Brush("#B814161B")});
            var play=Glyph("M0,0 L9,5.5 0,11 Z",11,white);play.Margin=new(3,0,0,0);scene.Children.Add(play);
            scene.Children.Add(new Border{Height=3,CornerRadius=new(1.5),Background=UI.Brush("#70FFFFFF"),VerticalAlignment=VerticalAlignment.Bottom,Margin=new(6,0,6,6)});
            scene.Children.Add(new Border{Height=3,Width=28,CornerRadius=new(1.5),Background=UI.Brush("#F0503C"),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(6,0,0,6)});
        }
        else if(kind=="game")
        {
            scene.Children.Add(new Border{Background=UI.Brush("#59101622")});
            scene.Children.Add(Icons.Create("gamepad",28,white));
        }
        else if(kind=="battery")
        {
            scene.Children.Add(new Border{Background=UI.Brush("#8C0A0F18")});
            var cell=new Grid{Width=38,Height=18,Children=
            {
                new Border{CornerRadius=new(5),BorderThickness=new(1.8),BorderBrush=white,Margin=new(0,0,4,0)},
                new Border{Width=3,Height=7,CornerRadius=new(0,2,2,0),Background=white,HorizontalAlignment=HorizontalAlignment.Right},
                new Border{Width=9,CornerRadius=new(2.5),Background=UI.Brush("#FFB13D"),HorizontalAlignment=HorizontalAlignment.Left,Margin=new(4,4,0,4)}
            }};
            scene.Children.Add(cell);
        }
        else if(kind=="window")
        {
            // A window over the whole desktop: its title line with the buttons, a side list and lines of text.
            var ink=UI.Brush("#8A93A3");
            scene.Children.Add(new Border{Background=UI.Brush("#F3F4F8")});
            scene.Children.Add(new Border{Background=UI.Brush("#DDE1EA"),Width=20,HorizontalAlignment=HorizontalAlignment.Left,Margin=new(0,10,0,0)});
            scene.Children.Add(new Path{Data=Geometry.Parse("M0,2.5 h5 M9,0 h5 v5 h-5 z M18,0 l5,5 M23,0 l-5,5"),Stroke=UI.Brush("#30343C"),StrokeThickness=1,
                HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new(0,3,5,0)});
            for(int i=0;i<4;i++)scene.Children.Add(new Border{Height=2.6,Width=i%2==0?40:32,CornerRadius=new(1.3),Background=ink,Opacity=.7,
                HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new(29,18+i*7,0,0)});
        }
        else
        {
            scene.Children.Add(new Border{Background=UI.Brush("#330A0F18")});
            scene.Children.Add(new Rectangle{RadiusX=5,RadiusY=5,Stroke=white,StrokeThickness=1.4,StrokeDashArray=new([3,2.4]),Margin=new(9,8,9,8)});
            scene.Children.Add(new Ellipse{Width=16,Height=16,Stroke=white,StrokeThickness=1.6,Fill=UI.Brush("#F0503C")});
        }
        // The fixed clip rounds the window picture too: a border does not clip its child by itself.
        return new Border{Child=scene,Width=78,Height=52,CornerRadius=new(10),ClipToBounds=true,Clip=new RectangleGeometry(new Rect(0,0,78,52),10,10),Background=PreviewCardWallpaper,IsHitTestVisible=false};
    }

    // Round colors; a color set earlier that is not among them takes the last place.
    private WrapPanel GlowSwatches(string name,Func<string> read,Action<string> change)
    {
        var row=new WrapPanel{Margin=new(name=="First color"?0:14,0,0,0)};UI.LocalizedName(row,name);
        string current=read();
        var colors=FrameGlowOwnColors.Contains(current,StringComparer.OrdinalIgnoreCase)?FrameGlowOwnColors:[..FrameGlowOwnColors[..^1],current];
        var buttons=new List<(Button Button,string Hex)>();
        void Mark()
        {
            foreach(var (button,hex) in buttons)
            {
                bool on=string.Equals(hex,read(),StringComparison.OrdinalIgnoreCase);
                button.BorderThickness=new(2);button.BorderBrush=on?SettingsTheme.Bone:Brushes.Transparent;
                AutomationProperties.SetItemStatus(button,on?Localization.Text("Selected"):"");
            }
        }
        foreach(string hex in colors)
        {
            var button=UI.CaptionButton(hex,()=>{change(hex);Mark();Save();});
            button.Content=new Ellipse{Width=20,Height=20,Fill=new SolidColorBrush(FrameGlowPresets.ParseColor(hex)??Colors.White)};
            button.Width=button.Height=button.MinHeight=28;button.MinWidth=28;button.Padding=new(0);button.Margin=new(0,0,4,0);button.Tag=new CornerRadius(14);button.Background=Brushes.Transparent;
            AutomationProperties.SetName(button,hex);AutomationProperties.SetAutomationId(button,"frame-glow-color"+(name=="First color"?"1-":"2-")+hex.TrimStart('#'));
            MayFinderAppearance.Preserve(button);
            buttons.Add((button,hex));row.Children.Add(button);
        }
        Mark();
        return row;
    }

    private static Border GlowPictureFrame(Image picture,double height)
    {
        picture.HorizontalAlignment=HorizontalAlignment.Center;picture.VerticalAlignment=VerticalAlignment.Top;
        var frame=new Border{Child=new Grid{Children={new Border{Background=UI.Brush("#8C080D1A")},picture}},Height=height,ClipToBounds=true,CornerRadius=new(14,14,0,0),Background=PreviewCardWallpaper,IsHitTestVisible=false};
        // CornerRadius alone does not cut the picture: without this clip its square top corners stick out of the tile.
        frame.SizeChanged+=(_,e)=>frame.Clip=TopRounded(e.NewSize.Width,e.NewSize.Height,13);
        return frame;
    }

    private static Geometry TopRounded(double width,double height,double radius)
    {
        radius=Math.Min(radius,Math.Min(width,height)/2);
        var figure=new PathFigure{StartPoint=new(0,height),IsClosed=true};
        figure.Segments.Add(new LineSegment(new(0,radius),true));
        figure.Segments.Add(new ArcSegment(new(radius,0),new(radius,radius),0,false,SweepDirection.Clockwise,true));
        figure.Segments.Add(new LineSegment(new(width-radius,0),true));
        figure.Segments.Add(new ArcSegment(new(width,radius),new(radius,radius),0,false,SweepDirection.Clockwise,true));
        figure.Segments.Add(new LineSegment(new(width,height),true));
        var geometry=new PathGeometry([figure]);geometry.Freeze();
        return geometry;
    }

    // ---- Preview

    private void ShowFrameGlowStage()
    {
        frameGlowStage??=new(GlowLook,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter);
        frameGlowStage.Show(Draft);
        frameGlowStage.Scene.Height=CardSceneHeight;
        desktopOverviewScene=frameGlowStage.Scene;
        appearancePreviewBody.Child=frameGlowStage.Scene;
        appearancePreviewName.Text=desktopOverviewTitle=Localization.Text("Frame glow");
        appearancePreviewValue.Text="";
    }

    private sealed class FrameGlowStage
    {
        private readonly Func<Settings,string?,string?,FrameGlowLook> read;
        private readonly bool assistant,character;
        private readonly FrameGlowPreview light=new();
        private readonly Canvas words=new(){IsHitTestVisible=false};
        private Settings shown=new();
        private string? preset,form;
        internal CardScene Scene {get;}

        internal FrameGlowStage(Func<Settings,string?,string?,FrameGlowLook> read,bool assistant,bool character)
        {
            this.read=read;this.assistant=assistant;this.character=character;
            UI.LocalizedName(light,"Frame glow preview");
            Scene=new CardScene(new Border{Background=UI.Brush("#6B070B18")},light,words){Background=Brushes.Transparent,OwnCaption=true};
            AutomationProperties.SetAutomationId(Scene,"frame-glow-preview");
            Scene.Stage.SizeChanged+=(_,e)=>{if(e.WidthChanged)Write();};
        }

        internal void Show(Settings s){shown=s;Paint();Write();}
        internal void Try(string? preset,string? form){this.preset=preset;this.form=form;Paint();}

        private void Paint()
        {
            bool on=shown.FrameGlowEnabled||preset!=null||form!=null;
            light.Configure(read(shown,preset,form),on&&shown.FrameGlowEdge,on&&shown.FrameGlowIsland,on&&shown.FrameGlowLeftCapsule,on&&shown.FrameGlowRightCapsule,on&&shown.FrameGlowActivities,shown.FrameGlowEdgeSpan/100d,shown.FrameGlowActivities);
        }

        // What stands inside the island and the capsules, over the shapes the glow flows around.
        private void Write()
        {
            double width=Scene.Stage.ActualWidth;if(width<100)return;
            words.Children.Clear();
            double unit=FrameGlowPreview.Unit(width,shown.FrameGlowActivities);
            var (island,left,right,activity)=FrameGlowPreview.Places(width,unit,shown.FrameGlowActivities);
            void Inside(Rect place,FrameworkElement body)
            {
                body.HorizontalAlignment=HorizontalAlignment.Center;body.VerticalAlignment=VerticalAlignment.Center;
                Put(words,new Grid{Width=place.Width,Height=place.Height,Children={body}},place.X,place.Y);
            }
            TextBlock Text(string text)=>new(){Text=text,FontSize=11*unit,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White};
            var s=PreferenceReset.CloneOf(shown);
            s.ShowDate=false;s.WeatherOnClosed=false;s.DockEdge="Top";if(s.Preset!="Mac"){s.AlwaysTucked=false;s.SetIslandShape("Drop");}
            Inside(island,new IslandProfilePreview(s,false,assistant,character).Closed(island.Width,island.Height,s.PanelWidth,true,(w,h,slender)=>new ActivityVisual{Width=w,Height=h,WaveOnly=true,Slender=slender}));
            Inside(left,Text("↓ "+Localization.Text("646 KB/s¦art")));
            var icons=new StackPanel{Orientation=Orientation.Horizontal,Children={Text("EN")}};
            foreach(string name in new[]{"volume","bell"}){var icon=Icons.Create(name,12*unit,Brushes.White);icon.Margin=new(9*unit,0,0,0);icons.Children.Add(icon);}
            Inside(right,icons);
            if(shown.FrameGlowActivities)Inside(activity,Text("64 %"));
        }
    }
}
