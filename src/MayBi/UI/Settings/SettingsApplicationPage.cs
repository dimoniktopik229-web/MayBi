using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// The page "Application" of mockup v3-32 (mk34-32-app): four tabs of cards, no preview.
public sealed partial class SettingsWindow
{
    private static readonly (string Label,string[] Sections)[] ApplicationTabs=
    [
        ("Main¦app",["About MayBi","Language & accessibility","Behavior","Local storage","Settings detail level"]),
        ("Copy and reset¦app",["Transfer settings","Reset preferences"]),
        ("Check and report¦app",["Private diagnostics"]),
        ("Experiments¦app",["Experiments"])
    ];
    private int applicationTab;
    private Action<int>? selectApplicationTab;

    private void ApplicationPage()
    {
        var strip=new SettingsTabStrip();
        var views=new[]{ApplicationMainTab(),ApplicationBackupTab(),ApplicationCheckTab(),ApplicationExperimentsTab()};
        for(int i=0;i<views.Length;i++)
        {
            int tab=i;
            strip.Add(ApplicationTabs[i].Label,"application-tab:"+i,()=>selectApplicationTab?.Invoke(tab));
            page.Children.Add(views[i]);
        }
        // The tabs keep their cards inside them, so the page adds its own reset line.
        page.Children.Add(CompactReset(()=>ResetPreferences(current),"category-reset"));
        pageTabsHost.Content=strip;
        selectApplicationTab=selected=>
        {
            applicationTab=selected;
            for(int i=0;i<views.Length;i++)views[i].Visibility=i==selected?Visibility.Visible:Visibility.Collapsed;
            strip.Select(selected);
        };
        selectApplicationTab(applicationTab);
    }

    private void RevealApplicationTab(string section)
    {
        int tab=Array.FindIndex(ApplicationTabs,item=>item.Sections.Contains(section));
        if(tab>=0)selectApplicationTab?.Invoke(tab);
    }

    private static T Identified<T>(T control,string id,string name) where T:FrameworkElement
    {
        AutomationProperties.SetAutomationId(control,"general-control:"+id);
        AutomationProperties.SetName(control,Localization.Text(name));
        return control;
    }

    private static Button PrimaryPill(string caption,Action action)
    {
        var button=PagePill(caption,action);
        button.SetResourceReference(Control.BackgroundProperty,"Accent");button.Foreground=UI.Brush("#1B1613");button.BorderThickness=new(0);
        return button;
    }

    // A button made elsewhere takes the look of the page's own pills.
    private static void Pill(Button button,bool primary)
    {
        button.Padding=new(16,6,16,7);button.MinHeight=34;button.Tag=new CornerRadius(10);button.FontWeight=FontWeights.SemiBold;
        button.BorderBrush=SettingsTheme.Line;button.BorderThickness=new(primary?0:1);
        if(primary)button.SetResourceReference(Control.BackgroundProperty,"Accent");else button.Background=SettingsTheme.CardRaised;
        var ink=primary?UI.Brush("#1B1613"):SettingsTheme.Bone;
        button.Foreground=ink;if(button.Content is TextBlock text)text.Foreground=ink;
        MayFinderAppearance.Preserve(button);
    }

