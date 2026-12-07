using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// One 3D picture per setting row. Pictures come from Microsoft's open Fluent Emoji set
// (MIT, see licenses/FluentEmoji-LICENSE.txt). A row that has no ready-made object is a
// base object plus a small second object in the corner (for example a ruler with a pushpin
// for the pinned icon size), so no two rows share the same picture. Keys are the rows'
// English labels.
internal static class SettingsRowIcons
{
    private static readonly Dictionary<string,(string Base,string Badge)> Entries=new(StringComparer.Ordinal)
    {
        ["Dock icon size"]=("triangular_ruler","desktop_computer"),
        ["Pinned section icon size"]=("triangular_ruler","pushpin"),
        ["Running section icon size"]=("triangular_ruler","play_button"),
        ["Utility section icon size"]=("triangular_ruler","toolbox"),
        ["Library icon size"]=("triangular_ruler","books"),
        ["All icon size"]=("triangular_ruler","package"),
        ["Running indicator shape"]=("record_button","gem_stone"),
        ["Running indicator length"]=("record_button","straight_ruler"),
        ["Running indicator thickness"]=("record_button","level_slider"),
        ["Running indicator opacity"]=("record_button","droplet"),
        ["Dock opacity"]=("window","droplet"),
        ["Library background blur"]=("ice",""),
        ["Library wallpaper dimming"]=("framed_picture","crescent_moon"),
        ["Hover animation duration"]=("computer_mouse","stopwatch"),
        ["Dock hide animation duration"]=("stopwatch","down_arrow"),
        ["Dock icon spacing"]=("puzzle_piece",""),
        ["Separator and gap size"]=("minus",""),
        ["Magnify icons on hover"]=("magnifying_glass_tilted_left",""),
        ["Dock magnification"]=("magnifying_glass_tilted_right","up_arrow"),
        ["Grayscale icons while idle"]=("chess_pawn",""),
        ["Idle icon opacity"]=("ghost",""),
        ["Show names under app icons"]=("label",""),
        ["Show running applications"]=("rocket",""),
        ["Click active app to minimize"]=("computer_mouse","down_arrow"),
        ["Enable MayDock"]=("desktop_computer","check_mark_button"),
        ["Separate running applications"]=("card_index_dividers",""),
        ["Keep clear of Windows taskbar"]=("window","prohibited"),
        ["MayDock screen"]=("television",""),
        ["Dock screen edge"]=("compass",""),
        ["Dock visibility"]=("eyes",""),
        ["Dock corner radius"]=("ring",""),
        ["Show live window previews on hover"]=("window","eye"),
        ["Window preview delay"]=("window","stopwatch"),
        ["Open folder stacks"]=("open_file_folder",""),
        ["Open dropped files with applications"]=("inbox_tray",""),
        ["Show dock rail while idle"]=("hourglass_not_done",""),
        ["Dock icon style"]=("artist_palette",""),
        ["Application library"]=("books",""),
        ["Add item to MayDock"]=("package","plus"),
        ["Recycle bin"]=("wastebasket",""),
        ["MayDock settings"]=("gear","desktop_computer"),
        ["Dock horizontal offset"]=("desktop_computer","right_arrow"),
        ["Dock vertical offset"]=("desktop_computer","up_arrow"),
        ["Dock screen zone"]=("bullseye",""),
        ["Segmented dock"]=("card_file_box",""),
        ["Hover wave width"]=("rainbow",""),
        ["Recent files arrow addon"]=("page_facing_up","right_arrow"),
        ["Recent arrow position"]=("page_facing_up","compass"),
        ["Recent arrow dock side"]=("page_facing_up","desktop_computer"),
        ["Preview folders on hover"]=("card_index_dividers","eye"),
        ["Enable application library"]=("books","check_mark_button"),
        ["Automatically update All catalog"]=("counterclockwise_arrows_button","package"),
        ["Library columns"]=("bar_chart",""),
        ["Library rows"]=("ledger",""),
        ["Horizontal icon spacing"]=("repeat_button","right_arrow"),
        ["Vertical icon spacing"]=("repeat_button","up_arrow"),
        ["Snap library icons to grid"]=("magnet",""),
        ["All horizontal icon spacing"]=("shuffle_tracks_button","right_arrow"),
        ["All vertical icon spacing"]=("shuffle_tracks_button","up_arrow"),
        ["Show application names in library"]=("label","books"),
        ["Hide Windows taskbars on all monitors"]=("window","down_arrow"),
        ["Windows taskbar shortcut modifiers"]=("keyboard","plus"),
        ["Windows taskbar shortcut key"]=("keyboard","window"),
        ["Enable MayStage"]=("performing_arts","check_mark_button"),
        ["MayStage screen"]=("performing_arts","television"),
        ["MayStage side"]=("performing_arts","right_arrow"),
        ["MayStage visibility"]=("performing_arts","eye"),
        ["Enable live stage previews"]=("film_frames",""),
        ["Show minimized windows"]=("window","minus"),
        ["Hide active window preview"]=("window","locked"),
        ["Show window titles in stage"]=("label","window"),
        ["Automatically size Stage previews"]=("window","magic_wand"),
        ["Preview size"]=("window","straight_ruler"),
        ["Windows per page"]=("open_book","window"),
        ["Group windows of the same app"]=("file_cabinet",""),
        ["Compact Stage stacks"]=("package","minus"),
        ["Independent panels on every display"]=("laptop","television"),
        ["Display to configure"]=("television","gear"),
        ["Left capsule content"]=("pill",""),
        ["Left capsule width"]=("pill","right_arrow"),
        ["Left capsule height"]=("pill","up_arrow"),
        ["Right capsule width"]=("pill","straight_ruler"),
        ["Right capsule height"]=("pill","triangular_ruler"),
        ["Pin CPU"]=("atom_symbol","pushpin"),
        ["Pin RAM"]=("floppy_disk","pushpin"),
        ["Pin GPU"]=("video_game","pushpin"),
        ["Pin network"]=("globe_with_meridians","pushpin"),
        ["Pin disk activity"]=("computer_disk","pushpin"),
        ["Move monitoring pins"]=("round_pushpin","right_arrow"),
        ["Monitoring grid size"]=("round_pushpin","magnet"),
        ["Closed media content"]=("musical_note",""),
        ["Closed media icon"]=("musical_notes",""),
        ["Switch to the app that starts playing"]=("play_button","right_arrow"),
        ["Exclude browser media sessions"]=("globe_with_meridians","prohibited"),
        ["Visualizer input"]=("bar_chart","musical_note"),
        ["Visualizer sensitivity"]=("level_slider","musical_note"),
        ["Show synced lyrics in the media panel"]=("memo","musical_note"),
        ["Lyrics animation preset"]=("memo","sparkles"),
        ["Lyrics writing system"]=("memo","globe_with_meridians"),
        ["Lyrics timing offset"]=("memo","stopwatch"),
        ["Live activity \u00b7 audio, progress & focus breathing"]=("high_voltage",""),
        ["Feedback for volume & audio device changes"]=("speaker_high_volume",""),
        ["Gentle waveform motion during quiet playback"]=("speaker_low_volume",""),
        ["Volume indicator above windows"]=("speaker_medium_volume","window"),
        ["Volume indicator style"]=("speaker_medium_volume","artist_palette"),
        ["Use MayBi for standard volume keys"]=("keyboard","speaker_high_volume"),
        ["Closed-island brightness indicator"]=("sun",""),
        ["Network transfer rates"]=("antenna_bars",""),
        ["Storage capacity"]=("computer_disk",""),
        ["Processes by memory"]=("chart_increasing",""),
        ["24-hour clock"]=("mantelpiece_clock",""),
        ["Show seconds in Status"]=("stopwatch",""),
        ["Show date"]=("calendar",""),
        ["Save text & image history locally"]=("clipboard",""),
        ["Temporary clipboard duration"]=("clipboard","timer_clock"),
        ["End temporary clipboard on Windows lock"]=("clipboard","locked"),
        ["Show CPU widget"]=("atom_symbol",""),
        ["Show RAM widget"]=("floppy_disk",""),
        ["Show GPU widget"]=("video_game",""),
        ["Show network widget"]=("satellite_antenna",""),
        ["Show disk activity widget"]=("optical_disk",""),
        ["Enable MayBi Start"]=("house","check_mark_button"),
        ["Show menu content section"]=("newspaper",""),
        ["Menu content"]=("notebook",""),
        ["Show apps in menu content"]=("package","desktop_computer"),
        ["Show files in menu content"]=("page_with_curl",""),
        ["Recommended rows"]=("glowing_star",""),
        ["MayBi Start corner"]=("house","compass"),
        ["MayBi Start display"]=("house","television"),
        ["Win opens MayBi Start"]=("keyboard","house"),
        ["Show Phone Link beside Start"]=("mobile_phone",""),
        ["Little surprises"]=("wrapped_gift",""),
        ["Search files with Everything"]=("magnifying_glass_tilted_right",""),
        ["Recording resolution"]=("video_camera",""),
        ["Recording frame rate"]=("film_frames","stopwatch"),
        ["Recording countdown"]=("clapper_board","timer_clock"),
        ["Record system sound"]=("record_button","speaker_high_volume"),
        ["Record microphone"]=("microphone",""),
        ["Save recordings automatically"]=("floppy_disk","check_mark_button"),
        ["Recording space reserve"]=("computer_disk","minus"),
        ["Warn before reaching recording reserve"]=("warning",""),
        ["Recognition language"]=("memo","magnifying_glass_tilted_left"),
        ["Show floating notes"]=("memo",""),
        ["Auto-hide floating notes"]=("memo","down_arrow"),
        ["Align notes to widget grid"]=("memo","magnet"),
        ["Enable microphone ducking"]=("studio_microphone",""),
        ["Music volume during speech"]=("headphone",""),
        ["Smooth transition"]=("shuffle_tracks_button",""),
        ["Receiver link lifetime"]=("chains",""),
        ["Keep local activity history"]=("counterclockwise_arrows_button",""),
        ["Keep local app usage totals"]=("bar_chart","window"),
        ["Activity history retention"]=("file_cabinet","timer_clock"),
        ["Save notification history on this PC"]=("bell",""),
        ["Notification history retention"]=("bell","hourglass_not_done"),
        ["Pause during fullscreen apps and games"]=("video_game","pause_button"),
        ["Pause when a window is maximized"]=("window","pause_button"),
        ["Pause on battery power"]=("battery","pause_button"),
        ["Pause only the covered display"]=("television","pause_button"),
    };
    private static readonly Dictionary<string,BitmapImage> Cache=new(StringComparer.Ordinal);
    // Distinct "base+badge" picture keys; used to prove no two rows look the same.
    internal static IReadOnlyDictionary<string,string> All=>Entries.ToDictionary(entry=>entry.Key,entry=>entry.Value.Base+"+"+entry.Value.Badge,StringComparer.Ordinal);
    internal static bool Has(string identity)=>Entries.ContainsKey(identity);

