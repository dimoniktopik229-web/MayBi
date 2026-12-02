using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

public sealed partial class SettingsWindow
{
    // Outlines from the approved Notifications and Performance mockups.
    private static readonly Dictionary<string,string> IllustratedOutlines = new(StringComparer.Ordinal)
    {
        ["home"] = "M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z",
        ["sliders"] = "M4 6h7m4 0h5M4 12h3m4 0h9M4 18h11m4 0h1M11 4v4m-4 2v4m8 2v4",
        ["search"] = "M16 16l4 4M18 10.5a7.5 7.5 0 1 1-15 0 7.5 7.5 0 0 1 15 0",
        ["caret"] = "m9 5 7 7-7 7",
        ["eye"] = "M2 12q10-12 20 0-10 12-20 0Zm13 0a3 3 0 1 1-6 0 3 3 0 0 1 6 0",
        ["bell"] = "M5 17h14l-2-4V8a5 5 0 0 0-10 0v5zm5 3h4",
        ["laptop"] = "M4 18h16M6 18V5h12v13m-9-6 2 2 4-5",
        ["package"] = "M3 6 12 2l9 4v12l-9 4-9-4zm0 0 9 5 9-5m-9 5v11m-5-18 9 5",
        ["route"] = "M3 12h6m0 0 5-6h6m-11 6 5 6h6m-3-15 3 3-3 3m0 6 3 3-3 3",
        ["timer"] = "M10 2h4m-2 0v3m7 1-2 2M20 13a8 8 0 1 1-16 0 8 8 0 1 1 16 0Zm-8-4v4l3 2",
        ["focus"] = "M2 8V3h5m10 0h5v5m0 8v5h-5M7 21H2v-5m6-4 3 3 5-6",
        ["download"] = "M12 3v12m-4-4 4 4 4-4M4 16v5h16v-5",
        ["update"] = "M5 9a8 8 0 0 1 14-2v3m-5 0h5V5M19 15a8 8 0 0 1-14 2v-3m0 5v-5h5",
        ["caution"] = "M11 3a1 1 0 0 1 2 0l8 15a1 1 0 0 1-1 2H4a1 1 0 0 1-1-2Zm1 5v5m0 3h.01",
        ["send"] = "M3 10 21 3l-6 18-4-8-8-3Zm8 3 10-10",
        ["inbox"] = "M20 4H4l-2 11v5h20v-5zM2 15h6l2 2h4l2-2h6",
        ["motion"] = "M3 9h6m-4 4h3m-1 4h2m3-10h6a3 3 0 0 1 0 6h-6a3 3 0 0 1 0-6",
        ["time"] = "M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0Zm-9-5v5h4",
        ["sample"] = "M2 8h20v8H2zm4 4h5m5 0h2",
        ["moon"] = "M19 14a8 8 0 0 1-9-9 8 8 0 1 0 9 9ZM17 3v4m-2-2h4",
        ["sunrise"] = "M3 18h18M6 15a6 6 0 0 1 12 0m-6-6V4m-3 3 3-3 3 3",
        ["sunset"] = "M2 19h20M7 16a5 5 0 0 1 10 0m-5-6V4m-3 3 3 3 3-3",
        ["pause"] = "M8 6h3v12H8zM15 6h3v12h-3zM4 3h16",
        ["play"] = "M8 4v16l11-8z",
        ["sound"] = "M4 10h4l5-5v14l-5-5H4zm12-1a4 4 0 0 1 0 6m2-8a7 7 0 0 1 0 10",
        ["volume"] = "M3 12h18m-6 0a3 3 0 1 1-6 0 3 3 0 0 1 6 0Zm-9-6h6m1 12h5",
        ["fileAudio"] = "M5 3h9l5 5v13H5zm9 0v5h5M8 15h1l1-3 2 5 1-3h2",
        ["file"] = "M5 3h10l4 4v14H5zm10 0v4h4M8 12h8m-8 4h6",
        ["tone"] = "M3 14h3l2-5 2 8 3-12 2 9 2-3h4",
        ["apps"] = "M3 5h13v9H9l-4 4v-4H3zm14 3h4v10h-3v3l-4-3h-2",
        ["island"] = "M3 4h18v16H3zM8 4v3a2 2 0 0 0 2 2h4a2 2 0 0 0 2-2V4",
        ["mask"] = "M2 12q10-12 20 0-10 12-20 0Zm3 7L19 5",
        ["moonBell"] = "M19 15a7 7 0 0 1-7-8 7 7 0 1 0 7 8zm0-11v6m-3-3h6",
        ["merge"] = "M3 5h6l5 7h7M3 19h6l5-7m4-3 3 3-3 3",
        ["unlock"] = "M6 10h12v11H6zM9 10V7a4 4 0 0 1 8 0m-5 7v3",
        ["rule"] = "M3 5h18l-7 8v6l-4 2v-8zm5 3h8",
        ["folder"] = "M3 6h7l2 3h9v10H3z",
        ["watch"] = "M3 7h7l2 3h9v10H3zm9 11v-5m-2 2 2-2 2 2",
        ["windows"] = "M3 4l8-1v8H3zm10-1 8-1v9h-8zM3 13h8v8L3 20zm10 0h8v9l-8-1z",
        ["stock"] = "M3 7h7l2 3h9v10H3zm5 8h8m-3-3 3 3-3 3",
        ["reset"] = "M3 10a9 9 0 1 1 2 9M3 4v6h6m2 2 2 2 4-4",
        ["effects"] = "M3 7h9v12H3zm9-3h9v12h-9M7 10v6m10-9v6",
        ["eco"] = "M4 19C2 9 12 5 20 4c0 8-4 15-13 15m-3 2 9-9",
        ["chip"] = "M6 6h12v12H6zm4 4h4v4h-4zM9 2v4m6-4v4M9 18v4m6-4v4M2 9h4m-4 6h4m12-6h4m-4 6h4",
        ["render"] = "M3 4h18v12H3zm5 16h8m-4-4v4M7 12l4-4m2 4 4-4",
        ["colors"] = "M3 12a9 9 0 1 1 18 0q0 3-4 3t-2 3q1 3-3 3a9 9 0 0 1-9-9Zm5-2h.01M12 7h.01M17 9h.01",
        ["sun"] = "M12 7a5 5 0 1 0 .01 0ZM12 2v2m0 16v2M2 12h2m16 0h2M5 5l2 2m10 10 2 2m0-14-2 2M7 17l-2 2",
        ["link"] = "M10 14l4-4m-5-2 3-3a4 4 0 0 1 6 6l-2 2m-1 3-3 3a4 4 0 0 1-6-6l2-2",
        ["layers"] = "M3 8l9-5 9 5-9 5zm0 4 9 5 9-5m-18 4 9 5 9-5",
    };

    private static FrameworkElement IllustratedGlyph(string name,double size,Brush ink) =>
        IllustratedOutlines.TryGetValue(name,out var outline)?SettingsOutline(outline,size,ink):GeneralGlyph(name,size,ink);
}
