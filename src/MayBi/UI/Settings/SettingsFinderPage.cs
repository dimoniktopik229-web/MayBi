using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MayBi;

// The MayFinder page of mockup v3-10. The capsules on the desktop above are the real ones: a click switches one
// on or off, and the row under the pointer lights up its capsule.
public sealed partial class SettingsWindow
{
    private const string FinderLeft="left",FinderRight="right";
    private PanelSettingPreviewScene.FinderStage? finderStage;
    private string? finderHighlight;
    private CheckBox? finderLeftSwitch,finderRightSwitch;
    private static readonly string[] FinderFirstSources=["Network","Volume","Media","Timer","Weather","Battery"];

    private void MayFinderSettings()
    {
        var s=Draft;
        finderHighlight=null;finderStage=null;finderLeftSwitch=finderRightSwitch=null;
        if(MayFinderLayout.Strip(s)){StripSettings(s);return;}
        finderLeftSwitch=GestureSwitch("Show left capsule",MayFinderSlotSettings.ActiveSource(s)!="Hidden",on=>
        {
            if(on)MayFinderSlotSettings.Select(s,s.MayFinderLeftSlot!="Hidden"?s.MayFinderLeftSlot:s.CapsuleLeftOrder.FirstOrDefault()??"Network");
            else s.MayFinderTrafficEnabled=false;
        });
        finderRightSwitch=GestureSwitch("Show right capsule",s.MayFinderRightCapsuleEnabled,on=>s.MayFinderRightCapsuleEnabled=on);

        page.Children.Add(TaggedCard("MayFinder appearance",new Border{Child=new StackPanel{Children=
        {
            PageCard("MayFinder style¦card",CardBlock("How MayFinder looks","The settings below follow the style.",FinderStyles(s))),
            PageCard("Capsules¦card",
                CardRow("Switch right on the preview","Click a capsule: a dashed one is off.",new Border()),
                FinderRow(FinderLeft,CardRow("Left capsule¦row","Network speed or what you choose.",finderLeftSwitch)),
                FinderRow(FinderRight,CardRow("Right capsule¦row","Input language, icons, notifications and quick controls.",finderRightSwitch)),
                CardBlock("Look¦finder","",StageTiles("MayFinder appearance",new[]{("Glass","Glass¦finder"),("Dark","Black¦finder"),("Light","White¦finder"),("System","Like Windows¦finder")}
                    .Select(look=>(look.Item2,"",(FrameworkElement)PanelSettingPreviewScene.FinderLook(s,look.Item1),
                        (Func<bool>)(()=>s.MayFinderStyle==look.Item1),(Action)(()=>s.MayFinderStyle=look.Item1))).ToArray())),
                CardRow("Capsule transparency","The panels that open stay glass.",TrackNumber("Capsule transparency","finder-capsule-clear",s.MayFinderCapsuleTransparency,0,100,0," %",value=>s.MayFinderCapsuleTransparency=(int)value,5)),
                SmartClearRow(s))
        }}}));
        page.Children.Add(TaggedCard("Left capsule",PageCard("In the left capsule¦card",
            CardBlock("Choose one or several","Several take turns: scroll over the capsule.",FinderSources(s)))));
        page.Children.Add(PageCard("Right capsule and behavior¦card",
            FinderRow(FinderRight,CardRow("Icons on the right","",FinderIcons(s))),
            CardRow("Hide until needed","A capsule slides out when you point at the edge.",GestureSwitch("Hide MayFinder capsules until needed",s.MayFinderControlsAutoHide&&s.MayFinderLeftCapsuleAutoHide,
                on=>s.MayFinderControlsAutoHide=s.MayFinderLeftCapsuleAutoHide=on))));
        double Height()=>s.MayFinderRightCapsuleHeight>0?s.MayFinderRightCapsuleHeight:s.MayFinderLeftCapsuleHeight>0?s.MayFinderLeftCapsuleHeight:38;
        page.Children.Add(TaggedCard("Capsule sizes",PageCard("Size¦card",
            CardRow("Capsule height","",TrackNumber("Right capsule height","finder-height",Height(),32,72,38," px",value=>
                s.MayFinderLeftCapsuleHeight=s.MayFinderRightCapsuleHeight=value==38?0:value,2)),
            FinderRow(FinderRight,CardRow("Right capsule width¦row","",TrackNumber("Right capsule width","finder-right-width",s.MayFinderRightCapsuleWidth>0?s.MayFinderRightCapsuleWidth:168,140,400,168," px",
                value=>s.MayFinderRightCapsuleWidth=value==168?0:value,2))))));
        page.Children.Add(new Border{Tag="Edge monitoring",Child=FinderRare(s)});
    }

