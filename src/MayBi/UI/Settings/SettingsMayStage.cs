using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

// The MayStage page of mockup v3-09: one desktop with the real stage on it, and three cards of settings below.
public sealed partial class SettingsWindow
{
    private void MayStageSettingsPage()
    {
        var shared=Draft;
        var displays=new StackPanel();
        var surface=MayPanelDisplaySettings("MayStage",displays);
        page.Children.Add(TaggedCard("Stage placement and visibility",PageCard("Where the stage stands¦card",
            CardRow("MayStage¦row","Windows as thumbnails at the edge of the screen.",GestureSwitch("Enable MayStage",surface.MayStageEnabled,value=>surface.MayStageEnabled=value)),
            CardRow("Side¦stage","",StartChoice("MayStage side",["Left","Right"],surface.MayStageEdge=="Left"?0:1,index=>surface.MayStageEdge=index==0?"Left":"Right")),
            CardRow("When it shows¦stage","Smart hides the stage when a window covers it.",StageVisibility(surface)))));

        var kinds=StageTiles("Show minimized windows",
            ("Open¦windows","Everything on the screen now",PanelSettingPreviewScene.StageOpenWindows(surface,shared),()=>surface.MayStageIncludeOpen,()=>surface.MayStageIncludeOpen=!surface.MayStageIncludeOpen),
            ("Minimized¦windows","What is put away on the taskbar",PanelSettingPreviewScene.StageMinimizedWindow(surface,shared),()=>surface.MayStageIncludeMinimized,()=>surface.MayStageIncludeMinimized=!surface.MayStageIncludeMinimized));
        page.Children.Add(TaggedCard("Stage thumbnails",PageCard("Thumbnails¦card",
            CardRow("Size¦stage","",TrackNumber("Preview size","stage-size",surface.MayStagePreviewSize,140,280,200," px",value=>surface.MayStagePreviewSize=(int)value,10)),
            CardRow("Windows per page¦stage","",TrackNumber("Windows per page","stage-page",surface.MayStageMaxCards,2,8,5,"",value=>surface.MayStageMaxCards=(int)value)),
            CardBlock("Which windows to show","Outlined windows appear in the stage.",kinds),
            CardRow("Window titles¦stage","",StartChoice("Show window titles in stage",["Always","On hover¦titles","None¦titles"],
                surface.MayStageShowWindowTitle?0:shared.MayStageTitlesOnHover?1:2,index=>{surface.MayStageShowWindowTitle=index==0;shared.MayStageTitlesOnHover=index==1;})))));

        page.Children.Add(TaggedCard("Stage look",PageCard("Card look¦card",
            CardBlock("Style¦stage","",StageTiles("Stage card style",new[]{("Glass","Glass cards","The desktop shows through"),("Soft","Soft cards","A shadow without a border"),("Framed","Framed cards¦stage","A crisp edge")}
                .Select(style=>(style.Item2,style.Item3,(FrameworkElement)PanelSettingPreviewScene.StageCardStyle(style.Item1),
                    (Func<bool>)(()=>shared.MayStageCardStyle==style.Item1),(Action)(()=>shared.MayStageCardStyle=style.Item1))).ToArray())))));

        // Mockup mk62: works without the stage too, so it is never greyed with it.
        page.Children.Add(TaggedCard("Stage look",WindowZonesCard(shared)));

        page.Children.Add(PageCard("Never show these programs¦card",
            CardBlock("Exceptions¦stage","Their windows stay out of the stage.",ProgramChips("Add a program the stage leaves out",shared.MayStageExcludedApps,
                shortcut=>DockPinPolicy.Valid(shortcut)?DockPinPolicy.Identity(shortcut):null,StageProgram))));

        page.Children.Add(TaggedCard("Window arranging",new Border{Child=StageRare(surface,shared,displays)}));
    }

