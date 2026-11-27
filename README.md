# DSP_mod_settings

Adds an **Installed Mods** tab to Dyson Sphere Program's own options window, so
you can see which BepInEx plugins are loaded and change their settings without
editing `BepInEx/config` files by hand.

## What you get

- **Every loaded plugin in one list.** Pick a mod on the left; its name, GUID,
  version and assembly file appear on the right.
- **Its settings, ready to edit.** Entries from the mod's BepInEx config file are
  grouped by section and use the matching control: checkbox for true/false, a
  capture button for keybinds, the game's dropdown for choices, a slider with a
  field for ranges, a text field for free text.
- **Item pickers for item ids.** A setting whose name contains `id`/`ids`
  (`ItemId`, `Ids`, `item_id`, …) gets a button that opens an item selector: one
  row per item with icon and name, grouped by category, with live search.
  Single-id settings take one item, plural ones take several, comma-separated.
- **Saved immediately, applied on restart.** Edits are written to the mod's
  `.cfg` right away. Most mods read their config once at startup, so a banner
  reminds you to restart the game.

## Using it

1. Open the game's **Options** window.
2. Select the **Installed Mods** tab (the last one).
3. Choose a mod in the left column and edit its settings on the right.

## Notes

- Only the plugin's default BepInEx config file is shown; a mod that creates
  extra config files will not have them listed.
- CommonAPI custom key bindings are not BepInEx config entries and are not
  listed. Ordinary key and key-combination entries are.
- With more than ~25 loaded plugins the name column runs past the bottom edge.

## Installation

Install through Gale or another Thunderstore-compatible mod manager. BepInEx is
the only dependency.

## For mod authors

A mod can declare its own tabs, groups and typed options instead of relying on
its config file. The registration API, build instructions and packaging notes
live in `DEVELOPMENT.md` in the project repository.

## AI disclosure

This mod was written with heavy use of AI coding assistants: most of its code and
documentation was produced by them, working from the author's specifications and
reviewed by the author before release. Expect AI-typical rough edges; bug reports
are welcome.

## License

MIT — see [LICENCE.md](LICENCE.md).
