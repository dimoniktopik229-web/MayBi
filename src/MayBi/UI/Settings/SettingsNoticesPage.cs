using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using NAudio.Wave;

namespace MayBi;

// The page "Notifications" of mockup v3-28 (mk31-28-notify): the look of an alert, the place of every kind,
// other programs, and quiet hours. Every picture is the alert MayBi itself shows, on the island or as a card.
public sealed partial class SettingsWindow
{
    private static readonly (string Label,string[] Sections)[] NoticeTabs=
    [
        ("Look¦notices",["Notification presentation"]),
        ("What and where¦notices",["Notifications","Completion sound","Progress on the island"]),
        ("Programs¦notices",["Other apps"]),
        ("Quiet hours",["Quiet hours and snooze"])
    ];
    private int noticeTab;
    private Action<int>? selectNoticeTab;
    private NoticeStage? noticeStage;
    // The picture and the choice of a kind follow the rare switch of the same kind, and the other way round.
    private readonly List<Action> noticePlacesShown=[];
    private bool syncingNoticePlaces;

    private void NoticesPage()
    {
        noticeStage=null;noticePlacesShown.Clear();
        var strip=new SettingsTabStrip();
        var views=new[]{NoticeLookTab(),NoticePlacesTab(),NoticeProgramsTab(),NoticeQuietTab()};
        for(int i=0;i<views.Length;i++)
        {
            int tab=i;
            strip.Add(NoticeTabs[i].Label,"notice-tab:"+i,()=>selectNoticeTab?.Invoke(tab));
            page.Children.Add(views[i]);
        }
        pageTabsHost.Content=strip;
        selectNoticeTab=selected=>
        {
            noticeTab=selected;
            for(int i=0;i<views.Length;i++)views[i].Visibility=i==selected?Visibility.Visible:Visibility.Collapsed;
            strip.Select(selected);
            ShowNoticeStage();
        };
        selectNoticeTab(noticeTab);
        page.Children.Add(CompactReset(()=>ResetPreferences(current),"category-reset"));
    }

    // Search opens the tab that holds what was found.
    private void RevealNoticeTab(string section)
    {
        int tab=Array.FindIndex(NoticeTabs,item=>item.Sections.Contains(section));
        if(tab>=0)selectNoticeTab?.Invoke(tab);
    }

    private static TextBlock NoticeNote()
    {
        var text=UI.Text("",12,SettingsTheme.Quiet);
        text.TextWrapping=TextWrapping.Wrap;text.Margin=new(RowTextInset+2,0,0,8);text.Visibility=Visibility.Collapsed;
        Accessibility.Live(text);
        return text;
    }
    private static void Tell(TextBlock note,string text)
    {
        note.Visibility=text.Length>0?Visibility.Visible:Visibility.Collapsed;
        Accessibility.Announce(note,text);
    }

    // ---- Look

    private StackPanel NoticeLookTab()
    {
        var s=Draft;
        // Pointing at a tile plays it on the large picture without choosing it.
        void Try(Button tile,Action<Settings> change)
        {
            tile.MouseEnter+=(_,_)=>{var tried=PreferenceReset.CloneOf(Draft);change(tried);noticeStage?.Show(tried,"message",true,true);};
            tile.MouseLeave+=(_,_)=>ShowNoticeStage();
        }
        UniformGrid Tiles(string identity,string prefix,(string Title,string Note,string Id)[] options,Func<string> chosen,Action<Settings,string> choose,Func<string,FrameworkElement> picture)
        {
            var grid=StageTiles(identity,options.Select(option=>(option.Title,(string?)option.Note,picture(option.Id),
                (Func<bool>)(()=>chosen()==option.Id),(Action)(()=>{choose(s,option.Id);noticeStage?.Show(s,"message",true,true);}))).ToArray());
            for(int i=0;i<options.Length;i++)
            {
                string id=options[i].Id;var tile=(Button)grid.Children[i];
                AutomationProperties.SetAutomationId(tile,prefix+id);
                Try(tile,tried=>choose(tried,id));
            }
            return grid;
        }
        Border Picture(double height,double share,Action<Settings> change,int waiting=0,Action<Grid>? moment=null)=>MusicPicture(height,share,()=>
        {
            var sample=PreferenceReset.CloneOf(s);sample.ExternalNotificationText=true;change(sample);
            var made=NoticeOnIsland(sample,"message",waiting,false);
            if(moment!=null){made.Island.RenderTransformOrigin=new(.5,0);moment(made.Island);}
            return (made.Island,made.Size);
        });

        var looks=Tiles("Notification look",("notice-look:"),
            [("With the program's color¦notices","Soft light from below¦notices",NoticeLook.Glow),("Calm¦notices","Dark, without light¦notices",NoticeLook.Calm),("One line¦notices","Buttons when pointed at¦notices",NoticeLook.Line)],
            ()=>s.NoticeLook,(to,id)=>to.NoticeLook=id,id=>Picture(116,.94,sample=>sample.NoticeLook=id));
        var several=Tiles("Several notifications at once","notice-queue:",
            [("As a stack¦notices","One on top, the others under it¦notices","Stack"),("One by one¦notices","The next one waits until this one leaves¦notices","Queue")],
            ()=>s.NoticeQueue,(to,id)=>to.NoticeQueue=id,id=>Picture(116,.62,sample=>sample.NoticeQueue=id,id=="Stack"?2:0));
        var motions=Tiles("Notification animation","notice-motion:",
            [("Slides out¦notices","From top to bottom¦notices","Lift"),("Appears¦notices","In its place¦notices","Fade"),("Grows¦notices","From the island to full size¦notices","Soft scale")],
            ()=>s.NotificationAnimation,(to,id)=>to.NotificationAnimation=id,id=>Picture(116,.94,sample=>sample.NotificationAnimation=id,0,island=>
            {
                // A still from the middle of the movement.
                if(id=="Lift")island.RenderTransform=new TranslateTransform(0,-NoticeCard.Body*.13);
                else if(id=="Fade")island.Opacity=.5;
                else island.RenderTransform=new ScaleTransform(.8,.8);
            }));
        return new StackPanel{Children={TaggedCard("Notification presentation",new Border{Child=new StackPanel{Children=
        {
            PageCard("Look¦notices",CardBlock("What a notification looks like¦notices","The same on the island and as a card.¦notices",looks)),
            PageCard("If several came¦notices",CardBlock("Several at once¦notices","",several)),
            PageCard("How they appear¦notices",
                CardBlock("Movement¦notices","Point at one and the example plays on the picture.¦notices",motions),
                CardRow("How long it stays¦notices","While the mouse is over a notification, it does not leave.¦notices",
                    TrackNumber("Notification display time",nameof(Settings.NotificationSeconds),s.NotificationSeconds,4,30,new Settings().NotificationSeconds,"s¦lyrics",value=>s.NotificationSeconds=value)),
                CardRow("List of notifications¦notices","Everything that came and went.¦notices",StartPill("Open notification center","Open",app.OpenNotifications))),
            RareSettings("Rare notification look settings","1 rare setting: a trial on the real island¦notices",
                PageCard(null,CardRow("Trial notification¦notices","It comes to the real island with the settings already applied.¦notices",StartPill("Send test notification","Send¦notices",SendSettingsTestNotification))))
        }}})}};
    }

