---
phase: quick
plan: 261126-u7y
subsystem: options-ui
tags: [ui, layout]
requires:
  - options-tab shell (Integration/OptionTabBuilder.cs)
provides:
  - a 290px-wide left nav column in the Installed Mods tab
affects:
  - Integration/OptionTabBuilder.cs (LeftWidth constant only)
tech-stack:
  added: []
  patterns:
    - one layout constant drives nav panel, nav rows, banner offset and scroll width
key-files:
  created: []
  modified:
    - Integration/OptionTabBuilder.cs
decisions:
  - Left the derived geometry untouched; scrollWidth, the banner x and the narrow-page fallback all read LeftWidth, so they follow the change.
metrics:
  duration: 1m
status: complete
---

# Quick task 261126-u7y — widen the left nav column

## What changed

`OptionTabBuilder.LeftWidth` went from `190f` to `290f`. That single constant
feeds every left-column measurement in the tab shell, so the whole layout
follows without further edits:

| Element | Before | After |
|---|---|---|
| Nav panel width | 190px | 290px |
| Banner x / scroll view x | 208px | 308px |
| Scroll view width (1200px page) | 984px | 884px |

The `width < LeftWidth + Gutter + 200f` fallback still only fires for genuinely
narrow pages (now below 508px instead of 408px); the vanilla page is 1200px, so
nothing changes there. `InstalledModsPage.PageWidth` is 760px and still fits
inside the narrower scroll view.

## Verification

- `dotnet build DSP_mod_settings.csproj` — succeeded, 0 warnings, 0 errors.
- `git diff` limited to a single line in `Integration/OptionTabBuilder.cs`.
- Build repackaged `bin/DSP_mod_settings.zip` with the new DLL.

## Deviations from plan

None.

## Not done (by design)

The DLL was **not** copied into the Gale profile: the csproj documents that
overwriting a Gale-managed profile copy also overwrites its hard-linked cache
entry. Install `bin/DSP_mod_settings.zip` through Gale instead.
