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

        // The colour of the wallpaper is read in the first moments after the start, and a new colour is a new look for the kept window.
        await Task.Delay(2000);
        var window = Open();
        check("MayBi Run reuses the open window", ReferenceEquals(window, Open()));
        await Task.Delay(180);
        T Find<T>(string id) where T : FrameworkElement => Diagnostics.Descendants(window).OfType<T>().Single(element => UI.Identity(element) == id);
        void Click(string id) => Find<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var input = Find<TextBox>("run-dialog-command");
        check("MayBi Run opens with the last command selected", window.IsVisible && input.Text == "notepad.exe \"Sample notes.txt\"" && input.SelectedText == input.Text && Find<Button>("run-dialog-run").IsEnabled);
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
        string[] Texts() => suggestions.Items.OfType<ListBoxItem>().Select(item => ((RunSuggestion)item.Tag).Text).ToArray();
        check("MayBi Run displays both recent and Windows command suggestions", suggestions.IsVisible &&
            Texts().SequenceEqual(["notepad.exe \"Sample notes.txt\"", "notepad.exe"]));
        StartVisualDiagnostics.Save(window, Path.Combine(directory, "run-suggestions.png"), 1);

        Click("run-dialog-history");
        check("MayBi Run reveals seeded command history", suggestions.IsVisible && suggestions.Items.Count == 3 && Find<Button>("run-dialog-clear-history").IsVisible);
        StartVisualDiagnostics.Save(window, Path.Combine(directory, "run-history.png"), 1);

        const string command = "demo-tool.exe \"Sample notes.txt\"";
        input.Text = command;
        Click("run-dialog-run");
        check("MayBi Run closes after the synthetic command succeeds", !window.IsVisible);
        var place = window.PointToScreen(new());
        var kept = window;
        window = Open();
        await Task.Delay(120);
        input = Find<TextBox>("run-dialog-command");
        check("MayBi Run comes back without building the window again", ReferenceEquals(window, kept) && window.IsVisible && window.Opacity == 1);
        check("MayBi Run comes back as a fresh window", input.Text == command && input.SelectedText == command && !input.IsReadOnly && !input.CanUndo &&
            !Find<ListBox>("run-dialog-suggestions").IsVisible && !Find<TextBlock>("run-dialog-status").IsVisible);
        check("MayBi Run comes back in the middle of the display", Math.Abs(window.PointToScreen(new()).X - place.X) <= 1);
        input.Text = "left from the last time";
        window.Leave();
        app.ChangeSettings();
        window = Open();
        await Task.Delay(120);
        input = Find<TextBox>("run-dialog-command");
        check("MayBi Run is built again after a change of settings", !ReferenceEquals(window, kept) && window.IsVisible && input.Text == command);
        Click("run-dialog-history");
        suggestions = Find<ListBox>("run-dialog-suggestions");
        check("MayBi Run saves the simulated command at the top of history", Texts()[0] == command);
        Click("run-dialog-clear-history");
        check("MayBi Run clears the seeded and simulated history", !suggestions.IsVisible && !Find<Button>("run-dialog-history").IsEnabled);
        window.Close();

        string language = app.Settings.UiLanguage, style = app.Settings.MayFinderStyle;
        app.Settings.UiLanguage = "ru"; app.Settings.MayFinderStyle = "Glass"; Localization.Configure(app.Settings); app.ChangeSettings();
        var wall = new System.Windows.Media.ImageBrush(AssistantLookDiagnostics.Lake(1920, 1080)) { Stretch = System.Windows.Media.Stretch.UniformToFill };
        // The approved picture: the same letters typed, a program, another program and a folder opened yesterday.
        var sample = new RunDialogHistory(null);
        sample.Update(@"D:\Notes", DateTime.Now.AddDays(-1));
        window = new RunDialogWindow(sample, (_, _) => Task.FromResult<string?>(null), live: false,
            new(new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["notepad++.exe"] = "Notepad++" }, new System.Collections.Generic.HashSet<string>()));
        window.Show();
        await Task.Delay(120);
        Find<TextBox>("run-dialog-command").Text = "note";
        Find<TextBox>("run-dialog-command").CaretIndex = 4;
        suggestions = Find<ListBox>("run-dialog-suggestions");
        check("MayBi Run marks the first match while the letters are not a command", Texts().SequenceEqual(["notepad.exe", "notepad++.exe", @"D:\Notes"]) && suggestions.SelectedIndex == 0);
        await Task.Delay(60);
        StartVisualDiagnostics.Save(window, Path.Combine(directory, "run-mockup.png"), 2, wall);
        Find<TextBox>("run-dialog-command").Text = "notepad";
        check("MayBi Run leaves a complete command alone", suggestions.SelectedIndex == -1);
        window.Close();

        window = new RunDialogWindow(new RunDialogHistory(null), (_, _) => Task.FromResult<string?>("Windows could not open that command."), live: false);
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

        await QuickLookPictures(directory, wall, check);
        app.Settings.UiLanguage = language; app.Settings.MayFinderStyle = style; Localization.Configure(app.Settings); app.ChangeSettings();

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

    // The approved picture: five landscapes, the second one shown; then a text and a file without a preview.
    private static async Task QuickLookPictures(string directory, System.Windows.Media.Brush wall, Action<string, bool> check)
    {
        string folder = Path.Combine(directory, "quick-look-files");
        Directory.CreateDirectory(folder);
        string[] names = ["Горы.png", "Фото с озера.png", "Лодки.png", "Берег.png", "Закат.png"];
        for (int i = 0; i < names.Length; i++)
        {
            var bitmap = (System.Windows.Media.Imaging.BitmapSource)SampleWindows.Photo(new[] { 0, 9, 1, 3, 6 }[i], 1920, 1080);
            var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using var stream = File.Create(Path.Combine(folder, names[i]));
            png.Save(stream);
        }
        string note = Path.Combine(folder, "Заметки.txt");
        File.WriteAllText(note, string.Join("\n", Enumerable.Range(1, 30).Select(i => i + ". Проверить строку в быстром просмотре")));
        var paths = names.Select(name => Path.Combine(folder, name)).ToArray();
        void Press(QuickLookWindow target, System.Windows.Input.Key key) => target.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
            PresentationSource.FromVisual(target)!, Environment.TickCount, key) { RoutedEvent = UIElement.PreviewKeyDownEvent });

        var window = new QuickLookWindow(paths.Append(note).Select(QuickLook.File).ToArray(), 1, live: false);
        window.Present();
        await Task.Delay(1500);
        StartVisualDiagnostics.Save(window, Path.Combine(directory, "look-mockup.png"), 2, wall);
        var text = Diagnostics.Descendants(window).OfType<TextBlock>().Select(block => block.Text).ToArray();
        check("Quick look names the file and its place in the row", text.Contains(names[1]) && text.Any(line => line.StartsWith(QuickLookWindow.Position(1, 6, ""), StringComparison.Ordinal) && line.EndsWith("1920 × 1080", StringComparison.Ordinal)));
        Press(window, System.Windows.Input.Key.Right);
        check("Quick look leafs with the arrows", window.Index == 2);
        Press(window, System.Windows.Input.Key.End);
        await Task.Delay(700);
        check("Quick look shows the text of a file", window.Index == 5 && Diagnostics.Descendants(window).OfType<TextBlock>().Any(block => block.IsVisible && block.Text.StartsWith("1. ", StringComparison.Ordinal)));
        StartVisualDiagnostics.Save(window, Path.Combine(directory, "look-text.png"), 2, wall);
        Press(window, System.Windows.Input.Key.Right);
        check("Quick look stops at the last file", window.Index == 5);
        Press(window, System.Windows.Input.Key.Space);
        check("Space closes the quick look", !window.IsVisible);
    }
}
