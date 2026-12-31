using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

// The page "Music & sound" of mockup v3-26 (mk31-26-music): the player, whose music it shows, the lyrics,
// and the wave with the short hints of the island. Every picture is the island itself with a sample song.
public sealed partial class SettingsWindow
{
    private static readonly (string Label,string[] Sections)[] MusicTabs=
    [
        ("Player¦music",["Closed media display","Open player"]),
        ("Where the music comes from¦music",["Media sources"]),
        ("Lyrics¦music",["Lyrics"]),
        ("Wave and volume¦music",["Visualizer","Live feedback","Volume mixer","Audio behavior","Live signal"])
    ];
    private static readonly (string Title,string? Note,string Icon,string Content)[] ClosedMusicLooks=
    [
        ("Cover and title¦music",null,"Artwork","Title"),("Cover and wave¦music",null,"Artwork","Waveform"),
        ("Wave and title¦music",null,"Waveform","Title"),("Nothing¦music","Only the clock¦music","Waveform","None")
    ];
    private int musicTab;
    private Action<int>? selectMusicTab;
    private MusicStage? musicStage;

    private void MusicPage()
    {
        musicStage=null;
        var strip=new SettingsTabStrip();
        var views=new[]{PlayerTab(),SourcesTab(),LyricsTab(),WaveTab()};
        for(int i=0;i<views.Length;i++)
        {
            int tab=i;
            strip.Add(MusicTabs[i].Label,"music-tab:"+i,()=>selectMusicTab?.Invoke(tab));
            page.Children.Add(views[i]);
        }
        pageTabsHost.Content=strip;
        selectMusicTab=selected=>
        {
            musicTab=selected;
            for(int i=0;i<views.Length;i++)views[i].Visibility=i==selected?Visibility.Visible:Visibility.Collapsed;
            strip.Select(selected);
            // Every tab has a picture of its own height.
            refreshSettingsLayout?.Invoke();
            ShowMusicStage();
        };
        selectMusicTab(musicTab);
        page.Children.Add(CompactReset(()=>ResetPreferences(current),"category-reset"));
    }

    private double MusicPreviewHeight=>musicTab switch{2=>376,3=>186,_=>306};

    // Search opens the tab that holds what was found.
    private void RevealMusicTab(string section)
    {
        int tab=Array.FindIndex(MusicTabs,item=>item.Sections.Contains(section));
        if(tab>=0)selectMusicTab?.Invoke(tab);
    }

    // Pointing at a tile shows it on the large picture without choosing it.
    private void TryMusic(Button tile,Action<Settings> change)
    {
        tile.MouseEnter+=(_,_)=>
        {
            var tried=PreferenceReset.CloneOf(Draft);change(tried);
            musicStage?.Show(tried,musicTab,true);
        };
        tile.MouseLeave+=(_,_)=>musicStage?.Show(Draft,musicTab,false);
    }

    // ---- Player

