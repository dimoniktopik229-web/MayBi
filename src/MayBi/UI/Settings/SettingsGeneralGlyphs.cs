using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

public sealed partial class SettingsWindow
{
    // The 24-unit outlines shown in the approved General mockup.
    private static readonly Dictionary<string,string> GeneralOutlines = new(StringComparer.Ordinal)
    {
        ["home"] = "M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z",
        ["sliders"] = "M4 6h7m4 0h5M4 12h3m4 0h9M4 18h11m4 0h1M11 4v4m-4 2v4m8 2v4",
        ["search"] = "M16 16l4 4M18 10.5a7.5 7.5 0 1 1-15 0 7.5 7.5 0 0 1 15 0",
        ["caret"] = "m9 5 7 7-7 7",
        ["eye"] = "M2 12q10-12 20 0-10 12-20 0Zm13 0a3 3 0 1 1-6 0 3 3 0 0 1 6 0",
        ["access"] = "M12 5a2 2 0 1 0 0-4 2 2 0 0 0 0 4ZM4 7l8 3 8-3m-8 3v4m0 0-5 7m5-7 5 7",
        ["language"] = "M2 4h13v10H8l-4 3v-3H2zm12 4h8v10h-2v3l-4-3h-4v-2M5 8h7m-5 3h3",
        ["type"] = "M3 19l5-14 5 14m-8-5h6m3 5 3.5-10 3.5 10m-6-3h5",
        ["contrast"] = "M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0ZM12 3v18m3-13 3 3m-3 1 3 3m-3 1 1.5 1.5",
        ["motion"] = "M2 8h11m-9 4h7m-5 4h2m-5 5 18-18M13 16h5a2 2 0 0 0 0-4h-1",
        ["behavior"] = "M5 5h14v11H5zM9 20h6m-3-4v4M9 11l2 2 4-4",
        ["startup"] = "M12 3v8m-4-4a7 7 0 1 0 8 0M3 21h18",
        ["guide"] = "M3 4h7l2 2 2-2h7v15h-7l-2 2-2-2H3Zm9 2v15m-6-12h3m6 0h3m-12 4h3m6 0h3",
        ["storage"] = "M3 5h7l2 3h9v12H3zM3 12h18m-6 4h3m-11 0h1",
        ["folder"] = "M3 6h7l2 3h9v10H3zm7 9h7m-3-3 3 3-3 3",
        ["logoff"] = "M3 3h9v18H3zm5 9h1m6 0h7m-3-3 3 3-3 3",
        ["uninstall"] = "M4 7h16m-14 0 1 14h10l1-14M9 7V4h6v3m-5 5v5m4-5v5",
        ["backup"] = "M5 3h11l3 3v6M5 3v9m0 0h14v9H5zm3 5h8m-6-12h4v4h-4",
        ["choose"] = "M4 5h16M4 12h10M4 19h7m6-7 2 2 3-4",
        ["resetOne"] = "M3 10a9 9 0 1 1 2 9M3 4v6h6m1 4h5m-3-2 3 2-3 2",
        ["resetAll"] = "M4 9a9 9 0 0 1 16 0m0-5v5h-5M4 15a9 9 0 0 0 16 0M4 20v-5h5",
        ["restore"] = "M20 9a8 8 0 1 0 0 6m-5-6h5V4M12 8v5l3 2",
        ["shield"] = "M12 3 20 6v6c0 5-4 8-8 10-4-2-8-5-8-10V6zM8 12l3 3 5-6",
        ["report"] = "M5 3h9l5 5v13H5zm9 0v5h5M8 12h8m-8 4h6",
        ["refresh"] = "M19 5a9 9 0 0 1-1 15m1-20v5h-5M5 19a9 9 0 0 1 1-15M5 24v-5h5",
        ["copy"] = "M8 7h12v14H8zm8-3H4v14",
        ["export"] = "M5 15v6h14v-6m-7 2V3m-5 5 5-5 5 5",
        ["recover"] = "M12 21 3 16V6l9-4 9 4v10zm0-14v5m0 4h.01",
        ["crash"] = "M5 3h9l5 5v13H5zm9 0v5h5M12 10l-2 4h4l-2 4",
        ["updates"] = "M4 8h16v13H4zm2-5h12m-9 9v5m6-5v5",
        ["replaceBuild"] = "M4 8h12m-5-5 5 5-5 5m9 3H8m5-5-5 5 5 5",
        ["version"] = "M4 4h16v12H4zm4 16h8m-4-4v4M7 7h4m-4 3h9",
        ["about"] = "M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20Zm0 9v6m0-10h.01",
        ["compatibility"] = "M3 5h8v8H3zm10 6h8v8h-8zm-8 6h4m6-12h4",
        ["extras"] = "M3 8l9-5 9 5-9 5zm0 4 9 5 9-5m-18 4 9 5 9-5",
        ["viewAll"] = "M4 5h16M4 12h16M4 19h16m-11-16v4m6 3v4m-7 3v4",
        ["bell"] = "M5 17h14l-2-4V8a5 5 0 0 0-10 0v5zm5 3h4",
        ["gauge"] = "M4 16a8 8 0 1 1 16 0H4Zm8-2 4-5",
        ["palette"] = "M3 12a9 9 0 0 1 18 0c0 1-2 2-4 2-2 0-2 2-1 3 1 2-1 4-4 4a9 9 0 0 1-9-9Zm4-2h.01M11 6h.01M16 8h.01",
        ["sun"] = "M12 7a5 5 0 1 0 0 10 5 5 0 0 0 0-10Zm0-4v2m0 14v2M3 12h2m14 0h2M6 6l1 1m10 10 1 1m0-12-1 1M7 17l-1 1",
        ["music"] = "M9 18V6l11-3v12M9 18c0 4-6 4-6 1 0-2 4-4 6-2m11-2c0 4-6 4-6 1 0-2 4-4 6-2",
        ["clock"] = "M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18Zm0 4v5l4 2",
        ["link"] = "M10 14l4-4m-5-2 3-3a4 4 0 0 1 6 6l-2 2m-1 3-3 3a4 4 0 0 1-6-6l2-2",
    };

    private static FrameworkElement GeneralGlyph(string name,double size,Brush ink)
    {
        if(!GeneralOutlines.TryGetValue(name,out var outline))return Icons.Create(name,size,ink);
        return SettingsOutline(outline,size,ink);
    }

    private static FrameworkElement SettingsOutline(string outline,double size,Brush ink)
    {
        var drawing = new Path
        {
            Data=Geometry.Parse(outline), Stroke=ink, StrokeThickness=1.65,
            StrokeStartLineCap=PenLineCap.Round, StrokeEndLineCap=PenLineCap.Round,
            StrokeLineJoin=PenLineJoin.Round, Stretch=Stretch.None,
            HorizontalAlignment=HorizontalAlignment.Left, VerticalAlignment=VerticalAlignment.Top
        };
        var viewport = new Grid { Width=24,Height=24,Children={drawing} };
        return new Viewbox
        {
            Width=size, Height=size, Child=viewport, IsHitTestVisible=false,
            VerticalAlignment=VerticalAlignment.Center, HorizontalAlignment=HorizontalAlignment.Center
        };
    }
}
