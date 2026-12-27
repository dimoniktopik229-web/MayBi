using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// The page "Windows integration" of mockup v3-31 (mk35-31): tabs of cards. The File Explorer tab stays as it was.
public sealed partial class SettingsWindow
{
    private static readonly (string Label,string Section)[] WindowsTabs=
    [
        ("Taskbars¦win",WindowsTaskbarSection),
        ("Desktop and Start¦win","Desktop and Start"),
        ("Volume¦win","Windows volume keys"),
        ("Media files¦win","Windows media defaults"),
        ("Appearance¦win","Windows appearance mods"),
        ("File Explorer¦win","Windows File Explorer")
    ];
    private int windowsTab;
    private bool windowsPlayerView;
    private Action<int>? selectWindowsTab;
    private Action<bool>? selectWindowsMediaView;

    private void WindowsIntegrationSettings()
    {
        var controls=new Dictionary<string,Control>(StringComparer.Ordinal);
        var supplements=new Dictionary<string,FrameworkElement>(StringComparer.Ordinal);
        AddGeneralWindowsControls(controls,supplements);
        AddWindowsAppearanceControls(controls,supplements);
        var options=WindowsIntegrationGroups.SelectMany(group=>group.Options).ToDictionary(option=>option.Id);
        T Named<T>(string id,T control) where T:FrameworkElement=>Identified(control,id,options[id].Title);
        Control Item(string id)=>Named(id,controls[id]);
        Button Act(string id){var button=(Button)Item(id);Pill(button,false);return button;}

        var strip=new SettingsTabStrip();
        var views=new[]
        {
            WindowsTaskbarTab(Item,Act,supplements),
            WindowsDesktopTab(Item),
            WindowsVolumeTab(Item,supplements),
            WindowsMediaTab(Item,Act,supplements),
            WindowsAppearanceTab(controls,supplements,Named),
            WindowsExplorerTab(Item,Act,supplements)
        };
        for(int i=0;i<views.Length;i++)
        {
            int tab=i;
            strip.Add(WindowsTabs[i].Label,"windows-tab:"+i,()=>selectWindowsTab?.Invoke(tab));
            page.Children.Add(views[i]);
        }
        page.Children.Add(CompactReset(()=>ResetPreferences(current),"category-reset"));
        pageTabsHost.Content=strip;
        selectWindowsTab=selected=>
        {
            windowsTab=selected;
            for(int i=0;i<views.Length;i++)views[i].Visibility=i==selected?Visibility.Visible:Visibility.Collapsed;
            strip.Select(selected);
        };
        selectWindowsTab(windowsTab);
    }

    private void RevealWindowsTab(string section,string control)
    {
        int tab=Array.FindIndex(WindowsTabs,item=>item.Section==section);
        if(tab>=0)selectWindowsTab?.Invoke(tab);
        if(section=="Windows media defaults")
            selectWindowsMediaView?.Invoke(control.Length>0&&!control.EndsWith(":mediaRegistration",StringComparison.Ordinal)&&!control.EndsWith(":mediaDefaults",StringComparison.Ordinal));
    }

    private static StackPanel WindowsView(string section,params UIElement[] cards)=>new(){Children={TabPart(section,cards)}};

    // A change to several settings at once: they are staged like any other and the page shows them.
    private Border WindowsRestoreCard(string name,string help,string id,Action restore)
    {
        var button=PagePill("Restore¦win",()=>{restore();Save();Navigate(current);});
        AutomationProperties.SetAutomationId(button,"windows-restore:"+id);
        AutomationProperties.SetName(button,Localization.Text(name));
        return PageCard("Restore as in Windows¦win",CardRow(name,help,button));
    }