    private StackPanel PlayerTab()
    {
        var s=Draft;
        ComboBox icon=null!,content=null!;
        bool syncing=false;
        bool Chosen((string Title,string? Note,string Icon,string Content) look)=>s.ClosedMediaContent==look.Content&&(look.Content=="None"||s.ClosedMediaIcon==look.Icon);
        void Choose(Settings to,(string Title,string? Note,string Icon,string Content) look)
        {
            to.ClosedMediaContent=look.Content;
            if(look.Content=="None")return;
            to.ClosedMediaIcon=look.Icon;
            if(look.Icon=="Waveform"||look.Content=="Waveform")to.LiveActivity=true;
        }
        string[] icons=["Waveform","Artwork","None"],contents=["Title","Waveform","Lyrics","None"];
        void SyncBoxes(){syncing=true;icon.SelectedIndex=Array.IndexOf(icons,s.ClosedMediaIcon);content.SelectedIndex=Array.IndexOf(contents,s.ClosedMediaContent);syncing=false;}
        var closed=StageTiles("Closed media looks",ClosedMusicLooks.Select(look=>(look.Title,look.Note,
            (FrameworkElement)MusicPicture(136,.8,()=>{var sample=PreferenceReset.CloneOf(s);Choose(sample,look);if(look.Content=="None")sample.ShowDate=false;return ClosedMusic(sample,out _);}),
            (Func<bool>)(()=>Chosen(look)),(Action)(()=>{Choose(s,look);SyncBoxes();ShowMusicStage();}))).ToArray());
        closed.Columns=2;
        var closedTiles=closed.Children.OfType<Button>().ToArray();
        for(int i=0;i<closedTiles.Length;i++)
        {
            var look=ClosedMusicLooks[i];
            AutomationProperties.SetAutomationId(closedTiles[i],"music-closed:"+look.Icon+look.Content);
            TryMusic(closedTiles[i],tried=>Choose(tried,look));
        }
        void Changed(){Save();for(int i=0;i<closedTiles.Length;i++)MarkTile(closedTiles[i],Chosen(ClosedMusicLooks[i]));ShowMusicStage();}
        icon=StartChoice("Closed media icon",["Waveform","Album artwork","None"],Array.IndexOf(icons,s.ClosedMediaIcon),index=>{if(syncing)return;s.ClosedMediaIcon=icons[index];Changed();});
        content=StartChoice("Closed media content",["Song title","Waveform","Live lyrics","None"],Array.IndexOf(contents,s.ClosedMediaContent),index=>
        {
            if(syncing)return;
            s.ClosedMediaContent=contents[index];if(contents[index]=="Lyrics")s.LyricsEnabled=true;Changed();
        });

        (string Id,string Title,string? Note,bool Colors,bool Cover)[] looks=[("black","Black¦player",null,false,false),("cover","Colors of the cover¦player",null,true,false),("picture","The cover itself¦player","Blurred and darkened",false,true)];
        void Put(Settings target,(string Id,string Title,string? Note,bool Colors,bool Cover) look){target.AlbumCoverBackdrop=look.Cover;if(!look.Cover)target.AlbumAccent=look.Colors;}
        var open=StageTiles("Open player background",looks.Select(look=>(look.Title,look.Note,
            (FrameworkElement)MusicPicture(136,.78,()=>{var sample=PreferenceReset.CloneOf(s);Put(sample,look);return HoverMusic(sample);}),
            (Func<bool>)(()=>s.AlbumCoverBackdrop==look.Cover&&(look.Cover||s.AlbumAccent==look.Colors)),(Action)(()=>{Put(s,look);ShowMusicStage();}))).ToArray());
        var openTiles=open.Children.OfType<Button>().ToArray();
        for(int i=0;i<openTiles.Length;i++)
        {
            var look=looks[i];
            AutomationProperties.SetAutomationId(openTiles[i],"music-player:"+look.Id);
            TryMusic(openTiles[i],tried=>Put(tried,look));
        }

        return new StackPanel{Children=
        {
            TaggedCard("Closed media display",new Border{Child=new StackPanel{Children=
            {
                PageCard("Closed island¦music",CardBlock("What shows while music plays¦music","",closed)),
                // The rare line closes the tab, below both cards, as on the other pages.
                TaggedCard("Open player",PageCard("Open island¦music",CardBlock("Player background¦music","",open))),
                RareSettings("Rare closed player settings","2 rare settings: any icon with any words¦music",PageCard(null,
                    CardRow("Icon beside it¦music","",icon),
                    CardRow("What stands in the middle¦music","The line that is sung now needs lyrics; without them the wave shows.¦music",content)))
            }}})
        }};
    }

    // ---- Where the music comes from

