using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace MayBi;

internal static class RunDialogDiagnostics
{
    internal static async Task Run(App app, string directory, Action<string, bool> check)
    {
        string[] arguments = Environment.GetCommandLineArgs();
        if (!app.DiagnosticMode || !arguments.Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("MayBi Run fixture requires isolated diagnostics.");

        RunDialogWindow Open()
        {
            app.OpenRunDialog();
            return app.Windows.OfType<RunDialogWindow>().Single();
        }

        var window = Open();
        check("MayBi Run reuses the open window", ReferenceEquals(window, Open()));
        await Task.Delay(180);
        T Find<T>(string id) where T : FrameworkElement => Diagnostics.Descendants(window).OfType<T>().Single(element => UI.Identity(element) == id);
        void Click(string id) => Find<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var input = Find<TextBox>("run-dialog-command");
        check("MayBi Run opens with a fresh command field", window.IsVisible && input.Text.Length == 0 && !Find<Button>("run-dialog-run").IsEnabled);
        check("MayBi Run fixture suppresses the system file picker", !Find<Button>("run-dialog-browse").IsEnabled);
        StartVisualDiagnostics.Save(window, Path.Combine(directory, "run-idle.png"), 1);

        if (arguments.Contains("--run-dialog-uia"))
        {
            File.WriteAllText(Path.Combine(directory, "run-dialog-hwnd.txt"), new WindowInteropHelper(window).Handle.ToInt64().ToString());
            var wait = Stopwatch.StartNew();
            string stopFile = Path.Combine(directory, "run-dialog-finish.txt");
            while (!File.Exists(stopFile) && wait.Elapsed < TimeSpan.FromSeconds(45)) await Task.Delay(100);
            check("MayBi Run UI Automation fixture received its completion signal", File.Exists(stopFile));
            if (window.IsVisible) window.Close();
            return;
        }

        input.Text = "not";
        var suggestions = Find<ListBox>("run-dialog-suggestions");
        check("MayBi Run displays both recent and Windows command suggestions", suggestions.IsVisible &&
            suggestions.Items.Cast<string>().SequenceEqual(["notepad.exe \"Sample notes.txt\"", "notepad.exe"]));
        StartVisualDiagnostics.Save(window, Path.Combine(directory, "run-suggestions.png"), 1);

        Click("run-dialog-history");
        check("MayBi Run reveals seeded command history", suggestions.IsVisible && suggestions.Items.Count == 3 && Find<Button>("run-dialog-clear-history").IsVisible);
        StartVisualDiagnostics.Save(window, Path.Combine(directory, "run-history.png"), 1);

        const string command = "demo-tool.exe \"Sample notes.txt\"";
        input.Text = command;
        Click("run-dialog-run");
        check("MayBi Run closes after the synthetic command succeeds", !window.IsVisible);
        window = Open();
        await Task.Delay(120);
        Click("run-dialog-history");
        suggestions = Find<ListBox>("run-dialog-suggestions");
        check("MayBi Run saves the simulated command at the top of history", Equals(suggestions.Items[0], command));
        Click("run-dialog-clear-history");
        check("MayBi Run clears the seeded and simulated history", !suggestions.IsVisible && !Find<Button>("run-dialog-history").IsEnabled);
        window.Close();

        window = new RunDialogWindow(new RunDialogHistory(null), _ => Task.FromResult<string?>("Windows could not open that command."), allowBrowse: false);
        window.Show();
        await Task.Delay(120);
        input = Find<TextBox>("run-dialog-command");
        input.Text = "missing-demo-tool.exe";
        Click("run-dialog-run");
        check("MayBi Run leaves a failed command editable with guidance", window.IsVisible && !input.IsReadOnly &&
            input.Text == "missing-demo-tool.exe" && Find<TextBlock>("run-dialog-status").IsVisible);
        StartVisualDiagnostics.Save(window, Path.Combine(directory, "run-error.png"), 1);
        window.Close();

        await TrayMenuPictures(app, directory, check);

        string profile = Path.Combine(directory, "run-history-profile");
        Directory.CreateDirectory(profile);
        var history = new RunDialogHistory(profile);
        check("MayBi Run round-trips local command history", history.Update(command) && new RunDialogHistory(profile).Commands.Contains(command));
        check("MayBi Run clears persisted history across reopen", history.Update(null) && new RunDialogHistory(profile).Commands.Count == 0);
    }

    // The approved picture: forced hiding is on and the island's submenu is open.
    private static async Task TrayMenuPictures(App app, string directory, Action<string, bool> check)
    {
        var backdrop = new System.Windows.Media.LinearGradientBrush(System.Windows.Media.Color.FromRgb(0x5B, 0x6E, 0x8C), System.Windows.Media.Color.FromRgb(0xC9, 0x8E, 0x6A), 45);
        string before = app.Settings.ForcedHideMode, style = app.Settings.MayFinderStyle;
        foreach (string look in new[] { "Glass", "Dark", "Light" })
        {
            app.Settings.MayFinderStyle = look; app.Settings.ForcedHideMode = "Fullscreen"; app.ChangeSettings();
            await Task.Delay(300);
            var menu = app.BuildTrayMenu();
            var stand = new Window { Width = 20, Height = 20, Left = 420, Top = 20, WindowStyle = WindowStyle.None, ShowInTaskbar = false, Content = new Border(), Background = backdrop };
            stand.Show();
            menu.PlacementTarget = (UIElement)stand.Content; menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; menu.IsOpen = true;
            await Task.Delay(450);
            var group = menu.Items.OfType<MenuItem>().First(item => item.HasItems);
            group.IsSubmenuOpen = true;
            await Task.Delay(450);
            string prefix = Path.Combine(directory, "tray-menu-" + look.ToLowerInvariant());
            var rows = Diagnostics.Descendants(menu).OfType<ScrollViewer>().First();
            check($"Tray menu {look}: Quit is visible without scrolling ({rows.ViewportHeight:0.#} of {rows.ExtentHeight:0.#})", rows.ScrollableHeight == 0 && rows.ViewportHeight > 0);
            StartVisualDiagnostics.Save(menu, prefix + ".png", 2, backdrop: backdrop);
            if (look == "Glass")
            {
                if (group.Template.FindName("SubmenuSurface", group) is FrameworkElement submenu) StartVisualDiagnostics.Save(submenu, prefix + "-island.png", 2, backdrop: backdrop);
                void Press(string text)
                {
                    var tile = Diagnostics.Descendants(menu).OfType<Border>().First(item => UI.Identity(item) == Localization.Text(text));
                    tile.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
                }
                Press("Forced hiding");
                check("The tray menu turns forced hiding off", app.Settings.ForcedHideMode == "Off" && menu.IsOpen);
                Press("Forced hiding");
                check("The tray menu brings back the same kind of forced hiding", app.Settings.ForcedHideMode == "Fullscreen");
            }
            menu.IsOpen = false; stand.Close();
        }
        app.Settings.MayFinderStyle = style; app.Settings.ForcedHideMode = before; app.ChangeSettings();
    }
}
