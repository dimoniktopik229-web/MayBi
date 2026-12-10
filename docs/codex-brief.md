# Codex brief: MayBi settings redesign (read before changing anything)

## Who does what (owner's rule)
Design and visual work is done by Claude, not Codex: layouts, styles, UI code, icons, previews, widget looks, animations.
Codex does the non-visual plumbing only: file formats, import/export logic, settings registration, tests, build scripts.
If a task needs a visual change, leave it for Claude and say so in the report. The "Look" notes below are context, not an assignment.

WPF / .NET 10, code-built UI (almost no XAML). Project: src/MayBi.

## Look
- Dark glass cards. Colours, brushes and fonts come from UI/Settings/SettingsTheme.cs and the UI helper class; never hard-code a new palette.
- Page titles are spaced capitals (SettingsHome.SpacedTitle) in SettingsTheme.Display; small section headings are quiet captions (UI.Caption + SettingsTheme.Quiet).
- Compact spacing, like neighbouring cards. Pills for tabs and filters.
- Icons: simple single-colour line icons (UI/Shared/Icons.cs, UI/Settings/SettingsRowIcons.cs), a different one for each setting. No emoji, no 3D.
- Design for the real window at narrow and normal widths: nothing may overlap or clip.

## Reuse before writing
UI.Text, UI.Caption, UI.CaptionButton, Check(name,value,change), WallpaperCard(title,content), WallpaperSectionHeading, WallpaperArea, Localization.Text/Format, Accessibility.Announce.

## Behaviour
- Settings edit a Draft; the user presses Apply/Cancel. Follow how neighbouring controls do it.
- Previews show the user's own current setup, real wallpaper and the Spark mascot. Never invented samples, never the old round pet. Never show API keys or endpoint URLs.
- Every user-visible string: Localization.Text("English") plus a Russian entry in UI/Shared/Russian.json.
- Every new setting is registered in Application/PreferenceReset.cs, UI/Settings/SettingsUndo.cs (UndoKeys), Application/CustomizationProfile.cs (CustomizationKeys), docs/presets/default-preferences.json, and normalized in Settings.Normalize.
- No registry hacks or system changes.

## Off limits
Island overlay, dock, downloads/copy progress, Steam transfer statistics, auto-update, startup service. Do not commit, push, launch MayBi.exe, run game boosts, or touch %LOCALAPPDATA% settings or Windows settings.