    private StackPanel FinderSources(Settings s)
    {
        var all=MayFinderSlotSettings.Sources.Where(source=>source!="Hidden").ToArray();
        var tiles=new Dictionary<string,Button>();
        void Mark(){foreach(var (source,tile) in tiles)MarkTile(tile,s.CapsuleLeftOrder.Contains(source));}
        UniformGrid Tiles(IEnumerable<string> sources)
        {
            var grid=new UniformGrid{Columns=3};
            foreach(string id in sources)
            {
                string source=id;
                var tile=PetTile(PanelSettingPreviewScene.FinderSource(s,source),MayFinderSlotSettings.Caption(source)+"¦finder",null,s.CapsuleLeftOrder.Contains(source),()=>
                {
                    // One always stays: an empty capsule is switched off by its own row.
                    if(s.CapsuleLeftOrder.Contains(source))MayFinderSlotSettings.Remove(s,source);
                    else{s.CapsuleLeftOrder.Add(source);if(MayFinderSlotSettings.ActiveSource(s)!="Hidden")s.MayFinderLeftSlot=source;}
                    Mark();Save();
                },captionLeft:true);
                AutomationProperties.SetAutomationId(tile,"finder-source:"+source);
                tiles[source]=tile;grid.Children.Add(tile);
            }
            return grid;
        }
        var first=Tiles(FinderFirstSources);UI.LocalizedName(first,"Left capsule content");
        var rest=Tiles(all.Except(FinderFirstSources));rest.Visibility=Visibility.Collapsed;
        var more=PagePill("5 more: focus, reminder, clipboard, quiet mode, actions",()=>{});
        more.HorizontalAlignment=HorizontalAlignment.Left;more.Margin=new(0,8,0,0);
        more.Click+=(_,_)=>{more.Visibility=Visibility.Collapsed;rest.Visibility=Visibility.Visible;};
        if(all.Except(FinderFirstSources).Any(s.CapsuleLeftOrder.Contains)){more.Visibility=Visibility.Collapsed;rest.Visibility=Visibility.Visible;}
        return new StackPanel{Children={first,rest,more}};
    }