    private void SendSettingsTestNotification()
    {
        if(!app.DiagnosticMode){app.SendTestNotification();return;}
        app.Notifications.Post(app.Settings,new("test",Localization.Text("Test notification"),
            Localization.Text("This is how alerts appear on your dock. Click it, or let it fold away on its own."),null,"MayBi"),
            false,_=>{},DateTimeOffset.UtcNow);
    }

    // ---- What and where

    // Where a kind goes; a kind that is switched off altogether goes nowhere.
    internal static string NoticePlaceOf(Settings s,string kind)
    {
        bool on=kind switch
        {
            "message"=>s.ExternalNotificationPopup,"timer"=>s.NotifyTimer,"focus"=>s.NotifyFocus,"event"=>s.NotifyEvents,"download"=>s.NotifyDownloads,
            "update"=>s.NotifyUpdates,"error"=>s.NotifyFailures,"rain"=>s.WeatherRainWarning,"disk"=>s.SmartDiskWarnings,"memory"=>s.SmartRamWarnings,"hung"=>s.SmartHungWarnings,_=>true
        };
        return on?s.NoticePlaces.GetValueOrDefault(kind,NoticeLook.Island):NoticeLook.Nowhere;
    }
    internal static void PlaceNotice(Settings s,string kind,string place)
    {
        bool shown=place!=NoticeLook.Nowhere;
        // A warning that is shown nowhere is not watched for; the other kinds still reach the list.
        if(kind is "message" or "disk" or "memory" or "hung")SwitchNotice(s,kind,shown);
        else if(shown)SwitchNotice(s,kind,true);
        s.NoticePlaces.Remove(kind);
        if(place==NoticeLook.Card||!shown&&kind is not ("message" or "disk" or "memory" or "hung"))s.NoticePlaces[kind]=place;
    }
    private static void SwitchNotice(Settings s,string kind,bool on)
    {
        switch(kind)
        {
            case "message":s.ExternalNotificationPopup=on;break;
            case "timer":s.NotifyTimer=on;break;
            case "focus":s.NotifyFocus=on;break;
            case "event":s.NotifyEvents=on;break;
            case "download":s.NotifyDownloads=on;break;
            case "update":s.NotifyUpdates=on;break;
            case "error":s.NotifyFailures=on;break;
            case "rain":s.WeatherRainWarning=on;break;
            case "disk":s.SmartDiskWarnings=on;break;
            case "memory":s.SmartRamWarnings=on;break;
            case "hung":s.SmartHungWarnings=on;break;
        }
    }
    private void ShowNoticePlaces()
    {
        syncingNoticePlaces=true;
        try{foreach(var show in noticePlacesShown)show();}finally{syncingNoticePlaces=false;}
    }

    // A warning keeps its example even when it is switched off, so it can be judged before turning it on.
    // The rain alert does the same while it is off: it is off until a city is chosen, and its tile would otherwise be empty.
    private static bool Warning(string kind)=>kind is "disk" or "memory" or "hung";
    private static bool Off(Settings s,string kind)=>Warning(kind)||kind=="rain"&&!s.WeatherRainWarning;

