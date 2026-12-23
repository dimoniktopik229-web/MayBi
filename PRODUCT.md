# Product

<!-- impeccable:product-schema 1 -->

<!-- Written from the repository and the owner's recorded decisions, without an init interview. -->

## Platform

web

> MayBi is **not** a web app. It is a Windows desktop app in C# / WPF (.NET 10), with UI built in code (almost no XAML).
> `web` is set only because impeccable has no desktop value. For `src/MayBi`, ignore HTML/CSS, breakpoints, `live` mode
> and the detector, and translate advice into WPF. The `website/` folder is a real web surface with its own `website/DESIGN.md`.

## Stack

C# / WPF on .NET 10, code in `src/MayBi`. Build and tests: `./build.ps1`.

## Users

A Windows user who customizes their PC: island (capsule at the top of the screen), dock, Start menu, wallpapers, widgets,
effects. The owner reads and writes Russian. The interface also ships in English, Spanish and Indonesian.

## Product Purpose

One app that changes how Windows looks and behaves, with changes previewed on the user's own desktop before they are applied.

## Operating Context

Surfaces run on top of the desktop all day, next to games and work. Settings is opened briefly to change something.
Mode for impeccable: **Operate** (app UI). Scanability and consistency outrank expression.

## Capabilities and Constraints

- Settings edit a draft; the user presses Apply or Cancel.
- Previews show the user's own setup, wallpaper and the Spark mascot. Never invented samples, never the old round pet.
- Never show API keys or endpoint URLs.
- Every user-visible string goes through `Localization.Text("English")` with a Russian entry in `UI/Shared/Russian.json`.
- A new setting is also registered in `Application/PreferenceReset.cs`, `UI/Settings/SettingsUndo.cs`,
  `Application/CustomizationProfile.cs`, `docs/presets/default-preferences.json`, and normalized in `Settings.Normalize`.
- No registry hacks or system changes. Never open windows on the owner's screen without being asked.

## Brand Commitments

Name MayBi; parts include MayDock, MayBi Start, MayStage, MayFinder, the Spark mascot and the Naby assistant.

## Product Principles

- Propose unclear design choices and wait for "ok": one sample page first, then roll out.
- One place per setting, with the preview always in sight.
- Reuse existing components before writing new ones.
- Claude does all design and visual checks. Codex gets only non-visual routine, when the owner asks. This replaces the role split in `docs/codex-brief.md`.

## Accessibility & Inclusion

High contrast, reduced motion ("simplify effects"), keyboard navigation, screen reader announcements
(`Accessibility.Announce`) and 150% text scale must keep working.
