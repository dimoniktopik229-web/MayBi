using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class FirstRunTests
{
    internal static void Run(Action<string, Action> test)
    {
        static void Assert(bool ok, string reason) { if (!ok) throw new Exception(reason); }
        static SetupDesk Desk(string json) => SetupDesk.Read(JsonDocument.Parse(json).RootElement);
        static Settings Apply(string json, Settings? to = null, params Shortcut[] apps) { var s = to ?? new Settings(); s.Normalize(); Desk(json).Apply(s, apps); return s; }
        // What the page sends when nothing but "Next" was pressed.
        const string plain = """{"look":"wall","acc":"#FFA97B","fin":"caps","on":{"dock":true,"stage":false,"note":false,"corner":false},"ver":"mb","walign":"keep","place":"corner","corner":"br","side":null,"win":{"winkey":1,"vol":1,"notif":0,"run":0,"menu":0},"nlook":"glow","rlook":"classic","order":["music","chat","sun","focus","down","clip"],"life":{"music":1,"chat":1,"sun":1,"focus":0,"down":1,"clip":0},"edge":"bottom","wall":"mb","fx":null,"glow":false,"hc":{"tl":"TaskView","tr":"Library","bl":"None","br":"ShowDesktop","l":"None","r":"None"},"hat":0,"speed":0,"ai":"off"}""";

        test("The quick setup advises speed on a weak PC, balance on a laptop and beauty on a strong one", () =>
        {
            string[] card = ["NVIDIA GeForce RTX 4070"], chip = ["Intel(R) UHD Graphics 630"];
            Assert(SetupPc.Advice(16, 31.9, false, card, true) == 0, "A strong PC was not offered beauty.");
            Assert(SetupPc.Advice(16, 31.9, true, card, true) == 1 && SetupPc.Advice(16, 31.9, false, chip, true) == 1 && SetupPc.Advice(16, 7.9, false, card, true) == 1, "A battery, built-in graphics or 8 GB was not offered balance.");
            Assert(SetupPc.Advice(4, 31.9, false, card, true) == 2 && SetupPc.Advice(16, 3.8, false, card, true) == 2 && SetupPc.Advice(16, 31.9, false, card, false) == 2, "A weak PC was not offered speed.");
            Assert(SetupPc.Integrated("AMD Radeon(TM) Graphics") && !SetupPc.Integrated("AMD Radeon RX 7800 XT") && !SetupPc.Integrated("Intel(R) Arc(TM) A770 Graphics"), "Built-in graphics and a card were mixed up.");
            Assert(SetupPc.Describe(6, 15.9, ["Intel(R) UHD Graphics 630", "NVIDIA GeForce RTX 3060"]) == "6 ядер, 16 ГБ памяти, GeForce RTX 3060", "The PC is described as " + SetupPc.Describe(6, 15.9, ["Intel(R) UHD Graphics 630", "NVIDIA GeForce RTX 3060"]));
        });
        test("The quick setup turns its plain answers into settings and leaves the rest alone", () =>
        {
            var before = new Settings { UiLanguage = "ru", WindowsTaskbarHotkeyKey = "K" };
            var s = Apply(plain, before);
            Assert(s.MayDockEnabled && s.WindowsTaskbarHideEnabled && s.StartMenuEnabled && s.StartPlace == "Corner" && s.StartKind == "MayBi" && s.StartWindowsAlign == "Keep", "The dock or Start is not as chosen.");
            Assert(s.UiAccent == "#FFA97B" && s.LiquidGlass && s.MayFinderLayout == MayFinderLayout.Capsules && !s.HotCornersEnabled && !s.FloatingNoteEnabled && !s.MayStageEnabled, "The look or the desk is not as chosen.");
            Assert(Apply(plain.Replace("\"wall\"", "\"warm\"")) is { GlassPalette: "Paint", LiquidGlassTint: 65 } warm && GlassTransparency.Tone(System.Windows.Media.Color.FromRgb(23, 36, 43), warm) is { R: > 95 and < 108, G: > 66 and < 80, B: > 48 and < 62 }, "The warm panels are not in the colour of the question.");
            Assert(s.StartMenuWinKey && s.ReplaceSystemVolumeKeys && !s.NativeRunDialogEnabled && !s.DesktopContextMenuEnabled && !s.ExternalNotificationPopup, "Windows is not as chosen.");
            Assert(s.DesktopEffect == "None" && s.UiLanguage == "ru" && s.WindowsTaskbarHotkeyKey == "K", "Something the setup did not ask about was changed.");
            Assert(Apply(plain.Replace("\"dock\":true", "\"dock\":false")) is { MayDockEnabled: false, WindowsTaskbarHideEnabled: false, StartMenuEnabled: false }, "Without the dock the taskbar and its own Start must stay.");
        });
        test("Every finder, place of Start and hot corner of the quick setup has its setting", () =>
        {
            foreach (var (fin, layout) in new[] { ("line", MayFinderLayout.Line), ("wings", MayFinderLayout.Wings), ("plates", MayFinderLayout.Plates), ("caps", MayFinderLayout.Capsules) })
                Assert(Apply(plain.Replace("\"fin\":\"caps\"", $"\"fin\":\"{fin}\"")).MayFinderLayout == layout, "Another finder than " + fin);
            var hidden = Apply(plain.Replace("\"fin\":\"caps\"", "\"fin\":\"none\""));
            Assert(MayFinderSlotSettings.ActiveSource(hidden) == "Hidden" && !hidden.MayFinderRightCapsuleEnabled, "A finder is left without being asked for.");
            Assert(Apply(plain.Replace("\"place\":\"corner\"", "\"place\":\"dock\"")).StartPlace == "Dock", "Start is not in the dock.");
            var side = Apply(plain.Replace("\"place\":\"corner\"", "\"place\":\"side\"").Replace("\"side\":null", "\"side\":[0,0.3]"));
            Assert(side is { StartPlace: "Side", StartSide: "Left", StartSideAt: .3 } && StartDockLayout.AtSide(side) && !StartDockLayout.IconHidden(side), "Start is not at the left side.");
            var windows = Apply(plain.Replace("\"ver\":\"mb\",\"walign\":\"keep\"", "\"ver\":\"win\",\"walign\":\"left\""));
            Assert(windows is { StartKind: "Windows", StartWindowsAlign: "Left" }, "Windows Start was not chosen.");
            var hot = Apply(plain.Replace("\"corner\":false", "\"corner\":true").Replace("\"bl\":\"None\"", "\"bl\":\"Start\""));
            Assert(hot is { HotCornersEnabled: true, HotCornerTopLeft: "TaskView", HotCornerBottomLeft: "Start", StartMenuCorner: "BottomLeft" } && StartDockLayout.IconHidden(hot), "Start in a hot corner keeps its icon, or the corners are wrong.");
            Assert(Apply(plain.Replace("\"corner\":false", "\"corner\":true").Replace("TaskView", "Open|cmd.exe")).HotCornerTopLeft == "None", "The page could start a program.");
        });
        test("The quick setup moves taskbar programs only into an untouched dock", () =>
        {
            var apps = new[] { new Shortcut { Name = "Probe", Target = @"C:\Probe\probe.exe" } };
            Assert(Apply(plain, null, apps).MayDockPins.Single().Name == "Probe", "The programs did not move.");
            var fresh = Apply(plain, null, apps); var docked = Apply(plain.Replace("\"place\":\"corner\"", "\"place\":\"dock\""), null, apps);
            Assert(fresh is { MayDockIdleRail: true, MayDockIdleMonochrome: false } && fresh.MayDockHiddenUtilities.Contains(DockLayoutPolicy.Start) && !docked.MayDockHiddenUtilities.Contains(DockLayoutPolicy.Start), "The dock is not as drawn, or Start stands twice.");
            var own = new Settings { MayDockPins = [new Shortcut { Name = "Mine", Target = @"C:\Mine\mine.exe" }] };
            Assert(Apply(plain, own, apps).MayDockPins.Single().Name == "Mine", "The dock of the person was replaced.");
        });
        test("Giving Windows back turns off everything the quick setup can turn on", () =>
        {
            var s = Apply(plain.Replace("\"stage\":false,\"note\":false,\"corner\":false", "\"stage\":true,\"note\":true,\"corner\":true").Replace("\"ver\":\"mb\",\"walign\":\"keep\"", "\"ver\":\"win\",\"walign\":\"mid\"")
                .Replace("\"notif\":0,\"run\":0,\"menu\":0", "\"notif\":\"card\",\"run\":\"mb\",\"menu\":\"glass\"").Replace("\"fx\":null,\"glow\":false", "\"fx\":\"snow\",\"glow\":true"));
            Assert(s is { MayStageEnabled: true, FloatingNoteEnabled: true, NativeRunDialogEnabled: true, DesktopContextMenuEnabled: true, ExternalNotificationPopup: true, DesktopEffect: "Snow", FrameGlowEnabled: true }, "The full desk was not applied.");
            SetupDesk.Clear(s);
            Assert(s is { MayDockEnabled: false, MayStageEnabled: false, StartMenuEnabled: false, WindowsTaskbarHideEnabled: false, FloatingNoteEnabled: false, HotCornersEnabled: false, StartMenuWinKey: false, ReplaceSystemVolumeKeys: false,
                NativeRunDialogEnabled: false, DesktopContextMenuEnabled: false, ExternalNotifications: false, DesktopEffect: "None", FrameGlowEnabled: false, StartWindowsAlign: "Keep" }, "Something of MayBi stayed.");
        });
        test("The place of Windows Start returns to what the person had", () =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "maybi-align-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new Store(folder); int? windows = null; int writes = 0;
                void Sync(string wanted) => TaskbarAlign.Sync(store, wanted, () => windows, value => { windows = value; writes++; });
                Sync("Keep"); Assert(writes == 0, "Nothing was asked, but Windows was changed.");
                Sync("Left"); Sync("Left"); Assert(windows == 0 && writes == 1, "Left was not written once.");
                Sync("Middle"); Sync("Keep"); Assert(windows == null && writes == 3, "The own value of Windows did not return.");
                Sync("Left"); windows = 1; Sync("Left"); Sync("Keep"); Assert(windows == 1 && writes == 4, "A later choice in Windows was overwritten.");
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        });
    }
}