    // A kind of alert: its picture in the chosen place, its name and the choice of the place.
    private Border NoticePlaceTile(string kind,string title,bool narrow)
    {
        var s=Draft;
        string[] places=[NoticeLook.Island,NoticeLook.Card,NoticeLook.Nowhere];
        var frame=new Border{Height=116};
        string? drawn=null;
        void Draw()
        {
            string place=NoticePlaceOf(s,kind);bool off=place==NoticeLook.Nowhere&&Off(s,kind);if(place+off==drawn)return;drawn=place+off;
            // "Nowhere" keeps its example too, faded under a small note, so every tile shows what it is about (owner, 26.12).
            bool nowhere=place==NoticeLook.Nowhere;
            var picture=MusicPicture(116,narrow?.94:.82,()=>{var sample=PreferenceReset.CloneOf(s);sample.ExternalNotificationText=true;var made=NoticeInPlace(sample,kind,nowhere?NoticeLook.Island:place,0);return (made.Island,made.Size);});
            if(!nowhere){frame.Child=picture;return;}
            picture.Opacity=.42;
            var note=CardScene.Chip(Localization.Text(off?"Off, it does not arrive¦notices":"Only in the list of notifications¦notices"));
            note.HorizontalAlignment=HorizontalAlignment.Center;note.VerticalAlignment=VerticalAlignment.Bottom;note.Margin=new(0,0,0,10);note.LayoutTransform=new ScaleTransform(.85,.85);
            frame.Child=new Grid{Children={picture,note}};
        }
        Draw();
        var name=UI.Text(Localization.Text(title),13,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;name.VerticalAlignment=VerticalAlignment.Center;
        var choice=StartChoice(title,["Island¦place","Card¦place","Nowhere¦place"],Array.IndexOf(places,NoticePlaceOf(s,kind)),index=>
        {
            if(syncingNoticePlaces)return;
            PlaceNotice(s,kind,places[index]);ShowNoticePlaces();noticeStage?.Show(s,kind,true,false);
        });
        AutomationProperties.SetAutomationId(choice,"notice-place:"+kind);
        noticePlacesShown.Add(()=>{choice.SelectedIndex=Array.IndexOf(places,NoticePlaceOf(s,kind));Draw();});
        FrameworkElement foot;
        if(narrow){ShowSegments(choice);choice.Margin=new(0,10,0,0);choice.HorizontalAlignment=HorizontalAlignment.Left;foot=new StackPanel{Children={name,choice}};}
        else foot=RowLayout(name,choice,inset:0,title:128);
        foot.Margin=new(narrow?14:12,10,narrow?14:6,12);
        var tile=new Border{CornerRadius=new(18),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=SettingsTheme.CardRaised,Padding=new(2),Margin=new(0,0,10,10),
            Child=new StackPanel{Children={frame,foot}}};
        MayFinderAppearance.Preserve(tile);
        AutomationProperties.SetAutomationId(tile,"notice-kind:"+kind);
        tile.MouseEnter+=(_,_)=>noticeStage?.Show(s,kind,true,false);
        return tile;
    }

    private StackPanel NoticePlacesTab()
    {
        var s=Draft;
        (string Kind,string Title)[] kinds=
        [
            ("message","Message¦notices"),("timer","Timer finished¦notices"),("focus","Focus finished¦notices"),("event","Event soon¦notices"),
            ("download","Download ready¦notices"),("update","MayBi update¦notices"),("error","Error¦notices"),("rain","Rain soon¦notices")
        ];
        var grid=new UniformGrid{Columns=2};
        foreach(var (kind,title) in kinds)grid.Children.Add(NoticePlaceTile(kind,title,false));
        grid.SizeChanged+=(_,_)=>grid.Columns=grid.ActualWidth<620*Accessibility.TextScale?1:2;

        // ---- Sound
        var path=NoticeNote();var feedback=NoticeNote();
        string[] sounds=["Chime","Bell","Custom","Off"];
        ComboBox sound=null!;Border own=null!;
        void ShowOwn()
        {
            own.Visibility=s.CountdownSound=="Custom"?Visibility.Visible:Visibility.Collapsed;
            Tell(path,s.CountdownSound!="Custom"?"":s.CountdownSoundFile.Length==0?Localization.Text("No custom sound chosen"):Path.GetFileName(s.CountdownSoundFile));
        }
        void ChooseWav()
        {
            string filename;
            if(app.DiagnosticMode)filename=@"C:\MayBi demo\Completion.wav";
            else
            {
                var dialog=new OpenFileDialog
                {
                    Title=Localization.Text("Choose a completion sound (up to 15 seconds)"),
                    Filter=Localization.Text("Wave audio files (*.wav)")+"|*.wav",
                    CheckFileExists=true
                };
                if(dialog.ShowDialog(this)!=true)return;
                filename=dialog.FileName;
                try
                {
                    var file=new FileInfo(filename);
                    if(!file.Extension.Equals(".wav",StringComparison.OrdinalIgnoreCase)||file.Length>=10*1024*1024){Tell(path,Localization.Text("Choose a WAV file under 10 MB."));return;}
                    using var reader=new WaveFileReader(filename);
                    if(reader.TotalTime.TotalSeconds>15){Tell(path,Localization.Text("Choose a sound no longer than 15 seconds."));return;}
                }
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or FormatException)
                {
                    app.Store.Log(ex);Tell(path,Localization.Text("The WAV file could not be read."));return;
                }
            }
            s.CountdownSoundFile=filename;ShowOwn();Save();
        }
        void Listen()
        {
            if(s.CountdownSound=="Off"||s.CountdownSoundVolume<=0){Tell(feedback,Localization.Text("The completion sound is muted."));return;}
            if(app.DiagnosticMode){Tell(feedback,Localization.Text("Sample sound selected."));return;}
            app.CountdownAudio.Play(s);
            Tell(feedback,app.CountdownAudio.LastError is string error?Localization.Text(error):Localization.Text("Played through the current Windows output."));
        }
        sound=StartChoice("Completion tone",["Chime¦notices","Bell¦notices","Own¦notices","No sound¦notices"],Array.IndexOf(sounds,s.CountdownSound),index=>{s.CountdownSound=sounds[index];ShowOwn();});
        own=CardRow("Own sound¦notices","A WAV file up to 15 seconds and 10 MB.¦notices",StartPill("Custom WAV file","Choose¦lyrics",ChooseWav));
        ShowOwn();

        // ---- Rare
        string[] deliveries=["Both","Notch","Windows","Off"];
        CheckBox corner=null!;
        var delivery=StartChoice("Notification delivery",["Island and Windows","Island only","Windows only","No notification pop-ups"],Array.IndexOf(deliveries,s.NotificationDelivery),index=>{if(syncingNoticePlaces)return;s.NotificationDelivery=deliveries[index];ShowNoticePlaces();});
        noticePlacesShown.Add(()=>delivery.SelectedIndex=Array.IndexOf(deliveries,s.NotificationDelivery));
        Border Kept(string kind,string row,string identity,Func<bool> read)
        {
            corner=GestureSwitch(identity,read(),on=>{if(syncingNoticePlaces)return;SwitchNotice(s,kind,on);ShowNoticePlaces();});
            var toggle=corner;noticePlacesShown.Add(()=>toggle.IsChecked=read());
            return CardRow(row,"",toggle);
        }
        return new StackPanel{Children=
        {
            TaggedCard("Notifications",PageCard("To each its place¦notices",CardBlock("Where to show¦notices","Nowhere: it stays in the list only.¦notices",grid))),
            TaggedCard("Completion sound",PageCard("Sound of the timer and focus¦notices",
                CardRow("Sound¦notices","",sound),own,path,
                CardRow("Loudness¦notices","",TrackNumber("Completion volume",nameof(Settings.CountdownSoundVolume),Math.Round(s.CountdownSoundVolume*100),0,100,Math.Round(new Settings().CountdownSoundVolume*100),"%",value=>s.CountdownSoundVolume=value/100)),
                CardRow("Check it¦notices","",StartPill("Listen to completion sound","Listen",Listen)),feedback)),
            RareSettings("Rare notification delivery settings","10 rare settings: what reaches the list at all, progress on the island¦notices",
                TaggedCard("Notifications",PageCard("What MayBi tells about¦notices",
                    CardRow("Pop-ups of MayBi¦notices","This is above the choice of places.¦notices",delivery),
                    Kept("timer","Timer¦notices","Timer finished",()=>s.NotifyTimer),
                    Kept("focus","Focus¦notices","Focus finished",()=>s.NotifyFocus),
                    Kept("event","Calendar events¦notices","Calendar events¦notices",()=>s.NotifyEvents),
                    Kept("download","Downloads¦notices","Downloads ready",()=>s.NotifyDownloads),
                    Kept("update","New versions of MayBi¦notices","Update available",()=>s.NotifyUpdates),
                    Kept("error","Errors¦notices","Important app failures",()=>s.NotifyFailures))),
                TaggedCard("Progress on the island",PageCard("Progress on the island",
                    CardRow("Steam downloads and updates","Reads Steam's own download state. No Steam account access is needed.",GestureSwitch("Steam downloads and updates",s.ProgressSteam,on=>s.ProgressSteam=on)),
                    CardRow("Browser downloads","Unfinished files in the downloads folder from Chrome, Edge, Firefox and Opera.",GestureSwitch("Browser downloads",s.ProgressBrowser,on=>s.ProgressBrowser=on)),
                    CardRow("Copying and moving in Explorer","Reads the Windows copy window: progress, speed and time left.",GestureSwitch("Copying and moving in Explorer",s.ProgressCopy,on=>s.ProgressCopy=on)))))
        }};
    }

    // ---- Programs

