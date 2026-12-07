using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Forms = System.Windows.Forms;

namespace MayBi;

// The external driver supplies ordinary native input to this owned synthetic
// window. This fixture never injects keys, installs a keyboard hook or invokes
// library keyboard handlers. Opening uses the production coordinator route.
internal static class LibraryLiveInputDiagnostics
{
    internal static Window? InputWindow { get; private set; }

    internal static async Task Run(App app, OverlayWindow island, string directory, Action<string, bool> check)
    {
        if (!app.DiagnosticMode || !MayFinderCompositionDiagnostics.CanRunVisibleFixture(Environment.GetCommandLineArgs()))
            throw new InvalidOperationException("Library input requires --isolated-diagnostics and --allow-visible-composition-fixture.");
        Directory.CreateDirectory(directory);
        var settings = app.Settings;
        settings.MayDockEnabled = settings.MayDockLibraryEnabled = true;
        settings.MayStageEnabled = false;
        settings.MayDockVisibility = "Always"; settings.MayDockEdge = "Bottom";
        settings.MayDockLibraryInitialized = settings.MayDockLibraryPersonalInitialized = true;
        settings.MayDockLibraryMode = "All";
        settings.MayDockLibraryCatalog = Enumerable.Range(1, 125).Select(i => new Shortcut
        { Name = $"Тестовое приложение {i:000}", Target = $@"C:\Fixture\LibraryInput{i:000}.lnk" }).ToList();
        settings.MayDockLibraryApps = settings.MayDockLibraryCatalog.Take(65).ToList();
        settings.MayDockPins = [];
        settings.ReduceMotion = false; settings.EcoMode = false; settings.Performance = "Balanced";
        settings.AnimationMs = 240;
        settings.HideMaximized = settings.HideFullscreen = settings.AlwaysTucked = false;
        app.ChangeSettings(); Motion.Configure(settings);
        var screen = Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0];
        VisibilityCoordinator.For(app).DiagnosticPublish(new(1, Environment.TickCount64, IntPtr.Zero, IntPtr.Zero,
            IntPtr.Zero, Rect.Empty, Rect.Empty, screen.DeviceName, false, false));
        using var manager = new MayDockCoordinator(app, fixture: true);
        var results = new List<object>();
        string statePath = Path.Combine(directory, "library-live-input-state.json");
        MayDockLibraryWindow? library = null;
        try
        {
            if (island.UserHidden) island.ToggleVisibility();
            island.Show(); island.Collapse();
            for (int cycle = 1; cycle <= 3; cycle++)
            {
                manager.OpenLibrary();
                library = manager.Library ?? throw new InvalidOperationException("Synthetic input library did not open.");
                InputWindow = library;
                AutomationProperties.SetAutomationId(library, "LibraryLiveInputWindow");
                var search = Diagnostics.Descendants(library).OfType<TextBox>().Single(box => UI.Identity(box) == "Search applications");
                AutomationProperties.SetAutomationId(search, "LibraryLiveSearch");
                IntPtr handle = new WindowInteropHelper(library).Handle;
                var keys = new HashSet<Key>(); int textEvents = 0;
                KeyEventHandler key = (_, args) => keys.Add(args.Key);
                TextCompositionEventHandler text = (_, _) => textEvents++;
                library.AddHandler(Keyboard.PreviewKeyDownEvent, key, true);
                library.AddHandler(TextCompositionManager.PreviewTextInputEvent, text, true);
                try
                {
                    if (!await Step("search", "Щёлкните поле поиска и введите 125.",
                        () => search.Text == "125" && library.VisibleAppCount == 1 && textEvents > 0)) return;
                    StartVisualDiagnostics.Save(library, Path.Combine(directory, $"library-live-cycle-{cycle}-search.png"));
                    if (!await Step("page", "Ctrl+A, Backspace, затем PageDown.",
                        () => search.Text.Length == 0 && library.CurrentPage == 1 && keys.Contains(Key.PageDown))) return;
                    if (!await Step("tile-focus", "Нажмите стрелку вниз, чтобы перейти из поиска к плитке.",
                        () => !search.IsKeyboardFocusWithin && library.IsKeyboardFocusWithin && keys.Contains(Key.Down))) return;
                    if (!await Step("refocus", "Ctrl+F, затем введите 001.",
                        () => search.Text == "001" && library.VisibleAppCount == 1 && search.IsKeyboardFocusWithin && keys.Contains(Key.F) && textEvents > 0)) return;
                    if (!await Step("close", "Нажмите Esc. Библиотека закроется и откроется заново для следующего цикла.",
                        () => !library.IsVisible && manager.Library == null && !app.DesktopLibraryVisible && keys.Contains(Key.Escape), closing: true)) return;
                }
                finally
                {
                    library.RemoveHandler(Keyboard.PreviewKeyDownEvent, key);
                    library.RemoveHandler(TextCompositionManager.PreviewTextInputEvent, text);
                    InputWindow = null;
                }
                await Task.Delay(220);

                async Task<bool> Step(string phase, string instruction, Func<bool> ready, bool closing = false)
                {
                    keys.Clear(); textEvents = 0;
                    long started = Environment.TickCount64, deadline = started + 45000;
                    string previous = "";
                    while (Environment.TickCount64 < deadline)
                    {
                        bool foreground = Native.GetForegroundWindow() == handle;
                        bool pass = ready() && (closing || foreground && library.IsActive);
                        WriteState(pass ? "passed" : "waiting");
                        if (pass)
                        {
                            results.Add(new { Cycle = cycle, Phase = phase, Passed = true, ElapsedMs = Environment.TickCount64 - started, WpfKeys = keys.Select(value => value.ToString()).ToArray(), WpfTextEvents = textEvents });
                            check($"Library native input cycle {cycle}: {phase} changes the actual WPF state", true);
                            return true;
                        }
                        await Task.Delay(40);
                    }
                    WriteState("timed-out");
                    results.Add(new { Cycle = cycle, Phase = phase, Passed = false, ElapsedMs = Environment.TickCount64 - started, WpfKeys = keys.Select(value => value.ToString()).ToArray(), WpfTextEvents = textEvents });
                    check($"Library native input cycle {cycle}: {phase} changes the actual WPF state", false);
                    return false;

                    void WriteState(string status)
                    {
                        string value = JsonSerializer.Serialize(new
                        {
                            Cycle = cycle, Phase = phase, Status = status, Instruction = instruction,
                            Window = handle.ToInt64(), WindowAutomationId = "LibraryLiveInputWindow", SearchAutomationId = "LibraryLiveSearch",
                            Foreground = Native.GetForegroundWindow().ToInt64(), Active = library.IsActive, Visible = library.IsVisible,
                            QueryLength = search.Text.Length, Page = library.CurrentPage, VisibleApplications = library.VisibleAppCount,
                            SearchFocused = search.IsKeyboardFocusWithin, DesktopLibraryVisible = app.DesktopLibraryVisible,
                            WpfKeys = keys.Select(value => value.ToString()).ToArray(), WpfTextEvents = textEvents,
                            PhysicalMonitor = screen.DeviceName, PhysicalScale = Native.Scale(screen)
                        }, new JsonSerializerOptions { WriteIndented = true });
                        if (value == previous) return;
                        File.WriteAllText(statePath, value); previous = value;
                    }
                }
            }
            check("Library native input repeats opening search page navigation refocus and Esc across three fresh HWNDs", results.Count == 15 && !app.DesktopLibraryVisible);
            File.WriteAllText(statePath, JsonSerializer.Serialize(new { Status = "complete", Cycles = 3, Checks = results.Count }));
        }
        finally
        {
            InputWindow = null;
            if (library?.IsVisible == true) library.Close();
            File.WriteAllText(Path.Combine(directory, "library-live-input-results.json"), JsonSerializer.Serialize(new
            {
                Scope = "One actual physical display and synthetic catalogue. Production coordinator opens fresh WPF windows; external native input drives search, pages, focus and Esc. WPF key/text events and actual state are recorded. This fixture does not inject or independently certify the external input source.",
                Results = results
            }, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
}
