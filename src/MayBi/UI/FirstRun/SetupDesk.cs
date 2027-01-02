using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace MayBi;

// What the person has chosen in the quick setup, in the words of its page, and the settings it stands for.
internal sealed class SetupDesk
{
    public string Look { get; set; } = "wall";
    public string Acc { get; set; } = "";
    public string Fin { get; set; } = "caps";
    public Dictionary<string, bool> On { get; set; } = [];
    public string Ver { get; set; } = "mb";
    public string Walign { get; set; } = "keep";
    public string Place { get; set; } = "corner";
    public string Corner { get; set; } = "br";
    // The edge (0 left, 1 right) and how far down it.
    public double[]? Side { get; set; }
    // A switch is 0 or 1, a choice is its name or 0.
    public Dictionary<string, JsonElement> Win { get; set; } = [];
    public string Nlook { get; set; } = "glow";
    public string Rlook { get; set; } = "classic";
    public string[] Order { get; set; } = [];
    public Dictionary<string, JsonElement> Life { get; set; } = [];
    public string Edge { get; set; } = "bottom";
    public string Wall { get; set; } = "mb";
    public string? Fx { get; set; }
    public bool Glow { get; set; }
    public Dictionary<string, string> Hc { get; set; } = [];
    public int Hat { get; set; }
    public int Speed { get; set; }
    public string Ai { get; set; } = "off";

    private static readonly JsonSerializerOptions Names = new() { PropertyNameCaseInsensitive = true };
    internal static SetupDesk Read(JsonElement desk) => desk.Deserialize<SetupDesk>(Names) ?? throw new JsonException("No desk.");

    private static readonly string[] Hats = ["NewYear", "Winter", "Sunglasses", "Party", "Witch", "Crown", "Flower", ""];
    // A drop of the "island" step and the pages of the island behind it. Messages and downloads are no pages: they come by themselves.
    private static readonly Dictionary<string, string[]> Pages = new() { ["music"] = ["media"], ["sun"] = ["weather"], ["focus"] = ["focus", "timer"], ["clip"] = ["clips"] };