    private static ImageSource Load(string name)
    {
        if(Cache.TryGetValue(name,out var cached))return cached;
        var image=new BitmapImage();
        image.BeginInit();
        image.UriSource=new Uri($"pack://application:,,,/Assets/Icons3D/{name}.png");
        image.CacheOption=BitmapCacheOption.OnLoad;
        image.EndInit();image.Freeze();
        return Cache[name]=image;
    }

    internal static FrameworkElement? Badge(string identity)
    {
        if(!Entries.TryGetValue(identity,out var entry))return null;
        bool hasBadge=entry.Badge.Length>0;
        var host=new Grid{Width=46,Height=46,Tag="MayFinderPreserve",SnapsToDevicePixels=true};
        var main=new Image{Source=Load(entry.Base),Stretch=Stretch.Uniform,
            Width=hasBadge?38:44,Height=hasBadge?38:44,
            HorizontalAlignment=hasBadge?HorizontalAlignment.Left:HorizontalAlignment.Center,
            VerticalAlignment=hasBadge?VerticalAlignment.Top:VerticalAlignment.Center};
        RenderOptions.SetBitmapScalingMode(main,BitmapScalingMode.HighQuality);
        host.Children.Add(main);
        if(hasBadge)
        {
            var corner=new Image{Source=Load(entry.Badge),Stretch=Stretch.Uniform,Width=24,Height=24,
                HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,
                Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=4,ShadowDepth=1,Opacity=.4,Color=Colors.Black}};
            RenderOptions.SetBitmapScalingMode(corner,BitmapScalingMode.HighQuality);
            host.Children.Add(corner);
        }
        System.Windows.Automation.AutomationProperties.SetAutomationId(host,"row-icon:"+identity);
        return host;
    }
}
