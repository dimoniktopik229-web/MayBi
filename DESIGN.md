---
name: MayBi
description: Dark glass Windows customization app
colors:
  accent-default: "#C7FF91"
  ink: "#FFFFFF"
  muted-glass: "#E6E6E6"
  muted-dark: "#ADB0C0"
  surface-dark: "#030506"
  tile-dark: "#15191D"
  line-dark: "#343C43"
  surface-light: "#FFFFFF"
  tile-light: "#EDF1F4"
  line-light: "#D3DCE3"
  ink-light: "#202331"
  muted-light: "#626575"
typography:
  display:
    fontFamily: "Manrope, Segoe UI Variable Display, Segoe UI"
  body:
    fontFamily: "Segoe UI Variable Text, Segoe UI"
  mono:
    fontFamily: "Cascadia Mono, Consolas"
rounded:
  control: "10px"
  chip: "12px"
  card: "18px"
---

# Design System: MayBi

Applies to the app (`src/MayBi`, WPF). The website follows `website/DESIGN.md`. The code is the source of truth:
`UI/Settings/SettingsTheme.cs`, `Application/MayFinderAppearance.cs`, `Motion/SurfaceMaterial.cs`,
`Application/ThemePalette.cs`. Never hard-code a new palette; use these brushes.

## Overview

Glass panels over the user's own wallpaper: quiet, compact, readable. Three themes (Glass by default, Dark, Light)
plus high contrast. The desktop stays the hero and settings show it live.

## Settings window: target design (mockups v3)

The owner approved the mockups in `docs/settings-focus` (`Window.png`, `Contents.png`, `Capsules.png`, `MayDock.png`,
`README.md`, `Settings-map.md`). They **replace the earlier concept A** wherever the two differ. They are the target,
not proof of what the code already does; check the current `test` branch before changing anything.

- Window 1230 x 750, minimum width 660. Sidebar 264 wide with search, nine groups plus Home, presets at the bottom.
  Only the selected group is expanded; the active item has a thin line.
- Page: breadcrumb and back arrow, title with icon, monitor picker and feature switch, tabs, one full-width preview
  over one background showing only the edited object in its draft state, then rows with hairline dividers.
- Footer: list of changes (each can be undone), Cancel and Apply.
- Warm graphite `#20201F`, sidebar `#191918`, text `#F6F3EE`, secondary `#BCB9B2`, accent `#F2A07C`.
  The user's own colors, the light theme and high contrast still win.
- Line icons without background squares. A selected tile has only an outline and a mark, no fill.
- Long secondary explanations and rare settings open in place.

## Colors

- The accent is the user's choice (`ThemePalette`); the code's default is lime. In the current code, Settings controls use
  `SettingsTheme.NeutralAccent`; the v3 mockups use `#F2A07C`.
- Glass is a translucent gradient with a thin top highlight (`SurfaceMaterial.Glass`, `Highlight`).
  Popups and floating search results are opaque.
- Colors may follow the playing music on live surfaces, never in drafts or previews.

## Typography

Page titles are spaced capitals in the display face (`SettingsHome.SpacedTitle`). Section headings are small quiet
captions (`UI.Caption` + `SettingsTheme.Quiet`). Data uses the mono face.

## Layout

Compact spacing that matches neighbouring cards. Pills for tabs, filters and short choices. Check the real window at
narrow (about 660 DIP) and normal widths and at 150% text: nothing overlaps or clips.

## Elevation & Depth

Depth comes from translucency, a hairline border (0.7 DIP) and the highlight, not from heavy drop shadows.

## Shapes

Rounded cards and capsules; small controls around 10, chips 12, cards up to 18.

## Components

Reuse first: `UI.Text`, `UI.Caption`, `UI.CaptionButton`, `Check(name,value,change)`, `WallpaperCard`,
`WallpaperSectionHeading`, `WallpaperArea`, `MayFinderAppearance.Card`.

## Do's and Don'ts

- Do use simple single-colour line icons (`UI/Shared/Icons.cs`, `UI/Settings/SettingsRowIcons.cs`), a different one per setting.
- Don't use emoji or 3D icons in the app UI.
- Do preview with the user's real setup. Don't invent sample content.
- Do respect high contrast and reduced motion.
- Don't change visuals outside the requested scope.
