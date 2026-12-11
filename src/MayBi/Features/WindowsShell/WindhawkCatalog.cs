using System.Linq;

namespace MayBi;

internal sealed record WindhawkCatalogEntry(string ModId, string Title, string Description, string Glyph,
    string Author, string PageUrl, string PreviewUrl, bool Animated = false);

internal static class WindhawkCatalog
{
    internal static readonly WindhawkCatalogEntry[] Entries =
    [
        new("windows-11-settings-styler", "Windows Settings styling",
            "Style the Windows Settings app with one of the author’s themes. Turning it off restores the standard appearance.", "palette", "ArvindSaini978 · m417z",
            "https://github.com/ramensoftware/windows-11-settings-styling-guide/blob/main/Themes/Translucent%20Seamless/README.md",
            "https://raw.githubusercontent.com/ramensoftware/windows-11-settings-styling-guide/main/Themes/Translucent%20Seamless/screenshot.png"),
        new("macos-minimize-animation", "Window genie animation",
            "Animates windows when you minimize or restore them with MayDock.", "sparkles", "Abdullah Masood",
            "https://windhawk.net/mods/macos-minimize-animation",
            "https://raw.githubusercontent.com/Abdullah-Masood-05/my-windhawk-mods-media/main/macos-minimize-animation.gif",
            Animated: true),
        new("invisible-borders", "Invisible window borders",
            "Hides the system border on compatible Windows applications and preserves rounded corners.", "screen", "Bo0ii",
            "https://windhawk.net/mods/invisible-borders",
            "https://raw.githubusercontent.com/Bo0ii/windhawk-mods/main/invisible-borders/onoff.png"),
        new("file-operation-styler", "File Operation Styler",
            "Preview the author’s progress styles and configure the separate MayFiles progress panel.", "folder", "digART",
            "https://windhawk.net/mods/file-operation-styler",
            "https://raw.githubusercontent.com/digart11/File-Operation-Styler/master/images/file-operation-styler-v1.5.0.png"),
        new("modern-run-dialog-ui", "Modern Run dialog",
            "Style the Windows Run dialog opened with Win+R. Turning it off restores the standard appearance.", "keyboard", "caotu2005",
            "https://windhawk.net/mods/modern-run-dialog-ui",
            "https://raw.githubusercontent.com/CTravkin/DSN_Windhawk_Mods/54f4516e04e6fb859c5b0a6bef61982abe2ff5a7/Modern_Run_Dialog_UI/Assets/Previews/pill-idle.png"),
        new("explorer-steam-games", "Steam games in File Explorer",
            "Adds installed Steam games and collections to the navigation pane of Windows File Explorer.", "folder", "HaVeN80",
            "https://windhawk.net/mods/explorer-steam-games", "https://i.imgur.com/xz3s5xn.png")
    ];

    internal static WindhawkCatalogEntry? Find(string id) => Entries.FirstOrDefault(entry => entry.ModId == id);
}