    private StackPanel NoticeProgramsTab()
    {
        var s=Draft;var watcher=app.ExternalNotifications;
        var access=UI.Text("",12,SettingsTheme.Quiet);access.TextWrapping=TextWrapping.Wrap;access.Margin=new(0,3,0,0);Accessibility.Live(access);
        var rows=new StackPanel();
        string[] fromWindows=[];string[]? shown=null;bool reading=false;

        string State()
        {
            if(app.DiagnosticMode)return s.ExternalNotifications?"Allowed.¦notices":"Asked for when you switch it on.¦notices";
            if(s.ExternalNotifications!=app.Settings.ExternalNotifications)return s.ExternalNotifications?"Reading will start after you apply the changes.":"Reading will stop after you apply the changes.";
            if(!s.ExternalNotifications)return "Asked for when you switch it on.¦notices";
            return watcher?.Status switch
            {
                "On"=>"Allowed.¦notices",
                "Blocked by Windows"=>"Windows is blocking access. Allow notification access in Windows settings.",
                "Unavailable"=>"Windows notifications could not be read. Try turning this off and on.",
                _=>"Starting…"
            };
        }
        void ShowState()=>Accessibility.Announce(access,Localization.Text(State()));

        const string off="Off";
        string[] rules=["",NoticeLook.Island,NoticeLook.Card,NoticeLook.List,off];
        string Rule(string name)=>!ExternalNotificationPolicy.Allowed(s,name)?off:NoticeLook.AppPlace(s,name)??"";
        void SetRule(string name,string rule)
        {
            s.ExternalNotificationMuted.RemoveAll(item=>string.Equals(item,name,StringComparison.OrdinalIgnoreCase));
            foreach(string key in s.ExternalNotificationPlaces.Keys.Where(key=>string.Equals(key,name,StringComparison.OrdinalIgnoreCase)).ToArray())s.ExternalNotificationPlaces.Remove(key);
            if(rule==off)s.ExternalNotificationMuted.Add(name);else if(rule.Length>0)s.ExternalNotificationPlaces[name]=rule;
        }
        void ShowRows()
        {
            var history=app.Notifications.History.Where(entry=>entry.Notice.Kind=="external"&&!string.IsNullOrEmpty(entry.Notice.Source)).ToArray();
            string[] names=app.DiagnosticMode?["Sample team chat","Sample mail","Sample calendar"]
                :fromWindows.Concat(s.ExternalNotificationMuted).Concat(s.ExternalNotificationPlaces.Keys).Concat(history.Select(entry=>entry.Notice.Source!))
                    .Where(name=>name.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(name=>name,StringComparer.CurrentCultureIgnoreCase).ToArray();
            int Today(string name)=>app.DiagnosticMode?name switch{"Sample team chat"=>12,"Sample mail"=>5,_=>2}
                :history.Where(entry=>string.Equals(entry.Notice.Source,name,StringComparison.OrdinalIgnoreCase)&&entry.At.LocalDateTime.Date==DateTime.Today).Sum(entry=>entry.RepeatCount);
            string[] state=names.Select(name=>name+"\n"+Today(name)).ToArray();
            if(shown!=null&&state.SequenceEqual(shown,StringComparer.Ordinal))return;
            shown=state;rows.Children.Clear();
            if(names.Length==0)
            {
                var empty=UI.Caption("Programs appear here after they show a Windows notification.¦notices",12,SettingsTheme.Quiet);empty.Margin=new(2,2,0,6);
                rows.Children.Add(empty);return;
            }
            foreach(string name in names)
            {
                string caption=app.DiagnosticMode?Localization.Text(name switch{"Sample mail"=>"Mail","Sample team chat"=>"Team chat",_=>"Calendar"}):name;
                var face=NoticeAvatar.Create(new("external",caption,"",null,caption,history.FirstOrDefault(entry=>string.Equals(entry.Notice.Source,name,StringComparison.OrdinalIgnoreCase))?.Notice.AppId),30);
                face.Margin=new(0,0,12,0);face.VerticalAlignment=VerticalAlignment.Center;
                var title=UI.Text(caption,13,SettingsTheme.Bone);title.FontWeight=FontWeights.SemiBold;title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;
                int count=Today(name);
                var today=UI.Text(count>0?Localization.Format("{0} today¦notices",count):Localization.Text("Nothing today¦notices"),12,SettingsTheme.Quiet);today.Margin=new(0,2,0,0);
                var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={title,today}};
                DockPanel.SetDock(face,Dock.Left);
                var heading=new DockPanel{Children={face,words},Opacity=Rule(name)==off?.5:1};
                var choice=StartChoice(name,["Like all¦place","Island¦place","Card¦place","List¦place","Switch off¦place"],Array.IndexOf(rules,Rule(name)),index=>
                {
                    SetRule(name,rules[index]);heading.Opacity=rules[index]==off?.5:1;
                });
                AutomationProperties.SetName(choice,caption);AutomationProperties.SetAutomationId(choice,"notification-app:"+name);
                var row=new Border{CornerRadius=new(10),BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=SettingsTheme.CardRaised,Padding=new(14,7,10,7),Margin=new(0,0,0,8),MinHeight=50,
                    Child=RowLayout(heading,choice,inset:42,pills:true)};
                MayFinderAppearance.Preserve(row);
                rows.Children.Add(row);
            }
        }
        async void WatcherChanged()
        {
            ShowState();
            if(app.DiagnosticMode||watcher?.Status!="On"||reading)return;
            reading=true;
            try
            {
                var names=await ExternalNotificationWatcher.CurrentAppsAsync();
                if(access.IsLoaded&&watcher.Status=="On")fromWindows=names;
            }
            catch(Exception ex){app.Store.Log(ex);}
            finally{reading=false;if(access.IsLoaded)ShowRows();}
        }
        access.Loaded+=(_,_)=>
        {
            if(watcher!=null)watcher.StatusChanged+=WatcherChanged;
            app.Notifications.Changed+=ShowRows;WatcherChanged();ShowRows();
        };
        access.Unloaded+=(_,_)=>
        {
            if(watcher!=null)watcher.StatusChanged-=WatcherChanged;
            app.Notifications.Changed-=ShowRows;
        };
        ShowState();ShowRows();

        void OpenAccess()
        {
            if(app.DiagnosticMode){Accessibility.Announce(access,Localization.Text("Windows notification access uses a sample in this session."));return;}
            try{ShortcutService.Open(new(){Target="ms-settings:privacy-notifications"});}
            catch(Exception ex){app.Store.Log(ex);Accessibility.Announce(access,Localization.Text("Could not open Windows notification access."));}
        }
        var accessHeading=RowHeading(RowBadge("Access in Windows¦notices"),RowTitle("Access in Windows¦notices"),"");
        ((StackPanel)accessHeading.Children[1]).Children.Add(access);

        var enabled=GestureSwitch("Notifications from other apps",s.ExternalNotifications,on=>{s.ExternalNotifications=on;ShowState();});
        var merge=StartChoice("Merge identical external alerts",["No¦merge","Within 5 minutes¦merge","Within 15 minutes¦merge"],ExternalRepeatPolicy.Minutes(s.ExternalNotificationMergeMinutes) switch{5=>1,15=>2,_=>0},index=>s.ExternalNotificationMergeMinutes=new[]{0,5,15}[index]);
        var text=GestureSwitch("Message text in the banner",s.ExternalNotificationText,on=>{s.ExternalNotificationText=on;ShowNoticeStage();});
        // MayBi's own alerts can also stand in the corner of Windows; those of other programs always do.
        CheckBox corner=null!;
        corner=GestureSwitch("Keep the Windows notification too¦notices",s.NotificationDelivery=="Both",on=>{if(syncingNoticePlaces)return;s.NotificationDelivery=on?"Both":"Notch";ShowNoticePlaces();});
        noticePlacesShown.Add(()=>corner.IsChecked=s.NotificationDelivery=="Both");
        var textRow=CardRow("Show the text of the message¦notices","If off, only the name of the program is seen.¦notices",text);
        var places=CardBlock("Every program has its place¦notices","List: it waits silently. Switch off: MayBi does not take it.¦notices",rows);
        var mergeRow=CardRow("Merge the same ones¦notices","",merge);
        void Follow()
        {
            foreach(var row in new FrameworkElement[]{textRow,places,mergeRow})
                Depend(row,s.ExternalNotifications,"Notifications of other programs in MayBi¦notices","Notifications","Other apps","Notifications from other apps");
        }
        enabled.Checked+=(_,_)=>Follow();enabled.Unchecked+=(_,_)=>Follow();
        Follow();
        return new StackPanel{Children={TaggedCard("Other apps",new Border{Child=new StackPanel{Children=
        {
            PageCard("Other programs¦notices",
                CardRow("Notifications of other programs in MayBi¦notices","",enabled),
                CardRow(RowLayout(accessHeading,StartPill("Windows notification access","Check¦notices",OpenAccess))),
                textRow,
                CardRow("Keep the Windows notification too¦notices","Alerts of MayBi also come to the corner of the screen.¦notices",corner)),
            PageCard("Rules¦notices",places,mergeRow)
        }}})}};
    }

