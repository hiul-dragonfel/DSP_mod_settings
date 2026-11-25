# DSP_mod_settings

Adds an **Installed Mods** tab to Dyson Sphere Program's own options window
(`UIOptionWindow`). The left column lists every plugin BepInEx loaded; the
right pane shows, for the selected mod:

- name, GUID, version and assembly file;
- every setting the mod registered in its BepInEx config file, grouped by
  section, with its current serialized value.

The page is **read-only**: other mods usually read their config once at startup,
so editing the value here would silently not apply.

## Origin

Extracted from `DSP_Speed_and_Consumption_Tweaks`, keeping only the part that
adds a tab to the game's options window:

| This project | Source file |
|---|---|
| `Patches/OptionWindowPatch.cs` | `Patches/ExtraOptionWindow.cs` |
| `Integration/OptionTabBuilder.cs` | `Integration/OptionTabBuilder.cs` |
| `Integration/UiFactory.cs` | `Integration/UiFactory.cs` (minus `FormatDerived`, which depended on the SCT settings registry) |
| `Integration/ModOptionsRegistry.cs` | `Integration/ModOptionsRegistry.cs` (hard-coded single page replaced by `LoadInstalledMods()`) |
| `Utils/UiProbe.cs` | `Integration/UiProbe.cs` (writes to the BepInEx logger instead of SCT's `ModLog`) |
| `Integration/InstalledModsPage.cs` | new — renders one mod's metadata and config entries |

Note that `UxAssistBridge`, `SctOptionsPage`, `Settings/*` and `Runtime/*` from
the source project are deliberately **not** extracted: they implement the SCT
mod's own UXAssist settings page, not the game-window tab.

## How the tab is injected

The window builds its tabs from a naming convention, so the patch clones the
last tab button and a vanilla content page (`content-N`), then appends to the
window's `tabButtons`, `tabTexts`, `tabTweeners` and `revertButtons` arrays.
Two invariants matter:

- `tabButtons` and `revertButtons` must keep the same length, otherwise
  `UIOptionWindow._OnRegEvent` throws on close;
- the cloned page must be the **last** child of `details`, so its sibling index
  matches the appended array index.

`SetTabIndex` is private; it is invoked through reflection, and a postfix keeps
our page visible only while our index is selected.

## Build

```bash
dotnet build                                  # Windows defaults
dotnet build -p:DspGameDir="/path/to/game"    # Linux / custom install
```

The build also stages `bin/plugin/` and copies the DLL into the game's
`BepInEx/plugins/Hiul_Dragonfel-DSP_mod_settings/`.

## Known limits

- The mod-name column is a plain panel: past ~25 loaded plugins the buttons
  run past the bottom edge (the original extraction has the same limit).
- Only the plugin's default `ConfigFile` (`BaseUnityPlugin.Config`) is shown;
  a mod that creates extra `ConfigFile` instances will not have them listed.