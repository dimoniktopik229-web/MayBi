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
    // An automatic update waits while the person has changes here that are not applied yet.
    internal bool HasUnappliedChanges=>draftPending&&settingsDraft.IsDirty;
    private bool ConfirmDiscardUnapplied()=>app.DiagnosticMode||!draftPending||!settingsDraft.IsDirty||
        MessageBox.Show(this,Localization.Text("Discard unapplied settings changes?"),Title,MessageBoxButton.OKCancel,MessageBoxImage.Question)==MessageBoxResult.OK;
    private sealed record GeneralOption(string Id, string Title, string Description, string Glyph);
    private sealed record GeneralGroup(string Section, string Title, string Description, string Glyph, string Art, GeneralOption[] Options);
    private sealed record GeneralSectionCard(Border Frame, Expander Disclosure);
    private sealed record GeneralRow(Border Frame, Border Scene, Button Preview, FrameworkElement? Report);
    private sealed record StartupModeOption(string Id,string Caption,Geometry Icon,int Stars,Geometry Rating)
    {
        public Geometry RatingScale => FullStartupRating;
        public string AccessibleRating => Localization.Format("Rating {0} out of 5",Stars);
    }

    private static readonly Geometry StartupStar = Geometry.Parse("M5 0.7 6.3 3.4 9.3 3.8 7.1 5.9 7.7 8.9 5 7.5 2.3 8.9 2.9 5.9 0.7 3.8 3.7 3.4 Z");
    private static readonly Geometry FullStartupRating = StartupRating(5);

    private static Geometry StartupRating(int count)
    {
        var scale = new GeometryGroup();
        for (int i=0; i<count; i++)
        {
            var star = StartupStar.Clone();
            star.Transform = new TranslateTransform(12*i,0);
            scale.Children.Add(star);
        }
        scale.Freeze();
        return scale;
    }

    private ComboBox StartupModeChoice()
    {
        static StartupModeOption Option(string id,string caption,string icon,int stars)
            => new(id,Localization.Text(caption),Geometry.Parse(icon),stars,StartupRating(stars));

        var options = new[]
        {
            Option("StartupFolder","Startup folder shortcut",GeneralOutlines["folder"],1),
            Option("Registry","Current-user registry (Run)",
                "M3 4h7v7H3zM14 4h7v7h-7zM3 15h7v5H3zM14 15h7v5h-7z",3),
            Option("Service","MayBi startup service",
                "M4 4h16v6H4zM4 14h16v6H4zM7 7h.01M7 17h.01M11 7h5M11 17h5",5)
        };
        var choice = new ComboBox
        {
            ItemsSource=options,
            SelectedValuePath=nameof(StartupModeOption.Id),
            SelectedValue=StartupTransition.Normalize(Draft.StartupMode),
            ItemTemplate=SettingsChoiceMenu.StartupModeTemplate,
            ItemContainerStyle=SettingsChoiceMenu.StartupModeItemStyle,
            MinHeight=44
        };
        TextSearch.SetTextPath(choice,nameof(StartupModeOption.Caption));
        choice.SelectionChanged+=(_,_) =>
        {
            if (choice.SelectedValue is not string mode) return;
            Draft.StartupMode=mode;
            Save();
        };
        return choice;
    }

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
            new("startupMode", "How should MayBi start?", "Choose a Startup folder shortcut, the current-user registry, or the MayBi startup service.", "startup"),
            new("setup", "Quick setup wizard", "Choose a starting setup for work, music or your own mix of tools.", "guide")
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
        new("Transfer settings", "Save and load settings", "Save all settings, or one section, to a file and load them on another PC.", "backup", "storage",
        [
            new("exportAll", "Save all settings to a file", "Writes every preference to a .maybi-backup file. Notes, keys and history are not included.", "folder"),
            new("backupScope", "Section to save", "Choose which settings section a partial save writes.", "choose"),
            new("exportPart", "Save the selected section", "Writes only the selected section, such as MayDock or the library.", "folder"),
            new("importFile", "Load settings from a file", "Loads a backup into the draft so you can review it before applying.", "restore")
        ]),
        new("Private diagnostics", "Private diagnostics and recovery", "Report preview, export and storage recovery.", "shield", "privacy",
        [
            new("report", "Private diagnostics report preview", "Review the technical information included in the report.", "report"),
            new("refresh", "Refresh diagnostics preview", "Rebuilds the report from the current state.", "refresh"),
            new("copy", "Copy diagnostics report", "Copies the current report to the Windows clipboard.", "copy"),
            new("export", "Export diagnostics report", "Saves a JSON report to a folder you choose.", "export"),
            new("crashes", "Crash reports", "Saved on this PC when something fails. Nothing is sent.", "crash"),
            new("crashCopy", "Copy latest crash report", "Copies the newest report so you can paste it into a message.", "copy"),
            new("recover", "Storage recovery", "Shows how to preserve a file and its schema before recovery.", "recover")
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
        BuildIllustratedSettings(GeneralGroups,controls,id=>BuildGeneralPreview(id,CategoryTitle(generalResetCategory)),supplements,
            BuildGeneralAccessibilityOverview);
    }

    private Dictionary<string,Control> GeneralControls(IReadOnlyDictionary<string,Control> diagnostics,Dictionary<string,FrameworkElement> supplements)
    {
        var controls = new Dictionary<string,Control>(diagnostics);
        AddGeneralAccessibilityControls(controls);
        AddStartupControls(controls,supplements);
        controls["setup"] = GeneralAction("Open setup guide","Open wizard",OpenQuickSetup);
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
        controls["exportAll"] = GeneralAction("Save all settings to a file","Save",()=>ExportSettingsBackup(null));
        controls["backupScope"] = BackupScopeBox();
        controls["exportPart"] = GeneralAction("Save the selected section","Save",()=>ExportSettingsBackup(backupCategory));
        controls["importFile"] = GeneralAction("Load settings from a file","Load",ImportSettingsBackup);
        controls["all"] = GeneralSwitch(Draft.SettingsShowAll,value=>
        {
            revealAllSettings = false;
            Draft.SettingsShowAll = value;
            RefreshSettingsDetailSwitch();
        });
        return controls;
    }

    private CheckBox GeneralSwitch(bool selected, Action<bool> change)
    {
        var check = new CheckBox { IsChecked = selected, Width = 46, MinHeight = 34, Margin = new(0) };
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

    private static GeneralSectionCard CreateGeneralTile(GeneralGroup group,StackPanel body)
        =>new(SectionFrame(group.Section,group.Title,group.Description,body,out var disclosure),disclosure);

    private GeneralRow CreateGeneralRow(GeneralOption option,FrameworkElement? control,Action openPreview,
        bool general,FrameworkElement? supplement=null,bool neutral=false)
    {
        Brush ink=Accessibility.HighContrast?SystemColors.WindowTextBrush:Brushes.White;
        FrameworkElement Glyph()=>general?GeneralGlyph(neutral?WindowsEditorGlyph(option):option.Glyph,16,ink):IllustratedGlyph(option.Glyph,16,ink);
        var title=RowTitle(option.Title);
        if(option.Id=="mediaRegistration")MediaIntegrationBetaNotice.Append(title,MayFinderAppearance.Light);
        string help=Localization.Text(option.Description);
        var heading=RowHeading(RowBadge(option.Title,Glyph),title,help);

        string previewName = Localization.Format("Preview: {0}",Localization.Text(option.Title));
        var eye = UI.Button(previewName,openPreview);
        AutomationProperties.SetAutomationId(eye,(general?"general-preview:":"illustrated-preview:")+option.Id);
        AutomationProperties.SetItemStatus(eye,Localization.Text("Not selected"));
        eye.Content = Icons.Create("eye",14,SettingsTheme.Quiet);
        eye.ToolTip = previewName;
        eye.Padding = new(0);eye.Margin = new(0,0,-22,0);
        eye.Width = 22;eye.MinHeight = 26;
        eye.VerticalAlignment = VerticalAlignment.Center;
        eye.Background = Brushes.Transparent;eye.BorderThickness = new(0);
        eye.Tag = new CornerRadius(9);

        if (control != null)
        {
            var slider=SettingTree(control).OfType<Slider>().FirstOrDefault();
            if(slider is ArcDial number){number.Label=option.Title;number.Help=help;number.Glyph=Glyph;}
            var input=control is Panel?slider??control:control;
            AutomationProperties.SetAutomationId(input,(general?"general-control:":"illustrated-control:")+option.Id);
            AutomationProperties.SetName(input,Localization.Text(option.Title));
            AutomationProperties.SetHelpText(input,help);
        }
        var line=new DockPanel();
        DockPanel.SetDock(eye,Dock.Right);
        line.Children.Add(eye);
        line.Children.Add(RowLayout(heading,option.Id=="report"?null:control));
        var scene = new Border { Visibility=Visibility.Collapsed, Margin=new(RowTextInset,10,0,4) };
        var body = new StackPanel { Children={line} };
        if(supplement!=null)
        {
            supplement.Margin=new(RowTextInset,10,0,4);
            // An action under a row sits at its natural width, like every other button (template v3).
            if(supplement is Button){supplement.HorizontalAlignment=HorizontalAlignment.Left;supplement.Width=double.NaN;}
            body.Children.Add(supplement);
        }
        body.Children.Add(scene);
        var report = option.Id=="report"?control:null;
        if(report!=null)
        {
            report.Margin = new(RowTextInset,10,0,4);
            report.Visibility = Visibility.Collapsed;
            body.Children.Add(report);
        }
        var frame = RowFrame(body);
        // The preview button appears while the pointer or the keyboard is on the row.
        frame.Tag = eye;
        AutomationProperties.SetAutomationId(frame,(general?"general-row:":"illustrated-row:")+option.Id);
        return new(frame,scene,eye,report);
    }
}
