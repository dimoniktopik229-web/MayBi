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

        string profile = Path.Combine(directory, "run-history-profile");
        Directory.CreateDirectory(profile);
        var history = new RunDialogHistory(profile);
        check("MayBi Run round-trips local command history", history.Update(command) && new RunDialogHistory(profile).Commands.Contains(command));
        check("MayBi Run clears persisted history across reopen", history.Update(null) && new RunDialogHistory(profile).Commands.Count == 0);
    }
}
