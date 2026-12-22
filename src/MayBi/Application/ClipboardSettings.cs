using System;
using System.Collections.Generic;

namespace MayBi;

// What the clipboard history keeps. The history itself is switched by ClipboardHistory.
public sealed partial class Settings
{
    internal const int ClipboardKeepMinimum=5,ClipboardKeepMaximum=500;
    // How many unpinned items stay. Older ones are dropped; up to 20 pinned items are kept on top of that.
    public int ClipboardKeepCount {get;set;}=50;
    public bool ClipboardKeepImages {get;set;}=true;
    // Skips what a password manager marks as private, and short numeric codes.
    public bool ClipboardSkipPasswords {get;set;}=true;
    // Nothing copied in these programs is remembered: a path or a file name such as "keepass.exe".
    public List<string> ClipboardExcludedApps {get;set;}=new();

    internal void NormalizeClipboard()
    {
        ClipboardKeepCount=Math.Clamp(ClipboardKeepCount,ClipboardKeepMinimum,ClipboardKeepMaximum);
        ClipboardExcludedApps=ForcedHidePolicy.CleanApps(ClipboardExcludedApps);
    }
}
