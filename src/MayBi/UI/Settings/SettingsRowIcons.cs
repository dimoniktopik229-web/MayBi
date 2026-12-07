using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ShapePath=System.Windows.Shapes.Path;

namespace MayBi;

// One outline glyph per setting row (24x24, stroked). Every row gets its own picture so
// rows that used to share a generic illustration (all "icon size" rows, all running
// indicator rows, ...) can be told apart at a glance. Keys are the rows' English labels.
// Style: two-tone. A translucent tile in the page's hue, the glyph tinted with a soft fill.
internal static class SettingsRowIcons
{
    private static readonly Dictionary<string,(int Hue,string Path)> Entries=new(StringComparer.Ordinal)
    {
        ["Dock icon size"]=(262,"M7 9 H17 V19 H7 Z M3 7 V3 H7 M21 7 V3 H17 M3 21 H5 M19 21 H21"),
        ["Pinned section icon size"]=(262,"M5 10 H15 V20 H5 Z M17 3 L21 7 M18 4 L15 9 M20 6 L15 9 M15 9 L13 11 M19 15 V20 H14"),
        ["Running section icon size"]=(262,"M6 4 H18 V16 H6 Z M11 20 H13 M2 10 V4 H4 M22 10 V4 H20"),
        ["Utility section icon size"]=(262,"M6 6 H18 V18 H6 Z M12 9 V15 M9 12 H15 M2 2 L5 5 M22 2 L19 5"),
        ["Library icon size"]=(200,"M3 3 H13 V13 H3 Z M16 3 H21 V8 H16 Z M3 16 H8 V21 H3 Z M16 16 H21 V21 H16 Z"),
        ["All icon size"]=(200,"M4 4 H6 V6 H4 Z M11 4 H13 V6 H11 Z M18 4 H20 V6 H18 Z M4 11 H6 V13 H4 Z M10 10 H14 V14 H10 Z M18 11 H20 V13 H18 Z M4 18 H6 V20 H4 Z M11 18 H13 V20 H11 Z M18 18 H20 V20 H18 Z"),
        ["Running indicator shape"]=(262,"M7 3 H17 V13 H7 Z M9 19 A1.5 1.5 0 1 1 9 18.99 M14 18 H18 V21 H14 Z"),
        ["Running indicator length"]=(262,"M7 3 H17 V13 H7 Z M4 19 H20 M4 17 V21 M20 17 V21"),
        ["Running indicator thickness"]=(262,"M7 3 H17 V12 H7 Z M7 17 H17 V20 H7 Z M21 15 V22 M20 16 L21 15 L22 16 M20 21 L21 22 L22 21"),
        ["Running indicator opacity"]=(262,"M7 3 H17 V13 H7 Z M5 19 H8 M10 19 H13 M15 19 H16 M18 19 H18.5"),
        ["Dock opacity"]=(262,"M2 15 H22 V21 H2 Z M5 18 H6 M9 18 H10 M13 18 H14 M17 18 H18 M8 4 A4 4 0 1 1 7.99 4 M8 4 V12"),
        ["Library background blur"]=(200,"M4 4 H10 V10 H4 Z M14 4 H20 V10 H14 Z M3 15 Q6 13 9 15 Q12 17 15 15 Q18 13 21 15 M3 19 Q6 17 9 19 Q12 21 15 19 Q18 17 21 19"),
        ["Library wallpaper dimming"]=(200,"M3 5 H21 V19 H3 Z M3 15 L8 10 L13 15 L16 12 L21 17 M18 6 A3 3 0 1 0 20 10 A3 3 0 0 1 18 6 Z"),
        ["Hover animation duration"]=(262,"M3 20 H21 M6 17 H10 V13 H6 Z M14 17 H18 V10 H14 Z M16 7 V3 M14 5 L16 3 L18 5"),
        ["Dock hide animation duration"]=(262,"M3 21 H21 M7 8 H17 V14 H7 Z M12 15 V19 M10 17 L12 19 L14 17 M12 2 V5"),
        ["Dock icon spacing"]=(262,"M2 8 H7 V16 H2 Z M17 8 H22 V16 H17 Z M9 12 H15 M10 10 L9 12 L10 14 M14 10 L15 12 L14 14"),
        ["Separator and gap size"]=(262,"M2 9 H8 V15 H2 Z M16 9 H22 V15 H16 Z M12 5 V19"),
        ["Magnify icons on hover"]=(262,"M3 3 H12 V12 H3 Z M14 14 A4 4 0 1 1 13.99 14 M17 17 L21 21"),
        ["Dock magnification"]=(262,"M2 20 H22 M3 17 H5 V15 H3 Z M7 17 H10 V13 H7 Z M11 17 H15 V9 H11 Z M16 17 H19 V13 H16 Z M20 17 H22 V15 H20 Z"),
        ["Grayscale icons while idle"]=(262,"M5 5 H19 V19 H5 Z M5 9 L9 5 M5 13 L13 5 M5 17 L17 5 M7 19 L19 7"),
        ["Idle icon opacity"]=(262,"M5 5 H8 M11 5 H13 M16 5 H19 V8 M19 11 V13 M19 16 V19 H16 M13 19 H11 M8 19 H5 V16 M5 13 V11 M5 8 V5"),
        ["Show names under app icons"]=(262,"M7 3 H17 V13 H7 Z M5 17 H19 M8 21 H16"),
        ["Show running applications"]=(262,"M6 3 H18 V15 H6 Z M12 19 A1.5 1.5 0 1 1 11.99 19 M9 9 L11 11 L15 7"),
        ["Click active app to minimize"]=(262,"M3 4 H21 V16 H3 Z M3 8 H21 M12 11 V21 M9 18 L12 21 L15 18"),
        ["Enable MayDock"]=(262,"M2 15 H22 V21 H2 Z M6 18 H7 M11 18 H12 M16 18 H17 M12 3 V10 M8 6 A6 6 0 1 0 16 6"),
        ["Separate running applications"]=(262,"M2 9 H6 V15 H2 Z M8 9 H12 V15 H8 Z M15 5 V19 M18 9 H22 V15 H18 Z M20 18 V18.1"),
        ["Keep clear of Windows taskbar"]=(262,"M2 20 H22 M2 17 H22 M6 9 H18 V13 H6 Z M12 4 V7 M10 6 L12 4 L14 6"),
        ["MayDock screen"]=(262,"M3 4 H21 V16 H3 Z M9 20 H15 M12 16 V20 M8 13 H16"),
        ["Dock screen edge"]=(262,"M3 3 H21 V21 H3 Z M7 17 H17 M7 14 L5 17 L7 20"),
        ["Dock visibility"]=(262,"M2 18 H22 M6 15 H18 M8 8 Q12 4 16 8 Q12 12 8 8 Z M12 7.5 V8.5"),
        ["Dock corner radius"]=(262,"M4 20 V12 Q4 4 12 4 H20 M8 20 V13 Q8 8 13 8 H20"),
        ["Show live window previews on hover"]=(262,"M3 3 H15 V11 H3 Z M5 6 H9 M5 8 H12 M13 17 L13 13 L21 18 L17 18.5 L15 22 Z"),
        ["Window preview delay"]=(262,"M3 4 H14 V12 H3 Z M18 14 A4 4 0 1 1 17.99 14 M18 16 V18 L19.5 19"),
        ["Open folder stacks"]=(262,"M3 9 H9 L11 11 H21 V20 H3 Z M5 6 H19 M7 3 H17"),
        ["Open dropped files with applications"]=(262,"M6 2 H13 L17 6 V12 M6 2 V12 M13 2 V6 H17 M4 17 H20 V21 H4 Z M12 12 V15 M10 13 L12 15 L14 13"),
        ["Show dock rail while idle"]=(262,"M2 19 H22 M7 15 H17 M10 8 A2 2 0 1 1 9.99 8 M14 8 A2 2 0 1 1 13.99 8"),
        ["Dock icon style"]=(262,"M4 4 H10 V10 H4 Z M17 4 A3 3 0 1 1 16.99 4 M4 14 L7 20 L10 14 Z M14 14 Q20 14 20 20 Q14 20 14 14 Z"),
        ["Application library"]=(200,"M4 3 H8 V21 H4 Z M10 3 H14 V21 H10 Z M16 4 L19.5 3.5 L22 20.5 L18.5 21 Z"),
        ["Add item to MayDock"]=(262,"M2 16 H22 V21 H2 Z M12 3 V12 M8 7 H16"),
        ["Recycle bin"]=(262,"M4 6 H20 M9 6 V3 H15 V6 M6 6 L7 21 H17 L18 6 M10 10 V17 M14 10 V17"),
        ["MayDock settings"]=(262,"M2 16 H22 V21 H2 Z M12 4 A3 3 0 1 1 11.99 4 M12 1 V2 M12 10 V11 M7.5 7 H8.5 M15.5 7 H16.5"),
        ["Dock horizontal offset"]=(262,"M2 15 H22 V20 H2 Z M5 8 H19 M8 5 L5 8 L8 11 M16 5 L19 8 L16 11"),
        ["Dock vertical offset"]=(262,"M2 17 H22 V21 H2 Z M12 2 V13 M9 5 L12 2 L15 5 M9 10 L12 13 L15 10"),
        ["Dock screen zone"]=(262,"M3 3 H21 V21 H3 Z M7 13 H17 V18 H7 Z M7 9 H8 M10 9 H11 M13 9 H14 M16 9 H17"),
        ["Segmented dock"]=(262,"M2 15 H8 V20 H2 Z M10 15 H14 V20 H10 Z M16 15 H22 V20 H16 Z M5 10 V12 M12 10 V12 M19 10 V12"),
        ["Hover wave width"]=(262,"M2 20 H22 M2 17 Q12 2 22 17 M6 10 H18 M8 8 L6 10 L8 12 M16 8 L18 10 L16 12"),
        ["Recent files arrow addon"]=(262,"M3 15 H15 V20 H3 Z M17 17 H22 M20 15 L22 17 L20 19 M7 3 H13 L15 5 V11 H7 Z"),
        ["Recent arrow position"]=(262,"M3 15 H21 V20 H3 Z M17 4 V11 M15 9 L17 11 L19 9 M5 7 H11"),
        ["Recent arrow dock side"]=(262,"M3 15 H21 V20 H3 Z M3 11 H8 M6 9 L8 11 L6 13 M21 11 H16"),
        ["Preview folders on hover"]=(262,"M3 7 H9 L11 9 H21 V19 H3 Z M14 12 A2.5 2.5 0 1 1 13.99 12 M15.8 14.8 L18 17"),
        ["Enable application library"]=(200,"M3 4 H21 V20 H3 Z M7 8 H9 V10 H7 Z M11 8 H13 V10 H11 Z M15 8 H17 V10 H15 Z M7 14 H9 V16 H7 Z M11 14 H13 V16 H11 Z"),
        ["Automatically update All catalog"]=(200,"M4 12 A8 8 0 0 1 18 6.5 M20 12 A8 8 0 0 1 6 17.5 M18 3 V7 H14 M6 21 V17 H10 M10 10 H14 V14 H10 Z"),
        ["Library columns"]=(200,"M3 4 H7 V20 H3 Z M10 4 H14 V20 H10 Z M17 4 H21 V20 H17 Z"),
        ["Library rows"]=(200,"M4 3 H20 V7 H4 Z M4 10 H20 V14 H4 Z M4 17 H20 V21 H4 Z"),
        ["Horizontal icon spacing"]=(200,"M3 9 H8 V15 H3 Z M16 9 H21 V15 H16 Z M9 5 H15 M10 3 L9 5 L10 7 M14 3 L15 5 L14 7"),
        ["Vertical icon spacing"]=(200,"M9 3 H15 V8 H9 Z M9 16 H15 V21 H9 Z M5 9 V15 M3 10 L5 9 L7 10 M3 14 L5 15 L7 14"),
        ["Snap library icons to grid"]=(200,"M3 9 H21 M3 15 H21 M9 3 V21 M15 3 V21 M10 10 H14 V14 H10 Z"),
        ["All horizontal icon spacing"]=(200,"M2 10 H5 V14 H2 Z M10.5 10 H13.5 V14 H10.5 Z M19 10 H22 V14 H19 Z M6 18 H9 M15 18 H18"),
        ["All vertical icon spacing"]=(200,"M10 2 H14 V5 H10 Z M10 10.5 H14 V13.5 H10 Z M10 19 H14 V22 H10 Z M18 6 V9 M18 15 V18"),
        ["Show application names in library"]=(200,"M3 3 H9 V9 H3 Z M15 3 H21 V9 H15 Z M3 12 H9 M15 12 H21 M3 15 H9 V21 H3 Z M15 15 H21 V21 H15 Z"),
        ["Hide Windows taskbars on all monitors"]=(230,"M2 3 H11 V12 H2 Z M13 3 H22 V12 H13 Z M2 17 H22 M4 21 L20 15"),
        ["Windows taskbar shortcut modifiers"]=(230,"M3 6 H10 V13 H3 Z M14 6 H21 V13 H14 Z M12 9.5 H12.1 M3 18 H21"),
        ["Windows taskbar shortcut key"]=(230,"M5 5 H19 V17 H5 Z M9 9 H15 M12 9 V13 M3 21 H21"),
        ["Enable MayStage"]=(320,"M3 5 H8 V9 H3 Z M3 11 H8 V15 H3 Z M11 4 H21 V18 H11 Z M3 17 H8"),
        ["MayStage screen"]=(320,"M2 4 H22 V17 H2 Z M10 21 H14 M4 7 H7 V10 H4 Z M4 12 H7 V15 H4 Z"),
        ["MayStage side"]=(320,"M3 3 H21 V21 H3 Z M7 7 V17 M10 12 H17 M10 12 L12 10 M10 12 L12 14"),
        ["MayStage visibility"]=(320,"M3 4 H8 V20 H3 Z M11 12 Q16 6 21 12 Q16 18 11 12 Z M16 11.5 V12.5"),
        ["Enable live stage previews"]=(320,"M3 5 H11 V11 H3 Z M3 13 H11 V19 H3 Z M17 12 A3 3 0 1 1 16.99 12 M14 7 Q17 5 20 7 M14 17 Q17 19 20 17"),
        ["Show minimized windows"]=(320,"M3 4 H21 V15 H3 Z M8 19 H16 M12 7 V12 M10 10 L12 12 L14 10"),
        ["Hide active window preview"]=(320,"M3 5 H21 V17 H3 Z M3 9 H21 M8 12 L16 15 M16 12 L8 15"),
        ["Show window titles in stage"]=(320,"M4 4 H20 V20 H4 Z M7 7 H17 M7 10 H13 M7 13 H17 V17 H7 Z"),
        ["Automatically size Stage previews"]=(320,"M4 6 H14 V14 H4 Z M17 17 L21 21 M21 17 V21 H17 M8 18 H16 M18 4 V12 M16 6 L18 4 L20 6"),
        ["Preview size"]=(320,"M4 7 H17 V17 H4 Z M20 4 V11 M18 6 L20 4 L22 6 M7 21 H17"),
        ["Windows per page"]=(320,"M3 3 H10 V8 H3 Z M3 10 H10 V15 H3 Z M3 17 H10 V21 H3 Z M14 9 H20 M14 13 H18 M14 17 H21"),
        ["Group windows of the same app"]=(320,"M6 3 H18 V11 H6 Z M4 7 H5 M4 7 V14 H16 M2 11 V18 H14"),
        ["Compact Stage stacks"]=(320,"M4 4 H20 V8 H4 Z M4 10 H20 V14 H4 Z M8 17 H16 M10 20 H14"),
        ["Independent panels on every display"]=(320,"M2 5 H10 V13 H2 Z M14 5 H22 V13 H14 Z M4 10 H8 M16 10 H20 M6 17 V19 M18 17 V19"),
        ["Display to configure"]=(320,"M3 4 H21 V16 H3 Z M9 20 H15 M12 7 A2 2 0 1 1 11.99 7 M10 13 Q12 10 14 13"),
        ["Left capsule content"]=(170,"M2 9 H11 Q13 9 13 12 Q13 15 11 15 H2 Z M5 12 H9 M16 12 H22"),
        ["Left capsule width"]=(170,"M3 8 H13 Q16 8 16 11 Q16 14 13 14 H3 Z M3 19 H16 M5 17 L3 19 L5 21 M14 17 L16 19 L14 21"),
        ["Left capsule height"]=(170,"M3 6 H11 Q15 6 15 12 Q15 18 11 18 H3 Z M20 5 V19 M18 7 L20 5 L22 7 M18 17 L20 19 L22 17"),
        ["Right capsule width"]=(170,"M21 8 H11 Q8 8 8 11 Q8 14 11 14 H21 Z M8 19 H21 M10 17 L8 19 L10 21 M19 17 L21 19 L19 21"),
        ["Right capsule height"]=(170,"M21 6 H13 Q9 6 9 12 Q9 18 13 18 H21 Z M4 5 V19 M2 7 L4 5 L6 7 M2 17 L4 19 L6 17"),
        ["Pin CPU"]=(170,"M7 7 H17 V17 H7 Z M10 10 H14 V14 H10 Z M9 3 V7 M15 3 V7 M9 17 V21 M15 17 V21 M3 9 H7 M17 15 H21"),
        ["Pin RAM"]=(170,"M2 8 H22 V15 H2 Z M5 11 H7 M9 11 H11 M13 11 H15 M17 11 H19 M5 15 V18 M9 15 V18 M15 15 V18 M19 15 V18"),
        ["Pin GPU"]=(170,"M2 7 H20 V17 H2 Z M10 12 A3 3 0 1 1 9.99 12 M15 10 H17 M15 14 H17 M20 10 H22 M4 17 V20"),
        ["Pin network"]=(170,"M12 3 A9 9 0 1 1 11.99 3 M3 12 H21 M12 3 Q16 8 16 12 Q16 16 12 21 M12 3 Q8 8 8 12 Q8 16 12 21"),
        ["Pin disk activity"]=(170,"M3 6 H21 V18 H3 Z M17 12 A1 1 0 1 1 16.99 12 M6 12 H8 L9.5 9 L11 15 L12.5 12 H14"),
        ["Move monitoring pins"]=(170,"M12 2 V22 M2 12 H22 M9 5 L12 2 L15 5 M9 19 L12 22 L15 19 M5 9 L2 12 L5 15 M19 9 L22 12 L19 15"),
        ["Monitoring grid size"]=(170,"M3 3 H21 V21 H3 Z M3 12 H21 M12 3 V21 M6 6 L9 9 M9 6 V9 H6"),
        ["Closed media content"]=(285,"M4 9 H20 Q22 9 22 12 Q22 15 20 15 H4 Q2 15 2 12 Q2 9 4 9 Z M6 13 V11 M9 14 V10 M12 13 V11 M15 14 V10"),
        ["Closed media icon"]=(285,"M3 8 H21 Q23 8 23 12 Q23 16 21 16 H3 Q1 16 1 12 Q1 8 3 8 Z M6 14 V10 L10 9.5 V13.5 M6 14 A1 1 0 1 1 5.99 14"),
        ["Switch to the app that starts playing"]=(285,"M3 4 H11 V10 H3 Z M13 14 H21 V20 H13 Z M7 13 Q7 17 11 17 M9 15 L11 17 L9 19 M16 11 L18 7 L20 11"),
        ["Exclude browser media sessions"]=(285,"M12 3 A9 9 0 1 1 11.99 3 M3 12 H21 M5 5 L19 19"),
        ["Visualizer input"]=(285,"M3 18 V14 M7 18 V9 M11 18 V12 M15 18 V6 M19 18 V11 M2 21 H22"),
        ["Visualizer sensitivity"]=(285,"M3 15 V12 M6 15 V9 M9 15 V11 M12 15 V6 M3 20 H21 M15 20 A1.5 1.5 0 1 1 14.99 20 M17 9 Q20 11 17 13 M19 7 Q23 11 19 15"),
        ["Show synced lyrics in the media panel"]=(285,"M4 5 H14 M4 9 H18 M4 13 H11 M4 17 H15 M19 13 V20 M19 13 L22 12"),
        ["Lyrics animation preset"]=(285,"M3 6 H11 M3 11 H15 M3 16 H9 M15 15 Q18 12 21 15 M19 13 L21 15 L19 17"),
        ["Lyrics writing system"]=(285,"M3 5 H11 M7 5 V3 M4 13 Q8 11 10 5 M5 8 Q8 13 11 13 M13 21 L17 11 L21 21 M14.5 17 H19.5"),
        ["Lyrics timing offset"]=(285,"M4 6 H14 M4 11 H10 M17 14 A5 5 0 1 1 16.99 14 M17 16 V19 L19 20 M4 16 H9"),
        ["Live activity \u00b7 audio, progress & focus breathing"]=(285,"M2 12 H6 L8 7 L11 17 L14 9 L16 12 H22 M12 3 V4"),
        ["Feedback for volume & audio device changes"]=(285,"M3 9 H7 L12 5 V19 L7 15 H3 Z M16 9 Q18 12 16 15 M19 6 Q23 12 19 18"),
        ["Gentle waveform motion during quiet playback"]=(285,"M2 12 Q5 9 8 12 Q11 15 14 12 Q17 9 20 12 Q21 13 22 12 M6 18 H18"),
        ["Volume indicator above windows"]=(285,"M3 3 H21 V17 H3 Z M7 9 H17 V12 H7 Z M7 21 H17"),
        ["Volume indicator style"]=(285,"M3 7 H21 Q22 7 22 9 V11 Q22 13 21 13 H3 Q2 13 2 11 V9 Q2 7 3 7 Z M4 10 H13 M6 19 A2 2 0 1 1 5.99 19 M12 17 H20 V21 H12 Z"),
        ["Use MayBi for standard volume keys"]=(285,"M3 6 H21 V18 H3 Z M7 10 H9 M11 10 H13 M15 10 H17 M8 14 H16 M18 3 V4"),
        ["Closed-island brightness indicator"]=(285,"M12 8 A4 4 0 1 1 11.99 8 M12 2 V4 M12 20 V22 M4 12 H2 M22 12 H20 M5 5 L6.5 6.5 M17.5 17.5 L19 19 M19 5 L17.5 6.5 M5 19 L6.5 17.5"),
        ["Network transfer rates"]=(35,"M7 3 V17 M3 13 L7 17 L11 13 M17 21 V7 M13 11 L17 7 L21 11"),
        ["Storage capacity"]=(35,"M4 5 Q4 3 12 3 Q20 3 20 5 V19 Q20 21 12 21 Q4 21 4 19 Z M4 5 Q4 7 12 7 Q20 7 20 5 M4 12 Q4 14 12 14 Q20 14 20 12"),
        ["Processes by memory"]=(35,"M3 5 H21 M3 10 H16 M3 15 H11 M3 20 H7"),
        ["24-hour clock"]=(35,"M12 3 A9 9 0 1 1 11.99 3 M12 7 V12 H16 M8 17 H9.5 M14.5 17 H16"),
        ["Show seconds in Status"]=(35,"M12 4 A8 8 0 1 1 11.99 4 M12 12 L16 8 M12 1 V3 M10 1 H14"),
        ["Show date"]=(35,"M3 5 H21 V21 H3 Z M3 10 H21 M8 3 V7 M16 3 V7 M8 14 H10 M14 14 H16 M8 17 H10"),
        ["Save text & image history locally"]=(210,"M8 3 H16 V6 H8 Z M5 5 H8 M16 5 H19 V21 H5 V5 M8 11 H16 M8 15 H13"),
        ["Temporary clipboard duration"]=(210,"M7 3 H13 V5 H7 Z M4 4 H7 M13 4 H16 V10 M4 4 V20 H11 M17 16 A5 5 0 1 1 16.99 16 M17 14 V16 L18.5 17.5"),
        ["End temporary clipboard on Windows lock"]=(210,"M6 11 H18 V21 H6 Z M8 11 V7 A4 4 0 1 1 16 7 V11 M12 15 V17"),
        ["Show CPU widget"]=(190,"M5 5 H19 V19 H5 Z M9 9 H15 V15 H9 Z M9 2 V5 M15 2 V5 M2 9 H5 M19 15 H22"),
        ["Show RAM widget"]=(190,"M3 9 H21 V16 H3 Z M7 12 H9 M11 12 H13 M15 12 H17 M5 6 H19"),
        ["Show GPU widget"]=(190,"M3 8 H19 V17 H3 Z M11 12.5 A2.5 2.5 0 1 1 10.99 12.5 M19 11 H22 M6 5 H16"),
        ["Show network widget"]=(190,"M2 9 Q12 0 22 9 M5 12.5 Q12 6 19 12.5 M8.5 16 Q12 13 15.5 16 M12 19.5 V20"),
        ["Show disk activity widget"]=(190,"M3 5 H21 V19 H3 Z M7 15 H17 M7 9 L10 12 L13 8 L17 11"),
        ["Enable MayBi Start"]=(190,"M3 3 H10 V10 H3 Z M14 3 H21 V10 H14 Z M3 14 H10 V21 H3 Z M17.5 14 V21 M14 17.5 H21"),
        ["Show menu content section"]=(190,"M3 3 H21 V21 H3 Z M3 9 H21 M7 13 H17 M7 17 H13"),
        ["Menu content"]=(190,"M4 4 H20 V20 H4 Z M8 8 H11 V11 H8 Z M13 8 H16 V11 H13 Z M8 14 H16"),
        ["Show apps in menu content"]=(190,"M4 4 H10 V10 H4 Z M14 4 H20 V10 H14 Z M4 14 H10 V20 H4 Z M14 14 H20 V20 H14 Z"),
        ["Show files in menu content"]=(190,"M6 2 H14 L18 6 V22 H6 Z M14 2 V6 H18 M9 12 H15 M9 16 H15"),
        ["Recommended rows"]=(190,"M4 5 H8 V9 H4 Z M10 7 H20 M4 15 H8 V19 H4 Z M10 17 H20 M12 11.5 L13 13 L14.5 12"),
        ["MayBi Start corner"]=(190,"M3 3 H21 V21 H3 Z M3 15 H9 V21 M5 17 H7"),
        ["MayBi Start display"]=(190,"M3 4 H21 V16 H3 Z M9 20 H15 M6 11 H9 V14 H6 Z"),
        ["Win opens MayBi Start"]=(190,"M3 4 L10 3 V11 H3 Z M12 3 L21 2 V11 H12 Z M3 13 H10 V20 L3 19 Z M12 13 H21 V22 L12 21 Z"),
        ["Show Phone Link beside Start"]=(190,"M7 2 H15 V22 H7 Z M10 19 H12 M17 8 Q19 10 17 12 M19 6 Q22 10 19 14"),
        ["Little surprises"]=(190,"M4 10 H20 V21 H4 Z M3 7 H21 V10 H3 Z M12 7 V21 M12 7 Q8 2 6 5 Q6 7 12 7 Q16 2 18 5 Q18 7 12 7"),
        ["Search files with Everything"]=(190,"M10 3 A7 7 0 1 1 9.99 3 M15 15 L21 21 M7 8 H13 M7 11 H13 M7 14 H11"),
        ["Recording resolution"]=(350,"M2 5 H22 V19 H2 Z M5 9 V8 H8 M19 15 V16 H16 M10 12 H14"),
        ["Recording frame rate"]=(350,"M3 5 H21 V19 H3 Z M7 5 V19 M17 5 V19 M3 9 H7 M3 15 H7 M17 9 H21 M17 15 H21"),
        ["Recording countdown"]=(350,"M12 4 A8 8 0 1 1 11.99 4 M12 8 L12 12 M9 2 H15 M10 16 H14"),
        ["Record system sound"]=(350,"M2 9 H6 L11 5 V19 L6 15 H2 Z M15 6 H22 V18 H15 Z M18.5 14 A1 1 0 1 1 18.49 14 M17 9 H20"),
        ["Record microphone"]=(350,"M9 3 H15 V13 Q15 16 12 16 Q9 16 9 13 Z M5 11 Q5 19 12 19 Q19 19 19 11 M12 19 V22 M3 3 A1 1 0 1 1 2.99 3"),
        ["Save recordings automatically"]=(350,"M4 3 H17 L21 7 V21 H4 Z M8 3 V8 H15 V3 M12 17 A2.5 2.5 0 1 1 11.99 17"),
        ["Recording space reserve"]=(350,"M3 7 H21 V17 H3 Z M3 12 H14 M14 7 V17 M17 10 L19 12 L17 14"),
        ["Warn before reaching recording reserve"]=(350,"M12 3 L22 20 H2 Z M12 9 V14 M12 17 V17.1"),
        ["Recognition language"]=(350,"M3 7 V3 H7 M17 3 H21 V7 M21 17 V21 H17 M7 21 H3 V17 M8 16 L12 7 L16 16 M9.5 13 H14.5"),
        ["Show floating notes"]=(140,"M4 4 H20 V15 L15 20 H4 Z M15 20 V15 H20 M8 9 H16 M8 12 H13"),
        ["Auto-hide floating notes"]=(140,"M4 4 H16 V12 L12 16 H4 Z M12 16 V12 H16 M18 14 Q21 17 18 20 M15 21 H22"),
        ["Align notes to widget grid"]=(140,"M3 3 H21 V21 H3 Z M3 12 H21 M12 3 V21 M5 5 H10 V10 H5 Z"),
        ["Enable microphone ducking"]=(140,"M5 4 H9 V12 Q9 14 7 14 Q5 14 5 12 Z M7 17 V20 M14 8 V16 M17 10 V14 M20 11 V13"),
        ["Music volume during speech"]=(140,"M8 18 V6 L18 4 V16 M8 18 A2 2 0 1 1 7.99 18 M18 16 A2 2 0 1 1 17.99 16 M2 21 H12"),
        ["Smooth transition"]=(140,"M2 19 Q7 19 12 12 Q17 5 22 5 M2 5 H4 M20 19 H22"),
        ["Receiver link lifetime"]=(140,"M9 14 L15 8 M7 11 L5 13 A3 3 0 0 0 9 17 L11 15 M17 13 L19 11 A3 3 0 0 0 15 7 L13 9 M18 19 A3 3 0 1 1 17.99 19"),
        ["Keep local activity history"]=(15,"M12 4 A8 8 0 1 0 20 12 M20 4 V8 H16 M12 8 V12 L15 14"),
        ["Keep local app usage totals"]=(15,"M3 20 H21 M5 20 V12 M10 20 V6 M15 20 V14 M20 20 V9"),
        ["Activity history retention"]=(15,"M4 5 H20 V9 H4 Z M5 9 V20 H19 V9 M10 13 H14"),
        ["Save notification history on this PC"]=(15,"M6 9 Q6 4 12 4 Q18 4 18 9 V15 L20 17 H4 L6 15 Z M10 20 H14"),
        ["Notification history retention"]=(15,"M5 8 Q5 4 10 4 Q15 4 15 8 V13 L17 15 H3 L5 13 Z M18 16 A4 4 0 1 1 17.99 16 M18 18 V20 L19 21"),
        ["Pause during fullscreen apps and games"]=(180,"M3 3 H21 V21 H3 Z M10 9 V15 M14 9 V15 M3 7 H5 M19 7 H21"),
        ["Pause when a window is maximized"]=(180,"M3 4 H21 V20 H3 Z M3 8 H21 M10 12 V17 M14 12 V17"),
        ["Pause on battery power"]=(180,"M3 7 H19 V17 H3 Z M19 10 H21 V14 H19 M9 10 V14 M13 10 V14"),
        ["Pause only the covered display"]=(180,"M2 5 H11 V14 H2 Z M13 5 H22 V14 H13 Z M5 8 V11 M8 8 V11 M4 18 H20"),
    };
    internal static IReadOnlyDictionary<string,string> All=>Entries.ToDictionary(entry=>entry.Key,entry=>entry.Value.Path,StringComparer.Ordinal);
    internal static bool Has(string identity)=>Entries.ContainsKey(identity);

