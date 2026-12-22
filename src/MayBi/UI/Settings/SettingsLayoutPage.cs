using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static readonly AppearanceGroup[] LayoutGroups =
    [
        new("Closed island","Compact island settings","Size, position and clock.","art-layout-closed",
        [
            new("width","Closed width","This is the notch bar width. With move and resize handles on, drag a lower corner of the island to resize it on screen.","width"),
            new("height","Closed height","Height of the closed island.","height"),
            new("radius","Corner radius","Rounds the island surface. The top notch stays attached to the screen edge.","radius"),
            new("privacy","Camera and microphone indicator","Show active devices at the edge of the closed island. Hover for app names.","privacy"),
            new("privacyMic","Show for microphone","Include microphone use when the indicator is on.","privacyMic"),
            new("clock","Clock position","Center keeps the time in the middle while the dock is idle. Music, lyrics, timers and notices take the middle while active, and the time moves right. Closed media None keeps it centered.","clock")
        ]),
        new("Open panel","Expanded island panel","Size, content and spacing.","art-layout-open",
        [
            new("compact","Compact panel with tabs","Changes the layout of the open panel.","compact"),
            new("auto","Automatically fit panel size to content","In automatic mode, the island expands or shrinks to fit the current page and available screen space. With automatic sizing off, the manual width and height are used and overflowing content scrolls.","auto"),
            new("panelWidth","Manual panel width","Used when automatic panel sizing is off.","panelWidth"),
            new("panelHeight","Manual panel height","Extra content scrolls when the manual height is used.","panelHeight"),
            new("padding","Content inset","Distance between the edge of the panel and its content.","padding"),
            new("scale","Content size","Scale of text and controls inside the open panel.","scale"),
            new("gap","Section spacing","Spacing between sections inside the panel.","gap")
        ]),
        new("Hover preview","Hover preview","The size of the small preview shown on hover.","art-layout-hover",
        [
            new("hoverWidth","Preview width","Width of the hover state.","hoverWidth"),
            new("hoverHeight","Preview height","Height of the hover state.","hoverHeight")
        ]),
        new("Display","Display","Monitor and movement between displays.","art-layout-screen",
        [
            new("display","Display mode","Primary uses the main display. Selected uses the display below, falling back to Primary if disconnected. Follow cursor slides after 250 ms on another display; it waits during interaction and manual hide. Detached previews stay where placed. Example: move to a second display, pause, then continue working.","display"),
            new("monitor","Island display","Selected display is saved; cursor moves never rewrite this preference.","monitor"),
            new("slide","Slide smoothly between monitors","Animates movement in Follow cursor mode.","slide"),
            new("slideDuration","Monitor slide duration","Time taken to move between displays.","slideDuration")
        ]),
        new("Dock placement","Screen edge placement","Screen edge, alignment and inset.","art-layout-edge",
        [
            new("edge","Dock side","Left and Right use vertical alignment. Top and Bottom use horizontal position below. Floating uses horizontal position and its top offset. The top notch stays attached to the screen edge. Panels stay upright; side and bottom docks use the available work area.","edge"),
            new("vertical","Vertical alignment","Vertical position for the left and right screen edges.","vertical"),
            new("inset","Side / bottom inset","Distance from a side or the bottom edge of the work area.","inset"),
            new("floatingTop","Floating top offset","Top offset used for floating placement.","floatingTop")
        ]),
        new("Move & resize","Move & resize","Handles, exact placement and layout files.","art-layout-tools",
        [
            new("unlocked","Show island move and resize handles","Drag the top grip to reposition the island. Drag either lower corner to resize the current state: closed, hover or open panel. Position and each size are saved separately. Hold Alt while the island is focused to reveal handles temporarily; Esc cancels a drag. Dragging down detaches a notch into a pill; a drag that begins as a notch can snap back to the top edge.","unlocked"),
            new("placement","Precise dock position & center","Drag the dock marker. Center guides snap within 1%. Values are Windows layout pixels (DIPs).","placement"),
            new("horizontal","Horizontal position","0% is left, 50% is centered and 100% is right.","horizontal"),
            new("top","Top offset","The top notch stays attached to the edge. Other shapes can use a top offset.","top"),
            new("profile","Layout profile","Includes appearance, layout, widget order and gestures. Personal notes, shortcuts and startup settings are excluded.","profile")
        ])
    ];

    private static readonly string[] IslandEdges=["Top","Bottom","Left","Right","Floating"];
    private void LayoutSettingsNative()
    {
        var s=Draft;
        var usual=new Settings();
        var editors=new Dictionary<string,AppearanceEditor>(StringComparer.Ordinal);
        Action refresh=()=>{};
        void SyncPlacementFields()
        {
            syncingGeometryInputs=true;
            try
            {
                foreach(var (id,value) in new[]{("horizontal",s.Horizontal),("vertical",s.DockVertical),("inset",s.DockInset),("top",s.Top),("floatingTop",s.Top)})
                    SettingTree(editors[id].View).OfType<Slider>().Single().Value=value;
            }
            finally{syncingGeometryInputs=false;}
        }

        editors["width"]=GeometryRange(s.Width,Settings.ClosedWidthMin,Settings.ClosedWidthMax,"px",value=>s.Width=value);
        editors["height"]=GeometryRange(s.Height,28,72,"px",value=>s.Height=value);
        editors["radius"]=GeometryRange(s.Radius,0,40,"px",value=>s.Radius=value,usual:usual.Radius);
        editors["horizontal"]=GeometryRange(s.Horizontal,0,100,"%",value=>s.Horizontal=value,usual:usual.Horizontal);
        editors["top"]=GeometryRange(s.Top,0,Math.Clamp(SystemParameters.WorkArea.Height-72,150,3000),"px",value=>{s.Top=value;SyncPlacementFields();});
        editors["privacy"]=GeometrySwitch(s.PrivacyDotEnabled,value=>{s.PrivacyDotEnabled=value;editors["privacyMic"].View.IsEnabled=value;});
        editors["privacyMic"]=GeometrySwitch(s.PrivacyDotMicrophone,value=>s.PrivacyDotMicrophone=value);
        editors["privacyMic"].View.IsEnabled=s.PrivacyDotEnabled;
        editors["clock"]=GeometryChoice("clock",s.ClosedClockPosition,Settings.ClosedClockPositions,Settings.ClosedClockPositions,value=>s.ClosedClockPosition=value);

        editors["compact"]=GeometrySwitch(s.CompactLayout,value=>s.CompactLayout=value);
        editors["auto"]=GeometrySwitch(s.PanelAutoHeight,value=>s.PanelAutoHeight=value);
        editors["panelWidth"]=GeometryRange(s.PanelWidth,300,960,"px",value=>s.PanelWidth=value,usual:usual.PanelWidth);
        editors["panelHeight"]=GeometryRange(s.PanelMaxHeight,240,1100,"px",value=>s.PanelMaxHeight=value,usual:usual.PanelMaxHeight);
        editors["padding"]=GeometryRange(s.PanelPadding,16,40,"px",value=>s.PanelPadding=value,usual:usual.PanelPadding);
        editors["scale"]=GeometryRange(s.PanelScale*100,85,125,"%",value=>s.PanelScale=value/100,usual:usual.PanelScale*100);
        editors["gap"]=GeometryRange(s.SectionGap,8,28,"px",value=>s.SectionGap=value,usual:usual.SectionGap);
        editors["hoverWidth"]=GeometryRange(s.HoverWidth,300,760,"px",value=>s.HoverWidth=value,usual:usual.HoverWidth);
        editors["hoverHeight"]=GeometryRange(s.HoverHeight,184,440,"px",value=>s.HoverHeight=value,usual:usual.HoverHeight);

        editors["display"]=GeometryChoice("display",s.DisplayMode,["Primary","Selected","Follow"],["Primary","Selected","Follow cursor"],value=>s.DisplayMode=value);
        var mode=(ComboBox)editors["display"].View;
        var screens=System.Windows.Forms.Screen.AllScreens;
        geometrySecondaryDisplay=()=>s.DisplayMode=="Selected"&&screens.Any(screen=>!screen.Primary&&screen.DeviceName==s.Monitor);
        var monitors=new ComboBox{HorizontalAlignment=HorizontalAlignment.Left,HorizontalContentAlignment=HorizontalAlignment.Stretch,MaxWidth=230,MaxDropDownHeight=320};
        // A disconnected saved display remains in the draft until a display is explicitly chosen.
        monitors.Items.Add(Localization.Text("Primary display (automatic)"));
        foreach(var screen in screens)monitors.Items.Add(screen.DeviceName+" · "+screen.Bounds.Width+" × "+screen.Bounds.Height);
        monitors.SelectedIndex=Array.FindIndex(screens,screen=>screen.DeviceName==s.Monitor)+1;
        AppearanceOptions.Decorate(monitors,"geometry-monitor",s,new[]{""}.Concat(screens.Select(screen=>screen.DeviceName)).ToArray());
        UI.LocalizedName(monitors,"Island display");
        AutomationProperties.SetAutomationId(monitors,IllustratedControlId("monitor"));
        var unavailable=UI.Text(Localization.Text("Saved display unavailable: ")+s.Monitor+Localization.Text(" · using Primary fallback"),11,SettingsTheme.Quiet);
        unavailable.Margin=new(0,6,0,0);
        unavailable.Visibility=s.Monitor.Length>0&&!screens.Any(screen=>screen.DeviceName==s.Monitor)?Visibility.Visible:Visibility.Collapsed;
        monitors.SelectionChanged+=(_,_)=>
        {
            if(monitors.SelectedIndex<0)return;
            s.Monitor=monitors.SelectedIndex>0?screens[monitors.SelectedIndex-1].DeviceName:"";
            s.DisplayMode=monitors.SelectedIndex>0?"Selected":"Primary";
            mode.SelectedIndex=s.DisplayMode=="Selected"?1:0;
            unavailable.Visibility=Visibility.Collapsed;
            Save();
        };
        var monitorBody=new StackPanel();
        monitorBody.Children.Add(monitors);
        monitorBody.Children.Add(unavailable);
        editors["monitor"]=new(monitorBody,()=>monitors.SelectedItem?.ToString()??"");
        editors["slide"]=GeometrySwitch(s.FollowMonitorAnimation,value=>s.FollowMonitorAnimation=value);
        editors["slideDuration"]=GeometryRange(s.FollowMonitorDuration,180,700,"ms",value=>s.FollowMonitorDuration=value,10,usual.FollowMonitorDuration);

        editors["edge"]=GeometryChoice("edge",s.DockEdge,IslandEdges,IslandEdges,value=>{s.DockEdge=value;refresh();});
        var edges=(ComboBox)editors["edge"].View;
        pickIslandEdge=edge=>{edges.SelectedIndex=Array.IndexOf(IslandEdges,edge);illustratedPreview?.Invoke("edge",false);};
        editors["vertical"]=GeometryRange(s.DockVertical,0,100,"%",value=>s.DockVertical=value);
        editors["inset"]=GeometryRange(s.DockInset,0,200,"px",value=>s.DockInset=value);
        editors["floatingTop"]=GeometryRange(s.Top,0,3000,"px",value=>{s.Top=value;SyncPlacementFields();});

        editors["unlocked"]=GeometrySwitch(s.DockUnlocked,value=>s.DockUnlocked=value);
        var placement=new DockPositionEditor(app,()=>{SyncPlacementFields();illustratedPreview?.Invoke("placement",false);Save();},s);
        AutomationProperties.SetAutomationId(placement,"layout-control:placement");
        editors["placement"]=new(placement,()=>s.DockEdge switch
        {
            "Left" or "Right"=>Localization.Format("{0:0.#}% · {1:0.#} px",s.DockVertical,s.DockInset),
            _=>Localization.Format("{0:0.#}% · {1:0.#} px",s.Horizontal,s.DockEdge=="Bottom"?s.DockInset:s.Top)
        });
        var profile=new WrapPanel();
        var export=GeneralAction("Export layout","Export layout",ExportCustomization);
        var import=GeneralAction("Import layout","Import layout",ImportCustomization);
        export.Margin=new(0,0,6,4);
        import.Margin=new(0,0,0,4);
        AutomationProperties.SetAutomationId(export,"layout-control:export");
        AutomationProperties.SetAutomationId(import,"layout-control:import");
        profile.Children.Add(export);
        profile.Children.Add(import);
        editors["profile"]=new(profile,()=>Localization.Text("Export layout")+" / "+Localization.Text("Import layout"));

        bool Available(AppearanceOption option)=>option.Id switch
        {
            "top"=>s.Preset!="Mac"||s.DockEdge=="Floating",
            "floatingTop"=>s.DockEdge=="Floating",
            _=>true
        };
        // Preserve the native source's visibility. Alignment/inset and manual panel dimensions
        // remain editable, including while they are not currently the active placement mode.
        var groups=LayoutGroups.Where(group=>ShowAllSettings||EssentialSetting("Layout",group.Section)).ToArray();
        refresh=BuildGeometryPage(groups,editors,Available,(group,composer)=>LayoutCards(group,composer,editors,SyncPlacementFields));
    }
}