    // ---- Quiet hours

    private StackPanel NoticeQuietTab()
    {
        var s=Draft;
        var hours=RowTitle("");
        void Hours()=>hours.Text=Localization.Format("From {0} to {1}¦quiet",QuietHour(s.QuietStart),QuietHour(s.QuietEnd));
        Hours();
        var band=new QuietBand(s.QuietStart,s.QuietEnd);
        band.Changed+=()=>{s.QuietStart=band.Start;s.QuietEnd=band.End;Hours();Save();ShowNoticeStage();};
        band.Margin=new(RowTextInset,12,0,2);
        var time=CardRow(new StackPanel{Children={RowHeading(RowBadge("Quiet hours time¦notices"),hours,"Drag the edges of the band.¦notices"),band}});
        void Dress()=>Depend(time,s.QuietHours,"Quiet hours","Notifications","Quiet hours and snooze","Scheduled quiet hours");
        Dress();
        var quiet=GestureSwitch("Scheduled quiet hours",s.QuietHours,on=>{s.QuietHours=on;Dress();ShowNoticeStage();});
        var others=StartChoice("External alerts during quiet hours",["Stay silent¦quiet","Are shown¦quiet"],s.ExternalNotificationQuietHours?1:0,index=>s.ExternalNotificationQuietHours=index==1);

        // ---- Pause
        int[] minutes=[0,15,30,60];
        var state=NoticeNote();bool syncing=false;
        var expiry=new DispatcherTimer(DispatcherPriority.Background);
        ComboBox pause=null!;
        void Follow()
        {
            expiry.Stop();
            var left=s.NotificationsSnoozedUntil.GetValueOrDefault()-DateTimeOffset.UtcNow;bool paused=left>TimeSpan.Zero;
            Tell(state,paused?Localization.Format("Notifications paused until {0}.",s.NotificationsSnoozedUntil.GetValueOrDefault().ToLocalTime().ToString("HH:mm",CultureInfo.InvariantCulture)):"");
            if(!paused&&pause.SelectedIndex!=0){syncing=true;pause.SelectedIndex=0;syncing=false;}
            if(paused&&state.IsLoaded){expiry.Interval=left>TimeSpan.FromHours(1)?TimeSpan.FromHours(1):left;expiry.Start();}
        }
        bool pausedNow=s.NotificationsSnoozedUntil>DateTimeOffset.UtcNow;
        pause=StartChoice("Pause notifications",["Switched off¦pause","15 minutes","30 minutes","1 hour"],pausedNow?-1:0,index=>
        {
            if(syncing)return;
            s.NotificationsSnoozedUntil=index>0?DateTimeOffset.UtcNow.AddMinutes(minutes[index]):null;Follow();
        });
        expiry.Tick+=(_,_)=>Follow();
        state.Loaded+=(_,_)=>Follow();state.Unloaded+=(_,_)=>expiry.Stop();
        return new StackPanel{Children={TaggedCard("Quiet hours and snooze",new Border{Child=new StackPanel{Children=
        {
            PageCard("By schedule¦quiet",
                CardRow("Quiet hours","Notifications gather in the list, without pop-ups and sound.¦quiet",quiet),
                time,
                CardRow("Other programs in quiet hours¦quiet","",others)),
            PageCard("Pause right now¦quiet",CardRow("Do not disturb¦quiet","The timer and focus go on.¦quiet",pause),state)
        }}})}};
    }

    internal static string QuietHour(int hour)=>hour.ToString(CultureInfo.InvariantCulture)+":00";

    // ---- The alert itself

    // One realistic example of every kind, with the buttons this kind really has.
    internal static (InternalNotice Notice,NoticeButton[] Buttons) NoticeSample(string kind)
    {
        static NoticeButton[] Two(string first,string second,bool firstMain=false)=>[new(first,()=>{},firstMain),new(second,()=>{},!firstMain)];
        InternalNotice Own(string type,string title,string detail,string? reason=null)=>new(type,Localization.Text(title),detail,null,"MayBi",Reason:reason);
        return kind switch
        {
            "timer"=>(Own("timer","Time's up",Localization.Format("Timer for {0}",ProgressText.TimeWords(1500)),"timer:"),Two("5 more minutes","Done")),
            "focus"=>(Own("focus","You can rest",Localization.Format("Focus {0}, break {1}¦sample",ProgressText.TimeWords(1500),"5"),"focus:break"),Two("Break","Once more")),
            "event"=>(Own("event",Localization.Format("{0} in {1}",Localization.Text("Meeting¦sample"),ProgressText.TimeWords(900)),Localization.Text("15:33, meeting room¦sample"),"event:sample"),Two("Remind me later","Open")),
            "download"=>(Own("downloads",Localization.Format("{0} is downloaded",Localization.Text("Photos.zip¦sample")),Localization.Format("{0}, folder “{1}”",ProgressText.Bytes(400d*1024*1024),Localization.Text("Downloads¦sample"))),Two("Show in folder","Open")),
            "update"=>(Own("updates","A new MayBi is out",Localization.Format("Version {0}, installs in a minute","2.27"),"update:available"),Two("What's new","Install update")),
            "error"=>(Own("failure","The file did not load¦sample",Localization.Text("The internet went away¦sample")),Two("Hide","See details")),
            "rain"=>(Own("weather","Rain within an hour",Localization.Format("From {0}, take an umbrella","18:00")),[]),
            "disk"=>(Own("smart-warning",Localization.Format("Low space on disk {0}","C:"),Localization.Format("{0} left",ProgressText.Bytes(8d*1024*1024*1024)),"disk:C:\\"),Two("Later","Free up space")),
            "memory"=>(Own("smart-warning","Memory almost full",Localization.Format("{0} takes the most",Localization.Text("the browser¦sample")),"ram"),Two("Later","Take a look")),
            "hung"=>(Own("smart-warning",Localization.Format("“{0}” is not responding",Localization.Text("Notes¦sample")),Localization.Format("For {0} already",ProgressText.TimeWords(15)),"hung:0"),Two("Close","End this app")),
            _=>(new("external",Localization.Text("Anna¦sample"),Localization.Text("Let's meet at 18:00 by the entrance¦sample"),null,"Telegram","Sample.Chat"),Two("Reply","Mark as read",true))
        };
    }

