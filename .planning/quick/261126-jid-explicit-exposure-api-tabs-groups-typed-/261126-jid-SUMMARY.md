---
phase: quick
plan: 261126-jid
subsystem: explicit-exposure-api
tags: [api, ui, tabs, typed-options, key-capture]
requires:
  - existing options-window tab injection (Patches/OptionWindowPatch.cs)
  - InstalledModsPage geometry and config-derived page
provides:
  - public ModSettingsApi.RegisterTab with TabHandle/GroupHandle
  - per-GUID tab/group/typed-option storage
  - registered tab strip, group area and typed row renderers
  - UnityEngine.Input key capture component
affects:
  - Integration/InstalledModsPage.cs (GUID branch before the config path)
  - Integration/OptionTabBuilder.cs (shared Padding constant)
tech-stack:
  added: []
  patterns:
    - explicit opt-in registration keyed by plugin GUID
    - detach-then-destroy container clearing
    - foreign delegate calls confined to try/catch Try* methods
key-files:
  created:
    - Api/ModSettingsApi.cs
    - Integration/RegistrationRegistry.cs
    - Integration/RegisteredPage.cs
    - Integration/TypedRows.cs
    - Integration/KeyCaptureBehaviour.cs
  modified:
    - Integration/InstalledModsPage.cs
    - Integration/OptionTabBuilder.cs
    - DSP_mod_settings.csproj
    - README.md
decisions:
  - Registered pages are keyed by plugin GUID and take precedence over the config page only when at least one tab exists.
  - Tab/group entries are reused by title and options replaced by label, making a repeated Awake idempotent.
  - Key capture is a component on the row button so page destruction disarms it.
metrics:
  duration: 3m41s
  tasks: 3
  commits: 3
  files_changed: 9
completed: 2026-11-26T13:12:20Z
status: complete
actuals:
  tokens: 15404
  tasks: 3
  commits: 3
  plan_head_before: 5b1f95ba2c12fb97d3a250a0742998d7c0e3403f
  plan_head_after: 60f50af5c9a17fd7f5701c76dd774cad96c7113a
---

# Phase quick Plan 261126-jid: Explicit exposure API (tabs, groups, typed options) Summary

Opt-in registration API letting another mod declare tabs, groups and eight kinds of typed options from its Awake, while mods that register nothing render the existing config-section page unchanged.

## What Was Built

- **`Api/ModSettingsApi.cs`** — public `ModSettingsApi.RegisterTab` plus fluent `TabHandle`/`GroupHandle`. Registration is null-safe: invalid calls log and yield inert handles, so a consumer's `RegisterTab(...).Group(...)` chain cannot throw during plugin load. All eight option methods validate label/get/set, copy the selection array, and normalise reversed or empty ranges.
- **`Integration/RegistrationRegistry.cs`** — per-GUID store of tabs → groups → options, sorted at insert by `(order, sequence)`. `RegisteredOption.TryReadNumber/TryReadText/TryWriteNumber/TryWriteText` are the only places a foreign delegate runs, each in try/catch with a logged fallback. Int kinds round with `MidpointRounding.AwayFromZero`.
- **`Integration/RegisteredPage.cs`** — 30 px tab strip with wrap at `PageWidth`, a pure-layout group container, `ShowTab` that clears by detach-then-destroy, renders groups, re-tints the active tab and resizes the scroll content to the same formula `OptionTabBuilder.Select` uses. Click handlers carry the owner mod and bail if the page has been replaced.
- **`Integration/TypedRows.cs`** — one renderer per kind returning its vertical space: numeric field, slider + field (whole numbers for int ranges), free-text end-edit field, cycling selection button, and a shared key/keyCombination capture button. A private `_syncing` flag prevents slider↔field write-back loops; an unknown future kind falls back to a muted label.
- **`Integration/KeyCaptureBehaviour.cs`** — `MonoBehaviour` attached to the row button. Polls `UnityEngine.Input` only while armed, skips the arming frame, cancels on Escape, skips modifiers when picking the key, prefixes `Ctrl`/`Alt`/`Shift` in that order for combinations, writes once, and disarms in `OnDestroy` (clearing the single armed static reference).
- **`Integration/InstalledModsPage.cs`** — a GUID branch after the metadata rows, before `ReadEntries`; constants and `TryParse`/`FormatNumber`/`ShowNumber` widened from private to internal. No legacy row renderer changed.
- **`Integration/OptionTabBuilder.cs`** — `Padding` widened to `internal const`.
- **`README.md`** — "Explicit registration API" section: opting in, `[BepInDependency]` requirement, worked example, eight-kind table, stored `Key`/`KeyCombination` formats, idempotency/ordering and known limits.

## Verification

- `dotnet build` — 0 warnings, 0 errors (run after each task and after the README edit).
- `grep "RegisteredPage.Build" Integration/InstalledModsPage.cs` — branch present at line 72.
- `grep "internal const float Padding" Integration/OptionTabBuilder.cs` — present.
- `grep OnDestroy|TryWriteText|Escape Integration/KeyCaptureBehaviour.cs` — all present.
- `grep ModSettingsApi|KeyCombination README.md` — documentation present.
- Diff audit of `InstalledModsPage.cs` against the plan base (`5b1f95b`): only the GUID branch and private→internal visibility changes; `BoolRow`, `RangedRow`, `NumberRow`, `CycleRow`, `TextRow`, `EntryRow`, `CompareEntries`, `Write`, `GetOptions`, `TryGetRange`, `ToDisplay` and `Serialized` are untouched.

## Deviations from Plan

### Auto-fixed Issues

**1. [Rule 3 - Blocking] Added a `UnityEngine.InputLegacyModule` reference**
- **Found during:** Task 2
- **Issue:** `UnityEngine.Input` lives in `UnityEngine.InputLegacyModule.dll`, which the csproj did not reference; key capture did not compile.
- **Fix:** Added a `<Reference Include="UnityEngine.InputLegacyModule">` pointing at the game's Managed folder, alongside the existing Unity module references. No package was added, and no other csproj property changed.
- **Files modified:** `DSP_mod_settings.csproj`
- **Commit:** 8f7be43

## Known Stubs

None.

## Threat Flags

None — the new surface is the intended registration API and the in-page key polling, both covered by the plan's threat model.

## Self-Check: PASSED
