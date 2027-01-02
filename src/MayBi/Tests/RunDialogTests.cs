using System;
using System.Collections.Generic;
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
        test("Run reads a path with spaces without quotes, and a disk by its letter", () =>
        {
            const string editor = @"C:\Program Files\Editor\editor.exe";
            RunDialogCommand? Parse(string text, params string[] files) => RunDialogCommand.Parse(text, home, directoryExists: _ => false, fileExists: path => files.Contains(path, StringComparer.OrdinalIgnoreCase));
            Check(Parse(editor + " /open notes.txt", editor) == new RunDialogCommand(editor, "/open notes.txt"));
            Check(Parse(@"C:\Program Files\Editor\editor /open", editor) == new RunDialogCommand(editor, "/open"));
            Check(Parse(editor, editor) == new RunDialogCommand(editor, ""));
            // A file with the beginning of the path for a name never starts in place of the longer one.
            Check(Parse(editor + " /open", @"C:\Program.exe", editor)?.Target == editor);
            Check(Parse("D:")?.Target == @"D:\" && Parse("c:")?.Target == @"c:\");
        });
        test("Run shares its list with the Windows window and keeps the newest command first", () =>
        {
            var list = new System.Collections.Generic.Dictionary<string, string>();
            string? Value(string name) => list.GetValueOrDefault(name);
            void Add(string command) { foreach (var (name, text) in WindowsRunList.Add(Value, command)) list[name] = text; }
            Check(WindowsRunList.Read(Value).Length == 0);
            Add("cmd"); Add("notepad"); Add("CMD");
            Check(WindowsRunList.Read(Value).SequenceEqual(["CMD", "notepad"]) && list["MRUList"] == "ab" && list["a"] == "CMD\\1");
            for (int i = 0; i < 30; i++) Add("tool" + i);
            string[] kept = WindowsRunList.Read(Value);
            Check(kept.Length == 26 && kept[0] == "tool29" && kept[^1] == "tool4" && list["MRUList"].Distinct().Count() == 26);
            list["MRUList"] = "zz?b"; list.Remove("z");
            Check(WindowsRunList.Read(Value).Length == 1);

            var at = new DateTime(2026, 12, 23, 21, 0, 0);
            RunDialogEntry[] own = [new("calc", at), new(@"D:\Notes", at)];
            Check(RunDialogHistory.Join(own, ["regedit", "calc"]).SequenceEqual([new("regedit"), own[0], own[1]]));
            Check(RunDialogHistory.Join(own, ["regedit"]).SequenceEqual([own[0], own[1], new("regedit")]));
            Check(RunDialogHistory.Join([], ["regedit"]).SequenceEqual([new RunDialogEntry("regedit")]));
        });
        test("MayBi started by a task takes back the ordinary priority it hands down", () =>
        {
            using var own = System.Diagnostics.Process.GetCurrentProcess();
            var before = OrdinaryPriority.Now(own);
            try
            {
                own.PriorityClass = System.Diagnostics.ProcessPriorityClass.BelowNormal; OrdinaryPriority.SetDisk(own, 1); OrdinaryPriority.SetMemory(own, 2);
                own.Refresh(); var lowered = OrdinaryPriority.Now(own);
                OrdinaryPriority.Restore();
                own.Refresh(); var restored = OrdinaryPriority.Now(own);
                Check(lowered.Class == System.Diagnostics.ProcessPriorityClass.BelowNormal && restored.Class == System.Diagnostics.ProcessPriorityClass.Normal);
                Check((lowered.Disk != 1 || restored.Disk == 2) && (lowered.Memory != 2 || restored.Memory == 5));
            }
            finally { own.PriorityClass = before.Class; }
        });
        test("Programs start with the environment Windows has now", () =>
        {
            var block = WindowsEnvironment.Parse("=C:=C:\\\0Path=C:\\One;C:\\Two\0EMPTY=\0FORMULA=a=b\0\0rest");
            Check(block.Count == 3 && block["PATH"] == @"C:\One;C:\Two" && block["EMPTY"] == "" && block["FORMULA"] == "a=b");
            System.Collections.Generic.Dictionary<string, string> Set(params string[] pairs) => pairs.ToDictionary(pair => pair.Split('=')[0], pair => pair.Split('=')[1], StringComparer.OrdinalIgnoreCase);
            var mine = Set("PATH=old", "MINE=1", "GONE=x", "CHANGED=by MayBi");
            string? Current(string name) => mine.GetValueOrDefault(name);
            Check(WindowsEnvironment.Changes(Set("PATH=new", "GONE=x"), null, Current).SequenceEqual([("PATH", (string?)"new")]));
            Check(WindowsEnvironment.Changes(Set("PATH=old", "CHANGED=first"), Set("PATH=old", "GONE=x", "CHANGED=first"), Current).SequenceEqual([("GONE", (string?)null)]));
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
            // The other keyboard layout: «тщеуз» is notep.
            Check(Find("тщеуз")[0] == "notepad.exe" && Find("щщ").Length == 0);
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
        test("A command marked with the arrows stays marked when the list of programs arrives", () =>
        {
            const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            static RunSuggestions.Catalog Programs(params string[] names) => new(names.ToDictionary(name => name, name => name, StringComparer.OrdinalIgnoreCase), new System.Collections.Generic.HashSet<string>());
            const string saved = "zeta.exe \"Draft Notes.txt\"";
            string? started = null;
            var window = new RunDialogWindow(new RunDialogHistory(null, [saved]), (text, _) => { started = text; return System.Threading.Tasks.Task.FromResult<string?>("Kept open"); }, live: false, Programs("zetb.exe", "zetc.exe"));
            T Find<T>(string id) where T : System.Windows.DependencyObject => Diagnostics.LogicalDescendants(window).OfType<T>().Single(item => System.Windows.Automation.AutomationProperties.GetAutomationId(item) == id);
            // The names of programs were read again, as LoadCatalog does it.
            void Arrive(params string[] names)
            {
                typeof(RunDialogWindow).GetField("sampleCatalog", hidden)!.SetValue(window, Programs(names));
                typeof(RunDialogWindow).GetMethod("Refresh", hidden)!.Invoke(window, null);
            }
            var list = Find<System.Windows.Controls.ListBox>("run-dialog-suggestions");
            string? Marked() => ((list.SelectedItem as System.Windows.Controls.ListBoxItem)?.Tag as RunSuggestion)?.Text;
            string? Start() { started = null; Find<System.Windows.Controls.Button>("run-dialog-run").RaiseEvent(new(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); return started; }
            var field = Find<System.Windows.Controls.TextBox>("run-dialog-command");
            field.Text = "zet";
            Check(list.Items.Count == 3 && Marked() == saved);
            list.SelectedIndex = 1;
            Check(Marked() == "zetb.exe");
            Arrive("zetaa.exe", "zetb.exe", "zetc.exe");
            Check(Marked() == "zetb.exe" && list.SelectedIndex == 2 && Start() == "zetb.exe" && Marked() == "zetb.exe");
            Arrive("zetc.exe");
            Check(Marked() == null && Start() == "zet");
            // Taking the mark away is a choice too, and typing marks the first row again.
            field.Text = "ze"; Check(Marked() == saved);
            list.SelectedIndex = -1; Arrive("zetb.exe"); Check(Marked() == null);
            list.SelectedIndex = 0; Arrive("zetc.exe"); Check(Marked() == saved && Start() == saved);
            field.Text = "zetc"; Check(Marked() == null || Marked() == "zetc.exe");
            window.Close();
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
