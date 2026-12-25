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
    private IMayDockSurfaceSettings MayPanelDisplaySettings(string category,Panel? cards=null)
    {
        newPanelProfile=null;
        var shared=Draft;
        var displays=new StackPanel();
        void Separate(bool on)
        {
            shared.MayDockIndependentDisplays=on;
            if(on)EnsureDisplayProfiles();
            OpenCategory(category);
        }
        cards?.Children.Add(CardRow("Independent panels on every display","Each screen keeps its own dock, pinned programs and stage.",
            GestureSwitch("Independent panels on every display",shared.MayDockIndependentDisplays,Separate)));
        displays.Children.Add(Check("Independent panels on every display",shared.MayDockIndependentDisplays,Separate));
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
                cards?.Children.Add(CardRow("Display to configure","The settings above belong to this screen.",StartChoice("Display to configure",choices.Select(choice=>choice.Item2).ToArray(),
                    Array.FindIndex(choices,choice=>choice.MonitorId==mayDockSettingsMonitor),index=>{mayDockSettingsMonitor=choices[index].MonitorId;OpenCategory(category);})));
                SelectPanelOption(displays,"Display to configure",choices,mayDockSettingsMonitor,value=>{mayDockSettingsMonitor=value;OpenCategory(category);},updatesSettings:false);
                s=selected;
                if(!shared.MayDockDisplayProfiles.Contains(selected))
                {newPanelProfile=selected;newPanelProfileBaseline=JsonSerializer.SerializeToElement(selected);}
            }
        }
        if(cards==null)page.Children.Add(Section("Independent displays",displays));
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
        var style=new StackPanel();var items=new StackPanel();var placement=new StackPanel();var actions=new StackPanel();
        var fine=new StackPanel();
        var delay=new StackPanel{Visibility=s.MayDockHoverPreviews?Visibility.Visible:Visibility.Collapsed};
        var zoom=new StackPanel{Visibility=s.MayDockMagnify?Visibility.Visible:Visibility.Collapsed};
        dockTabs=[style,items,placement,actions];
        foreach(var panel in dockTabs)dock.Children.Add(panel);
        if(shared.MayDockIndependentDisplays)
            placement.Children.Add(Check("Keep clear of Windows taskbar",s.MayDockRespectTaskbar,v=>s.MayDockRespectTaskbar=v));
        if(!shared.MayDockIndependentDisplays)SelectPanelOption(placement,"MayDock screen",PanelMonitorOptions(s.MayDockMonitor),s.MayDockMonitor,v=>s.MayDockMonitor=v);
        SelectPanelOption(placement,"Dock screen edge",DockPlacement.Edges.Select(x=>(x,x)).ToArray(),s.MayDockEdge,v=>s.MayDockEdge=v);
        SelectPanelOption(placement,"Dock visibility",PanelVisibilityModes,s.MayDockVisibility,v=>s.MayDockVisibility=v);
        fine.Children.Add(Check("Grayscale icons while idle",s.MayDockIdleMonochrome,v=>s.MayDockIdleMonochrome=v));
        AddArcDials(style,("Dock icon size",s.MayDockIconSize,28,76,v=>s.MayDockIconSize=(int)v," px",2),
            ("Dock icon spacing",s.MayDockSpacing,2,14,v=>s.MayDockSpacing=(int)v," px",1));
        SelectPanelOption(style,"Dock icon style",[("Original","Original¦shape"),("Rounded","Rounded"),("Circle","Circle"),("Square","Square")],s.MayDockIconStyle,v=>s.MayDockIconStyle=v);
        SelectPanelOption(style,"Dock icon color",new[]{("Colored","Colored"),("Accent","Follow accent"),("Muted","Subdued")},s.MayDockIconColor,v=>s.MayDockIconColor=v);
        SelectPanelOption(style,"Dock icon labels",[("Always","Always"),("Hover","On hover"),("Never","Never")],s.MayDockLabelMode,v=>s.MayDockLabelMode=v);
        SelectPanelOption(style,"Dock background material",[("Glass","Glass"),("Acrylic","Acrylic"),("Solid","Solid")],s.MayDockMaterial,v=>s.MayDockMaterial=v);
        var radius=new StackPanel();var opacity=new StackPanel();
        AddSlider(radius,"Dock corner radius",s.MayDockCornerRadius,12,36,v=>s.MayDockCornerRadius=(int)v," px",2);
        AddSlider(opacity,"Dock opacity",s.MayDockOpacity,65,100,v=>s.MayDockOpacity=(int)v,"%",1);
        var background=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Children={radius,opacity}};
        background.SizeChanged+=(_,e)=>background.Columns=e.NewSize.Width>=720*Accessibility.TextScale?2:1;
        style.Children.Add(background);
        fine.Children.Add(Check("Unified Dock and library icons",shared.MayDockSharedAppIcons,v=>shared.MayDockSharedAppIcons=v));
        AddSlider(fine,"Idle icon opacity",s.MayDockIdleOpacity,20,100,v=>s.MayDockIdleOpacity=(int)v,"%",5);
        fine.Children.Add(Check("Show dock rail while idle",s.MayDockIdleRail,v=>s.MayDockIdleRail=v));
        SelectPanelOption(items,"Running applications",[("Off","Do not show"),("Mixed","With pinned apps"),("Group","Separate group")],
            !s.MayDockShowRunning?"Off":s.MayDockSeparateRunning?"Group":"Mixed",mode=>
            {
                s.MayDockShowRunning=mode!="Off";
                if(s.MayDockShowRunning)s.MayDockSeparateRunning=mode=="Group";
            });
        actions.Children.Add(Check("Notification counts on icons",shared.DockNotificationBadges,v=>shared.DockNotificationBadges=v));
        if(!shared.ExternalNotifications||app.ExternalNotifications?.Status=="Blocked by Windows")
            actions.Children.Add(UI.CaptionButton(!shared.ExternalNotifications?"To show counts, turn on Notifications from other apps":"Allow notification access in Windows to show counts",
                ()=>OpenSettingsSearchResult(new("Notifications from other apps","Notifications","Other apps","Notifications from other apps",""))));
        actions.Children.Add(Check("Bounce when an app needs attention",shared.DockAttentionBounce,v=>shared.DockAttentionBounce=v));
        actions.Children.Add(Check("Click active app to minimize",s.MayDockClickMinimize,v=>s.MayDockClickMinimize=v));
        actions.Children.Add(Check("Open folder stacks",s.MayDockFolderStacks,v=>s.MayDockFolderStacks=v));
        actions.Children.Add(Check("Open dropped files with applications",s.MayDockFileDropEnabled,v=>s.MayDockFileDropEnabled=v));
        actions.Children.Add(Check("Show live window previews on hover",s.MayDockHoverPreviews,v=>{s.MayDockHoverPreviews=v;delay.Visibility=v?Visibility.Visible:Visibility.Collapsed;}));
        AddSlider(delay,"Window preview delay",s.MayDockPreviewDelayMs,150,1200,v=>s.MayDockPreviewDelayMs=(int)v," ms",50);
        actions.Children.Add(delay);
        actions.Children.Add(Check("Magnify icons on hover",s.MayDockMagnify,v=>{s.MayDockMagnify=v;zoom.Visibility=v?Visibility.Visible:Visibility.Collapsed;}));
        AddSlider(zoom,"Dock magnification",s.MayDockMagnification,0,100,v=>s.MayDockMagnification=(int)v,"%",5);
        actions.Children.Add(zoom);
        AddSlider(actions,"Hover animation duration",s.MayDockHoverAnimationMs,60,500,v=>s.MayDockHoverAnimationMs=(int)v," ms",20);
        AddSlider(actions,"Dock hide animation duration",s.MayDockHideAnimationMs,80,650,v=>s.MayDockHideAnimationMs=(int)v," ms",20);
        MayDockAdvancedOptions(style,s);
        style.Children.Add(Advanced("Dock appearance",fine));
        dock.Children.Add(Check("Enable MayDock",s.MayDockEnabled,v=>s.MayDockEnabled=v));
        page.Children.Add(Section("MayDock",dock));

        var utilities=new WrapPanel();
        foreach(var (id,label) in new[]{("utility:start","MayBi Start"),("utility:library","Application library"),("utility:add","Add item to MayDock"),("utility:recycle","Recycle bin"),("utility:settings","MayDock settings")})
        {
            var chip=UI.CaptionButton(label,()=>{});
            UI.LocalizedName(chip,label);
            chip.Margin=new(0,3,7,3);chip.Padding=new(10,6,10,6);
            void Paint()
            {
                bool on=!s.MayDockHiddenUtilities.Contains(id,StringComparer.OrdinalIgnoreCase);
                chip.BorderThickness=new(1);
                chip.Background=Brushes.Transparent;
                chip.BorderBrush=on?SettingsTheme.NeutralAccent:SettingsTheme.Line;
                chip.Content=UI.Text((on?"✓  ":"")+Localization.Text(label),12,on?SettingsTheme.Bone:SettingsTheme.Quiet);
                System.Windows.Automation.AutomationProperties.SetItemStatus(chip,Localization.Text(on?"On":"Off"));
            }
            chip.Click+=(_,_)=>{
                if(s.MayDockHiddenUtilities.RemoveAll(x=>x.Equals(id,StringComparison.OrdinalIgnoreCase))==0)s.MayDockHiddenUtilities.Add(id);
                Paint();Save();
            };
            Paint();utilities.Children.Add(chip);
        }
        page.Children.Add(Section("Utility icons",utilities));

        var pinEditor=new StackPanel();
        pinEditor.Children.Add(UI.Caption("Drag pinned icons directly on MayDock, or use these controls to arrange them.",11,SettingsTheme.Quiet));
        var pins=new StackPanel{Margin=new(0,10,0,2)};pinEditor.Children.Add(pins);
        void RefreshPins()
        {
            var ordered=DockLayoutPolicy.Arrange(s.MayDockItemOrder,s.MayDockPins.Select(DockPinPolicy.Identity));
            pins.Children.Clear();foreach(var shortcut in ordered.Select(id=>s.MayDockPins.First(p=>DockPinPolicy.Identity(p).Equals(id,StringComparison.OrdinalIgnoreCase))).ToArray())
            {
                var row=new DockPanel{LastChildFill=true};
                string id=DockPinPolicy.Identity(shortcut);int i=Array.FindIndex(ordered,x=>x.Equals(id,StringComparison.OrdinalIgnoreCase));
                void Move(int to)
                {
                    if(to<0||to>=ordered.Length||to==i)return;
                    int slot=to>i?to+1:to;
                    var newOrder=DockLayoutPolicy.Move([],ordered,id,slot);
                    if(s.MayDockItemOrder.Count>0)s.MayDockItemOrder=DockLayoutPolicy.Move(s.MayDockItemOrder,ordered,id,slot);
                    s.MayDockPins=newOrder.Select(key=>s.MayDockPins.First(p=>DockPinPolicy.Identity(p).Equals(key,StringComparison.OrdinalIgnoreCase))).ToList();Save();RefreshPins();
                }
                PinButton("trash","Remove from MayDock",()=>{s.MayDockPins.Remove(shortcut);Save();RefreshPins();});
                PinButton("widget-down","Move later",()=>Move(i+1),i<ordered.Length-1);
                PinButton("widget-up","Move earlier",()=>Move(i-1),i>0);
                var emptyIcon=Icons.Create("link",17,SettingsTheme.Bone);
                var icon=new ShortcutIcon(shortcut){VerticalAlignment=VerticalAlignment.Center};
                icon.AvailabilityChanged+=available=>emptyIcon.Visibility=available?Visibility.Collapsed:Visibility.Visible;
                var badge=new Border{Width=34,Height=34,Background=SettingsTheme.IconSurface,CornerRadius=new(8),Margin=new(0,0,8,0),Child=new Grid{Children={emptyIcon,icon}}};
                DockPanel.SetDock(badge,Dock.Left);row.Children.Add(badge);
                var name=UI.Text(DockPersonalization.Name(s,id,Localization.Text(shortcut.Name)),12,SettingsTheme.Bone);
                name.TextTrimming=TextTrimming.CharacterEllipsis;name.TextWrapping=TextWrapping.NoWrap;name.ToolTip=shortcut.Target;name.VerticalAlignment=VerticalAlignment.Center;
                row.Children.Add(name);pins.Children.Add(PinCard(row));

                void PinButton(string glyph,string caption,Action action,bool enabled=true)
                {
                    var button=Icons.Button(glyph,caption,action,false,29);
                    button.Content=Icons.Create(glyph,15,SettingsTheme.Bone);button.Margin=new(3,0,0,0);
                    button.Padding=new(0);button.Tag=new CornerRadius(7);button.IsEnabled=enabled;
                    DockPanel.SetDock(button,Dock.Right);row.Children.Add(button);
                }
            }
            if(s.MayDockPins.Count==0)
            {
                var empty=UI.Caption("No pinned items yet.",12,SettingsTheme.Quiet);
                empty.VerticalAlignment=VerticalAlignment.Center;
                var icon=Icons.Create("settings-pin",18,SettingsTheme.Quiet);icon.Margin=new(2,0,9,0);
                pins.Children.Add(PinCard(UI.Row(icon,empty)));
            }
        }
        void Add(Shortcut shortcut)
        {
            if(DockPinPolicy.Valid(shortcut)&&s.MayDockPins.Count<60&&!s.MayDockPins.Any(x=>DockPinPolicy.Identity(x).Equals(DockPinPolicy.Identity(shortcut),StringComparison.OrdinalIgnoreCase))){s.MayDockPins.Add(shortcut);Save();RefreshPins();}
        }
        DockGroup(pinEditor,"Add to MayDock");
        pinEditor.Children.Add(DockAction("nav-launch","Add installed app",()=>{if(!app.DiagnosticMode)new AppPicker(this,Add).Show();}));
        pinEditor.Children.Add(DockAction("file-text","Add file or application",()=>{if(app.DiagnosticMode)return;var p=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Add file or application"),Filter=Localization.Text("All files")+"|*.*"};if(p.ShowDialog(this)==true)Add(new(){Name=Path.GetFileNameWithoutExtension(p.FileName),Target=p.FileName});}));
        pinEditor.Children.Add(DockAction("folder","Add folder",()=>{if(app.DiagnosticMode)return;var p=new Microsoft.Win32.OpenFolderDialog{Title=Localization.Text("Add folder")};if(p.ShowDialog(this)==true)Add(new(){Name=Path.GetFileName(p.FolderName.TrimEnd('\\','/')),Target=p.FolderName});}));
        RefreshPins();
        DockGroup(pinEditor,"App groups");
        pinEditor.Children.Add(DockAction("folder","New application folder",()=>{if(!app.DiagnosticMode)app.DesktopDock?.EditAppGroup(this,MayDockAppGroupKind.Folder);}));
        pinEditor.Children.Add(DockAction("play","New launch set",()=>{if(!app.DiagnosticMode)app.DesktopDock?.EditAppGroup(this,MayDockAppGroupKind.LaunchSet);}));
        pinEditor.Children.Add(DockAction("layers","Manage app folders and launch sets",()=>{if(!app.DiagnosticMode)app.DesktopDock?.ManageAppGroups(this);}));
        DockGroup(pinEditor,"Layout backups");
        pinEditor.Children.Add(DockAction("dock-rail","Saved dock layouts…",()=>{DockSelectedCustomizationUi.Layouts(this,app,s);OpenCategory("MayDock");}));
        page.Children.Add(Section("Pinned items",pinEditor));

        var library=new StackPanel();
        var introduction=UI.Caption("An app library with searchable pages and your own icon order. Drag an app to MayDock to pin it.",12,SettingsTheme.Quiet);
        introduction.Margin=new(5,0,5,5);
        library.Children.Add(introduction);
        library.Children.Add(Check("Enable application library",shared.MayDockLibraryEnabled,v=>shared.MayDockLibraryEnabled=v));
        LibraryGroup("Personal library layout");
        AddSlider(library,"Library columns",shared.MayDockLibraryColumns,3,10,v=>shared.MayDockLibraryColumns=(int)v,"",1);
        AddSlider(library,"Library rows",shared.MayDockLibraryRows,1,6,v=>shared.MayDockLibraryRows=(int)v,"",1);
        AddSlider(library,"Library icon size",shared.MayDockLibraryIconSize,52,140,v=>shared.MayDockLibraryIconSize=(int)v," px",4);
        AddSlider(library,"Horizontal icon spacing",shared.MayDockLibraryHorizontalSpacing,0,200,v=>shared.MayDockLibraryHorizontalSpacing=(int)v," px",2);
        AddSlider(library,"Vertical icon spacing",shared.MayDockLibraryVerticalSpacing,0,200,v=>shared.MayDockLibraryVerticalSpacing=(int)v," px",2);
        library.Children.Add(Check("Snap library icons to grid",shared.MayDockLibrarySnapToGrid,v=>shared.MayDockLibrarySnapToGrid=v));
        LibraryGroup("All applications layout");
        var catalogContents=UI.Caption("All shows installed apps automatically. Mine contains only the apps you add and arrange yourself.",11,SettingsTheme.Quiet);
        catalogContents.Margin=new(5,0,5,4);
        library.Children.Add(catalogContents);
        var catalogNote=UI.Caption("All fits as many rows and columns as the available screen space allows, independently of Mine.",11,SettingsTheme.Quiet);
        catalogNote.Margin=new(5,0,5,4);
        library.Children.Add(catalogNote);
        library.Children.Add(Check("Automatically update All catalog",shared.MayDockLibraryAutoRefresh,v=>shared.MayDockLibraryAutoRefresh=v));
        AddSlider(library,"All icon size",shared.MayDockLibraryAllIconSize,52,140,v=>shared.MayDockLibraryAllIconSize=(int)v," px",4);
        AddSlider(library,"All horizontal icon spacing",shared.MayDockLibraryAllHorizontalSpacing,0,200,v=>shared.MayDockLibraryAllHorizontalSpacing=(int)v," px",2);
        AddSlider(library,"All vertical icon spacing",shared.MayDockLibraryAllVerticalSpacing,0,200,v=>shared.MayDockLibraryAllVerticalSpacing=(int)v," px",2);
        LibraryGroup("Library theme");
        LibraryThemeTiles(library,shared);
        library.Children.Add(Note("Applies blur, dimming, icon shape, shadow and labels in one click. Every value stays adjustable."));
        LibraryGroup("Shared library appearance");
        AddSlider(library,"Library background blur",shared.MayDockLibraryBlur,0,100,v=>shared.MayDockLibraryBlur=(int)v,"%",5);
        AddSlider(library,"Library wallpaper dimming",shared.MayDockLibraryDim,0,85,v=>shared.MayDockLibraryDim=(int)v,"%",5);

        LibraryGroup("Library icons and labels");
        SelectPanelOption(library,"Library icon shape",MayDockLibraryAdvanced.Shapes.Select(shape=>(shape,"Library shape "+shape)).ToArray(),
            shared.MayDockLibraryIconShape,value=>shared.MayDockLibraryIconShape=value);
        AddSlider(library,"Library icon shadow",shared.MayDockLibraryShadow,0,100,v=>shared.MayDockLibraryShadow=(int)v,"%",5);
        AddSlider(library,"Application label size",shared.MayDockLibraryLabelSize,10,20,v=>shared.MayDockLibraryLabelSize=(int)v,"",1);
        SelectPanelOption(library,"Application labels",[("Always","Always"),("Hover","On hover"),("Off","Never")],
            shared.MayDockLibraryShowNames?shared.MayDockLibraryLabelMode:"Off",mode=>
            {
                shared.MayDockLibraryShowNames=mode!="Off";
                if(shared.MayDockLibraryShowNames)shared.MayDockLibraryLabelMode=mode;
            });
        library.Children.Add(Check("Snap alignment guides",shared.MayDockLibraryAlignmentGuides,v=>shared.MayDockLibraryAlignmentGuides=v));
        LibraryGroup("Category colours and icons");
        library.Children.Add(Note("Each category in All gets its own colour and icon. You can also right-click a category inside the library."));
        LibraryCategoryLooks(library,shared);
        LibraryGroup("Search and order");
        SelectPanelOption(library,"Library opens on",[("Mine","My applications"),("All","All applications")],
            shared.MayDockLibraryMode,value=>shared.MayDockLibraryMode=value);
        SelectPanelOption(library,"Library view",[("Grid","Icon grid"),("List","List")],
            shared.MayDockLibraryView,value=>shared.MayDockLibraryView=value);
        SelectPanelOption(library,"Sort applications",[("Original","Original order"),("NameAscending","Name A–Z"),("NameDescending","Name Z–A"),
            ("Category","Category"),("Recent","Recently added"),("MostUsed","Most used")],
            shared.MayDockLibrarySortMode=="Original"&&shared.MayDockLibrarySortByCategory?"Category":shared.MayDockLibrarySortMode,
            value=>{shared.MayDockLibrarySortMode=value;shared.MayDockLibrarySortByCategory=value=="Category";});
        library.Children.Add(Check("Search the entire library",shared.MayDockLibrarySearchAllApps,v=>shared.MayDockLibrarySearchAllApps=v));
        library.Children.Add(Check("Also search files and settings",shared.MayDockLibrarySearchMore,v=>shared.MayDockLibrarySearchMore=v));
        library.Children.Add(Note("Files come from Desktop, Documents, Downloads, Pictures, Music and Videos."));
        library.Children.Add(Check("Show uninstallers and help files in All",shared.MayDockLibraryShowUtilities,v=>shared.MayDockLibraryShowUtilities=v));
        library.Children.Add(Note("Hidden shortcuts still appear when you search for them."));
        library.Children.Add(Check("Mark newly installed apps",shared.MayDockLibraryNewLabels,v=>shared.MayDockLibraryNewLabels=v));
        library.Children.Add(Note("A dot marks apps installed in the last week until you open them."));
        LibraryGroup("Library shortcut");
        library.Children.Add(Check("Open library with a shortcut",shared.MayDockLibraryHotkeyEnabled,v=>shared.MayDockLibraryHotkeyEnabled=v));
        SelectPanelOption(library,"Library shortcut modifiers",new[]{"Ctrl+Alt","Ctrl+Shift","Alt+Shift"}.Select(value=>(value,value)).ToArray(),
            shared.MayDockLibraryHotkeyModifiers,value=>shared.MayDockLibraryHotkeyModifiers=value);
        SelectPanelOption(library,"Library shortcut key",Enumerable.Range('A',26).Select(letter=>((char)letter).ToString()).Select(value=>(value,value)).ToArray(),
            shared.MayDockLibraryHotkeyKey,value=>shared.MayDockLibraryHotkeyKey=value);
        library.Children.Add(ShortcutPreview("Library"));
        LibraryGroup("Hot corners");
        library.Children.Add(Check("Run actions in screen corners",shared.HotCornersEnabled,v=>{shared.HotCornersEnabled=v;OpenCategory("MayDock");}));
        if(shared.HotCornersEnabled)
        {
            foreach(var (corner,caption) in new[]{(HotCorner.TopLeft,"Top left corner"),(HotCorner.TopRight,"Top right corner"),(HotCorner.BottomLeft,"Bottom left corner"),(HotCorner.BottomRight,"Bottom right corner"),(HotCorner.LeftMiddle,"Middle of the left edge"),(HotCorner.RightMiddle,"Middle of the right edge")})
                SelectPanelOption(library,caption,HotCornerPolicy.Actions.Where(action=>action.Id is not ("Open" or "Keys")).ToArray(),HotCornerPolicy.Action(shared,corner),value=>
                {
                    switch(corner)
                    {
                        case HotCorner.TopLeft:shared.HotCornerTopLeft=value;break;
                        case HotCorner.TopRight:shared.HotCornerTopRight=value;break;
                        case HotCorner.BottomLeft:shared.HotCornerBottomLeft=value;break;
                        case HotCorner.LeftMiddle:shared.HotCornerLeft=value;break;
                        case HotCorner.RightMiddle:shared.HotCornerRight=value;break;
                        default:shared.HotCornerBottomRight=value;break;
                    }
                });
            AddSlider(library,"Corner hold time",shared.HotCornerDelayMs,0,1500,v=>shared.HotCornerDelayMs=(int)v," ms",50);
            AddSlider(library,"Corner size",shared.HotCornerSize,2,30,v=>shared.HotCornerSize=(int)v," px",1);
            library.Children.Add(Check("Pause in fullscreen apps and games",shared.HotCornersPauseInFullscreen,v=>shared.HotCornersPauseInFullscreen=v));
            library.Children.Add(Note("Move the pointer into the corner and hold it there. Nothing runs while a mouse button is held."));
        }
        var openLibrary=UI.CaptionButton("Open application library",()=>{if(!app.DiagnosticMode)app.DesktopDock?.OpenLibrary();});
        openLibrary.Content=UI.Caption("Open application library",12,SettingsTheme.Bone);
        openLibrary.Margin=new(5,10,5,4);
        openLibrary.HorizontalAlignment=HorizontalAlignment.Stretch;
        openLibrary.HorizontalContentAlignment=HorizontalAlignment.Left;
        library.Children.Add(openLibrary);
        page.Children.Add(Section("Application library",library));

        void LibraryGroup(string title)
        {
            var heading=UI.Caption(title,13,SettingsTheme.Bone);
            heading.FontWeight=FontWeights.SemiBold;
            heading.Margin=new(5,14,5,4);
            library.Children.Add(heading);
        }
        WindowsShellSettings();

    }

    private static void DockGroup(StackPanel parent,string title)
    {
        var heading=UI.Caption(title,13,SettingsTheme.Bone);
        heading.FontWeight=FontWeights.SemiBold;heading.Margin=new(0,14,0,5);
        System.Windows.Automation.AutomationProperties.SetHeadingLevel(heading,System.Windows.Automation.AutomationHeadingLevel.Level3);
        parent.Children.Add(heading);
    }

    private static Border PinCard(UIElement content)=>new()
    {
        Background=SettingsTheme.CardRaised,BorderBrush=SettingsTheme.LineSoft,BorderThickness=new(1),
        CornerRadius=new(9),Margin=new(0,0,0,6),Padding=new(7),MinHeight=45,Child=content
    };

    private static Button DockAction(string glyph,string title,Action command)
    {
        var label=UI.Caption(title,12,SettingsTheme.Bone);label.Margin=new(8,0,0,0);
        var button=UI.CaptionButton(title,command);
        button.Content=UI.Row(Icons.Create(glyph,17,SettingsTheme.Bone),label);
        button.Padding=new(9,7,9,7);button.Margin=new(0,0,0,4);button.MinHeight=37;
        button.BorderBrush=SettingsTheme.LineSoft;button.BorderThickness=new(1);
        button.HorizontalContentAlignment=HorizontalAlignment.Left;
        return button;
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
        string? mini=caption switch
        {
            "Dock screen edge" or "Dock side"=>"desktop-dock",
            "MayStage side"=>"desktop-stage",
            "Dock visibility" or "Stage visibility"=>"desktop-visibility",
            "MayDock screen" or "MayStage screen" or "Display to configure"=>"desktop-display",
            "Running indicator shape"=>"dock-indicator",
            _=>null
        };
        if(mini!=null)AppearanceOptions.Decorate(box,mini,Draft,options.Select(option=>option.Id).ToArray());
        box.SelectionChanged+=(_,_)=>{if(box.SelectedIndex>=0){changed(options[box.SelectedIndex].Id);if(updatesSettings)Save();}};
        panel.Children.Add(box);
        return box;
    }
}