    private static StackPanel Side(params UIElement[] buttons)
    {
        var line=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var button in buttons)
        {
            if(line.Children.Count>0&&button is FrameworkElement element)element.Margin=new(8,0,0,0);
            line.Children.Add(button);
        }
        return line;
    }

    // Four short words stay pills beside the name.
    private static Border PillRow(string name,ComboBox choice)
        =>CardRow(RowLayout(RowHeading(RowBadge(name),RowTitle(name),""),choice,pills:true));

    private static Border SubRow(UIElement lead,string title,string help,UIElement? side)
    {
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var name=UI.Text(title,13.5,SettingsTheme.Bone);name.FontWeight=FontWeights.SemiBold;words.Children.Add(name);
        if(help.Length>0)words.Children.Add(UI.Text(help,12,SettingsTheme.Quiet));
        var line=new DockPanel();
        DockPanel.SetDock(lead,Dock.Left);line.Children.Add(lead);
        if(side!=null){DockPanel.SetDock(side,Dock.Right);line.Children.Add(side);}
        line.Children.Add(words);
        var frame=new Border{Child=line,Padding=new(14,10,12,10),Margin=new(0,0,0,8),CornerRadius=new(12),Background=SettingsTheme.CardRaised,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1)};
        MayFinderAppearance.Preserve(frame);
        return frame;
    }

    private static Border Mark(string icon,Brush fill,Brush ink)
    {
        var glyph=Icons.Create(icon,15,ink);
        var mark=new Border{Child=glyph,Width=30,Height=30,CornerRadius=new(15),Background=fill,Margin=new(0,0,14,0),VerticalAlignment=VerticalAlignment.Center};
        glyph.HorizontalAlignment=HorizontalAlignment.Center;glyph.VerticalAlignment=VerticalAlignment.Center;
        return mark;
    }

    private static Border TabPart(string section,params UIElement[] cards)
    {
        var body=new StackPanel();
        foreach(var card in cards)body.Children.Add(card);
        return TaggedCard(section,new Border{Child=body});
    }

    // ---- Main

    private StackPanel ApplicationMainTab()
    {
        var controls=new Dictionary<string,Control>(StringComparer.Ordinal);
        var supplements=new Dictionary<string,FrameworkElement>(StringComparer.Ordinal);
        AddGeneralAccessibilityControls(controls);
        AddStartupControls(controls,supplements);

        var mark=CreateHomeBrandMark(88,88);mark.Margin=new(0,0,22,0);
        var name=UI.Heading("MayBi",24);name.FontWeight=FontWeights.SemiBold;name.Margin=new(0,0,0,6);
        var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={name,UI.Text(Localization.Format("Version {0} for Windows",OfficialUpdates.InstalledVersion),13,SettingsTheme.Quiet)}};
        var feed=app.ReleaseFeed;
        if(feed.Available==null&&(feed.LastChecked!=null||app.DiagnosticMode))
        {
            var dot=new System.Windows.Shapes.Ellipse{Width=8,Height=8,Fill=UI.Brush("#5BE07F"),Margin=new(0,0,8,0),VerticalAlignment=VerticalAlignment.Center};
            var latest=UI.Caption("Latest version¦updates",12.5,UI.Brush("#5BE07F"));latest.FontWeight=FontWeights.SemiBold;
            words.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,8,0,0),Children={dot,latest}});
        }
        var depends=new StackPanel{Margin=new(0,14,0,0),Visibility=Visibility.Collapsed};
        foreach(string line in new[]{"Media controls: available with a supported player.","Battery: shown when the device reports one.","Focus sessions: the timer leaves Windows Do Not Disturb unchanged."})
            depends.Children.Add(UI.Caption(line,12.5,SettingsTheme.Quiet));
        var news=PagePill("What’s new",()=>Navigate("Updates"));
        var compatibility=PagePill("What depends on Windows",()=>depends.Visibility=depends.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible);
        AutomationProperties.SetAutomationId(compatibility,"general-control:compatibility");
        var links=Side(news,compatibility);links.VerticalAlignment=VerticalAlignment.Center;
        var about=new DockPanel();
        DockPanel.SetDock(mark,Dock.Left);DockPanel.SetDock(links,Dock.Right);about.Children.Add(mark);about.Children.Add(links);about.Children.Add(words);

        var language=(ComboBox)controls["language"];
        var size=(ComboBox)controls["textSize"];
        var languageCard=PageCard("Language and text¦app",
            PillRow("Interface language",Identified(language,"language","Interface language")),
            PillRow("Text size",Identified(size,"textSize","Text size")),
            CardRow("High contrast","Makes text and borders easier to see.",Identified(controls["contrast"],"contrast","High contrast")),
            CardRow("Reduce motion","Shorter transitions, no continuous motion.",Identified(controls["motion"],"motion","Reduce motion")));

        var startup=PageCard("Startup¦app",
            CardRow("Launch at Windows startup","",Identified(controls["autostart"],"autostart","Launch at Windows startup")),
            CardBlock("How should MayBi start?","More stars, more reliable. The service asks for administrator rights once.",
                new StackPanel{Children={StartupTiles((ComboBox)controls["startupMode"]),supplements["startupMode"]}}),
            CardRow("Quick setup wizard","Choose a ready set again.",Identified(PagePill("Open¦action",OpenQuickSetup),"setup","Quick setup wizard")));

        var program=PageCard("Program¦app",
            CardRow("MayBi settings folder","",Identified(PagePill("Open¦action",()=>ShortcutService.Open(new(){Target=app.Store.DirectoryPath})),"folder","MayBi settings folder")),
            CardRow("Quit MayBi","",Identified(PagePill("Quit¦action",()=>{if(ConfirmDiscardUnapplied()){draftPending=false;app.Quit();}}),"quit","Quit MayBi")),
            CardRow("Uninstall MayBi","You can keep the settings.",Identified(PagePill("Uninstall¦action",()=>
            {
                if(!ConfirmDiscardUnapplied())return;
                try{Installer.OpenUninstaller();}
                catch(Exception ex){app.Notify(Localization.Text("Uninstall MayBi"),ex.Message);}
            }),"uninstall","Uninstall MayBi")));

        return new StackPanel{Children=
        {
            TabPart("About MayBi",PageCard(null,new StackPanel{Children={about,depends}})),
            TabPart("Language & accessibility",languageCard),
            TabPart("Behavior",startup),
            TabPart("Local storage",program)
        }};
    }

    // The three ways to start, with their stars; the hidden choice keeps its identity for search and the service notes.
    // Folder, list and computer case, as on mockup 32 (Fluent 20 px).
    private static readonly string[] startupMarks=
    [
        "F1 M2 5.5A2.5 2.5 0 0 1 4.5 3h2.48c.47 0 .91.18 1.24.51L9.5 4.8 7.44 6.85a.5.5 0 0 1-.35.15H2zM2 8v6.5A2.5 2.5 0 0 0 4.5 17h11a2.5 2.5 0 0 0 2.5-2.5v-7A2.5 2.5 0 0 0 15.5 5h-4.8L8.16 7.56A1.5 1.5 0 0 1 7.09 8z",
        "F1 M3.25 6a1.25 1.25 0 1 0 0-2.5 1.25 1.25 0 0 0 0 2.5M7 4.75c0-.41.34-.75.75-.75h9.5a.75.75 0 0 1 0 1.5h-9.5A.75.75 0 0 1 7 4.75M7.75 9a.75.75 0 0 0 0 1.5h9.5a.75.75 0 0 0 0-1.5zm0 5a.75.75 0 0 0 0 1.5h9.5a.75.75 0 0 0 0-1.5zM4.5 9.75a1.25 1.25 0 1 1-2.5 0 1.25 1.25 0 0 1 2.5 0M3.25 16a1.25 1.25 0 1 0 0-2.5 1.25 1.25 0 0 0 0 2.5",
        "F1 M4 2a2 2 0 0 0-2 2v12c0 1.1.9 2 2 2h2.09a1.5 1.5 0 0 1 1.41-2H7a3 3 0 0 1-3-3V7a3 3 0 0 1 3-3h3a2 2 0 0 0-2-2zm3 3a2 2 0 0 0-2 2v6c0 1.1.9 2 2 2h2v2H7.5a.5.5 0 0 0 0 1h8a.5.5 0 0 0 0-1H14v-2h2a2 2 0 0 0 2-2V7a2 2 0 0 0-2-2zm6 12h-3v-2h3z",
    ];

    private FrameworkElement StartupTiles(ComboBox choice)
    {
        Identified(choice,"startupMode","How should MayBi start?");
        choice.Visibility=Visibility.Collapsed;
        var options=choice.Items.Cast<StartupModeOption>().ToArray();
        (string Title,string Note,string Hue)[] looks=
        [
            ("Startup folder¦app","Ordinary start¦app","#C99A2B"),("Windows registry¦app","More reliable¦app","#2F7FD6"),("MayBi service¦app","The most reliable¦app","#1F9D57")
        ];
        var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
        var frames=new List<(Button Button,string Id)>();
        for(int i=0;i<options.Length&&i<looks.Length;i++)
        {
            var option=options[i];var look=looks[i];
            var glyph=new System.Windows.Shapes.Path{Data=Geometry.Parse(startupMarks[i]),Fill=Brushes.White,Width=19,Height=19,Stretch=Stretch.Uniform};
            glyph.HorizontalAlignment=HorizontalAlignment.Center;glyph.VerticalAlignment=VerticalAlignment.Center;
            var tile=new Border{Child=glyph,Width=38,Height=38,CornerRadius=new(10),Background=UI.Brush(look.Hue),Margin=new(0,0,12,0),VerticalAlignment=VerticalAlignment.Center};
            var stars=new System.Windows.Shapes.Path{Data=option.Rating,Fill=UI.Brush("#FFC64D")};
            var rest=new System.Windows.Shapes.Path{Data=option.RatingScale,Fill=UI.Brush("#26FFFFFF")};
            var scale=new Grid{Width=58,Height=10,HorizontalAlignment=HorizontalAlignment.Left,Margin=new(0,5,0,0),Children={rest,stars}};
            AutomationProperties.SetName(scale,option.AccessibleRating);
            var title=UI.Text(Localization.Text(look.Title),13.5,SettingsTheme.Bone);title.FontWeight=FontWeights.SemiBold;
            var note=UI.Text(Localization.Text(look.Note),12,SettingsTheme.Quiet);note.Margin=new(0,3,0,0);
            var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={title,scale,note}};
            var line=new DockPanel();DockPanel.SetDock(tile,Dock.Left);line.Children.Add(tile);line.Children.Add(words);
            var button=UI.Button(option.Caption,()=>choice.SelectedValue=option.Id);
            button.Content=line;button.Padding=new(14);button.Margin=new(i==0?0:6,0,i==2?0:6,0);button.Tag=new CornerRadius(16);
            button.HorizontalContentAlignment=HorizontalAlignment.Left;button.Background=SettingsTheme.CardRaised;
            MayFinderAppearance.Preserve(button);
            frames.Add((button,option.Id));grid.Children.Add(button);
        }
        void Paint()
        {
            foreach(var (button,id) in frames)
            {
                bool on=Equals(choice.SelectedValue,id);
                button.BorderThickness=new(on?2:1);
                if(on)button.SetResourceReference(Control.BorderBrushProperty,"Accent");else button.BorderBrush=SettingsTheme.LineSoft;
                AutomationProperties.SetItemStatus(button,Localization.Text(on?"Selected":"Not selected"));
            }
        }
        choice.SelectionChanged+=(_,_)=>Paint();Paint();
        grid.SizeChanged+=(_,_)=>grid.Columns=grid.ActualWidth<560*Accessibility.TextScale?1:3;
        return new StackPanel{Children={choice,grid}};
    }

    // ---- Copy and reset

    private StackPanel ApplicationBackupTab()
    {
        var categories=PreferenceReset.Categories.Where(pair=>pair.Value.Length>0).Select(pair=>pair.Key).ToArray();
        ComboBox Scope(string id,string name,string selected,Action<string> change)
        {
            var box=new ComboBox{ItemsSource=categories.Select(CategoryTitle).ToArray(),SelectedIndex=Math.Max(0,Array.IndexOf(categories,selected)),Width=220};
            box.SelectionChanged+=(_,_)=>{if(box.SelectedIndex>=0)change(categories[box.SelectedIndex]);};
            return Identified(box,id,name);
        }
        var scope=Scope("backupScope","Section to save",backupCategory,value=>backupCategory=value);
        scope.Margin=new(12,0,0,0);scope.Visibility=Visibility.Collapsed;
        bool part=false;
        var what=new ComboBox{ItemTemplate=Localization.OptionTemplate,ItemsSource=new[]{"All settings¦app","One section¦app"},SelectedIndex=0};
        UI.LocalizedName(what,"What to save¦app");
        what.SelectionChanged+=(_,_)=>{part=what.SelectedIndex==1;scope.Visibility=part?Visibility.Visible:Visibility.Collapsed;};
        var save=Identified(PrimaryPill("Save to a file¦app",()=>ExportSettingsBackup(part?backupCategory:null)),"exportAll","Save all settings to a file");
        var saving=new DockPanel{LastChildFill=false};
        DockPanel.SetDock(save,Dock.Right);saving.Children.Add(save);
        ShowSegments(what);
        saving.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Children={what,scope}});

        var last=Path.Combine(app.Store.DirectoryPath,"preference-backup.json");
        DateTime? copied=File.Exists(last)?File.GetLastWriteTime(last):app.DiagnosticMode?new DateTime(2026,12,21,21,40,0):null;
        var restore=Identified(PagePill("Restore¦action",RestorePreferences),"restore","Restore last preference backup");
        restore.IsEnabled=copied!=null;
        string copyHelp=copied is {} when
            ?Localization.Format("MayBi makes one before every reset. The last one: {0}.",when.ToString("g",Localization.DisplayCulture))
            :"MayBi makes one before every reset. There is none yet.";

        var one=Scope("scope","Preference reset category",generalResetCategory,value=>generalResetCategory=value);
        var resetOne=Identified(PagePill("Reset¦action",()=>ResetPreferences(generalResetCategory)),"resetSection","Reset selected category");
        var resetAll=Identified(PagePill("Reset everything¦action",()=>ResetPreferences(null)),"resetAll","Reset all preferences");
        var pair=Side(one,resetOne);

        return new StackPanel{Children=
        {
            TabPart("Transfer settings",PageCard("Save¦app",
                CardBlock("Settings to a file","Notes, keys and history stay out of the file.",saving))),
            TabPart("Reset preferences",
                PageCard("Restore¦app",
                    CardBlock("From a file in two steps","",RestoreSteps()),
                    CardRow("Last copy¦app",copyHelp,restore)),
                PageCard("Reset¦app",
                    CardRow("One section¦reset","",pair),
                    CardRow("All settings¦reset","A copy is saved first, and you are asked.",resetAll)))
        }};
    }

    // Loading a file is two steps: choose it, then see what would change before it goes into the draft.
    private FrameworkElement RestoreSteps()
    {
        var steps=new StackPanel();
        Settings? candidate=null;
        string file="";DateTime saved=default;
        var changed=new List<(string Category,string Key)>();
        bool listed=false;
        Border Number(string text)
        {
            var mark=new Border{Width=30,Height=30,CornerRadius=new(15),Background=UI.Brush("#24FFFFFF"),Margin=new(0,0,14,0),VerticalAlignment=VerticalAlignment.Center,
                Child=UI.Text(text,13,SettingsTheme.Bone)};
            ((TextBlock)mark.Child).HorizontalAlignment=HorizontalAlignment.Center;
            return mark;
        }
        void Show()
        {
            steps.Children.Clear();
            var choose=Identified(PagePill(candidate==null?"Choose a file¦app":"Another file¦app",Choose),"importFile","Load settings from a file");
            steps.Children.Add(SubRow(Number("1"),candidate==null?Localization.Text("No file chosen¦app"):file,
                candidate==null?Localization.Text("A .maybi-backup file saved here or on another PC."):Localization.Format("Saved {0}",saved.ToString("g",Localization.DisplayCulture)),choose));
            if(candidate==null)return;
            if(changed.Count==0){steps.Children.Add(SubRow(Number("2"),Localization.Text("Nothing will change¦app"),Localization.Text("The file matches the current settings."),null));return;}
            string parts=string.Join(" · ",changed.GroupBy(item=>item.Category).Select(group=>CategoryTitle(group.Key)+" "+group.Count()));
            var look=PagePill(listed?"Hide¦rare":"Look¦app",()=>{listed=!listed;Show();});
            var apply=PrimaryPill("Restore¦action",()=>
            {
                settingsDraft.Stage(candidate);
                Navigate(current);Save();
                status.Text=Localization.Format("Apply to load {0} settings from the file.",changed.Count);
            });
            steps.Children.Add(SubRow(Number("2"),Localization.Format("Settings that will change: {0}",changed.Count),parts,Side(look,apply)));
            if(listed)
                foreach(var item in changed.Take(80))
                {
                    var line=UI.Text(CategoryTitle(item.Category)+" · "+Localization.Text(SettingsChangeFeedback.Label(item.Key)),12,SettingsTheme.Quiet);
                    line.Margin=new(46,0,0,4);steps.Children.Add(line);
                }
        }
        void Choose()
        {
            var dialog=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Load MayBi settings"),Filter="MayBi backup|*"+SettingsBackupFile.Extension+"|JSON|*.json"};
            if(dialog.ShowDialog(this)!=true)return;
            try
            {
                FlushPreferenceChanges();
                if(new FileInfo(dialog.FileName).Length>SettingsBackupFile.MaxBytes)throw new InvalidDataException("The backup file is too large.");
                var loaded=SettingsBackupFile.ImportCandidate(File.ReadAllText(dialog.FileName),Draft,out _);
                changed.Clear();
                var before=JsonSerializer.SerializeToElement(Draft);var after=JsonSerializer.SerializeToElement(loaded);
                var seen=new HashSet<string>(StringComparer.Ordinal);
                foreach(var (category,keys) in PreferenceReset.Categories)
                    foreach(string key in keys)
                        if(seen.Add(key)&&before.TryGetProperty(key,out var old)&&after.TryGetProperty(key,out var next)&&old.GetRawText()!=next.GetRawText())changed.Add((category,key));
                candidate=loaded;file=Path.GetFileName(dialog.FileName);saved=File.GetLastWriteTime(dialog.FileName);listed=false;
                Show();
            }
            catch(Exception ex){status.Text=Localization.Text("Loading settings failed: ")+ex.Message;app.Store.Log(ex);}
        }
        Show();
        return steps;
    }

    // ---- Check and report

    private StackPanel ApplicationCheckTab()
    {
        var diagnostics=CreateGeneralDiagnostics();
        var parts=new StackPanel();
        var summary=UI.Text("",13,SettingsTheme.Quiet);summary.Margin=new(0,3,0,0);
        Accessibility.Live(summary);
        void Check()
        {
            parts.Children.Clear();int problems=0;
            void Part(string title,string note,bool fine,UIElement? fix=null)
            {
                if(!fine)problems++;
                var mark=fine?Mark("check",UI.Brush("#2A5BE07F"),UI.Brush("#5BE07F")):Mark("notifications",UI.Brush("#B98222"),Brushes.White);
                parts.Children.Add(SubRow(mark,Localization.Text(title),Localization.Text(note),fix));
            }
            bool Broken(params DiagnosticService[] services)=>services.Any(service=>PrivateDiagnostics.StateOf(service)==DiagnosticServiceState.Failed);
            bool recent=CrashReports.Latest(app.Store.DirectoryPath) is {} report&&DateTime.Now-report.LastWriteTime<TimeSpan.FromDays(1);
            Part("Island, capsules and MayDock",recent?"Something failed in the last day: see the crash reports below.":"Working¦check",!recent);
            bool sound=!Broken(DiagnosticService.Media,DiagnosticService.Audio);
            Part("Sound, music and notifications",sound?"Working¦check":"Sound or music did not start. Restart MayBi.",sound);
            var service=app.FinderWidgets?.NetworkServiceState;
            if(service is {ServiceLaunchesOtherCopy:true})
            {
                var update=PrimaryPill("Update service",async()=>
                {
                    if(app.FinderWidgets is not {} widgets||app.DiagnosticMode)return;
                    await widgets.ChangeNetworkService();
                    Draft.NetworkCountersAutomatic=app.Settings.NetworkCountersAutomatic;Check();
                });
                Part("MayBi service¦check","It starts another copy of MayBi.",false,update);
            }
            else Part("MayBi service¦check",service is {ServiceInstalled:true}?"Working¦check":"Not installed, and that is fine.",true);
            var store=app.Store.GetHealth();
            bool saved=store.RecoveryRequiredDocuments==0&&store.FutureSchemaDocuments==0&&!store.HasStorageWarning;
            Part("Settings and files",saved?"Saving¦check":"Some files are not being saved: see storage recovery below.",saved);
            summary.Text=problems==0?Localization.Text("MayBi checked its parts: everything works.")
                :Localization.Format("MayBi checked its parts. Need attention: {0}.",problems);
        }
        var badge=new Border{Width=56,Height=56,CornerRadius=new(14),Background=UI.Brush("#C4703A"),Margin=new(0,0,18,0),VerticalAlignment=VerticalAlignment.Center};
        var tool=new System.Windows.Shapes.Path{Data=Geometry.Parse("F1 M13.5 2a4.5 4.5 0 0 0-4.42 5.36l-6.42 6.66a2.36 2.36 0 0 0 3.37 3.3l6.37-6.46a4.5 4.5 0 0 0 5.49-5.37.5.5 0 0 0-.84-.24L14.5 7.79 12.2 5.5l2.55-2.55a.5.5 0 0 0-.24-.84 5 5 0 0 0-1-.11"),Fill=Brushes.White,Width=28,Height=28,Stretch=Stretch.Uniform};tool.HorizontalAlignment=HorizontalAlignment.Center;tool.VerticalAlignment=VerticalAlignment.Center;badge.Child=tool;
        var question=UI.Heading(Localization.Text("Something wrong?"),20);question.FontWeight=FontWeights.SemiBold;
        var again=PagePill("Check again¦app",Check);
        var head=new DockPanel{Margin=new(0,0,0,16)};
        DockPanel.SetDock(badge,Dock.Left);DockPanel.SetDock(again,Dock.Right);head.Children.Add(badge);head.Children.Add(again);
        head.Children.Add(new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={question,summary}});
        var health=PageCard(null,new StackPanel{Children={head,parts}});
        // The answer is read when the tab is opened, not while the window is being built.
        health.IsVisibleChanged+=(_,_)=>{if(health.IsVisible)Check();};
        Check();

        var report=(TextBox)diagnostics["report"];
        report.MinHeight=120;report.MaxHeight=180;report.FontFamily=new FontFamily("Consolas");report.FontSize=12;
        Identified(report,"report","Private diagnostics report preview");
        var refresh=Identified((Button)diagnostics["refresh"],"refresh","Refresh diagnostics preview");
        var copy=Identified((Button)diagnostics["copy"],"copy","Copy diagnostics report");
        var export=Identified((Button)diagnostics["export"],"export","Export diagnostics report");
        refresh.Content=UI.Caption("Refresh¦action",12);copy.Content=UI.Caption("Copy¦action",12);export.Content=UI.Caption("Save the report to a file¦app",12);
        Pill(refresh,false);Pill(copy,false);Pill(export,true);
        var buttons=new DockPanel{LastChildFill=false,Margin=new(0,10,0,0)};
        DockPanel.SetDock(export,Dock.Right);buttons.Children.Add(export);buttons.Children.Add(Side(refresh,copy));
        // Mockup 32 shows the report in plain lines. They are made from what is true now; the file holds the full report.
        report.Visibility=Visibility.Collapsed;
        var crashed=CrashReports.Latest(app.Store.DirectoryPath);
        var said=new StackPanel();
        foreach(string line in new[]
        {
            Localization.Format("MayBi {0} · Windows {1} · {2}¦report",OfficialUpdates.InstalledVersion,Environment.OSVersion.Version.Build>=22000?11:10,
                System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant()),
            Localization.Text(app.FinderWidgets?.NetworkServiceState is {ServiceInstalled:true}?"MayBi service: installed¦report":"MayBi service: not installed¦report"),
            crashed==null?Localization.Text("No crashes¦report"):Localization.Format("Last crash: {0}¦report",crashed.LastWriteTime.ToString("d MMMM",Localization.DisplayCulture))
        })
        {
            var text=UI.Text(line,12,SettingsTheme.Bone);text.FontFamily=new FontFamily("Consolas");text.Margin=new(0,2,0,2);said.Children.Add(text);
        }
        var box=new Border{Child=said,Padding=new(14,10,14,10),CornerRadius=new(12),Background=SettingsTheme.IconSurface,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1)};
        var more=UI.Caption("The saved and copied report is more detailed: technical facts in full.¦report",12,SettingsTheme.Quiet);more.Margin=new(0,8,0,0);
        var journal=PageCard("Report to send¦app",CardBlock("What goes into the report","No files, passwords or keys. It is never sent by itself.",new StackPanel{Children={box,more,report,buttons}}));

        var latest=CrashReports.Latest(app.Store.DirectoryPath);
        var crashes=Identified((Button)diagnostics["crashes"],"crashes","Crash reports");
        var crashCopy=Identified((Button)diagnostics["crashCopy"],"crashCopy","Copy latest crash report");
        crashes.Content=UI.Caption("Open folder",12);crashCopy.Content=UI.Caption("Copy the latest¦app",12);
        Pill(crashes,false);Pill(crashCopy,false);
        var recovery=UI.Caption(GeneralRecoveryHelp,12.5,SettingsTheme.Quiet);recovery.Visibility=Visibility.Collapsed;recovery.Margin=new(RowTextInset,8,0,0);
        var how=Identified(PagePill("How to do it¦app",()=>recovery.Visibility=recovery.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible),"recover","Storage recovery");
        var failures=PageCard("If something failed¦app",
            CardRow("Crash reports",latest==null?"There have been none.":Localization.Format("The last one: {0}.",latest.LastWriteTime.ToString("d MMMM",Localization.DisplayCulture)),Side(crashes,crashCopy)),
            new StackPanel{Children={CardRow("Storage recovery","If settings are no longer saved.",how),recovery}});

        return new StackPanel{Children={TabPart("Private diagnostics",health,journal,failures)}};
    }

    // ---- Experiments

    private StackPanel ApplicationExperimentsTab()
    {
        var media=GestureSwitch("Open photos, video and audio in MayBi",Draft.LocalMediaRegistrationEnabled,value=>Draft.LocalMediaRegistrationEnabled=value);
        var styler=GestureSwitch("Theme of the Windows Settings app¦app",Draft.SettingsStylerEnabled,value=>Draft.SettingsStylerEnabled=value);
        var off=PagePill("Switch off¦action",()=>{media.IsChecked=false;styler.IsChecked=false;});
        AutomationProperties.SetAutomationId(off,"experiments-off");
        return new StackPanel{Children={TabPart("Experiments",PageCard("Not finished yet¦app",
            CardRow("Open photos, video and audio in MayBi","It may not open every file.",media),
            CardRow("Theme of the Windows Settings app¦app","Some pages can look different.",styler),
            CardRow("Switch all of this off¦app","If something broke after switching it on.",off)))}};
    }
}
