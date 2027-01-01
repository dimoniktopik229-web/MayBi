using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MayBi;

internal sealed class DesktopSetupChoices(Settings settings)
{
    private bool start = settings.StartMenuEnabled;
    private bool dock = settings.MayDockEnabled, library = settings.MayDockLibraryEnabled;
    private bool finder = MayFinderSlotSettings.ActiveSource(settings) != "Hidden";
    private bool finderRight = settings.MayFinderRightCapsuleEnabled;
    private bool stage = settings.MayStageEnabled;
    private readonly HashSet<string> edited = new(StringComparer.Ordinal);

    internal bool Enabled(string id) => id switch
    {
        "start" => start, "dock" => dock && library, "library" => library, "finder" => finder, "finder-right" => finderRight, "stage" => stage,
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    internal string DockDescription => dock == library ? "The app dock and catalogue are enabled together." :
        dock ? "Only MayDock is enabled. This switch changes both settings." :
            "Only the Library setting is enabled. This switch changes both settings.";
    internal bool PreviewEnabled(string id)=>id=="dock"?dock:Enabled(id);

    internal void Set(string id, bool value)
    {
        switch (id)
        {
            case "start": start = value; break;
            case "dock": dock = library = value; break;
            case "finder": finder = value; break;
            case "finder-right": finderRight = value; break;
            case "stage": stage = value; break;
            default: throw new ArgumentOutOfRangeException(nameof(id));
        }
        edited.Add(id);
    }

    internal void Stage(Settings target)
    {
        if (edited.Contains("start")) target.StartMenuEnabled = start;
        if (edited.Contains("dock"))
        {
            target.MayDockEnabled = dock;
            target.MayDockLibraryEnabled = library;
            if(target.MayDockIndependentDisplays)
                foreach(var display in target.MayDockDisplayProfiles)display.MayDockEnabled = dock;
        }
        if (edited.Contains("finder"))
        {
            // The compatibility visibility flag lets the user keep their source in a saved profile.
            if (finder && MayFinderSlotSettings.Normalize(target.MayFinderLeftSlot) == "Hidden")
                MayFinderSlotSettings.Select(target,"Network");
            else
                target.MayFinderTrafficEnabled = finder;
        }
        if (edited.Contains("finder-right")) target.MayFinderRightCapsuleEnabled = finderRight;
        if (edited.Contains("stage"))
        {
            target.MayStageEnabled = stage;
            if(target.MayDockIndependentDisplays)
                foreach(var display in target.MayDockDisplayProfiles)display.MayStageEnabled = stage;
        }
    }

    internal FrameworkElement CreateBoard()
    {
        var grid = new UniformGrid { Columns = 2, Margin = new(-4,3,-4,5) };
        foreach (var (id,name,summary) in new[]
        {
            ("start","MayBi Start","Corner launcher with search and pinned apps."),
            ("dock","MayDock and Library",DockDescription),
            ("finder","MayFinder left capsule","The capsule next to the island and its selected content."),
            ("finder-right","MayFinder right capsule","Show input language, system tray, notifications and quick controls beside the island."),
            ("stage","MayStage","Window thumbnails and groups at the screen edge.")
        })
        {
            var label = UI.Caption(name, 13, SettingsTheme.Bone);
            label.FontWeight = FontWeights.SemiBold;
            var detail = UI.Caption(summary, 11, SettingsTheme.Quiet);
            detail.Margin = new(0,2,0,0);
            var image = QuickSetupWindow.Art(id=="finder-right"?"tile-finder-capsule":"setup-"+id, 47, 38);
            DockPanel.SetDock(image, Dock.Left);
            var content = new DockPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(0,3,7,3) };
            content.Children.Add(image);
            content.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { label, detail } });
            var option = new CheckBox { Content = content, IsChecked = Enabled(id), VerticalContentAlignment = VerticalAlignment.Center };
            UI.LocalizedName(option,name);
            AutomationProperties.SetAutomationId(option,"quick-setup-module:"+id);
            AutomationProperties.SetHelpText(option,detail.Text);
            void StageChoice(object sender,RoutedEventArgs args)
            {
                Set(id,option.IsChecked==true);
                if (id!="dock") return;
                detail.Text = Localization.Text(DockDescription);
                AutomationProperties.SetHelpText(option,detail.Text);
            }
            option.Checked+=StageChoice;
            option.Unchecked+=StageChoice;
            grid.Children.Add(new Border
            {
                Margin = new(4), Padding = new(8,6,8,6), Child = option, CornerRadius = new(14),
                Background = SettingsTheme.Card,
                BorderBrush = SettingsTheme.Line, BorderThickness = new(1)
            });
        }
        return grid;
    }
}

