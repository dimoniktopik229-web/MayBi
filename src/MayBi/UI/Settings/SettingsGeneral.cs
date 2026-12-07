using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class SettingsWindow
{
    // Same question the window asks on close, so Quit and Uninstall cannot silently drop a pending draft.
    private bool ConfirmDiscardUnapplied()=>app.DiagnosticMode||!draftPending||!settingsDraft.IsDirty||
        MessageBox.Show(this,Localization.Text("Discard unapplied settings changes?"),Title,MessageBoxButton.OKCancel,MessageBoxImage.Question)==MessageBoxResult.OK;
    private sealed record GeneralOption(string Id, string Title, string Description, string Glyph);
    private sealed record GeneralGroup(string Section, string Title, string Description, string Glyph, string Art, GeneralOption[] Options);
    private sealed record GeneralSectionCard(Border Frame, Expander Disclosure);
    private sealed record GeneralRow(Border Frame, Border Scene, Button Preview, FrameworkElement? Report);

    private static readonly GeneralGroup[] GeneralGroups =
    [
        new("Language & accessibility", "Language and accessibility", "Interface language, text size, contrast and motion.", "access", "access",
        [
            new("language", "Interface language", "Language for MayBi buttons, menus and system labels.", "language"),
            new("textSize", "Text size", "Scales text across the MayBi interface.", "type"),
            new("contrast", "High contrast", "Makes text, borders and backgrounds easier to distinguish.", "contrast"),
            new("motion", "Reduce motion", "Shortens transitions and stops continuous motion.", "motion")
        ]),
        new("Behavior", "Behavior", "Windows startup and the quick setup wizard.", "behavior", "behavior",
        [
            new("autostart", "Launch at Windows startup", "Opens MayBi when you sign in to your Windows account.", "startup"),
            new("setup", "Quick setup wizard", "Choose a starting setup for work, music or your own mix of tools.", "guide")
        ]),
        new("Windows integration", "Windows integration", "Taskbars, the Windows key and opening media files.", "version", "windows",
        [
            new("windowsTaskbars", "Allow hiding Windows taskbars", "Apply to hide the original taskbars after the recovery shortcut is registered. Disabling restores them.", "version"),
            new("windowsTaskbarToggle", "Hide / show Windows taskbars", "Immediate action using the saved permission and registered recovery shortcut.", "eye"),
            new("windowsTaskbarRestore", "Restore Windows taskbars", "Immediate recovery action. Also available from the MayBi tray menu.", "restore"),
            new("dockTaskbar", "Keep clear of Windows taskbar", "Keep MayDock inside the working area when an original taskbar is visible.", "behavior"),
            new("winStart", "Win opens MayBi Start", "Win opens MayBi Start; Ctrl+Win opens Windows Start. Other Win shortcuts keep working.", "home"),
            new("desktopContextMenu", "MayBi desktop context menu", "Use MayBi’s menu when you right-click an empty area of the desktop.", "behavior"),
            new("mediaRegistration", "Offer MayBi for photo, video and audio files", "Make MayBi available in Windows Default apps.", "screen"),
            new("mediaDefaults", "Default apps for media", "Choose which formats MayBi opens from File Explorer.", "folder"),
            new("mediaExpanded", "Show media tools on open", "You can also reveal tools with the arrow at the top of the viewer.", "view"),
            new("mediaPinned", "Keep player windows on top", "Use this as the starting position for new viewer windows.", "screen"),
            new("mediaAutoPlay", "Play video and audio automatically", "When off, the file opens ready for you to press Play.", "music")
        ]),
        new("Local storage", "Local data", "MayBi's folder, exit and uninstall.", "storage", "storage",
        [
            new("folder", "MayBi settings folder", "Opens the local profile folder in File Explorer.", "folder"),
            new("quit", "Quit MayBi", "Closes the interface and widgets. Your saved data stays on this device.", "logoff"),
            new("uninstall", "Uninstall MayBi", "Opens the uninstaller, with a separate choice for local data.", "uninstall")
        ]),
        new("Reset preferences", "Reset and restore", "Reset one section, reset everything, or restore a backup.", "backup", "reset",
        [
            new("scope", "Preference reset category", "Choose which section a reset will affect.", "choose"),
            new("resetSection", "Reset selected category", "Stages the default values for the selected section.", "resetOne"),
            new("resetAll", "Reset all preferences", "Stages the reset and saves a backup when you apply it.", "resetAll"),
            new("restore", "Restore last preference backup", "Loads the last backup into the draft so you can review it before applying.", "restore")
        ]),
        new("Private diagnostics", "Private diagnostics and recovery", "Report preview, export and storage recovery.", "shield", "privacy",
        [
            new("report", "Private diagnostics report preview", "Review the technical information included in the report.", "report"),
            new("refresh", "Refresh diagnostics preview", "Rebuilds the report from the current state.", "refresh"),
            new("copy", "Copy diagnostics report", "Copies the current report to the Windows clipboard.", "copy"),
            new("export", "Export diagnostics report", "Saves a JSON report to a folder you choose.", "export"),
            new("recover", "Storage recovery", "Shows how to preserve a file and its schema before recovery.", "recover")
        ]),
        new("Updates", "Updates", "Installed version and how to update.", "updates", "updates",
        [
            new("version", "Installed build", "Version and architecture of the installed MayBi build.", "version"),
            new("updates", "MayBi updates", "Checks the dedicated MayBi releases. Installation is manual.", "replaceBuild"),
            new("releasePage", "MayBi releases on GitHub", "Open the public MayBi release page in your browser.", "replaceBuild"),
            new("releaseDownload", "Download verified MayBi installer", "Downloads the installer for this architecture and verifies its SHA256, version and executable identity.", "replaceBuild"),
            new("releaseInstallerFolder", "Open downloaded MayBi installer folder", "Quit MayBi before running the downloaded installer. Installation requires your action.", "folder")
        ]),
        new("About MayBi", "About MayBi", "Version and feature availability.", "about", "about",
        [
            new("about", "MayBi information", "App version, platform and purpose.", "about"),
            new("compatibility", "Windows and app compatibility", "Availability of media controls, battery and system features.", "compatibility")
        ]),
        new("Settings detail level", "Settings layout", "Show the essentials or every setting.", "extras", "view",
        [
            new("all", "Show every setting", "Shows advanced options and additional help.", "viewAll")
        ])
    ];

    private string generalResetCategory = "Application";

    private static readonly Dictionary<string,BitmapImage> GeneralArt = new(StringComparer.Ordinal);

    private void General()
    {
        var supplements=new Dictionary<string,FrameworkElement>(StringComparer.Ordinal);
        var controls=GeneralControls(CreateGeneralDiagnostics(),supplements)
            .ToDictionary(item=>item.Key,item=>(FrameworkElement)item.Value);
        BuildIllustratedSettings(GeneralGroups,controls,id=>BuildGeneralPreview(id,CategoryTitle(generalResetCategory)),supplements);
    }

    private Dictionary<string,Control> GeneralControls(IReadOnlyDictionary<string,Control> diagnostics,Dictionary<string,FrameworkElement> supplements)
    {
        var controls = new Dictionary<string,Control>(diagnostics);
        AddGeneralAccessibilityControls(controls);
        AddGeneralWindowsControls(controls,supplements);
        controls["autostart"] = GeneralSwitch(Draft.AutoStart,value=>Draft.AutoStart = value);
        controls["setup"] = GeneralAction("Open setup guide","Open wizard",app.ShowWelcome);
        controls["folder"] = GeneralAction("Open settings folder","Open folder",()=>ShortcutService.Open(new(){Target=app.Store.DirectoryPath}));
        controls["quit"] = GeneralAction("Quit MayBi","Quit",()=>{if(ConfirmDiscardUnapplied()){draftPending=false;app.Quit();}});
        controls["uninstall"] = GeneralAction("Uninstall MayBi…","Open uninstaller",()=>
        {
            if(!ConfirmDiscardUnapplied())return;
            try{Installer.OpenUninstaller();}
            catch(Exception ex){app.Notify(Localization.Text("Uninstall MayBi"),ex.Message);}
        });

        var categories = PreferenceReset.Categories.Where(pair=>pair.Value.Length>0).Select(pair=>pair.Key).ToArray();
        var scope = new ComboBox
        {
            ItemsSource = categories.Select(CategoryTitle).ToArray(),
            SelectedIndex = Array.IndexOf(categories,generalResetCategory)
        };
        scope.SelectionChanged+=(_,_) =>
        {
            if(scope.SelectedIndex>=0) generalResetCategory = categories[scope.SelectedIndex];
        };
        controls["scope"] = scope;
        controls["resetSection"] = GeneralAction("Reset selected category","Prepare",()=>ResetPreferences(generalResetCategory));
        controls["resetAll"] = GeneralAction("Reset all preferences","Prepare",()=>ResetPreferences(null));
        controls["restore"] = GeneralAction("Restore last preference backup","Prepare",RestorePreferences);
        controls["all"] = GeneralSwitch(Draft.SettingsShowAll,value=>
        {
            revealAllSettings = false;
            Draft.SettingsShowAll = value;
            RefreshNavigationMode();
        });
        var updateButton=GeneralAction("Check MayBi releases","Check now",()=>{});
        updateButton.IsEnabled=app.ReleaseFeed.Enabled;
        updateButton.Click+=async (_,_)=>
        {
            updateButton.IsEnabled=false;
            try{await app.ReleaseFeed.Check(true);app.Notify(Localization.Text("MayBi updates"),Localization.Text(app.ReleaseFeed.Status));}
            finally{updateButton.IsEnabled=app.ReleaseFeed.Enabled;}
        };
        controls["updates"]=updateButton;
        controls["releasePage"]=GeneralAction("MayBi releases on GitHub","Open releases",()=>
        {
            if(app.ReleaseFeed.ReleasePage is Uri page)ShortcutService.Open(new(){Target=page.AbsoluteUri});
        });
        controls["releasePage"].IsEnabled=app.ReleaseFeed.Enabled;
        AddMayBiReleaseDownloadControls(controls);
        return controls;
    }

    private CheckBox GeneralSwitch(bool selected, Action<bool> change)
    {
        var check = new CheckBox { IsChecked = selected, Width = 46, MinHeight = 34, Margin = new(0) };
        check.Resources["CheckedFill"]=Accessibility.HighContrast?SystemColors.HighlightBrush:SettingsTheme.Lime;
        check.Resources["CheckedText"]=Accessibility.HighContrast?SystemColors.HighlightTextBrush:SettingsTheme.LimeInk;
        void Update()
        {
            change(check.IsChecked==true);
            Save();
        }
        check.Checked+=(_,_)=>Update();
        check.Unchecked+=(_,_)=>Update();
        return check;
    }

    private static Button GeneralAction(string title,string caption,Action action)
    {
        var button = UI.CaptionButton(title,action);
        button.Content = UI.Caption(caption,12);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.HorizontalContentAlignment = HorizontalAlignment.Center;
        button.Padding = new(10,6,10,6);
        button.Margin = new(0);
        button.MinHeight = 34;
        button.Tag = new CornerRadius(9);
        return button;
    }

    private GeneralSectionCard CreateGeneralTile(GeneralGroup group,StackPanel body,bool general)
    {
        var header = new Grid();
        header.ColumnDefinitions.Add(new(){ Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new(){ Width = new(1.24,GridUnitType.Star) });
        header.ColumnDefinitions.Add(new(){ Width = new(1,GridUnitType.Star) });
        header.RowDefinitions.Add(new(){ Height = GridLength.Auto });
        header.RowDefinitions.Add(new(){ Height = GridLength.Auto });
        var icon = general?GeneralGlyph(group.Glyph,22,HomeAccentInk()):IllustratedGlyph(group.Glyph,22,HomeAccentInk());
        icon.Margin = new(0,0,12,0);
        header.Children.Add(icon);

        var copy = new StackPanel{ VerticalAlignment = VerticalAlignment.Center };
        var title = UI.Caption(group.Title,17,SettingsTheme.Bone);
        title.FontFamily = SettingsTheme.Display;
        title.FontWeight = FontWeights.Bold;
        AutomationProperties.SetHeadingLevel(title,AutomationHeadingLevel.Level2);
        copy.Children.Add(title);
        var description = UI.Caption(group.Description,12,SettingsTheme.Quiet);
        description.Margin = new(0,5,0,0);
        copy.Children.Add(description);
        Grid.SetColumn(copy,1);
        header.Children.Add(copy);

        string resource=group.Art=="windows"?"SettingsCards/appearance-window.jpg":(general?"SettingsGeneral":"SettingsCards")+"/art-"+group.Art+".jpg";
        if(!GeneralArt.TryGetValue(resource,out var bitmap))
        {
            bitmap = new BitmapImage(new Uri("pack://application:,,,/Assets/"+resource));
            bitmap.Freeze();
            GeneralArt.Add(resource,bitmap);
        }
        var graphic = HomeImage(bitmap);
        FrameworkElement artContent=graphic;
        if(!general)
        {
            graphic.HorizontalAlignment=HorizontalAlignment.Center;
            graphic.VerticalAlignment=VerticalAlignment.Center;
            var fade=new LinearGradientBrush { StartPoint=new(0,0), EndPoint=new(1,0) };
            fade.GradientStops.Add(new(Colors.Transparent,0));
            fade.GradientStops.Add(new(Colors.Black,.11));
            fade.GradientStops.Add(new(Colors.Black,.89));
            fade.GradientStops.Add(new(Colors.Transparent,1));
            fade.Freeze();
            graphic.OpacityMask=fade;
            // The square asset can extend vertically into empty image padding. Keep the tile's viewport rounded.
            artContent=new Grid { ClipToBounds=true, Children={graphic} };
        }
        var art = SettingsIllustrations.Rounded(artContent,10);
        art.Height = 88;
        art.Background = Accessibility.HighContrast?SystemColors.WindowBrush:UI.Brush(MayFinderAppearance.Light?"#DFE4E6":general?"#222627":"#1B2022");
        art.IsHitTestVisible = false;
        art.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(art);

        var disclosure = new Expander
        {
            Header = header, Content = body,
            Template = (ControlTemplate)FindResource("SettingsHomeStatusTemplate"),
            Tag = "SettingsGeneralTile",
            Foreground = SettingsTheme.Bone
        };
        SizeSettingsSection(disclosure);
        UI.LocalizedName(disclosure,group.Title);
        AutomationProperties.SetAutomationId(disclosure,"section:"+group.Section);
        AutomationProperties.SetHelpText(disclosure,Localization.Text(group.Description));

        void ResizeHeader()
        {
            bool stacked = header.ActualWidth>0 && header.ActualWidth<240*Accessibility.TextScale;
            bool open = disclosure.IsExpanded;
            header.MinHeight = open?58:94;
            Grid.SetColumn(art,stacked?1:2);
            Grid.SetColumnSpan(art,stacked?2:1);
            Grid.SetColumnSpan(copy,stacked?2:1);
            Grid.SetRow(art,stacked?1:0);
            header.ColumnDefinitions[2].Width=open?GridLength.Auto:new(1,GridUnitType.Star);
            art.HorizontalAlignment = stacked || open?HorizontalAlignment.Right:HorizontalAlignment.Stretch;
            art.Width = stacked?Math.Min(120,Math.Max(55,header.ActualWidth-37)):open?116:double.NaN;
            art.Height = stacked?56:open?58:88;
            art.Margin = stacked?new(0,6,0,0):new(12,0,0,0);
            if(!general)graphic.Height=graphic.Width=art.Height*1.26;
        }
        header.SizeChanged+=(_,args)=> { if(args.WidthChanged) ResizeHeader(); };
        disclosure.Expanded+=(_,args)=> { if(ReferenceEquals(args.Source,disclosure)) ResizeHeader(); };
        disclosure.Collapsed+=(_,args)=> { if(ReferenceEquals(args.Source,disclosure)) ResizeHeader(); };
        ResizeHeader();

        var frame = new Border
        {
            Tag = group.Section, Child = disclosure,
            Background = Accessibility.HighContrast||MayFinderAppearance.Light?HomeSurface():UI.Brush("#242A2E2C"),
            BorderBrush = Accessibility.HighContrast?SystemColors.WindowTextBrush:MayFinderAppearance.Light?SettingsTheme.Line:UI.Brush("#52FFFFFF"),
            BorderThickness = new(1), CornerRadius = new(16),
            Margin = new(6,0,6,12), VerticalAlignment = VerticalAlignment.Top
        };
        MayFinderAppearance.Preserve(frame);
        return new(frame,disclosure);
    }

    private static GeneralRow CreateGeneralRow(GeneralOption option,FrameworkElement? control,Action openPreview,
        bool general,FrameworkElement? supplement=null)
    {
        var editor = new Grid { MinHeight = 62, Margin = new(11,0,11,0) };
        editor.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        editor.ColumnDefinitions.Add(new());
        editor.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        editor.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        editor.RowDefinitions.Add(new(){Height=GridLength.Auto});
        editor.RowDefinitions.Add(new(){Height=GridLength.Auto});
        editor.Children.Add(new Border
        {
            Width=38, Height=38, Margin=new(0,10,11,10), VerticalAlignment=VerticalAlignment.Center,
            Background=Accessibility.HighContrast?SystemColors.WindowBrush:SettingsTheme.LimeGlow,
            BorderBrush=SettingsTheme.LineSoft, BorderThickness=new(1), CornerRadius=new(10),
            Child=general?GeneralGlyph(option.Glyph,19,HomeAccentInk()):IllustratedGlyph(option.Glyph,19,HomeAccentInk())
        });

        var text = new StackPanel { VerticalAlignment=VerticalAlignment.Center, Margin=new(0,7,7,7) };
        var heading = UI.Caption(option.Title,14,SettingsTheme.Bone);
        heading.FontWeight = FontWeights.SemiBold;
        text.Children.Add(heading);
        var detail = UI.Caption(option.Description,12,SettingsTheme.Quiet);
        detail.Margin=new(0,3,0,0);
        text.Children.Add(detail);
        Grid.SetColumn(text,1);
        editor.Children.Add(text);

        string previewName = Localization.Format("Preview: {0}",Localization.Text(option.Title));
        var eye = UI.Button(previewName,openPreview);
        AutomationProperties.SetAutomationId(eye,(general?"general-preview:":"illustrated-preview:")+option.Id);
        AutomationProperties.SetItemStatus(eye,Localization.Text("Collapsed"));
        eye.Content = Icons.Create("eye",17,SettingsTheme.Quiet);
        eye.ToolTip = previewName;
        eye.Padding = new(0);
        eye.Width = 34;
        eye.MinHeight = 34;
        eye.VerticalAlignment = VerticalAlignment.Center;
        eye.Margin = new(8,0,0,0);
        eye.Background = Brushes.Transparent;
        eye.BorderBrush = SettingsTheme.LineSoft;
        eye.BorderThickness = new(1);
        eye.Tag = new CornerRadius(9);
        eye.IsKeyboardFocusedChanged+=(_,_) =>
        {
            eye.BorderBrush=eye.IsKeyboardFocused?SettingsTheme.Bone:SettingsTheme.LineSoft;
            eye.BorderThickness=new(eye.IsKeyboardFocused?2:1);
        };
        Grid.SetColumn(eye,3);
        editor.Children.Add(eye);

        if (control != null)
        {
            var input=control is Panel?SettingTree(control).OfType<Slider>().FirstOrDefault()??control:control;
            AutomationProperties.SetAutomationId(input,(general?"general-control:":"illustrated-control:")+option.Id);
            AutomationProperties.SetName(input,Localization.Text(option.Title));
            AutomationProperties.SetHelpText(input,Localization.Text(option.Description));
            if(option.Id!="report")
            {
                editor.Children.Add(control);
                control.VerticalAlignment = VerticalAlignment.Center;
                if (control is ComboBox) control.Margin = new(0);
            }
        }

        bool? previous = null;
        void ArrangeEditor()
        {
            bool stacked = editor.ActualWidth>0 && editor.ActualWidth<530*Accessibility.TextScale;
            if(previous==stacked) return;
            previous=stacked;
            Grid.SetColumnSpan(text,stacked?2:1);
            if(control==null || option.Id=="report") return;
            Grid.SetRow(control,stacked?1:0);
            Grid.SetColumn(control,stacked?1:2);
            Grid.SetColumnSpan(control,stacked?3:1);
            control.Margin=stacked?new(0,0,8,9):new(0);
            if(!general && control is CheckBox) control.HorizontalAlignment=stacked?HorizontalAlignment.Left:HorizontalAlignment.Right;
            if(control is ComboBox)
            {
                control.MinWidth=stacked&&!general?138:0;
                control.Width=stacked?double.NaN:168;
                control.MaxWidth=260;
                control.HorizontalAlignment=stacked&&general?HorizontalAlignment.Stretch:HorizontalAlignment.Left;
            }
        }
        ArrangeEditor();
        editor.SizeChanged+=(_,args)=> { if(args.WidthChanged) ArrangeEditor(); };
        var scene = new Border { Visibility=Visibility.Collapsed, Margin=new(11,0,11,10) };
        var body = new StackPanel { Children={editor} };
        if(supplement!=null)
        {
            supplement.Margin=new(11,0,11,10);
            body.Children.Add(supplement);
        }
        body.Children.Add(scene);
        var report = option.Id=="report"?control:null;
        if(report!=null)
        {
            report.Margin = new(11,0,11,10);
            report.Visibility = Visibility.Collapsed;
            body.Children.Add(report);
        }
        var frame = new Border
        {
            Child=body, BorderBrush=SettingsTheme.LineSoft, BorderThickness=new(1), CornerRadius=new(11),
            Margin=new(0,0,0,7), Background=Accessibility.HighContrast?SystemColors.WindowBrush:
                UI.Brush(MayFinderAppearance.Light?"#40FFFFFF":"#30202222")
        };
        AutomationProperties.SetAutomationId(frame,(general?"general-row:":"illustrated-row:")+option.Id);
        MayFinderAppearance.Preserve(frame);
        return new(frame,scene,eye,report);
    }
}