    private StackPanel SourcesTab()
    {
        var s=Draft;
        var rows=new StackPanel();
        Border Row(FrameworkElement mark,string title,string note,bool on,string identity,Action<bool> change)
        {
            var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            var name=UI.Text(title,13.5,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;words.Children.Add(name);
            if(note.Length>0){var line=UI.Text(note,12,SettingsTheme.Quiet);line.Margin=new(0,2,0,0);line.TextWrapping=TextWrapping.NoWrap;line.TextTrimming=TextTrimming.CharacterEllipsis;words.Children.Add(line);}
            var left=new StackPanel{Opacity=on?1:.55,Children={new DockPanel{Children={mark,words}}}};
            var toggle=GestureSwitch(identity,on,value=>{left.Opacity=value?1:.55;change(value);});
            AutomationProperties.SetName(toggle,title);
            DockPanel.SetDock(mark,Dock.Left);DockPanel.SetDock(toggle,Dock.Right);toggle.Margin=new(14,0,0,0);
            var row=new Border{CornerRadius=new(10),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=SettingsTheme.CardRaised,Padding=new(14,8,14,8),Margin=new(0,0,0,8),MinHeight=52,
                Child=new DockPanel{Children={toggle,left}}};
            MayFinderAppearance.Preserve(row);
            return row;
        }
        FrameworkElement Mark(string id)
        {
            var place=new Grid{Width=32,Height=32,Margin=new(0,0,14,0),VerticalAlignment=VerticalAlignment.Center};
            var plate=RowBadge("Music program¦music");place.Children.Add(plate);
            if(!app.DiagnosticMode)
            {
                var own=new ShortcutIcon(new Shortcut{Name=id,Target="shell:AppsFolder\\"+id,AppId=id}){Width=30,Height=30};
                own.AvailabilityChanged+=known=>plate.Visibility=known?Visibility.Collapsed:Visibility.Visible;
                place.Children.Add(own);
            }
            return place;
        }
        var programs=app.Media.KnownApps.Concat(s.HiddenMediaApps.Where(id=>app.Media.KnownApps.All(known=>known.Id!=id)).Select(id=>(id,MediaService.SourceName(id)))).ToArray();
        foreach(var (id,name) in programs)
        {
            string program=id;
            rows.Children.Add(Row(Mark(id),name,app.Media.Playing&&app.Media.SourceId==id?Localization.Format("Playing now: {0}¦music",app.Media.Title):"",!s.HiddenMediaApps.Contains(id),"music-app:"+id,on=>
            {
                s.HiddenMediaApps.Remove(program);if(!on)s.HiddenMediaApps.Add(program);Save();
            }));
        }
        var globe=RowBadge("Browser¦music");globe.Margin=new(0,0,14,0);
        rows.Children.Add(Row(globe,Localization.Text("Browser¦music"),Localization.Text("Video and music on websites¦music"),!s.ExcludeBrowserMedia,"Exclude browser media sessions",on=>{s.ExcludeBrowserMedia=!on;Save();}));
        if(programs.Length==0)
        {
            var empty=UI.Caption("Turn a song on in any program and it appears here.¦music",12,SettingsTheme.Quiet);
            empty.Margin=new(2,2,0,4);rows.Children.Add(empty);
        }
        return new StackPanel{Children={TaggedCard("Media sources",new Border{Child=new StackPanel{Children=
        {
            PageCard("Programs¦music",CardBlock("Whose music to show¦music","The list grows by itself when a program plays something.¦music",rows)),
            PageCard("When several play¦music",CardRow("Go to the one that started last¦music","",GestureSwitch("Switch to the app that starts playing",s.MediaFollowsPlayback,on=>{s.MediaFollowsPlayback=on;Save();})))
        }}})}};
    }

    // ---- Lyrics

    private StackPanel LyricsTab()
    {
        var s=Draft;
        (string Title,string Note,string Id)[] styles=
            [("Ribbon¦lyrics","Lines glide upward¦lyrics","Slide"),("Focus¦lyrics","The lines beside it are blurred¦lyrics","Focus"),("Karaoke¦lyrics","The line fills as it is sung¦lyrics","Karaoke")];
        var tiles=StageTiles("Lyrics animation preset",styles.Select(style=>(style.Title,(string?)style.Note,(FrameworkElement)LyricsPicture(style.Id),
            (Func<bool>)(()=>s.LyricsAnimation==style.Id),(Action)(()=>{s.LyricsAnimation=style.Id;musicStage?.Show(s,2,true);}))).ToArray());
        var buttons=tiles.Children.OfType<Button>().ToArray();
        for(int i=0;i<buttons.Length;i++)
        {
            string style=styles[i].Id;
            AutomationProperties.SetAutomationId(buttons[i],"music-lyrics:"+style);
            TryMusic(buttons[i],tried=>{tried.LyricsEnabled=true;tried.LyricsAnimation=style;});
        }
        var rows=new List<Border>
        {
            CardBlock("How the words move¦lyrics","",tiles),
            CardRow("Japanese songs¦lyrics","",StartChoice("Lyrics writing system",["Characters¦lyrics","Latin letters¦lyrics"],s.LyricsTextMode=="Romaji"?1:0,index=>s.LyricsTextMode=index==1?"Romaji":"Original"))
        };
        var state=UI.Caption("",12,SettingsTheme.Quiet);state.Margin=new(RowTextInset+2,0,0,8);state.TextWrapping=TextWrapping.Wrap;state.Visibility=Visibility.Collapsed;Accessibility.Live(state);
        var exact=PageCard("Timing¦lyrics",
            CardRow("Shift the lyrics¦lyrics","If the words hurry or fall behind.¦lyrics",TrackNumber("Lyrics timing offset",nameof(Settings.LyricsOffset),s.LyricsOffset,-10,10,0,"s¦lyrics",value=>s.LyricsOffset=value,.1)),
            CardRow("Own lyrics for the song¦lyrics","An .lrc file with the time of every line.¦lyrics",StartPill("Load local timed lyrics…","Choose¦lyrics",()=>
            {
                state.Text=Localization.Text(LyricsFiles.Import(app,this));state.Visibility=Visibility.Visible;
            })),state);
        void Rows()
        {
            foreach(var row in rows.Concat(SettingTree(exact).OfType<Border>().Where(part=>part.Padding.Top==10&&part.Padding.Bottom==10)))
                Depend(row,s.LyricsEnabled,"Show the words with the music¦lyrics","Audio","Lyrics","Show synced lyrics in the media panel");
        }
        Rows();
        return new StackPanel{Children={TaggedCard("Lyrics",new Border{Child=new StackPanel{Children=
        {
            PageCard("Lyrics¦music",new UIElement[]{CardRow("Show the words with the music¦lyrics","",GestureSwitch("Show synced lyrics in the media panel",s.LyricsEnabled,on=>{s.LyricsEnabled=on;Rows();ShowMusicStage();}))}.Concat(rows).ToArray()),
            exact
        }}})}};
    }

    private Border LyricsPicture(string style)
    {
        var lines=IslandSamplePages.LyricLines(style,false,1.05);lines.Margin=new(20,20,16,20);
        IslandMockupStyle.ApplyColors(lines.Resources,MusicCover.Primary);
        return new Border{Child=lines,Height=134,CornerRadius=new(13,13,0,0),IsHitTestVisible=false,
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:new LinearGradientBrush(Color.FromRgb(0x33,0x35,0x3D),Color.FromRgb(0x2B,0x2A,0x2C),90)};
    }

    // ---- Wave and volume

    private StackPanel WaveTab()
    {
        var s=Draft;
        (string Title,string Note,string Id)[] sources=[("Frequencies¦wave","Bass on the left, treble on the right¦wave","Spectrum"),("Loudness¦wave","How the sound changed within a second¦wave","Envelope")];
        var tiles=StageTiles("Visualizer input",sources.Select(source=>(source.Title,(string?)source.Note,
            (FrameworkElement)MusicPicture(134,.8,()=>{var sample=PreferenceReset.CloneOf(s);sample.WaveformSource=source.Id;ShowsWave(sample);return ClosedMusic(sample,out _);}),
            (Func<bool>)(()=>s.WaveformSource==source.Id),(Action)(()=>{s.WaveformSource=source.Id;ShowMusicStage();}))).ToArray());
        var buttons=tiles.Children.OfType<Button>().ToArray();
        for(int i=0;i<buttons.Length;i++)
        {
            string source=sources[i].Id;
            AutomationProperties.SetAutomationId(buttons[i],"music-wave:"+source);
            TryMusic(buttons[i],tried=>tried.WaveformSource=source);
        }

        // The short hints of the island: a tile switches its hint on and off.
        Button brightness=null!,volume=null!,device=null!;CheckBox above=null!,hints=null!;bool syncing=false;Border aboveRow=null!;
        void Sync()
        {
            syncing=true;MarkTile(brightness,s.ReactiveFeedback&&s.BrightnessFeedback);
            MarkTile(volume,s.ReactiveFeedback&&s.VolumeFeedback&&s.VolumeInIsland);MarkTile(device,s.ReactiveFeedback&&s.DeviceFeedback);
            above.IsChecked=s.ReactiveFeedback&&s.VolumeFeedback;hints.IsChecked=s.ReactiveFeedback;syncing=false;
            Depend(aboveRow,s.ReplaceSystemVolumeKeys,"Use MayBi for standard volume keys","Audio","Audio behavior","Use MayBi for standard volume keys");
        }
        brightness=PetTile(MusicPicture(134,.75,()=>BrightnessHint(s)),"Screen brightness¦music",null,false,()=>
        {
            bool on=!(s.ReactiveFeedback&&s.BrightnessFeedback);
            s.BrightnessFeedback=on;if(on)s.ReactiveFeedback=true;Save();Sync();
        },captionLeft:true);
        AutomationProperties.SetAutomationId(brightness,"music-hint:brightness");
        volume=PetTile(MusicPicture(134,.75,()=>FeedbackHint(s,"volume","62 %",62)),"Volume¦hint",null,false,()=>
        {
            bool on=!(s.ReactiveFeedback&&s.VolumeFeedback&&s.VolumeInIsland);
            s.VolumeInIsland=on;if(on)s.VolumeFeedback=s.ReactiveFeedback=true;Save();Sync();
        },captionLeft:true);
        AutomationProperties.SetAutomationId(volume,"music-hint:volume");
        device=PetTile(MusicPicture(134,.75,()=>FeedbackHint(s,"headphones",Localization.Text("Headphones¦hint"),null)),"Headphones change¦hint",null,false,()=>
        {
            bool on=!(s.ReactiveFeedback&&s.DeviceFeedback);
            s.DeviceFeedback=on;if(on)s.ReactiveFeedback=true;Save();Sync();
        },captionLeft:true);
        AutomationProperties.SetAutomationId(device,"music-hint:device");
        above=GestureSwitch("Volume indicator above windows",false,on=>{if(syncing)return;s.VolumeFeedback=on;if(on)s.ReactiveFeedback=true;Save();Sync();});
        hints=GestureSwitch("Feedback for volume & audio device changes",false,on=>{if(syncing)return;s.ReactiveFeedback=on;Save();Sync();});
        aboveRow=CardRow("Volume above windows¦music","",above);
        Sync();

        string[] styles=["Seam","Glass","Ring","Vertical","Wave"],labels=["Light seam","Glass fill","Ring","Vertical","Wave"];
        var looks=StageTiles("Volume indicator style",styles.Select((style,index)=>(labels[index],(string?)null,(FrameworkElement)new Border
            {
                Height=96,CornerRadius=new(13,13,0,0),Background=PreviewCardWallpaper,IsHitTestVisible=false,Padding=new(10),
                Child=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=new VolumeIndicatorVisual(style,.54,false,VolumeIndicatorPalette.For(s))}
            },(Func<bool>)(()=>s.VolumeIndicatorStyle==style),(Action)(()=>s.VolumeIndicatorStyle=style))).ToArray());
        for(int i=0;i<styles.Length;i++)AutomationProperties.SetAutomationId(looks.Children[i],"volume-style:"+styles[i]);

        audioSignalWave=new ActivityVisual{WaveOnly=true,Width=96,Height=16,HorizontalAlignment=HorizontalAlignment.Right};
        audioSignalState=UI.Text(Localization.Text("Reading selected app…"),12,SettingsTheme.Quiet);audioSignalState.TextWrapping=TextWrapping.Wrap;audioSignalState.Margin=new(RowTextInset+2,0,0,8);
        // Some screens do not tell Windows about their brightness; the island says so instead of staying silent.
        (brightnessState.Parent as Panel)?.Children.Remove(brightnessState);
        brightnessState.Text=Localization.Text(app.BrightnessStatus);brightnessState.TextWrapping=TextWrapping.Wrap;brightnessState.Margin=new(RowTextInset+2,0,0,8);
        // The brightness tile already shows that its hints are off; the line is for a screen that cannot report.
        ShowBrightnessState();
        var keys=Faced(StartPill("Open Windows integration","Open",()=>OpenSettingsSearchResult(WindowsIntegrationTarget("volumeKeys"))));keys.HorizontalAlignment=HorizontalAlignment.Right;keys.Margin=new(0);
        // The row already carries the name; the line under it only opens the profiles.
        var audioProfiles=LazyToolSettings("tools-audio-profiles");audioProfiles.Header=Localization.Text("Show¦rare");
        audioProfiles.Expanded+=(_,e)=>{if(ReferenceEquals(e.OriginalSource,audioProfiles))audioProfiles.Header=Localization.Text("Hide¦rare");};
        audioProfiles.Collapsed+=(_,e)=>{if(ReferenceEquals(e.OriginalSource,audioProfiles))audioProfiles.Header=Localization.Text("Show¦rare");};
        return new StackPanel{Children=
        {
            TaggedCard("Visualizer",PageCard("Wave¦music",
                CardBlock("What the wave shows¦wave","",tiles),
                CardRow("Sensitivity¦wave","Higher when the music is quiet.¦wave",TrackNumber("Visualizer sensitivity",nameof(Settings.WaveformSensitivity),s.WaveformSensitivity,.5,3,1.35,"×",value=>{s.WaveformSensitivity=value;ShowMusicStage();},.05)),
                CardRow("Move a little in quiet parts¦wave","",GestureSwitch("Gentle waveform motion during quiet playback",s.WaveformIdleMotion,on=>{s.WaveformIdleMotion=on;Save();})))),
            TaggedCard("Live feedback",PageCard("Hints in the island¦music",
                CardBlock("What to show for a second¦music","Press a tile to turn it on or off.¦music",new UniformGrid{Columns=3,Children={volume,brightness,device}}),
                aboveRow)),
            TaggedCard("Volume mixer",PageCard("Sound of the computer¦music",
                CardRow("Volume of programs¦music","Every program has a volume of its own.¦music",StartPill("Open volume mixer","Open",()=>app.OpenMixer())),
                CardRow("Windows sound settings","",StartPill("Windows sound settings","Open",()=>ShortcutService.Open(new(){Target="ms-settings:sound"}))))),
            RareSettings("Rare sound settings","6 rare settings: volume look, volume keys, sound profiles¦music",
                TaggedCard("Audio behavior",PageCard(null,
                    CardBlock("Look of the volume above windows¦music","",looks),
                    CardRow("All hints about volume and devices¦music","",hints),brightnessState,
                    CardRow("Volume keys¦music","Which program answers them is chosen among the Windows settings.¦music",keys),
                    CardRow("Movement on the closed island¦music","The wave, timer progress and breathing during focus.¦music",GestureSwitch("Live activity · audio, progress & focus breathing",s.LiveActivity,on=>{s.LiveActivity=on;Save();ShowMusicStage();})),
                    CardBlock("Audio profiles","A set of volumes in one click.¦music",audioProfiles))),
                TaggedCard("Live signal",PageCard(null,CardRow("What MayBi hears now¦music","",audioSignalWave),audioSignalState)))
        }};
    }

