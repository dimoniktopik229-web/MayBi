using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;

namespace MayBi;

// The commands Windows remembers for its own Run window. MayBi's window shows and keeps the same ones,
// so nothing is lost where the Windows one still opens: from the Win + X menu, in a game or over a program of the administrator.
internal sealed class WindowsRunList
{
    private const string Explorer = @"Software\Microsoft\Windows\CurrentVersion\Explorer", Order = "MRUList", Ending = "\\1";
    private const int Letters = 26;

    // Kept as letters: each letter names one command, Order lists the letters from the newest.
    internal static string[] Read(Func<string, string?> value) => (value(Order) ?? "").Distinct()
        .Select(letter => value(letter.ToString())).OfType<string>()
        .Select(text => text.EndsWith(Ending, StringComparison.Ordinal) ? text[..^Ending.Length] : text)
        .Where(RunDialogCommand.ValidText).ToArray();

    internal static IReadOnlyList<(string Name, string Text)> Add(Func<string, string?> value, string command)
    {
        string order = new((value(Order) ?? "").Distinct().Where(letter => letter is >= 'a' and <= 'z').ToArray());
        char used = order.FirstOrDefault(letter => string.Equals(value(letter.ToString()), command + Ending, StringComparison.OrdinalIgnoreCase));
        if (used == 0) used = Enumerable.Range('a', Letters).Select(code => (char)code).FirstOrDefault(letter => !order.Contains(letter));
        if (used == 0) used = order[^1];
        return [(used.ToString(), command + Ending), (Order, used + order.Replace(used.ToString(), ""))];
    }

    // «Let Windows track the programs you start» is off: Windows keeps no list then, and MayBi leaves none in its place.
    private static bool Kept
    {
        get { using var choices = Registry.CurrentUser.OpenSubKey(Explorer + @"\Advanced"); return choices?.GetValue("Start_TrackProgs") is not 0; }
    }

    internal string[] Commands()
    {
        try { using var list = Registry.CurrentUser.OpenSubKey(Explorer + @"\RunMRU"); return list == null || !Kept ? [] : Read(name => list.GetValue(name) as string); }
        catch (Exception error) when (Expected(error)) { return []; }
    }

    // The Windows window holds 259 letters, a longer command would come back cut.
    internal void Add(string command)
    {
        if (command.Length > 259) return;
        try
        {
            if (!Kept) return;
            using var list = Registry.CurrentUser.CreateSubKey(Explorer + @"\RunMRU");
            foreach (var (name, text) in Add(name => list.GetValue(name) as string, command)) list.SetValue(name, text);
        }
        catch (Exception error) when (Expected(error)) { }
    }

    internal bool Clear()
    {
        try
        {
            using var list = Registry.CurrentUser.OpenSubKey(Explorer + @"\RunMRU", true);
            foreach (string name in list?.GetValueNames() ?? []) if (name.Length == 1 || name == Order) list!.DeleteValue(name, false);
            return true;
        }
        catch (Exception error) when (Expected(error)) { return false; }
    }

    // An administrator took the Run window away from this account: the keys then stay with Windows, which says so itself.
    internal static bool Forbidden()
    {
        try
        {
            foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                using var rules = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer");
                if (rules?.GetValue("NoRun") is int and not 0) return true;
            }
        }
        catch (Exception error) when (Expected(error)) { }
        return false;
    }

    private static bool Expected(Exception error) => error is System.IO.IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException;
}
