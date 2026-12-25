using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// The tab "Appearance" of the Windows page (mockup mk35-31-bit).
public sealed partial class SettingsWindow
{
    private StackPanel WindowsAppearanceTab(Dictionary<string,Control> controls,Dictionary<string,FrameworkElement> supplements,
        Func<string,Control,Control> named)
    {
        Control Item(string id)=>named(id,controls[id]);
        void Stage(){Save();Navigate(current);}
        var cards=new List<UIElement>();

        cards.Add(WindowsGenieScene());

        var genieSwitch=(CheckBox)Item("macos-minimize-animation");
        var genie=DockGenieOptions.From(Draft);
        var style=StartChoice("Genie animation style",[Localization.Text("Classic¦window look"),Localization.Text("Modern")],genie.Modern?1:0,
            index=>Draft.MayDockGenieAnimationStyle=index==1?"modern":"classic");
        AutomationProperties.SetAutomationId(style,"maydock-genie-style");
        var duration=IllustratedSlider(genie.DurationMs,DockGenieOptions.MinimumMs,DockGenieOptions.MaximumMs,"ms",
            value=>Draft.MayDockGenieAnimationDurationMs=(int)value);
        duration.Width=260;
        var restoreToo=GeneralSwitch(Draft.MayDockGenieAnimateRestore,value=>Draft.MayDockGenieAnimateRestore=value);
        UI.LocalizedName(restoreToo,"Genie on restore too");AutomationProperties.SetAutomationId(restoreToo,"maydock-genie-animate-restore");
        var genieRows=new StackPanel{Children=
        {
            CardRow(RowLayout(RowHeading(RowBadge("Genie style"),RowTitle("Genie style"),""),style,pills:true)),
            CardRow("Genie duration","",duration),
            CardRow("Genie on restore too","",restoreToo)
        }};
        cards.Add(PageCard("Minimising windows¦win",
            CardRow("Genie minimise","The window pours into its icon in MayDock.",genieSwitch),genieRows));
        void GenieNeed()=>DependRows(genieRows,genieSwitch.IsChecked==true,"Genie minimise",WindowsIntegrationCategory,"Windows appearance mods",GeneralControlId("macos-minimize-animation"),"Turn on Genie first¦need");
        genieSwitch.Checked+=(_,_)=>GenieNeed();genieSwitch.Unchecked+=(_,_)=>GenieNeed();GenieNeed();

        // Frames: the switch, the two looks drawn side by side, and the rare choice for dialogs.
        var borders=(CheckBox)Item("invisible-borders");
        var special=GeneralSwitch(Draft.InvisibleWindowBordersSpecialWindows,value=>Draft.InvisibleWindowBordersSpecialWindows=value);
        UI.LocalizedName(special,"Dialogs and tool windows too");AutomationProperties.SetAutomationId(special,"system-borders-special-windows");
        special.IsEnabled=WindowBorderController.IsSupported;
        var framePreview=PagePill("Open live preview",()=>app.WindowBorders?.OpenPreview(this,Draft.InvisibleWindowBordersEnabled));
        framePreview.IsEnabled=app.WindowBorders!=null;AutomationProperties.SetAutomationId(framePreview,"system-borders-preview");
        var frames=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        void Choose(bool value){borders.IsChecked=value;}
        var framed=PetTile(FrameSpecimen(true),"With a frame",null,borders.IsChecked!=true,()=>Choose(false),captionLeft:true);
        var bare=PetTile(FrameSpecimen(false),"Without a frame",null,borders.IsChecked==true,()=>Choose(true),captionLeft:true);
        framed.IsEnabled=bare.IsEnabled=WindowBorderController.IsSupported;
        frames.Children.Add(framed);frames.Children.Add(bare);
        borders.Checked+=(_,_)=>{MarkTile(framed,false);MarkTile(bare,true);};
        borders.Unchecked+=(_,_)=>{MarkTile(framed,true);MarkTile(bare,false);};
        frames.Margin=new(RowTextInset,0,0,0);
        cards.Add(PageCard("Window frame¦win",
            CardRow("Windows without a frame","Rounded corners stay.",borders),
            frames,
            CardRow("Dialogs and tool windows too","",special),
            CardRow("Preview the Windows border","",framePreview)));

        cards.Add(WindowsSettingsThemeCard(Item("windows-11-settings-styler")));
        cards.Add(WindowsRunCard((CheckBox)Item("modern-run-dialog-ui")));
        cards.Add(WindowsCopyCard(Item("file-operation-styler"),supplements["file-operation-styler"]));
        cards.AddRange(WindowsSteamCards((CheckBox)Item("explorer-steam-games")));
        cards.Add(WindowsRestoreCard("Restore the Windows look","Turns off everything on this tab.","appearance",()=>
        {
            Draft.MayDockGenieAnimationEnabled=false;Draft.InvisibleWindowBordersEnabled=false;app.WindowBorders?.UpdatePreview(false);
            Draft.SettingsStylerEnabled=false;Draft.NativeRunDialogEnabled=false;Draft.SteamExplorerEnabled=false;Draft.MayFilesOperationStyleEnabled=false;
        }));
        return WindowsView("Windows appearance mods",cards.ToArray());
    }