    private static NoticeCard SampleNotice(Settings s,string kind,double side,int waiting,bool open)
    {
        var (notice,buttons)=NoticeSample(kind);
        var card=new NoticeCard(notice,s.NoticeLook,notice.Kind=="external"&&!s.ExternalNotificationText,buttons,side,()=>{});
        card.Waiting(waiting);if(open)card.Unfold(true);
        System.Windows.Documents.TextElement.SetFontFamily(card.Root,IslandMockupStyle.Font);
        card.Root.Width=card.Width+2*side;card.Root.IsHitTestVisible=false;card.Root.VerticalAlignment=VerticalAlignment.Top;
        return card;
    }

    private static Grid NoticeScope(params UIElement[] parts)
    {
        var scope=new Grid{IsHitTestVisible=false};
        IslandControlStyles.Apply(scope);IslandMockupStyle.ApplyColors(scope.Resources,null);
        if(!Accessibility.HighContrast){scope.Resources["ControlText"]=Brushes.White;scope.Resources["SelectionText"]=Brushes.White;}
        foreach(var part in parts)scope.Children.Add(part);
        return scope;
    }

    // The alert is the whole island: its light reaches the edges and the contour of the island cuts it.
    private (Grid Island,Size Size,IslandSurface Surface,Border Card) NoticeOnIsland(Settings source,string kind,int waiting,bool open)
    {
        var s=MusicSettings(source);
        var surface=new IslandSurface{IsHitTestVisible=false,SharedMaterial=true};
        IslandProfilePreview.ApplySurface(surface,s,false,"Top");
        double side=surface.Notch?IslandMockupStyle.Shoulder:0;
        var card=SampleNotice(s,kind,side,waiting,open);
        var stack=new Canvas{IsHitTestVisible=false};MayFinderAppearance.Preserve(stack);
        var island=NoticeScope(stack,surface,card.Root);
        island.Measure(new(double.PositiveInfinity,double.PositiveInfinity));card.Root.Measure(new(card.Root.Width,double.PositiveInfinity));
        var size=new Size(card.Root.Width,Math.Ceiling(card.Root.DesiredSize.Height));
        // The edges of a stack hang below the island, inside its own bounds: outside them layout may cut them off.
        double under=waiting>0?20:0;surface.VerticalAlignment=card.Root.VerticalAlignment=VerticalAlignment.Top;
        void Fit(double height)
        {
            island.Width=surface.Width=size.Width;surface.Height=height;island.Height=height+under;
            surface.BeginUpdate();surface.SurfaceWidth=size.Width;surface.SurfaceHeight=height;surface.EndUpdate();surface.Refresh();
            NoticeStack.Fill(stack,waiting);NoticeStack.Place(stack,size.Width-2*side,height,side);
        }
        surface.ContourChanged+=()=>card.Root.Clip=surface.Contour;
        Fit(size.Height);card.Root.Clip=surface.Contour;
        card.Root.SizeChanged+=(_,e)=>{if(e.HeightChanged&&Math.Abs(e.NewSize.Height-surface.Height)>1)Fit(Math.Ceiling(e.NewSize.Height));};
        return (island,new(size.Width,size.Height+(waiting>0?20:0)),surface,card.Root);
    }

    // A card stands below the island, on the plate of its own window.
    private (Grid Island,Size Size,Border Card) NoticeAsCard(Settings s,string kind,int waiting,bool open)
    {
        const double gap=10;
        var card=SampleNotice(s,kind,0,waiting,open);
        double radius=card.Width<NoticeCard.Body?20:22;
        var plate=NoticeCardWindow.Plate();plate.CornerRadius=new(radius);card.Root.CornerRadius=new(radius-1);plate.Child=card.Root;
        plate.Margin=new(gap,gap,gap,0);plate.VerticalAlignment=VerticalAlignment.Top;plate.Width=card.Width+2;
        var stack=new Canvas{IsHitTestVisible=false,Margin=new(gap,gap,gap,0)};
        var scope=NoticeScope(stack,plate);
        scope.Measure(new(double.PositiveInfinity,double.PositiveInfinity));
        var size=new Size(plate.Width+2*gap,Math.Ceiling(scope.DesiredSize.Height));
        plate.SizeChanged+=(_,_)=>{NoticeStack.Fill(stack,waiting);NoticeStack.Place(stack,plate.ActualWidth,plate.ActualHeight);};
        return (scope,new(size.Width,size.Height+(waiting>0?20:0)),plate);
    }
    private (Grid Island,Size Size) NoticeInPlace(Settings s,string kind,string place,int waiting)
    {
        if(place==NoticeLook.Card){var card=NoticeAsCard(s,kind,waiting,false);return (card.Island,card.Size);}
        var island=NoticeOnIsland(s,kind,waiting,false);return (island.Island,island.Size);
    }

    // The closed island during quiet hours: a moon and the time when they end.
    private (Grid Island,Size Size) QuietIsland(Settings source)=>MusicIsland(MusicSettings(source),new(Math.Clamp(source.Width,230,300),Math.Clamp(source.Height,32,40)),true,surface=>
    {
        var ink=SettingEffectPreview.CapsuleInk(source,true);
        var row=new DockPanel{Margin=new(32,0,28,0),LastChildFill=false};
        void Add(FrameworkElement part,Dock side,Thickness margin){part.Margin=margin;part.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(part,side);row.Children.Add(part);}
        bool quiet=source.QuietHours;
        if(quiet)Add(Icons.Create("sleep",14,ink),Dock.Left,new(0,0,8,0));
        var words=UI.Text(quiet?Localization.Format("Quiet until {0}¦island",QuietHour(source.QuietEnd)):DateTime.Now.ToString("t",Localization.DisplayCulture),12.5,ink);words.FontWeight=FontWeights.Bold;words.TextWrapping=TextWrapping.NoWrap;
        Add(words,Dock.Left,new(0));
        if(app.Assistant.Options.Enabled&&app.Assistant.Options.IslandCharacter)
        {
            double size=IslandPanelPresentation.CharacterSize(surface.Height);
            Add(new AssistantOrb{PreviewSettings=source,Character=source.PetCharacter,PreviewMode=true,Width=size,Height=size,TrackPointerLocally=false,ReduceMotion=true,SparkHeadMagnification=AssistantOrb.IslandHeadMagnification},Dock.Right,new(0));
        }
        return row;
    });