    private ComboBox StageVisibility(IMayDockSurfaceSettings surface)
    {
        string[] modes=["Always","Smart","Hover","Desktop"];
        return StartChoice("MayStage visibility",["Always","Smart¦stage","On hover¦stage","On the desktop¦stage"],Math.Max(0,Array.IndexOf(modes,surface.MayStageVisibility)),
            index=>surface.MayStageVisibility=modes[index]);
    }

    // Pictures that are switched on or off, or one of which is chosen: the state is read again after every click.
    private UniformGrid StageTiles(string identity,params (string Title,string? Note,FrameworkElement Art,Func<bool> Chosen,Action Choose)[] choices)
    {
        var grid=new UniformGrid{Columns=choices.Length};
        var tiles=new List<Button>();
        foreach(var (title,note,art,chosen,choose) in choices)
        {
            var tile=PetTile(art,title,note,chosen(),()=>
            {
                choose();Save();
                for(int i=0;i<tiles.Count;i++)MarkTile(tiles[i],choices[i].Chosen());
            },captionLeft:true);
            tiles.Add(tile);grid.Children.Add(tile);
        }
        UI.LocalizedName(grid,identity);
        return grid;
    }

    private (string Title,Shortcut Icon) StageProgram(string id)
    {
        bool target=id.StartsWith("target:",StringComparison.OrdinalIgnoreCase);
        string value=id[(id.IndexOf(':')+1)..];
        string title=DockPersonalization.Name(Draft,id,target?ProgramTitle(value):Draft.MayDockPins.FirstOrDefault(pin=>pin.AppId==value)?.Name??value.Split('!')[0].Split('_')[0]);
        return (title,target?new Shortcut{Name=title,Target=value}:new Shortcut{Name=title,Target="shell:AppsFolder\\"+value,AppId=value});
    }