internal sealed class QuickSetupWindow : StableWindow
{
    private enum Step { Modules, Windows, Scenario, Panels, Review }

    private static readonly (string Id,string Name)[] Panels =
    [
        ("media","Music"),("volume","Volume"),("timer","Timer"),("focus","Focus"),("notes","Notes"),("weather","Weather")
    ];
    private static readonly (string Art,string Title,string Detail)[] Scenarios =
    [
        ("work","Work","Focus, timer and notes."),
        ("music","Music","Media panel and sound controls."),
        ("custom","My mix","Choose what appears in the island.")
    ];
    private readonly App app;
    private readonly Settings working;
    private readonly DesktopSetupChoices modules;
    private readonly Dictionary<string,bool> initialWidgets;
    private readonly StackPanel content = new() { Margin = new(22,0,22,16) };
    private readonly TextBlock hint = UI.Caption("",12,SettingsTheme.Quiet);
    private readonly Button back, next;
    private readonly ScrollViewer scroll;
    private Step step;
    private int scenario;
    private string selectedModule="start",selectedWindows="desktopContextMenu";
    private readonly record struct SetupOption(string Id,string Art,string Name,string Detail);

    internal QuickSetupWindow(App app,Settings working,SettingsWindow owner)
    {
        this.app=app;
        this.working=working;
        modules=new(working);
        initialWidgets=working.Widgets.ToDictionary(widget=>widget.Id,widget=>widget.Enabled);
        Owner=owner;
        Title=Localization.Text("Quick setup");
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        WindowStyle=WindowStyle.None;
        ResizeMode=ResizeMode.NoResize;
        ShowInTaskbar=false;
        UseLayoutRounding=true;
        Width=Math.Min(SystemParameters.WorkArea.Width-30,Math.Clamp(owner.ActualWidth-34,480,1010));
        MaxHeight=Math.Max(260,Math.Min(owner.ActualHeight-30,740));
        SizeToContent=SizeToContent.Height;
        Background=SettingsTheme.Void;
        Foreground=SettingsTheme.Bone;
        FontFamily=SettingsTheme.Body;
        Resources.MergedDictionaries.Add(SettingsTheme.ChromeResources());
        Resources[typeof(CheckBox)]=FindResource("SettingsSwitch");
        Resources["SettingsRowHover"]=SettingsTheme.CardRaised;
        Resources["SettingsSwitchLine"]=SettingsTheme.Line;
        Resources["SettingsSwitchHoverLine"]=SettingsTheme.Bone;
        Resources["SettingsKnobLine"]=SettingsTheme.LineSoft;
        if(!Accessibility.HighContrast)
        {
            Resources["TrackFill"]=SettingsTheme.SelectionSurface;
            Resources["SwitchKnob"]=SettingsTheme.Bone;
        }

        var layout=new DockPanel();
        var close=Icons.Button("x",Localization.Text("Close"),Close,false,34);
        close.Content=Icons.Create("x",16,SettingsTheme.Quiet);
        close.Tag=new CornerRadius(10);
        close.Margin=new(0);
        close.Background=SettingsTheme.Void;
        AutomationProperties.SetAutomationId(close,"quick-setup-close");
        DockPanel.SetDock(close,Dock.Right);
        var mark=new Border
        {
            Width=30,Height=30,CornerRadius=new(10),Margin=new(0,0,12,0),
            Background=SettingsTheme.NeutralAccent,Child=Icons.Create("mixer",17,SettingsTheme.NeutralAccentInk)
        };
        DockPanel.SetDock(mark,Dock.Left);
        var title=UI.Caption("Quick setup",23,SettingsTheme.Bone);
        title.FontFamily=SettingsTheme.Display;
        title.FontWeight=FontWeights.Bold;
        AutomationProperties.SetHeadingLevel(title,AutomationHeadingLevel.Level1);
        var header=new DockPanel { Margin=new(22,16,16,10), Children={close,mark,title} };
        DockPanel.SetDock(header,Dock.Top);
        layout.Children.Add(header);

        var cancel=ActionButton("Cancel",Close);
        back=ActionButton("Back",()=>Go(step switch
        {
            Step.Panels=>Step.Scenario, Step.Review=>Step.Panels, _=>Step.Modules
        }));
        AutomationProperties.SetAutomationId(back,"quick-setup-back");
        next=ActionButton("Add to draft",Advance,true);
        next.IsDefault=true;
        AutomationProperties.SetAutomationId(next,"quick-setup-next");
        var actions=new WrapPanel { HorizontalAlignment=HorizontalAlignment.Right,Children={back,cancel,next} };
        var dot=new Border { Width=6,Height=6,CornerRadius=new(3),Background=SettingsTheme.NeutralAccent,Margin=new(0,0,8,0) };
        var note=new DockPanel { VerticalAlignment=VerticalAlignment.Center,Children={dot,hint} };
        var footer=new DockPanel { Margin=new(22,10,22,10) };
        if(Width<700*Accessibility.TextScale)
        {
            DockPanel.SetDock(note,Dock.Top);
            note.Margin=new(0,0,0,6);
            footer.Children.Add(note);
            footer.Children.Add(actions);
        }
        else
        {
            DockPanel.SetDock(actions,Dock.Right);
            footer.Children.Add(actions);
            footer.Children.Add(note);
        }
        var footerFrame=new Border { BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(0,1,0,0),Child=footer };
        DockPanel.SetDock(footerFrame,Dock.Bottom);
        layout.Children.Add(footerFrame);
        scroll=UI.Scroll(content);
        scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
        layout.Children.Add(scroll);
        Content=new Border { BorderBrush=SettingsTheme.Line,BorderThickness=new(1),Child=layout };
        KeyboardNavigation.SetTabNavigation(layout,KeyboardNavigationMode.Cycle);
        PreviewKeyDown+=(_,eventArgs)=>
        {
            if(eventArgs.Key!=Key.Escape)return;
            eventArgs.Handled=true;
            DialogResult=false;
        };
        Go(Step.Modules);
    }

