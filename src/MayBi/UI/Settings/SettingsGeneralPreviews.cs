using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private const string GeneralPreviewRestart = "The preview changes immediately. Apply and reopen MayBi to use the new value.";
    private const string GeneralReviewReport = "Review the preview before copying or exporting. Nothing is uploaded automatically.";
    private const string GeneralReportContents = "Includes app and runtime versions, architecture, coarse storage and service status, and up to 64 controlled diagnostic events. No usernames, paths, endpoints, models, device names, keys, conversations, screenshots, audio or saved profile content are included.";
    private const string GeneralRecoveryHelp = "When a document is unreadable or from a newer version, it stays protected from automatic saves. Temporary defaults may be shown. Quit MayBi and preserve the original JSON file and its matching .schema.json sidecar before recovery. Use a compatible app version, or restore a known-good matching document and schema backup. For a legacy backup without a sidecar, preserve and move aside the current sidecar too. Keep the original and migration backup until recovery is verified. Reset preferences does not unlock protected documents.";

    private FrameworkElement BuildGeneralAccessibilityOverview()
    {
        var draft=Draft;
        var caption=UI.Text(Localization.Format("Draft · {0:0}%",draft.AccessibilityTextScale*100),11,SettingsTheme.Quiet);
        var miniature=GeneralSampleWindow(draft.UiLanguage,draft.AccessibilityTextScale,
            SystemParameters.HighContrast||draft.AccessibilityHighContrast,"draft","accessibility");
        var motion=GeneralMotionExample(draft);
        motion.Margin=new(0,10,0,0);
        return IllustratedScene("accessibility","access","Language and accessibility",
            new StackPanel{Children={caption,miniature,motion}});
    }

    private FrameworkElement BuildGeneralPreview(string id, string resetTarget)
    {
        var draft = Draft;
        string currentLanguage = Localization.Language;
        double currentTextScale = Accessibility.TextScale;
        bool systemContrast = SystemParameters.HighContrast;
        bool platformMotion = SystemParameters.ClientAreaAnimation;
        bool draftMotion = !draft.ReduceMotion && draft.AnimationMs > 0 && !MonitoringPolicy.SimplifyEffects(draft);
        var (icon, title, content, note) = id switch
        {
            "language" => ("language", "Interface labels", GeneralCompare(id,
                "Current", GeneralSampleWindow(currentLanguage, 1, systemContrast, "before", id),
                "Selected language", GeneralSampleWindow(draft.UiLanguage, 1, systemContrast, "after", id)),
                GeneralPreviewRestart),
            "textSize" => ("type", "The same text at two sizes", GeneralCompare(id,
                Localization.Format("Current · {0:0}%", currentTextScale * 100),
                GeneralSampleWindow(currentLanguage, currentTextScale, systemContrast, "before", id),
                Localization.Format("Draft · {0:0}%", draft.AccessibilityTextScale * 100),
                GeneralSampleWindow(currentLanguage, draft.AccessibilityTextScale, systemContrast, "after", id)), GeneralPreviewRestart),
            "contrast" => ("contrast", "Text and window borders", GeneralCompare(id,
                systemContrast ? "Windows high contrast" : "Standard appearance",
                GeneralSampleWindow(currentLanguage, 1, systemContrast, "before", id),
                systemContrast ? "Windows high contrast applies" : draft.AccessibilityHighContrast ? "High contrast" : "High contrast off",
                GeneralSampleWindow(currentLanguage, 1, systemContrast || draft.AccessibilityHighContrast, "after", id)),
                GeneralPreviewRestart + " Windows high contrast is always respected."),
            "motion" => ("motion", platformMotion && draftMotion ? "Animated transition" : "Instant transition",
                GeneralMotionExample(draft), platformMotion ? "MayBi also follows the Windows animation setting." : "Animation effects are turned off in Windows."),
            "startupMode" => ("startup", "Next Windows sign-in", GeneralTiles(1, GeneralTile("startup", draft.StartupMode switch {"Registry"=>"Current-user registry (Run)","Service"=>"MayBi startup service",_=>"Startup folder shortcut"}, draft.AutoStart?"MayBi starts automatically":"MayBi waits for a manual launch")), "The service requires a separate administrator-approved installation. Changes apply only after Apply."),
            "autostart" => ("startup", "Next Windows sign-in", GeneralTiles(2,
                GeneralTile("version", "Windows sign-in", "The user signs in to Windows"),
                draft.AutoStart ? GeneralTile("startup", "MayBi starts automatically", "Your configured MayBi surfaces appear")
                    : GeneralTile("clock", "MayBi waits for a manual launch", "Use the Start menu for an installed copy or run the portable executable")), ""),
            "windowsTaskbars" => ("version", "Original Windows taskbars", GeneralWindowsPreview(id),
                "Taskbars return when this permission is disabled or MayBi quits. A working recovery shortcut is required before hiding them. The preview changes no system windows."),
            "windowsTaskbarToggle" => ("eye", "Immediate taskbar action", GeneralWindowsPreview(id),
                "Hide / show uses the saved permission and registered shortcut. Apply the permission first. This preview performs no action."),
            "windowsTaskbarRestore" => ("restore", "Restore Windows taskbars", GeneralWindowsPreview(id),
                "Restore acts immediately, including when permission is off. Recovery is also available from the MayBi tray menu. This preview performs no action."),
            "dockTaskbar" => ("behavior", "MayDock and Windows taskbar", GeneralWindowsPreview(id),
                "Apply to change MayDock placement. The example keeps a Windows taskbar visible so you can compare the spacing."),
            "winStart" => ("home", "Windows key behavior", GeneralWindowsPreview(id),
                "When MayBi Start is enabled, Win opens MayBi Start and Ctrl+Win opens Windows Start. Turn this off for the normal Windows key. Windows Start stays available; other Win shortcuts keep working."),
            "desktopContextMenu" => ("behavior", "Desktop context menu", GeneralTiles(2,
                GeneralTile("behavior", Draft.DesktopContextMenuEnabled ? "MayBi desktop menu" : "Windows desktop menu", "Right-click an empty area of the desktop"),
                GeneralTile("screen", "Show more options", "Open the Windows menu from MayBi")), "Apply to change the desktop context menu."),
            "explorerReplacement" or "explorerReplacementRestore" => ("folder", "Opening folders from Windows", GeneralTiles(2,
                GeneralTile("folder", "Folders and drives", "Open a folder or press Win+E"),
                GeneralTile("screen", id == "explorerReplacement" && draft.ExplorerReplacementEnabled ? draft.FileManagerProvider : "File Explorer",
                    "Opens as a separate window")), ""),
            "mediaRegistration" or "mediaDefaults" => ("screen","Default apps for media",
                GeneralMiniPane("screen","MayBi media player",GeneralFileLine("image","JPEG · PNG","Photos"),
                    GeneralFileLine("screen","MP4 · MOV","Video"),GeneralFileLine("music","MP3 · WAV","Audio playback")),
                "After setup, choose the formats MayBi should open in Windows Default apps."),
            "mediaExpanded" or "mediaPinned" or "mediaAutoPlay" => ("screen","MayBi media player",
                GeneralMiniPane("screen","MayBi media player",
                    GeneralFileLine("view",draft.LocalMediaStartExpanded?"Media tools visible":"Media tools hidden","Show media tools"),
                    GeneralFileLine("screen",draft.LocalMediaKeepOnTop?"Keep on top":"Regular window","Keep player windows on top"),
                    GeneralFileLine("music",draft.LocalMediaAutoPlay?"Play":"Pause","Play video and audio automatically")),
                "Applies to new player windows."),
            "setup" => ("guide", "Choose a starting point", GeneralTiles(2,
                GeneralTile("home", "Recommended", "Keep the complete MayBi setup"),
                GeneralTile("music", "Music", "Playback, volume, clock and weather"),
                GeneralTile("clock", "Productivity", "Focus, timer, notes, tasks and calendar"),
                GeneralTile("sliders", "AI companion", "Voice, clock and notes. Connect a provider in setup.")), ""),
            "folder" => ("folder", "File Explorer example", GeneralMiniPane("folder", "%LocalAppData%  ›  MayBi",
                GeneralFileLine("report", "settings.json", "MayBi preferences"), GeneralFileLine("storage", "session.json", "Session data")),
                "Preferences and timers stay on this device. No account required."),
            "quit" => ("logoff", "Desktop after quitting", GeneralCompare(id,
                "Before quitting", GeneralDesktop(running: true), "After quitting", GeneralDesktop(running: false)),
                "The island, dock and widgets close. Saved local data stays on the device."),
            "uninstall" => ("uninstall", "Uninstaller choices", GeneralMiniPane("uninstall", "Remove MayBi from this PC?",
                GeneralFileLine("storage", "Also remove my data and downloaded ASR / TTS models", "Optional selection")),
                "The optional selection includes local settings, history, caches and saved connections."),
            "scope" => ("choose", "Reset scope", GeneralTiles(2,
                GeneralTile("resetOne", resetTarget, "Only the selected category is affected", titleIsLocalized: true),
                GeneralTile("backup", "Preference backup", "Created when you apply the reset")), ""),
            "resetSection" => ("resetOne", "Selected category reset", GeneralTiles(2,
                GeneralTile("choose", resetTarget, "One category selected", titleIsLocalized: true),
                GeneralTile("sliders", "Default values", "Review the draft, then choose Apply")),
                resetTarget == CategoryTitle("Clipboard") ? "Resetting this category can disable capture and clear clipboard history." : "MayBi saves a preference backup when you apply the reset."),
            "resetAll" => ("resetAll", "Reset all preferences", GeneralTiles(2,
                GeneralTile("backup", "Save a copy", "MayBi backs up the previous preferences"),
                GeneralTile("resetAll", "Restore defaults", "Review the draft, then choose Apply")),
                "Startup, clipboard capture and history, shortcuts and saved content are kept."),
            "restore" => ("restore", "Restore the latest preference backup", GeneralTiles(2,
                GeneralTile("backup", "Latest backup", "Saved preferences"),
                GeneralTile("restore", "Restoration draft", "Review the draft, then choose Apply")), ""),
            "exportAll" => ("backup", "Save all settings", GeneralMiniPane("folder", "Choose a folder",
                GeneralFileLine("report", "MayBi-settings.maybi-backup", "Every preference, no personal content")),
                "Notes, tasks, keys and history are not written to the file."),
            "backupScope" => ("choose", "Section to save", GeneralTiles(2,
                GeneralTile("choose", "One section", "For example MayDock or Wallpapers"),
                GeneralTile("backup", "Partial file", "Loads back only that section")), ""),
            "exportPart" => ("backup", "Save one section", GeneralMiniPane("folder", "Choose a folder",
                GeneralFileLine("report", "MayBi-MayDock.maybi-backup", "Only the selected section")), ""),
            "importFile" => ("restore", "Load settings from a file", GeneralTiles(2,
                GeneralTile("report", "Backup file", "From this or another PC"),
                GeneralTile("restore", "Loading draft", "Review the draft, then choose Apply")), ""),
            "report" => ("report", "Synthetic report", GeneralReportExample(), "The example uses synthetic values."),
            "refresh" => ("refresh", "Refresh the diagnostic snapshot", GeneralTiles(2,
                GeneralTile("clock", "Previous snapshot", "Current report preview"),
                GeneralTile("refresh", "Updated snapshot", "Collect a new report from MayBi's current state")),
                "Refresh updates the report preview. Copy and export are separate actions."),
            "copy" => ("copy", "Example clipboard contents", GeneralMiniPane("copy", "Windows clipboard", GeneralReportExample()),
                "Copy uses the report currently shown for review."),
            "export" => ("export", "Save the diagnostics report", GeneralMiniPane("folder", "Choose a folder",
                GeneralFileLine("report", "MayBi-diagnostics.json", "JSON report shown in the preview")),
                "Choose the destination in the Save dialog."),
            "crashes" => ("crash", "Crash reports on this PC", GeneralMiniPane("folder", "crash-reports",
                GeneralFileLine("report", "crash-2026-12-11-143012-fatal.txt", "Version, Windows and the failing code path"),
                GeneralFileLine("shield", "Service and lock screen failures", "Copied from Windows event logs")),
                "Reports stay on this PC. Message text and your folder names are left out."),
            "crashCopy" => ("copy", "Copy the newest report", GeneralMiniPane("copy", "Windows clipboard",
                GeneralFileLine("report", "MayBi crash report", "Ready to paste into a message")),
                "Nothing is sent automatically. You decide where to paste it."),
            "recover" => ("recover", "Recover a matching pair of files", GeneralTiles(3,
                GeneralTile("report", "settings.json", "Original document"),
                GeneralTile("shield", "settings.schema.json", "Matching schema file"),
                GeneralTile("restore", "Known-good backup", "Check compatibility before restoring")),
                GeneralRecoveryHelp),
            "about" => ("about", "About MayBi", GeneralMiniPane("about", $"MayBi {OfficialUpdates.InstalledVersion}",
                GeneralFileLine("home", "MayBi on Windows", "Island, dock and desktop widgets")), ""),
            "compatibility" => ("compatibility", "Feature availability", GeneralTiles(3,
                GeneralTile("music", "Media controls", "Available with a supported player"),
                GeneralTile("gauge", "Battery", "Appears when the device reports a battery"),
                GeneralTile("clock", "Focus sessions", "The timer leaves Windows Do Not Disturb unchanged")),
                "Transparency controls opacity. Glass adds a dark gradient and reflections."),
            "all" => ("viewAll", draft.SettingsShowAll ? "Detailed settings menu" : "Essential settings menu", GeneralTiles(2,
                GeneralTile("access", "Language & accessibility", "Available in the settings menu"),
                draft.SettingsShowAll ? GeneralTile("shield", "Private diagnostics", "Visible in the settings menu")
                    : GeneralTile("search", "Find in search", "Search can still find detailed settings")), ""),
            _ => throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown general setting preview")
        };

        var body = new StackPanel();
        var heading = GeneralCaption(title, 13, HomeAccentInk(), bold: true);
        AutomationProperties.SetAutomationId(heading, "general-scene-heading:" + id);
        var header = GeneralCaptionWithGlyph(icon, heading, 18);
        header.Margin = new Thickness(0, 0, 0, 10);
        body.Children.Add(header);
        body.Children.Add(content);
        void AddNote(string english)
        {
            var hint = GeneralCaption(english, 11, SettingsTheme.Quiet);
            hint.Margin = new Thickness(0, 6, 0, 0);
            body.Children.Add(hint);
        }
        if (note.Length > 0) AddNote(note);
        switch (id)
        {
            case "language": AddNote("English is used when a translation is unavailable. Your content stays in its original language."); break;
            case "textSize": AddNote("Larger text may require scrolling in compact widgets."); break;
            case "quit": AddNote("MayBi keeps running when you close Settings. Quit from the system tray."); break;
            case "restore": AddNote("Startup, clipboard capture and history, shortcuts and saved content are kept."); break;
            case "report":
                AddNote(GeneralReportContents);
                AddNote("The existing local errors.log may contain private details and is never included in this report.");
                AddNote(GeneralReviewReport);
                break;
            case "copy" or "export": AddNote(GeneralReviewReport); break;
        }

        var scene = new GeneralPreviewSurface
        {
            BorderBrush = SettingsTheme.Line,
            BorderThickness = new Thickness(1),
            Background = GeneralSceneBackground(),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(12),
            Child = body
        };
        AutomationProperties.SetAutomationId(scene, "general-scene:" + id);
        AutomationProperties.SetName(scene, heading.Text);
        return scene;
    }

    private sealed class GeneralPreviewSurface : Border
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new PreviewPeer(this);

        private sealed class PreviewPeer(GeneralPreviewSurface owner) : FrameworkElementAutomationPeer(owner)
        {
            protected override string GetClassNameCore() => "GeneralSettingPreview";
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
        }
    }

    private static Brush GeneralSceneBackground() => Accessibility.HighContrast ? SystemColors.WindowBrush :
        MayFinderAppearance.Light ? new LinearGradientBrush(UI.Brush("#EBEEE8").Color, UI.Brush("#DAE2DE").Color, 135)
            : new LinearGradientBrush(UI.Brush("#3C4642").Color, UI.Brush("#202523").Color, 135);

    private static TextBlock GeneralCaption(string english, double size = 12, Brush? foreground = null, bool bold = false)
    {
        var text = UI.Caption(english, size, foreground ?? SettingsTheme.Bone);
        if (bold) text.FontWeight = FontWeights.SemiBold;
        return text;
    }

    private static FrameworkElement GeneralCaptionWithGlyph(string glyph, TextBlock caption, double size = 15, Brush? glyphInk = null)
    {
        var row = new DockPanel();
        var icon = GeneralGlyph(glyph, size, glyphInk ?? HomeAccentInk());
        icon.Margin = new Thickness(0, 0, 8, 0);
        icon.VerticalAlignment = VerticalAlignment.Center;
        icon.IsHitTestVisible = false;
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);
        row.Children.Add(caption);
        return row;
    }

    private sealed class GeneralPreviewGrid(int preferredColumns,int minimumCellWidth=206) : UniformGrid
    {
        protected override Size MeasureOverride(Size availableSize)
        {
            double width = double.IsFinite(availableSize.Width) ? availableSize.Width : MaxWidth;
            Columns = Math.Clamp((int)(width / minimumCellWidth), 1, preferredColumns);
            var measured = base.MeasureOverride(new Size(width, availableSize.Height));
            return new Size(width, measured.Height);
        }
    }

    private static FrameworkElement GeneralTiles(int columns, params FrameworkElement[] tiles)
    {
        var grid = new GeneralPreviewGrid(columns) { MaxWidth = 690, HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var tile in tiles)
        {
            tile.Margin = new Thickness(0, 0, 10, 8);
            grid.Children.Add(tile);
        }
        return grid;
    }

    private static FrameworkElement GeneralCompare(string id, string before, FrameworkElement first, string after, FrameworkElement second)
    {
        FrameworkElement Column(string caption, FrameworkElement miniature, string position)
        {
            var column = new Grid();
            column.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            column.RowDefinitions.Add(new RowDefinition());
            var heading = GeneralCaption(caption, 11, SettingsTheme.Quiet);
            heading.Margin = new Thickness(0, 0, 0, 5);
            AutomationProperties.SetAutomationId(heading, $"general-scene-{position}:{id}");
            column.Children.Add(heading);
            Grid.SetRow(miniature, 1);
            column.Children.Add(miniature);
            return column;
        }

        return GeneralTiles(2, Column(before, first, "before"), Column(after, second, "after"));
    }

    private static Border GeneralInset(UIElement child) => new()
    {
        Background = SettingsTheme.FloatingSurface,
        BorderBrush = SettingsTheme.Line,
        BorderThickness = new Thickness(1),
        Padding = new Thickness(12, 9, 12, 9),
        CornerRadius = new CornerRadius(9),
        Child = child
    };

    private static FrameworkElement GeneralTile(string glyph, string title, string detail, bool titleIsLocalized = false)
        => GeneralInset(GeneralFileLine(glyph, title, detail, titleIsLocalized));

    private static FrameworkElement GeneralFileLine(string glyph, string title, string detail, bool titleIsLocalized = false)
    {
        var labels = new StackPanel();
        var primary = titleIsLocalized ? UI.Text(title, 12, SettingsTheme.Bone) : GeneralCaption(title);
        primary.FontWeight = FontWeights.SemiBold;
        labels.Children.Add(primary);
        var secondary = GeneralCaption(detail, 11, SettingsTheme.Quiet);
        secondary.Margin = new Thickness(0, 4, 0, 0);
        labels.Children.Add(secondary);
        var row = new DockPanel();
        var icon = GeneralGlyph(glyph, 17, HomeAccentInk());
        icon.VerticalAlignment = VerticalAlignment.Top;
        icon.Margin = new Thickness(0, 1, 8, 0);
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(icon);
        row.Children.Add(labels);
        return row;
    }

    private static FrameworkElement GeneralMiniPane(string glyph, string title, params FrameworkElement[] lines)
    {
        var panel = new StackPanel();
        panel.Children.Add(GeneralCaptionWithGlyph(glyph, GeneralCaption(title, 12, SettingsTheme.Bone, true)));
        panel.Children.Add(new Border { Background = SettingsTheme.Line, Height = 1, Margin = new Thickness(0, 8, 0, 4) });
        foreach (var line in lines)
        {
            line.Margin = new Thickness(0, 6, 0, 0);
            panel.Children.Add(line);
        }
        var pane = GeneralInset(panel);
        pane.MaxWidth = 684;
        return pane;
    }

    private static FrameworkElement GeneralSampleWindow(string language, double scale, bool high, string position, string id)
    {
        var (name, start, appearance, apply) = language switch
        {
            "ru" => ("Настройки", Localization.Russian["Start here"], Localization.Russian["Appearance settings group"], "Применить"),
            "es" => ("Ajustes", "Empieza aquí", "Apariencia", "Aplicar"),
            "id" => ("Pengaturan", "Mulai di sini", "Tampilan", "Terapkan"),
            _ => ("Settings", "Start here", "Appearance", "Apply")
        };
        bool windowsContrast = SystemParameters.HighContrast;
        bool light = MayFinderAppearance.Light;
        var surface = high ? windowsContrast ? SystemColors.WindowBrush : Brushes.Black : UI.Brush(light ? "#F4F6F4" : "#1C2123");
        var ink = high ? windowsContrast ? SystemColors.WindowTextBrush : Brushes.White : UI.Brush(light ? "#222925" : "#F0F1EE");
        var line = high ? ink : UI.Brush(light ? "#A6AEA9" : "#656E67");
        var actionFill = high ? windowsContrast ? SystemColors.HighlightBrush : Brushes.White : SettingsTheme.NeutralAccent;
        var actionInk = high ? windowsContrast ? SystemColors.HighlightTextBrush : Brushes.Black : SettingsTheme.NeutralAccentInk;

        TextBlock SampleText(string value, double size, Brush textInk, bool bold = false)
        {
            var text = new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap, FontFamily = SettingsTheme.Body, Foreground = textInk };
            if (bold) text.FontWeight = FontWeights.SemiBold;
            // Each specimen has its own scale. The live window's scale must not multiply it.
            Accessibility.SetFontSize(text, size * scale / Accessibility.TextScale);
            if (Accessibility.HighContrast && !windowsContrast) text.Loaded += (_, _) => text.Foreground = textInk;
            return text;
        }

        Border SampleBorder(UIElement? child, Brush fill, Brush? stroke = null)
        {
            var border = new Border { Background = fill, BorderBrush = stroke, Child = child };
            // The forced application palette affects the real Settings chrome. The isolated
            // specimens still need to show both palettes so switching it off has a visible result.
            if (Accessibility.HighContrast && !windowsContrast) border.Loaded += (_, _) =>
            {
                border.Background = fill;
                border.BorderBrush = stroke;
            };
            return border;
        }

        var specimen = new StackPanel();
        var heading = SampleText(name, 13, ink, true);
        AutomationProperties.SetAutomationId(heading, $"general-sample-{position}-heading:{id}");
        specimen.Children.Add(heading);
        var divider = SampleBorder(null, line);
        divider.Height = 1;
        divider.Margin = new Thickness(0, 6, 0, 6);
        specimen.Children.Add(divider);
        specimen.Children.Add(GeneralCaptionWithGlyph("home", SampleText(start, 12, ink), 12, ink));
        var secondLine = GeneralCaptionWithGlyph("palette", SampleText(appearance, 12, ink), 12, ink);
        secondLine.Margin = new Thickness(0, 3, 0, 0);
        specimen.Children.Add(secondLine);
        var mockApply = SampleBorder(SampleText(apply, 10, actionInk), actionFill);
        mockApply.HorizontalAlignment = HorizontalAlignment.Left;
        mockApply.Padding = new Thickness(8, 3, 8, 3);
        mockApply.Margin = new Thickness(0, 7, 0, 0);
        mockApply.CornerRadius = new CornerRadius(5);
        specimen.Children.Add(mockApply);
        var miniature = SampleBorder(specimen, surface, line);
        miniature.BorderThickness = new Thickness(high ? 2 : 1);
        miniature.Padding = new Thickness(12, 9, 12, 9);
        miniature.CornerRadius = new CornerRadius(10);
        return miniature;
    }

    private static FrameworkElement GeneralMotionExample(Settings draft)
    {
        var status = GeneralCaption("Island collapsed", 11, SettingsTheme.Quiet);
        AutomationProperties.SetAutomationId(status, "general-motion-state");
        var transform = new ScaleTransform(.82, .82);
        var capsule = GeneralInset(GeneralCaptionWithGlyph("music", GeneralCaption("Music · 14:35", 12, SettingsTheme.Bone, true)));
        capsule.CornerRadius = new CornerRadius(24);
        capsule.HorizontalAlignment = HorizontalAlignment.Center;
        capsule.VerticalAlignment = VerticalAlignment.Center;
        capsule.RenderTransformOrigin = new Point(.5, .5);
        capsule.RenderTransform = transform;
        var desktop = GeneralInset(capsule);
        desktop.Background = GeneralDesktopBackground();
        desktop.MinHeight = 70;

        bool expanded = false;
        void Replay()
        {
            expanded = !expanded;
            double end = expanded ? 1.13 : .82;
            double start = transform.ScaleX;
            transform.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            transform.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            transform.ScaleX = transform.ScaleY = end;
            if (SystemParameters.ClientAreaAnimation && !draft.ReduceMotion && draft.AnimationMs > 0 && !MonitoringPolicy.SimplifyEffects(draft))
            {
                var transition = new DoubleAnimation(start, end, TimeSpan.FromMilliseconds(Math.Min(draft.AnimationMs, 500)))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                    FillBehavior = FillBehavior.Stop
                };
                transform.BeginAnimation(ScaleTransform.ScaleXProperty, transition);
                transform.BeginAnimation(ScaleTransform.ScaleYProperty, transition);
            }
            Accessibility.Announce(status, Localization.Text(expanded ? "Island expanded" : "Island collapsed"));
        }

        var run = UI.CaptionButton("Play transition", Replay);
        AutomationProperties.SetAutomationId(run, "general-motion-play");
        run.HorizontalAlignment = HorizontalAlignment.Left;
        var controls = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        controls.Children.Add(run);
        status.Margin = new Thickness(0, 5, 0, 0);
        controls.Children.Add(status);
        var layout = new Grid();
        layout.ColumnDefinitions.Add(new ColumnDefinition());
        layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        desktop.Margin = new Thickness(0, 0, 10, 0);
        layout.Children.Add(desktop);
        Grid.SetColumn(controls, 1);
        layout.Children.Add(controls);
        return layout;
    }

    private static Brush GeneralDesktopBackground() => Accessibility.HighContrast ? SystemColors.WindowBrush :
        MayFinderAppearance.Light ? new LinearGradientBrush(UI.Brush("#D7E4EA").Color, UI.Brush("#C6D4D3").Color, 140)
            : new LinearGradientBrush(UI.Brush("#33434C").Color, UI.Brush("#1B2928").Color, 140);

    private static FrameworkElement GeneralDesktop(bool running)
    {
        var desktop = new StackPanel { MinHeight = 93 };
        var island = GeneralCaption("MayBi · 14:35", 10);
        var capsule = GeneralInset(island);
        capsule.Padding = new Thickness(7, 3, 7, 3);
        capsule.CornerRadius = new CornerRadius(14);
        capsule.HorizontalAlignment = HorizontalAlignment.Center;
        capsule.Visibility = running ? Visibility.Visible : Visibility.Hidden;
        desktop.Children.Add(capsule);
        var window = GeneralInset(GeneralCaptionWithGlyph("folder", GeneralCaption("File Explorer", 11), 12));
        window.HorizontalAlignment = HorizontalAlignment.Center;
        window.Margin = new Thickness(0, 5, 0, 5);
        desktop.Children.Add(window);
        var bar = UI.Row();
        foreach (var glyph in running ? new[] { "home", "folder", "music", "clock" } : new[] { "home", "folder" })
        {
            var item = GeneralGlyph(glyph, 13, SettingsTheme.Bone);
            item.Margin = new Thickness(5, 0, 5, 0);
            bar.Children.Add(item);
        }
        var rail = GeneralInset(bar);
        rail.HorizontalAlignment = HorizontalAlignment.Center;
        rail.Padding = new Thickness(5, 3, 5, 3);
        desktop.Children.Add(rail);
        var frame = GeneralInset(desktop);
        frame.Background = GeneralDesktopBackground();
        return frame;
    }

    private static FrameworkElement GeneralReportExample()
    {
        const string example = """
            {
              "ReportSchemaVersion": 1,
              "Application": { "Name": "MayBi", "Version": "2.26.1.0",
                  "ProcessArchitecture": "x64" },
              "Services": [{ "Service": "Media", "State": "Ready" }],
              "RecentEvents": []
            }
            """;
        var code = UI.Text(example, 11, SettingsTheme.Bone);
        code.FontFamily = SettingsTheme.Mono;
        return GeneralInset(code);
    }
}
