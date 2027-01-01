using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using Look = MayBi.MayDockMenuLook;

namespace MayBi;

// Right-click menus of MayDock (approved mockup A). Each menu opens with the
// app header, then its windows, actions that fit this app, the dock icon
// settings in one submenu, and pin, close and end at the bottom.
internal sealed partial class MayDockWindow
{
    // Diagnostics render a media card without a live media session.
    internal Func<DockEntry,Look.MediaView?>? DiagnosticMedia {get;set;}

    private void WindowMenu(FrameworkElement anchor,DockEntry entry)=>PresentMenu(anchor,BuildWindowMenu(anchor,entry));
    internal ContextMenu BuildWindowMenu(FrameworkElement anchor,DockEntry entry)
    {
        string id=ItemId(entry);bool launchable=DockPinPolicy.Valid(entry.Shortcut);
        var windows=entry.Windows;int count=windows.Length;
        string? executable=Executable(entry);var browser=Look.BrowserFor(executable);bool explorer=Look.IsExplorer(entry.Shortcut,executable);
        var media=coordinator.Fixture?DiagnosticMedia?.Invoke(entry):Look.MediaFor(entry.Shortcut,windows,browser!=null);
        var menu=Look.Menu(media!=null?Look.MediaWidth:Look.Width);
        string status=count==0?Localization.Text("Not running"):Look.WindowCount(count);
        if(media?.Playing==true)status=Localization.Format("Playing · {0}",status);
        menu.Items.Add(Look.Header(ItemName(id,entry.Shortcut.Name),status,HeaderIcon(entry,id)));
        if(media!=null)menu.Items.Add(Look.MediaCard(media));
        menu.Items.Add(Look.Line());
        var genie=GenieAnchor(anchor);
        if(count>1)
        {
            menu.Items.Add(Look.Caption(Localization.Text("Windows")));
            IntPtr foreground=coordinator.Fixture?windows[0].Handle:Native.GetForegroundWindow();
            foreach(var window in windows){var target=window;menu.Items.Add(Look.WindowRow(ShortTitle(target.Title,entry.Shortcut.Name),target.Handle==foreground,()=>coordinator.SelectWindow(target,genie:genie)));}
            menu.Items.Add(Look.Line());
        }
        if(explorer&&count>0)
        {
            menu.Items.Add(Look.Caption(Localization.Text("Folders")));
            foreach(var (glyph,caption,path) in new[]
            {
                ("menu-download","Downloads",DownloadsLocation.KnownFolder()),
                ("menu-doc","Documents",Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)),
                ("menu-desktop","Desktop",Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory))
            })
            {
                if(string.IsNullOrWhiteSpace(path))continue;string folder=path,name=Localization.Text(caption);
                menu.Items.Add(Look.Row(glyph,name,()=>coordinator.Open(new(){Name=name,Target=folder})));
            }
            menu.Items.Add(Look.Line());
        }
        if(count==0)
        {
            if(launchable)menu.Items.Add(Look.Row("menu-window-plus",Localization.Text("Open"),()=>coordinator.Open(entry.Shortcut),"MenuAccent"));
            if(ApplicationFile(entry) is {} file)menu.Items.Add(Look.Row("menu-folder",Localization.Text("Show application file"),()=>RevealFile(file)));
        }
        else
        {
            if(browser!=null)
            {
                menu.Items.Add(Look.Row("menu-window-plus",Localization.Text("New window"),()=>OpenAnother(entry)));
                if(browser.Private is {} privateWindow)menu.Items.Add(Look.Row("menu-incognito",Localization.Text("New private window"),()=>{if(!coordinator.Fixture)_=ProgramLaunch.Run(()=>Look.Launch(browser.Executable,privateWindow));}));
                menu.Items.Add(Look.Line());
            }
            else if(launchable&&media==null)menu.Items.Add(Look.Row("menu-window-plus",Localization.Text("New window"),()=>coordinator.Open(entry.Shortcut)));
            if(count==1&&!explorer)menu.Items.Add(Look.Row("menu-window",Localization.Text("Go to window"),()=>coordinator.SelectWindow(windows[0],genie:genie)));
            menu.Items.Add(count==1
                ?Look.Row("menu-minimize",Localization.Text("Minimize window"),()=>coordinator.Minimize(windows[0],genie))
                :Look.Row("menu-minimize-all",Localization.Text("Minimize all windows"),()=>coordinator.MinimizeAll(windows,genie)));
            if(count==1)menu.Items.Add(Look.Restyle(WindowPins.Item(app,windows[0]),"menu-pin",Localization.Text("Always on top")));
            else
            {
                var top=Look.Sub("menu-pin",Localization.Text("Always on top"));
                foreach(var window in windows)top.Items.Add(Look.Restyle(WindowPins.Item(app,window,true),"menu-window",ShortTitle(window.Title,entry.Shortcut.Name)));
                menu.Items.Add(top);
            }
        }
        if(launchable)menu.Items.Add(IconMenu(id,entry.Shortcut.Name,DockPinPolicy.IsFolder(entry.Shortcut),entry));
        menu.Items.Add(Look.Line());
        if(entry.Pinned)menu.Items.Add(Look.Row("menu-unpin",Localization.Text("Unpin from MayDock"),()=>coordinator.RemovePin(entry.Id,source:this)));
        else if(launchable)menu.Items.Add(Look.Row("menu-pin",Localization.Text("Pin to MayDock"),()=>coordinator.AddPin(entry.Shortcut,source:this)));
        if(count>0)menu.Items.Add(Look.Row("menu-close",Look.CloseWindows(count),()=>{foreach(var window in windows)coordinator.CloseWindow(window);}));
        if(count>0&&!explorer)
        {
            var ending=windows.GroupBy(w=>w.Pid).Select(g=>g.First()).Where(CanEnd).ToArray();
            if(ending.Length>0)
            {
                var end=Look.Row("menu-stop",Localization.Text("End app"),()=>{foreach(var window in ending)coordinator.EndApplication(window);},danger:true);
                end.ToolTip=Localization.Text("Forcibly ends this window's process. Unsaved changes in its windows will be lost.");
                menu.Items.Add(end);
            }
        }
        Look.TrimSeparators(menu);return menu;
    }
    // "Новая вкладка — Mozilla Firefox" shows as "Новая вкладка": the header
    // already names the app.
    private static string ShortTitle(string title,string app)
    {
        if(string.IsNullOrWhiteSpace(app))return title;
        foreach(string separator in new[]{" — "," – "," - "," | "})
        {
            int at=title.LastIndexOf(separator,StringComparison.Ordinal);if(at<=0)continue;
            string tail=title[(at+separator.Length)..].Trim();
            if(tail.Length>0&&(tail.Contains(app,StringComparison.OrdinalIgnoreCase)||app.Contains(tail,StringComparison.OrdinalIgnoreCase)))return title[..at];
        }
        return title;
    }
    private bool CanEnd(DockWindow window)
        =>coordinator.Fixture||window.ProcessCreated!=0&&DockProcessTermination.Allowed(window.Pid,window.Path,Environment.GetFolderPath(Environment.SpecialFolder.Windows));
    private static string? Executable(DockEntry entry)
    {
        if(entry.Windows.Select(w=>w.Path).FirstOrDefault(p=>!string.IsNullOrWhiteSpace(p)) is {} running)return running;
        string target=Environment.ExpandEnvironmentVariables(entry.Shortcut.Target);
        return entry.Shortcut.AppId==null&&target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?target:null;
    }
    // A running browser gets its own command: opening it again would only bring the window it has.
    private async void OpenAnother(DockEntry entry)
    {
        if(coordinator.Fixture)return;
        bool opened=false;
        if(entry.Windows.Length>0&&Look.BrowserFor(Executable(entry)) is {} browser)await ProgramLaunch.Run(()=>opened=Look.Launch(browser.Executable,browser.NewWindow));
        if(!opened)coordinator.Open(entry.Shortcut);
    }
    private static string? ApplicationFile(DockEntry entry)
    {
        if(entry.Shortcut.AppId!=null)return null;
        string path=Environment.ExpandEnvironmentVariables(entry.Shortcut.Target);
        return Path.IsPathFullyQualified(path)&&(File.Exists(path)||Directory.Exists(path))?path:null;
    }
    private void RevealFile(string path)
    {
        if(coordinator.Fixture)return;
        if(Path.GetDirectoryName(path) is not {} directory||!Directory.Exists(directory))return;
        try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe"){UseShellExecute=false,ArgumentList={"/select,"+path}})?.Dispose();}
        catch(Exception ex)when(ex is System.ComponentModel.Win32Exception or InvalidOperationException){coordinator.Open(new(){Name=Path.GetFileName(directory),Target=directory});}
    }
    private Task<BitmapSource?> HeaderIcon(DockEntry entry,string id)=>HeaderIconAsync(entry.Shortcut,id,entry.Pinned?null:entry.Windows.FirstOrDefault()?.Path);
    private async Task<BitmapSource?> HeaderIconAsync(Shortcut shortcut,string id,string? executable)
    {
        if(DockPersonalization.Icon(SurfaceSettings,id) is {} custom&&await DockFiles.Icon(custom,96) is {} chosen)return chosen;
        return await MayDockLibraryIcons.GetAsync(shortcut,96,executable);
    }

    // "Dock icon": everything about this icon in one submenu.
    private MenuItem IconMenu(string id,string caption,bool folder,DockEntry? entry=null)
    {
        var icon=Look.Sub("menu-sliders",Localization.Text("Dock icon"));
        icon.Items.Add(Look.Row("menu-brush",Localization.Text("Icon appearance…"),()=>DockSelectedCustomizationUi.EditAppearance(this,app,SurfaceSettings,id,ItemName(id,caption),folder)));
        icon.Items.Add(Look.Row("menu-doc",Localization.Text("Rename…"),()=>{if(!coordinator.Fixture)DockPersonalization.Rename(this,app,id,caption,surface:SurfaceSettings);}));
        icon.Items.Add(Look.Restyle(PositionMenu(id),"menu-move",Localization.Text("Position")));
        if(entry!=null)
        {
            icon.Items.Add(Look.Restyle(AddToGroupMenu(entry.Shortcut),"menu-group",Localization.Text("Add to folder")));
            string stageId=entry.Windows.FirstOrDefault(w=>DockPinPolicy.Valid(w.Shortcut)) is {} window?DockPinPolicy.Identity(window.Shortcut):id;
            if(entry.Windows.Length>0||entry.Shortcut.AppId!=null||entry.Shortcut.Target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
                icon.Items.Add(Look.Restyle(DockSelectedCustomizationUi.StageMenu(app,SurfaceSettings,stageId),"menu-stage",Localization.Text("MayStage rules")));
            if(ApplicationFile(entry) is {} file)icon.Items.Add(Look.Row("menu-reveal",Localization.Text("File location"),()=>RevealFile(file)));
        }
        // Kept from the earlier menu so no feature is lost.
        icon.Items.Add(Look.Line());
        icon.Items.Add(Look.Row("menu-image",Localization.Text("Choose custom icon…"),()=>{if(!coordinator.Fixture)DockPersonalization.ChooseIcon(this,app,id,surface:SurfaceSettings);}));
        icon.Items.Add(Look.Row("menu-search",Localization.Text("Search for icon online…"),()=>{if(!coordinator.Fixture)DockPersonalization.SearchIcon(ItemName(id,caption));}));
        if(SurfaceSettings.MayDockCustomNames.ContainsKey(id))icon.Items.Add(Look.Row("menu-undo",Localization.Text("Restore original name"),()=>DockPersonalization.ResetName(app,id,surface:SurfaceSettings)));
        if(DockPersonalization.Icon(SurfaceSettings,id)!=null)icon.Items.Add(Look.Row("menu-undo",Localization.Text("Restore default dock icon"),()=>DockPersonalization.ResetIcon(app,id,surface:SurfaceSettings)));
        icon.Items.Add(Look.Row("menu-group",Localization.Text("Edit multiple dock icons…"),()=>DockSelectedCustomizationUi.Batch(this,app,SurfaceSettings,visibleOrder.Select(item=>(item,DockItemCaption(item))))));
        return icon;
    }

    // Right-click on an empty part of the dock.
    internal ContextMenu BuildDockMenu()
    {
        var menu=Look.Menu();
        menu.Items.Add(Look.Caption("MayDock"));
        var quick=new QuickSettingsMenu(app,menu);
        string? profile=(SurfaceSettings as MayDockDisplayProfile)?.MonitorId;
        // With separate docks per display the rows edit this display's dock.
        IMayDockSurfaceSettings Target(Settings s)=>profile==null?s
            :s.MayDockDisplayProfiles.FirstOrDefault(p=>p.MonitorId.Equals(profile,StringComparison.OrdinalIgnoreCase)) as IMayDockSurfaceSettings??s;
        quick.Stepper(Localization.Text("Icon size"),s=>Target(s).MayDockIconSize,(s,v)=>Target(s).MayDockIconSize=v,4,28,76);
        quick.Choice(Localization.Text("Visibility"),[("Smart","Smart"),("Desktop","On desktop"),("Always","Always"),("Hover","At edge")],
            s=>Target(s).MayDockVisibility,(s,v)=>Target(s).MayDockVisibility=v);
        quick.Toggle(Localization.Text("Magnify icons"),s=>Target(s).MayDockMagnify,(s,v)=>Target(s).MayDockMagnify=v);
        quick.Toggle(Localization.Text("Show running"),s=>Target(s).MayDockShowRunning,(s,v)=>Target(s).MayDockShowRunning=v);
        quick.Footer();
        menu.Items.Add(Look.Line());
        var add=Look.Sub("menu-plus",Localization.Text("Add to dock"));
        add.Items.Add(Look.Row("menu-library",Localization.Text("Add installed app"),()=>coordinator.PickApp(this,source:this)));
        add.Items.Add(Look.Row("menu-doc",Localization.Text("Add file or application"),()=>coordinator.PickFile(this,source:this)));
        add.Items.Add(Look.Row("menu-folder",Localization.Text("Add folder"),()=>coordinator.PickFolder(this,source:this)));
        add.Items.Add(Look.Line());
        add.Items.Add(Look.Row("menu-window-plus",Localization.Text("New launch set"),()=>coordinator.EditAppGroup(this,MayDockAppGroupKind.LaunchSet)));
        add.Items.Add(Look.Row("menu-sliders",Localization.Text("Manage app folders and launch sets"),()=>coordinator.ManageAppGroups(this)));
        menu.Items.Add(add);
        menu.Items.Add(Look.Row("menu-group",Localization.Text("New application folder"),()=>coordinator.EditAppGroup(this,MayDockAppGroupKind.Folder)));
        menu.Items.Add(Look.Row("menu-library",Localization.Text("Application library"),()=>coordinator.OpenLibrary(this)));
        menu.Items.Add(Look.Line());
        menu.Items.Add(Look.Toggle("menu-layout",Localization.Text("Separate running"),SurfaceSettings.MayDockSeparateRunning,value=>{SurfaceSettings.MayDockSeparateRunning=value;app.ChangeSettings();}));
        menu.Items.Add(Look.Restyle(PanelOptionsMenu(),"menu-move",Localization.Text("MayDock placement")));
        menu.Items.Add(Look.Line());
        menu.Items.Add(Look.Row("menu-gear",Localization.Text("MayDock settings"),()=>coordinator.OpenSettings(this)));
        menu.Items.Add(Look.Row("menu-maybi",Localization.Text("MayBi settings"),()=>{if(!coordinator.Fixture)app.ShowSettings();}));
        return menu;
    }
    private void OpenDockMenu(FrameworkElement anchor)=>PresentMenu(anchor,BuildDockMenu());
    private void OpenAddMenu(FrameworkElement anchor)
    {
        var menu=Look.Menu();
        menu.Items.Add(Look.Caption(Localization.Text("Add to dock")));
        menu.Items.Add(Look.Row("menu-library",Localization.Text("Add installed app"),()=>coordinator.PickApp(this,source:this)));
        menu.Items.Add(Look.Row("menu-doc",Localization.Text("Add file or application"),()=>coordinator.PickFile(this,source:this)));
        menu.Items.Add(Look.Row("menu-folder",Localization.Text("Add folder"),()=>coordinator.PickFolder(this,source:this)));
        menu.Items.Add(Look.Line());
        menu.Items.Add(Look.Row("menu-group",Localization.Text("New application folder"),()=>coordinator.EditAppGroup(this,MayDockAppGroupKind.Folder)));
        menu.Items.Add(Look.Row("menu-window-plus",Localization.Text("New launch set"),()=>coordinator.EditAppGroup(this,MayDockAppGroupKind.LaunchSet)));
        menu.Items.Add(Look.Row("menu-sliders",Localization.Text("Manage app folders and launch sets"),()=>coordinator.ManageAppGroups(this)));
        menu.Items.Add(Look.Line());
        menu.Items.Add(Look.Row("menu-gear",Localization.Text("MayDock settings"),()=>coordinator.OpenSettings(this)));
        PresentMenu(anchor,menu);
    }
    internal ContextMenu BuildGroupMenu(MayDockAppGroup group)
    {
        string id=DockAppGroupPolicy.Identity(group);bool folder=group.Kind==MayDockAppGroupKind.Folder;
        var menu=Look.Menu();
        menu.Items.Add(Look.Header(ItemName(id,group.Name),Localization.Text(folder?"Application folder":"Launch set"),null,"menu-group"));
        menu.Items.Add(Look.Line());
        menu.Items.Add(Look.Row(folder?"menu-folder":"menu-window-plus",Localization.Text(folder?"Open application folder":"Launch app set"),()=>coordinator.OpenAppGroup(this,id),"MenuAccent"));
        menu.Items.Add(Look.Row("menu-sliders",Localization.Text("Edit app group"),()=>coordinator.EditAppGroup(this,group.Kind,id)));
        menu.Items.Add(IconMenu(id,group.Name,folder));
        menu.Items.Add(Look.Line());
        menu.Items.Add(Look.Row("menu-unpin",Localization.Text("Remove group from MayDock"),()=>{group.ShowInDock=false;app.ChangeSettings();}));
        menu.Items.Add(Look.Row("menu-trash",Localization.Text("Delete app group"),()=>coordinator.RemoveAppGroup(id),danger:true));
        return menu;
    }
    private void GroupMenu(FrameworkElement anchor,MayDockAppGroup group)=>PresentMenu(anchor,BuildGroupMenu(group));
    internal ContextMenu BuildUtilityMenu(string id,string caption,Action clicked)
    {
        var menu=Look.Menu();
        menu.Items.Add(Look.Header(ItemName(id,caption),"MayDock",null,UtilityGlyph(id)));
        menu.Items.Add(Look.Line());
        menu.Items.Add(Look.Row("menu-window-plus",Localization.Text("Open"),clicked,"MenuAccent"));
        menu.Items.Add(IconMenu(id,caption,false));
        menu.Items.Add(Look.Line());
        menu.Items.Add(Look.Row("menu-unpin",Localization.Text("Hide from MayDock"),()=>{if(id==DockLayoutPolicy.Search)app.Settings.StartSearchBeside=false;else if(!SurfaceSettings.MayDockHiddenUtilities.Contains(id,StringComparer.OrdinalIgnoreCase))SurfaceSettings.MayDockHiddenUtilities.Add(id);app.ChangeSettings();}));
        return menu;
    }
    private void UtilityMenu(FrameworkElement anchor,string id,string caption,Action clicked)=>PresentMenu(anchor,BuildUtilityMenu(id,caption,clicked));
    private static string UtilityGlyph(string id)=>id switch
    {
        "utility:library"=>"menu-library",DockLayoutPolicy.Search=>"menu-search","utility:add"=>"menu-plus","utility:recycle"=>"menu-trash","utility:settings"=>"menu-gear",_=>"menu-maybi"
    };
}
