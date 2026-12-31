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
    private void RevealWallpaperTab(string section,DependencyObject? target)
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
        track.ShowTrack(double.NaN);track.MinWidth=60;UI.LocalizedName(track,label);AutomationProperties.SetAutomationId(track,"wallpaper-side-"+label.Split('¦')[0].ToLowerInvariant());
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

    // Where each screen is drawn: the desk's own layout, shrunk to the box and centred, with a little air between neighbours.
    internal static List<Rect> WallpaperScreenPlaces(IReadOnlyList<System.Drawing.Rectangle> screens,double width)
    {
        var real=screens.Select(b=>b is {Width:>0,Height:>0}?b:new System.Drawing.Rectangle(0,0,1920,1080)).ToList();
        if(real.Count==0)return new();
        double left=real.Min(b=>b.Left),top=real.Min(b=>b.Top),right=real.Max(b=>b.Right),bottom=real.Max(b=>b.Bottom);
        double scale=Math.Min(Math.Min((width-20)/(right-left),150/(bottom-top)),215d/real.Max(b=>b.Width));
        double offset=(width-(right-left)*scale)/2;
        return real.Select(b=>new Rect(offset+(b.Left-left)*scale+2,5+(b.Top-top)*scale+2,Math.Max(20,b.Width*scale-4),Math.Max(20,b.Height*scale-4))).ToList();
    }

    // One screen of the scheme: the wallpaper, its number and the tick.
    private static Button WallpaperScreenTile(WallpaperMonitor monitor,Brush picture,Size size,bool chosen,Action toggle)
    {
        var face=new Grid{Width=Math.Max(1,size.Width-4),Height=Math.Max(1,size.Height-4)};
        face.Children.Add(new Border{CornerRadius=new(6),Background=picture});
        face.Children.Add(new Border{CornerRadius=new(6),Background=new LinearGradientBrush(Color.FromArgb(0,0,0,0),Color.FromArgb(190,0,0,0),new Point(0,.45),new Point(0,1))});
        if(!chosen)face.Children.Add(new Border{CornerRadius=new(6),Background=UI.Brush("#73101010")});
        var label=new TextBlock{Text=(monitor.Index+1).ToString(CultureInfo.CurrentCulture)+(monitor.Primary?" "+Localization.Text("main¦screen"):""),Foreground=Brushes.White,
            FontSize=11*Accessibility.TextScale,FontWeight=FontWeights.SemiBold,Margin=new(6,0,4,4),VerticalAlignment=VerticalAlignment.Bottom,TextTrimming=TextTrimming.CharacterEllipsis};
        MayFinderAppearance.Preserve(label);face.Children.Add(label);
        face.Children.Add(new CheckDot(chosen){Width=17,Height=17,CornerRadius=new(8.5),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new(0,4,4,0)});
        var frame=new Border{Child=face,CornerRadius=new(8),BorderThickness=new(2),BorderBrush=chosen?SettingsTheme.NeutralAccent:SettingsTheme.Line};
        MayFinderAppearance.Preserve(frame);
        var tile=UI.CaptionButton(Localization.Format("Display {0}",monitor.Index+1),toggle);
        tile.Content=frame;tile.Padding=new(0);tile.Margin=new(0);tile.Width=size.Width;tile.Height=size.Height;tile.MinWidth=tile.MinHeight=0;
        tile.Background=Brushes.Transparent;tile.BorderThickness=new(0);tile.Cursor=Cursors.Hand;tile.Tag=new CornerRadius(8);tile.ToolTip=monitor.Name;
        MayFinderAppearance.Preserve(tile);
        AutomationProperties.SetItemStatus(tile,Localization.Text(chosen?"On":"Off"));
        return tile;
    }

    // "More for this wallpaper" in one line (mockup mk60-panel).
    private static FrameworkElement WallpaperMoreLine(params UIElement[] parts)
    {
        var body=new StackPanel();
        foreach(var part in parts)body.Children.Add(part);
        var more=new Expander{Content=body,Visibility=Visibility.Collapsed,Template=SectionBodyTemplate(),Margin=new(0,6,0,0)};
        UI.LocalizedName(more,"More actions");
        var icon=new System.Windows.Shapes.Path{Data=Geometry.Parse("M9.95 14a2.5 2.5 0 0 0-4.9 0H2.5a.5.5 0 0 0 0 1h2.55a2.5 2.5 0 0 0 4.9 0h7.55a.5.5 0 0 0 0-1zm5-9a2.5 2.5 0 0 0-4.9 0H2.5a.5.5 0 0 0 0 1h7.55a2.5 2.5 0 0 0 4.9 0h2.55a.5.5 0 0 0 0-1z"),Fill=SettingsTheme.Quiet,Width=15,Height=15,Stretch=Stretch.Uniform,Margin=new(0,0,10,0),VerticalAlignment=VerticalAlignment.Center};
        var arrow=Icons.Create("chevron",10,SettingsTheme.Bone);arrow.VerticalAlignment=VerticalAlignment.Center;arrow.RenderTransformOrigin=new(.5,.5);
        var words=UI.Text(Localization.Text("More for this wallpaper¦wallpaper"),13,SettingsTheme.Bone);words.FontWeight=FontWeights.SemiBold;words.VerticalAlignment=VerticalAlignment.Center;words.TextWrapping=TextWrapping.Wrap;
        var row=new DockPanel();DockPanel.SetDock(icon,Dock.Left);DockPanel.SetDock(arrow,Dock.Right);row.Children.Add(icon);row.Children.Add(arrow);row.Children.Add(words);
        var line=UI.CaptionButton("More actions",()=>more.IsExpanded=!more.IsExpanded);
        line.Content=row;line.HorizontalAlignment=HorizontalAlignment.Stretch;line.HorizontalContentAlignment=HorizontalAlignment.Stretch;line.Margin=new(0,12,0,0);line.Padding=new(11,9,13,10);
        line.Background=SettingsTheme.CardRaised;line.BorderBrush=SettingsTheme.LineSoft;line.BorderThickness=new(1);line.Tag=new CornerRadius(10);
        UI.LocalizedName(line,"More actions");
        void Show()
        {
            more.Visibility=more.IsExpanded?Visibility.Visible:Visibility.Collapsed;
            arrow.RenderTransform=new RotateTransform(more.IsExpanded?180:0);
        }
        more.Expanded+=(_,args)=>{if(ReferenceEquals(args.OriginalSource,more))Show();};
        more.Collapsed+=(_,args)=>{if(ReferenceEquals(args.OriginalSource,more))Show();};
        return new StackPanel{Children={line,more}};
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
        var parts=new Border[4];
        var strip=new UniformGrid{Columns=4};
        string[] dayNames=["Morning¦wallpaper","Day¦wallpaper","Evening¦wallpaper","Night¦wallpaper"];
        for(int i=0;i<4;i++)
        {
            parts[i]=Part(new(i==0?16:0,i==3?16:0,i==3?4:0,i==0?4:0));
            var word=UI.Text(Localization.Text(dayNames[i]),10.5,Brushes.White);word.FontWeight=FontWeights.SemiBold;word.HorizontalAlignment=HorizontalAlignment.Center;word.VerticalAlignment=VerticalAlignment.Bottom;word.Margin=new(0,0,0,6);
            word.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=5,ShadowDepth=1,Opacity=.8};MayFinderAppearance.Preserve(word);
            strip.Children.Add(new Grid{Children={parts[i],word}});
        }
        var when=StageTiles("Change wallpapers automatically",
            ("Do not change¦wallpaper","The chosen ones stay¦wallpaper",Frame(118,one),()=>!s.WallpaperRotate,()=>s.WallpaperRotate=false),
            ("On a schedule¦wallpaper","After the time you set¦wallpaper",Frame(118,new Grid{Children={left,right}}),()=>s.WallpaperRotate&&s.WallpaperRotateMode!="DayParts",()=>{s.WallpaperRotate=true;s.WallpaperRotateMode="Interval";}),
            ("By the time of day¦wallpaper","Your own for morning, day, evening and night¦wallpaper",Frame(118,strip),()=>s.WallpaperRotate&&s.WallpaperRotateMode=="DayParts",()=>{s.WallpaperRotate=true;s.WallpaperRotateMode="DayParts";}));

        var labels=Settings.WallpaperRotateChoices.Select(minutes=>minutes<60?Localization.Format("{0} minutes¦wallpaper",minutes):minutes==60?Localization.Text("An hour¦wallpaper"):
            minutes<1440?Localization.Format("{0} h",minutes/60):Localization.Text("Once a day")).ToArray();
        var every=CardRow("Change every¦wallpaper","",StartChoice("Change every",labels,Math.Max(0,Array.IndexOf(Settings.WallpaperRotateChoices,s.WallpaperRotateMinutes)),
            index=>s.WallpaperRotateMinutes=Settings.WallpaperRotateChoices[index]));
        var shuffle=CardRow("In random order¦wallpaper","",GestureSwitch("Random order",s.WallpaperRotateShuffle,on=>s.WallpaperRotateShuffle=on));

        List<WallpaperEntry> Library()=>app.Settings.WallpaperLibrary;
        // Pictures of the library to choose from; a tick marks what is taken.
        ScrollViewer Picker(string id,Func<WallpaperEntry,bool> taken,Action<WallpaperEntry> pick)
        {
            var grid=new UniformGrid{Columns=6};
            void Fill()
            {
                grid.Children.Clear();
                foreach(var entry in Library().OrderByDescending(entry=>entry.Favorite).ThenByDescending(entry=>entry.AddedAt??DateTime.MinValue))
                {
                    bool on=taken(entry);
                    var picture=new Border{Height=62,CornerRadius=new(14),Background=SettingsTheme.IconSurface};gallery.Paint(picture,entry);
                    var face=new Grid{Children={picture}};
                    if(on)face.Children.Add(new CheckDot(true){Width=18,Height=18,CornerRadius=new(9),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new(0,5,5,0)});
                    var tile=PetTile(new Border{Child=face},entry.Name.Length>0?entry.Name:"Wallpaper",null,on,()=>{pick(entry);Save();Fill();},captionLeft:true);
                    var words=(TextBlock)((StackPanel)tile.Content).Children[1];words.FontSize=11;words.TextWrapping=TextWrapping.NoWrap;words.TextTrimming=TextTrimming.CharacterEllipsis;
                    AutomationProperties.SetItemStatus(tile,Localization.Text(on?"Selected":""));AutomationProperties.SetAutomationId(tile,id+entry.Id);
                    grid.Children.Add(tile);
                }
            }
            Fill();
            return new ScrollViewer{Content=grid,MaxHeight=230*Accessibility.TextScale,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new(0,8,0,0)};
        }

        // ---- Four parts of the day
        var dayBody=new StackPanel();
        int editing=0;
        string PartEntry(int part)=>part switch{0=>s.WallpaperMorning,1=>s.WallpaperDay,2=>s.WallpaperEvening,_=>s.WallpaperNight};
        void SetPart(int part,string id){switch(part){case 0:s.WallpaperMorning=id;break;case 1:s.WallpaperDay=id;break;case 2:s.WallpaperEvening=id;break;default:s.WallpaperNight=id;break;}}
        int PartHour(int part)=>part switch{0=>s.WallpaperMorningHour,1=>s.WallpaperDayHour,2=>s.WallpaperEveningHour,_=>s.WallpaperNightHour};
        void SetHour(int part,int hour){switch(part){case 0:s.WallpaperMorningHour=hour;break;case 1:s.WallpaperDayHour=hour;break;case 2:s.WallpaperEveningHour=hour;break;default:s.WallpaperNightHour=hour;break;}}
        void PaintDay()
        {
            dayBody.Children.Clear();
            var grid=new UniformGrid{Columns=4};
            for(int i=0;i<4;i++)
            {
                int part=i;var entry=Library().FirstOrDefault(item=>item.Id==PartEntry(part));
                var picture=new Border{Height=84,CornerRadius=new(14),Background=SettingsTheme.CardRaised};
                if(entry!=null)gallery.Paint(picture,entry);
                var tile=PetTile(picture,dayNames[part],entry?.Name is {Length:>0} name?name:"Stays as it is¦wallpaper",part==editing,()=>{editing=part;PaintDay();},captionLeft:true);
                var note=(TextBlock)((StackPanel)tile.Content).Children[2];note.TextWrapping=TextWrapping.NoWrap;note.TextTrimming=TextTrimming.CharacterEllipsis;
                AutomationProperties.SetAutomationId(tile,"wallpaper-daypart:"+part);
                var hours=Enumerable.Range(0,24).Select(hour=>Localization.Format("From {0}¦wallpaper",new DateTime(2026,1,1,hour,0,0).ToString(app.Settings.Clock24Hour?"HH:mm":"h tt",Localization.DisplayCulture))).ToArray();
                var start=StartChoice("Start hour¦wallpaper",hours,PartHour(part),index=>SetHour(part,index));start.Margin=new(0,0,8,0);start.HorizontalAlignment=HorizontalAlignment.Stretch;
                AutomationProperties.SetAutomationId(start,"wallpaper-dayhour:"+part);
                grid.Children.Add(new StackPanel{Children={tile,start}});
            }
            dayBody.Children.Add(grid);
            var head=UI.Text(Localization.Format("What to put: {0}¦wallpaper",Localization.Text(dayNames[editing]).ToLower(CultureInfo.CurrentCulture)),12,SettingsTheme.Quiet);head.Margin=new(0,14,0,0);
            dayBody.Children.Add(head);
            dayBody.Children.Add(Picker("wallpaper-daypick:",entry=>entry.Id==PartEntry(editing),entry=>{SetPart(editing,PartEntry(editing)==entry.Id?"":entry.Id);Dispatcher.BeginInvoke(PaintDay);}));
            MayFinderAppearance.Apply(dayBody);
        }
        var day=PageCard("Parts of the day¦wallpaper",CardBlock("Wallpapers for each part of the day¦wallpaper","Press a part, then a wallpaper under it. Press the same one again to leave the screen as it is.¦wallpaper",dayBody));

        // ---- Playlists: the library, the favourites and the person's own lists
        var listBody=new StackPanel();
        var from=PageCard("Playlists¦wallpaper",CardBlock("Which wallpapers to use¦wallpaper","Press a playlist to choose it and tick what plays in it.¦wallpaper",listBody));
        FrameworkElement Mosaic(IReadOnlyList<WallpaperEntry> some)
        {
            var grid=new UniformGrid{Columns=2};
            for(int i=0;i<4;i++)
            {
                var part=Part(new(i==0?16:0,i==1?16:0,0,0));
                if(some.Count==0)part.Background=Brushes.Transparent;else gallery.Paint(part,some[i%some.Count]);
                grid.Children.Add(part);
            }
            return Frame(84,grid);
        }
        void PaintLists()
        {
            listBody.Children.Clear();
            var row=new WrapPanel();
            void List(string id,string title,IReadOnlyList<WallpaperEntry> some,bool chosen,Action choose)
            {
                var tile=PetTile(Mosaic(some),title,Localization.Format("Wallpapers: {0}¦wallpaper",some.Count),chosen,()=>{choose();Save();PaintLists();},captionLeft:true);
                tile.Width=158*Accessibility.TextScale;AutomationProperties.SetAutomationId(tile,"wallpaper-playlist:"+id);
                AutomationProperties.SetItemStatus(tile,Localization.Text(chosen?"Selected":""));
                row.Children.Add(tile);
            }
            bool own=s.WallpaperPlaylist.Length>0;
            List("all","The whole library¦wallpaper",Library(),!own&&!s.WallpaperRotateFavorites,()=>{s.WallpaperPlaylist="";s.WallpaperRotateFavorites=false;});
            List("favorites","Favourites¦wallpaper",Library().Where(entry=>entry.Favorite).ToArray(),!own&&s.WallpaperRotateFavorites,()=>{s.WallpaperPlaylist="";s.WallpaperRotateFavorites=true;});
            foreach(var list in s.WallpaperPlaylists)
                List(list.Id,list.Name.Length>0?list.Name:Localization.Text("Playlist¦wallpaper"),list.EntryIds.Select(id=>Library().FirstOrDefault(entry=>entry.Id==id)).OfType<WallpaperEntry>().ToArray(),
                    s.WallpaperPlaylist==list.Id,()=>s.WallpaperPlaylist=list.Id);
            var add=UI.CaptionButton("New playlist¦wallpaper",()=>
            {
                var made=new WallpaperPlaylist{Name=Localization.Format("Playlist {0}¦wallpaper",s.WallpaperPlaylists.Count+1)};
                s.WallpaperPlaylists=[..s.WallpaperPlaylists,made];s.WallpaperPlaylist=made.Id;Save();PaintLists();
            });
            add.Background=Brushes.Transparent;add.BorderThickness=new(0);add.Padding=new(0);add.Margin=new(0,0,8,8);add.Width=150*Accessibility.TextScale;add.MinHeight=132;add.Tag=new CornerRadius(18);
            add.HorizontalContentAlignment=HorizontalAlignment.Stretch;add.VerticalContentAlignment=VerticalAlignment.Stretch;add.Cursor=Cursors.Hand;MayFinderAppearance.Preserve(add);
            add.IsEnabled=s.WallpaperPlaylists.Count<Settings.WallpaperPlaylistMaximum;AutomationProperties.SetAutomationId(add,"wallpaper-playlist-new");
            var words=UI.Text("+  "+Localization.Text("New playlist¦wallpaper"),12.5,SettingsTheme.Bone);words.HorizontalAlignment=HorizontalAlignment.Center;words.VerticalAlignment=VerticalAlignment.Center;
            add.Content=new Grid{Children={new Rectangle{RadiusX=17,RadiusY=17,Stroke=SettingsTheme.Line,StrokeThickness=1,StrokeDashArray=new([4,3])},words}};
            row.Children.Add(add);listBody.Children.Add(row);
            if(s.WallpaperPlaylists.FirstOrDefault(list=>list.Id==s.WallpaperPlaylist) is {} open)
            {
                var name=UI.Input("Playlist name¦wallpaper",open.Name);name.MaxLength=60;name.Width=240;
                AutomationProperties.SetAutomationId(name,"wallpaper-playlist-name");
                name.TextChanged+=(_,_)=>{open.Name=name.Text;Save();};name.LostKeyboardFocus+=(_,_)=>{if(name.IsVisible)Dispatcher.BeginInvoke(PaintLists);};
                var remove=StartPill("Delete the playlist","Delete¦wallpaper",()=>{s.WallpaperPlaylists=s.WallpaperPlaylists.Where(list=>list.Id!=open.Id).ToList();s.WallpaperPlaylist="";Save();PaintLists();});
                AutomationProperties.SetAutomationId(remove,"wallpaper-playlist-delete");remove.Margin=new(10,0,0,0);
                listBody.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,10,0,0),Children={name,remove}});
                listBody.Children.Add(Picker("wallpaper-playlist-pick:",entry=>open.EntryIds.Contains(entry.Id),entry=>{if(!open.EntryIds.Remove(entry.Id))open.EntryIds.Add(entry.Id);Dispatcher.BeginInvoke(PaintLists);}));
            }
            MayFinderAppearance.Apply(listBody);
        }
        void Follow()
        {
            bool parted=s.WallpaperRotate&&s.WallpaperRotateMode=="DayParts";
            foreach(var row in new[]{every,shuffle,from})
            {
                row.Visibility=parted?Visibility.Collapsed:Visibility.Visible;
                DependRows(row,s.WallpaperRotate,"","Wallpapers","Change wallpapers automatically","","First choose how the wallpaper changes¦need");
            }
            day.Visibility=parted?Visibility.Visible:Visibility.Collapsed;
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
        var back=StartPill("Previous wallpaper","Return¦wallpaper",()=>
        {
            status.Visibility=Visibility.Visible;
            Accessibility.Announce(status,Localization.Text(app.WallpaperRotation?.Back()==true?"The previous wallpaper is on the screen.":"There is nothing to return to yet."));
            changed();
        });
        back.Margin=new(0,0,8,0);
        var rare=RareSettings("Rare wallpaper change settings","2 rare settings: games and changing by hand",PageCard(null,
            CardRow("Do not change during games¦wallpaper","",GestureSwitch("Keep the wallpaper during games",s.WallpaperRotatePauseGames,on=>s.WallpaperRotatePauseGames=on)),
            CardRow("Change right now¦wallpaper","",new StackPanel{Orientation=Orientation.Horizontal,Children={back,next}}),status));
        var view=new StackPanel{Children={TaggedCard("Wallpaper playlist",PageCard("When to change¦wallpaper",CardBlock("How wallpapers change¦wallpaper","",when),every,shuffle)),day,from,rare}};
        bool painted=false;
        view.IsVisibleChanged+=(_,_)=>
        {
            if(!view.IsVisible||painted)return;
            painted=true;
            var library=app.Settings.WallpaperLibrary;
            var now=library.Where(entry=>app.Settings.WallpaperAssignments.Any(a=>a.EntryId==entry.Id)).Concat(library).DistinctBy(entry=>entry.Id).ToArray();
            if(now.Length>0){gallery.Paint(one,now[0]);gallery.Paint(left,now[0]);}
            if(now.Length>1)gallery.Paint(right,now[1]);
            for(int i=0;i<4;i++)
            {
                var some=library.FirstOrDefault(entry=>entry.Id==PartEntry(i))??(now.Length>0?now[i%now.Length]:null);
                if(some!=null)gallery.Paint(parts[i],some);
            }
            PaintDay();PaintLists();
        };
        return view;
    }

    // ---- Pause

    private FrameworkElement WallpaperPauseTab(Settings s,Func<string> clear)
    {
        var tiles=new UniformGrid{Columns=2};UI.LocalizedName(tiles,"Wallpaper pause rules");
        tiles.Children.Add(PauseTile("Pause during fullscreen apps","A program on the whole screen¦wallpaper","A film, a browser, a presentation¦wallpaper",PausePicture("film"),s.WallpaperPauseFullscreen,on=>s.WallpaperPauseFullscreen=on));
        tiles.Children.Add(PauseTile("Pause during games","Games¦wallpaper","Any running game¦wallpaper",PausePicture("game"),s.WallpaperPauseGames,on=>s.WallpaperPauseGames=on));
        tiles.Children.Add(PauseTile("Pause on battery power","On battery¦wallpaper","When the laptop is not charging¦wallpaper",PausePicture("battery"),s.WallpaperPauseBattery,on=>s.WallpaperPauseBattery=on));
        tiles.Children.Add(PauseTile("Pause when a window is maximized","A maximized window¦wallpaper","The desktop is covered anyway¦wallpaper",PausePicture("window"),s.WallpaperPauseMaximized,on=>s.WallpaperPauseMaximized=on));
        var cleared=CardNote("");Accessibility.Live(cleared);cleared.Visibility=Visibility.Collapsed;
        var stops=TaggedCard("Performance and pause",PageCard("When wallpapers stand still¦wallpaper",
            CardBlock("Stop wallpapers¦wallpaper","The picture stays, the movement stops.¦wallpaper",tiles)));
        var more=PageCard("More¦wallpaper",
            CardRow("When Windows is locked¦wallpaper","",GestureSwitch("Pause when Windows is locked",s.WallpaperPauseLocked,on=>s.WallpaperPauseLocked=on)),
            CardRow("Only on the covered screen¦wallpaper","The other monitor keeps moving.¦wallpaper",GestureSwitch("Pause only the covered display",s.WallpaperPausePerMonitor,on=>s.WallpaperPausePerMonitor=on)),
            CardRow("Clear the wallpaper cache¦wallpaper","",StartPill("Clear wallpaper cache","Clear¦wallpaper",()=>{cleared.Visibility=Visibility.Visible;Accessibility.Announce(cleared,clear());})),cleared);
        var busy=RareSettings("Rare wallpaper pause settings","1 rare setting: when the computer is busy",PageCard(null,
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

        string[] others=["Lower","Mute","Keep"];
        var sound=TaggedCard("Wallpaper sound",PageCard("Sound¦wallpaper",
            CardRow("Wallpaper volume¦wallpaper","",TrackNumber("Wallpaper volume","wallpaper-volume",s.WallpaperVolume,0,100,100," %",value=>s.WallpaperVolume=(int)Math.Round(value),5)),
            CardRow("When something else plays¦wallpaper","Music, a video or a call.¦wallpaper",StartChoice("When something else plays",["Quieter¦wallpaper","Without sound¦wallpaper","Do not touch¦wallpaper"],
                Math.Max(0,Array.IndexOf(others,s.WallpaperOtherAudio)),index=>s.WallpaperOtherAudio=others[index])),
            CardRow("Move to the music¦wallpaper","For wallpapers that can do it.¦wallpaper",GestureSwitch("Move wallpapers with music",s.WallpaperSceneMusic,on=>s.WallpaperSceneMusic=on))));

        var (motion,show)=WallpaperParallaxView(s,app.Settings);
        var follow=new List<Border>();
        void Follow(){foreach(var row in follow)Depend(row,s.WallpaperParallaxEnabled,"Depth behind the pointer¦wallpaper","Wallpapers","Parallax wallpapers","Parallax for image wallpapers");show();}
        follow.Add(CardRow("Strength¦wallpaper","How far the picture moves.¦wallpaper",TrackNumber("Parallax strength","wallpaper-parallax-strength",s.WallpaperParallaxStrength,5,100,45," %",value=>{s.WallpaperParallaxStrength=(int)Math.Round(value);show();},5)));
        follow.Add(CardRow("Smoothness¦wallpaper","More: catches up with the mouse softer and later.¦wallpaper",TrackNumber("Parallax smoothness","wallpaper-parallax-smoothness",s.WallpaperParallaxSmoothness,0,100,60," %",value=>{s.WallpaperParallaxSmoothness=(int)Math.Round(value);show();},5)));
        follow.Add(CardRow("Towards the mouse¦wallpaper","Mouse to the right, picture to the left. Off, it moves with the mouse.¦wallpaper",GestureSwitch("Reverse parallax direction",s.WallpaperParallaxInvert,on=>{s.WallpaperParallaxInvert=on;show();})));
        var mouse=TaggedCard("Parallax wallpapers",PageCard("Mouse¦wallpaper",new UIElement[]
            {CardRow("Depth behind the pointer¦wallpaper","The picture shifts a little after the mouse.¦wallpaper",GestureSwitch("Parallax for image wallpapers",s.WallpaperParallaxEnabled,on=>{s.WallpaperParallaxEnabled=on;Follow();}))}.Concat(follow).Append(CardRow("Clicks on the wallpaper¦wallpaper","For scenes that react to the mouse.¦wallpaper",GestureSwitch("Clicks on wallpapers",s.WallpaperSceneMouse,on=>s.WallpaperSceneMouse=on))).ToArray()));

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
        var rare=RareSettings("Rare wallpaper settings","3 rare settings: kind of depth, battery, screens",
            PageCard("Kind of depth¦wallpaper",motion,CardRow("Stand still on battery¦wallpaper","",GestureSwitch("Pause parallax on battery power",s.WallpaperParallaxPauseBattery,on=>s.WallpaperParallaxPauseBattery=on)),
                CardNote("Works for pictures placed with “Fill” or “Stretch”. Videos and scenes keep their own movement.¦wallpaper")),
            PageCard(null,CardRow("Find the screens again¦wallpaper","If a monitor was connected and is not in the list.¦wallpaper",StartPill("Refresh displays","Find¦wallpaper",refreshDisplays))));
        Follow();
        return new StackPanel{Children={quality,sound,mouse,files,rare}};
    }
}