    private void ShowBrightnessState()=>brightnessState.Visibility=app.BrightnessStatus=="Brightness feedback off"?Visibility.Collapsed:Visibility.Visible;

    private static void ShowsWave(Settings settings)
    {
        settings.LiveActivity=true;settings.ClosedMediaIcon="Artwork";settings.ClosedMediaContent="Waveform";
    }

    // ---- The island in the pictures

    private static CoverPalette? musicCover;
    private static CoverPalette MusicCover=>musicCover??=CoverPalette.Extract(PreviewArtwork.SongCover);

    private Settings MusicSettings(Settings source)
    {
        var s=PreferenceReset.CloneOf(source);
        s.DockEdge="Top";if(s.Preset!="Mac"){s.AlwaysTucked=false;s.SetIslandShape("Drop");}
        if(!s.Widgets.Any(item=>item.Id=="media"))s.Widgets.Add(new WidgetSetting{Id="media"});
        foreach(var item in s.Widgets.Where(item=>item.Id is "media" or "clock"))item.Enabled=true;
        return s;
    }

    private (Grid Island,Size Size) MusicIsland(Settings s,Size size,bool closed,Func<IslandSurface,FrameworkElement> fill)
    {
        var surface=new IslandSurface{IsHitTestVisible=false,SharedMaterial=true,Width=size.Width,Height=size.Height};
        IslandProfilePreview.ApplySurface(surface,s,closed,"Top");
        surface.BeginUpdate();surface.SurfaceWidth=size.Width;surface.SurfaceHeight=size.Height;surface.EndUpdate();surface.Refresh();
        var content=new Grid{Children={fill(surface)},Clip=surface.Contour};
        var island=new Grid{Width=size.Width,Height=size.Height,IsHitTestVisible=false,Children={surface,content}};
        if(!closed)
        {
            // The cover itself behind the player replaces the colours taken from it, as on the real island.
            if(s.AlbumCoverBackdrop)surface.AlbumCover=PreviewArtwork.SongCover;
            surface.AlbumTint=IslandMockupStyle.ApplyColors(island.Resources,s.AlbumAccent&&!s.AlbumCoverBackdrop?MusicCover.Primary:null);
        }
        return (island,size);
    }