    private static Brush? nightSky;
    private static Brush NightSky
    {
        get
        {
            if(nightSky!=null)return nightSky;
            var drawing=new DrawingGroup();var random=new Random(28);
            using(var dc=drawing.Open())
            {
                Color Tone(int value,byte alpha=255)=>Color.FromArgb(alpha,(byte)(value>>16),(byte)(value>>8),(byte)value);
                var all=new Rect(0,0,910,240);
                dc.PushClip(new RectangleGeometry(all));
                dc.DrawRectangle(new LinearGradientBrush(new GradientStopCollection{new(Tone(0x040A26),0),new(Tone(0x08184A),.55),new(Tone(0x123B80),1)},new Point(.1,0),new Point(.6,1)),null,all);
                // The pale band of the galaxy crosses the sky.
                dc.PushTransform(new RotateTransform(-16,455,120));
                dc.DrawEllipse(new RadialGradientBrush(Tone(0x8FB8FF,70),Tone(0x8FB8FF,0)),null,new Point(520,130),520,72);
                dc.Pop();
                for(int i=0;i<210;i++)
                {
                    double size=.35+Math.Pow(random.NextDouble(),4)*1.3;
                    dc.DrawEllipse(new SolidColorBrush(Tone(i%5==0?0xCFE0FF:0xFFFFFF,(byte)(70+random.Next(170)))),null,new Point(random.NextDouble()*910,random.NextDouble()*240),size,size);
                }
                dc.Pop();
            }
            nightSky=new DrawingBrush(drawing){Stretch=Stretch.UniformToFill};nightSky.Freeze();return nightSky;
        }
    }

    // ---- Preview

    private string NoticeStageKind=>current=="SmartWarnings"?"hung":noticeTab==1?"timer":"message";

    private void ShowNoticeStage()
    {
        noticeStage??=new(this);
        noticeStage.Scene.Height=CardSceneHeight;
        noticeStage.Show(Draft,current=="Notifications"&&noticeTab==3?"quiet":NoticeStageKind,false,false);
        PublishEffectsScene(noticeStage.Scene,current=="SmartWarnings"?"Smart warnings":"Notifications");
    }

    private sealed class NoticeStage
    {
        private readonly SettingsWindow window;
        private readonly Canvas desk=new();
        private readonly Button play;
        private Settings shown=new();
        private string kind="message";
        private bool open,played;
        internal CardScene Scene {get;}
        // What the picture shows, for the checks.
        internal string Kind=>kind;