    // The head of the tab, as on the other pages (mockup mk35-31-bit): the desktop, what is shown, and the motion itself.
    private Border WindowsGenieScene()
    {
        var parts=(StackPanel)MayDockGenieAnimationPreview();
        var animation=(DockGeniePreview)parts.Children[0];var replay=(Button)parts.Children[1];
        parts.Children.Clear();
        animation.OnWallpaper=true;animation.Width=420;animation.LayoutTransform=new ScaleTransform(1.7,1.7);
        animation.HorizontalAlignment=HorizontalAlignment.Center;animation.VerticalAlignment=VerticalAlignment.Bottom;
        Pill(replay,false);replay.HorizontalAlignment=HorizontalAlignment.Right;replay.VerticalAlignment=VerticalAlignment.Top;replay.Margin=new(12);
        var scene=new Grid{Height=280,ClipToBounds=true,Children={animation,DesktopPreviewLabel("Genie minimise"),replay}};
        var card=new Border{Child=scene,CornerRadius=new(24),Margin=new(0,0,0,10),
            Background=new ImageBrush(new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/Art/maybi-mountain.jpg"))){Stretch=Stretch.UniformToFill}};
        card.SizeChanged+=(_,e)=>scene.Clip=new RectangleGeometry(new Rect(e.NewSize),24,24);
        MayFinderAppearance.Preserve(card);
        return card;
    }

    // A drawn window, with the thin system outline or without it.
    // One large corner of a window, so that the difference the outline makes is seen.
    private static Border FrameSpecimen(bool framed)
    {
        var title=new Border{Height=34,CornerRadius=new(14,0,0,0),Background=UI.Brush("#3A3A3D")};
        var window=new Border{CornerRadius=new(16,0,0,0),Background=UI.Brush("#2A2A2D"),BorderThickness=new(framed?3:0,framed?3:0,0,0),BorderBrush=UI.Brush("#B9C4D6"),
            Child=new StackPanel{Children={title}},Margin=new(46,28,0,0)};
        return new Border{Height=110,CornerRadius=new(14),ClipToBounds=true,Background=new LinearGradientBrush(Color.FromRgb(0x4A,0x6A,0x8C),Color.FromRgb(0x1F,0x2A,0x3A),90),Child=window};
    }

    private Border WindowsSettingsThemeCard(Control toggle)
    {
        var picture=new ContentControl{Focusable=false};
        var list=new StackPanel();
        var buttons=new Dictionary<string,Button>();
        void Show(string id)
        {
            var found=SettingsStylerReferences.FirstOrDefault(theme=>theme.Id==id);
            var reference=found.Reference??WindhawkCatalog.Find(SettingsStylerId)!;
            picture.Content=WindhawkAuthorPreview.Create(reference,app.DiagnosticMode);
            foreach(var (key,button) in buttons)MarkTile(button,key==id);
        }
        string[] order=["Translucent Seamless","Translucent Settings11","WindowGlass","StoreFrame11","OLED (Modrinth Green)","OLED (System Ascent)","ClassicSearchBar","Blue","Densy"];
        string[] tints=["#35503F","#1E4A63","#D8E2EC","#27352B","#10201A","#050505","#E9E9EC","#1F6FE0","#C9D2D0"];
        foreach(var theme in NativeSettingsStylerThemes.All.OrderBy(theme=>Array.IndexOf(order,theme.Title) is >=0 and var at?at:order.Length))
        {
            string id=theme.Id;
            var button=PagePill(theme.Title,()=>{StageSettingsStylerTheme(id);Save();Show(id);});
            var thumb=new Border{Width=38,Height=26,CornerRadius=new(6),BorderThickness=new(1),BorderBrush=UI.Brush("#2EFFFFFF"),Margin=new(0,0,10,0),
                Background=UI.Brush(Array.IndexOf(order,theme.Title) is >=0 and var tint?tints[tint]:"#3A3B42")};
            // The mark after the name keeps "Blue" from being translated.
            var name=UI.Caption("",12.5,SettingsTheme.Bone);name.Text=theme.Title+"\u200B";name.VerticalAlignment=VerticalAlignment.Center;
            button.Content=new StackPanel{Orientation=Orientation.Horizontal,Children={thumb,name}};
            button.HorizontalContentAlignment=HorizontalAlignment.Left;button.Margin=new(0,0,0,4);
            AutomationProperties.SetAutomationId(button,"windows-settings-theme:"+id);
            buttons[id]=button;list.Children.Add(button);
        }
        Show(NativeSettingsStylerThemes.IdOf(Draft.SettingsStylerTheme));
        var gallery=new Grid{Margin=new(RowTextInset,0,0,6),ColumnDefinitions={new ColumnDefinition{Width=new GridLength(230)},new ColumnDefinition()}};
        picture.Margin=new(12,0,0,0);picture.VerticalAlignment=VerticalAlignment.Top;Grid.SetColumn(picture,1);
        gallery.Children.Add(list);gallery.Children.Add(picture);
        var open=PagePill("Open Windows settings",()=>{using var process=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:"){UseShellExecute=true});});
        open.IsEnabled=!app.DiagnosticMode;AutomationProperties.SetAutomationId(open,"windows-settings-native-preview:open");
        return PageCard("Windows Settings¦win",
            CardRow("Change the look of Settings",app.NativeSettingsStylerAvailable
                ?"Themes were made for the author’s Windows, some pages may differ. Nothing is downloaded or sent."
                :"This Windows does not suit it yet. The themes can be seen, not turned on.",toggle),
            gallery,
            CardRow("Compare with the real Settings","",open));
    }

    private Border WindowsRunCard(CheckBox toggle)
    {
        bool available=app.NativeRunDialogAvailable;
        var looks=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
        var tiles=new List<(string Key,Button Tile)>();
        foreach(var (key,label) in RunDialogLayoutChoices)
        {
            string value=key;
            var tile=PetTile(RunSpecimen(value),value=="classic"?"Classic¦window look":label,null,Draft.NativeRunDialogLayout==value,()=>
            {
                Draft.NativeRunDialogLayout=value;app.UpdateNativeRunDialogPreview(Draft);Save();
                foreach(var (other,button) in tiles)MarkTile(button,other==value);
            });
            tile.IsEnabled=available;AutomationProperties.SetAutomationId(tile,"native-run-dialog-layout:"+value);
            tiles.Add((value,tile));looks.Children.Add(tile);
        }
        var theme=IllustratedChoice(RunDialogThemeChoices,Draft.NativeRunDialogTheme,value=>{Draft.NativeRunDialogTheme=value;app.UpdateNativeRunDialogPreview(Draft);});
        UI.LocalizedName(theme,"Run dialog theme");AutomationProperties.SetAutomationId(theme,"native-run-dialog-theme");
        var width=IllustratedChoice(RunDialogWidthChoices,Draft.NativeRunDialogWidth,value=>{Draft.NativeRunDialogWidth=value;app.UpdateNativeRunDialogPreview(Draft);});
        UI.LocalizedName(width,"Run dialog width");AutomationProperties.SetAutomationId(width,"native-run-dialog-width");
        var custom=CreateNativeRunDialogCustomOptions();custom.Visibility=Visibility.Visible;custom.Margin=new(RowTextInset,0,0,0);
        theme.SelectionChanged+=(_,_)=>custom.Visibility=Draft.NativeRunDialogTheme=="custom"?Visibility.Visible:Visibility.Collapsed;
        custom.Visibility=Draft.NativeRunDialogTheme=="custom"?Visibility.Visible:Visibility.Collapsed;
        var open=PagePill("Open¦action",()=>app.PreviewNativeRunDialog(Draft));
        AutomationProperties.SetAutomationId(open,"native-run-dialog-preview");AutomationProperties.SetName(open,Localization.Text("Open live preview of Windows Run"));
        open.IsEnabled=theme.IsEnabled=width.IsEnabled=custom.IsEnabled=available;
        theme.MinWidth=width.MinWidth=190;theme.MinHeight=width.MinHeight=34;
        var under=new WrapPanel{Margin=new(RowTextInset,4,0,4)};
        foreach(FrameworkElement part in new FrameworkElement[]{theme,width,open}){part.Margin=new(0,0,10,6);under.Children.Add(part);}
        var body=new StackPanel{Children={looks,under,custom}};
        looks.Margin=new(RowTextInset,0,0,0);
        return PageCard("Run window¦win",
            CardRow("New Run window",available?"Opens with Win + R. Use Apply to save the changes.":"Run dialog styling is unavailable in this installation.",toggle),
            body);
    }

    // The bar of the Run window in its three layouts, drawn to scale.
    private static Border RunSpecimen(string layout)
    {
        Border Key(string words,string fill,double radius)
        {
            var text=new TextBlock{Text=words.Length==0?"":Localization.Text(words),FontSize=8,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
            return new(){MinWidth=14,Height=15,Padding=new(words.Length==0?0:5,0,words.Length==0?0:5,0),CornerRadius=new(radius),Background=UI.Brush(fill),Margin=new(3,0,0,0),VerticalAlignment=VerticalAlignment.Center,Child=text};
        }
        var line=new DockPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(8,0,6,0),LastChildFill=true};
        var keys=new StackPanel{Orientation=Orientation.Horizontal};
        if(layout=="classic"){keys.Children.Add(Key("Browse¦run","#3A3B42",7));keys.Children.Add(Key("Run¦sample","#1874CC",7));keys.Children.Add(Key("Close¦run","#4A1F29",7));}
        else if(layout=="pill"){keys.Children.Add(Key("","#3A3B42",7));keys.Children.Add(Key("","#1874CC",7));}
        else{keys.Children.Add(Key("","#3A3B42",2));keys.Children.Add(Key("Run¦sample","#3A3B42",2));keys.Children.Add(Key("","#3A3B42",2));}
        DockPanel.SetDock(keys,Dock.Right);line.Children.Add(keys);
        line.Children.Add(new TextBlock{Text=Localization.Text("Command or path¦sample"),FontSize=8.5,Foreground=UI.Brush("#99FFFFFF"),TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center});
        var bar=new Border{Height=28,Margin=new(6,0,6,0),CornerRadius=new(layout=="pill"?14:7),Background=UI.Brush("#F01C1D21"),BorderBrush=UI.Brush("#24FFFFFF"),BorderThickness=new(1),Child=line,VerticalAlignment=VerticalAlignment.Center};
        return new Border{Height=90,CornerRadius=new(14),Background=new LinearGradientBrush(Color.FromRgb(0x6B,0x5A,0x78),Color.FromRgb(0x24,0x22,0x33),90),Child=bar};
    }

    private static readonly (string Preset,string Name,string Window,string Ink,string Accent)[] CopyWindowLooks=
    [
        ("system","As in Windows¦win","#F3F3F3","#1B1B1B","#16A34A"),
        ("blueDark","Dark blue¦win","#101C2E","#E8EEF8","#3B82F6"),
        ("graphite","Graphite¦win","#17181A","#EDEDED","#E5E7EB"),
        ("warmDark","Warm dark¦win","#221B17","#F3E9E0","#F0A04B"),
        ("light","Light¦win","#FFFFFF","#22252B","#2563EB"),
        ("glass","Frosted glass¦win","#B0402A44","#FFFFFF","#7DD3FC")
    ];

    private Border WindowsCopyCard(Control open,FrameworkElement advanced)
    {
        string Value(string key,string usual)=>Draft.FileOperationPreviewOptions?.TryGetValue(key,out var stored)==true&&stored!=null?stored:usual;
        string chosen=Value("customization.enabled","0")=="1"?Value("customization.preset","blueDark"):"system";
        var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new(RowTextInset,0,0,0)};
        foreach(var (preset,name,window,ink,accent) in CopyWindowLooks)
        {
            string value=preset;
            var tile=PetTile(CopySpecimen(window,ink,accent),name,null,chosen==value,()=>
            {
                Draft.FileOperationPreviewOptions??=new(StringComparer.Ordinal);
                Draft.FileOperationPreviewOptions["customization.enabled"]=value=="system"?"0":"1";
                if(value!="system")Draft.FileOperationPreviewOptions["customization.preset"]=value;
                Save();Navigate(current);
            },captionLeft:true);
            AutomationProperties.SetAutomationId(tile,"file-operation-look:"+value);
            grid.Children.Add(tile);
        }
        var button=(Button)open;button.Content=UI.Caption("Open sample¦win",13);Pill(button,false);button.HorizontalAlignment=HorizontalAlignment.Right;button.Margin=new(0,2,6,4);
        // Three switches the mockup shows as rows leave the rare group and keep their identity.
        var shown=new List<UIElement>{CardRow("Window style","File Explorer still shows the usual Windows window.",new Border()),grid,button};
        foreach(var (key,title) in new[]{("showCurrentFileProgressBar","Current file bar¦win"),("hideSmallControlButtons","Hide small pause and cancel buttons"),("hideTitleBarPercentage","Hide title-bar percentage")})
        {
            var check=SettingTree(advanced).OfType<CheckBox>().FirstOrDefault(box=>AutomationProperties.GetAutomationId(box)=="file-operation-"+key);
            if(check==null)continue;
            DependencyObject field=check;
            while(LogicalTreeHelper.GetParent(field) is {} holder&&holder is not GeneralPreviewGrid)field=holder;
            if(check.Parent is Panel owner)owner.Children.Remove(check);else if(check.Parent is Decorator box)box.Child=null;else continue;
            if(field is UIElement emptied&&LogicalTreeHelper.GetParent(emptied) is Panel mosaic)mosaic.Children.Remove(emptied);
            check.Margin=new(0);check.IsEnabled=FileOperationPreviewSession.IsAvailable;
            shown.Add(CardRow(title,"",check));
        }
        shown.Add(RareSettings("More file window settings¦win","2 settings: colours, ring and font, MayFiles",PageCard(null,advanced)));
        var card=PageCard("File copy window¦win",shown.ToArray());
        // "Only a sample for now" stands beside the title as its own mark.
        if(card.Child is StackPanel {Children.Count:>0} body&&body.Children[0] is TextBlock heading)
        {
            body.Children.RemoveAt(0);
            var mark=new Border{CornerRadius=new(9),Padding=new(9,1,9,2),Margin=new(12,0,0,6),Background=SettingsTheme.NeutralAccent,VerticalAlignment=VerticalAlignment.Center,
                Child=UI.Caption("Only a sample for now¦win",10.5,SettingsTheme.NeutralAccentInk)};
            MayFinderAppearance.Preserve(mark);
            body.Children.Insert(0,new StackPanel{Orientation=Orientation.Horizontal,Children={heading,mark}});
        }
        return card;
    }

    // The copy window as Windows lays it out, in the colours of the look. The words are those of the real window.
    private static Border CopySpecimen(string window,string ink,string accent)
    {
        TextBlock Words(string text,double size,double opacity=1)=>new(){Text=text,FontSize=size,Foreground=UI.Brush(ink),Opacity=opacity,Margin=new(0,0,0,1)};
        var ring=new Grid{Width=46,Height=46,VerticalAlignment=VerticalAlignment.Center,Children=
        {
            new System.Windows.Shapes.Ellipse{Stroke=UI.Brush(ink),Opacity=.18,StrokeThickness=3},
            new System.Windows.Shapes.Path{Data=Geometry.Parse("M23,1.5 A21.5,21.5 0 0 1 42.6,31.9"),Stroke=UI.Brush(accent),StrokeThickness=3},
            new TextBlock{Text="34%",FontSize=11,Foreground=UI.Brush(ink),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}
        }};
        var track=new Grid{Height=4,Width=92,Margin=new(0,3,0,0),HorizontalAlignment=HorizontalAlignment.Left,Children=
        {
            new Border{CornerRadius=new(2),Background=UI.Brush(ink),Opacity=.18},
            new Border{CornerRadius=new(2),Background=UI.Brush(accent),Width=31,HorizontalAlignment=HorizontalAlignment.Left}
        }};
        var words=new StackPanel{Margin=new(9,0,0,0),VerticalAlignment=VerticalAlignment.Center,
            Children={Words("Copying 3 items\u200B",7.5,.7),Words("283 MB / 833 MB",11),Words("10.9 MB/s · 0:51",7.5,.7),track}};
        var head=Words("34% complete\u200B",7.5,.8);head.Margin=new(8,4,0,0);
        var body=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new(0,3,0,0),Children={ring,words}};
        var card=new Border{Width=168,Height=80,CornerRadius=new(8),Background=UI.Brush(window),Child=new StackPanel{Children={head,body}}};
        return new Border{Height=104,CornerRadius=new(14),Background=new LinearGradientBrush(Color.FromRgb(0x4A,0x6A,0x8C),Color.FromRgb(0x1F,0x2A,0x3A),90),Child=card};
    }
}
