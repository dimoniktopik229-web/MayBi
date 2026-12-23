using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

// The parts of the Wallpapers page (mockup mk28-14) that only read and write settings. The library, the Workshop
// and the lock screen share one controller and are put together in SettingsWallpapers.cs.
public sealed partial class SettingsWindow
{
    private static readonly (string Id,string Label)[] WallpaperTabs=
    {
        ("collection","Library¦wallpaper"),("workshop","Steam Workshop¦wallpaper"),("rotation","Changing wallpapers¦wallpaper"),
        ("pause","Pause¦wallpaper"),("lock","Lock screen¦wallpaper"),("settings","Settings¦wallpaper")
    };
    private Action<string>? selectWallpaperTab;

    // Search opens the tab that holds what was found.
    private void RevealWallpaperTab(string section,Control? target)
    {
        string? id=target==null?null:WallpaperTabs.Select(tab=>tab.Id).FirstOrDefault(tab=>
            SettingTree(page).OfType<FrameworkElement>().FirstOrDefault(view=>AutomationProperties.GetAutomationId(view)=="wallpaper-view:"+tab) is {} view&&SettingTree(view).Contains(target));
        id??=section switch{"Wallpaper Engine and Workshop"=>"workshop","Performance and pause"=>"pause","Library" or "Selected wallpaper"=>"collection",_=>null};
        if(id!=null)selectWallpaperTab?.Invoke(id);
    }

    private static TextBlock WallpaperCaps(string text)
    {
        var heading=UI.Text(Localization.Text(text).ToUpper(CultureInfo.CurrentCulture),11,SettingsTheme.NeutralAccent);
        heading.FontWeight=FontWeights.SemiBold;heading.Margin=new(0,12,0,7);heading.TextWrapping=TextWrapping.Wrap;
        AutomationProperties.SetName(heading,Localization.Text(text));AutomationProperties.SetHeadingLevel(heading,AutomationHeadingLevel.Level3);
        MayFinderAppearance.Preserve(heading);
        return heading;
    }

