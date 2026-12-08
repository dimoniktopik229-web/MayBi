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
            string[] history = ["notepad.exe \"Draft Notes.txt\"", "%TEMP%", "notepad.exe"];
            Check(RunDialogCommand.Suggestions("not", history).SequenceEqual([history[0], "notepad.exe"]));
            Check(RunDialogCommand.Suggestions("", history).SequenceEqual(history));
            Check(RunDialogCommand.Suggestions("ms-sett", []).SequenceEqual(["ms-settings:"]));
        });
    }
}
