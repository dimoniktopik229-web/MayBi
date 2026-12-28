using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

// The native cards share the semantic outlines authored for the approved prototype.
internal static class GeometrySettingsArtwork
{
    private const string Prefix="geometry:";
    private static readonly Dictionary<string,string> Groups=new(StringComparer.Ordinal)
    {
        ["art-motion-transitions"]="sequence",
        ["art-motion-performance"]="gauge",
        ["art-layout-closed"]="closedNotch",
        ["art-layout-open"]="expandedPane",
        ["art-layout-hover"]="hoverPane",
        ["art-layout-screen"]="twoScreens",
        ["art-layout-edge"]="edgeDock",
        ["art-layout-tools"]="layoutTools",
    };
    private static readonly Dictionary<string,string> Rows=new(StringComparer.Ordinal)
    {
        ["duration"]="animationTime",
        ["feedback"]="pointerResponse",
        ["activity"]="livePulse",
        ["reduce"]="limitMotion",
        ["performance"]="profilePower",
        ["stats"]="frameChart",
        ["width"]="compactWidth",
        ["height"]="compactHeight",
        ["radius"]="cornerRadius",
        ["horizontal"]="alignHorizontal",
        ["top"]="topClearance",
        ["clock"]="clockAlign",
        ["compact"]="panelTabs",
        ["auto"]="autoSize",
        ["panelWidth"]="paneWidth",
        ["panelHeight"]="paneHeight",
        ["padding"]="innerPadding",
        ["scale"]="contentScale",
        ["gap"]="sectionGap",
        ["hoverWidth"]="hoverWidth",
        ["hoverHeight"]="hoverHeight",
        ["display"]="displayMode",
        ["monitor"]="displayPick",
        ["slide"]="screenSlide",
        ["slideDuration"]="slideTime",
        ["edge"]="edgeDock",
        ["vertical"]="alignVertical",
        ["inset"]="edgeGap",
        ["floatingTop"]="freeTopGap",
        ["unlocked"]="resizeHandles",
        ["profile"]="layoutProfile",
        ["placement"]="alignHorizontal",
    };
    private static readonly Dictionary<string,string> Paths=new(StringComparer.Ordinal)
    {
        ["alignHorizontal"]="M3 5h18m-18 1v12m18-12v12m-13-7h8v4H8zM3 18h18m-14-2-2 2 2 2m10-4 2 2-2 2",
        ["alignVertical"]="M4 3v18m16-18v18M8 8h5v8H8zM17 4v16m-2-13 2-3 2 3m-4 10 2 3 2-3",
        ["animationTime"]="M10 2h4m-2 0v3m6 2 2-2M4 10a8 8 0 1 1 0 6m0-5h4m-5 4h4m5-5v4l3 2",
        ["autoScreen"]="M3 4h18v13H3zm5 16h8m-6-8a3 3 0 1 0 4-4m-4 4V8h4",
        ["autoSize"]="M8 8h8v8H8zM4 8V4h4m8 0h4v4m0 8v4h-4m-8 0H4v-4m2-9 2 2m10 9-2-2m2-9-2 2m-10 9 2-2",
        ["clockAlign"]="M2 15V5h20v10M2 18h4m12 0h4m-5-3a5 5 0 1 1-10 0 5 5 0 1 1 10 0zm-5-3v3l2 1",
        ["closedNotch"]="M3 5h18v14H3zM7 5v2a2 2 0 0 0 2 2h6a2 2 0 0 0 2-2V5",
        ["compactHeight"]="M5 7h8a3 3 0 0 1 0 6H5a3 3 0 0 1 0-6zm13 0h4m-4 6h4m-2-6v6m-2 4h4m-4 4h4m-2-4v4",
        ["compactWidth"]="M7 9h10a3 3 0 0 1 0 6H7a3 3 0 0 1 0-6zm-4 9v3m18-3v3M3 20h18m-16-2-2 2 2 2m14-4 2 2-2 2",
        ["contentScale"]="M3 17l4-10 4 10m-6-3h4m4 3 4-12 5 12m-7-4h5",
        ["cornerRadius"]="M3 20V5h9a8 8 0 0 1 8 8v7m-8-11a4 4 0 0 1 4 4m-4-8v8h8M12 13h.01",
        ["disabledTap"]="M4 4l16 16M6 8l4 11 3-7 6-2-11-4",
        ["displayMode"]="M3 4h18v12H3zm9 12v4m-5 0h10m-9-8 2-4 2 4 3-3m-3 3h4",
        ["displayPick"]="M2 5h12v10H2zm8 12h3m2-8h7v11h-9v-3m3-2 2 2 3-4",
        ["eco"]="M4 19C2 9 12 5 20 4c0 8-4 15-13 15m-3 2 9-9",
        ["edgeDock"]="M3 4h18v16H3zM3 8h4v8H3m7-4h7m-5-2-2 2 2 2",
        ["edgeGap"]="M3 4v16m9-13h8v10h-8zM4 12h7m-5-2-2 2 2 2m3-4 2 2-2 2",
        ["expandedPane"]="M7 3h10v3h4v14H3V6h4zm-4 7h18M7 14h3v3H7zm6 0h5m-5 3h5",
        ["firstScreen"]="M2 5h9v11H2zm11 1h9v10h-9m-9 4h5m6 0h5M6 9l1-1v5",
        ["followPointer"]="M2 5h8v10H2zm10 0h10v10H12m-7 3h4m6 0h4m-8-9 3 12 2-4 4-1z",
        ["frameChart"]="M3 4h18v16H3zM3 8h18m-15-2h.01M7 16l3-3 3 1 4-4m-10 7h10",
        ["freeTopGap"]="M3 4h18m-16 2v9m-2-7 2-2 2 2m-4 5 2 2 2-2m2 2h10a2 2 0 0 1 0 4H9a2 2 0 0 1 0-4z",
        ["gauge"]="M4 18a9 9 0 1 1 16 0M7 17h10m-5-3 4-5M6 11l1 1m10 0 1-1M12 6v2",
        ["highFrames"]="M3 17h3V9H3zm7 0h3V6h-3zm7 0h3V3h-3zM2 21h20",
        ["hoverHeight"]="M3 7h10v13H3zm14 2v11m-2-9 2-2 2 2m-4 7 2 2 2-2M5 3l4 6-3-1-2 1z",
        ["hoverPane"]="M3 4h18M8 4v3q0 2 2 2h4q2 0 2-2V4M4 12h10v8H4zm13-1 4 8-3-1-2 2z",
        ["hoverWidth"]="M3 8h15v8H3zm0 11h15m-12-2-3 2 3 2m9-4 3 2-3 2m-1-17 5 7-3-1-2 2z",
        ["innerPadding"]="M3 3h18v18H3zM8 8h8v8H8zm-5 4h3m12 0h3m-9-9v3m0 12v3",
        ["layoutProfile"]="M5 3h9l5 5v13H5zm9 0v5h5m-12 5h8m-3-2 3 2-3 2m3 2H8m3-2-3 2 3 2",
        ["layoutTools"]="M3 3h5v5H3zm13 13h5v5h-5zM5 8v8m3 3h8m5-3V8m-5-3H8m2 7 2-2 2 2m-2-2v6",
        ["limitMotion"]="M3 10h4m-3 5h3m6-8h5a4 4 0 0 1 0 8h-5m-5 0h1M4 21 21 4",
        ["livePulse"]="M2 12h3l2-5 3 10 3-13 3 15 2-7h4",
        ["mainMonitor"]="M2 4h13v11H2zm15 4h5v9h-8m-8 2h6m-3-4v4m-4-9 2 2 4-5",
        ["paneHeight"]="M3 4h12v16H3zM3 7h12m4-3v16m-2-13 2-3 2 3m-4 10 2 3 2-3",
        ["paneWidth"]="M4 4h16v11H4zM4 7h16M4 19h16m-13-2-3 2 3 2m10-4 3 2-3 2",
        ["panelTabs"]="M3 5h18v14H3zM3 10h18M9 5v5m6-5v5m-8 4h3m3 0h4m-10 2h10",
        ["pointerResponse"]="M3 3l7 16 2-6 6-2L3 3zm11 13 5 5m-2-15 2-2m-1 5h4m-7-6V1",
        ["profilePower"]="M6 5V2m6 3V2m6 3V2M6 22v-3m6 3v-3m6 3v-3M4 6h16v12H4zM11 8l-2 5h4l-1 3 4-5h-4l1-3",
        ["resizeHandles"]="M4 8V4h4m8 0h4v4m0 8v4h-4m-8 0H4v-4m8-8v8m-4-4h8m-6-2 2-2 2 2m-4 4 2 2 2-2",
        ["screenSlide"]="M2 6h7v9H2zm13 0h7v9h-7m-7 4h8m-2-2 2 2-2 2M9 10h6m-2-2 2 2-2 2",
        ["secondScreen"]="M2 5h9v11H2zm11 1h9v10h-9m-9 4h5m6 0h5m-4-11q0-2 2-2t2 2q0 1-2 2-2 1-2 2h4",
        ["sectionGap"]="M5 3h11v5H5zm0 13h11v5H5zm14-8v8m-2-6 2-2 2 2m-4 4 2 2 2-2",
        ["selectScreen"]="M2 5h8v10H2zm10 1h10v10H12m-7 2h3m6 1h6m-6-8 2 2 4-4",
        ["sequence"]="M4 5h6m4 0h6M5 9v5q0 4 4 4h6q4 0 4-4V9M8 9h8v3a2 2 0 0 1-2 2h-4a2 2 0 0 1-2-2z",
        ["slideTime"]="M2 6h8v6H2zm12 0h8v6h-8m-4-3h4m2 9a4 4 0 1 1-8 0 4 4 0 1 1 8 0zm-4-2v2l1 1",
        ["smallTap"]="M4 5l6 14 2-6 6-2zm13-2v4",
        ["strongTap"]="M3 4l7 15 2-6 7-2zm13-1v3m4-1-2 2m2 2h3",
        ["topClearance"]="M3 4h18m-8 3 2-2 2 2m-2-2v7m-2-2 2 2 2-2M6 14h12a3 3 0 0 1 0 6H6a3 3 0 0 1 0-6z",
        ["twoScreens"]="M2 4h13v10H2zm8 10v3m-5 1h10m2-10h5v12h-9v-4m5 4v2m-3 0h6",
        ["vsync"]="M3 5h18v13H3zM7 12h2l2-4 2 6 2-3h2M9 21h6",
    };
    internal static string? RowGlyph(string id)=>Rows.TryGetValue(id,out var glyph)?Prefix+glyph:null;
    internal static string? GroupGlyph(string asset)=>Groups.TryGetValue(asset,out var glyph)?Prefix+glyph:null;
    internal static string? GlyphPath(string name)=>name.StartsWith(Prefix,StringComparison.Ordinal)&&Paths.TryGetValue(name[Prefix.Length..],out var path)?path:null;

