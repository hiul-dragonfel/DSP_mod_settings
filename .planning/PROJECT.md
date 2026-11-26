# DSP_mod_settings

## What This Is

A BepInEx mod for Dyson Sphere Program that adds an "Installed Mods" tab to the
game's own options window. It lists every loaded plugin and renders that
plugin's BepInEx config entries as editable controls, so users can inspect and
change another mod's settings without editing `.cfg` files by hand.

## Core Value

Another mod's settings must be discoverable and editable from inside the game,
without that mod writing any UI code.

## Requirements

### Validated

- ✓ Injected "Installed Mods" tab in `UIOptionWindow` — v0.2.x
- ✓ One page per loaded BepInEx plugin, built from the plugin table — v0.2.x
- ✓ Config entries auto-rendered by declared type (checkbox, slider + field,
  value cycle, text field) — v0.2.x
- ✓ Values written straight to the owning plugin's `ConfigFile` with a
  restart-to-apply banner — v0.2.x

### Active

- [ ] An explicit registration API that lets a mod declare tabs, groups, and
  typed variables instead of relying only on config-section grouping.
- [ ] Typed controls: `int`, `float`, `range(int)`, `range(float)`, `key`,
  `keyCombination`, `text`, `selection`.
- [ ] Tab buttons across the top of a mod's page; the first tab is selected
  automatically when a mod is selected.
- [ ] Groups with titles, separated by top padding.
- [ ] Config-section grouping remains the default when a mod registers nothing.

### Out of Scope

- Replacing the game's own key-binding screen — this only captures and stores
  a key/combo string for the registering mod.
- Rendering arbitrary nested hierarchies deeper than tab → group → option.
- A generic dropdown widget (selection cycles, matching existing behaviour).

## Context

- Target: DSP `UIOptionWindow`, Unity 2018-era uGUI, BepInEx 5, .NET Framework
  4.7.2, C# 7.3.
- The mod's UI is built from scratch (`UiFactory`) using metrics and tints
  adopted from the vanilla page; no vanilla widget is cloned for content.
- The source project `DSP_Speed_and_Consumption_Tweaks` shows the house style:
  small sealed data holders, defensive reflection, no LINQ in hot paths.
- The game reads input through `UnityEngine.Input` (`Input.GetKey`,
  `KeyCode`), so key capture polls `KeyCode` values while a control is armed.

## Constraints

- **Tech stack**: `net472`, `LangVersion 7.3`, BepInEx 5 + Harmony.
- **Compatibility**: must not break the existing config-derived page.
- **No new dependencies**: the public API may reference BepInEx configuration
  types but nothing else.
- **UI safety**: all layout is absolute-positioned; a page reports the vertical
  space it used so the scroll content can be sized.

## Key Decisions

| Decision | Rationale | Outcome |
|----------|-----------|---------|
| Public registration API keyed by plugin GUID | The page already knows each plugin's GUID; keying avoids assembly coupling | — Pending |
| Explicit registrations are additive; config grouping stays the default | Existing mods must keep working untouched | — Pending |
| Selection cycles values instead of a dropdown | Reuses the existing cycle control and its proven layout | — Pending |
| Key capture polls `Input` while armed | Works for every Unity `KeyCode` without a custom input stack | — Pending |

---
*Last updated: 2026-11-26 after GSD bootstrap*