    private (Grid Island,Size Size) ClosedMusic(Settings source,out List<ActivityVisual> waves)
    {
        var s=MusicSettings(source);var drawn=waves=new List<ActivityVisual>();
        return MusicIsland(s,new(Math.Clamp(s.Width,260,320),Math.Clamp(s.Height,30,40)),true,surface=>
            new IslandProfilePreview(s,true,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter,SampleSleeve()).Closed(surface.Width,surface.Height,s.PanelWidth,surface.Notch,(width,height,slender)=>
            {
                var wave=new ActivityVisual{Width=width,Height=height,WaveOnly=true,Slender=slender};
                for(int step=0;step<30;step++)SongWave(wave,s,step/30d);
                drawn.Add(wave);return wave;
            }));
    }

    private (Grid Island,Size Size) HoverMusic(Settings source,Brush? sleeve=null)
    {
        var s=MusicSettings(source);
        return MusicIsland(s,new(IslandMockupStyle.HoverWidth,IslandMockupStyle.HoverHeight),false,surface=>
            new IslandProfilePreview(s,true,app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter,sleeve??SampleSleeve()).Hover(surface.Width,surface.Height,surface.Notch,true,"media",null,
                (width,height,slender)=>new ActivityVisual{Width=width,Height=height,WaveOnly=true,Slender=slender}));
    }

