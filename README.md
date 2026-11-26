# DSP_mod_settings

Adds an **Installed Mods** tab to Dyson Sphere Program's own options window
(`UIOptionWindow`). The left column lists every plugin BepInEx loaded; the
right pane shows, for the selected mod:

- name, GUID, version and assembly file;
- every setting the mod registered in its BepInEx config file, grouped by
  section, **editable in place** (checkbox, key/shortcut capture, game
  dropdown, slider + field, or text field depending on the declared type);
- a numeric or string setting whose name contains `id`/`ids` (`ItemId`,
  `Ids`, `item_id`, ...) renders as a button that opens a modal item
  selector: one row per item with its icon, name and a vanilla checkbox
  (exclusive for a single id, multiple for a plural name or an existing
  comma-separated value), plus a direct ID field and Apply/Cancel.
  Items are grouped by category, clicking a row toggles it, and the Search
  field filters item names live.

A fixed banner above the list states that changes are written to the `.cfg`
immediately but need a **game restart** to take effect — most mods read their
config once at startup.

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
| `Integration/InstalledModsPage.cs` | new — renders one mod's metadata and its editable config entries |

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

## Explicit registration API

A mod can opt in to a deliberate layout instead of letting its BepInEx config
file decide what is shown. It declares **tabs**, **groups** inside each tab and
**typed options** inside each group, all from its own `Awake`. The API is
optional: a mod that registers nothing keeps the config-section page described
at the top of this README, unchanged.

### Consuming it

Reference `DSP_mod_settings.dll` at compile time **and** declare a BepInDependency
on this mod, so BepInEx loads and orders this assembly first:

```csharp
[BepInPlugin("com.example.mymod", "My Mod", "1.0.0")]
[BepInDependency(ManifesteInfos.GUID)]
public class MyPlugin : BaseUnityPlugin
{
    private int Speed = 10;
    private float Gravity = 9.8f;
    private string Mode = "Classic";
    private string SprintKey = "LeftShift";
    private string BoostCombo = "Ctrl+B";

    private void Awake()
    {
        ModSettingsApi
            .RegisterTab(Info.Metadata.GUID, "Gameplay", 0)
            .Group("Movement", 0)
            .Int("Speed", delegate { return Speed; }, delegate (int value) { Speed = value; })
            .FloatRange("Gravity", delegate { return Gravity; }, delegate (float value) { Gravity = value; }, 0f, 10f)
            .Selection("Mode", delegate { return Mode; }, delegate (string value) { Mode = value; },
                new[] { "Classic", "Fast" })
            .Key("Sprint", delegate { return SprintKey; }, delegate (string value) { SprintKey = value; })
            .KeyCombination("Boost", delegate { return BoostCombo; }, delegate (string value) { BoostCombo = value; });
    }
}
```

A compile-time reference without `[BepInDependency]` is a load-order hazard: the
type is only resolvable once this assembly is loaded. `RegisterTab` never returns
null; a bad GUID or title logs a warning and yields an inert handle, so the
chain above cannot throw inside another mod's plugin load.

### The eight option kinds

| Kind | Method | Control | Value type | Stored as |
|---|---|---|---|---|
| `int` | `Int` | numeric field | `int` | number |
| `float` | `Float` | numeric field | `float` | number |
| `range(int)` | `IntRange` | slider + field, whole numbers | `int` | number, clamped to the range |
| `range(float)` | `FloatRange` | slider + field | `float` | number, clamped to the range |
| `text` | `Text` | free-text field, written on end-edit | `string` | the text |
| `selection` | `Selection` | the game's ComboBox (dropdown) | `string` | one entry of the array |
| `key` | `Key` | capture button | `string` | `UnityEngine.KeyCode` name |
| `keyCombination` | `KeyCombination` | capture button | `string` | modifier prefix + `KeyCode` name |

### Stored string formats

The consuming mod parses these; nothing else is written.

- **Key** — the `UnityEngine.KeyCode` name: `F5`, `Space`, `Alpha1`.
- **KeyCombination** — zero or more of `Ctrl`, `Alt`, `Shift` in that order,
  joined with `+`, followed by the `KeyCode` name: `Ctrl+A`, `Ctrl+Shift+F5`.
- An empty or null current value is displayed as an em dash (`—`).
- `Escape` cancels a capture without writing.

### Idempotency and ordering

- Registering the same tab title for the same GUID, the same group title inside
  a tab, or the same option label inside a group reuses or replaces that entry,
  so a repeated `Awake` cannot duplicate the page.
- Tabs and groups are ordered by their `order` argument, then by registration
  sequence.
- The lowest-order tab is selected first. The registry is read when a mod's page
  is built, so a registration made after the window has opened shows up the next
  time that mod's page is built.

### Known limits

- Capturing a key still delivers that keystroke to the game for that frame.
- The config-file page remains the only view for a mod that registers nothing.

## Build

```bash
dotnet build                                  # Windows defaults
dotnet build -p:DspGameDir="/path/to/game"    # Linux / custom install
```

The build writes a Thunderstore/Gale package to `bin/DSP_mod_settings.zip`:

```
manifest.json
icon.png
README.md
plugins/DSP_mod_settings.dll
```

Gale reads the manifest at the zip root and maps `plugins/*` to
`BepInEx/plugins/<manifest name>/`, so the installed layout is
`BepInEx/plugins/DSP_mod_settings/`.

## Install through Gale

Gale does not scan `BepInEx/plugins`: it lists what its own database says was
installed. A DLL copied by hand therefore loads in-game but stays invisible in
the UI. Install the package instead:

- GUI: profile **hiul** → *Install from file* → `bin/DSP_mod_settings.zip`, or
  drag the zip onto the window;
- CLI, with Gale closed:

  ```bash
  gale -g dyson-sphere-program -p hiul -i bin/DSP_mod_settings.zip
  ```

  (`--no-gui` exits before the asynchronous import finishes on 1.17.0, so let
  the window open; it is safe to close once the mod appears.)

Remove any hand-copied `BepInEx/plugins/DSP_mod_settings/` first: Gale creates
hard links and does not override existing files.

Do **not** copy the DLL into a Gale-managed profile (the old `PostBuild` did):
Gale hard-links profile files to its cache, so overwriting the profile copy also
overwrites the cached package. If you need the old hot-deploy loop for
iteration, pass `-p:DeployToProfile=true` and reinstall through Gale
afterwards.

`manifest.json` must stay in sync with `ManifesteInfos.cs`: Gale and Thunderstore
read the version from the manifest, the plugin attributes from the code.

## Known limits

- The mod-name column is a plain panel: past ~25 loaded plugins the buttons
  run past the bottom edge (the original extraction has the same limit).
- Only the plugin's default `ConfigFile` (`BaseUnityPlugin.Config`) is shown;
  a mod that creates extra `ConfigFile` instances will not have them listed.
- CommonAPI's custom key binds (`BepInEx/config/CommonAPI/keybinds`) are not
  BepInEx config entries; they are not listed. Ordinary `KeyCode` and
  `KeyboardShortcut` entries are, and render as capture buttons.
- `selection` rows clone the first page's topmost `ComboBox` (Video
  Resolution) as the template, so the button and popup keep the vanilla
  200x30 geometry; if it cannot be found, they fall back to a cycle button.