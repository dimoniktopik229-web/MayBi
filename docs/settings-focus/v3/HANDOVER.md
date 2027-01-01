# Settings v3: handover to MayBi Claude on the PC

Written Dec 17 2026 by the cloud Claude. The user is unhappy with how the cloud's PR 55 turned out. In the test build (`test-2026-12-16-dff5d8a`), they say the sliders don't work, little of the approved mockups is visible, and things look crooked. They asked for this work to go to you. Design only for now. Their other tasks are paused.

Rules from the user: merge into `test` one PR at a time, and only after their explicit "yes". Never merge into `main`, and don't publish a release.

## The approved target

The approved target is the mockups in this folder. The user approved them on Dec 15 with edits. Match them exactly, not just their general feel.

| File | What it shows |
|---|---|
| `v3-1-page.png` | MayDock page: sidebar, quiet tabs, preview on top, arc dials, footer |
| `v3-2-hover.png` | Preview on hover: hovering an option shows it in the preview at once (180 ms), leaving restores it, a click picks it. Rows without a switch work the same way |
| `v3-3-slider.png` | Arc dial: the wheel works after a 0.3 s rest on it or after a click (Shift = ×5), a page scroll wins, plus drag and edge animation |
| `v3-4-preview-resize.png` | Preview height eases (220 ms) as the page scrolls; the dock is never cut off |
| `v3-5-window-settings.png` | "Окно настроек" page: the preview shows the settings window itself; dials for "Масштаб содержимого" and "Прозрачность окна" |
| `v3-6-glass-colors.png` | Glass only over a picture (dock, capsules, widgets, previews), settings panels stay solid; dock icon colour modes (Цветные / Под акцент / Приглушённые); accent from the palette, used everywhere |
| `v3-7-icons.png` | Vector badges for sections, wider page thumbnails, an icon for each setting row |
| `v3-8-home.png` | **Not approved yet.** A proposal for the start page (Главная) in the same style. Show it to the user before you build it |

The user's edits on top of v3 (Dec 15):
- Keep the old app icon.
- Make the Glow (Свечение) icon better.
- Add a separate switch for the glass effect from their video: usual glass on the left, the lens effect on the right. It can be turned on for everything at once or for each element separately.

## What PR 55 (squash 51df5f5 in test) actually has

- The sidebar is grouped (9 groups with arrows), with page thumbnails under an open group (`SettingsHorizontalNavigation.cs`, `SettingsSidebar.cs`, `Assets/SettingsCatalog/page-*.png`).
- Arc dials (`SettingsArcDial.cs`, class `ArcDial : Slider`) and tabs (`SettingsDockTabs.cs`) exist **only on the MayDock page**.
- The slider wheel guard (`SettingsSliderWheel.cs`, a class handler on every `Slider` in `SettingsWindow`).
- The preview height eases (`SettingsAppearanceRail.cs`, `EasePreviewRow`).
- The glass lens effect: `Motion/LiquidGlass.cs` and `Application/LiquidGlassSettings.cs` (settings `LiquidGlass*`). It is a CPU bend of the wallpaper; a window under the panel falls back to the usual glass. It's in Appearance > "Glass lens" (Линза стекла), with the demo `LensDemo`.
- The presets button next to the monitor menu, and the logo from `Assets/SettingsHome/maybi-mark-*.png`.

## What is missing or differs from the mockups

1. **Sliders reported broken by the user.** This hasn't been investigated yet. First suspects are `SettingsSliderWheel` (a class handler on every Slider; the rest/scroll logic may swallow input) and `ArcDial` (drag, `ShownValue` animation, the `PrecisePreviewAttachedProperty` on the dial and its ± buttons). Check plain sliders and dials by drag, click, wheel and keyboard.
2. **Names.**
   - Home shows «Начните здесь»: the category label is "Start here" in `SettingsCategories.cs`; it should be «Главная».
   - The group "Appearance" shows «Внешний вид»; it should be «Оформление».
   - "May Ai" shows «ИИ-помощник» because `Russian.json` has a duplicate `"May Ai"` key (Наби / ИИ-помощник); it should stay «May Ai».
   - "Windows" shows «Окна»; it should stay «Windows».
3. **Footer.** It should show «N изменений» with a dropdown, a content scale `− 100 % +` from 65 to 150% (it scales the inner UI, not the window; Ctrl+wheel; stored as a setting), and Отменить / Применить. Today it says «Нет непримененных изменений» with no scale.
4. **Page header.** The header should be a breadcrumb with back arrow, a badge and title, the monitor menu, the presets button and the page's on/off switch, then quiet underline tabs. This is on every page; today it is only partly there.
5. **Dials and tabs on every page.** Every pair of numbers (size/spacing etc.) should be two dial cards side by side; secondary sliders should be pill sliders (v3-2: Сила / Ширина волны).
6. **Preview on hover** for segmented options and rows (v3-2), plus the preview's top-right buttons (compare / shrink / full screen) and the glass chip showing what is in focus.
7. **Row icons** (v3-7): each setting row gets its own icon.
8. **Glass and colour modes** (v3-6): dock icon colour modes, and the accent applied everywhere, including the dock.
9. **Window settings page** (v3-5): the preview shows the settings window itself; "Масштаб содержимого" and "Прозрачность окна" dials; Плотность строк; Масштаб по Ctrl и колёсику.
10. **Start page** (v3-8): wait for the user's approval, then build it in this style.

Before asking the user for "yes", send them a screenshot of every changed page next to its mockup, with an honest list of what still differs.