    private static Brush SampleSleeve()
    {
        var brush=new ImageBrush(PreviewArtwork.SongCover){Stretch=Stretch.UniformToFill};brush.Freeze();return brush;
    }

    // The same short hint the closed island gives when the brightness keys are pressed.
    private (Grid Island,Size Size) BrightnessHint(Settings source)=>FeedbackHint(source,"sun","80 %",80);

    // Icon, words and, for a level, the line along the bottom in the island's accent.
    private (Grid Island,Size Size) FeedbackHint(Settings source,string glyph,string words,double? level)
    {
        var s=MusicSettings(source);
        return MusicIsland(s,new(200,Math.Clamp(s.Height,34,40)),true,surface=>
        {
            var ink=SettingEffectPreview.CapsuleInk(s,true);
            var icon=Icons.Create(glyph,15,ink);var label=UI.Text(words,12,ink);label.FontWeight=FontWeights.SemiBold;
            foreach(var part in new FrameworkElement[]{icon,label})part.VerticalAlignment=VerticalAlignment.Center;
            var line=new DockPanel{Margin=new(34,0,34,0),LastChildFill=level!=null};
            DockPanel.SetDock(icon,Dock.Left);line.Children.Add(icon);
            if(level==null){label.Margin=new(8,0,0,0);line.HorizontalAlignment=HorizontalAlignment.Center;line.Children.Add(label);return line;}
            DockPanel.SetDock(label,Dock.Right);line.Children.Add(label);line.Children.Add(new Border());
            var bar=new ProgressBar{Maximum=100,Value=level.Value,Height=3,Foreground=ThemePalette.AccentBrush(ThemeSurface.Island,s),Margin=new(34,0,34,3),VerticalAlignment=VerticalAlignment.Bottom};
            return new Grid{Children={line,bar}};
        });
    }

