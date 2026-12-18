using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static readonly Dictionary<string,string> SettingsTileArt = """
        Language & accessibility|accessibility
        Behavior|app-startup
        Windows integration|windows-taskbar
        Windows File Explorer|setup-windows-explorer
        Desktop and Start|setup-start
        Windows volume keys|setup-volume
        Windows media defaults|media-sources
        Local storage|local-data
        Reset preferences|app-reset
        Private diagnostics|private-diagnostics
        About MayBi|build-information
        Settings detail level|details-level
        Notifications|notification-delivery
        Notification presentation|notification-banner
        Quiet hours and snooze|quiet-hours
        Other apps|external-notices
        Completion sound|completion-sound
        Interface effects|economy
        Advanced rendering|rendering
        Theme|appearance-theme
        Shape|appearance-shape
        Color & material|appearance-material
        Surface|appearance-reflections
        Controls & outlines|appearance-controls
        Context menus|setup-windows-menu
        Typography|appearance-typography
        Text and navigation|appearance-navigation
        Settings material|settings-material
        Appearance packs|appearance-packs
        Pet appearance|pet-appearance
        Start mascot|pet-appearance
        Layout profile|desktop-workspace
        Display|island-display
        Dock placement|island-edge
        Closed island|island-geometry
        Open panel|island-expanded
        Hover preview|island-hover-size
        Move & resize|island-move
        Hover & swipe|island-hover
        Notch gestures|island-mouse
        Global hotkey|island-hotkey
        Panel navigation|panel-navigation
        Drag to Island|drop-to-island
        Detachable previews|detachable-previews
        Automatic tucking|island-tuck
        Cinema mode|island-cinema
        Island hide shortcuts|island-visibility-hotkeys
        Manual tuck shortcut|island-visibility-hotkeys
        Hide or show the island|island-visibility-hotkeys
        Automatic activity|automatic-activity
        Floating widget visibility|floating-visibility
        MayBi Start|start-placement
        Search|start-search
        Search phrases|start-alias
        Start monitoring|start-monitoring
        Independent displays|desktop-displays
        MayDock|dock-placement
        Utility icons|quick-tiles
        Pinned items|shortcuts
        Dock sections and addons|dock-sections
        Application library|library-layout
        Original Windows taskbars|dock-windows-links
        Stage placement and visibility|stage-placement
        Stage thumbnails|stage-thumbnails
        Stage groups|stage-groups
        MayStage app rules|stage-privacy
        Left capsule|finder-capsule
        MayFinder appearance|finder-appearance
        Capsule sizes|finder-sizes
        Edge monitoring|finder-pins
        Monitoring placement|finder-grid
        Refresh frequency|finder-refresh
        Activity capsules|activity-capsules
        Weather|weather
        Ambient coverage|ambience-coverage
        Ambient color|ambience-color
        Ambient geometry|ambience-geometry
        Ambient music|ambience-audio
        Motion|motion-island
        Animation performance|motion-rendering
        Enabled widgets & order|island-widgets
        Quick access tiles|quick-tiles
        Function icons|function-icons
        Individual tools|widget-blocks
        Focus sessions|focus-sessions
        Stopwatch|stopwatch
        Hover pages|hover-widgets
        Feature usage|feature-budget
        Clipboard history|clipboard-history
        My widgets|widget-collection
        Widget editor|widget-blocks
        Arrange on screens|widget-placement
        Widget builder|widget-collection
        Media sources|media-sources
        Music on the island|media-sources
        Closed media display|closed-media
        Closed cover gestures|closed-media
        Lyrics|lyrics
        Playback visualization|media-waveform
        Visualizer|media-waveform
        Waveform source|media-waveform
        Live signal|media-waveform
        Windows sound|audio-mixer
        Volume mixer|audio-mixer
        Audio behavior|audio-ducking
        Live feedback|audio-feedback
        Header wheel|island-mouse
        Clock|system-clock
        Monitor details|system-monitor
        Shortcuts|shortcuts
        Launch display|launch-display
        Screen recording|screen-recording
        Text from screen|screen-ocr
        Floating notes|desktop-notes
        Microphone ducking|audio-ducking
        File to phone|phone-transfer
        Local activity history|activity-history
        Saved notification history|notice-history
        Downloads and PC status|download-and-health
        Smart warnings|resource-warnings
        Profiles and local rules|mode-profiles
        AI companion|ai-chat
        Wallpapers|wallpaper-playback
        Library|wallpaper-library
        Selected wallpaper|wallpaper-playback
        Performance and pause|wallpaper-pause
        Wallpaper Engine and Workshop|wallpaper-engine
        """.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Select(line => line.Split('|'))
        .ToDictionary(parts => parts[0],parts => parts[1],StringComparer.Ordinal);

    internal static BitmapImage? SectionArtworkSource(string section)
    {
        if(!SettingsTileArt.TryGetValue(section,out var asset))return null;
        return QuickSetupWindow.LoadArt(asset.StartsWith("setup-",StringComparison.Ordinal)?asset:"tile-"+asset);
    }

    private FrameworkElement UnifiedTileHeader(string section,Expander disclosure)
    {
        var title=UI.Text(AutomationProperties.GetName(disclosure),15,SettingsTheme.Bone);
        title.FontWeight=FontWeights.Bold;
        AutomationProperties.SetHeadingLevel(title,AutomationHeadingLevel.Level2);
        var copy=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        copy.Children.Add(title);
        string details=AutomationProperties.GetHelpText(disclosure);
        if(details.Length>0)
        {
            var description=UI.Text(details,11,SettingsTheme.Quiet);
            description.Margin=new(0,3,0,0);
            copy.Children.Add(description);
        }
        // Mockup 7: coloured badges. The island pages keep their art, which the native checks read.
        if(current is not ("Controls" or "Content" or "Visibility"))
        {
            var badge=SettingsRowIcons.SectionBadge(section,AppearanceGlyph(SettingsIllustrations.SectionIcon(section),17,Brushes.White));
            badge.Margin=new(0,0,12,0);DockPanel.SetDock(badge,Dock.Left);
            return new DockPanel{Children={badge,copy}};
        }
        var subject=UsesIslandCards(current)&&IslandCardArt.TryGetValue(section,out var art)
            ?IslandCardPicture(section,art):SettingsIllustrations.Section(section);
        var illustration=new Viewbox
        {
            Child=subject,
            Width=64,Height=59,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center,
            Margin=new(0,0,9,0),IsHitTestVisible=false
        };
        var row=new DockPanel{Children={illustration,copy}};
        DockPanel.SetDock(illustration,Dock.Left);
        row.SizeChanged+=(_,args)=>
        {
            if(!args.WidthChanged)return;
            double width=args.NewSize.Width;
            illustration.Width=width>=245?64:width>=155?43:31;
            illustration.Height=width>=245?59:width>=155?45:36;
            illustration.Margin=new(0,0,width<155?5:9,0);
            Accessibility.SetFontSize(title,width<180?13:15);
        };
        return row;
    }
}
