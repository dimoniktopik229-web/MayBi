using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void MayStageSettingsPage()
    {
        var shared=Draft;
        var surface=MayPanelDisplaySettings("MayStage");
        var placement=new StackPanel();
        placement.Children.Add(Check("Enable MayStage",surface.MayStageEnabled,value=>surface.MayStageEnabled=value));
        if(!shared.MayDockIndependentDisplays)
            SelectPanelOption(placement,"MayStage screen",PanelMonitorOptions(surface.MayStageMonitor),surface.MayStageMonitor,value=>surface.MayStageMonitor=value);
        SelectPanelOption(placement,"MayStage side",[("Left","Left"),("Right","Right")],surface.MayStageEdge,value=>surface.MayStageEdge=value);
        SelectPanelOption(placement,"MayStage visibility",PanelVisibilityModes,surface.MayStageVisibility,value=>surface.MayStageVisibility=value);
        placement.Children.Add(UI.Caption("Smart MayStage hides when the active window overlaps it, is maximized, or enters full screen.",11,UI.Muted));
        page.Children.Add(Section("Stage placement and visibility",placement));

        var thumbnails=new StackPanel();
        thumbnails.Children.Add(UI.Caption("Live window previews from the Windows compositor, without recording screen frames.",12,UI.Muted));
        thumbnails.Children.Add(Check("Enable live stage previews",surface.MayStageLivePreviews,value=>surface.MayStageLivePreviews=value));
        thumbnails.Children.Add(Check("Show minimized windows",surface.MayStageIncludeMinimized,value=>surface.MayStageIncludeMinimized=value));
        thumbnails.Children.Add(Check("Hide active window preview",surface.MayStageHideActive,value=>surface.MayStageHideActive=value));
        thumbnails.Children.Add(UI.Caption("The active window is represented only by a small minimize button. Its preview returns when minimized or inactive.",11,UI.Muted));
        thumbnails.Children.Add(Check("Show window titles in stage",surface.MayStageShowWindowTitle,value=>surface.MayStageShowWindowTitle=value));
        thumbnails.Children.Add(Check("Automatically size Stage previews",shared.MayStageAutoSize,value=>shared.MayStageAutoSize=value));
        AddSlider(thumbnails,"Preview size",surface.MayStagePreviewSize,140,280,value=>surface.MayStagePreviewSize=(int)value," px",10);
        AddSlider(thumbnails,"Windows per page",surface.MayStageMaxCards,2,8,value=>surface.MayStageMaxCards=(int)value,"",1);
        thumbnails.Children.Add(UI.Caption("Click a preview to switch windows. Scroll or use the arrows to browse. Windows may keep the last available frame when minimized.",11,UI.Muted));
        page.Children.Add(Section("Stage thumbnails",thumbnails));

        var look=new StackPanel();
        look.Children.Add(UI.Caption("Choose how Stage cards look and how they are ordered. These options apply on every display.",12,UI.Muted));
        SelectPanelOption(look,"Stage card style",[("Glass","Glass cards"),("Soft","Soft cards"),("Framed","Framed cards")],shared.MayStageCardStyle,value=>shared.MayStageCardStyle=value);
        look.Children.Add(Check("Highlight the window in front",shared.MayStageHighlightActive,value=>shared.MayStageHighlightActive=value));
        look.Children.Add(Check("Show titles on hover",shared.MayStageTitlesOnHover,value=>shared.MayStageTitlesOnHover=value));
        look.Children.Add(UI.Caption("Titles on hover keep the Stage clean and show a window name only under the pointer. It has no effect while titles are always shown.",11,UI.Muted));
        SelectPanelOption(look,"Stage order",[("Opened","In opening order"),("Recent","Recently used first")],shared.MayStageOrder,value=>shared.MayStageOrder=value);
        var highlights=new StackPanel();
        var choices=new StackPanel{IsEnabled=shared.HighlightPinnedWindows};
        var custom=new StackPanel{Visibility=shared.PinnedWindowColor=="Accent"?Visibility.Collapsed:Visibility.Visible};
        var initial=WindowPinPolicy.ColorFor(shared,ThemePalette.LiveAccent(ThemeSurface.Island,shared));
        string selected=$"#{initial.R:X2}{initial.G:X2}{initial.B:X2}";
        highlights.Children.Add(Check("Highlight pinned windows",shared.HighlightPinnedWindows,value=>
            {shared.HighlightPinnedWindows=value;choices.IsEnabled=value;}));
        choices.Children.Add(Check("Use MayBi accent",shared.PinnedWindowColor=="Accent",value=>
        {
            shared.PinnedWindowColor=value?"Accent":selected;
            custom.Visibility=value?Visibility.Collapsed:Visibility.Visible;
        }));
        ColorControl(custom,"Pinned window border color",selected,value=>
        {
            if(value.Length==9&&value[0]=='#')value="#"+value[3..];
            if(FrameGlowPresets.ParseColor(value)!=null)shared.PinnedWindowColor=selected=value;
        },FrameGlowSwatches);
        choices.Children.Add(custom);highlights.Children.Add(choices);
        page.Children.Add(Section("Always on top",highlights));
        page.Children.Add(Section("Stage look",look));

        var arranging=new StackPanel();
        arranging.Children.Add(UI.Caption("When you open a window from MayStage, MayBi can move it out from under the Stage. Maximized and full-screen windows stay as they are.",12,UI.Muted));
        SelectPanelOption(arranging,"Arrange opened windows",[("Off","Leave in place"),("Aside","Move beside MayStage"),("Center","Center in free space"),("Fill","Fill free space")],shared.MayStageArrange,value=>shared.MayStageArrange=value);
        AddSlider(arranging,"Space around windows",shared.MayStageArrangeGap,0,48,value=>shared.MayStageArrangeGap=(int)value," px",4);
        SelectPanelOption(arranging,"Middle click on a preview",[("None","Do nothing"),("Close","Close window"),("Minimize","Minimize window")],shared.MayStageMiddleClick,value=>shared.MayStageMiddleClick=value);
        arranging.Children.Add(UI.Caption("Right-click a preview and choose Arrange window to place it by hand.",11,UI.Muted));
        page.Children.Add(Section("Window arranging",arranging));

        page.Children.Add(Section("Stage groups",
            Check("Group windows of the same app",shared.MayStageGroupByApp,value=>shared.MayStageGroupByApp=value),
            Check("Compact Stage stacks",shared.MayStageCompactStack,value=>shared.MayStageCompactStack=value),
            UI.Caption("These grouping options apply on every display.",11,UI.Muted),
            UI.Caption("Drag one Stage preview onto another to create a group. Right-click a preview for privacy and group options.",11,UI.Muted)));
        var rules=new StackPanel();
        RefreshRules();
        page.Children.Add(Section("MayStage app rules",rules));

        void RefreshRules()
        {
            rules.Children.Clear();
            foreach(var rule in surface.MayStageAppPreferences.OrderBy(p=>p.Key,StringComparer.OrdinalIgnoreCase))
            {
                string id=rule.Key;
                var row=new DockPanel{Margin=new(0,3,0,3)};
                var reset=UI.CaptionButton("Restore defaults",()=>{surface.MayStageAppPreferences.Remove(id);Save();RefreshRules();});
                DockPanel.SetDock(reset,Dock.Right);
                row.Children.Add(reset);
                var title=DockPersonalization.Name(surface,id,id.StartsWith("target:",StringComparison.OrdinalIgnoreCase)?Path.GetFileNameWithoutExtension(id[7..]):id);
                var label=UI.Text(title+" · "+Localization.Text(DockSelectedCustomizationUi.StageLabel(rule.Value)),12);
                label.TextWrapping=TextWrapping.NoWrap;
                label.TextTrimming=TextTrimming.CharacterEllipsis;
                label.ToolTip=id;
                row.Children.Add(label);
                rules.Children.Add(row);
            }
            if(surface.MayStageAppPreferences.Count==0)rules.Children.Add(UI.Caption("No custom MayStage app rules.",11,UI.Muted));
            else rules.Children.Add(UI.CaptionButton("Reset all MayStage app rules",()=>{surface.MayStageAppPreferences.Clear();Save();RefreshRules();}));
        }
    }
}