    private StackPanel WindowsTaskbarTab(Func<string,Control> item,Func<string,Button> act,Dictionary<string,FrameworkElement> supplements)
    {
        var modifiers=(ComboBox)item("windowsTaskbarModifiers");
        var key=(ComboBox)item("windowsTaskbarKey");
        key.MinWidth=72;key.MinHeight=34;
        // Mockup mk35-31: the three pairs as buttons, the letter in a list. A letter is a key, never translated.
        ShowSegments(modifiers);
        foreach(var letter in key.Items.OfType<ComboBoxItem>())letter.Content=(string)letter.Tag+"\u200B";
        var keys=Side(modifiers,key);
        var status=supplements["windowsTaskbars"];status.Margin=new(0,3,0,0);
        var recovery=RowHeading(RowBadge("Shortcut to bring it back"),RowTitle("Shortcut to bring it back"),"");
        ((StackPanel)recovery.Children[1]).Children.Add(status);
        var toggle=act("windowsTaskbarToggle");
        toggle.Content=UI.Caption(app.WindowsShell?.Hidden==true?"Show¦taskbar":"Hide¦taskbar",13);
        var restoreBars=act("windowsTaskbarRestore");restoreBars.Content=UI.Caption("Restore¦win",13);
        var rows=new List<UIElement>
        {
            CardRow("Allow hiding","Hidden after Apply, once the shortcut that brings it back works.",item("windowsTaskbars")),
            CardRow(RowLayout(recovery,keys,pills:true)),
            CardRow("Hide or show now","",toggle),
            CardRow("Keep clear of Windows taskbar","MayDock stands above it while it is visible.",item("dockTaskbar"))
        };
        if(supplements.TryGetValue("dockTaskbar",out var dock)){dock.Margin=new(RowTextInset+2,0,0,6);rows.Add(dock);}
        var hide=PageCard("Hide the Windows taskbar¦win",rows.ToArray());
        var restore=PageCard("Restore as in Windows¦win",
            CardRow("Restore Windows taskbars","It asks first. Also in the MayBi menu by the clock.",restoreBars));
        return WindowsView(WindowsTaskbarSection,hide,restore);
    }

    private StackPanel WindowsDesktopTab(Func<string,Control> item)=>WindowsView("Desktop and Start",
        PageCard("Desktop and Start",
            CardRow("MayBi desktop context menu","The right mouse button. With Shift the Windows menu opens.",item("desktopContextMenu")),
            CardRow("Win opens MayBi Start","Ctrl + Win opens Windows Start. Games are not disturbed.",item("winStart"))),
        WindowsRestoreCard("Restore the menu and Start","The right button and Win work as in Windows again.","desktop",
            ()=>{Draft.DesktopContextMenuEnabled=false;Draft.StartMenuWinKey=false;}));

    private StackPanel WindowsVolumeTab(Func<string,Control> item,Dictionary<string,FrameworkElement> supplements)
    {
        var picture=VolumeIslandPicture();picture.Margin=new(RowTextInset,0,0,8);
        var style=(Button)supplements["volumeKeys"];style.Content=UI.Caption("Open¦action",13);Pill(style,false);
        return WindowsView("Windows volume keys",
            // One block, so that no line cuts the picture off from its row.
            PageCard("Volume keys¦win",new StackPanel{Children=
            {
                CardRow("Show the volume in MayBi","Instead of the Windows window. Some keyboards keep the Windows one.",item("volumeKeys")),
                picture,
                CardRow("Indicator look","On the “Music and sound” page.",style)
            }}),
            WindowsRestoreCard("Restore the volume window","The keys show the Windows volume again.","volume",()=>Draft.ReplaceSystemVolumeKeys=false));
    }

