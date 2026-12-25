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
    private readonly List<UIElement> appearanceRare=new();

    private StackPanel WindowsAppearanceTab(Dictionary<string,Control> controls,Dictionary<string,FrameworkElement> supplements,
        Func<string,Control,Control> named)
    {
        Control Item(string id)=>named(id,controls[id]);
        void Stage(){Save();Navigate(current);}
        var cards=new List<UIElement>();
        appearanceRare.Clear();

        cards.Add(WindowsGenieScene());

        var genieSwitch=(CheckBox)Item("macos-minimize-animation");
        var genie=DockGenieOptions.From(Draft);
        var style=StartChoice("Genie animation style",[Localization.Text("Classic¦genie"),Localization.Text("Modern")],genie.Modern?1:0,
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
        RuleRows(genieRows);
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
            CardRow("Dialogs and tool windows too","",special)));
        appearanceRare.Add(CardRow("Preview the Windows border","",framePreview));

        cards.Add(WindowsSettingsThemeCard(Item("windows-11-settings-styler")));
        cards.Add(WindowsRunCard((CheckBox)Item("modern-run-dialog-ui")));
        cards.Add(WindowsCopyCard(Item("file-operation-styler"),supplements["file-operation-styler"]));
        cards.AddRange(WindowsSteamCards((CheckBox)Item("explorer-steam-games")));
        cards.Add(WindowsRestoreCard("Restore the Windows look","Turns off everything on this tab.","appearance",()=>
        {
            Draft.MayDockGenieAnimationEnabled=false;Draft.InvisibleWindowBordersEnabled=false;app.WindowBorders?.UpdatePreview(false);
            Draft.SettingsStylerEnabled=false;Draft.NativeRunDialogEnabled=false;Draft.SteamExplorerEnabled=false;Draft.MayFilesOperationStyleEnabled=false;
        }));
        cards.Add(RareSettings("Rare appearance settings¦win","3 rare settings: border preview, the real Settings, your own icon file",PageCard(null,appearanceRare.ToArray())));
        return WindowsView("Windows appearance mods",cards.ToArray());
    }

    // The head of the tab, as on the other pages (mockup mk35-31-bit): the desktop, what is shown, and the motion itself.
    private Border WindowsGenieScene()
    {
        bool saved=false;
        bool Motion()=>!Draft.ReduceMotion&&SystemParameters.ClientAreaAnimation;
        var animation=DockGeniePreview.Create(Motion,()=>DockGenieOptions.From(saved?app.Settings:Draft));
        AutomationProperties.SetAutomationId(animation,"maydock-genie-preview");
        animation.Loaded+=(_,_)=>animation.Replay();
        animation.OnWallpaper=true;animation.Height=280;
        animation.HorizontalAlignment=HorizontalAlignment.Stretch;
        var replay=GeneralAction("Replay animation","Replay animation",animation.Replay);
        replay.IsEnabled=Motion();
        Pill(replay,false);replay.Background=UI.Brush("#D815181D");replay.Foreground=Brushes.White;replay.Margin=new(10);
        var scene=new Grid{Height=280,ClipToBounds=true};
        Button Tool(string label,string glyph,string id,string? filled=null)
        {
            var button=UI.CaptionButton(label,()=>{});button.Content=PreviewToolGlyph(glyph,filled);button.ToolTip=Localization.Text(label);
            button.Background=UI.Brush("#14FFFFFF");button.BorderThickness=new(0);button.Padding=new(10,3,10,4);button.MinHeight=28;button.Tag=new CornerRadius(12);button.Margin=new(2,0,2,0);
            AutomationProperties.SetAutomationId(button,id);
            return button;
        }
        void Compare(bool on){if(saved==on)return;saved=on;animation.Replay();}
        var compare=Tool("Hold to compare with saved settings","M10,3.4 H14.2 A2.4,2.4 0 0 1 16.6,5.8 V14.2 A2.4,2.4 0 0 1 14.2,16.6 H10 M10,1.4 V18.6","genie-compare",
            "M10,3.4 H5.8 A2.4,2.4 0 0 0 3.4,5.8 V14.2 A2.4,2.4 0 0 0 5.8,16.6 H10 Z");
        compare.PreviewMouseLeftButtonDown+=(_,_)=>Compare(true);
        compare.PreviewMouseLeftButtonUp+=(_,_)=>Compare(false);
        compare.LostMouseCapture+=(_,_)=>Compare(false);
        compare.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Space)Compare(true);};
        compare.PreviewKeyUp+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Space)Compare(false);};
        compare.LostKeyboardFocus+=(_,_)=>Compare(false);
        var collapse=Tool("Collapse preview","M3.4,3.4 H16.6 M10,17 V7.6 M5.8,11.6 L10,7.4 14.2,11.6","genie-collapse");
        collapse.Click+=(_,_)=>
        {
            bool small=scene.Height<280;scene.Height=animation.Height=small?280:150;
            string label=small?"Collapse preview":"Show preview";
            UI.LocalizedName(collapse,label);collapse.ToolTip=Localization.Text(label);
        };
        var full=Tool("Open full-screen preview","M11.8,3.2 H16.8 V8.2 M16.6,3.4 L11.2,8.8 M8.2,16.8 H3.2 V11.8 M3.4,16.6 L8.8,11.2","genie-full-screen");
        full.Click+=(_,_)=>OpenDesktopStudio();
        var tools=new Border{CornerRadius=new(13),Padding=new(3,4,3,4),Background=UI.Brush("#D815181D"),BorderThickness=new(.8),
            BorderBrush=new SolidColorBrush(Color.FromArgb(46,255,255,255)),Child=new StackPanel{Orientation=Orientation.Horizontal,Children={compare,collapse,full}}};
        MayFinderAppearance.Preserve(tools);
        var corner=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new(10),Children={tools}};
        // The mockup has the three tools alone up here; replay waits in the free corner below, off the window.
        replay.HorizontalAlignment=HorizontalAlignment.Right;replay.VerticalAlignment=VerticalAlignment.Bottom;
        scene.Children.Add(animation);scene.Children.Add(DesktopPreviewLabel("Genie minimise"));scene.Children.Add(corner);scene.Children.Add(replay);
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
        var title=new Border{Height=34,CornerRadius=new(13,0,0,0),Background=UI.Brush("#34302D")};
        var window=new Border{CornerRadius=new(14,0,0,0),Background=UI.Brush("#282422"),BorderThickness=new(framed?1:0,framed?1:0,0,0),BorderBrush=UI.Brush("#77726E"),
            Child=new StackPanel{Children={title}},Margin=new(46,28,0,0),
            Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=18,ShadowDepth=4,Opacity=.45,Color=Colors.Black}};
        return new Border{Height=110,CornerRadius=new(14),ClipToBounds=true,Background=new LinearGradientBrush(Color.FromRgb(0x46,0x3B,0x34),Color.FromRgb(0x23,0x1E,0x1B),90),Child=window};
    }

    private static Brush MountainBackdrop()=>new ImageBrush(new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/Art/maybi-mountain.jpg"))){Stretch=Stretch.UniformToFill};

    // A small Settings window in the colour of a theme, shown while the author's own picture is not there.
    private static FrameworkElement SettingsThemeSample(string tint)
    {
        var color=(Color)ColorConverter.ConvertFromString(tint);
        bool light=color.R*.3+color.G*.6+color.B*.1>150;
        Color Shade(double by)=>Color.FromRgb((byte)Math.Clamp(color.R+by,0,255),(byte)Math.Clamp(color.G+by,0,255),(byte)Math.Clamp(color.B+by,0,255));
        Brush ink=UI.Brush(light?"#1F2023":"#F0F0F2"),soft=UI.Brush(light?"#14000000":"#14FFFFFF"),picked=UI.Brush(light?"#26000000":"#2EFFFFFF");
        TextBlock Words(string text,double size)=>new(){Text=Localization.Text(text),FontSize=size,Foreground=ink,VerticalAlignment=VerticalAlignment.Center};
        TextBlock Glyph(string code,string fill,double size)=>new(){Text=code,FontFamily=new("Segoe Fluent Icons, Segoe MDL2 Assets"),FontSize=size,Foreground=UI.Brush(fill),Width=size+6,VerticalAlignment=VerticalAlignment.Center};
        var menu=new StackPanel{Margin=new(8,6,4,0),Width=118};
        foreach(var (name,glyph,fill) in new[]{("Home¦sample","\uE80F","#E2A24A"),("System¦sample","\uE770","#4A90E2"),("Network¦sample","\uE701","#3FB28F"),("Personalisation¦sample","\uE771","#C58DF9"),("Apps¦sample","\uE71D","#FF7A59"),("Accounts¦sample","\uE77B","#5FC0D0")})
            menu.Children.Add(new Border{Height=27,CornerRadius=new(6),Padding=new(7,0,4,0),Background=name=="Apps¦sample"?picked:Brushes.Transparent,
                Child=new StackPanel{Orientation=Orientation.Horizontal,Children={Glyph(glyph,fill,11),Words(name,9.5)}}});
        var rows=new StackPanel{Margin=new(8,6,10,0),Children={Words("Apps¦sample",15)}};
        foreach(var (name,glyph) in new[]{("Installed apps¦sample","\uE71D"),("Default apps¦sample","\uE7AC"),("Startup¦sample","\uE768"),("Video playback¦sample","\uE714"),("Offline maps¦sample","\uE707")})
        {
            var line=new DockPanel();
            var more=Glyph("\uE76C",light?"#55585F":"#A9ABB2",8);DockPanel.SetDock(more,Dock.Right);line.Children.Add(more);
            line.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Children={Glyph(glyph,light?"#33363C":"#D8D9DE",12),Words(name,10.5)}});
            rows.Children.Add(new Border{Height=38,CornerRadius=new(7),Background=soft,Margin=new(0,7,0,0),Padding=new(9,0,6,0),Child=line});
        }
        var top=new DockPanel{Height=28,Margin=new(12,0,4,0)};
        var buttons=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var code in new[]{"\uE921","\uE922","\uE8BB"}){var glyph=Glyph(code,light?"#1F2023":"#F0F0F2",8);glyph.Width=24;buttons.Children.Add(glyph);}
        DockPanel.SetDock(buttons,Dock.Right);top.Children.Add(buttons);top.Children.Add(Words("Settings¦sample",10));
        var body=new DockPanel();DockPanel.SetDock(menu,Dock.Left);body.Children.Add(menu);body.Children.Add(rows);
        var inside=new DockPanel();DockPanel.SetDock(top,Dock.Top);inside.Children.Add(top);inside.Children.Add(body);
        var window=new Border{Margin=new(16),CornerRadius=new(9),BorderThickness=new(1),BorderBrush=UI.Brush("#3DFFFFFF"),ClipToBounds=true,Child=inside,
            Background=new LinearGradientBrush(Color.FromArgb(244,Shade(34).R,Shade(34).G,Shade(34).B),Color.FromArgb(244,Shade(-14).R,Shade(-14).G,Shade(-14).B),55),
            Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=20,ShadowDepth=5,Opacity=.45,Color=Colors.Black}};
        return new Border{Height=330,CornerRadius=new(10),Background=MountainBackdrop(),Child=window};
    }

    private Border WindowsSettingsThemeCard(Control toggle)
    {
        var picture=new ContentControl{Focusable=false};
        var list=new StackPanel();
        var buttons=new Dictionary<string,Button>();
        string[] order=["Translucent Seamless","Translucent Settings11","WindowGlass","StoreFrame11","OLED (Modrinth Green)","OLED (System Ascent)","ClassicSearchBar","Blue","Densy"];
        string[] tints=["#35503F","#1E4A63","#D8E2EC","#27352B","#10201A","#050505","#E9E9EC","#1F6FE0","#C9D2D0"];
        void Show(string id)
        {
            var found=SettingsStylerReferences.FirstOrDefault(theme=>theme.Id==id);
            var reference=found.Reference??WindhawkCatalog.Find(SettingsStylerId)!;
            picture.Content=WindhawkAuthorPreview.Create(reference,app.DiagnosticMode,SettingsThemeSample(Array.IndexOf(order,NativeSettingsStylerThemes.All.First(theme=>theme.Id==id).Title) is >=0 and var tint?tints[tint]:"#3A3B42"));
            foreach(var (key,button) in buttons)MarkTile(button,key==id);
        }
        foreach(var theme in NativeSettingsStylerThemes.All.OrderBy(theme=>Array.IndexOf(order,theme.Title) is >=0 and var at?at:order.Length))
        {
            string id=theme.Id;
            var button=PagePill(theme.Title,()=>{StageSettingsStylerTheme(id);Save();Show(id);});
            var thumb=new Border{Width=38,Height=26,CornerRadius=new(6),BorderThickness=new(1),BorderBrush=UI.Brush("#2EFFFFFF"),Margin=new(0,0,10,0),
                Background=UI.Brush(Array.IndexOf(order,theme.Title) is >=0 and var tint?tints[tint]:"#3A3B42")};
            // The mark after the name keeps "Blue" from being translated.
            var name=UI.Caption("",12.5,SettingsTheme.Bone);name.Text=theme.Title.Replace("(","").Replace(")","")+"\u200B";name.VerticalAlignment=VerticalAlignment.Center;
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
        var change=CardRow("Change the look of Settings",app.NativeSettingsStylerAvailable
            ?"Themes were made for the author’s Windows, some pages may differ. Nothing is downloaded or sent."
            :"This Windows does not suit it yet. The themes can be seen, not turned on.",toggle);
        if(!app.NativeSettingsStylerAvailable)change.Opacity=.55;
        appearanceRare.Add(CardRow("Compare with the real Settings","",open));
        return PageCard("Windows Settings¦win",change,gallery);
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
            },captionLeft:true);
            tile.IsEnabled=available;AutomationProperties.SetAutomationId(tile,"native-run-dialog-layout:"+value);
            tiles.Add((value,tile));looks.Children.Add(tile);
        }
        var theme=IllustratedChoice(RunDialogThemeChoices,Draft.NativeRunDialogTheme,value=>{Draft.NativeRunDialogTheme=value;app.UpdateNativeRunDialogPreview(Draft);});
        // The box says what it chooses, and the usual width is called usual.
        foreach(ComboBoxItem item in theme.Items)item.Content=Localization.Text("Theme¦run")+": "+item.Content;
        UI.LocalizedName(theme,"Run dialog theme");AutomationProperties.SetAutomationId(theme,"native-run-dialog-theme");
        var width=IllustratedChoice(RunDialogWidthChoices,Draft.NativeRunDialogWidth,value=>{Draft.NativeRunDialogWidth=value;app.UpdateNativeRunDialogPreview(Draft);});
        foreach(ComboBoxItem item in width.Items)
        {
            string words=Equals(item.Tag,"default")?Localization.Text("Usual¦run width"):(string)item.Content;
            item.Content=Localization.Text("Width¦run")+": "+words.ToLower(Localization.DisplayCulture);
        }
        UI.LocalizedName(width,"Run dialog width");AutomationProperties.SetAutomationId(width,"native-run-dialog-width");
        var custom=CreateNativeRunDialogCustomOptions();custom.Visibility=Visibility.Visible;custom.Margin=new(RowTextInset,0,0,0);
        theme.SelectionChanged+=(_,_)=>custom.Visibility=Draft.NativeRunDialogTheme=="custom"?Visibility.Visible:Visibility.Collapsed;
        custom.Visibility=Draft.NativeRunDialogTheme=="custom"?Visibility.Visible:Visibility.Collapsed;
        var colors=PagePill("Colors and corners¦run",()=>custom.Visibility=custom.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible);
        colors.IsEnabled=available;
        var open=PagePill("Open¦action",()=>app.PreviewNativeRunDialog(Draft));
        AutomationProperties.SetAutomationId(open,"native-run-dialog-preview");AutomationProperties.SetName(open,Localization.Text("Open live preview of Windows Run"));
        open.IsEnabled=theme.IsEnabled=width.IsEnabled=custom.IsEnabled=available;
        theme.MinWidth=width.MinWidth=190;theme.MinHeight=width.MinHeight=34;
        var under=new WrapPanel{Margin=new(RowTextInset,4,0,4)};
        foreach(FrameworkElement part in new FrameworkElement[]{theme,width,colors,open}){part.Margin=new(0,0,10,6);under.Children.Add(part);}
        var head=RowHeading(RowBadge("Run window look¦win"),RowTitle("Run window look¦win"),"");head.Margin=new(2,6,0,8);
        var body=new StackPanel{Children={head,looks,under,custom}};
        looks.Margin=new(RowTextInset,0,0,0);
        // MayBi's own window needs no mod: the switch works for it on any installation.
        var row=CardRow("New Run window",available?"Opens with Win + R. Use Apply to save the changes.":"Run dialog styling is unavailable in this installation.",toggle);
        var kinds=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        var choices=new List<(string Key,Button Tile)>();
        void PaintKind()
        {
            bool own=Draft.RunDialogKind=="MayBi";
            foreach(var (key,button) in choices)MarkTile(button,key==Draft.RunDialogKind);
            toggle.IsEnabled=own||available||Draft.NativeRunDialogEnabled;
            DependRows(body,!own,"Window from a mod",WindowsIntegrationCategory,"Windows appearance mods","run-kind:Windows","Choose “{0}” first¦need");
        }
        foreach(var (key,label,note) in new[]{("MayBi","MayBi window","Suggestions while you type, colour and corners from the MayBi theme"),("Windows","Window from a mod","Recent commands, three looks and its own themes")})
        {
            string value=key;
            var tile=PetTile(RunKindSpecimen(value),label,note,Draft.RunDialogKind==value,()=>{Draft.RunDialogKind=value;PaintKind();Save();},captionLeft:true);
            AutomationProperties.SetAutomationId(tile,"run-kind:"+value);
            choices.Add((value,tile));kinds.Children.Add(tile);
        }
        var which=CardBlock("Which window to open","",kinds);
        PaintKind();
        return PageCard("Run window¦win",row,which,body);
    }

    // The two Run windows, sketched: MayBi's with what it suggests, the mod's with its history over the bar.
    private static Border RunKindSpecimen(string kind)
    {
        Border Line(string color,string words,bool lit=false)
        {
            var line=new StackPanel{Orientation=Orientation.Horizontal};
            line.Children.Add(new Border{Width=10,Height=10,CornerRadius=new(3),Background=UI.Brush(color),Margin=new(0,0,7,0),VerticalAlignment=VerticalAlignment.Center});
            line.Children.Add(new TextBlock{Text=words,FontSize=9,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center});
            return new(){Child=line,Padding=new(7,3,7,3),CornerRadius=new(7),Background=lit?UI.Brush("#30FFFFFF"):Brushes.Transparent};
        }
        var list=new StackPanel();
        var scene=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,Width=230};
        if(kind=="MayBi")
        {
            var field=new Border{Padding=new(9,5,9,5),CornerRadius=new(8),Background=UI.Brush("#22FFFFFF"),Margin=new(0,0,0,5),
                Child=new TextBlock{Text="cmd",FontSize=10,Foreground=Brushes.White}};
            list.Children.Add(field);list.Children.Add(Line("#3A3B42","cmd",true));list.Children.Add(Line("#2F86D8","control"));list.Children.Add(Line("#8A4FD1","calc"));
            scene.Children.Add(new Border{Child=list,Padding=new(9),CornerRadius=new(14),Background=UI.Brush("#F01A1C22"),BorderBrush=UI.Brush("#30FFFFFF"),BorderThickness=new(1)});
        }
        else
        {
            list.Children.Add(Line("#101014","cmd"));list.Children.Add(Line("#3FB0C0","regedit"));list.Children.Add(Line("#2F80D8","powershell"));
            scene.Children.Add(new Border{Child=list,Padding=new(5),CornerRadius=new(10),Background=UI.Brush("#E01A1C22"),Margin=new(0,0,0,8)});
            // The bar alone: its own wallpaper would lie on this picture as a second one.
            var whole=RunSpecimen("classic");var bar=(Border)whole.Child;whole.Child=null;bar.Margin=new(0);scene.Children.Add(bar);
            scene.Width=280;
        }
        var picture=new Border{Child=scene,Height=150,CornerRadius=new(14),ClipToBounds=true,IsHitTestVisible=false,Background=PreviewCardWallpaper};
        MayFinderAppearance.Preserve(picture);
        return picture;
    }

    // The bar of the Run window in its three layouts, drawn to scale.
    private static Border RunSpecimen(string layout)
    {
        Border Key(string words,string glyph,string fill,double radius)
        {
            var inside=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
            if(words.Length>0)inside.Children.Add(new TextBlock{Text=Localization.Text(words),FontSize=8,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,glyph.Length>0?3:0,0)});
            if(glyph.Length>0)inside.Children.Add(new TextBlock{Text=glyph,FontFamily=new("Segoe Fluent Icons, Segoe MDL2 Assets"),FontSize=8,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center});
            return new(){MinWidth=16,Height=16,Padding=new(4,0,4,0),CornerRadius=new(radius),Background=UI.Brush(fill),Margin=new(3,0,0,0),VerticalAlignment=VerticalAlignment.Center,Child=inside};
        }
        var line=new DockPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(8,0,6,0),LastChildFill=true};
        var keys=new StackPanel{Orientation=Orientation.Horizontal};
        if(layout=="classic"){keys.Children.Add(Key("Browse¦run","\uE8B7","#3A3B42",7));keys.Children.Add(Key("Run¦sample","\uE751","#1874CC",7));keys.Children.Add(Key("Close¦run","\uE711","#4A1F29",7));}
        else if(layout=="pill"){keys.Children.Add(Key("","\uE8B7","#3A3B42",8));keys.Children.Add(Key("","\uE751","#1874CC",8));}
        else{keys.Children.Add(Key("","\uE8B7","#2F3036",3));keys.Children.Add(Key("Run¦sample","\uE751","#3A3B42",3));keys.Children.Add(Key("","\uE713","#2F3036",3));}
        DockPanel.SetDock(keys,Dock.Right);line.Children.Add(keys);
        var mark=new Border{Width=11,Height=9,CornerRadius=new(2),Background=UI.Brush("#2F86D8"),Margin=new(0,0,6,0),VerticalAlignment=VerticalAlignment.Center};
        DockPanel.SetDock(mark,Dock.Left);line.Children.Add(mark);
        line.Children.Add(new TextBlock{Text=Localization.Text("Command or path¦sample"),FontSize=8.5,Foreground=UI.Brush("#99FFFFFF"),TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center});
        var bar=new Border{Height=30,Margin=new(6,0,6,0),CornerRadius=new(layout=="pill"?15:7),Background=UI.Brush("#F01C1D21"),BorderBrush=UI.Brush("#24FFFFFF"),BorderThickness=new(1),Child=line,VerticalAlignment=VerticalAlignment.Center};
        return new Border{Height=90,CornerRadius=new(14),Background=MountainBackdrop(),Child=bar};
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
            var tile=PetTile(value=="system"?CopySpecimen("#1F2126","#EDEDED","#4CC2FF",true):CopySpecimen(window,ink,accent),name,null,chosen==value,()=>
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
        var rare=(StackPanel)RareSettings("More file window settings¦win","2 settings: colours, ring and font, MayFiles",PageCard(null,advanced));
        var more=(Expander)rare.Children[1];rare.Children.RemoveAt(0);
        var tune=PagePill("Glass, ring and font¦win",()=>more.IsExpanded=!more.IsExpanded);Pill(tune,false);tune.Margin=new(0,0,8,0);
        button.Margin=new(0);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,2,6,4),Children={tune,button}};
        var shown=new List<UIElement>{CardRow("Window style","File Explorer still shows the usual Windows window.",new Border()),grid,actions};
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
        shown.Add(rare);
        var card=PageCard("File copy window¦win",shown.ToArray());
        // "Only a sample for now" stands beside the title as its own mark.
        if(card.Child is StackPanel {Children.Count:>0} body&&body.Children[0] is TextBlock heading)
        {
            body.Children.RemoveAt(0);
            var mark=new Border{CornerRadius=new(9),Padding=new(9,1,9,2),Margin=new(heading.Text.Length*.7+12,0,0,6),Background=SettingsTheme.NeutralAccent,VerticalAlignment=VerticalAlignment.Center,
                Child=UI.Caption("Only a sample for now¦win",10.5,SettingsTheme.NeutralAccentInk)};
            MayFinderAppearance.Preserve(mark);
            body.Children.Insert(0,new StackPanel{Orientation=Orientation.Horizontal,Children={heading,mark}});
        }
        return card;
    }

    // The copy window as Windows lays it out, in the colours of the look. The words are those of the real window.
    private static Border CopySpecimen(string window,string ink,string accent,bool graph=false)
    {
        TextBlock Words(string text,double size,double opacity=1)=>new(){Text=text,FontSize=size,Foreground=UI.Brush(ink),Opacity=opacity,Margin=new(0,0,0,1)};
        TextBlock Glyph(string code)=>new(){Text=code,FontFamily=new("Segoe Fluent Icons, Segoe MDL2 Assets"),FontSize=7.5,Foreground=UI.Brush(ink),Margin=new(9,0,0,0),VerticalAlignment=VerticalAlignment.Center};
        var top=new DockPanel{Margin=new(8,4,8,0)};
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,Children={Glyph("\uE921"),Glyph("\uE922"),Glyph("\uE8BB")}};
        DockPanel.SetDock(buttons,Dock.Right);top.Children.Add(buttons);top.Children.Add(Words("34% complete\u200B",8,.85));
        var from=new DockPanel();
        var stop=new StackPanel{Orientation=Orientation.Horizontal,Children={Glyph("\uE769"),Glyph("\uE711")}};
        DockPanel.SetDock(stop,Dock.Right);from.Children.Add(stop);from.Children.Add(Words("Copying 3 items\u200B",7.5,.7));
        var track=new Grid{Height=5,Margin=new(0,3,0,0),Children=
        {
            new Border{CornerRadius=new(2.5),Background=UI.Brush(ink),Opacity=.18},
            new Border{CornerRadius=new(2.5),Background=UI.Brush(accent),Width=48,HorizontalAlignment=HorizontalAlignment.Left}
        }};
        var words=new StackPanel{Margin=new(9,0,0,0),Children={from,Words("283 MB / 833 MB",11),Words("Items remaining: 3 (550 MB)\u200B",7,.7),Words("Speed: 10.9 MB/s · 0:51\u200B",7,.7),track}};
        FrameworkElement left;
        if(graph)left=new Grid{Width=52,Height=46,Children=
        {
            new Border{Background=UI.Brush(accent),Opacity=.12,CornerRadius=new(4)},
            new System.Windows.Shapes.Path{Data=Geometry.Parse("M0,40 L8,30 16,34 24,16 32,24 40,12 52,18"),Stroke=UI.Brush(accent),StrokeThickness=1.5}
        }};
        else left=new Grid{Width=46,Height=46,Children=
        {
            new System.Windows.Shapes.Ellipse{Stroke=UI.Brush(ink),Opacity=.18,StrokeThickness=3},
            new System.Windows.Shapes.Path{Data=Geometry.Parse("M23,1.5 A21.5,21.5 0 0 1 42.6,31.9"),Stroke=UI.Brush(accent),StrokeThickness=3},
            new TextBlock{Text="34%",FontSize=11,Foreground=UI.Brush(ink),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}
        }};
        var body=new DockPanel{Margin=new(10,3,10,0)};DockPanel.SetDock(left,Dock.Left);body.Children.Add(left);body.Children.Add(words);
        var foot=new DockPanel{Margin=new(10,4,8,0)};
        var cancel=new Border{BorderThickness=new(1),BorderBrush=UI.Brush(accent),CornerRadius=new(3),Padding=new(10,0,10,1),Child=Words("Cancel\u200B",7.5)};
        DockPanel.SetDock(cancel,Dock.Right);foot.Children.Add(cancel);foot.Children.Add(Words("⌄ More details\u200B",7.5,.75));
        var card=new Border{Width=208,Height=108,CornerRadius=new(8),Background=UI.Brush(window),Child=new StackPanel{Children={top,body,foot}}};
        return new Border{Height=128,CornerRadius=new(14),Background=MountainBackdrop(),Child=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Margin=new(6),Child=card}};
    }
}
