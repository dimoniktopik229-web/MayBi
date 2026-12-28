using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace MayBi;

internal static class ExplorerStyleFixture
{
    internal static nint FindTarget(string[] args)
    {
        if (Array.IndexOf(args, "--isolated-diagnostics") < 0 ||
            Array.IndexOf(args, "--native-settings-uia-only") < 0)
            return 0;
        int position = Array.IndexOf(args, "--explorer-style-fixture-window");
        if (position < 0 || position + 1 >= args.Length ||
            !nint.TryParse(args[position + 1], NumberStyles.None, CultureInfo.InvariantCulture, out nint window))
            return 0;

        var className = new StringBuilder(64);
        var title = new StringBuilder(384);
        if (GetClassNameW(window, className, className.Capacity) == 0 || className.ToString() != "CabinetWClass" ||
            GetWindowTextW(window, title, title.Capacity) == 0 ||
            !title.ToString().StartsWith("MayBi style ", StringComparison.Ordinal))
            return 0;
        GetWindowThreadProcessId(window, out int process);
        GetWindowThreadProcessId(GetShellWindow(), out int shell);
        if (process <= 0 || process == shell) return 0;
        try
        {
            using var owner = Process.GetProcessById(process);
            string expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            return string.Equals(owner.MainModule?.FileName, expected, StringComparison.OrdinalIgnoreCase) ? window : 0;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return 0;
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetClassNameW(nint window, StringBuilder name, int capacity);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetWindowTextW(nint window, StringBuilder title, int capacity);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetWindowThreadProcessId(nint window, out int process);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetShellWindow();
}