    // A song that never ends: the measured bands or the loudness of the last second.
    private static void SongWave(ActivityVisual wave,Settings s,double at)
    {
        float[]? bands=s.WaveformSource=="Spectrum"?Enumerable.Range(0,25)
            .Select(index=>(float)Math.Clamp(Math.Exp(-index/19d)*(.5+.2*Math.Sin(at*5+index*.55)+.12*Math.Sin(at*11+index*1.7)),0,1)).ToArray():null;
        double level=Math.Clamp(.42+.3*Math.Sin(at*7.1)+.18*Math.Sin(at*17.3),0,1);
        wave.Sample(level,1/30d,0,false,false,s.LiveActivity,at,true,false,bands,s.WaveformSensitivity);
    }

    // The island hangs from the top edge of the wallpaper and takes the given part of the tile's width.
    private Border MusicPicture(double height,double share,Func<(Grid Island,Size Size)> draw)
    {
        var (island,size)=draw();
        var desk=new Canvas{IsHitTestVisible=false,Children={island}};
        var picture=new Border{Child=desk,Height=height,ClipToBounds=true,CornerRadius=new(13,13,0,0),Background=PreviewCardWallpaper,IsHitTestVisible=false};
        picture.SizeChanged+=(_,_)=>
        {
            double scale=Math.Min(picture.ActualWidth*share/size.Width,(height-8)/size.Height);
            island.LayoutTransform=new ScaleTransform(scale,scale);
            Canvas.SetLeft(island,(picture.ActualWidth-size.Width*scale)/2);
            picture.Clip=new RectangleGeometry(new Rect(0,0,picture.ActualWidth,height+14),13,13);
        };
        return picture;
    }