    private FrameworkElement StageRare(IMayDockSurfaceSettings surface,Settings shared,StackPanel displays)
    {
        var where=new List<UIElement>();
        foreach(var row in displays.Children.OfType<UIElement>().ToArray()){displays.Children.Remove(row);where.Add(row);}
        if(!shared.MayDockIndependentDisplays)
        {
            var screens=PanelMonitorOptions(surface.MayStageMonitor);
            where.Insert(0,CardRow("Screen¦stage","Where the stage stands.",StartChoice("MayStage screen",screens.Select(screen=>screen.Caption).ToArray(),
                Math.Max(0,Array.FindIndex(screens,screen=>screen.Id.Equals(surface.MayStageMonitor,StringComparison.OrdinalIgnoreCase))),index=>surface.MayStageMonitor=screens[index].Id)));
        }

        var color=PinnedWindowColor(shared);
        var accent=CardRow("MayBi accent¦pins","The frame takes the color of the theme.",GestureSwitch("Use MayBi accent",shared.PinnedWindowColor=="Accent",value=>
        {
            shared.PinnedWindowColor=value?"Accent":color.Selected();color.Row.Visibility=value?Visibility.Collapsed:Visibility.Visible;
        }));
        color.Row.Visibility=shared.PinnedWindowColor=="Accent"?Visibility.Collapsed:Visibility.Visible;
        void Pins(){accent.IsEnabled=color.Row.IsEnabled=shared.HighlightPinnedWindows;accent.Opacity=color.Row.Opacity=shared.HighlightPinnedWindows?1:.5;}
        Pins();

        string[] arrange=["Off","Aside","Center","Fill"],middle=["None","Close","Minimize"];
        return RareSettings("Rare MayStage settings","15 rare settings: screens, groups, opened windows and pinned ones",
            PageCard("Screens¦card",where.ToArray()),
            PageCard("Thumbnails¦card",
                CardRow("Live thumbnails¦row","Windows draws them, the screen is never recorded.",GestureSwitch("Enable live stage previews",surface.MayStageLivePreviews,value=>surface.MayStageLivePreviews=value)),
                CardRow("Hide the window in front","A small minimize button stands in for it.",GestureSwitch("Hide active window preview",surface.MayStageHideActive,value=>surface.MayStageHideActive=value)),
                CardRow("Outline the window in front","",GestureSwitch("Highlight the window in front",shared.MayStageHighlightActive,value=>shared.MayStageHighlightActive=value)),
                CardRow("Shrink to fit¦stage","Thumbnails get smaller when there are many windows.",GestureSwitch("Automatically size Stage previews",shared.MayStageAutoSize,value=>shared.MayStageAutoSize=value)),
                CardRow("Order¦stage","",StartChoice("Stage order",["In opening order","Recently used first"],shared.MayStageOrder=="Recent"?1:0,index=>shared.MayStageOrder=index==1?"Recent":"Opened"))),
            TaggedCard("Stage groups",PageCard("Groups¦card",
                CardRow("Windows of one program together","Or drag one thumbnail onto another.",GestureSwitch("Group windows of the same app",shared.MayStageGroupByApp,value=>shared.MayStageGroupByApp=value)),
                CardRow("Groups as a stack","A group takes the place of one thumbnail.",GestureSwitch("Compact Stage stacks",shared.MayStageCompactStack,value=>shared.MayStageCompactStack=value)))),
            PageCard("Opened windows¦card",
                CardRow("Where a window opens","When you open it from the stage.",StartChoice("Arrange opened windows",["Leave in place","Move beside MayStage","Center in free space","Fill free space"],
                    Math.Max(0,Array.IndexOf(arrange,shared.MayStageArrange)),index=>shared.MayStageArrange=arrange[index])),
                CardRow("Space around it","",TrackNumber("Space around windows","stage-gap",shared.MayStageArrangeGap,0,48,16," px",value=>shared.MayStageArrangeGap=(int)value,4)),
                CardRow("Middle click¦stage","On a thumbnail.",StartChoice("Middle click on a preview",["Do nothing","Close window","Minimize window"],
                    Math.Max(0,Array.IndexOf(middle,shared.MayStageMiddleClick)),index=>shared.MayStageMiddleClick=middle[index]))),
            TaggedCard("Always on top",PageCard("Pinned on top¦card",
                CardRow("Mark on pinned windows","Shows which windows stay above the others.",GestureSwitch("Highlight pinned windows",shared.HighlightPinnedWindows,value=>{shared.HighlightPinnedWindows=value;Pins();})),
                accent,color.Row)),
            TaggedCard("MayStage app rules",StageRules(surface)));
    }

    private (Border Row,Func<string> Selected) PinnedWindowColor(Settings shared)
    {
        var initial=WindowPinPolicy.ColorFor(shared,ThemePalette.LiveAccent(ThemeSurface.Island,shared));
        string selected=$"#{initial.R:X2}{initial.G:X2}{initial.B:X2}";
        var picker=new ColorPicker("Color of the pin mark",selected,FrameGlowSwatches,shared.RecentColors,value=>
        {
            if(value.Length==9&&value[0]=='#')value="#"+value[3..];
            if(FrameGlowPresets.ParseColor(value)==null)return;
            shared.PinnedWindowColor=selected=value;Save();
        },_=>Save());
        return (CardRow("Mark color¦pins","",picker),()=>selected);
    }