    // Several buttons can be on at once, so the list stays open while they are ticked.
    private Button FinderIcons(Settings s)
    {
        var button=PagePill("Icons on the right",()=>{});
        var menu=new ContextMenu{PlacementTarget=button,Placement=PlacementMode.Bottom};
        string[] Chosen()=>MayFinderRightIcons.Normalize(s.MayFinderRightIcons).Split(',');
        void Count()
        {
            var words=UI.Text(Localization.Format("Chosen: {0}",Chosen().Length),13,SettingsTheme.Bone);words.VerticalAlignment=VerticalAlignment.Center;
            var arrow=Icons.Create("chevron",11,SettingsTheme.Quiet);arrow.Margin=new(34,1,0,0);
            button.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={words,arrow}};
        }
        foreach(string id in MayFinderRightIcons.Ids)
        {
            var item=new MenuItem{Header=Localization.Text(id switch{"Language"=>"Input language¦finder","Tray"=>"Program icons¦finder","Notifications"=>"Notifications","Control"=>"Quick controls¦finder",_=>id}),
                IsCheckable=true,StaysOpenOnClick=true,IsChecked=Chosen().Contains(id)};
            item.Click+=(_,_)=>
            {
                var kept=MayFinderRightIcons.Ids.Where(other=>other==id?item.IsChecked:Chosen().Contains(other)).ToArray();
                // The last one cannot go: an empty capsule would have nothing to show.
                if(kept.Length==0){item.IsChecked=true;return;}
                s.MayFinderRightIcons=string.Join(",",kept);Count();Save();
            };
            menu.Items.Add(item);
        }
        button.Click+=(_,_)=>menu.IsOpen=true;
        Count();
        return button;
    }

    private Border FinderRow(string side,Border row)
    {
        row.CornerRadius=new(10);
        void Update()
        {
            bool on=row.IsMouseOver||row.IsKeyboardFocusWithin;
            row.Background=on&&!Accessibility.HighContrast?UI.Brush(MayFinderAppearance.Light?"#0C000000":"#0CFFFFFF"):Brushes.Transparent;
            if(on)finderHighlight=side;else if(finderHighlight==side)finderHighlight=null;
            finderStage?.Highlight(finderHighlight);
            if(inspectedSetting==null&&current=="MayFinder")FinderCaption();
        }
        row.MouseEnter+=(_,_)=>Update();row.MouseLeave+=(_,_)=>Update();
        row.IsKeyboardFocusWithinChanged+=(_,_)=>Update();
        MayFinderAppearance.Preserve(row);
        return row;
    }

    private void ShowFinderStage()
    {
        if(desktopOverviewScene==null)
        {
            // Mockup v3-10: the caption and the preview buttons stand in a dark strip above the screen, clear of the capsules.
            const double strip=52;
            var desk=CardDesktopScene(CardDesktopHeight-strip);
            desk.OwnElement=true;
            desk.Decorate=(layer,s)=>
            {
                finderStage=PanelSettingPreviewScene.DrawFinderStage(layer,s,desk.IslandBounds,PickFinderCapsule);
                finderStage.Highlight(finderHighlight);
            };
            desk.Paint(Draft);
            var frame=Framed(desk);
            frame.Padding=new(0,strip,0,0);frame.Background=UI.Brush("#16171C");
            desktopOverviewScene=frame;
        }
        appearancePreviewBody.Child=desktopOverviewScene;
        FinderCaption();
    }

    private void FinderCaption()
    {
        if(MayFinderLayout.Strip(Draft)){appearancePreviewName.Text=desktopOverviewTitle=Localization.Text(FinderLayouts.First(l=>l.Layout==Draft.MayFinderLayout).Name);appearancePreviewValue.Text="";return;}
        appearancePreviewName.Text=desktopOverviewTitle=Localization.Text(finderHighlight==null?"Click a capsule¦preview":"Highlighted¦preview");
        appearancePreviewValue.Text=finderHighlight==null?"":Localization.Text(finderHighlight==FinderLeft?"left capsule¦preview":"right capsule¦preview");
    }

    // The scene and the rows are two handles of the same switches.
    private void PickFinderCapsule(string side)
    {
        if((side==FinderLeft?finderLeftSwitch:finderRightSwitch) is {} toggle)toggle.IsChecked=toggle.IsChecked!=true;
    }

    private FrameworkElement FinderRare(Settings s)
    {
        double leftWidth=Math.Round(MayFinderCapsuleSizing.Left(new Settings(),MayFinderSlotSettings.ActiveSource(s)).Width);
        var pins=new List<UIElement>
        {
            CardRow("CPU¦pin","",GestureSwitch("Pin CPU",s.MayFinderEdgeCpuEnabled,on=>s.MayFinderEdgeCpuEnabled=on)),
            CardRow("Memory¦pin","",GestureSwitch("Pin RAM",s.MayFinderEdgeRamEnabled,on=>s.MayFinderEdgeRamEnabled=on)),
            CardRow("Graphics card¦pin","",GestureSwitch("Pin GPU",s.MayFinderEdgeGpuEnabled,on=>s.MayFinderEdgeGpuEnabled=on)),
            CardRow("Network¦pin","",GestureSwitch("Pin network",s.MayFinderEdgeNetworkEnabled,on=>s.MayFinderEdgeNetworkEnabled=on))
        };
        var drives=new WrapPanel();
        foreach(string drive in MayFinderDrivePins.Available().Concat(["C:"]).Concat(MayFinderDrivePins.Selected(s)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string id=drive,caption=Localization.Format("Pin disk {0}",id);
            var toggle=new CheckBox{Content=id,IsChecked=MayFinderDrivePins.Enabled(s,id),Foreground=SettingsTheme.Bone,VerticalAlignment=VerticalAlignment.Center,Margin=new(18,0,0,0)};
            AutomationProperties.SetAutomationId(toggle,"Pin disk "+id);AutomationProperties.SetName(toggle,caption);
            void Changed(object _,RoutedEventArgs args){MayFinderDrivePins.Set(s,id,toggle.IsChecked==true);Save();}
            toggle.Checked+=Changed;toggle.Unchecked+=Changed;drives.Children.Add(toggle);
        }
        pins.Add(CardRow("Disks¦pin","Free space.",drives));
        pins.Add(CardRow("Disk activity¦pin","",GestureSwitch("Pin disk activity",s.MayFinderEdgeDiskActivityEnabled,on=>s.MayFinderEdgeDiskActivityEnabled=on)));
        string[] directions=["Vertical","Horizontal"];
        return RareSettings("Rare MayFinder settings","20 rare settings: sizes, number tiles near Start and traffic by program",
            PageCard("Left capsule¦card",
                FinderRow(FinderLeft,CardRow("Left capsule width¦row","",TrackNumber("Left capsule width","finder-left-width",s.MayFinderLeftCapsuleWidth>0?s.MayFinderLeftCapsuleWidth:leftWidth,108,360,leftWidth," px",
                    value=>s.MayFinderLeftCapsuleWidth=value==leftWidth?0:value,2)))),
            PageCard("Number tiles near Start¦card",pins.ToArray()),
            TaggedCard("Monitoring placement",PageCard("Where the tiles stand¦card",
                CardRow("In a row or a column","",StartChoice("Mini-widget direction",["Column¦pins","Row¦pins"],Math.Max(0,Array.IndexOf(directions,s.MayFinderMonitoringDirection)),index=>s.MayFinderMonitoringDirection=directions[index])),
                CardRow("One glass for all","",GestureSwitch("Shared glass background",s.MayFinderMonitoringJoined,on=>s.MayFinderMonitoringJoined=on)),
                CardRow("Move with the mouse","While on, a click does not open details.",GestureSwitch("Move monitoring pins",s.MayFinderMonitoringMoveEnabled,on=>s.MayFinderMonitoringMoveEnabled=on)),
                CardRow("Snap to a grid","",GestureSwitch("Snap monitoring pins to grid",s.MayFinderMonitoringSnapToGrid,on=>s.MayFinderMonitoringSnapToGrid=on)),
                CardRow("Grid step","",TrackNumber("Monitoring grid size","finder-grid",s.MayFinderMonitoringGridSize,8,64,16," px",value=>s.MayFinderMonitoringGridSize=(int)value,4)),
                CardRow("Put the tiles back","To their usual place near Start.",StartPill("Reset monitoring positions","Put back¦pins",()=>{s.MayFinderMonitoringPositions.Clear();Save();})))),
            TaggedCard("Refresh frequency",FinderIntervals(s)),
            TaggedCard("Traffic counting by app",PageCard("Traffic by program¦card",CardBlock("MayBi service¦row","Counts the traffic of each program from the start of Windows.",NetworkServicePanel()))));
    }

    private Border FinderIntervals(Settings s)
    {
        var inherited=new List<ComboBoxItem>();
        void Captions(){foreach(var item in inherited)item.Content=Localization.Format("Like all ({0} s)",s.MonitoringIntervalSeconds);}
        Border Choice(string row,string name,int value,Action<int> set,bool inherit=true)
        {
            var choice=new ComboBox{SelectedValuePath="Tag",MinWidth=180};
            if(inherit){var item=new ComboBoxItem{Tag=0};choice.Items.Add(item);inherited.Add(item);}
            foreach(int seconds in MonitoringPolicy.Seconds)choice.Items.Add(new ComboBoxItem{Tag=seconds,Content=Localization.Format("{0} s¦interval",seconds)});
            choice.SelectedValue=value;UI.LocalizedName(choice,name);
            choice.SelectionChanged+=(_,_)=>{if(choice.SelectedValue is int selected){set(selected);Captions();Save();}};
            return CardRow(row,inherit?"":"How often the numbers change.",choice);
        }
        var card=PageCard("How often to refresh¦card",
            Choice("All together¦interval","Global interval",s.MonitoringIntervalSeconds,value=>s.MonitoringIntervalSeconds=value,false),
            Choice("CPU¦interval","CPU interval",s.MonitoringCpuIntervalSeconds,value=>s.MonitoringCpuIntervalSeconds=value),
            Choice("Memory¦interval","RAM interval",s.MonitoringRamIntervalSeconds,value=>s.MonitoringRamIntervalSeconds=value),
            Choice("Graphics card¦interval","GPU interval",s.MonitoringGpuIntervalSeconds,value=>s.MonitoringGpuIntervalSeconds=value),
            Choice("Network¦interval","Network interval",s.MonitoringNetworkIntervalSeconds,value=>s.MonitoringNetworkIntervalSeconds=value),
            Choice("Disk¦interval","Disk interval",s.MonitoringDiskIntervalSeconds,value=>s.MonitoringDiskIntervalSeconds=value));
        Captions();
        return card;
    }
}