    // ---- Preview

    private void ShowMusicStage()
    {
        musicStage??=new(this);
        musicStage.Scene.Height=CardSceneHeight;
        musicStage.Show(Draft,musicTab,false);
        PublishEffectsScene(musicStage.Scene,"Music & sound");
    }

    private sealed class MusicStage
    {
        private readonly SettingsWindow window;
        private readonly Canvas desk=new();
        private readonly DispatcherTimer frames=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(33)};
        private List<ActivityVisual> waves=[];
        private Settings shown=new();
        private int tab;
        private bool played;
        private double at=1;
        internal CardScene Scene {get;}

        internal MusicStage(SettingsWindow window)
        {
            this.window=window;
            Scene=new CardScene(desk){Background=Brushes.Transparent,OwnCaption=true};
            AutomationProperties.SetAutomationId(Scene,"music-preview");
            Scene.Stage.SizeChanged+=(_,e)=>{if(e.WidthChanged)Draw();};
            frames.Tick+=(_,_)=>
            {
                at+=1/30d;
                foreach(var wave in waves)SongWave(wave,shown,at);
            };
            Scene.IsVisibleChanged+=(_,_)=>Pace();Scene.Unloaded+=(_,_)=>frames.Stop();Scene.Loaded+=(_,_)=>Pace();
        }

        internal void Show(Settings settings,int tab,bool played){shown=settings;this.tab=tab;this.played=played;Draw();played=false;}

        private void Pace()
        {
            if(Scene.IsVisible&&waves.Count>0&&Motion.Enabled&&!shown.ReduceMotion&&!window.app.DiagnosticMode)frames.Start();else frames.Stop();
        }

        private void Draw()
        {
            double width=Scene.Stage.ActualWidth;if(width<100)return;
            desk.Children.Clear();waves=[];
            void Hang((Grid Island,Size Size) made,double scale,double center)
            {
                made.Island.LayoutTransform=new ScaleTransform(scale,scale);
                Put(desk,made.Island,center*width-made.Size.Width*scale/2,0);
            }
            if(tab==2)
            {
                // The words tab shows the words, also while they are switched off.
                var words=PreferenceReset.CloneOf(shown);words.LyricsEnabled=true;
                var made=OpenTab(window.app,words,"media",played,SampleSleeve());
                var surface=made.Island.Children.OfType<IslandSurface>().First();
                surface.AlbumTint=IslandMockupStyle.ApplyColors(made.Island.Resources,shown.AlbumAccent?MusicCover.Primary:null);
                Hang(made,Math.Min((CardScene.DesignHeight-14)/made.Size.Height,(width-150)/made.Size.Width),.5);
            }
            else if(tab==3)
            {
                var sample=PreferenceReset.CloneOf(shown);bool live=sample.LiveActivity;ShowsWave(sample);sample.LiveActivity=live;
                var made=window.ClosedMusic(sample,out waves);
                Hang(made,width*.54/made.Size.Width,.5);
            }
            else
            {
                var closed=window.ClosedMusic(shown,out waves);
                Hang(closed,Math.Min(1,width*.32/closed.Size.Width),.2);
                var player=window.HoverMusic(shown);
                Hang(player,Math.Min(.62,width*.4/player.Size.Width),.63);
            }
            Pace();
        }
    }
}
