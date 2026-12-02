using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private string mayDockSettingsMonitor="";
    private MayDockDisplayProfile? newPanelProfile;
    private JsonElement newPanelProfileBaseline;
    internal void OpenMayDockProfile(string monitorId){mayDockSettingsMonitor=monitorId;OpenCategory("MayDock");}
    internal void OpenMayStageProfile(string monitorId){mayDockSettingsMonitor=monitorId;OpenCategory("MayStage");}
    private IMayDockSurfaceSettings MayPanelDisplaySettings(string category)
    {
        newPanelProfile=null;
        var shared=Draft;
        var displays=new StackPanel();
        displays.Children.Add(Check("Independent panels on every display",shared.MayDockIndependentDisplays,v=>
        {
            shared.MayDockIndependentDisplays=v;
            if(v)EnsureDisplayProfiles();
            OpenCategory(category);
        }));
        displays.Children.Add(UI.Caption("Each connected display has its own dock, pinned items and Stage layout. Disconnected display preferences are kept.",11,UI.Muted));
        IMayDockSurfaceSettings s=shared;
        if(shared.MayDockIndependentDisplays)
        {
            var screens=Forms.Screen.AllScreens;
            var connected=screens.Select(screen=>screen.DeviceName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var profiles=shared.MayDockDisplayProfiles.ToList();
            foreach(var (screen,index) in screens.Select((screen,index)=>(screen,index)))
            {
                if(profiles.Any(profile=>profile.MonitorId.Equals(screen.DeviceName,StringComparison.OrdinalIgnoreCase)))continue;
                var profile=MayDockDisplayProfilePolicy.Capture(shared,screen.DeviceName,DisplayCaption(screen,index));
                profile.MayDockMonitor=profile.MayStageMonitor=screen.DeviceName;
                profiles.Add(profile);
            }
            var choices=profiles.Select(profile=>(profile.MonitorId,profile.DisplayName+(connected.Contains(profile.MonitorId)?"":" · "+Localization.Text("Disconnected display")))).ToArray();
            var selected=profiles.FirstOrDefault(p=>p.MonitorId.Equals(mayDockSettingsMonitor,StringComparison.OrdinalIgnoreCase))
                ??profiles.FirstOrDefault(p=>p.MonitorId.Equals(Forms.Screen.PrimaryScreen?.DeviceName,StringComparison.OrdinalIgnoreCase))
                ??profiles.FirstOrDefault();
            if(selected!=null)
            {
                mayDockSettingsMonitor=selected.MonitorId;
                SelectPanelOption(displays,"Display to configure",choices,mayDockSettingsMonitor,value=>{mayDockSettingsMonitor=value;OpenCategory(category);},updatesSettings:false);
                s=selected;
                if(!shared.MayDockDisplayProfiles.Contains(selected))
                {newPanelProfile=selected;newPanelProfileBaseline=JsonSerializer.SerializeToElement(selected);}
            }
        }
        page.Children.Add(Section("Independent displays",displays));
        void EnsureDisplayProfiles()
        {
            foreach(var (screen,index) in Forms.Screen.AllScreens.Select((screen,index)=>(screen,index)))
                MayDockDisplayProfilePolicy.GetOrCreate(shared,screen.DeviceName,DisplayCaption(screen,index));
        }
        panelPreviewSettings=s;
        return s;
    }
    private static string DisplayCaption(Forms.Screen screen,int index)=>Localization.Format("Display {0}",index+1)+(screen.Primary?" · "+Localization.Text("Primary"):"");
    private void CaptureDisplayDraftEdits()
    {
        if(current is not ("MayDock" or "MayStage") || newPanelProfile is not {} profile ||
            JsonElement.DeepEquals(newPanelProfileBaseline,JsonSerializer.SerializeToElement(profile)))return;
        Draft.MayDockDisplayProfiles.Add(profile);
        newPanelProfile=null;
    }
    private void MayDockSettingsPage()
    {
        var shared=Draft;
        var s=MayPanelDisplaySettings("MayDock");
        var dock=new StackPanel();
        dock.Children.Add(UI.Caption("A separate glass dock with your pinned items and running apps.",12,UI.Muted));
        dock.Children.Add(Check("Enable MayDock",s.MayDockEnabled,v=>s.MayDockEnabled=v));
        dock.Children.Add(Check("Show running applications",s.MayDockShowRunning,v=>s.MayDockShowRunning=v));
        dock.Children.Add(Check("Separate running applications",s.MayDockSeparateRunning,v=>s.MayDockSeparateRunning=v));
        dock.Children.Add(Check("Click active app to minimize",s.MayDockClickMinimize,v=>s.MayDockClickMinimize=v));
        dock.Children.Add(Check("Keep clear of Windows taskbar",s.MayDockRespectTaskbar,v=>s.MayDockRespectTaskbar=v));
        dock.Children.Add(Check("Show names under app icons",s.MayDockShowNames,v=>s.MayDockShowNames=v));
        if(!shared.MayDockIndependentDisplays)SelectPanelOption(dock,"MayDock screen",PanelMonitorOptions(s.MayDockMonitor),s.MayDockMonitor,v=>s.MayDockMonitor=v);
        SelectPanelOption(dock,"Dock screen edge",DockPlacement.Edges.Select(x=>(x,x)).ToArray(),s.MayDockEdge,v=>s.MayDockEdge=v);
        SelectPanelOption(dock,"Dock visibility",PanelVisibilityModes,s.MayDockVisibility,v=>s.MayDockVisibility=v);
        AddSlider(dock,"Dock icon size",s.MayDockIconSize,28,76,v=>s.MayDockIconSize=(int)v," px",2);
        AddSlider(dock,"Dock icon spacing",s.MayDockSpacing,2,14,v=>s.MayDockSpacing=(int)v," px");
        AddSlider(dock,"Dock opacity",s.MayDockOpacity,65,100,v=>s.MayDockOpacity=(int)v,"%",1);
        AddSlider(dock,"Dock corner radius",s.MayDockCornerRadius,12,36,v=>s.MayDockCornerRadius=(int)v," px",2);
        dock.Children.Add(Check("Show live window previews on hover",s.MayDockHoverPreviews,v=>s.MayDockHoverPreviews=v));
        AddSlider(dock,"Window preview delay",s.MayDockPreviewDelayMs,150,1200,v=>s.MayDockPreviewDelayMs=(int)v," ms",50);
        dock.Children.Add(Check("Open folder stacks",s.MayDockFolderStacks,v=>s.MayDockFolderStacks=v));
        dock.Children.Add(Check("Open dropped files with applications",s.MayDockFileDropEnabled,v=>s.MayDockFileDropEnabled=v));
        dock.Children.Add(Check("Magnify icons on hover",s.MayDockMagnify,v=>s.MayDockMagnify=v));
        AddSlider(dock,"Dock magnification",s.MayDockMagnification,0,100,v=>s.MayDockMagnification=(int)v,"%",5);
        dock.Children.Add(Check("Grayscale icons while idle",s.MayDockIdleMonochrome,v=>s.MayDockIdleMonochrome=v));
        AddSlider(dock,"Idle icon opacity",s.MayDockIdleOpacity,20,100,v=>s.MayDockIdleOpacity=(int)v,"%",5);
        dock.Children.Add(Check("Show dock rail while idle",s.MayDockIdleRail,v=>s.MayDockIdleRail=v));
        AddSlider(dock,"Hover animation duration",s.MayDockHoverAnimationMs,60,500,v=>s.MayDockHoverAnimationMs=(int)v," ms",20);
        AddSlider(dock,"Dock hide animation duration",s.MayDockHideAnimationMs,80,650,v=>s.MayDockHideAnimationMs=(int)v," ms",20);
        SelectPanelOption(dock,"Dock icon style",new[]{("Rounded","Rounded app icons"),("Original","Original app icons")},s.MayDockIconStyle,v=>s.MayDockIconStyle=v);
        var utilities=new StackPanel{Margin=new(0,5,0,5)};
        foreach(var (id,label) in new[]{("utility:start","MayBi Start"),("utility:library","Application library"),("utility:add","Add item to MayDock"),("utility:recycle","Recycle bin"),("utility:settings","MayDock settings")})
            utilities.Children.Add(Check(label,!s.MayDockHiddenUtilities.Contains(id,StringComparer.OrdinalIgnoreCase),v=>{if(v)s.MayDockHiddenUtilities.RemoveAll(x=>x.Equals(id,StringComparison.OrdinalIgnoreCase));else if(!s.MayDockHiddenUtilities.Contains(id,StringComparer.OrdinalIgnoreCase))s.MayDockHiddenUtilities.Add(id);}));
        dock.Children.Add(Advanced("Utility icons",utilities));
        dock.Children.Add(UI.Caption("Pinned items",14));dock.Children.Add(UI.Caption("Drag pinned icons directly on MayDock, or use these controls to arrange them.",11,UI.Muted));
        var pins=new StackPanel{Margin=new(0,6,0,6)};dock.Children.Add(pins);
        void RefreshPins()
        {
            var ordered=DockLayoutPolicy.Arrange(s.MayDockItemOrder,s.MayDockPins.Select(DockPinPolicy.Identity));
            pins.Children.Clear();foreach(var shortcut in ordered.Select(id=>s.MayDockPins.First(p=>DockPinPolicy.Identity(p).Equals(id,StringComparison.OrdinalIgnoreCase))).ToArray())
            {
                var row=new DockPanel{LastChildFill=true,Margin=new(0,0,0,5)};
                string id=DockPinPolicy.Identity(shortcut);int i=Array.FindIndex(ordered,x=>x.Equals(id,StringComparison.OrdinalIgnoreCase));
                void Move(int to)
                {
                    if(to<0||to>=ordered.Length||to==i)return;
                    int slot=to>i?to+1:to;
                    var newOrder=DockLayoutPolicy.Move([],ordered,id,slot);
                    if(s.MayDockItemOrder.Count>0)s.MayDockItemOrder=DockLayoutPolicy.Move(s.MayDockItemOrder,ordered,id,slot);
                    s.MayDockPins=newOrder.Select(key=>s.MayDockPins.First(p=>DockPinPolicy.Identity(p).Equals(key,StringComparison.OrdinalIgnoreCase))).ToList();Save();RefreshPins();
                }
                var remove=Icons.Button("trash","Remove from MayDock",()=>{s.MayDockPins.Remove(shortcut);Save();RefreshPins();},false,28);DockPanel.SetDock(remove,Dock.Right);row.Children.Add(remove);
                var down=Icons.Button("chevron","Move later",()=>Move(i+1),false,28);down.IsEnabled=i<s.MayDockPins.Count-1;DockPanel.SetDock(down,Dock.Right);row.Children.Add(down);
                var up=Icons.Button("chevron","Move earlier",()=>Move(i-1),false,28);up.RenderTransformOrigin=new(.5,.5);up.RenderTransform=new RotateTransform(180);up.IsEnabled=i>0;DockPanel.SetDock(up,Dock.Right);row.Children.Add(up);
                var icon=new ShortcutIcon(shortcut){Margin=new(0,0,8,0),VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(icon,Dock.Left);row.Children.Add(icon);
                var name=UI.Text(DockPersonalization.Name(s,id,Localization.Text(shortcut.Name)),12);name.TextTrimming=TextTrimming.CharacterEllipsis;name.TextWrapping=TextWrapping.NoWrap;name.ToolTip=shortcut.Target;name.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(name);pins.Children.Add(row);
            }
            if(s.MayDockPins.Count==0)pins.Children.Add(UI.Caption("No pinned items yet.",11,UI.Muted));MayFinderAppearance.Apply(pins);
        }
        void Add(Shortcut shortcut)
        {
            if(DockPinPolicy.Valid(shortcut)&&s.MayDockPins.Count<60&&!s.MayDockPins.Any(x=>DockPinPolicy.Identity(x).Equals(DockPinPolicy.Identity(shortcut),StringComparison.OrdinalIgnoreCase))){s.MayDockPins.Add(shortcut);Save();RefreshPins();}
        }
        var actions=new WrapPanel();
        actions.Children.Add(UI.CaptionButton("Add installed app",()=>{if(app.DiagnosticMode)return;new AppPicker(this,Add).Show();}));
        actions.Children.Add(UI.CaptionButton("Add file or application",()=>{if(app.DiagnosticMode)return;var p=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Add file or application"),Filter=Localization.Text("All files")+"|*.*"};if(p.ShowDialog(this)==true)Add(new(){Name=Path.GetFileNameWithoutExtension(p.FileName),Target=p.FileName});}));
        actions.Children.Add(UI.CaptionButton("Add folder",()=>{if(app.DiagnosticMode)return;var p=new Microsoft.Win32.OpenFolderDialog{Title=Localization.Text("Add folder")};if(p.ShowDialog(this)==true)Add(new(){Name=Path.GetFileName(p.FolderName.TrimEnd('\\','/')),Target=p.FolderName});}));dock.Children.Add(actions);RefreshPins();
        var groups=new WrapPanel();
        groups.Children.Add(UI.CaptionButton("New application folder",()=>{if(!app.DiagnosticMode)app.DesktopDock?.EditAppGroup(this,MayDockAppGroupKind.Folder);}));
        groups.Children.Add(UI.CaptionButton("New launch set",()=>{if(!app.DiagnosticMode)app.DesktopDock?.EditAppGroup(this,MayDockAppGroupKind.LaunchSet);}));
        groups.Children.Add(UI.CaptionButton("Manage app folders and launch sets",()=>{if(!app.DiagnosticMode)app.DesktopDock?.ManageAppGroups(this);}));
        dock.Children.Add(groups);dock.Children.Add(UI.Caption("Groups keep their own app lists. Existing dock and Mine icons stay in place.",11,UI.Muted));
        dock.Children.Add(UI.Caption("MayDock hides during games and uses no global keyboard or mouse hook.",11,UI.Muted));
        dock.Children.Add(UI.CaptionButton("Saved dock layouts…",()=>{DockSelectedCustomizationUi.Layouts(this,app,s);OpenCategory("MayDock");}));
        MayDockAdvancedOptions(dock,s);page.Children.Add(Section("MayDock",dock));

        var library=new StackPanel();
        library.Children.Add(UI.Caption("An app library with searchable pages and your own icon order. Drag an app to MayDock to pin it.",12,UI.Muted));
        library.Children.Add(Check("Enable application library",shared.MayDockLibraryEnabled,v=>shared.MayDockLibraryEnabled=v));
        library.Children.Add(UI.Caption("All shows installed apps automatically. Mine contains only the apps you add and arrange yourself.",11,UI.Muted));
        library.Children.Add(Check("Automatically update All catalog",shared.MayDockLibraryAutoRefresh,v=>shared.MayDockLibraryAutoRefresh=v));
        library.Children.Add(UI.Caption("Personal library layout",14));
        AddSlider(library,"Library columns",shared.MayDockLibraryColumns,3,10,v=>shared.MayDockLibraryColumns=(int)v,"",1);
        AddSlider(library,"Library rows",shared.MayDockLibraryRows,1,6,v=>shared.MayDockLibraryRows=(int)v,"",1);
        AddSlider(library,"Library icon size",shared.MayDockLibraryIconSize,52,140,v=>shared.MayDockLibraryIconSize=(int)v," px",4);
        AddSlider(library,"Horizontal icon spacing",shared.MayDockLibraryHorizontalSpacing,0,200,v=>shared.MayDockLibraryHorizontalSpacing=(int)v," px",2);
        AddSlider(library,"Vertical icon spacing",shared.MayDockLibraryVerticalSpacing,0,200,v=>shared.MayDockLibraryVerticalSpacing=(int)v," px",2);
        library.Children.Add(Check("Snap library icons to grid",shared.MayDockLibrarySnapToGrid,v=>shared.MayDockLibrarySnapToGrid=v));
        library.Children.Add(UI.Caption("All applications layout",14));
        library.Children.Add(UI.Caption("All fits as many rows and columns as the available screen space allows, independently of Mine.",11,UI.Muted));
        AddSlider(library,"All icon size",shared.MayDockLibraryAllIconSize,52,140,v=>shared.MayDockLibraryAllIconSize=(int)v," px",4);
        AddSlider(library,"All horizontal icon spacing",shared.MayDockLibraryAllHorizontalSpacing,0,200,v=>shared.MayDockLibraryAllHorizontalSpacing=(int)v," px",2);
        AddSlider(library,"All vertical icon spacing",shared.MayDockLibraryAllVerticalSpacing,0,200,v=>shared.MayDockLibraryAllVerticalSpacing=(int)v," px",2);
        library.Children.Add(UI.Caption("Shared library appearance",14));
        AddSlider(library,"Library background blur",shared.MayDockLibraryBlur,0,100,v=>shared.MayDockLibraryBlur=(int)v,"%",5);
        AddSlider(library,"Library wallpaper dimming",shared.MayDockLibraryDim,25,85,v=>shared.MayDockLibraryDim=(int)v,"%",5);
        library.Children.Add(Check("Show application names in library",shared.MayDockLibraryShowNames,v=>shared.MayDockLibraryShowNames=v));
        library.Children.Add(UI.CaptionButton("Open application library",()=>{if(!app.DiagnosticMode)app.DesktopDock?.OpenLibrary();}));
        page.Children.Add(Section("Application library",library));
        WindowsShellSettings();

    }

    private static (string Id,string Caption)[] PanelMonitorOptions(string selected)
    {
        var options=new[]{("","Primary display")}.Concat(Forms.Screen.AllScreens.Select((screen,index)=>(screen.DeviceName,Localization.Format("Display {0}",index+1)+(screen.Primary?" · "+Localization.Text("Primary"):"")))).ToArray();
        return options.Any(option=>option.Item1.Equals(selected,StringComparison.OrdinalIgnoreCase))?options:[..options,(selected,Localization.Text("Disconnected display"))];
    }
    private static readonly (string Id,string Caption)[] PanelVisibilityModes=[("Smart","Smart auto-hide"),("Desktop","Only on desktop"),("Always","Always visible"),("Hover","Show at edge")];
    private ComboBox SelectPanelOption(StackPanel panel,string caption,(string Id,string Caption)[] options,string value,Action<string> changed,bool updatesSettings=true)
    {
        panel.Children.Add(UI.Caption(caption,12,UI.Muted));
        var box=new ComboBox{ItemsSource=options.Select(x=>Localization.Text(x.Caption)).ToArray(),SelectedIndex=Math.Max(0,Array.FindIndex(options,x=>x.Id.Equals(value,StringComparison.OrdinalIgnoreCase))),Margin=new(0,2,0,6)};
        UI.LocalizedName(box,caption);
        box.SelectionChanged+=(_,_)=>{if(box.SelectedIndex>=0){changed(options[box.SelectedIndex].Id);if(updatesSettings)Save();}};
        panel.Children.Add(box);
        return box;
    }
}
