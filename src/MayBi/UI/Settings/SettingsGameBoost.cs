using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Game mode on the Performance page: one switch per Windows extra MayBi turns off while a game is in front.
public sealed partial class SettingsWindow
{
    // A property, not a field: PerformanceGroups in another file reads it during static initialization.
    private static GeneralGroup[] GameBoostGroups =>
    [
        new("Game mode","Game mode","While a game is in front, MayBi turns off what costs frames and puts it all back afterwards.","gamepad","motion-performance",
        [
            new("boost","Game mode","Starts a few seconds after a game comes to the front and ends when you leave it. Fullscreen video only hides MayBi.","gamepad"),
            new("boostScope","Start for","Any game MayBi recognises, or only the games in your list.","nav-launch"),
            new("boostGames","My games","Games that always start game mode, even in a window.","gamepad"),
            new("boostNever","Never start for","Apps that never start game mode, even in fullscreen. Browsers and players are here from the start.","x"),
            new("boostNotice","Show in the island","After the game, a short note says what was put back.","bell"),
            new("boostGameMode","Windows Game Mode","Lets Windows give the game the processor first.","gamepad"),
            new("boostRecording","No background recording","Stops Xbox Game Bar from recording the last minutes in the background.","settings-capture"),
            new("boostPower","High performance power plan","Switches the power plan while you play and returns your own plan after.","power"),
            new("boostQuiet","Do not disturb","Holds Windows notifications until the game ends.","bell"),
            new("boostPriority","High priority for the game","Gives the game process high priority.","settings-cpu"),
            new("boostMotion","Stop MayBi motion","Pauses MayBi live wallpapers, spectrum and animations.","sparkles")
        ]),
        new("Lighter Windows","Lighter Windows","Visual extras Windows draws over every frame.","eye","effects",
        [
            new("boostTransparency","No transparency and animations","Turns off Windows transparency and window animations.","layers"),
            new("boostPointer","Raw mouse aim","Turns off Enhance pointer precision so aim follows your hand.","mouse"),
            new("boostOneDrive","Pause OneDrive","Closes OneDrive sync and opens it again after the game.","downloads")
        ]),
        new("Background work","Background work","Work that takes disk and memory from the game. Some items need MayBi to run as administrator.","settings-ram","rendering",
        [
            new("boostIndexing","Pause search indexing","Stops Windows Search indexing while you play.","search"),
            new("boostUpdates","Pause Windows Update","Stops Windows Update downloads while you play.","restart"),
            new("boostStandby","Clear standby memory","Frees cached memory once before the game.","settings-ram"),
            new("boostApps","Close chosen apps","Closes the apps you list and opens them again after the game.","x")
        ])
    ];

    private void AddGameBoostEditors(Dictionary<string,FrameworkElement> editors)
    {
        editors["boost"]=GeneralSwitch(Draft.GameBoostEnabled,value=>Draft.GameBoostEnabled=value);
        editors["boostScope"]=IllustratedChoice(new[]{("Any","Any recognised game"),("Mine","Only my games")},Draft.GameBoostScope,value=>Draft.GameBoostScope=value);
        editors["boostGames"]=GameListEditor(()=>Draft.GameBoostGames,"Add game","Remove game","game-boost-add-game");
        editors["boostNever"]=GameListEditor(()=>Draft.GameBoostNever,"Add app","Remove app","game-boost-add-never");
        editors["boostNotice"]=GeneralSwitch(Draft.GameBoostIslandNotice,value=>Draft.GameBoostIslandNotice=value);
        editors["boostGameMode"]=GeneralSwitch(Draft.GameBoostWindowsGameMode,value=>Draft.GameBoostWindowsGameMode=value);
        editors["boostRecording"]=GeneralSwitch(Draft.GameBoostNoBackgroundRecording,value=>Draft.GameBoostNoBackgroundRecording=value);
        editors["boostPower"]=GeneralSwitch(Draft.GameBoostHighPerformancePower,value=>Draft.GameBoostHighPerformancePower=value);
        editors["boostQuiet"]=GeneralSwitch(Draft.GameBoostDoNotDisturb,value=>Draft.GameBoostDoNotDisturb=value);
        editors["boostPriority"]=GeneralSwitch(Draft.GameBoostHighPriority,value=>Draft.GameBoostHighPriority=value);
        editors["boostMotion"]=GeneralSwitch(Draft.GameBoostStopMayBiMotion,value=>Draft.GameBoostStopMayBiMotion=value);
        editors["boostTransparency"]=GeneralSwitch(Draft.GameBoostNoTransparency,value=>Draft.GameBoostNoTransparency=value);
        editors["boostPointer"]=GeneralSwitch(Draft.GameBoostNoPointerPrecision,value=>Draft.GameBoostNoPointerPrecision=value);
        editors["boostOneDrive"]=GeneralSwitch(Draft.GameBoostPauseOneDrive,value=>Draft.GameBoostPauseOneDrive=value);
        editors["boostIndexing"]=GeneralSwitch(Draft.GameBoostPauseIndexing,value=>Draft.GameBoostPauseIndexing=value);
        editors["boostUpdates"]=GeneralSwitch(Draft.GameBoostPauseUpdates,value=>Draft.GameBoostPauseUpdates=value);
        editors["boostStandby"]=GeneralSwitch(Draft.GameBoostTrimStandby,value=>Draft.GameBoostTrimStandby=value);
        var apps=new TextBox{Text=string.Join(", ",Draft.GameBoostApps),MinWidth=180,MaxWidth=260,MaxLength=600,VerticalContentAlignment=VerticalAlignment.Center};
        AutomationProperties.SetName(apps,Localization.Text("Apps to close, separated by commas"));
        apps.ToolTip=Localization.Text("Apps to close, separated by commas, for example Discord, Steam");
        apps.LostFocus+=(_,_)=>
        {
            var list=GameBoostPolicy.Parse(apps.Text).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if(list.SequenceEqual(Draft.GameBoostApps,StringComparer.OrdinalIgnoreCase))return;
            Draft.GameBoostApps=list;Draft.GameBoostCloseApps=list.Count>0;Save();
        };
        var appsSwitch=GeneralSwitch(Draft.GameBoostCloseApps,value=>Draft.GameBoostCloseApps=value);
        appsSwitch.Margin=new(10,0,0,0);
        editors["boostApps"]=new StackPanel{Orientation=Orientation.Horizontal,Children={apps,appsSwitch}};
    }

