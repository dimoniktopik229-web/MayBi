using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

namespace MayBi;

internal sealed class WelcomeWindow : StableWindow
{
    private readonly App app;
    private readonly StackPanel body=new(){Margin=new(18,12,18,18)};
    private readonly TextBlock progress=UI.Text("",12,SettingsTheme.Quiet);
    private readonly TextBlock heading=SettingsDialogChrome.Title("");
    private readonly TextBlock error=UI.Text("",12,SettingsTheme.Bone);
    private readonly Button back,next;
    private readonly Dictionary<string,bool> widgets;
    private readonly DesktopSetupChoices desktopModules;
    private readonly HashSet<string> changedWidgets=new();
    private readonly Dictionary<string,bool> windowsIntegration;
    private readonly HashSet<string> changedWindowsIntegration=new();
    private bool edgeChanged;
    private string edge;
    private int step;
    private string purpose="Custom";

    internal WelcomeWindow(App app)
    {
        this.app=app;edge=app.Settings.DockEdge;
        desktopModules=new(app.Settings);
        widgets=app.Settings.Widgets.ToDictionary(w=>w.Id,w=>w.Enabled);
        windowsIntegration=new()
        {
            [nameof(Settings.DesktopContextMenuEnabled)]=app.Settings.DesktopContextMenuEnabled,
            [nameof(Settings.WindowsTaskbarHideEnabled)]=app.Settings.WindowsTaskbarHideEnabled,
            [nameof(Settings.MayDockRespectTaskbar)]=app.Settings.MayDockRespectTaskbar,
            [nameof(Settings.StartMenuWinKey)]=app.Settings.StartMenuWinKey,
            [nameof(Settings.ExplorerReplacementEnabled)]=app.Settings.ExplorerReplacementEnabled,
            [nameof(Settings.LocalMediaRegistrationEnabled)]=app.Settings.LocalMediaRegistrationEnabled
        };
        Title=Localization.Text("Welcome to MayBi");Width=580;Height=620;MinWidth=420;MinHeight=360;
        MaxHeight=SystemParameters.WorkArea.Height;MaxWidth=SystemParameters.WorkArea.Width;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        SettingsDialogChrome.Configure(this);
        FontSize=13;
        Resources[typeof(CheckBox)]=FindResource("SettingsSwitch");
        var layout=new DockPanel();
        progress.Margin=new(0,0,0,3);
        var header=new Border{Padding=new(18,13,18,12),BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(0,0,0,1),
            Child=new StackPanel{Children={progress,heading}}};
        DockPanel.SetDock(header,Dock.Top);
        layout.Children.Add(header);
        var skip=SettingsDialogChrome.ActionButton("Skip setup",Skip);
        back=SettingsDialogChrome.ActionButton("Back",()=>{step--;Render();});
        next=SettingsDialogChrome.ActionButton("Next",()=>{if(step<3){step++;Render();}else Finish(purpose=="AI");},true);
        var footer=SettingsDialogChrome.Footer(new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Children={skip,back,next}});
        DockPanel.SetDock(footer,Dock.Bottom);
        layout.Children.Add(footer);
        layout.Children.Add(UI.Scroll(body));
        Content=layout;ThemeInk.Follow(this);Render();
    }

    private static TextBlock SectionTitle(string caption)
    {
        var title=UI.Caption(caption,15,SettingsTheme.Bone);
        title.FontWeight=FontWeights.Bold;
        title.Margin=new(0,8,0,5);
        AutomationProperties.SetHeadingLevel(title,AutomationHeadingLevel.Level2);
        return title;
    }

    private void Render()
    {
        body.Children.Clear();
        progress.Text=Localization.Format("Step {0} of 4",step+1);
        back.Visibility=step==0?Visibility.Collapsed:Visibility.Visible;
        next.Content=Localization.Text(step==3?(purpose=="AI"?"Continue to AI setup":"Finish setup"):"Next");
        heading.Text=Localization.Text(step switch
        {
            0=>"What brings you here?",1=>"Make it yours.",2=>"Windows integration",_=>"Your dock is ready."
        });
        if(step==0)
        {
            body.Children.Add(UI.Caption("Choose a starting point. You can change every choice later.",13,SettingsTheme.Quiet));
            foreach(var choice in new[]{("Music","Playback, volume, clock and weather"),("Productivity","Focus, timer, notes, tasks and calendar"),("AI","May Ai voice, clock and notes · connect your provider next"),("Custom","Recommended MayBi setup · keep the complete default experience")})
            {
                bool selected=purpose==choice.Item1;
                var title=UI.Caption(choice.Item1=="Custom"?"Recommended":choice.Item1,15,SettingsTheme.Bone);
                if(selected)title.Text+=Localization.Text(" · Selected");
                title.FontWeight=FontWeights.Bold;
                var hint=UI.Caption(choice.Item2,12,SettingsTheme.Quiet);
                hint.Margin=new(0,3,0,0);
                var button=UI.CaptionButton(choice.Item1,()=>{purpose=choice.Item1;ChoosePurpose();Render();});
                button.Content=new StackPanel{Children={title,hint}};
                button.Tag=new CornerRadius(16);
                button.Padding=new(14,11,14,12);
                button.Margin=new(0,8,0,0);
                button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                button.Background=selected&&!Accessibility.HighContrast?SettingsTheme.SelectionSurface:SettingsTheme.Card;
                button.BorderBrush=selected?SettingsTheme.NeutralAccent:SettingsTheme.Line;
                button.BorderThickness=new(selected&&Accessibility.HighContrast?2:1);
                AutomationProperties.SetItemStatus(button,selected?Localization.Text("Selected"):"");
                body.Children.Add(button);
            }
            var note=UI.Caption("Choose a purpose to change widgets, or keep Recommended to use the complete default setup. Microphone listening starts only when you choose it.",12,SettingsTheme.Quiet);
            note.Margin=new(0,12,0,0);
            body.Children.Add(note);
        }
        else if(step==1)
        {
            body.Children.Add(SectionTitle("Desktop modules"));
            var board=desktopModules.CreateBoard();
            if(board is Panel modules)
                foreach(var card in modules.Children.OfType<Border>())
                {
                    card.Background=SettingsTheme.Card;
                    card.CornerRadius=new(14);
                }
            body.Children.Add(board);
            body.Children.Add(SectionTitle("Dock position"));var edges=new WrapPanel();
            foreach(string side in new[]{"Top","Bottom","Left","Right"})
            {
                var option=new RadioButton{Content=Localization.Text(side),Foreground=SettingsTheme.Bone,GroupName="Dock position",IsChecked=edge==side,Margin=new(0,10,16,14),Padding=new(6)};
                UI.Named(option,"Dock position: "+side);option.Checked+=(_,_)=>{edge=side;edgeChanged=true;};edges.Children.Add(option);
            }
            body.Children.Add(edges);body.Children.Add(SectionTitle("Your widgets"));
            foreach(var choice in app.Settings.Widgets.Where(w=>purpose=="Custom" || widgets[w.Id]))
            {
                var id=choice.Id;var toggle=new CheckBox{Content=Localization.Text(Settings.Names.GetValueOrDefault(id)??id),Foreground=SettingsTheme.Bone,IsChecked=widgets[id],Margin=new(0,1,0,1),Padding=new(6)};
                UI.Named(toggle,"Enable "+id);toggle.Click+=(_,_)=>{widgets[id]=toggle.IsChecked==true;changedWidgets.Add(id);};body.Children.Add(toggle);
            }
            body.Children.Add(UI.Caption("All widgets remain available in Settings. Weather asks for a city; AI asks for a connection.",12,SettingsTheme.Quiet));
        }
        else if(step==2)
        {
            body.Children.Add(UI.Caption("Choose how MayBi works with Windows. Changes apply only when you finish setup.",13,SettingsTheme.Quiet));
            AddWindowsIntegration(nameof(Settings.DesktopContextMenuEnabled),"MayBi desktop context menu","Right-click an empty desktop area to open MayBi's menu. Shift+right-click opens the Windows menu.");
            AddWindowsIntegration(nameof(Settings.WindowsTaskbarHideEnabled),"Allow hiding Windows taskbars","Taskbars hide only after the recovery shortcut is registered. Disabling this option or quitting MayBi restores them.");
            body.Children.Add(UI.Text(Localization.Format("Recovery shortcut: {0}",app.Settings.WindowsTaskbarHotkeyModifiers+"+"+app.Settings.WindowsTaskbarHotkeyKey),12,SettingsTheme.Quiet));
            AddWindowsIntegration(nameof(Settings.MayDockRespectTaskbar),"Keep clear of Windows taskbar","Keep MayDock inside the working area when an original taskbar is visible.");
            AddWindowsIntegration(nameof(Settings.StartMenuWinKey),"Win opens MayBi Start","When MayBi Start is enabled: Win opens MayBi Start; Ctrl+Win opens Windows Start.");
            if (app.CanEnableExplorerReplacement || app.Settings.ExplorerReplacementEnabled)
                AddWindowsIntegration(nameof(Settings.ExplorerReplacementEnabled), "Use the selected file manager in Windows",
                    "Open folders, drives and Win+E with the selected file manager.");
            AddWindowsIntegration(nameof(Settings.LocalMediaRegistrationEnabled),"Offer MayBi for photo, video and audio files","After setup, choose the formats MayBi should open in Windows Default apps.");
            body.Children.Add(UI.Caption("You can change these choices later in Settings > Windows integration.",12,SettingsTheme.Quiet));
        }
        else
        {
            body.Children.Add(UI.Caption("Click the dock to open your widgets. Hover for a quick look. Right-click the tray icon to open Settings.",14,SettingsTheme.Quiet));
            var names=widgets.Where(w=>w.Value).Select(w=>Localization.Text(Settings.Names.GetValueOrDefault(w.Key)??w.Key));
            var summary=UI.Text(string.Join(" · ",names),13,SettingsTheme.Bone);
            summary.Margin=new(0,8,0,14);
            body.Children.Add(summary);
            if(purpose!="AI")body.Children.Add(UI.Card(null,SectionTitle("AI is optional"),
                UI.Caption("Connect your own provider or Hermes whenever you're ready. Voice starts only when you choose it.",13,SettingsTheme.Quiet),
                SettingsDialogChrome.ActionButton("Set up AI",()=>Finish(true))));
            body.Children.Add(UI.Text(Localization.Text("Clipboard history: ")+Localization.Text(app.Settings.ClipboardHistory?"On":"Off")+Localization.Text(". Change these in Settings at any time."),12,SettingsTheme.Quiet));
            body.Children.Add(UI.Caption("You can reopen this guide from Settings > General.",12,SettingsTheme.Quiet));
        }
        body.Children.Add(error);
    }

    private void AddWindowsIntegration(string key,string caption,string description)
    {
        var label=UI.Caption(caption,13,SettingsTheme.Bone);
        label.FontWeight=FontWeights.Bold;
        var toggle=new CheckBox{Content=label,Foreground=SettingsTheme.Bone,IsChecked=windowsIntegration[key]};
        if(key==nameof(Settings.LocalMediaRegistrationEnabled))
        {
            MediaIntegrationBetaNotice.Append(label,MayFinderAppearance.Light);
            if(label.Inlines.LastInline is { } warning)warning.Foreground=SettingsTheme.Bone;
        }
        UI.Named(toggle,caption);
        toggle.Click+=(_,_)=>{windowsIntegration[key]=toggle.IsChecked==true;changedWindowsIntegration.Add(key);};
        body.Children.Add(new Border
        {
            CornerRadius=new(14),Padding=new(14,4,14,12),Margin=new(0,8,0,0),
            BorderThickness=new(1),BorderBrush=SettingsTheme.LineSoft,Background=SettingsTheme.Card,
            Child=new StackPanel{Children={toggle,UI.Caption(description,12,SettingsTheme.Quiet)}}
        });
    }

    private void ApplyWindowsIntegration(Settings target)
    {
        // Only explicitly changed choices are applied; reopening setup preserves existing preferences.
        foreach(string key in changedWindowsIntegration)
        {
            bool value=windowsIntegration[key];
            switch(key)
            {
                case nameof(Settings.DesktopContextMenuEnabled):target.DesktopContextMenuEnabled=value;break;
                case nameof(Settings.WindowsTaskbarHideEnabled):target.WindowsTaskbarHideEnabled=value;break;
                case nameof(Settings.MayDockRespectTaskbar):target.MayDockRespectTaskbar=value;break;
                case nameof(Settings.StartMenuWinKey):target.StartMenuWinKey=value;break;
                case nameof(Settings.ExplorerReplacementEnabled):
                    target.ExplorerReplacementEnabled = value;
                    if (value) target.ExplorerStyleEnabled = false;
                    break;
                case nameof(Settings.LocalMediaRegistrationEnabled):target.LocalMediaRegistrationEnabled=value;break;
            }
        }
    }

    private void ChoosePurpose()
    {
        if(purpose=="Custom"){foreach(var widget in app.Settings.Widgets)widgets[widget.Id]=widget.Enabled;changedWidgets.Clear();return;}
        string[] enabled=purpose switch
        {
            "Music"=>new[]{"media","volume","clock","weather"},
            "Productivity"=>new[]{"timer","focus","clock","notes","tasks","calendar"},
            _=>new[]{"voice","clock","notes"}
        };
        foreach(string id in widgets.Keys.ToArray()){widgets[id]=enabled.Contains(id);changedWidgets.Add(id);}
    }
    private bool MarkComplete()
    {
        try{WelcomeSetup.Complete(app.Store);return true;}
        catch(Exception ex){app.Store.Log(ex);error.Text=Localization.Text("Could not save setup. Check your settings folder and try again.");return false;}
    }

    private void Skip(){if(MarkComplete())Close();}

    private void Finish(bool setupAi)
    {
        // Normalize a detached copy so a failed write cannot change live preferences.
        Settings candidate;
        try
        {
            candidate=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(app.Settings))!;
            if(edgeChanged)candidate.DockEdge=edge;
            foreach(var widget in candidate.Widgets)if(changedWidgets.Contains(widget.Id))widget.Enabled=widgets[widget.Id];
            if(purpose!="Custom")candidate.HoverFollowsWidgets=true;
            desktopModules.Stage(candidate);
            ApplyWindowsIntegration(candidate);
            if (!app.ConfirmExplorerReplacement(this, candidate.ExplorerReplacementEnabled)) return;
            candidate.Normalize();
            app.PersistExplorerRouting(candidate, () => app.Store.Save("settings", candidate));
        }
        catch(Exception ex)
        {
            app.Store.Log(ex);error.Text=Localization.Text("Could not save your choices. Your previous settings are unchanged.");return;
        }
        ApplyWindowsIntegration(app.Settings);
        desktopModules.Stage(app.Settings);
        app.Settings.DockEdge=candidate.DockEdge;app.Settings.HoverFollowsWidgets=candidate.HoverFollowsWidgets;
        // Open Settings controls retain these objects; update their saved values in place.
        foreach(var widget in app.Settings.Widgets)if(candidate.Widgets.FirstOrDefault(w=>w.Id==widget.Id) is {} savedWidget)widget.Enabled=savedWidget.Enabled;
        foreach(var tool in app.Settings.Tools)if(candidate.Tools.FirstOrDefault(t=>t.Id==tool.Id) is {} savedTool)tool.Enabled=savedTool.Enabled;
        app.ChangeSettings();if(!MarkComplete())return;Close();if(setupAi)app.ShowAssistantProviders();
    }
}
