using System;
using System.IO;
using System.Runtime.InteropServices;
namespace MayBi;
internal static class ProbeTrace
{
    private static readonly string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "maybi-trace.txt");
    private static readonly object gate = new();
    internal static void Add(string text) { lock (gate) File.AppendAllText(path, $"{DateTime.Now:HH:mm:ss.fff} front {Native.GetForegroundWindow():X} {text}{Environment.NewLine}"); }
}