    internal static void DrawChoice(DrawingContext dc,AppearanceOptions.Option option)
    {
        var glass=UI.Brush("#DA17242C");
        var line=new Pen(UI.Brush("#8298A5"),.75);
        Brush accent=SettingsTheme.NeutralAccent;
        dc.DrawRoundedRectangle(glass,line,new Rect(9,6,46,26),5,5);
        string value=option.ValueId;
        if(option.SettingId=="geometry-edge")
        {
            var corner=value switch
            {
                "Bottom"=>new Rect(24,27,16,4), "Left"=>new Rect(10,13,4,12), "Right"=>new Rect(50,13,4,12),
                "Floating"=>new Rect(24,17,16,4), _=>new Rect(24,7,16,4)
            };
            dc.DrawRoundedRectangle(accent,null,corner,1.5,1.5);
            return;
        }
        if(option.SettingId=="geometry-clock")
        {
            double x=value switch{"Left"=>14,"Right"=>36,"Center"=>25,_=>16};
            var clock=new FormattedText("12:30",System.Globalization.CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,new Typeface("Segoe UI"),8,accent,1);
            dc.DrawText(clock,new Point(x,13));
            if(value=="Auto")
            {
                var point=new SolidColorBrush(Color.FromArgb(120,205,222,228));
                dc.DrawEllipse(point,null,new Point(43,19),1.1,1.1);
                dc.DrawEllipse(point,null,new Point(48,19),1.1,1.1);
            }
            return;
        }
        string glyph=option.SettingId switch
        {
            "geometry-feedback"=>value switch{"Off"=>"disabledTap","Subtle"=>"smallTap",_=>"strongTap"},
            "geometry-performance"=>value switch{"Hemat"=>"eco","Maksimal"=>"highFrames",_=>"vsync"},
            "geometry-display"=>value switch{"Selected"=>"selectScreen","Follow"=>"followPointer",_=>"mainMonitor"},
            "geometry-monitor"=>option.Position<=0?"autoScreen":option.Position==1?"firstScreen":"secondScreen",
            _=>"autoScreen"
        };
        dc.PushTransform(new TranslateTransform(20,7));
        var outline=new Pen(accent,1.3){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        dc.DrawGeometry(null,outline,Geometry.Parse(Paths[glyph]));
        dc.Pop();
    }
}