        internal NoticeStage(SettingsWindow window)
        {
            this.window=window;
            Scene=new CardScene(desk){Background=Brushes.Transparent,OwnCaption=true};
            AutomationProperties.SetAutomationId(Scene,"notice-preview");
            play=UI.CaptionButton("Show an example¦notices",()=>Show(shown,kind,true,open));
            var sign=new System.Windows.Shapes.Path{Data=Geometry.Parse("M0 0 L8 5 L0 10 Z"),Fill=SettingsTheme.NeutralAccentInk,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,1,8,0)};
            var words=UI.Text(Localization.Text("Show an example¦notices"),12.5,SettingsTheme.NeutralAccentInk);words.FontWeight=FontWeights.SemiBold;
            play.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={sign,words}};
            play.Background=SettingsTheme.NeutralAccent;play.BorderThickness=new(0);play.Padding=new(16,7,16,8);play.Margin=new(0);play.Tag=new CornerRadius(10);play.MinHeight=34;
            MayFinderAppearance.Preserve(play);AutomationProperties.SetAutomationId(play,"notice-play");
            Scene.Stage.SizeChanged+=(_,e)=>{if(e.WidthChanged)Draw();};
        }

        internal void Show(Settings settings,string kind,bool played,bool open)
        {
            shown=settings;this.kind=kind;this.open=open&&settings.NoticeLook==NoticeLook.Line;this.played=played;Draw();this.played=false;
        }

        private void Draw()
        {
            double width=Scene.Stage.ActualWidth;if(width<100)return;
            desk.Children.Clear();
            if(kind=="quiet")
            {
                desk.Children.Add(new Border{Background=Accessibility.HighContrast?SystemColors.WindowBrush:NightSky,Width=width,Height=CardScene.DesignHeight});
                var quiet=window.QuietIsland(shown);double large=Math.Min(1.4,width*.42/quiet.Size.Width);
                Hang(quiet.Island,quiet.Size,large,width,0);
                return;
            }
            string place=NoticePlaceOf(shown,kind);
            if(place==NoticeLook.Nowhere&&Warning(kind))place=NoticeLook.Island;
            const double room=CardScene.DesignHeight-54;
            int waiting=kind=="message"&&shown.NoticeQueue=="Stack"&&window.current=="Notifications"&&window.noticeTab==0&&played?2:0;
            double bottom;
            if(place==NoticeLook.Nowhere||place==NoticeLook.Card)
            {
                var closed=ClosedWeatherIsland(shown,false,window.app.Assistant.Options.Enabled,window.app.Assistant.Options.IslandCharacter);
                if(place==NoticeLook.Nowhere)
                {
                    Hang(closed.Island,closed.Size,1.2,width,0);bottom=closed.Size.Height*1.2;
                    var note=CardScene.Chip(Localization.Text(Off(shown,kind)?"Off, it does not arrive¦notices":"Only in the list of notifications¦notices"));note.Measure(new(width,200));
                    Put(desk,note,(width-note.DesiredSize.Width)/2,84);
                    bottom=Math.Max(bottom,150);
                }
                else
                {
                    var made=window.NoticeAsCard(shown,kind,waiting,open);
                    double scale=Math.Min(1.15,Math.Min(room/(closed.Size.Height+made.Size.Height),width*.55/made.Size.Width));
                    Hang(closed.Island,closed.Size,scale,width,0);Hang(made.Island,made.Size,scale,width,closed.Size.Height*scale);
                    bottom=(closed.Size.Height+made.Size.Height)*scale;
                    if(Plays)
                    {
                        // As its window does: a short way down while it appears.
                        var slide=new TranslateTransform();made.Card.RenderTransform=slide;
                        slide.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(-14,0,TimeSpan.FromMilliseconds(220)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
                        made.Card.Opacity=0;Motion.Fade(made.Card,1,180);
                    }
                }
            }
            else
            {
                var made=window.NoticeOnIsland(shown,kind,waiting,open);
                double scale=Math.Min(1.25,Math.Min(room/made.Size.Height,width*.55/made.Size.Width));
                Hang(made.Island,made.Size,scale,width,0);bottom=made.Size.Height*scale;
                if(Plays)
                {
                    // The closed island opens into the alert at its own speed, and the alert enters it.
                    var time=TimeSpan.FromMilliseconds(Math.Clamp(shown.AnimationMs,120,900));var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
                    made.Surface.BeginAnimation(IslandSurface.SurfaceWidthProperty,new DoubleAnimation(Math.Min(shown.Width,made.Size.Width),made.Surface.SurfaceWidth,time){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
                    made.Surface.BeginAnimation(IslandSurface.SurfaceHeightProperty,new DoubleAnimation(shown.Height,made.Surface.SurfaceHeight,time){EasingFunction=ease,FillBehavior=FillBehavior.Stop});
                    ControlFeedback.Notice(made.Card,shown.NotificationAnimation);
                }
            }
            play.Measure(new(width,100));
            Put(desk,play,(width-play.DesiredSize.Width)/2,Math.Min(CardScene.DesignHeight-play.DesiredSize.Height-8,bottom+10));
        }
        private bool Plays=>played&&Motion.Enabled&&!shown.ReduceMotion;
        private void Hang(Grid island,Size size,double scale,double width,double top)
        {
            island.LayoutTransform=new ScaleTransform(scale,scale);
            Put(desk,island,(width-size.Width*scale)/2,top);
        }
    }
}

// A day as a band from midnight to midnight; its two edges are dragged by the hour.
internal sealed class QuietBand:Grid
{
    private const double BandHeight=52,Grip=18;
    private readonly Canvas canvas=new(){Height=BandHeight,ClipToBounds=true};
    private readonly Border firstShade=new(),secondShade=new();
    private readonly StackPanel label;
    private readonly Thumb start,end;
    internal int Start {get;private set;}
    internal int End {get;private set;}
    internal event Action? Changed;

    internal QuietBand(int start,int end)
    {
        Start=start;End=end;
        RowDefinitions.Add(new(){Height=GridLength.Auto});RowDefinitions.Add(new(){Height=GridLength.Auto});
        Color Tone(int value)=>Color.FromRgb((byte)(value>>16),(byte)(value>>8),(byte)value);
        var day=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=new(1,0)};
        foreach(var (hour,tone) in new[]{(0d,0x0A1030),(5,0x0E1640),(6.5,0x6B4A78),(8,0xF0A878),(10,0x9AD0F2),(15,0x8CC8F0),(17,0xD9A890),(18.5,0xF08A50),(20,0x5A3F78),(21.5,0x141B4A),(24,0x0A1030)})day.GradientStops.Add(new(Tone(tone),hour/24));
        day.Freeze();
        var sky=new Border{Child=canvas,CornerRadius=new(12),Background=Accessibility.HighContrast?SystemColors.WindowBrush:day,ClipToBounds=true};
        MayFinderAppearance.Preserve(sky);
        foreach(var shade in new[]{firstShade,secondShade})
        {
            shade.Height=BandHeight;shade.Background=Accessibility.HighContrast?SystemColors.HighlightBrush:new SolidColorBrush(Color.FromArgb(0x9C,0x0A,0x0E,0x2A));canvas.Children.Add(shade);
        }
        var moon=Icons.Create("sleep",12,Accessibility.HighContrast?SystemColors.HighlightTextBrush:Brushes.White);moon.VerticalAlignment=VerticalAlignment.Center;moon.Margin=new(0,0,6,0);
        var word=UI.Text(Localization.Text("Quiet¦band"),12,Accessibility.HighContrast?SystemColors.HighlightTextBrush:Brushes.White);word.FontWeight=FontWeights.SemiBold;
        label=new(){Orientation=Orientation.Horizontal,Height=BandHeight,IsHitTestVisible=false,Children={moon,word}};
        word.VerticalAlignment=VerticalAlignment.Center;canvas.Children.Add(label);
        this.start=Edge("Quiet hours start","quiet-start",true);this.end=Edge("Quiet hours end","quiet-end",false);
        Children.Add(sky);
        var scale=new Grid{Margin=new(0,6,0,0)};
        for(int hour=0;hour<=24;hour+=4)
        {
            var mark=UI.Text(SettingsWindow.QuietHour(hour),11,SettingsTheme.Quiet);
            mark.HorizontalAlignment=hour==0?HorizontalAlignment.Left:hour==24?HorizontalAlignment.Right:HorizontalAlignment.Center;
            // Every middle mark is centred on its own hour.
            var place=new Grid{Children={mark}};
            if(hour is > 0 and < 24){double from=(hour-2)/24d,to=(24-hour-2)/24d;scale.SizeChanged+=(_,e)=>place.Margin=new(e.NewSize.Width*from,0,e.NewSize.Width*to,0);}
            scale.Children.Add(place);
        }
        SetRow(scale,1);Children.Add(scale);
        canvas.SizeChanged+=(_,_)=>Place();
    }

    private Thumb Edge(string name,string id,bool first)
    {
        // A thin line in the accent colour inside a wider area that is easy to catch.
        var area=new FrameworkElementFactory(typeof(Grid));area.SetValue(BackgroundProperty,Brushes.Transparent);
        var line=new FrameworkElementFactory(typeof(Border),"Line");line.SetValue(WidthProperty,4d);line.SetValue(Border.CornerRadiusProperty,new CornerRadius(2));
        line.SetValue(Border.BackgroundProperty,Accessibility.HighContrast?SystemColors.WindowTextBrush:SettingsTheme.NeutralAccent);area.AppendChild(line);
        var template=new ControlTemplate(typeof(Thumb)){VisualTree=area};
        foreach(var state in new[]{IsMouseOverProperty,IsKeyboardFocusedProperty}){var wide=new Trigger{Property=state,Value=true};wide.Setters.Add(new Setter(WidthProperty,7d,"Line"));template.Triggers.Add(wide);}
        var edge=new Thumb{Width=Grip,Height=BandHeight,Template=template,Cursor=System.Windows.Input.Cursors.SizeWE,Focusable=true,FocusVisualStyle=null};
        UI.LocalizedName(edge,name);AutomationProperties.SetAutomationId(edge,id);
        edge.DragDelta+=(_,_)=>Move(first,(int)Math.Round(System.Windows.Input.Mouse.GetPosition(canvas).X/Math.Max(1,canvas.ActualWidth)*24));
        edge.KeyDown+=(_,e)=>
        {
            int step=e.Key switch{System.Windows.Input.Key.Left or System.Windows.Input.Key.Down=>-1,System.Windows.Input.Key.Right or System.Windows.Input.Key.Up=>1,_=>0};
            if(step==0)return;
            Move(first,(first?Start:End)+step,true);e.Handled=true;
        };
        canvas.Children.Add(edge);
        return edge;
    }

    internal void Move(bool first,int hour,bool around=false)
    {
        // Midnight is one hour seen from both ends of the band; the edges never meet, or the night would be empty.
        int next=around?(hour%24+24)%24:Math.Clamp(hour,0,24)%24;
        if(next==(first?End:Start)||next==(first?Start:End))return;
        if(first)Start=next;else End=next;
        Place();Changed?.Invoke();
    }

    private void Place()
    {
        double width=canvas.ActualWidth;if(width<=0)return;
        double from=Start/24d*width,to=End/24d*width;bool night=Start>End;
        void Shade(Border shade,double left,double right){Canvas.SetLeft(shade,left);shade.Width=Math.Max(0,right-left);}
        if(night){Shade(firstShade,0,to);Shade(secondShade,from,width);}else{Shade(firstShade,from,to);Shade(secondShade,0,0);}
        // The word stands in the longer part of the night.
        double left=night&&to>=width-from?0:from,room=night?Math.Max(to,width-from):to-from;
        Canvas.SetLeft(label,left+14);label.Visibility=room>90?Visibility.Visible:Visibility.Collapsed;
        void Edge(Thumb edge,double at,int hour){Canvas.SetLeft(edge,Math.Clamp(at,2,width-2)-Grip/2);AutomationProperties.SetItemStatus(edge,SettingsWindow.QuietHour(hour));}
        Edge(start,from,Start);Edge(end,to==0&&night?0:to,End);
    }
}