    // Chips for each listed app and an Add button with the apps open right now or a file picker.
    // Used for "My games" and for "Never start for".
    private FrameworkElement GameListEditor(Func<List<string>> items,string addLabel,string removeLabel,string automationId)
    {
        var host=new WrapPanel{MaxWidth=300,HorizontalAlignment=HorizontalAlignment.Right};
        void Rebuild()
        {
            host.Children.Clear();
            foreach(string game in items().ToList())
            {
                string name=game;
                var remove=UI.CaptionButton(removeLabel,()=>{items().RemoveAll(g=>g.Equals(name,StringComparison.OrdinalIgnoreCase));Save();Rebuild();});
                remove.Content=Icons.Create("x",10,SettingsTheme.Quiet);
                remove.Padding=new(4,0,2,0);remove.BorderThickness=new(0);remove.Background=Brushes.Transparent;remove.MinHeight=0;
                AutomationProperties.SetName(remove,Localization.Text(removeLabel)+": "+name);
                var chip=new Border{CornerRadius=new(12),Padding=new(10,3,4,4),Margin=new(0,0,6,6),Background=SettingsTheme.IconSurface,BorderBrush=SettingsTheme.Line,BorderThickness=new(.7),
                    Child=new StackPanel{Orientation=Orientation.Horizontal,Children={UI.Caption(name,12,SettingsTheme.Bone),remove}}};
                host.Children.Add(chip);
            }
            var add=UI.CaptionButton(addLabel,()=>{});
            add.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={Icons.Create("plus",12,SettingsTheme.Bone),new TextBlock{Text=Localization.Text(addLabel),Margin=new(6,0,0,0),FontSize=12,Foreground=SettingsTheme.Bone}}};
            add.Padding=new(10,4,12,5);add.Tag=new CornerRadius(12);add.Margin=new(0,0,6,6);
            add.Click+=(_,_)=>
            {
                var menu=new ContextMenu{PlacementTarget=add,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
                void Put(string process)
                {
                    process=GameBoostPolicy.ProcessName(process);
                    var list=items();
                    if(process.Length==0||list.Contains(process,StringComparer.OrdinalIgnoreCase)||list.Count>=64)return;
                    list.Add(process);Save();Rebuild();
                }
                var running=System.Diagnostics.Process.GetProcesses().Where(p=>{try{return p.MainWindowHandle!=IntPtr.Zero&&p.Id!=Environment.ProcessId;}catch(InvalidOperationException){return false;}})
                    .Select(p=>{string n=p.ProcessName;string title;try{title=p.MainWindowTitle;}catch(InvalidOperationException){title="";}p.Dispose();return (n,title);})
                    .Where(x=>GameBoostPolicy.MayClose(x.n,null)&&!items().Contains(x.n,StringComparer.OrdinalIgnoreCase))
                    .DistinctBy(x=>x.n,StringComparer.OrdinalIgnoreCase).OrderBy(x=>x.n,StringComparer.OrdinalIgnoreCase).Take(20).ToList();
                if(running.Count>0)menu.Items.Add(new MenuItem{Header=Localization.Text("Open now"),IsEnabled=false});
                foreach(var (n,title) in running)
                {
                    var item=new MenuItem{Header=title.Length>0?$"{n} — {(title.Length>40?title[..37]+"…":title)}":n};
                    string chosen=n;item.Click+=(_,_)=>Put(chosen);menu.Items.Add(item);
                }
                if(running.Count>0)menu.Items.Add(new Separator());
                string pick=addLabel=="Add game"?"Choose a game file…":"Choose a program file…";
                var browse=new MenuItem{Header=Localization.Text(pick)};
                browse.Click+=(_,_)=>
                {
                    var dialog=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text(pick),Filter=Localization.Text("Programs")+"|*.exe"};
                    if(dialog.ShowDialog(this)==true)Put(dialog.FileName);
                };
                menu.Items.Add(browse);
                menu.IsOpen=true;
            };
            AutomationProperties.SetAutomationId(add,automationId);
            host.Children.Add(add);
        }
        Rebuild();
        return host;
    }

    private static bool IsGameBoostOption(string id)=>id.StartsWith("boost",StringComparison.Ordinal);

    // What a game session will change, in the order it happens; the open row is marked.
    private FrameworkElement BuildGameBoostSample(string id)
    {
        bool admin=App.Current is App && new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent())
            .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        var items=new (string Id,string Title,bool On,bool NeedsAdmin)[]
        {
            ("boostGameMode","Windows Game Mode",Draft.GameBoostWindowsGameMode,false),
            ("boostRecording","No background recording",Draft.GameBoostNoBackgroundRecording,false),
            ("boostPower","High performance power plan",Draft.GameBoostHighPerformancePower,false),
            ("boostQuiet","Do not disturb",Draft.GameBoostDoNotDisturb,false),
            ("boostPriority","High priority for the game",Draft.GameBoostHighPriority,false),
            ("boostMotion","Stop MayBi motion",Draft.GameBoostStopMayBiMotion,false),
            ("boostTransparency","No transparency and animations",Draft.GameBoostNoTransparency,false),
            ("boostPointer","Raw mouse aim",Draft.GameBoostNoPointerPrecision,false),
            ("boostOneDrive","Pause OneDrive",Draft.GameBoostPauseOneDrive,false),
            ("boostIndexing","Pause search indexing",Draft.GameBoostPauseIndexing,true),
            ("boostUpdates","Pause Windows Update",Draft.GameBoostPauseUpdates,true),
            ("boostStandby","Clear standby memory",Draft.GameBoostTrimStandby,true),
            ("boostApps",Draft.GameBoostApps.Count>0?Localization.Text("Close")+" "+string.Join(", ",Draft.GameBoostApps.Take(3)):"Close chosen apps",Draft.GameBoostCloseApps&&Draft.GameBoostApps.Count>0,false)
        };
        int on=Draft.GameBoostEnabled?items.Count(item=>item.On):0;
        var list=new StackPanel();
        var head=new DockPanel{Margin=new(0,0,0,10)};
        var badge=new Border{CornerRadius=new(10),Padding=new(9,3,9,4),Background=Draft.GameBoostEnabled?SettingsTheme.LimeWash:SettingsTheme.IconSurface,
            Child=UI.Caption(Draft.GameBoostEnabled?string.Format(Localization.Text("{0} on"),on):Localization.Text("Off"),11,Draft.GameBoostEnabled?SettingsTheme.Bone:SettingsTheme.Quiet)};
        DockPanel.SetDock(badge,Dock.Right);
        head.Children.Add(badge);
        head.Children.Add(new StackPanel{Children=
        {
            UI.Caption("While you play",15,SettingsTheme.Bone),
            UI.Caption(Draft.GameBoostEnabled?"Everything returns when the game closes.":"Turn on Game mode to use these.",11,SettingsTheme.Quiet)
        }});
        list.Children.Add(head);
        if(app.GameBoost is {} runtime)list.Children.Add(GameBoostStatus(()=>runtime.Session,runtime));
        else if(gameBoostFixture is {} fixture)list.Children.Add(GameBoostStatus(()=>fixture,null));
        foreach(var item in items)
        {
            bool selected=item.Id==id;
            bool blocked=item.On&&item.NeedsAdmin&&!admin;
            var mark=new Border{Width=18,Height=18,CornerRadius=new(9),Margin=new(0,0,10,0),VerticalAlignment=VerticalAlignment.Center,
                Background=item.On&&Draft.GameBoostEnabled&&!blocked?SettingsTheme.Lime:Brushes.Transparent,
                BorderBrush=SettingsTheme.Line,BorderThickness=new(item.On&&Draft.GameBoostEnabled&&!blocked?0:1),
                Child=item.On&&Draft.GameBoostEnabled&&!blocked?new TextBlock{Text="✓",FontSize=11,Foreground=SettingsTheme.LimeInk,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}:null};
            var row=new DockPanel{Margin=new(0,1,0,1)};
            row.Children.Add(mark);
            if(blocked)
            {
                var note=UI.Caption("Needs administrator",10,SettingsTheme.Quiet);
                DockPanel.SetDock(note,Dock.Right);note.VerticalAlignment=VerticalAlignment.Center;
                row.Children.Add(note);
            }
            var title=UI.Caption(item.Title,12,item.On?SettingsTheme.Bone:SettingsTheme.Quiet);
            title.VerticalAlignment=VerticalAlignment.Center;title.TextTrimming=TextTrimming.CharacterEllipsis;
            row.Children.Add(title);
            list.Children.Add(new Border{CornerRadius=new(8),Padding=new(8,5,8,5),Background=selected?SettingsTheme.SelectionSurface:Brushes.Transparent,
                Opacity=Draft.GameBoostEnabled?1:.6,Child=row});
        }
        return new Border{CornerRadius=new(16),Padding=new(16),Background=SettingsTheme.Card,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1),
            MaxWidth=420,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Child=list};
    }

    // What game mode is doing right now, or what the last session put back. Refreshes itself while shown.
    private GameBoostSession? gameBoostFixture;
    // Isolated diagnostics have no game mode runtime; they render a synthetic session instead.
    internal void UseGameBoostDiagnostics(GameBoostSession? session)=>gameBoostFixture=session;

    private static FrameworkElement GameBoostStatus(Func<GameBoostSession?> current,GameBoostRuntime? runtime)
    {
        var host=new ContentControl{Margin=new(0,0,0,10)};
        void Render()
        {
            if(current() is not {} session){host.Content=null;host.Visibility=Visibility.Collapsed;return;}
            host.Visibility=Visibility.Visible;
            bool live=session.Ended==null;
            var body=new StackPanel();
            var top=new StackPanel{Orientation=Orientation.Horizontal};
            top.Children.Add(new Border{Width=8,Height=8,CornerRadius=new(4),Margin=new(0,0,8,0),VerticalAlignment=VerticalAlignment.Center,
                Background=live?SettingsTheme.Lime:SettingsTheme.Quiet});
            top.Children.Add(UI.Caption(live?"Running now":"Last game",11,SettingsTheme.Quiet));
            body.Children.Add(top);
            var name=UI.Text(session.Game,14,SettingsTheme.Bone);
            name.Margin=new(0,4,0,0);name.TextTrimming=TextTrimming.CharacterEllipsis;name.TextWrapping=TextWrapping.NoWrap;
            body.Children.Add(name);
            var facts=new List<string>{Localization.Text(GameBoostRuntime.Explain(session.Reason))};
            facts.Add(GameBoostRuntime.Duration((session.Ended??DateTimeOffset.Now)-session.Started));
            facts.Add(live?string.Format(Localization.Text("{0} changes made"),session.Changes)
                :session.Changes>0?string.Format(Localization.Text("put back {0} changes"),session.Changes):Localization.Text("nothing to put back"));
            body.Children.Add(UI.Text(string.Join(" · ",facts),11,SettingsTheme.Quiet));
            foreach(string note in session.Notes)
            {
                var line=UI.Text(Localization.Text(note),11,SettingsTheme.Quiet);
                line.Margin=new(0,4,0,0);
                body.Children.Add(line);
            }
            host.Content=new Border{CornerRadius=new(12),Padding=new(12,10,12,10),Background=live?SettingsTheme.LimeWash:SettingsTheme.IconSurface,Child=body};
        }
        var tick=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(30)};
        tick.Tick+=(_,_)=>Render();
        void Changed()=>host.Dispatcher.BeginInvoke(new Action(Render));
        host.Loaded+=(_,_)=>{if(runtime!=null)runtime.SessionChanged+=Changed;tick.Start();Render();};
        host.Unloaded+=(_,_)=>{if(runtime!=null)runtime.SessionChanged-=Changed;tick.Stop();};
        Render();
        return host;
    }
}
