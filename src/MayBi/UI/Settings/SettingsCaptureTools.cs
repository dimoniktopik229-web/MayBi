using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Path=System.IO.Path;

namespace MayBi;

// The page "Screen and text" of mockup v3-23 (mk22-23-screen): ready sets, the chosen set, sound, files and text from the screen.
public sealed partial class SettingsWindow
{
    private CaptureStage? captureStage;

    private void CaptureToolsPage()
    {
        captureStage=null;
        var body=new StackPanel();
        page.Children.Add(body);
        FillCapturePage(body);
    }

    // A ready set changes most rows at once, so the cards are laid out again in the same place.
    private void FillCapturePage(StackPanel body)
    {
        var s=Draft;
        body.Children.Clear();
        var chosen=CapturePresets.Selected(s);
        var sets=new UniformGrid{Columns=4,Margin=new(-4,0,-4,0)};UI.LocalizedName(sets,"Recording set");
        void Again(string? focus=null)
        {
            FillCapturePage(body);captureStage?.Show(s);
            if(focus!=null)Dispatcher.BeginInvoke(DispatcherPriority.Input,()=>SettingTree(body).OfType<Button>().FirstOrDefault(button=>AutomationProperties.GetAutomationId(button)==focus)?.Focus());
        }
        void PaintSets()
        {
            sets.Children.Clear();
            foreach(var preset in CapturePresets.All(s))
                sets.Children.Add(CaptureSetTile(preset,preset.Id==s.CapturePreset,()=>{CapturePresets.Select(s,preset.Id);Save();Again("capture-set:"+preset.Id);}));
            if(CapturePresets.All(s).Count(preset=>!CapturePresets.IsBuiltIn(preset.Id))<CapturePresets.OwnLimit)
                sets.Children.Add(CaptureAddTile(()=>{if(CapturePresets.Add(s) is {} made){Save();Again("capture-set:"+made.Id);}}));
            // Four ready sets and one more place stand in a single row.
            sets.Columns=Math.Clamp(sets.Children.Count,4,5);
        }
        // Every row below belongs to the chosen set, so the set remembers the new value.
        void Kept(){CapturePresets.Keep(s);PaintSets();captureStage?.Show(s);}
        PaintSets();
        body.Children.Add(TaggedCard("Recording sets",PageCard("Ready sets¦capture",CardBlock("What the recording is for¦capture","A set puts the quality and the sound in place.",sets))));

        // ---- The chosen set
        var rows=new List<UIElement>();
        if(chosen!=null)
        {
            var name=UI.Input("Name of the set",chosen.Name);name.Width=210;name.MaxLength=40;name.Margin=new(0);name.VerticalAlignment=VerticalAlignment.Center;
            AutomationProperties.SetAutomationId(name,"capture-set-name");
            void Rename()
            {
                if(CapturePresets.Selected(s) is not {} now||name.Text.Trim()==now.Name)return;
                CapturePresets.Keep(s,name.Text);name.Text=CapturePresets.Selected(s)!.Name;PaintSets();Save();
            }
            name.LostKeyboardFocus+=(_,_)=>Rename();
            name.KeyDown+=(_,args)=>{if(args.Key==Key.Enter){Rename();args.Handled=true;}};
            rows.Add(CardRow("Name¦capture","",name));
        }
        rows.Add(CardRow("What to record¦capture","",StartChoice("Recording source",["Whole screen¦capture","Window¦capture","Area¦capture"],Math.Max(0,Array.IndexOf(CapturePresets.Sources,s.CaptureSourceKind)),
            index=>{s.CaptureSourceKind=CapturePresets.Sources[index];Kept();})));
        bool gif=s.CaptureFormat=="Gif";
        rows.Add(CardRow("Record into¦capture",gif?"A GIF goes straight to the clipboard and has no sound.":"",StartChoice("Recording format",["MP4 video¦capture","GIF"],gif?1:0,
            index=>{s.CaptureFormat=index==1?"Gif":"Mp4";Kept();Dispatcher.BeginInvoke(DispatcherPriority.Input,()=>Again());})));
        if(!gif)rows.Add(CardRow("Compression¦capture","H.265 takes less space. If the computer cannot, H.264 is recorded.",StartChoice("Recording compression",["H.264","H.265"],s.CaptureCodec=="H265"?1:0,
            index=>s.CaptureCodec=index==1?"H265":"H264")));
        // The recorder's own page also offers 2160p; it is listed here only while it is in use.
        int[] heights=CapturePresets.Heights.Contains(CapturePresets.Height(s))?CapturePresets.Heights:[..CapturePresets.Heights,CapturePresets.Height(s)];
        rows.Add(CardRow("Resolution¦capture","",StartChoice("Recording resolution",heights.Select(CaptureHeight).ToArray(),Array.IndexOf(heights,CapturePresets.Height(s)),
            index=>{CapturePresets.SetHeight(s,heights[index]);Kept();})));
        var rates=gif?MayBiTools.GifRates:CapturePresets.Rates;
        rows.Add(CardRow("Frames per second¦capture","",StartChoice("Recording frame rate",rates.Select(rate=>rate.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray(),
            Array.IndexOf(rates,gif?CapturePresets.GifRate(s.CaptureGifFps):CapturePresets.Rate(s.CaptureRecordingFps)),
            index=>{if(gif)s.CaptureGifFps=rates[index];else s.CaptureRecordingFps=rates[index];Kept();})));
        rows.Add(CardRow("Picture quality¦capture","The higher, the bigger the file.",TrackNumber("Recording picture quality","capture-quality",s.CaptureQuality,30,100,85," %",value=>{s.CaptureQuality=(int)value;Kept();},5)));
        rows.Add(CardRow("Show the pointer and clicks¦capture","",GestureSwitch("Show pointer and clicks in the recording",s.CaptureRecordingPointer,on=>{s.CaptureRecordingPointer=on;Kept();})));
        var (keys,recorder)=KeyRecorder("Recording","Recording shortcut key",()=>s.CaptureHotkeyModifiers+"+"+s.CaptureHotkeyKey,(modifiers,key)=>{s.CaptureHotkeyModifiers=modifiers;s.CaptureHotkeyKey=key;Save();},plus:true);
        var keysRow=CardRow("Start and stop keys¦capture","",keys);
        void Keys()=>Depend(keysRow,s.CaptureHotkeyEnabled,"Recording keys work¦capture","CaptureTools","Screen recording","Recording shortcut");
        Keys();
        rows.Add(keysRow);rows.Add(recorder);rows.Add(ShortcutPreview("Recording",true));
        if(chosen!=null&&(!CapturePresets.IsBuiltIn(chosen.Id)||s.CapturePresets.Any(preset=>preset.Id==chosen.Id)))
        {
            bool ready=CapturePresets.IsBuiltIn(chosen.Id);
            rows.Add(CardRow(ready?"Bring the set back¦capture":"Delete this set¦capture",ready?"To the values it came with.":"",
                StartPill(ready?"Restore recording set":"Delete recording set",ready?"Bring back¦capture":"Delete¦capture",()=>{CapturePresets.Remove(s,chosen.Id);Save();Again(ready?"capture-set:"+chosen.Id:"capture-set-add");})));
        }
        var card=PageCard("The recording¦capture",rows.ToArray());
        if(chosen!=null&&SettingTree(card).OfType<TextBlock>().FirstOrDefault() is {} heading){heading.Text=Localization.Format("Set up “{0}”",chosen.Name).ToUpper(Localization.DisplayCulture);SpaceCapitals(heading);}
        body.Children.Add(TaggedCard("Screen recording",card));

        // ---- Sound and start
        var voice=new List<Border>();Border level=null!;
        void Voice()
        {
            foreach(var row in voice)Depend(row,s.CaptureRecordingMicrophone,"Microphone¦capture","CaptureTools","Recording sound","Record microphone");
            // The level is set by hand only in the manual mode, which the row itself explains.
            if(s.CaptureRecordingMicrophone){bool manual=s.CaptureMicrophoneMode!="Auto";level.IsEnabled=manual;level.Opacity=manual?1:.45;}
        }
        voice.Add(CardRow("Microphone volume¦capture","Auto keeps your voice even. Manual leaves the volume to you.",StartChoice("Microphone volume mode",["Auto¦capture","Manual¦capture"],s.CaptureMicrophoneMode=="Auto"?0:1,
            index=>{s.CaptureMicrophoneMode=index==0?"Auto":"Manual";Voice();})));
        voice.Add(level=CardRow("Level¦capture","Moves while “Manual” is chosen.",TrackNumber("Recording microphone level","capture-microphone-level",s.CaptureMicrophoneVolume,0,100,100," %",value=>s.CaptureMicrophoneVolume=(int)value,5)));
        voice.Add(CardRow("Check¦capture","Say something, the bars should move.",MicrophoneCheck()));
        voice.Add(CardRow("Which microphone¦capture","",MicrophoneChoice(s)));
        body.Children.Add(TaggedCard("Recording sound",PageCard("Sound and start¦capture",new UIElement[]
        {
            CardRow("Computer sound¦capture","",GestureSwitch("Record system sound",s.CaptureRecordingSystemAudio,on=>{s.CaptureRecordingSystemAudio=on;Kept();})),
            CardRow("Microphone¦capture","Record your voice.",GestureSwitch("Record microphone",s.CaptureRecordingMicrophone,on=>{s.CaptureRecordingMicrophone=on;Voice();Kept();}))
        }.Concat(voice).Append(CardRow("Countdown before recording¦capture","",StartChoice("Recording countdown",["3 seconds¦capture","No countdown¦capture"],s.CaptureRecordingCountdown==0?1:0,index=>s.CaptureRecordingCountdown=index==1?0:3))).ToArray())));
        Voice();

        // ---- Files
        string Folder()=>string.IsNullOrWhiteSpace(s.CaptureRecordingFolder)?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),"MayBi"):s.CaptureRecordingFolder;
        // The usual folder reads by its short name (mockup v3-23); the full path stays in the tip.
        string Shown()=>string.IsNullOrWhiteSpace(s.CaptureRecordingFolder)?Localization.Text("Videos¦capture")+"\\MayBi":s.CaptureRecordingFolder;
        var folder=UI.Text(Shown(),12,SettingsTheme.Quiet);folder.Margin=new(0,3,0,0);folder.TextTrimming=TextTrimming.CharacterEllipsis;folder.ToolTip=Folder();
        var choose=StartPill("Choose recording folder…","Choose¦capture",()=>
        {
            var dialog=new OpenFolderDialog{Title=Localization.Text("Choose recording folder"),InitialDirectory=Directory.Exists(Folder())?Folder():Environment.GetFolderPath(Environment.SpecialFolder.MyVideos)};
            if(dialog.ShowDialog(this)!=true)return;
            s.CaptureRecordingFolder=dialog.FolderName;folder.Text=dialog.FolderName;folder.ToolTip=dialog.FolderName;Save();
        });
        var place=RowHeading(RowBadge("Recording folder¦capture"),RowTitle("Recording folder¦capture"),"");((Panel)place.Children[1]).Children.Add(folder);
        body.Children.Add(TaggedCard("Recording files",PageCard("Files¦capture",
            CardRow("Save without asking¦capture","",GestureSwitch("Save recordings automatically",s.CaptureRecordingAutoSave,on=>s.CaptureRecordingAutoSave=on)),
            CardRow(RowLayout(place,choose)),
            CardRow("Keep free on the disk¦capture","",TrackNumber("Recording space reserve","capture-reserve",s.CaptureRecordingReserveMiB,128,4096,512,"MB¦capture",value=>s.CaptureRecordingReserveMiB=(int)value,128)),
            CardRow("Warn in advance¦capture","Before the space runs out.",TrackNumber("Warn before reaching recording reserve","capture-warning",s.CaptureRecordingWarningMinutes,1,15,2," min",value=>s.CaptureRecordingWarningMinutes=(int)value)))));