    // Mockup mk35-31: the island as it looks while a volume key is pressed, with the look chosen on the sound page.
    private Border VolumeIslandPicture()
    {
        var s=MusicSettings(Draft);
        var (island,_)=MusicIsland(s,new(340,36),true,surface=>
        {
            var ink=SettingEffectPreview.CapsuleInk(s,true);
            var meter=new IslandFeedbackMeter();
            double start=22,reserve=28;
            bool line=s.IslandVolumeLook==IslandFeedbackLook.Line;
            if(!line)meter.Show(s.IslandVolumeLook,s.IslandVolumeLook==IslandFeedbackLook.Fill?new Rect(0,0,surface.Width,surface.Height)
                :new Rect(start+IslandFeedbackMeter.IconGap,0,surface.Width-start-IslandFeedbackMeter.IconGap-reserve-IslandFeedbackMeter.NumberPlace,surface.Height),
                ((SolidColorBrush)SettingsTheme.NeutralAccent).Color,.62);
            var icon=Icons.Create("volume",16,ink);icon.HorizontalAlignment=HorizontalAlignment.Left;icon.VerticalAlignment=VerticalAlignment.Center;icon.Margin=new(start,0,0,0);
            var number=UI.Text("62 %",12.5,ink);number.FontWeight=FontWeights.Bold;number.HorizontalAlignment=HorizontalAlignment.Right;number.VerticalAlignment=VerticalAlignment.Center;number.Margin=new(0,0,reserve,0);
            var scene=new Grid{Width=surface.Width,Height=surface.Height,Children={meter,icon,number}};
            if(line)
            {
                // The thin line along the bottom, as the real island draws its default look (ProgressIsland).
                double width=surface.Width-start-reserve;
                number.Margin=new(0,0,reserve,4);
                var fill=new Border{Width=width*.62,HorizontalAlignment=HorizontalAlignment.Left,CornerRadius=new(1),Background=ThemePalette.ProgressBrush(s)};
                scene.Children.Add(new Border{Child=fill,Width=width,Height=2,CornerRadius=new(1),Background=UI.Brush("#26FFFFFF"),
                    HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new(start,surface.Height-5,0,0)});
            }
            return scene;
        });
        island.VerticalAlignment=VerticalAlignment.Top;island.HorizontalAlignment=HorizontalAlignment.Center;
        island.LayoutTransform=new ScaleTransform(1.2,1.2);
        // Our own drawn mountain, the same picture as the installer's.
        var picture=new Border{Height=150,CornerRadius=new(14),IsHitTestVisible=false,Child=island,
            Background=new ImageBrush(new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/Art/maybi-mountain.jpg"))){Stretch=Stretch.UniformToFill}};
        AutomationProperties.SetName(picture,Localization.Text("Indicator look"));
        MayFinderAppearance.Preserve(picture);
        return picture;
    }

    private StackPanel WindowsMediaTab(Func<string,Control> item,Func<string,Button> act,Dictionary<string,FrameworkElement> supplements)
    {
        var status=supplements["mediaRegistration"];status.Margin=new(RowTextInset+2,0,0,6);
        var defaults=act("mediaDefaults");defaults.Content=UI.Caption("Windows settings¦win",13);
        var offer=CardRow("Offer MayBi for photo, video and audio files","Still a beta, better left off. After Apply, Windows settings open.",item("mediaRegistration"));
        // Mockup mk35-31: the warning is red.
        if(SettingTree(offer).OfType<TextBlock>().FirstOrDefault(text=>text.FontSize==12) is {} help&&help.Text.IndexOf('.') is >0 and var stop)
        {
            string said=help.Text;
            help.Inlines.Clear();
            help.Inlines.Add(new System.Windows.Documents.Run(said[..(stop+1)]){Foreground=UI.Brush("#F87171"),FontWeight=FontWeights.SemiBold});
            help.Inlines.Add(new System.Windows.Documents.Run(said[(stop+1)..]));
        }
        var open=new StackPanel{Children=
        {
            PageCard("What opens them¦win",
                offer,
                status,
                CardRow("Default apps for media","",defaults)),
            WindowsRestoreCard("Restore the Windows apps","Files open in the previous programs again.","media",()=>Draft.LocalMediaRegistrationEnabled=false)
        }};
        var rewind=(ComboBox)item("mediaRewind");var forward=(ComboBox)item("mediaForward");
        var colors=MediaMenuColorRows((StackPanel)supplements["mediaMenuColors"]);
        ShowSegments(rewind);ShowSegments(forward);
        var tools=PageCard("MayBi player¦win",
                CardRow("Show media tools on open","Or with the arrow at the top and Ctrl + T.",item("mediaExpanded")),
                CardRow("Keep player windows on top","",item("mediaPinned")),
                CardRow("Play video and audio automatically","",item("mediaAutoPlay")),
                CardRow(RowLayout(RowHeading(RowBadge("Rewind step"),RowTitle("Rewind step"),"The button or the Left key."),rewind,pills:true)),
                CardRow(RowLayout(RowHeading(RowBadge("Fast-forward step"),RowTitle("Fast-forward step"),"The button or the Right key."),forward,pills:true)));
        MarkUnfinished(tools);
        var player=new StackPanel{Children={tools,PageCard("Player menu colours¦win",colors)}};
        // Each colour is a row of its own, so the card draws a line between them.
        var which=StartChoice("What opens them or the player¦win",[Localization.Text("What opens them¦win"),Localization.Text("MayBi player¦win")],
            windowsPlayerView?1:0,index=>selectWindowsMediaView?.Invoke(index==1));
        which.HorizontalAlignment=HorizontalAlignment.Left;which.Margin=new(0,8,0,0);
        AutomationProperties.SetAutomationId(which,"windows-media-view");
        ShowSegments(which);
        selectWindowsMediaView=shown=>
        {
            windowsPlayerView=shown;which.SelectedIndex=shown?1:0;
            open.Visibility=shown?Visibility.Collapsed:Visibility.Visible;
            player.Visibility=shown?Visibility.Visible:Visibility.Collapsed;
        };
        selectWindowsMediaView(windowsPlayerView);
        return WindowsView("Windows media defaults",which,open,player);
    }

    // Mockup mk35-31: the player is still being built, and its card says so beside the name.
    private static void MarkUnfinished(Border card)
    {
        if(card.Child is not StackPanel body||body.Children[0] is not TextBlock heading)return;
        body.Children.RemoveAt(0);
        var words=UI.Caption("In progress¦finder",11.5,UI.Brush("#33190D"));words.FontWeight=FontWeights.SemiBold;
        var chip=new Border{Child=words,Background=SettingsTheme.NeutralAccent,CornerRadius=new(10),Padding=new(9,1,9,2),Margin=new(14,0,0,4),VerticalAlignment=VerticalAlignment.Center};
        MayFinderAppearance.Preserve(chip);
        heading.VerticalAlignment=VerticalAlignment.Center;
        body.Children.Insert(0,new StackPanel{Orientation=Orientation.Horizontal,Children={heading,chip}});
    }

    // Three ready colours and «Own», which opens the full picker under the row.
    private UIElement[] MediaMenuColorRows(StackPanel colors)
    {
        var pickers=colors.Children.OfType<ColorPicker>().ToArray();colors.Children.Clear();var rows=new List<UIElement>();
        var names=new[]{"Menu background","Menu selection"};
        var ready=new[]{new[]{"#242527","#1C292D","#F3F0EB"},new[]{"#40464B","#3F5F63","#DED8CF"}};
        var values=new Func<string>[]{()=>Draft.LocalMediaMenuColor,()=>Draft.LocalMediaMenuSelection};
        for(int i=0;i<pickers.Length;i++)
        {
            var picker=pickers[i];var value=values[i];string name=names[i];
            picker.Visibility=Visibility.Collapsed;picker.Margin=new(RowTextInset+2,0,0,8);
            var dots=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            var rings=new List<(Border ring,string color)>();
            void Mark(){foreach(var (ring,color) in rings)ring.BorderBrush=color.Equals(value(),StringComparison.OrdinalIgnoreCase)?SettingsTheme.NeutralAccent:Brushes.Transparent;}
            foreach(string color in ready[i])
            {
                var dot=new System.Windows.Shapes.Ellipse{Width=30,Height=30,Fill=UI.Brush(color),Stroke=UI.Brush("#33FFFFFF"),StrokeThickness=1};
                var ring=new Border{Child=dot,CornerRadius=new(19),BorderThickness=new(2),Padding=new(2),Margin=new(0,0,2,0)};
                var button=UI.Button(name+" "+color,()=>{picker.Choose(color);Mark();});
                button.Content=ring;button.Padding=new(0);button.MinHeight=38;button.MinWidth=0;button.Background=Brushes.Transparent;button.BorderThickness=new(0);
                MayFinderAppearance.Preserve(dot);
                rings.Add((ring,color));dots.Children.Add(button);
            }
            var own=PagePill("Own colour",()=>picker.Visibility=picker.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible);
            own.Content=Localization.Text("Own¦wallpaper");own.Margin=new(10,0,0,0);UI.LocalizedName(own,name+" color picker");
            dots.Children.Add(own);
            picker.PreviewValueChanged+=Mark;Mark();
            rows.Add(new StackPanel{Children={CardRow(RowLayout(RowHeading(RowBadge(name),RowTitle(name),""),dots)),picker}});
        }
        return rows.ToArray();
    }

    private StackPanel WindowsExplorerTab(Func<string,Control> item,Func<string,Button> act,Dictionary<string,FrameworkElement> supplements)
    {
        // The note stays with its switch; the manager's row loses its own line, the card draws one.
        var details=(StackPanel)supplements["explorerReplacement"];
        var state=(TextBlock)details.Children[0];var manager=(Border)details.Children[1];details.Children.Clear();
        state.Margin=new(RowTextInset+2,0,0,6);manager.Margin=new(0);
        foreach(var line in ((Grid)manager.Child).Children.OfType<Border>().Where(part=>Equals(part.Tag,RowLine)))line.Visibility=Visibility.Collapsed;
        var back=act("explorerReplacementRestore");back.Content=UI.Caption("Restore¦win",13);
        return WindowsView("Windows File Explorer",PageCard("Windows File Explorer",
            new StackPanel{Children={CardRow("Use the selected file manager in Windows","Open folders, drives and Win+E with the selected file manager.",item("explorerReplacement")),state}},
            manager,
            CardRow("Restore Windows File Explorer","Return folder opening and Win+E to their previous Windows handlers.",back)));
    }
}