    // Programs whose thumbnails were set up by a right click in the stage.
    private Border StageRules(IMayDockSurfaceSettings surface)
    {
        var rules=new StackPanel();
        void Fill()
        {
            rules.Children.Clear();
            foreach(var rule in surface.MayStageAppPreferences.OrderBy(rule=>rule.Key,StringComparer.OrdinalIgnoreCase))
            {
                string id=rule.Key;
                var row=new DockPanel{Margin=new(0,3,0,3)};
                var reset=UI.CaptionButton("Restore defaults",()=>{surface.MayStageAppPreferences.Remove(id);Save();Fill();});
                DockPanel.SetDock(reset,Dock.Right);row.Children.Add(reset);
                var title=DockPersonalization.Name(surface,id,id.StartsWith("target:",StringComparison.OrdinalIgnoreCase)?Path.GetFileNameWithoutExtension(id[7..]):id);
                var label=UI.Text(title+" · "+Localization.Text(DockSelectedCustomizationUi.StageLabel(rule.Value)),12.5,SettingsTheme.Bone);
                label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;label.VerticalAlignment=VerticalAlignment.Center;label.ToolTip=id;
                row.Children.Add(label);rules.Children.Add(row);
            }
            if(surface.MayStageAppPreferences.Count==0)rules.Children.Add(UI.Caption("Nothing set up yet.",12.5,SettingsTheme.Quiet));
            else
            {
                var all=UI.CaptionButton("Reset all MayStage app rules",()=>{surface.MayStageAppPreferences.Clear();Save();Fill();});
                all.HorizontalAlignment=HorizontalAlignment.Left;all.Margin=new(0,8,0,0);rules.Children.Add(all);
            }
        }
        Fill();
        return PageCard("Program rules¦card",CardBlock("Programs set up by hand","Right-click a thumbnail in the stage.",rules));
    }

    private Border WindowZonesCard(Settings s)
    {
        var tiles=new List<(string Id,Button Tile)>();
        var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=4};
        foreach(var (id,label,lit) in new[]{("Main","Large and two¦zones",1),("Halves","Two halves¦zones",0),("Thirds","Three columns¦zones",1),("Quarters","Four parts¦zones",3)})
        {
            string layout=id;
            var tile=PetTile(WindowZonesPicture(layout,lit),label,null,s.WindowZoneLayout==layout,()=>
            {
                s.WindowZoneLayout=layout;
                foreach(var (other,button) in tiles)MarkTile(button,other==layout);
                Save();
            },captionLeft:true);
            AutomationProperties.SetAutomationId(tile,"window-zones:"+layout);
            tiles.Add((layout,tile));grid.Children.Add(tile);
        }
        // A layout of the person's own has no tile and stays as it is.
        var split=CardBlock("How to split the screen","On an upright screen the zones turn by themselves.",grid);
        void Paint()=>DependRows(split,s.WindowZonesEnabled,"Zones while dragging","MayStage","Stage look","Zones while dragging");
        var enable=CardRow("Zones while dragging","Drag a window and hold Shift. Let go over a zone, and the window fills it.",
            GestureSwitch("Zones while dragging",s.WindowZonesEnabled,value=>{s.WindowZonesEnabled=value;Paint();}));
        Paint();
        return PageCard("Window zones¦card",enable,split);
    }

    private static Border WindowZonesPicture(string layout,int lit)
    {
        var canvas=new Canvas{Width=150,Height=100};
        var shapes=WindowZonePolicy.Shapes(new Settings{WindowZoneLayout=layout},false);
        var places=WindowZonePolicy.Place(new System.Drawing.Rectangle(0,0,150,100),shapes,.5);
        for(int i=0;i<places.Length;i++)
        {
            var zone=new Border{Width=places[i].Width,Height=places[i].Height,CornerRadius=new(5),BorderThickness=new(i==lit?1.6:1),
                BorderBrush=i==lit?SettingsTheme.NeutralAccent:UI.Brush("#A0FFFFFF"),Background=UI.Brush(i==lit?"#55EFA27E":"#14FFFFFF")};
            Canvas.SetLeft(zone,places[i].X);Canvas.SetTop(zone,places[i].Y);canvas.Children.Add(zone);
        }
        var picture=new Border{Child=new Viewbox{Child=canvas,Stretch=Stretch.Uniform},CornerRadius=new(14),ClipToBounds=true,IsHitTestVisible=false,Background=PreviewCardWallpaper};
        MayFinderAppearance.Preserve(picture);
        return picture;
    }
}
