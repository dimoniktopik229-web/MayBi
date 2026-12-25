using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal sealed class WelcomeWindow : StableWindow
{
    private readonly App app;
    private readonly StackPanel body=new(){Margin=new(28,20,28,20)};
    private readonly TextBlock progress=UI.Text(Localization.Text(""),12,UI.Muted);
    private readonly TextBlock error=UI.Text(Localization.Text(""),12,UI.Muted);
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
        Background=Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush("#111214");
        Foreground=Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#F3F4F6");
        FontFamily=new FontFamily("Segoe UI Variable, Segoe UI");FontSize=13;
        var layout=new Grid();layout.RowDefinitions.Add(new());layout.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var scroll=UI.Scroll(body);layout.Children.Add(scroll);
        var footer=new WrapPanel{Margin=new(24,12,24,20)};
        var skip=UI.CaptionButton("Skip setup",Skip);footer.Children.Add(skip);
        back=UI.CaptionButton("Back",()=>{step--;Render();});next=UI.CaptionButton("Next",()=>{if(step<3){step++;Render();}else Finish(purpose=="AI");},true);
        footer.Children.Add(back);footer.Children.Add(next);Grid.SetRow(footer,1);layout.Children.Add(footer);
        Content=layout;ThemeInk.Follow(this);Render();
    }

    private void Render()
    {
        body.Children.Clear();progress.Text=Localization.Format("GET STARTED  /  {0} OF 4", step+1);body.Children.Add(progress);
        back.Visibility=step==0?Visibility.Collapsed:Visibility.Visible;
        next.Content=Localization.Text(step==3?(purpose=="AI"?"Continue to AI setup":"Finish setup"):"Next");
        body.Children.Add(UI.Text(step==0?Localization.Text("What brings you here?"):step==1?Localization.Text("Make it yours."):step==2?Localization.Text("Windows integration"):Localization.Text("Your dock is ready."),28));
        if(step==0)
        {
            body.Children.Add(UI.Text(Localization.Text("Choose a starting point. You can change every choice later."),13,UI.Muted));
            foreach(var choice in new[]{("Music","Playback, volume, clock and weather"),("Productivity","Focus, timer, notes, tasks and calendar"),("AI","May Ai voice, clock and notes · connect your provider next"),("Custom","Recommended MayBi setup · keep the complete default experience")})
            {
                var content=new StackPanel();content.Children.Add(UI.Text(Localization.Text(choice.Item1=="Custom"?"Recommended":choice.Item1)+(purpose==choice.Item1?" · "+Localization.Text("Selected"):""),16));var hint=UI.Text(Localization.Text(choice.Item2),12,UI.Muted);hint.Margin=new(0,5,0,0);content.Children.Add(hint);
                var button=UI.CaptionButton(choice.Item1,()=>{purpose=choice.Item1;ChoosePurpose();Render();});button.Content=content;button.Padding=new(16);button.Margin=new(0,10,0,0);button.HorizontalContentAlignment=HorizontalAlignment.Left;button.Background=UI.Brush(purpose==choice.Item1?app.Settings.SelectionFill:app.Settings.ControlFill);body.Children.Add(button);
            }
            body.Children.Add(UI.Text(Localization.Text("Choose a purpose to change widgets, or keep Recommended to use the complete default setup. Microphone listening starts only when you choose it."),12,UI.Muted));
        }
        else if(step==1)
        {
            body.Children.Add(UI.Caption("Desktop modules",16));
            body.Children.Add(desktopModules.CreateBoard());
            body.Children.Add(UI.Text(Localization.Text("Dock position"),16));var edges=new WrapPanel();
            foreach(string side in new[]{"Top","Bottom","Left","Right"})
            {
                var option=new RadioButton{Content=Localization.Text(side),GroupName="Dock position",IsChecked=edge==side,Margin=new(0,10,16,14),Padding=new(6)};
                UI.Named(option,"Dock position: "+side);option.Checked+=(_,_)=>{edge=side;edgeChanged=true;};edges.Children.Add(option);
            }
            body.Children.Add(edges);body.Children.Add(UI.Text(Localization.Text("Your widgets"),16));
            foreach(var choice in app.Settings.Widgets.Where(w=>purpose=="Custom" || widgets[w.Id]))
            {
                var id=choice.Id;var toggle=new CheckBox{Content=Localization.Text(Settings.Names.GetValueOrDefault(id)??id),IsChecked=widgets[id],Margin=new(0,12,0,3),Padding=new(6)};
                UI.Named(toggle,"Enable "+id);toggle.Click+=(_,_)=>{widgets[id]=toggle.IsChecked==true;changedWidgets.Add(id);};body.Children.Add(toggle);
            }
            body.Children.Add(UI.Text(Localization.Text("All widgets remain available in Settings. Weather asks for a city; AI asks for a connection."),12,UI.Muted));
        }
        else if(step==2)
        {
            body.Children.Add(UI.Text(Localization.Text("Choose how MayBi works with Windows. Changes apply only when you finish setup."),13,UI.Muted));
            AddWindowsIntegration(nameof(Settings.DesktopContextMenuEnabled),"MayBi desktop context menu","Right-click an empty desktop area to open MayBi's menu. Shift+right-click opens the Windows menu.");
            AddWindowsIntegration(nameof(Settings.WindowsTaskbarHideEnabled),"Allow hiding Windows taskbars","Taskbars hide only after the recovery shortcut is registered. Disabling this option or quitting MayBi restores them.");
            body.Children.Add(UI.Text(Localization.Format("Recovery shortcut: {0}",app.Settings.WindowsTaskbarHotkeyModifiers+"+"+app.Settings.WindowsTaskbarHotkeyKey),12,UI.Muted));
            AddWindowsIntegration(nameof(Settings.MayDockRespectTaskbar),"Keep clear of Windows taskbar","Keep MayDock inside the working area when an original taskbar is visible.");
            AddWindowsIntegration(nameof(Settings.StartMenuWinKey),"Win opens MayBi Start","When MayBi Start is enabled: Win opens MayBi Start; Ctrl+Win opens Windows Start.");
            if (app.CanEnableExplorerReplacement || app.Settings.ExplorerReplacementEnabled)
                AddWindowsIntegration(nameof(Settings.ExplorerReplacementEnabled), "Use the selected file manager in Windows",
                    "Open folders, drives and Win+E with the selected file manager.");
            AddWindowsIntegration(nameof(Settings.LocalMediaRegistrationEnabled),"Offer MayBi for photo, video and audio files","After setup, choose the formats MayBi should open in Windows Default apps.");
            body.Children.Add(UI.Text(Localization.Text("You can change these choices later in Settings > Windows integration."),12,UI.Muted));
        }
        else
        {
            body.Children.Add(UI.Text(Localization.Text("Click the dock to open your widgets. Hover for a quick look. Right-click the tray icon to open Settings."),14,UI.Muted));
            body.Children.Add(UI.Text(Localization.Text(Localization.Text(Localization.Text(string.Join(" · ",widgets.Where(w=>w.Value).Select(w=>Settings.Names.GetValueOrDefault(w.Key)??w.Key))))),13));
            if(purpose!="AI")body.Children.Add(UI.Card(Localization.Text("AI is optional"),UI.Text(Localization.Text("Connect your own provider or Hermes whenever you're ready. Voice starts only when you choose it."),13,UI.Muted),UI.CaptionButton("Set up AI",()=>Finish(true))));
            body.Children.Add(UI.Text(Localization.Text("Clipboard history: ")+(app.Settings.ClipboardHistory?"On":"Off")+Localization.Text(". Change these in Settings at any time."),12,UI.Muted));
            body.Children.Add(UI.Text(Localization.Text("You can reopen this guide from Settings > General."),12,UI.Muted));
        }
        body.Children.Add(error);
    }

    private void AddWindowsIntegration(string key,string caption,string description)
    {
        var toggle=new CheckBox{Content=Localization.Text(caption),IsChecked=windowsIntegration[key],Margin=new(0,14,0,3),Padding=new(6)};
        if(key==nameof(Settings.LocalMediaRegistrationEnabled))
        {
            var label=UI.Text(Localization.Text(caption),13);
            MediaIntegrationBetaNotice.Append(label,false);
            toggle.Content=label;
        }
        UI.Named(toggle,caption);
        toggle.Click+=(_,_)=>{windowsIntegration[key]=toggle.IsChecked==true;changedWindowsIntegration.Add(key);};
        body.Children.Add(toggle);body.Children.Add(UI.Text(Localization.Text(description),12,UI.Muted));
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