        // ---- Text from the screen
        var pick=StartPill("Select text on the screen","Select¦capture",()=>_=app.Tools?.CopyScreenText());Pill(pick,true);
        body.Children.Add(TaggedCard("Text from screen",PageCard("Text from the screen¦capture",
            CardRow("Recognize the selected text¦capture","Draw a frame and the text goes to the clipboard.",pick))));
        // Mockup mk61-sel: the switch and the two moments, drawn from the very parts that appear over the text.
        var moments=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new(46,4,0,12)};
        moments.Children.Add(SelectedTextPicture(false));moments.Children.Add(SelectedTextPicture(true));
        body.Children.Add(TaggedCard("Text from screen",PageCard("Selected text¦capture",
            CardRow("Buttons over the selected text","They appear when you select text. Not every program supports it.¦seltext",
                GestureSwitch("Buttons over the selected text",s.SelectedTextEnabled,on=>s.SelectedTextEnabled=on)),
            moments)));

        var languages=new ComboBox{MinHeight=34,MinWidth=210};UI.LocalizedName(languages,"Recognition language");
        languages.Items.Add(new CaptureOcrLanguage("auto",Localization.Text("As in Windows¦capture")));
        try{foreach(var item in CaptureOcrService.Languages())languages.Items.Add(item);}
        catch(Exception error){app.Store.Log(error);}
        languages.SelectedItem=languages.Items.Cast<CaptureOcrLanguage>().FirstOrDefault(language=>language.Tag==s.CaptureOcrLanguage)??languages.Items[0];
        languages.SelectionChanged+=(_,_)=>{if(languages.SelectedItem is CaptureOcrLanguage language){s.CaptureOcrLanguage=language.Tag;Save();}};
        body.Children.Add(RareSettings("Rare recording settings","2 rare settings: text language, keys",PageCard(null,
            CardRow("Text language¦capture","From the languages installed in Windows.",languages),
            CardRow("Recording keys work¦capture","",GestureSwitch("Recording shortcut",s.CaptureHotkeyEnabled,on=>{s.CaptureHotkeyEnabled=on;Keys();})))));
    }

    private static FrameworkElement SelectedTextPicture(bool translating)
    {
        var look=new SelectedTextLook();
        var parts=SelectedTextBar.Buttons(look,()=>{},()=>{},()=>{},()=>{});
        if(translating)look.Choose(parts.Translate,true);
        parts.View.Margin=new(8,8,8,translating?2:4);parts.View.HorizontalAlignment=HorizontalAlignment.Center;
        var sample=new Border{Background=UI.Brush("#B3D4FC"),Padding=new(5,2,5,2),HorizontalAlignment=HorizontalAlignment.Center,
            Child=new TextBlock{Text="The water is so still at dawn",FontSize=13.5,Foreground=UI.Brush("#1D1B19")}};
        var stage=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={parts.View,sample}};
        if(translating)
        {
            var way=look.Small(SelectedTextLanguage.Caption("English")+" → "+SelectedTextLanguage.Caption("Russian"));
            var words=UI.Text(Localization.Text("The water is so still at dawn¦sample"),14,look.Ink);words.FontWeight=FontWeights.Medium;words.Margin=new(0,3,0,0);
            var card=look.Surface(new StackPanel{Width=300,Children={way,words}},14,new(14,8,14,9));
            card.Margin=new(8,8,8,8);card.HorizontalAlignment=HorizontalAlignment.Center;stage.Children.Add(card);
        }
        var page=new Border{Height=150,CornerRadius=new(14,14,0,0),Background=UI.Brush("#F7F7F7"),IsHitTestVisible=false,
            Child=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=stage}};
        MayFinderAppearance.Preserve(page);
        var title=UI.Text(Localization.Text(translating?"Pressed “Translate”¦seltext":"Selected some text¦seltext"),13,SettingsTheme.Bone);title.FontWeight=FontWeights.SemiBold;title.TextWrapping=TextWrapping.Wrap;
        var note=UI.Text(Localization.Text(translating?"The model connected in May Ai translates¦seltext":"Copy, translate, find or ask May Ai¦seltext"),11.5,SettingsTheme.Quiet);note.TextWrapping=TextWrapping.Wrap;note.Margin=new(0,2,0,0);
        MayFinderAppearance.Preserve(title);MayFinderAppearance.Preserve(note);
        return new Border{Margin=new(0,0,translating?0:12,0),CornerRadius=new(14),Background=SettingsTheme.CardRaised,
            Child=new StackPanel{Children={page,new StackPanel{Margin=new(13,9,13,11),Children={title,note}}}}};
    }

    private static string CaptureHeight(int height)=>height==0?"As on the screen¦capture":height+"p";

    // "1080p · 30 · microphone": what the set does, in one line.
    private static string CaptureSummary(int height,int fps,bool microphone)
        =>(height==0?Localization.Text("As on the screen¦capture"):height+"p")+" · "+fps+(microphone?" · "+Localization.Text("microphone¦capture"):"");

    private static Button CaptureSetTile(CapturePreset preset,bool chosen,Action choose)
    {
        var badge=RowBadge(preset.Id switch{"Game"=>"Set for a game¦capture","Call"=>"Set for a call¦capture","Light"=>"Set for a light file¦capture","Gif"=>"Set for a GIF¦capture",_=>"Own set¦capture"});
        badge.VerticalAlignment=VerticalAlignment.Center;badge.Margin=new(0,0,10,0);
        var name=UI.Text(preset.Name,13,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.Wrap;name.LineHeight=16;name.MaxHeight=33;
        var facts=UI.Text(CaptureSummary(preset.Height,preset.Fps,preset.Microphone),11,SettingsTheme.Quiet);facts.TextWrapping=TextWrapping.Wrap;facts.Margin=new(0,2,0,0);
        MayFinderAppearance.Preserve(name);MayFinderAppearance.Preserve(facts);
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={name,facts}};
        var line=new DockPanel();DockPanel.SetDock(badge,Dock.Left);line.Children.Add(badge);line.Children.Add(words);
        var tile=CaptureTile(preset.Name,line,choose);
        tile.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        tile.Background=Accessibility.HighContrast?SystemColors.WindowBrush:SettingsTheme.CardRaised;
        tile.BorderBrush=chosen?SettingsTheme.NeutralAccent:SettingsTheme.LineSoft;tile.BorderThickness=new(chosen?1.6:1);
        AutomationProperties.SetAutomationId(tile,"capture-set:"+preset.Id);
        AutomationProperties.SetItemStatus(tile,Localization.Text(chosen?"Selected":"Not selected"));
        return tile;
    }

    private static Grid CaptureAddTile(Action add)
    {
        var words=UI.Caption("+  "+Localization.Text("Own set¦capture"),13,SettingsTheme.Bone);words.HorizontalAlignment=HorizontalAlignment.Center;words.VerticalAlignment=VerticalAlignment.Center;MayFinderAppearance.Preserve(words);
        var tile=CaptureTile("Add a recording set",words,add);tile.Background=Brushes.Transparent;tile.BorderThickness=new(0);
        AutomationProperties.SetAutomationId(tile,"capture-set-add");
        return new Grid{Children={new Rectangle{Margin=new(4),Stroke=SettingsTheme.Quiet,StrokeThickness=1,StrokeDashArray=new([3,2.5]),RadiusX=12,RadiusY=12,IsHitTestVisible=false},tile}};
    }

    private static Button CaptureTile(string name,UIElement content,Action press)
    {
        var tile=UI.CaptionButton(name,press);
        tile.Content=content;tile.MinHeight=62;tile.MinWidth=0;tile.Margin=new(4);tile.Padding=new(11,9,10,9);tile.Tag=new CornerRadius(12);tile.Cursor=Cursors.Hand;
        AutomationProperties.SetName(tile,Localization.Text(name));MayFinderAppearance.Preserve(tile);
        return tile;
    }

    private ComboBox MicrophoneChoice(Settings s)
    {
        var devices=new List<(string Id,string Label)>{("",Localization.Text("As in Windows¦capture"))};
        if(!app.DiagnosticMode)
            try{devices.AddRange(MayBiTools.RecordingAudioEndpoints(true));}
            catch(Exception error){app.Store.Log(error);}
        if(s.CaptureMicrophoneEndpoint.Length>0&&devices.All(device=>device.Id!=s.CaptureMicrophoneEndpoint))devices.Add((s.CaptureMicrophoneEndpoint,Localization.Text("Saved device unavailable")));
        var list=new ComboBox{ItemsSource=devices.Select(device=>device.Label).ToArray(),SelectedIndex=Math.Max(0,devices.FindIndex(device=>device.Id==s.CaptureMicrophoneEndpoint)),MinHeight=34,Width=230};
        UI.LocalizedName(list,"Recording microphone");
        list.SelectionChanged+=(_,_)=>{if(list.SelectedIndex<0)return;s.CaptureMicrophoneEndpoint=devices[list.SelectedIndex].Id;Save();};
        return list;
    }

    // The microphone is opened only by the button and closes by itself: Windows shows its own sign while it is in use.
    private StackPanel MicrophoneCheck()
    {
        const int count=16;
        var bars=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Height=22,Margin=new(0,0,12,0)};
        double[] shape=[6,9,13,9,15,19,15,18,14,12,16,9,12,7,6,8];
        for(int i=0;i<count;i++)bars.Children.Add(new Border{Width=4,Height=shape[i],CornerRadius=new(2),Margin=new(0,0,3.5,0),VerticalAlignment=VerticalAlignment.Center,Background=SettingsTheme.Line});
        UI.LocalizedName(bars,"Microphone level");
        var stop=new DispatcherTimer{Interval=TimeSpan.FromSeconds(12)};
        IDisposable? listening=null;Button button=null!;
        void Level(double value)
        {
            int lit=(int)Math.Ceiling(Math.Sqrt(value)*count);
            for(int i=0;i<count;i++)((Border)bars.Children[i]).Background=i<lit?UI.Brush(i>=count-2?"#E6B45A":"#4FD873"):SettingsTheme.Line;
        }
        void End(){stop.Stop();listening?.Dispose();listening=null;Level(0);button.Content=Localization.Text("Check¦button");}
        button=StartPill("Check the microphone","Check¦button",()=>
        {
            if(listening!=null){End();return;}
            try{listening=app.Tools?.ListenMicrophone(value=>{if(listening!=null)Level(value);});}
            catch(Exception error){app.Store.Log(error);}
            if(listening==null){Accessibility.Announce(status,Localization.Text("The microphone is busy or not available."));return;}
            button.Content=Localization.Text("Stop¦button");stop.Start();
        });
        stop.Tick+=(_,_)=>End();
        bars.Unloaded+=(_,_)=>End();
        return new StackPanel{Orientation=Orientation.Horizontal,Children={bars,button}};
    }

    // ---- Preview

    private void ShowCaptureStage()
    {
        if(current!="CaptureTools")return;
        captureStage??=new(app.Assistant.Options.Enabled,app.Assistant.Options.IslandCharacter);
        captureStage.Scene.Height=CardSceneHeight;
        captureStage.Show(Draft);
        PublishEffectsScene(captureStage.Scene,"Screen and text");
    }

    // The desktop while a recording runs: the island, its recording capsule, and a frame around what gets into the video.
    private sealed class CaptureStage
    {
        private readonly bool assistant,character;
        private readonly Canvas desk=new();
        private readonly TextBlock facts=UI.Text("",12.5,UI.Brush("#B9BDC7"));
        private Settings shown=new();
        internal CardScene Scene {get;}

        internal CaptureStage(bool assistant,bool character)
        {
            this.assistant=assistant;this.character=character;
            var name=UI.Caption("Recording¦capture",12.5,Brushes.White);name.FontWeight=FontWeights.SemiBold;name.Margin=new(0,0,8,0);
            foreach(var words in new[]{name,facts}){words.TextWrapping=TextWrapping.NoWrap;words.VerticalAlignment=VerticalAlignment.Center;MayFinderAppearance.Preserve(words);}
            var chip=new Border{CornerRadius=new(11),Padding=new(11,6,12,7),Margin=new(14,14,0,0),Background=UI.Brush("#D815181D"),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false,
                Child=new StackPanel{Orientation=Orientation.Horizontal,Children={new Ellipse{Width=7,Height=7,Fill=UI.Brush("#F0524B"),Margin=new(0,1,8,0),VerticalAlignment=VerticalAlignment.Center},name,facts}}};
            Scene=new CardScene(desk,chip){Background=Brushes.Transparent,OwnCaption=true};
            AutomationProperties.SetAutomationId(Scene,"settings-capture-preview");
            Scene.Stage.SizeChanged+=(_,args)=>{if(args.WidthChanged)Draw();};
        }

        internal void Show(Settings s){shown=s;Draw();}

        private void Draw()
        {
            double width=Scene.Stage.ActualWidth,height=CardScene.DesignHeight;if(width<100)return;
            bool gif=shown.CaptureFormat=="Gif";
            facts.Text=(gif?"GIF · ":"")+CaptureSummary(CapturePresets.Height(shown),gif?shown.CaptureGifFps:shown.CaptureRecordingFps,!gif&&shown.CaptureRecordingMicrophone);
            desk.Children.Clear();
            // The island carries the recording bar itself, as the real one does while the screen is recorded.
            var bar=RecordingBar.Preview(new("00:42",false,gif?MayBiTools.GifQuality(shown.CaptureGifFps):FormattableString.Invariant($"{(CapturePresets.Height(shown) is >0 and var lines?lines:System.Windows.Forms.Screen.PrimaryScreen?.Bounds.Height??1080)}p · {CapturePresets.Rate(shown.CaptureRecordingFps)}"),shown.CaptureRecordingSystemAudio,shown.CaptureRecordingMicrophone));
            double barWidth=bar.Need()+26;
            var island=new Border{Child=bar,Width=barWidth,Padding=new(14,7,10,8),CornerRadius=new(0,0,20,20),Background=UI.Brush("#F20B0C10"),IsHitTestVisible=false};
            MayFinderAppearance.Preserve(island);
            double left=(width-barWidth)/2;
            Rect area;
            if(shown.CaptureSourceKind=="Display")area=new(7,7,width-14,height-14);
            else
            {
                area=new((width-430)/2,74,430,146);
                if(shown.CaptureSourceKind=="Window")
                {
                    var window=EffectsStage.ProgramWindow();window.Width=area.Width-12;window.Height=area.Height-12;window.Margin=new(0);
                    Put(desk,window,area.X+6,area.Y+6);
                }
            }
            // What stays outside the frame is not recorded.
            if(shown.CaptureSourceKind!="Display"&&!Accessibility.HighContrast)
                desk.Children.Insert(0,new System.Windows.Shapes.Path{Fill=UI.Brush("#52000000"),IsHitTestVisible=false,Data=new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(new(0,0,width,height)),new RectangleGeometry(area,12,12))});
            Put(desk,CardScene.Dashed(area.Width,area.Height,shown.CaptureSourceKind=="Display"?18:12),area.X,area.Y);
            ((Shape)desk.Children[^1]).Fill=Brushes.Transparent;((Shape)desk.Children[^1]).StrokeThickness=1.6;
            Put(desk,island,left,0);
            if(!shown.CaptureRecordingPointer)return;
            double x=area.X+area.Width*.62,y=area.Y+area.Height*.56;
            Put(desk,new Ellipse{Width=30,Height=30,Fill=UI.Brush("#5CF3A07A"),Stroke=UI.Brush("#F3A07A"),StrokeThickness=1.5,IsHitTestVisible=false},x-15,y-15);
            Put(desk,new Image{Source=CursorArt.Render("Arrow",CursorArt.ShapeFor("Classic"),CursorArt.PaletteFor("Glass"),64,true,Colors.White),Width=22,Height=22,IsHitTestVisible=false},x-2,y-1);
        }
    }
}
