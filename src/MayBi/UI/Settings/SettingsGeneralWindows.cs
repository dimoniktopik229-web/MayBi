using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void AddGeneralWindowsControls(Dictionary<string,Control> controls,Dictionary<string,FrameworkElement> supplements)
    {
        controls["windowsTaskbars"]=GeneralSwitch(Draft.WindowsTaskbarHideEnabled,value=>Draft.WindowsTaskbarHideEnabled=value);
        controls["dockTaskbar"]=GeneralSwitch(Draft.MayDockRespectTaskbar,value=>Draft.MayDockRespectTaskbar=value);
        controls["winStart"]=GeneralSwitch(Draft.StartMenuWinKey,value=>Draft.StartMenuWinKey=value);
        controls["desktopContextMenu"]=GeneralSwitch(Draft.DesktopContextMenuEnabled,value=>Draft.DesktopContextMenuEnabled=value);
        controls["mediaRegistration"]=GeneralSwitch(Draft.LocalMediaRegistrationEnabled,value=>Draft.LocalMediaRegistrationEnabled=value);
        controls["mediaExpanded"]=GeneralSwitch(Draft.LocalMediaStartExpanded,value=>Draft.LocalMediaStartExpanded=value);
        controls["mediaPinned"]=GeneralSwitch(Draft.LocalMediaKeepOnTop,value=>Draft.LocalMediaKeepOnTop=value);
        controls["mediaAutoPlay"]=GeneralSwitch(Draft.LocalMediaAutoPlay,value=>Draft.LocalMediaAutoPlay=value);
        var mediaDefaults=GeneralAction("Default apps for media","Open Windows settings",()=>
        {
            if(app.DiagnosticMode||!app.Settings.LocalMediaRegistrationEnabled)return;
            try{LocalMediaRegistration.OpenDefaults();}
            catch(Exception ex){app.Store.Log(ex);app.Notify(Localization.Text("Default apps for media"),Localization.Text("Could not open Windows settings."));}
        });
        void UpdateMediaDefaults()=>mediaDefaults.IsEnabled=!app.DiagnosticMode&&app.Settings.LocalMediaRegistrationEnabled
            && Environment.ProcessPath is string executable&&OfficialUpdates.IsAutomaticInstallPath(executable);
        mediaDefaults.Loaded+=(_,_)=>{app.SettingsChanged+=UpdateMediaDefaults;UpdateMediaDefaults();};
        mediaDefaults.Unloaded+=(_,_)=>app.SettingsChanged-=UpdateMediaDefaults;
        UpdateMediaDefaults();
        controls["mediaDefaults"]=mediaDefaults;

        // These two buttons act on the committed state. Editing the permission
        // only creates a draft; it cannot register a shortcut or hide a taskbar.
        bool CanToggle()=>!app.DiagnosticMode&&app.Settings.WindowsTaskbarHideEnabled&&app.WindowsShell?.ShortcutRegistered==true;
        var toggle=GeneralAction("Hide / show Windows taskbars","Hide / show",()=>
        {
            if(CanToggle())app.WindowsShell?.Toggle();
        });
        var restore=GeneralAction("Restore Windows taskbars","Restore now",()=>
        {
            if(!app.DiagnosticMode)app.WindowsShell?.Restore();
        });
        controls["windowsTaskbarToggle"]=toggle;
        controls["windowsTaskbarRestore"]=restore;
        var status=UI.Caption("",11,SettingsTheme.Quiet);
        AutomationProperties.SetAutomationId(status,"general-windows-status");
        Accessibility.Live(status);
        supplements["windowsTaskbars"]=status;
        void Update()
        {
            string text=app.DiagnosticMode?Localization.Text("Windows shell changes are disabled in diagnostics."):
                Localization.Text(app.WindowsShell?.Status??"Windows taskbars are visible");
            string shortcut=app.Settings.WindowsTaskbarHotkeyModifiers+"+"+app.Settings.WindowsTaskbarHotkeyKey;
            status.Text=text+" · "+Localization.Format("Recovery shortcut: {0}",shortcut);
            toggle.IsEnabled=CanToggle();
            // Recovery remains available even when the saved permission is off.
            restore.IsEnabled=!app.DiagnosticMode&&app.WindowsShell!=null;
        }
        status.Loaded+=(_,_)=>
        {
            if(app.WindowsShell!=null)app.WindowsShell.Changed+=Update;
            Update();
        };
        status.Unloaded+=(_,_)=>
        {
            if(app.WindowsShell!=null)app.WindowsShell.Changed-=Update;
        };
        Update();
    }

    private FrameworkElement GeneralWindowsPreview(string id)
    {
        var s=Draft;
        string state=id switch
        {
            "windowsTaskbars"=>s.WindowsTaskbarHideEnabled?"Hide after Apply and shortcut registration":"Keep original taskbars visible",
            "dockTaskbar"=>s.MayDockRespectTaskbar?"MayDock stays above the visible taskbar":"MayDock can extend into the taskbar area",
            "winStart"=>!s.StartMenuEnabled?"MayBi Start is disabled; Win opens Windows Start":s.StartMenuWinKey?"Win → MayBi Start · Ctrl+Win → Windows Start":"Win → Windows Start",
            "windowsTaskbarToggle"=>"Toggle the original taskbars now",
            _=>"Return the original taskbars now"
        };
        FrameworkElement content=id switch
        {
            "windowsTaskbars"=>GeneralCompare(id,"Visible taskbars",GeneralWindowsDesktop(true,true,false),
                s.WindowsTaskbarHideEnabled?"After Apply and shortcut registration":"After Apply",GeneralWindowsDesktop(!s.WindowsTaskbarHideEnabled,true,false)),
            "dockTaskbar"=>GeneralCompare(id,"Taskbar area can overlap",GeneralWindowsDesktop(true,false,false),
                s.MayDockRespectTaskbar?"Selected: keep clear":"Selected: allow overlap",GeneralWindowsDesktop(true,s.MayDockRespectTaskbar,false)),
            "winStart"=>GeneralWindowsDesktop(true,true,true,s.StartMenuEnabled&&s.StartMenuWinKey),
            "windowsTaskbarToggle"=>GeneralCompare(id,"Visible taskbars",GeneralWindowsDesktop(true,true,false),"Hidden taskbars",GeneralWindowsDesktop(false,true,false)),
            _=>GeneralCompare(id,"Hidden taskbars",GeneralWindowsDesktop(false,true,false),"Restored taskbars",GeneralWindowsDesktop(true,true,false))
        };
        var body=new StackPanel();
        var label=GeneralCaption(state,12,SettingsTheme.Bone,true);
        AutomationProperties.SetAutomationId(label,"general-windows-state:"+id);
        body.Children.Add(label);
        content.Margin=new(0,8,0,0);
        body.Children.Add(content);
        if(id is "windowsTaskbars" or "windowsTaskbarToggle" or "windowsTaskbarRestore")
        {
            var shortcut=GeneralCaption(Localization.Format("Recovery shortcut: {0}",s.WindowsTaskbarHotkeyModifiers+"+"+s.WindowsTaskbarHotkeyKey),11,SettingsTheme.Quiet);
            shortcut.Margin=new(0,7,0,0);
            body.Children.Add(shortcut);
        }
        return body;
    }

    // A static specimen only. It never calls shell APIs, sends keys, or opens Start.
    private static FrameworkElement GeneralWindowsDesktop(bool taskbarVisible,bool keepClear,bool showStart,bool maybiStart=false)
    {
        var desktop=new Canvas{Width=288,Height=148,ClipToBounds=true};
        var island=GeneralInset(GeneralCaption("MayBi",10));
        island.Width=86;island.Height=23;island.Padding=new(7,3,7,3);island.CornerRadius=new(0,0,10,10);
        Canvas.SetLeft(island,101);Canvas.SetTop(island,0);desktop.Children.Add(island);

        if(showStart)
        {
            var start=new StackPanel();
            start.Children.Add(GeneralCaption(maybiStart?"MayBi Start":"Windows Start",12,SettingsTheme.Bone,true));
            var apps=new UniformGrid{Columns=4,Margin=new(0,8,0,0)};
            foreach(var glyph in new[]{"folder","music","clock","version"})apps.Children.Add(GeneralGlyph(glyph,17,SettingsTheme.Bone));
            start.Children.Add(apps);
            var panel=GeneralInset(start);panel.Width=202;panel.Height=76;panel.Padding=new(10);
            Canvas.SetLeft(panel,43);Canvas.SetTop(panel,33);desktop.Children.Add(panel);
        }
        else
        {
            var window=GeneralInset(GeneralCaptionWithGlyph("folder",GeneralCaption("File Explorer",10),12));
            window.Width=158;window.Height=45;window.Padding=new(9);Canvas.SetLeft(window,65);Canvas.SetTop(window,37);desktop.Children.Add(window);
        }

        if(taskbarVisible)
        {
            var rail=new Border{Width=288,Height=24,Background=SettingsTheme.FloatingSurface,BorderBrush=SettingsTheme.Line,BorderThickness=new(0,1,0,0)};
            var icons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            foreach(var glyph in new[]{"home","folder","version"})
            {
                var item=GeneralGlyph(glyph,12,SettingsTheme.Bone);item.Margin=new(7,0,7,0);icons.Children.Add(item);
            }
            rail.Child=icons;Canvas.SetTop(rail,124);desktop.Children.Add(rail);
        }
        var dockIcons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
        foreach(var glyph in new[]{"home","music","clock","folder"})
        {
            var item=GeneralGlyph(glyph,15,SettingsTheme.Bone);item.Margin=new(5,0,5,0);dockIcons.Children.Add(item);
        }
        var dock=GeneralInset(dockIcons);dock.Width=116;dock.Height=28;dock.Padding=new(4);dock.CornerRadius=new(10);
        Canvas.SetLeft(dock,86);Canvas.SetTop(dock,taskbarVisible&&keepClear?93:117);desktop.Children.Add(dock);
        var frame=GeneralInset(new Viewbox{Child=desktop,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly});
        frame.Background=GeneralDesktopBackground();frame.Padding=new(0);frame.MaxWidth=288;
        return frame;
    }
}
