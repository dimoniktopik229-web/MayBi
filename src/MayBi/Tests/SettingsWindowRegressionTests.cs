using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal static class SettingsWindowRegressionTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}

        test("Wide MayDock cards leave room for the taskbar after fitting",()=>
        {
            double height=StudioDesktop.CardHeight(640,new Size(3200,160));
            Assert(height-16-24>0 && StudioDesktop.CardHeight(640,new Size(1280,720))==360,
                "Taskbar clearance consumed the entire desktop or ordinary cards changed scale.");
        });
        test("Put back restores only the selected display and field",()=>
        {
            var live=new Settings{MayDockIndependentDisplays=true,MayDockDisplayProfiles=[
                new(){MonitorId="left",MayDockIconSize=46},new(){MonitorId="right",MayDockSpacing=5}]};
            var draft=new SettingsDraft(live);
            var profiles=draft.Working.MayDockDisplayProfiles;
            profiles[0].MayDockIconSize=72;
            profiles[0].MayStagePreviewSize=250;
            profiles[1].MayDockSpacing=12;
            profiles.Reverse();
            profiles.Add(new(){MonitorId="new"});
            draft.Revert(draft.Changes().Single(c=>c.Reordered));
            Assert(draft.Working.MayDockDisplayProfiles[0].MonitorId=="left","Profile order was not restored.");
            draft.Revert(draft.Changes().Single(c=>c.MonitorId=="new"));
            var changes=draft.Changes().ToArray();
            Assert(changes.Length==3,"Separate profile edits were combined.");
            draft.Revert(changes.Single(c=>c.MonitorId=="left"&&c.Key=="MayDockIconSize"));
            Assert(draft.Changes().Count()==2&&draft.ApplyTo(live)&&live.MayDockDisplayProfiles[0].MayDockIconSize==46&&
                live.MayDockDisplayProfiles[0].MayStagePreviewSize==250&&live.MayDockDisplayProfiles[1].MayDockSpacing==12,
                "Reverting the icon size discarded a second change.");
        });
        test("Wallpaper header selects the same monitor as the assignment picker",()=>
        {
            var picker=new ComboBox();
            picker.Items.Add(new ComboBoxItem{Tag=new WallpaperMonitor("stable-a","A",0,default,true)});
            picker.Items.Add(new ComboBoxItem{Tag=new WallpaperMonitor("stable-b","B",1,default,false)});
            picker.Items.Add(new ComboBoxItem{Tag="All"});
            picker.SelectedIndex=0;
            SettingsWindow.WallpaperChoices(picker).ElementAt(1).Choose();
            Assert(picker.SelectedItem is ComboBoxItem{Tag:WallpaperMonitor{Id:"stable-b"}}&&
                SettingsWindow.WallpaperChoices(picker).Single(c=>c.Selected).Title==Localization.Format("Display {0}",2),
                "Header and assignment disagree on the second display.");
            SettingsWindow.WallpaperChoices(picker).Last().Choose();
            Assert(picker.SelectedItem is ComboBoxItem{Tag:"All"},"All displays was lost.");
        });
        test("Only native Settings chrome lets the system backdrop through",()=>
        {
            foreach(bool light in new[]{false,true})
                Assert(SettingsWindow.SettingsWindowPaint(light,true,true).Opacity==.75&&
                    SettingsWindow.SettingsWindowPaint(light,true).Opacity==1&&SettingsWindow.SettingsWindowPaint(light,false).Opacity==1,
                    "Native tint or solid reading paint has the wrong opacity.");
        });
        test("MayDock overview uses the selected surface for the dock and size caption",()=>
        {
            var draft=new Settings{MayDockIndependentDisplays=true,MayDockIconSize=46};
            var profile=new MayDockDisplayProfile{MayDockIconSize=72,MayDockEdge="Left"};
            var surface=SettingsWindow.CardSurface("MayDock",draft,profile);
            Assert(surface.MayDockIconSize==72&&surface.MayDockEdge=="Left","The global dock replaced the selected dock.");
            draft.MayDockIndependentDisplays=false;
            Assert(SettingsWindow.CardSurface("MayDock",draft,profile).MayDockIconSize==46,"A stale profile overrode the shared dock.");
        });
        test("Compact v1 presets keep omitted lime and round-trip explicit peach",()=>
        {
            var current=new Settings{UiAccent="#123456"};
            string? Read(string json)=>SettingsPresetFile.TryRead(json,current,out _,out var snapshot)
                ?SettingsPresetPolicy.Read(snapshot)?.UiAccent:null;
            Assert(Read("""{"format":"maybi.preset.v1","base":"defaults","values":{}}""")=="#C7FF91"&&
                Read(SettingsPresetFile.Export("Peach",new Settings(),compact:true))=="#F2A07C"&&
                Read("""{"format":"maybi.preset.v1","values":{"Width":333}}""")==current.UiAccent,
                "The compact preset base changed or leaked into a partial preset.");
        });
        test("Every pending setting has a working Put back row beyond twelve",()=>
        {
            var draft=new SettingsDraft(new Settings());
            var s=draft.Working;
            s.Clock24Hour=!s.Clock24Hour;s.ShowDate=!s.ShowDate;s.ClockSeconds=!s.ClockSeconds;
            s.MonitorNetwork=!s.MonitorNetwork;s.MonitorStorage=!s.MonitorStorage;s.MonitorProcesses=!s.MonitorProcesses;
            s.SettingsWheelZoom=!s.SettingsWheelZoom;s.SettingsShowAll=!s.SettingsShowAll;s.ReduceMotion=!s.ReduceMotion;
            s.CompactLayout=!s.CompactLayout;s.HoverPeek=!s.HoverPeek;s.DropReveal=!s.DropReveal;
            s.MayDockEnabled=!s.MayDockEnabled;s.MayDockMagnify=!s.MayDockMagnify;s.MayStageEnabled=!s.MayStageEnabled;
            var changes=draft.Changes().ToArray();
            var rows=SettingsWindow.ChangeMenuItems(draft,new(),()=>{},()=>{}).OfType<Button>().ToArray();
            Assert(changes.Length==15&&rows.Length==15,"The change list was truncated.");
            rows[^1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(draft.Changes().SequenceEqual(changes[..^1]),"The final row reverted the wrong edit.");
        });
        test("A short screen bounds the preset menu without dropping commands",()=>
        {
            var list=new StackPanel();
            for(int i=0;i<16;i++)list.Children.Add(new Button{Height=48});
            var viewport=SettingsWindow.GlassMenuViewport(list,320);
            viewport.Measure(new Size(300,double.PositiveInfinity));
            viewport.Arrange(new Rect(viewport.DesiredSize));
            viewport.UpdateLayout();
            viewport.ScrollToEnd();
            viewport.UpdateLayout();
            Assert(viewport.ActualHeight<=320&&viewport.VerticalScrollBarVisibility==ScrollBarVisibility.Auto&&
                viewport.VerticalOffset>0&&viewport.VerticalOffset==viewport.ScrollableHeight&&viewport.ExtentHeight>=16*48,
                "The menu cannot scroll through all rows.");
        });
        test("Behavior collapses the material disclosure that owns the workspace editor",()=>
        {
            var disclosure=new Expander{IsExpanded=true};
            var frame=new Border{Child=disclosure};
            var behavior=new StackPanel();
            bool closed=false;
            disclosure.Collapsed+=(_,_)=>closed=true;
            SettingsWindow.ShowWindowTab(1,[frame],behavior);
            Assert(closed&&!disclosure.IsExpanded&&frame.Visibility==Visibility.Collapsed&&behavior.Visibility==Visibility.Visible,
                "The detached editor was left open on Behavior.");
        });
        test("Follow cursor is distinct from primary and the remembered display",()=>
        {
            var settings=new Settings{DisplayMode="Follow",Monitor="saved"};
            var follow=SettingsWindow.IslandMonitorId(settings);
            Assert(follow==null&&SettingsWindow.MonitorCaption(follow)==Localization.Text("Follow cursor"),"Follow was shown as Primary.");
            settings.DisplayMode="Primary";
            Assert(SettingsWindow.IslandMonitorId(settings)=="","Primary was not selected.");
            settings.DisplayMode="Selected";
            Assert(SettingsWindow.IslandMonitorId(settings)=="saved","The remembered display was lost.");
        });
    }
}