    private static Button ActionButton(string text,Action action,bool primary=false)
    {
        var button=UI.CaptionButton(text,action,primary);
        button.Tag=new CornerRadius(10);
        button.MinHeight=36;
        button.MinWidth=primary?124:76;
        button.Margin=new(6,2,0,2);
        button.Padding=new(16,7,16,7);
        button.FontWeight=FontWeights.SemiBold;
        button.Background=primary?SettingsTheme.NeutralAccent:SettingsTheme.Void;
        button.Foreground=primary?SettingsTheme.NeutralAccentInk:SettingsTheme.Bone;
        if(Accessibility.HighContrast&&!primary)button.BorderThickness=new(1);
        return button;
    }

    internal static BitmapImage LoadArt(string asset)
    {
        var bitmap = new BitmapImage(new Uri("pack://application:,,,/Assets/SettingsNavigation/"+asset+".png"));
        bitmap.Freeze();
        return bitmap;
    }

    internal static Image Art(string asset,double width,double height)
    {
        var image = new Image
        {
            Source=LoadArt(asset),Width=width,Height=height,Stretch=Stretch.Uniform,
            VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,7,0),IsHitTestVisible=false
        };
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
        return image;
    }

    private void Go(Step destination)
    {
        step=destination;
        content.Children.Clear();
        var label=StepHeader();
        if(step==Step.Modules)
        {
            var description=UI.Caption("Choose the modules you want and open a preview to see them in use.",13,SettingsTheme.Quiet);
            description.Margin=new(0,0,0,12);
            content.Children.Add(description);
        }
        switch(step)
        {
            case Step.Modules:
                content.Children.Add(ModuleOptions());
                var links=new WrapPanel();
                links.Children.Add(Link("Island scenarios and widgets","quick-setup-scenarios",Step.Scenario));
                content.Children.Add(links);
                break;
            case Step.Windows: WindowsOptions(); break;
            case Step.Scenario: ScenarioOptions(); break;
            case Step.Panels: PanelOptions(); break;
            case Step.Review: Review(); break;
        }
        scroll.ScrollToTop();
        back.Visibility=step==Step.Modules?Visibility.Collapsed:Visibility.Visible;
        back.Content=Localization.Text(step is Step.Windows or Step.Scenario?"Back to modules":"Back");
        next.Content=Localization.Text(step switch
        {
            Step.Modules=>"Continue to Windows integration",
            Step.Scenario or Step.Panels=>"Next",
            _=>"Add to draft"
        });
        AutomationProperties.SetName(next,next.Content.ToString());
        hint.Text=Localization.Text(step==Step.Modules?"Changes are kept as a draft.":"Then choose Apply in Settings.");
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,()=>{if(IsVisible)label.Focus();});
    }

    private TextBlock StepHeader()
    {
        // The scenario link branches from Modules and skips Windows integration.
        Step[] path=step is Step.Modules or Step.Windows
            ? [Step.Modules,Step.Windows]
            : [Step.Modules,Step.Scenario,Step.Panels,Step.Review];
        var steps=new WrapPanel();
        var current=UI.Caption("",14,SettingsTheme.Bone);
        current.FontWeight=FontWeights.Bold;
        current.Focusable=true;
        KeyboardNavigation.SetIsTabStop(current,false);
        AutomationProperties.SetHeadingLevel(current,AutomationHeadingLevel.Level2);
        AutomationProperties.SetAutomationId(current,"quick-setup-step:"+step.ToString().ToLowerInvariant());
        foreach(var item in path)
        {
            bool active=item==step;
            string name=item switch
            {
                Step.Modules=>"Desktop modules",Step.Windows=>"Windows integration",
                Step.Scenario=>"Choose a scenario",Step.Panels=>"Choose what to keep in the island",_=>"Review your setup"
            };
            var label=active?current:UI.Caption("",14,SettingsTheme.Quiet);
            label.Text=Localization.Text(name);
            var tab=new Grid { Margin=new(0,0,24,0) };
            label.Margin=new(0,4,0,10);
            tab.Children.Add(label);
            if(active)tab.Children.Add(new Border
            {
                Height=3,VerticalAlignment=VerticalAlignment.Bottom,CornerRadius=new(1.5),Background=SettingsTheme.NeutralAccent
            });
            steps.Children.Add(tab);
        }
        content.Children.Add(new Border
        {
            Child=steps,BorderThickness=new(0,0,0,1),BorderBrush=SettingsTheme.LineSoft,Margin=new(0,0,0,14)
        });
        return current;
    }

    private Button Link(string title,string id,Step destination)
    {
        var button=ActionButton(title,()=>Go(destination));
        button.Margin=new(0,4,0,0);
        button.Background=SettingsTheme.Card;
        button.BorderBrush=SettingsTheme.Line;
        button.BorderThickness=new(1);
        AutomationProperties.SetAutomationId(button,id);
        return button;
    }

    private void Advance()
    {
        if(step==Step.Modules){Go(Step.Windows);return;}
        if(step==Step.Scenario){Go(Step.Panels);return;}
        if(step==Step.Panels){Go(Step.Review);return;}
        modules.Stage(working);
        DialogResult=true;
    }

    private void ScenarioOptions()
    {
        var choices=new UniformGrid { Columns=3 };
        for(int i=0;i<Scenarios.Length;i++)
        {
            int index=i;
            var (art,title,detail)=Scenarios[i];
            var label=UI.Caption(title,12,SettingsTheme.Bone);
            label.FontWeight=FontWeights.SemiBold;
            var card=new StackPanel { Children={Art("setup-"+art,64,52),label,UI.Caption(detail,11,SettingsTheme.Quiet)} };
            var button=new RadioButton { Content=card,GroupName="quick-setup-scenario",IsChecked=scenario==i,Margin=new(4),Padding=new(5) };
            UI.LocalizedName(button,title);
            AutomationProperties.SetAutomationId(button,"quick-setup-scenario:"+art);
            button.Click+=(_,_)=>ChooseScenario(index);
            button.Checked+=(_,_)=>ChooseScenario(index);
            choices.Children.Add(button);
        }
        content.Children.Add(choices);
    }

    private void ChooseScenario(int selected)
    {
        scenario=selected;
        foreach(var widget in working.Widgets.Where(widget=>Panels.Any(panel=>panel.Id==widget.Id)))
            widget.Enabled=(scenario,widget.Id) switch
            {
                (0,"focus" or "timer" or "notes")=>true,(0,"media")=>false,
                (1,"media" or "volume")=>true,(1,"focus" or "notes")=>false,
                _=>initialWidgets[widget.Id]
            };
    }

    private void PanelOptions()
    {
        var grid=new UniformGrid { Columns=2 };
        foreach(var (id,name) in Panels)
        {
            var widget=working.Widgets.FirstOrDefault(candidate=>candidate.Id==id);
            if(widget==null)continue;
            var option=Toggle(name,widget.Enabled,value=>widget.Enabled=value);
            option.Content=new StackPanel { Orientation=Orientation.Horizontal, Children={Art("setup-"+id,37,32),UI.Caption(name)} };
            AutomationProperties.SetAutomationId(option,"quick-setup-panel:"+id);
            grid.Children.Add(option);
        }
        content.Children.Add(grid);
    }

    private void Review()
    {
        var names=Panels.Where(panel=>working.Widgets.Any(widget=>widget.Id==panel.Id&&widget.Enabled))
            .Select(panel=>Localization.Text(panel.Name)).ToArray();
        content.Children.Add(Art("setup-"+Scenarios[scenario].Art,68,49));
        content.Children.Add(UI.Caption(Scenarios[scenario].Title,14));
        content.Children.Add(UI.Caption(names.Length>0?"Island panels in this setup":"All panels in this setup are off",12,SettingsTheme.Quiet));
        if(names.Length>0)content.Children.Add(UI.Text(string.Join(" · ",names),12,SettingsTheme.Bone));
    }

    private FrameworkElement ModuleOptions()
    {
        SetupOption[] options=
        [
            new("start","setup-start","MayBi Start","Corner launcher with search and pinned apps."),
            new("dock","setup-dock","MayDock and Library",modules.DockDescription),
            new("finder","setup-finder","MayFinder left capsule","The capsule next to the island and its selected content."),
            new("finder-right","tile-finder-capsule","MayFinder right capsule","Show input language, system tray, notifications and quick controls beside the island."),
            new("stage","setup-stage","MayStage","Window thumbnails and groups at the screen edge.")
        ];
        var cards=new StackPanel();
        var shell=PreviewPanel("module");
        var actions=new List<(Button Button,string Id)>();
        string Name(string id)=>id switch{"dock"=>"MayDock","library"=>"Application library",_=>options.First(option=>option.Id==id).Name};
        void Select(string id)
        {
            selectedModule=id;
            var sample=working.CopyForPreview();
            modules.Stage(sample);
            var example=QuickSetupModulePreviews.Create(id,sample);
            var status=modules.PreviewEnabled(id)?"On after Apply":"Off after Apply";
            FillPreview(shell,Name(id),status,example);
            UpdateSelection(actions,id);
        }
        foreach(var option in options)
        {
            var (card,links,detail,toggle)=OptionCard(option,"module",modules.Enabled(option.Id),value=>
            {
                modules.Set(option.Id,value);
                Select(selectedModule);
            });
            if(option.Id=="dock")
            {
                RoutedEventHandler update=(_,_)=>
                {
                    detail.Text=Localization.Text(modules.DockDescription);
                    AutomationProperties.SetHelpText(toggle,detail.Text);
                };
                toggle.Checked+=update;
                toggle.Unchecked+=update;
                links.Children.Add(PreviewAction("MayDock","module","dock",Select,actions));
                links.Children.Add(PreviewAction("Application library","module","library",Select,actions));
            }
            else links.Children.Add(PreviewAction("View preview","module",option.Id,Select,actions,option.Name));
            cards.Children.Add(card);
        }
        Select(selectedModule);
        return PreviewWorkspace(cards,shell);
    }

    private void WindowsOptions()
    {
        var intro=UI.Caption("Choose which Windows actions MayBi should handle. Compare each option before applying it.",13,SettingsTheme.Quiet);
        intro.Margin=new(0,0,0,12);content.Children.Add(intro);
        var options=new List<(SetupOption Option,Func<bool> IsEnabled,Action<bool> Change)>
        {
            (new("desktopContextMenu","setup-windows-menu","MayBi desktop context menu","Right-click an empty desktop area to open MayBi's menu. Shift+right-click opens the Windows menu."),
                ()=>working.DesktopContextMenuEnabled,value=>working.DesktopContextMenuEnabled=value),
            (new("windowsTaskbars","tile-windows-taskbar","Allow hiding Windows taskbars","Taskbars hide only after the recovery shortcut is registered. Disabling this option or quitting MayBi restores them."),
                ()=>working.WindowsTaskbarHideEnabled,value=>working.WindowsTaskbarHideEnabled=value),
            (new("dockTaskbar","tile-dock-windows-links","Keep clear of Windows taskbar","Keep MayDock inside the working area when an original taskbar is visible."),
                ()=>working.MayDockRespectTaskbar,value=>working.MayDockRespectTaskbar=value),
            (new("winStart","tile-island-hotkey","Win opens MayBi Start","When MayBi Start is enabled: Win opens MayBi Start; Ctrl+Win opens Windows Start."),
                ()=>working.StartMenuWinKey,value=>working.StartMenuWinKey=value),
            (new("volumeKeys","setup-volume","Use MayBi for standard volume keys","Volume and mute keys show the selected MayBi indicator when audio feedback is available."),
                ()=>working.ReplaceSystemVolumeKeys,value=>working.ReplaceSystemVolumeKeys=value),
            (new("mediaRegistration","tile-media-sources","Offer MayBi for photo, video and audio files","After setup, choose the formats MayBi should open in Windows Default apps."),
                ()=>working.LocalMediaRegistrationEnabled,value=>working.LocalMediaRegistrationEnabled=value)
        };
        if(app.CanEnableExplorerReplacement||app.DiagnosticMode||working.ExplorerReplacementEnabled)
            options.Insert(4,(new("explorerReplacement","setup-windows-explorer","Use the selected file manager in Windows","Open folders, drives and Win+E with the selected file manager."),
                ()=>working.ExplorerReplacementEnabled,value=>
                {
                    working.ExplorerReplacementEnabled=value;
                    if(value)working.ExplorerStyleEnabled=false;
                }));
        var cards=new StackPanel();
        var shell=PreviewPanel("windows");
        var actions=new List<(Button Button,string Id)>();
        void Select(string id)
        {
            selectedWindows=id;
            var current=options.First(entry=>entry.Option.Id==id);
            var sample=working.CopyForPreview();
            modules.Stage(sample);
            FillPreview(shell,current.Option.Name,current.IsEnabled()?"On after Apply":"Off after Apply",
                SettingsWindow.QuickSetupWindowsPreview(id,app.Settings,sample,app.WindowsShell?.Hidden==true,app));
            UpdateSelection(actions,id);
        }
        foreach(var (option,isEnabled,change) in options)
        {
            var (card,links,_,_)=OptionCard(option,"windows",isEnabled(),value=>{change(value);Select(option.Id);});
            links.Children.Add(PreviewAction("Compare","windows",option.Id,Select,actions,option.Name));
            cards.Children.Add(card);
        }
        if(!options.Any(entry=>entry.Option.Id==selectedWindows))selectedWindows="desktopContextMenu";
        Select(selectedWindows);
        content.Children.Add(PreviewWorkspace(cards,shell));
    }

    private static (Border Card,WrapPanel Links,TextBlock Description,CheckBox Switch) OptionCard(SetupOption option,string area,bool state,Action<bool> change)
    {
        var control=Toggle(option.Name,state,change);
        control.Margin=new(0);
        var title=UI.Caption(option.Name,13,SettingsTheme.Bone);
        title.FontWeight=FontWeights.SemiBold;
        var detail=UI.Caption(option.Detail,11,SettingsTheme.Quiet);
        detail.Margin=new(0,3,0,0);
        var row=new DockPanel{LastChildFill=true};
        if(!Accessibility.HighContrast)
        {
            var illustration=Art(option.Art,44,37);
            DockPanel.SetDock(illustration,Dock.Left);
            row.Children.Add(illustration);
        }
        row.Children.Add(new StackPanel{VerticalAlignment=VerticalAlignment.Center,Children={title,detail}});
        control.Content=row;
        AutomationProperties.SetAutomationId(control,"quick-setup-"+area+":"+option.Id);
        AutomationProperties.SetHelpText(control,detail.Text);
        var links=new WrapPanel{Margin=new(Accessibility.HighContrast?0:50,4,0,0)};
        var card=Surface(new StackPanel{Children={control,links}},new Thickness(10,7,10,7));
        card.Margin=new(0,0,0,7);
        return(card,links,detail,control);
    }

    private static Border Surface(UIElement content,Thickness padding)=>new()
    {
        Child=content,Padding=padding,CornerRadius=new(10),BorderThickness=new(1),BorderBrush=SettingsTheme.Line,
        Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(MayFinderAppearance.Light?"#FCFBF9":"#242428")
    };

    private static Button PreviewAction(string name,string area,string id,Action<string> select,
        List<(Button Button,string Id)> actions,string? subject=null)
    {
        var button=UI.CaptionButton(name,()=>select(id));
        button.Padding=new(8,3,8,3);button.MinHeight=25;button.Margin=new(0,0,4,0);
        AutomationProperties.SetAutomationId(button,"quick-setup-"+area+"-preview:"+id);
        AutomationProperties.SetName(button,subject==null?Localization.Text(name):Localization.Format("{0} · {1}",Localization.Text(name),Localization.Text(subject)));
        actions.Add((button,id));
        return button;
    }

    private static void UpdateSelection(List<(Button Button,string Id)> actions,string selected)
    {
        foreach(var (button,id) in actions)
        {
            bool active=id==selected;
            button.Background=active?SettingsTheme.SelectionSurface:Brushes.Transparent;
            AutomationProperties.SetItemStatus(button,active?Localization.Text("Selected"):"");
        }
    }

    private static Border PreviewPanel(string area)
    {
        var panel=Surface(new StackPanel(),new Thickness(12));
        panel.VerticalAlignment=VerticalAlignment.Top;
        AutomationProperties.SetAutomationId(panel,"quick-setup-preview-pane:"+area);
        return panel;
    }

    private static void FillPreview(Border panel,string name,string state,FrameworkElement example)
    {
        var preview=(StackPanel)panel.Child;
        preview.Children.Clear();
        var heading=UI.Caption(name,16,SettingsTheme.Bone);heading.FontWeight=FontWeights.SemiBold;
        preview.Children.Add(heading);
        var status=UI.Caption(state,11,SettingsTheme.Quiet);status.Margin=new(0,3,0,9);
        preview.Children.Add(status);
        if(AutomationProperties.GetAutomationId(panel)=="quick-setup-preview-pane:module")
            preview.Children.Add(new Viewbox
            {
                Child=example,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
                MaxHeight=panel.Tag is true?205:390
            });
        else
            preview.Children.Add(example);
    }

    private static Grid PreviewWorkspace(Panel cards,Border preview)
    {
        var grid=new Grid{Children={cards,preview}};
        var left=new ColumnDefinition();var right=new ColumnDefinition();
        grid.ColumnDefinitions.Add(left);grid.ColumnDefinitions.Add(right);
        grid.RowDefinitions.Add(new(){Height=GridLength.Auto});grid.RowDefinitions.Add(new(){Height=GridLength.Auto});
        void Layout(double width)
        {
            bool sideBySide=width>=680;
            left.Width=sideBySide?new GridLength(43,GridUnitType.Star):new GridLength(1,GridUnitType.Star);
            right.Width=sideBySide?new GridLength(57,GridUnitType.Star):new GridLength(0);
            Grid.SetRow(cards,sideBySide?0:1);
            Grid.SetColumn(preview,sideBySide?1:0);
            preview.Margin=sideBySide?new Thickness(12,0,0,0):new Thickness(0,0,0,12);
            preview.Tag=!sideBySide;
            if(((StackPanel)preview.Child).Children.OfType<Viewbox>().LastOrDefault() is {} scene)
                scene.MaxHeight=sideBySide?390:205;
        }
        Layout(0);grid.SizeChanged+=(_,args)=>{if(args.WidthChanged)Layout(args.NewSize.Width);};
        return grid;
    }

    private static CheckBox Toggle(string label,bool state,Action<bool> change)
    {
        var control=new CheckBox { Content=UI.Caption(label,12),IsChecked=state,Margin=new(3,6,3,4) };
        UI.LocalizedName(control,label);
        control.Checked+=(_,_)=>change(true);
        control.Unchecked+=(_,_)=>change(false);
        return control;
    }
}

public sealed partial class SettingsWindow
{
    private void OpenQuickSetup()
    {
        // The dialog below is left only for the diagnostics that still go through it.
        if(!app.DiagnosticMode){app.ShowWelcome();return;}
        var choices=new SettingsDraft(Draft);
        var wizard=new QuickSetupWindow(app,choices.Working,this);
        if(wizard.ShowDialog()!=true||!choices.ApplyTo(Draft))return;
        Save();
        Navigate(current);
        SetSaveFeedback("Setup choices added to the draft.");
    }
}
