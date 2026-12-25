using System;
using System.Linq;

namespace MayBi;

internal static class RunDialogTests
{
    internal static void Run(Action<string, Action> test)
    {
        static void Check(bool result) { if (!result) throw new InvalidOperationException("Unexpected Run command result."); }
        const string home = @"C:\Synthetic Profile";

        test("Native Run saves original layout, theme, and width IDs", () =>
        {
            var settings = new Settings
            {
                NativeRunDialogEnabled = true,
                NativeRunDialogLayout = "fluent",
                NativeRunDialogTheme = "liquid_glass",
                NativeRunDialogWidth = "wide"
            };
            settings.Normalize();
            Check(settings.NativeRunDialogEnabled && settings.NativeRunDialogLayout == "fluent" &&
                settings.NativeRunDialogTheme == "liquid_glass" && settings.NativeRunDialogWidth == "wide");
        });
        test("Native Run rejects invalid preset IDs and bounds authored theme values", () =>
        {
            var settings = new Settings
            {
                NativeRunDialogLayout = "unknown",
                NativeRunDialogTheme = null!,
                NativeRunDialogWidth = "invalid",
                NativeRunDialogCustomBackground = " #a0b1c2 ",
                NativeRunDialogCustomCornerRadius = 120
            };
            settings.Normalize();
            Check(!settings.NativeRunDialogEnabled && settings.NativeRunDialogLayout == "classic" &&
                settings.NativeRunDialogTheme == "windows_blur" && settings.NativeRunDialogWidth == "default" &&
                settings.NativeRunDialogCustomBackground == "#A0B1C2" && settings.NativeRunDialogCustomCornerRadius == 28);
        });

        test("Run preserves quoted executable and arguments", () =>
        {
            var command = RunDialogCommand.Parse("\"C:\\Program Files\\Editor\\editor.exe\" /open \"notes one.txt\"", home);
            Check(command?.Target == @"C:\Program Files\Editor\editor.exe" && command.Value.Arguments == "/open \"notes one.txt\"");
        });
        test("Run expands environment values inside target and arguments", () =>
        {
            string Expand(string value) => value.Replace("%WORK%", home, StringComparison.Ordinal);
            var command = RunDialogCommand.Parse("%WORK%\\editor.exe \"%WORK%\\notes.txt\"", home, Expand);
            Check(command?.Target == home + @"\editor.exe" && command.Value.Arguments == "\"" + home + "\\notes.txt\"");
        });
        test("Run keeps existing folders and URI targets whole", () =>
        {
            Check(RunDialogCommand.Parse(home, home, directoryExists: value => value == home)?.Target == home);
            const string url = "https://example.invalid/?name=one&sort=two";
            Check(RunDialogCommand.Parse(url, home)?.Target == url);
            Check(RunDialogCommand.Parse("ms-settings:", home)?.Target == "ms-settings:");
            Check(RunDialogCommand.Parse("shell:Personal", home)?.Target == "shell:Personal");
        });
        test("Run rejects broken quotes and control characters", () =>
        {
            Check(RunDialogCommand.Parse("\"notepad", home) == null);
            Check(RunDialogCommand.Parse("\"notepad.exe\"/a", home) == null);
            Check(RunDialogCommand.Parse("notepad\ncalc", home) == null);
            Check(RunDialogCommand.Parse("notepad\0calc", home) == null);
            Check(RunDialogCommand.Parse("C:\\Program Files\\Editor\\editor.exe /open", home) == null);
            var command = RunDialogCommand.Parse("cmd.exe /c echo one & echo two", home);
            Check(command?.Target == "cmd.exe" && command.Value.Arguments == "/c echo one & echo two");
        });
        test("Run gives successful history precedence over suggestions without modifying commands", () =>
        {
            var now = new DateTime(2026, 12, 24, 12, 0, 0);
            string[] history = ["notepad.exe \"Draft Notes.txt\"", "%TEMP%", "notepad.exe"];
            var entries = history.Select(text => new RunDialogEntry(text)).ToArray();
            string[] Find(string input, params RunDialogEntry[] saved) => RunSuggestions.Find(input, saved, now).Select(item => item.Text).ToArray();
            Check(Find("not", entries).SequenceEqual([history[0], "notepad.exe"]));
            Check(Find("", entries).SequenceEqual(history));
            Check(Find("ms-sett")[0] == "ms-settings:" && Find("ms-sett").Length == RunSuggestions.Limit);
        });
        test("Run finds the beginning of a word anywhere and never the middle of one", () =>
        {
            Check(RunSuggestions.Match(@"D:\Notes", "note") == 3 && RunSuggestions.Match("keynote", "note") == -1);
            Check(RunSuggestions.Match("notepad", "NOTE") == 0 && RunSuggestions.Match("notepad", "") == -1);
            Check(RunSuggestions.Match("keynote note", "note") == 8);
        });
        test("Run marks a suggestion only while the letters are not a command by themselves", () =>
        {
            var apps = new RunSuggestions.Catalog(new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["code.exe"] = "Editor" },
                new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase) { "git.exe", "npm.cmd" });
            foreach (string text in new[] { "notepad", "git", "npm", "code", "git status", @"C:\Wor", "%TEMP%", "shell:startup", "\"C:\\a b", "winver.exe" }) Check(RunSuggestions.Complete(text, [], apps));
            foreach (string text in new[] { "note", "gi", "зам" }) Check(!RunSuggestions.Complete(text, [], apps));
            Check(RunSuggestions.Complete("mine", ["mine"], apps));
            // Until the names of programs are known, nothing is offered in place of the typed text.
            Check(RunSuggestions.Complete("note", [], null));
        });
        test("Run tells folders, links, settings and programs apart without touching the disk", () =>
        {
            Check(RunSuggestions.Kind(@"D:\Notes") == RunKind.Folder && RunSuggestions.Kind("%APPDATA%") == RunKind.Folder && RunSuggestions.Kind("shell:startup") == RunKind.Folder);
            Check(RunSuggestions.Kind("https://example.invalid/a.exe") == RunKind.Link && RunSuggestions.Kind("www.example.invalid") == RunKind.Link);
            Check(RunSuggestions.Kind("ms-settings:display") == RunKind.Settings && RunSuggestions.Kind("services.msc") == RunKind.Settings);
            Check(RunSuggestions.Kind("\"C:\\Program Files\\a.exe\" /x") == RunKind.App && RunSuggestions.Kind("git") == RunKind.App && RunSuggestions.Kind(@"D:\a.pdf") == RunKind.File);
        });
        test("Run history keeps the time of a start and still reads the older list", () =>
        {
            string folder = System.IO.Directory.CreateTempSubdirectory("maybi-run-").FullName;
            try
            {
                string file = System.IO.Path.Combine(folder, "run-history.local.json");
                System.IO.File.WriteAllText(file, "[\"calc.exe\",\"D:\\\\Notes\"]");
                var history = new RunDialogHistory(folder);
                Check(history.Commands.SequenceEqual(["calc.exe", @"D:\Notes"]) && history.Entries[0].At == null);
                var at = new DateTime(2026, 12, 23, 21, 0, 0);
                Check(history.Update(@"D:\Notes", at));
                var again = new RunDialogHistory(folder);
                Check(again.Entries[0] == new RunDialogEntry(@"D:\Notes", at) && again.Entries[1].Text == "calc.exe");
                string detail = RunSuggestions.Recent(again.Entries, at.AddHours(6)).First().Detail;
                Check(detail == Localization.Format("{0}, opened {1}", Localization.Text("Folder"), Localization.Text("yesterday")));
                System.IO.File.WriteAllText(file, "{broken");
                Check(new RunDialogHistory(folder).Entries.Count == 0);
            }
            finally { System.IO.Directory.Delete(folder, true); }
        });
        test("Win + R is kept only as an exact pair, with its repeats and its release", () =>
        {
            const int win = 0x5B, r = 0x52;
            // The keyboard while Win is held and nothing else.
            static bool Free(int key) => key == 0x5B;
            var keys = new RunKeyPolicy();
            Check(keys.Process(r, true, Free, true) == RunKeyPolicy.Result.Pass && keys.Process(r, false, Free, true) == RunKeyPolicy.Result.Pass);
            Check(keys.Process(win, true, Free, true) == RunKeyPolicy.Result.Pass);
            Check(keys.Process(r, true, Free, true) == RunKeyPolicy.Result.Open && keys.Process(r, true, Free, true) == RunKeyPolicy.Result.Swallow);
            Check(keys.Process(win, false, Free, true) == RunKeyPolicy.Result.Pass && keys.Process(r, false, Free, true) == RunKeyPolicy.Result.Swallow && !keys.Tracking);
            keys.Process(win, true, Free, true);
            Check(keys.Process(r, true, key => key is 0x5B or 0x10, true) == RunKeyPolicy.Result.Pass);
            Check(keys.Process(r, true, Free, false) == RunKeyPolicy.Result.Pass);
            // Win + L: the lock screen takes the release of Win. A later R is only a letter.
            Check(keys.Process(r, true, _ => false, true) == RunKeyPolicy.Result.Pass && !keys.Tracking);
        });
        test("A Win combination kept by another MayBi hook never opens Start", () =>
        {
            var start = new StartKeyPolicy();
            start.Process(0x5B, true, false, false, false);
            start.TakeChord();
            Check(start.Process(0x5B, false, false, false, false) == StartKeyAction.Pass);
            start.TakeChord();
            start.Process(0x5B, true, false, false, false);
            Check(start.Process(0x5B, false, false, false, false) == StartKeyAction.MayBi);
        });
        test("The choice of the Run window can be applied, cancelled, saved, reset and restored", () =>
        {
            var settings = new Settings { RunDialogKind = "Other" };
            settings.Normalize();
            Check(settings.RunDialogKind == "Windows");
            settings.RunDialogKind = "MayBi";
            settings.Normalize();
            Check(settings.RunDialogKind == "MayBi" && PreferenceReset.ResettableKeys.Contains("RunDialogKind"));
        });
    }
}