    // Name, slider and value on one short line of the side panel.
    private static Grid WallpaperSlider(string label,Slider slider,Func<double,string> text)
    {
        // The page's thin line with a round knob, over the slider the wallpaper controller listens to.
        var track=new ArcDial{Minimum=slider.Minimum,Maximum=slider.Maximum,Value=slider.Value,TickFrequency=slider.TickFrequency,IsSnapToTickEnabled=slider.IsSnapToTickEnabled,
            SmallChange=slider.SmallChange,LargeChange=slider.LargeChange,Label=label,VerticalAlignment=VerticalAlignment.Center};
        track.ShowTrack(double.NaN);UI.LocalizedName(track,label);AutomationProperties.SetAutomationId(track,"wallpaper-side-"+label.Split('¦')[0].ToLowerInvariant());
        track.ValueChanged+=(_,_)=>slider.Value=track.Value;slider.ValueChanged+=(_,_)=>track.Value=slider.Value;
        var row=new Grid{MinHeight=30*Accessibility.TextScale};
        row.ColumnDefinitions.Add(new(){Width=new GridLength(80*Accessibility.TextScale)});row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=new GridLength(48*Accessibility.TextScale)});
        var name=UI.Caption(label,12.5,SettingsTheme.Bone);name.VerticalAlignment=VerticalAlignment.Center;name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;
        var number=UI.Text(text(slider.Value),12.5,SettingsTheme.Bone);number.FontWeight=FontWeights.SemiBold;number.HorizontalAlignment=HorizontalAlignment.Right;number.VerticalAlignment=VerticalAlignment.Center;
        slider.ValueChanged+=(_,_)=>number.Text=text(slider.Value);
        Grid.SetColumn(track,1);Grid.SetColumn(number,2);
        row.Children.Add(name);row.Children.Add(track);row.Children.Add(number);
        return row;
    }

    // The page's usual line-and-number control over a slider that belongs to the wallpaper controller:
    // it acts at once, so it does not go through the draft.
    private FrameworkElement WallpaperTrack(string label,string id,Slider model,string unit,double usual)
    {
        var (view,dial,number)=TrackField(label,model.Value,model.Minimum,model.Maximum,unit,model.TickFrequency,usual);
        view.Width=SliderRowWidth;dial.SetValue(PrecisePreviewAttachedProperty,true);
        UI.LocalizedName(dial,label);AutomationProperties.SetAutomationId(dial,id);
        dial.ValueChanged+=(_,_)=>model.Value=dial.Value;
        model.ValueChanged+=(_,_)=>{dial.Value=model.Value;if(!number.IsKeyboardFocusWithin)number.Text=NumberText(model.Value);};
        void Commit()
        {
            if(double.TryParse(number.Text.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out double typed)&&double.IsFinite(typed))
                model.Value=Math.Clamp(typed,model.Minimum,model.Maximum);
            number.Text=NumberText(model.Value);
        }
        number.LostKeyboardFocus+=(_,_)=>Commit();
        number.KeyDown+=(_,args)=>{if(args.Key==Key.Enter){Commit();args.Handled=true;}};
        return view;
    }

    // A small screen with the wallpaper on it and a tick in the corner; several can be ticked.
    private static Button WallpaperTarget(string caption,string fullName,Brush picture,Size size,UIElement? over,bool chosen,Action toggle)
    {
        var art=new Border{Width=size.Width,Height=size.Height,CornerRadius=new(9),Background=picture};
        var face=new Grid{Width=size.Width,Height=size.Height,Children={art}};
        if(over!=null)face.Children.Add(over);
        face.Children.Add(new CheckDot(chosen){Width=18,Height=18,CornerRadius=new(9),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new(0,5,5,0)});
        var frame=new Border{Child=face,Padding=new(1),CornerRadius=new(11),BorderThickness=new(2),BorderBrush=chosen?SettingsTheme.NeutralAccent:SettingsTheme.Line,HorizontalAlignment=HorizontalAlignment.Center};
        MayFinderAppearance.Preserve(frame);
        var name=UI.Text(caption,12,chosen?SettingsTheme.NeutralAccent:SettingsTheme.Quiet);name.FontWeight=chosen?FontWeights.SemiBold:FontWeights.Normal;
        name.HorizontalAlignment=HorizontalAlignment.Center;name.Margin=new(0,5,0,0);MayFinderAppearance.Preserve(name);
        var tile=UI.CaptionButton(caption,toggle);
        tile.Content=new StackPanel{Children={frame,name}};tile.Padding=new(0);tile.Margin=new(0,0,10,4);tile.Background=Brushes.Transparent;tile.BorderThickness=new(0);tile.MinHeight=0;tile.MinWidth=0;
        tile.VerticalAlignment=VerticalAlignment.Bottom;tile.Cursor=Cursors.Hand;tile.Tag=new CornerRadius(11);tile.ToolTip=fullName;
        MayFinderAppearance.Preserve(tile);
        AutomationProperties.SetItemStatus(tile,Localization.Text(chosen?"On":"Off"));
        return tile;
    }

    // The lock screen's clock over a picture of any size.
    private static StackPanel WallpaperClock(double size,bool date)
    {
        var shadow=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=6,ShadowDepth=1,Opacity=.6};
        TextBlock Line(string text,double height,FontWeight weight)=>new(){Text=text,FontSize=height,FontWeight=weight,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,FontFamily=new("Segoe UI Variable, Segoe UI"),Effect=shadow};
        var now=DateTime.Now;
        var clock=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
        clock.Children.Add(Line(now.ToString("t",Localization.DisplayCulture),size,FontWeights.SemiBold));
        if(date)clock.Children.Add(Line(now.ToString("dddd, d MMMM",Localization.DisplayCulture),size*.32,FontWeights.Normal));
        return clock;
    }

    private static readonly Geometry WallpaperLoadBars=Geometry.Parse("M0,7 h2 v3 h-2 z M3.6,4 h2 v6 h-2 z M7.2,0 h2 v10 h-2 z");

    // A row that says how much the choice loads the computer: small, on a line of its own (owner, 22 December).
    private (Border Row,Action<int> Load) WallpaperLoadRow(string name,string help,FrameworkElement control,int level)
    {
        var word=UI.Text("",11,SettingsTheme.Quiet);MayFinderAppearance.Preserve(word);
        var all=new Path{Data=WallpaperLoadBars,Fill=SettingsTheme.Line};
        var filled=new Path{Data=WallpaperLoadBars};
        var line=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,4,0,0),Children=
            {new Grid{Width=10,Height=10,Margin=new(0,0,6,0),VerticalAlignment=VerticalAlignment.Center,Children={all,filled}},word}};
        void Load(int now)
        {
            var (caption,color)=now switch{0=>("Light load¦wallpaper","#7CCB92"),1=>("Moderate load¦wallpaper","#E6B45A"),_=>("High load¦wallpaper","#EE8474")};
            word.Text=Localization.Text(caption);
            word.Foreground=filled.Fill=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush(MayFinderAppearance.Light?now switch{0=>"#2E7D49",1=>"#8F6414",_=>"#B3402F"}:color);
            filled.Clip=new RectangleGeometry(new(0,0,3.6*(now+1),10));
        }
        Load(level);
        var heading=RowHeading(RowBadge(name),RowTitle(name),help);
        ((StackPanel)heading.Children[1]).Children.Add(line);
        return (CardRow(RowLayout(heading,control)),Load);
    }

    // ---- Changing wallpapers

    private FrameworkElement WallpaperRotationTab(Settings s,WallpaperCollectionGallery gallery,Action changed)
    {
        Border Frame(double height,UIElement content)=>new(){Height=height,CornerRadius=new(16,16,4,4),Background=SettingsTheme.IconSurface,ClipToBounds=true,Child=content};
        Border Part(CornerRadius corners)=>new(){CornerRadius=corners,Background=new ImageBrush(PreviewArtwork.Coast){Stretch=Stretch.UniformToFill}};
        var one=Part(new(16,16,4,4));
        var left=Part(new(16,4,4,4));var right=Part(new(4,16,4,4));
        right.SizeChanged+=(_,args)=>
        {
            double w=args.NewSize.Width,h=args.NewSize.Height;
            right.Clip=new PathGeometry([new PathFigure(new(w*.6,0),[new LineSegment(new(w,0),false),new LineSegment(new(w,h),false),new LineSegment(new(w*.46,h),false)],true)]);
        };
        var when=StageTiles("Change wallpapers automatically",
            ("Do not change¦wallpaper","The chosen ones stay¦wallpaper",Frame(118,one),()=>!s.WallpaperRotate,()=>s.WallpaperRotate=false),
            ("On a schedule¦wallpaper","After the time you set¦wallpaper",Frame(118,new Grid{Children={left,right}}),()=>s.WallpaperRotate,()=>s.WallpaperRotate=true));

        var labels=Settings.WallpaperRotateChoices.Select(minutes=>minutes<60?Localization.Format("{0} minutes¦wallpaper",minutes):minutes==60?Localization.Text("An hour¦wallpaper"):
            minutes<1440?Localization.Format("{0} h",minutes/60):Localization.Text("Once a day")).ToArray();
        var every=CardRow("Change every¦wallpaper","",StartChoice("Change every",labels,Math.Max(0,Array.IndexOf(Settings.WallpaperRotateChoices,s.WallpaperRotateMinutes)),
            index=>s.WallpaperRotateMinutes=Settings.WallpaperRotateChoices[index]));
        var shuffle=CardRow("In random order¦wallpaper","",GestureSwitch("Random order",s.WallpaperRotateShuffle,on=>s.WallpaperRotateShuffle=on));

        // The two lists MayBi can take wallpapers from today; the picture shows the first four of each.
        var mosaics=new List<(Border[] Parts,Func<WallpaperEntry,bool> Fits)>();
        FrameworkElement Mosaic(Func<WallpaperEntry,bool> fits)
        {
            var parts=new[]{Part(new(16,0,0,0)),Part(new(0,16,0,0)),Part(new(0)),Part(new(0))};
            var grid=new UniformGrid{Columns=2};foreach(var part in parts)grid.Children.Add(part);
            mosaics.Add((parts,fits));
            return Frame(84,grid);
        }
        int all=app.Settings.WallpaperLibrary.Count,hearts=app.Settings.WallpaperLibrary.Count(entry=>entry.Favorite);
        var lists=StageTiles("Wallpaper playlist",
            ("The whole library¦wallpaper",Localization.Format("Wallpapers: {0}¦wallpaper",all),Mosaic(_=>true),()=>!s.WallpaperRotateFavorites,()=>s.WallpaperRotateFavorites=false),
            ("Favourites¦wallpaper",Localization.Format("Wallpapers: {0}¦wallpaper",hearts),Mosaic(entry=>entry.Favorite),()=>s.WallpaperRotateFavorites,()=>s.WallpaperRotateFavorites=true));
        lists.HorizontalAlignment=HorizontalAlignment.Left;lists.Width=332*Accessibility.TextScale;
        var from=PageCard("Playlists¦wallpaper",CardBlock("Which wallpapers to use¦wallpaper",
            hearts>0?"Mark favourites with the heart on a card.¦wallpaper":"No favourites yet: mark wallpapers with the heart on a card.¦wallpaper",lists));
        void Follow()
        {
            foreach(var row in new[]{every,shuffle,from}){row.IsEnabled=s.WallpaperRotate;row.Opacity=s.WallpaperRotate?1:.5;}
        }
        foreach(var tile in when.Children.OfType<Button>())tile.Click+=(_,_)=>Follow();
        Follow();

        var status=CardNote("");Accessibility.Live(status);status.Visibility=Visibility.Collapsed;
        var next=StartPill("Next wallpaper","Change¦wallpaper",()=>
        {
            status.Visibility=Visibility.Visible;
            if(app.WallpaperRotation==null){Accessibility.Announce(status,Localization.Text("Wallpaper controls are unavailable in this isolated session."));return;}
            Accessibility.Announce(status,Localization.Text(app.WallpaperRotation.Advance()?"Next wallpaper is on the screen.":"Add at least two wallpapers to the playlist."));
            changed();
        });
        var rare=RareSettings("Rare wallpaper change settings","Rare settings: games and changing by hand",PageCard(null,
            CardRow("Do not change during games¦wallpaper","",GestureSwitch("Keep the wallpaper during games",s.WallpaperRotatePauseGames,on=>s.WallpaperRotatePauseGames=on)),
            CardRow("Change right now¦wallpaper","",next),status));
        var view=new StackPanel{Children={TaggedCard("Wallpaper playlist",PageCard("When to change¦wallpaper",CardBlock("How wallpapers change¦wallpaper","",when),every,shuffle)),from,rare}};
        bool painted=false;
        view.IsVisibleChanged+=(_,_)=>
        {
            if(!view.IsVisible||painted)return;
            painted=true;
            var library=app.Settings.WallpaperLibrary;
            var now=library.Where(entry=>app.Settings.WallpaperAssignments.Any(a=>a.EntryId==entry.Id)).Concat(library).DistinctBy(entry=>entry.Id).ToArray();
            if(now.Length>0){gallery.Paint(one,now[0]);gallery.Paint(left,now[0]);}
            if(now.Length>1)gallery.Paint(right,now[1]);
            foreach(var (parts,fits) in mosaics)
            {
                var some=library.Where(fits).Take(4).ToArray();
                for(int i=0;i<parts.Length;i++){if(some.Length==0)parts[i].Background=Brushes.Transparent;else gallery.Paint(parts[i],some[i%some.Length]);}
            }
        };
        return view;
    }

    // ---- Pause

    private FrameworkElement WallpaperPauseTab(Settings s,Func<string> clear)
    {
        var tiles=new UniformGrid{Columns=2};UI.LocalizedName(tiles,"Wallpaper pause rules");
        tiles.Children.Add(PauseTile("Pause during fullscreen apps and games","A program on the whole screen¦wallpaper","A film, a game, a presentation¦wallpaper",PausePicture("film"),s.WallpaperPauseFullscreen,on=>s.WallpaperPauseFullscreen=on));
        tiles.Children.Add(PauseTile("Pause on battery power","On battery¦wallpaper","When the laptop is not charging¦wallpaper",PausePicture("battery"),s.WallpaperPauseBattery,on=>s.WallpaperPauseBattery=on));
        tiles.Children.Add(PauseTile("Pause when a window is maximized","A maximized window¦wallpaper","The desktop is covered anyway¦wallpaper",PausePicture("window"),s.WallpaperPauseMaximized,on=>s.WallpaperPauseMaximized=on));
        var cleared=CardNote("");Accessibility.Live(cleared);cleared.Visibility=Visibility.Collapsed;
        var stops=TaggedCard("Performance and pause",PageCard("When wallpapers stand still¦wallpaper",
            CardBlock("Stop wallpapers¦wallpaper","The picture stays, the movement stops.¦wallpaper",tiles)));
        var more=PageCard("More¦wallpaper",
            CardRow("When Windows is locked¦wallpaper","",GestureSwitch("Pause when Windows is locked",s.WallpaperPauseLocked,on=>s.WallpaperPauseLocked=on)),
            CardRow("Only on the covered screen¦wallpaper","The other monitor keeps moving.¦wallpaper",GestureSwitch("Pause only the covered display",s.WallpaperPausePerMonitor,on=>s.WallpaperPausePerMonitor=on)),
            CardRow("Clear the wallpaper cache¦wallpaper","",StartPill("Clear wallpaper cache","Clear¦wallpaper",()=>{cleared.Visibility=Visibility.Visible;Accessibility.Announce(cleared,clear());})),cleared);
        var busy=RareSettings("Rare wallpaper pause settings","Rare settings: when the computer is busy",PageCard(null,
            CardRow("When the computer is busy¦wallpaper","The pause ends as soon as the load drops.¦wallpaper",StartChoice("Pause when the computer is busy",
                Settings.WallpaperBusyChoices.Select(percent=>percent==0?Localization.Text("Never"):Localization.Format("CPU or GPU above {0}%",percent)).ToArray(),
                Math.Max(0,Array.IndexOf(Settings.WallpaperBusyChoices,s.WallpaperPauseBusy)),index=>s.WallpaperPauseBusy=Settings.WallpaperBusyChoices[index]))));
        return new StackPanel{Children={stops,more,busy}};
    }

    // ---- Settings

    private static readonly (string Quality,int Fps,string Resolution)[] WallpaperSets={("Low",15,"720"),("Balanced",30,"Display"),("High",60,"Display")};

    private FrameworkElement WallpaperOptionsTab(Settings s,WallpaperCollectionGallery gallery,Func<string> clear,Func<string> size,Func<string> engine,Action chooseEngine,Action refreshDisplays)
    {
        bool filling=false;
        int Set()=>Array.FindIndex(WallpaperSets,set=>set==(s.WallpaperQuality,s.WallpaperFps,s.WallpaperSceneResolution)) is >=0 and var found?found:3;
        int FpsLoad()=>s.WallpaperFps switch{<30=>0,30=>1,_=>2};
        int SizeLoad()=>s.WallpaperSceneResolution=="Display"?1:0;
        Action<int> setLoad=null!,fpsLoad=null!,sizeLoad=null!;
        ComboBox sets=null!,fps=null!,scene=null!;
        void Paint()
        {
            filling=true;
            sets.SelectedIndex=Set();
            fps.SelectedIndex=Math.Max(0,Array.IndexOf(WallpaperRenderOptions.FpsChoices,s.WallpaperFps));
            scene.SelectedIndex=Math.Max(0,Array.IndexOf(WallpaperRenderOptions.ResolutionChoices,s.WallpaperSceneResolution));
            filling=false;
            setLoad(Math.Max(FpsLoad(),SizeLoad()));fpsLoad(FpsLoad());sizeLoad(SizeLoad());
        }
        sets=StartChoice("Wallpaper quality",["Economical¦wallpaper","Balanced¦wallpaper","Beautiful¦wallpaper","Own¦wallpaper"],Set(),index=>
        {
            if(filling||index>=WallpaperSets.Length)return;
            (s.WallpaperQuality,s.WallpaperFps,s.WallpaperSceneResolution)=WallpaperSets[index];Paint();
        });
        fps=StartChoice("Wallpaper scene FPS",WallpaperRenderOptions.FpsChoices.Select(rate=>rate.ToString(CultureInfo.InvariantCulture)).ToArray(),
            Math.Max(0,Array.IndexOf(WallpaperRenderOptions.FpsChoices,s.WallpaperFps)),index=>{if(filling)return;s.WallpaperFps=WallpaperRenderOptions.FpsChoices[index];Paint();});
        scene=StartChoice("Wallpaper scene resolution",["Same as the screen¦wallpaper","1920 × 1080","1280 × 720","As in the set¦wallpaper"],
            Math.Max(0,Array.IndexOf(WallpaperRenderOptions.ResolutionChoices,s.WallpaperSceneResolution)),index=>{if(filling)return;s.WallpaperSceneResolution=WallpaperRenderOptions.ResolutionChoices[index];Paint();});
        var setRow=WallpaperLoadRow("Set¦wallpaper","Changes everything below in one click.¦wallpaper",sets,Math.Max(FpsLoad(),SizeLoad()));
        var fpsRow=WallpaperLoadRow("Frames per second¦wallpaper","For scenes. A video keeps its own.¦wallpaper",fps,FpsLoad());
        var sizeRow=WallpaperLoadRow("Scene resolution¦wallpaper","How sharp the picture is.¦wallpaper",scene,SizeLoad());
        setLoad=setRow.Load;fpsLoad=fpsRow.Load;sizeLoad=sizeRow.Load;
        // The set's own size is a leftover of older profiles; it is offered only while it is in use.
        var quality=TaggedCard("Wallpaper quality and frame limit",PageCard("Quality¦wallpaper",setRow.Row,fpsRow.Row,sizeRow.Row));

        var (motion,show)=WallpaperParallaxView(s,app.Settings);
        var follow=new List<Border>();
        void Follow(){foreach(var row in follow){row.IsEnabled=s.WallpaperParallaxEnabled;row.Opacity=s.WallpaperParallaxEnabled?1:.5;}show();}
        follow.Add(CardRow("Strength¦wallpaper","How far the picture moves.¦wallpaper",TrackNumber("Parallax strength","wallpaper-parallax-strength",s.WallpaperParallaxStrength,5,100,45," %",value=>{s.WallpaperParallaxStrength=(int)Math.Round(value);show();},5)));
        follow.Add(CardRow("Smoothness¦wallpaper","More: catches up with the mouse softer and later.¦wallpaper",TrackNumber("Parallax smoothness","wallpaper-parallax-smoothness",s.WallpaperParallaxSmoothness,0,100,60," %",value=>{s.WallpaperParallaxSmoothness=(int)Math.Round(value);show();},5)));
        follow.Add(CardRow("Towards the mouse¦wallpaper","Mouse to the right, picture to the left. Off, it moves with the mouse.¦wallpaper",GestureSwitch("Reverse parallax direction",s.WallpaperParallaxInvert,on=>{s.WallpaperParallaxInvert=on;show();})));
        var mouse=TaggedCard("Parallax wallpapers",PageCard("Mouse¦wallpaper",new UIElement[]
            {CardRow("Depth behind the pointer¦wallpaper","The picture shifts a little after the mouse.¦wallpaper",GestureSwitch("Parallax for image wallpapers",s.WallpaperParallaxEnabled,on=>{s.WallpaperParallaxEnabled=on;Follow();}))}.Concat(follow).ToArray()));

        string EngineNote()=>engine() is {Length:>0} path?Localization.Text("Found by itself.¦wallpaper")+" "+path:Localization.Text("Not found. Choose wallpaper64.exe to run scenes with it.¦wallpaper");
        var engineHelp=UI.Text(EngineNote(),12,SettingsTheme.Quiet);
        var disk=UI.Text("",12,SettingsTheme.Quiet);Accessibility.Live(disk);
        void Disk()=>disk.Text=Localization.Format("Copies of pictures: {0}¦wallpaper",size());
        Disk();
        Border Told(string name,TextBlock words,FrameworkElement control)
        {
            words.Margin=new(0,3,0,0);words.TextTrimming=TextTrimming.CharacterEllipsis;
            var heading=RowHeading(RowBadge(name),RowTitle(name),"");((StackPanel)heading.Children[1]).Children.Add(words);
            return CardRow(RowLayout(heading,control));
        }
        int open=s.WallpaperRememberManagerTab?0:s.WallpaperManagerHomeTab=="workshop"?2:1;
        var files=TaggedCard("Wallpaper Engine and Workshop",PageCard("Library and files¦wallpaper",
            Told("Wallpaper Engine folder¦wallpaper",engineHelp,StartPill("Choose Wallpaper Engine executable…","Change place¦wallpaper",()=>{chooseEngine();engineHelp.Text=EngineNote();})),
            Told("Disk space¦wallpaper",disk,StartPill("Clear copies of pictures","Clear¦wallpaper",()=>{string outcome=clear();Accessibility.Announce(disk,outcome);})),
            CardRow("The “live” mark on cards¦wallpaper","",GestureSwitch("Show wallpaper types on cards",s.WallpaperShowTypeBadges,on=>{s.WallpaperShowTypeBadges=on;gallery.ShowBadges(on);})),
            CardRow("Open this page on¦wallpaper","",StartChoice("Open wallpaper manager on",["The last tab¦wallpaper","Library¦wallpaper","Steam Workshop¦wallpaper"],open,index=>
            {
                s.WallpaperRememberManagerTab=index==0;
                if(index>0)s.WallpaperManagerHomeTab=index==2?"workshop":"collection";
            }))));
        var rare=RareSettings("Rare wallpaper settings","Rare settings: kind of depth, battery, screens",
            PageCard("Kind of depth¦wallpaper",motion,CardRow("Stand still on battery¦wallpaper","",GestureSwitch("Pause parallax on battery power",s.WallpaperParallaxPauseBattery,on=>s.WallpaperParallaxPauseBattery=on)),
                CardNote("Works for pictures placed with “Fill” or “Stretch”. Videos and scenes keep their own movement.¦wallpaper")),
            PageCard(null,CardRow("Find the screens again¦wallpaper","If a monitor was connected and is not in the list.¦wallpaper",StartPill("Refresh displays","Find¦wallpaper",refreshDisplays))));
        Follow();
        return new StackPanel{Children={quality,mouse,files,rare}};
    }
}