    internal static FrameworkElement? Badge(string identity)
    {
        if(!Entries.TryGetValue(identity,out var entry))return null;
        bool contrast=Accessibility.HighContrast,light=MayFinderAppearance.Light;
        var geometry=Geometry.Parse(entry.Path);
        Brush Paint(double s,double l,double a){var brush=new SolidColorBrush(Hsl(entry.Hue,s,l,a));brush.Freeze();return brush;}
        var stroke=contrast?SystemColors.WindowTextBrush:light?Paint(.6,.38,1):Paint(.9,.82,1);
        var glyph=new Grid{Width=22,Height=22,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        if(!contrast)glyph.Children.Add(new ShapePath{Data=geometry,Stretch=Stretch.Uniform,Fill=Paint(.85,.65,light?.28:.35)});
        glyph.Children.Add(new ShapePath
        {
            Data=geometry,Stretch=Stretch.Uniform,Stroke=stroke,StrokeThickness=1.6,
            StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round
        });
        var tile=new Border
        {
            Width=40,Height=40,CornerRadius=new(12),Child=glyph,Tag="MayFinderPreserve",
            Background=contrast?SystemColors.WindowBrush:Paint(.7,light?.55:.6,light?.14:.16),
            BorderBrush=contrast?SystemColors.WindowTextBrush:Paint(.8,light?.5:.75,.28),BorderThickness=new(1)
        };
        System.Windows.Automation.AutomationProperties.SetAutomationId(tile,"row-icon:"+identity);
        return tile;
    }

    private static Color Hsl(double hue,double saturation,double lightness,double alpha)
    {
        double c=(1-Math.Abs(2*lightness-1))*saturation,h=(hue%360)/60,x=c*(1-Math.Abs(h%2-1)),m=lightness-c/2;
        (double r,double g,double b)=h switch{<1=>(c,x,0d),<2=>(x,c,0d),<3=>(0d,c,x),<4=>(0d,x,c),<5=>(x,0d,c),_=>(c,0d,x)};
        byte B(double v)=>(byte)Math.Round(Math.Clamp(v+m,0,1)*255);
        return Color.FromArgb((byte)Math.Round(alpha*255),B(r),B(g),B(b));
    }
}