    private bool Has(string module) => On.GetValueOrDefault(module);
    private static bool Yes(JsonElement value) => value.ValueKind == JsonValueKind.True || value.ValueKind == JsonValueKind.Number && value.GetDouble() != 0;
    private bool Switch(string id) => Win.TryGetValue(id, out var value) && Yes(value);
    private string Choice(string id) => Win.TryGetValue(id, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
    private bool Shows(string id) => Life.TryGetValue(id, out var value) && Yes(value);

    // Dock off means the taskbar of Windows stays, whatever was left chosen beside it.
    internal bool KeepsTaskbar => !Has("dock");

    // Only what the setup asked about is changed. The apps are the pins of the Windows taskbar.
    internal void Apply(Settings s, IReadOnlyList<Shortcut> apps)
    {
        ApplyLook(s);
        bool strip = Fin is "line" or "wings" or "plates";
        var modules = new DesktopSetupChoices(s);
        modules.Set("dock", Has("dock")); modules.Set("stage", Has("stage")); 
        // While the taskbar stays, Start of Windows stands on it. A second one comes only from a corner of the screen.
        modules.Set("start", Has("dock") || Has("corner") && Hc.ContainsValue("Start"));
        modules.Set("finder", strip || Fin == "caps"); modules.Set("finder-right", strip || Fin == "caps");
        modules.Stage(s);
        s.MayFinderLayout = Fin switch { "line" => MayFinderLayout.Line, "wings" => MayFinderLayout.Wings, "plates" => MayFinderLayout.Plates, _ => MayFinderLayout.Capsules };
        if (Fin == "line") MayFinderLayout.Edit(s).Transparency = 100;
        if (Has("dock"))
        {
            s.MayDockEdge = Edge switch { "left" => "Left", "right" => "Right", _ => "Bottom" };
            // As drawn in the setup: the glass and the colours stay when the pointer is away.
            s.MayDockIdleRail = true; s.MayDockIdleMonochrome = false; s.MayDockIdleOpacity = 100;
            // The programs move over from the taskbar, unless the dock was already arranged by hand. A new dock begins with them alone.
            bool untouched = Untouched(s.MayDockPins);
            if (untouched) s.MayDockHiddenUtilities = s.MayDockHiddenUtilities.Union(["utility:library", "utility:add", "utility:recycle", "utility:settings"], StringComparer.OrdinalIgnoreCase).ToList();
            // Start stands in one place only.
            s.MayDockHiddenUtilities.RemoveAll(id => id.Equals(DockLayoutPolicy.Start, StringComparison.OrdinalIgnoreCase));
            if (Place != "dock") s.MayDockHiddenUtilities.Add(DockLayoutPolicy.Start);
            if (apps.Count > 0 && untouched) s.MayDockPins = apps.Where(DockPinPolicy.Valid).Select(app => new Shortcut { Name = app.Name, Target = app.Target, AppId = app.AppId }).ToList();
        }
        s.WindowsTaskbarHideEnabled = !KeepsTaskbar;
        s.FloatingNoteEnabled = Has("note");

        ApplyStart(s, strip);

        s.StartMenuWinKey = Switch("winkey"); s.ReplaceSystemVolumeKeys = Switch("vol");
        string notice = Choice("notif"), run = Choice("run"), menu = Choice("menu");
        s.ExternalNotifications = notice.Length > 0 || Shows("chat");
        s.ExternalNotificationPopup = notice.Length > 0;
        s.NoticePlaces.Remove("message"); if (notice == "card") s.NoticePlaces["message"] = NoticeLook.Card;
        if (notice.Length > 0) s.NoticeLook = Nlook switch { "calm" => NoticeLook.Calm, "line" => NoticeLook.Line, _ => NoticeLook.Glow };
        s.NativeRunDialogEnabled = run.Length > 0;
        if (run.Length > 0) s.RunDialogKind = run == "mb" ? "MayBi" : "Windows";
        if (run == "mod") s.NativeRunDialogLayout = Rlook;
        s.DesktopContextMenuEnabled = menu.Length > 0;
        if (menu.Length > 0) s.ContextMenuStyle = menu == "glass" ? "Glass" : "Classic";

        ApplyIsland(s);

        s.DesktopEffect = Fx switch { "snow" => "Snow", "rain" => "Rain", "flower" => "Sakura", "leaf" => "Leaves", "fire" => "Fireflies", _ => "None" };
        s.FrameGlowEnabled = Glow;
        // Wallpaper Engine shows the wallpaper itself; MayBi then keeps its own engine off.
        if (Wall == "we") s.WallpaperEnabled = false;
        SettingsWindow.Mix(s, Math.Clamp(Speed, 0, 2));
        string hat = Hats[Math.Clamp(Hat, 0, Hats.Length - 1)];
        s.PetSparkAccessories = hat.Length > 0;
        if (hat.Length > 0) { s.PetSparkAccessoryMode = "Manual"; s.PetSparkAccessory = hat; }
        foreach (var widget in s.Widgets.Where(widget => widget.Id == "voice")) widget.Enabled = Ai != "off";
        s.Normalize();
    }

    // While the setup is open every panel stays in sight, even where a window lies under it; afterwards the person's own rule counts again.
    internal static void KeepInSight(Settings s)
    {
        s.MayDockVisibility = s.MayStageVisibility = "Always";
        s.MayFinderLeftCapsuleAutoHide = s.MayFinderControlsAutoHide = s.StartMenuAutoHide = s.HideMaximized = false;
        if (MayFinderLayout.Strip(s)) MayFinderLayout.Edit(s).Hide = false;
    }

    // "Give Windows back": no panel, no key, no window of Windows stays changed. The island has no switch and remains.
    internal static void Clear(Settings s)
    {
        var modules = new DesktopSetupChoices(s);
        foreach (string id in new[] { "dock", "stage", "start", "finder", "finder-right" }) modules.Set(id, false);
        modules.Stage(s);
        s.WindowsTaskbarHideEnabled = s.FloatingNoteEnabled = s.HotCornersEnabled = s.StartMenuWinKey = s.ReplaceSystemVolumeKeys = s.ExternalNotifications =
            s.NativeRunDialogEnabled = s.DesktopContextMenuEnabled = s.FrameGlowEnabled = false;
        s.StartWindowsAlign = "Keep"; s.DesktopEffect = "None";
        s.Normalize();
    }

    private void ApplyLook(Settings s)
    {
        string name = Look switch { "warm" => "Soft warm glass", "graph" => "Graphite", "black" => "Pure black", "white" => "Pure white", _ => "Wallpaper glass" };
        var pack = AppearancePackPolicy.BuiltIn.First(item => item.Caption == name).Pack;
        AppearancePackPolicy.Apply(s, pack);
        if (Look == "win") { s.MayFinderStyle = "System"; s.PreviousAppearance = null; }
        // The glass looks were drawn as glass that bends the wallpaper, and MayBi has that glass.
        // How much of the theme's own colour lies over it follows the drawn glass too.
        if (Look is "wall" or "warm" or "graph") s.LiquidGlass = true;
        if (Look is "warm" or "graph")
        {
            // Every panel in the very colour of the question (LOOKS in the page), and as dense.
            (s.GlassPalette, s.GlassTintStrength, s.GlassOpacity) = ("Paint", 1, .98);
            (s.GlassTintColor, s.LiquidGlassTint) = Look == "warm" ? ("#7A523A", 65) : ("#2F323A", 88);
        }
        // One colour for everything; each part may get its own later.
        s.SurfaceAccents = []; s.Accent = "#FFFFFF";
        if (Settings.ValidColor(Acc)) s.UiAccent = Acc;
    }

    private void ApplyStart(Settings s, bool strip)
    {
        bool windows = Ver == "win";
        if (windows) s.StartMenuIconStyle = "WindowsBlue";
        else if (s.StartKind == "Windows") s.StartMenuIconStyle = "Concept10";
        s.StartKind = windows ? "Windows" : "MayBi";
        s.StartWindowsAlign = !windows ? "Keep" : Walign switch { "left" => "Left", "mid" => "Middle", _ => "Keep" };
        s.StartPlace = Place switch { "dock" when Has("dock") => "Dock", "finder" when strip => "Finder", "side" => "Side", _ => "Corner" };
        s.StartMenuCorner = Corner switch { "tl" when !strip => "TopLeft", "tr" when !strip => "TopRight", "bl" or "tl" => "BottomLeft", _ => "BottomRight" };
        if (Side is [var edge, var down]) { s.StartSide = edge < .5 ? "Left" : "Right"; s.StartSideAt = down; }
        s.HotCornersEnabled = Has("corner");
        if (!Has("corner")) return;
        string At(string place) => Hc.GetValueOrDefault(place) is { } action && HotCornerPolicy.Actions.Any(known => known.Id == action) ? action : "None";
        s.HotCornerTopLeft = At("tl"); s.HotCornerTopRight = At("tr"); s.HotCornerBottomLeft = At("bl"); s.HotCornerBottomRight = At("br");
        s.HotCornerLeft = At("l"); s.HotCornerRight = At("r"); s.HotCornersPerMonitor = false;
        // Start in a hot corner opens right there, and its icon leaves the screen.
        switch (Hc.FirstOrDefault(item => item.Value == "Start").Key)
        {
            case "l": s.StartPlace = "Side"; s.StartSide = "Left"; s.StartSideAt = .5; break;
            case "r": s.StartPlace = "Side"; s.StartSide = "Right"; s.StartSideAt = .5; break;
            case "tl": s.StartPlace = "Corner"; s.StartMenuCorner = "TopLeft"; break;
            case "tr": s.StartPlace = "Corner"; s.StartMenuCorner = "TopRight"; break;
            case "bl": s.StartPlace = "Corner"; s.StartMenuCorner = "BottomLeft"; break;
            case "br": s.StartPlace = "Corner"; s.StartMenuCorner = "BottomRight"; break;
        }
    }

    private void ApplyIsland(Settings s)
    {
        string[] pages = Order.Where(id => Pages.ContainsKey(id) && Shows(id)).SelectMany(id => Pages[id]).ToArray();
        string[] asked = Pages.Values.SelectMany(ids => ids).ToArray();
        foreach (var widget in s.Widgets.Where(widget => asked.Contains(widget.Id))) widget.Enabled = pages.Contains(widget.Id);
        s.Widgets = InOrder(s.Widgets, pages); s.HoverViews = InOrder(s.HoverViews, pages);
        foreach (var view in s.HoverViews) view.Enabled = pages.Contains(view.Id);
        // With nothing chosen the island has nothing of its own to open.
        s.HoverFollowsWidgets = pages.Length == 0;
        s.NotifyDownloads = s.ProgressBrowser = s.ProgressSteam = Shows("down");
    }

    private static List<WidgetSetting> InOrder(List<WidgetSetting> all, string[] first)
        => all.OrderBy(item => Array.IndexOf(first, item.Id) is var at && at < 0 ? int.MaxValue : at).ToList();

    private static bool Untouched(List<Shortcut> pins)
        => pins.Select(DockPinPolicy.Identity).SequenceEqual(DockPinPolicy.Defaults().Select(DockPinPolicy.Identity), StringComparer.OrdinalIgnoreCase);
}
