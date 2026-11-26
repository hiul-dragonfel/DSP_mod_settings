---
phase: quick
plan: 261126-jid
type: execute
wave: 1
depends_on: []
files_modified:
  - Api/ModSettingsApi.cs
  - Integration/RegistrationRegistry.cs
  - Integration/RegisteredPage.cs
  - Integration/TypedRows.cs
  - Integration/KeyCaptureBehaviour.cs
  - Integration/InstalledModsPage.cs
  - Integration/OptionTabBuilder.cs
  - README.md
autonomous: true
requirements:
  - R1-registration-api
  - R2-control-types
  - R3-legacy-default
  - R4-tabs
  - R5-groups
  - R6-key-capture
  - R7-no-regression
  - R8-readme

estimate:
  tokens: 65000
  raw_tokens: 40000
  tasks: 3
  confidence: low

must_haves:
  truths:
    - A mod that registers a tab sees a tab strip under its metadata and the groups of its lowest-order tab rendered; clicking another tab swaps only the group area.
    - A mod that registers nothing renders exactly today's config-section page (checkbox, slider + field, cycle, text) with no extra row.
    - Every registered group shows a bold title, and every group except the first is preceded by a gap of top padding.
    - All eight kinds write through the registered setter; key and keyCombination store a string produced from the captured KeyCode.
    - Selecting another mod, or switching tabs, destroys the key-capture object so nothing keeps polling Input afterwards.
  artifacts:
    - path: Api/ModSettingsApi.cs
      provides: public ModSettingsApi.RegisterTab plus the public TabHandle and GroupHandle fluent surface
    - path: Integration/RegistrationRegistry.cs
      provides: internal per-GUID store of tabs, groups and typed options, sorted by (order, registration sequence)
    - path: Integration/RegisteredPage.cs
      provides: tab button strip, group area container, tab switching and scroll-content reflow
    - path: Integration/TypedRows.cs
      provides: one row renderer per option kind, returning the vertical space used
    - path: Integration/KeyCaptureBehaviour.cs
      provides: MonoBehaviour that polls Input while armed and disarms on destroy
    - path: README.md
      provides: public API documentation, the eight types and the stored string formats
  key_links:
    - from: Integration/InstalledModsPage.cs
      to: Integration/RegistrationRegistry.cs
      via: "TryGet(info.Metadata.GUID) branch placed after the metadata rows and before ReadEntries"
    - from: Integration/InstalledModsPage.cs
      to: Integration/RegisteredPage.cs
      via: "RegisteredPage.Build(parent, registered, y) returns the same vertical-space contract used by the legacy path"
    - from: Integration/RegisteredPage.cs
      to: Integration/OptionTabBuilder.cs
      via: "OptionTabBuilder.Padding reused to resize the scroll content after a tab click"
    - from: Integration/TypedRows.cs
      to: Integration/KeyCaptureBehaviour.cs
      via: "Arm(option, combination, caption) attached to the row button GameObject"
    - from: Integration/KeyCaptureBehaviour.cs
      to: Integration/RegistrationRegistry.cs
      via: "RegisteredOption.TryWriteText on capture, and OnDestroy disarm so no Update survives the page"
---

<objective>
Add an explicit, opt-in registration API for other mods: a mod declares tabs, groups inside each tab, and typed options inside each group. Registering mods get a tab strip at the top of the right pane; non-registering mods keep the current config-section page byte-for-byte. Options carry one of eight kinds (int, float, range int, range float, text, selection, key, keyCombination), each rendered with a control that writes through the mod's own setter.

Purpose: today the page can only show what happens to be in a mod's BepInEx config file, in section order, with an auto-detected widget. A mod that keeps its settings in its own store, or wants a deliberate layout, has no way in. This gives it one, without touching the default path.
Output: `Api/ModSettingsApi.cs` (public API), `Integration/RegistrationRegistry.cs` (storage), `Integration/RegisteredPage.cs` (tabs + groups), `Integration/TypedRows.cs` (typed controls), `Integration/KeyCaptureBehaviour.cs` (key polling), a two-line branch in `InstalledModsPage`, a visibility tweak in `OptionTabBuilder`, and README documentation.
</objective>

<execution_context>
@/home/hiul/.config/opencode/gsd-core/workflows/execute-plan.md
@/home/hiul/.config/opencode/gsd-core/templates/summary.md
</execution_context>

<context>
@.planning/STATE.md
@.planning/PROJECT.md
@README.md
@Integration/InstalledModsPage.cs
@Integration/OptionTabBuilder.cs
@Integration/UiFactory.cs
@Integration/ModOptionsRegistry.cs
@Patches/OptionWindowPatch.cs
</context>

<design_constraints>
Fixed by the existing code; do not re-litigate while executing.

- net472, LangVersion 7.3. No new package references, no test project. `LangVersion 7.3` means no `readonly struct`, no tuples in public signatures, no `out var` in some positions — plain C# 7.0 constructs are fine.
- Every rendered rect is absolute-positioned with a top-left origin: `UiFactory.Rect` sets `anchorMin/Max = (0,1)`, `pivot = (0,1)`, `anchoredPosition = (x, -y)`. A child's `y` is its distance from its parent's top edge.
- `InstalledModsPage.Build` and `ModPage.Build` both return the vertical pixels used; `OptionTabBuilder.Select` turns that into `content.sizeDelta.y`. The new path must honour the same contract, including when a tab is clicked later.
- `OptionTabBuilder.Select` empties the scroll content by detaching each child and then destroying it, because Unity defers Destroy to the end of the frame. Any code that clears a container must use the same detach-then-destroy order.
- House style: sealed internal data holders, no LINQ in per-frame code, try/catch around reflection and around any write. Every delegate that comes from another mod is untrusted code and must be called inside try/catch.
- The game reads input through `UnityEngine.Input` / `KeyCode`; there is no input-stack to hook.
- `ManifesteInfos.GUID` is already `public const string` = `com.hiul.DSP_mod_settings`, so other mods can cite it and the page can key on `info.Metadata.GUID`.
</design_constraints>

<tasks>

<task type="tracer">
  <name>Task 1: End-to-end slice — register a tab, render its first tab's groups with numeric rows</name>
  <files>Api/ModSettingsApi.cs, Integration/RegistrationRegistry.cs, Integration/RegisteredPage.cs, Integration/TypedRows.cs, Integration/InstalledModsPage.cs, Integration/OptionTabBuilder.cs</files>
  <action>
Wire ONE path through every layer: a mod calls the public API at Awake, the registry stores tab → group → option, the page branches on the GUID, the tab strip renders, the first tab's groups render with the four numeric kinds, and a tab click swaps the group area and reflows the scroll content. The full eight-method API surface is written in this task so Task 2 only has to add renderers, not API.

Create Api/ModSettingsApi.cs holding three public types in namespace DSP_Mod_Settings (one file keeps the fluent surface together; this is the only file other mods need to look at):

- public static class ModSettingsApi with one method: RegisterTab(string modGuid, string title, int order = 0) returning TabHandle. It must NEVER return null: on a null/empty modGuid or title, log a warning through the plugin Log and return a TabHandle constructed with a null target, whose Group() yields an inert GroupHandle. That matters because callers write RegisterTab(...).Group(...) in their Awake and a null return would throw inside another mod's plugin load.
- public sealed class TabHandle: internal field holding the internal RegisteredTab (internal member of a public type may use an internal type), internal constructor, a Title getter returning empty string when the target is null, and Group(string title, int order = 0) returning a GroupHandle. Duplicate handling lives in the registry, not here.
- public sealed class GroupHandle: internal RegisteredGroup field, and the eight methods Int, Float, IntRange, FloatRange, Text, Selection, Key, KeyCombination, each returning this for chaining. Signatures: Int(string label, Func<int> get, Action<int> set); Float(string label, Func<float> get, Action<float> set); IntRange(string label, Func<int> get, Action<int> set, int min, int max); FloatRange(string label, Func<float> get, Action<float> set, float min, float max); Text(string label, Func<string> get, Action<string> set); Selection(string label, Func<string> get, Action<string> set, string[] options); Key(string label, Func<string> get, Action<string> set); KeyCombination(string label, Func<string> get, Action<string> set). Each validates a non-empty label and non-null get/set (warn and return this on failure, never throw), defers to the registry to store or replace the option, and returns this. Selection copies the options array so a caller mutating its own array later cannot change the page. IntRange/FloatRange normalise a reversed or empty range (swap min/max, and widen by one when max <= min).

Create Integration/RegistrationRegistry.cs, internal static, mirroring ModOptionsRegistry's shape. Nest the data holders: OptionKind enum (Int, Float, IntRange, FloatRange, Text, Selection, Key, KeyCombination); RegisteredOption (Kind, Label, Sequence, GetNumber Func<float>, SetNumber Action<float>, Min, Max, Whole, GetText Func<string>, SetText Action<string>, Options string[], plus TryReadNumber(out float), TryReadText(out string), TryWriteNumber(float), TryWriteText(string) — those four are the ONLY places the foreign delegates are invoked, each in try/catch logging a warning with the label and continuing with a fallback, so no third-party getter or setter can break a page build); RegisteredGroup (Title, Order, Sequence, List<RegisteredOption> Options, Find by label); RegisteredTab (Title, Order, Sequence, List<RegisteredGroup> Groups, Find by title); RegisteredMod (Guid, List<RegisteredTab> Tabs). For int kinds wrap the caller's Func<int>/Action<int> so the registry stores Func<float>/Action<float> and rounds with MidpointRounding.AwayFromZero, so typing 3.6 and dragging the slider to 3.6 both store 4. Keep every list sorted at insert time by (Order, Sequence): tabs per mod, groups per tab, options per group. Registry entry points: GetOrCreateTab(guid, title, order) reusing an existing tab with the same title for that GUID (this is the idempotency guarantee), GetOrCreateGroup(tab, title, order) likewise per tab, SetOption(group, option) replacing the entry with the same label in place (keeping its slot) or appending, and TryGet(guid, out RegisteredMod) returning false when the GUID registered nothing. Registration happens on the main thread at Awake and rendering on the main thread, so no locking; instead every renderer copies the list it walks (new List from the live list) before iterating, the same defensive pattern ReadEntries already uses. Never throw out of a registry method.

Create Integration/RegisteredPage.cs, internal static. Constants: TabHeight 30f, TabGap 6f, TabRowHeight 36f, AreaGap 6f, GroupGap 18f, GroupTitleHeight 24f, MinSurface 100f, plus a small muted message row height. Statics reset at the top of every Build: the scroll content rect, the group-area rect, the RegisteredMod, the tab button array, the active index, the area top and the last area height.

Build(RectTransform parent, RegisteredMod mod, float y): store parent and mod; copy mod.Tabs; when empty, draw a muted label and return y + RowHeight. Lay the tab buttons out left to right at y with width Mathf.Clamp(28f + title.Length * 8f, 90f, 200f), TabGap between them, wrapping to a second row of TabRowHeight when the next button would pass InstalledModsPage.PageWidth; an even share of the width per button is acceptable too, but the row count must be computed before the area top. Create each with UiFactory.Button, keep them in the static array, and register a click that calls ShowTab with the captured index. Compute areaTop = y + rowCount * TabRowHeight + AreaGap, create the container with UiFactory.Panel(parent, "tab-groups", 0f, areaTop, InstalledModsPage.PageWidth, 0f, false) — no background, it is a pure layout parent — then call ShowTab(0) and return areaTop + the stored area height.

ShowTab(int index): return immediately when the stored area rect is null (Unity's fake-null catches a destroyed page); clear the container with the detach-then-destroy loop; RenderGroups into it; set the container's sizeDelta height to the returned height; then resize the scroll content to new Vector2(0f, Mathf.Max(areaTop + height + OptionTabBuilder.Padding * 2f, MinSurface)), which is exactly what OptionTabBuilder.Select would have set; finally re-tint each tab button's targetGraphic Image to UiFactory.ButtonActiveColor for the selected index and UiFactory.ButtonColor for the rest (the same mechanism OptionTabBuilder.Highlight uses). Guard against a click arriving from a page that has since been replaced: compare the stored RegisteredMod against the one captured when the button was built, and bail out when they differ.

RenderGroups(RectTransform parent, RegisteredTab tab): y = 0; for each group at index i, add GroupGap when i > 0, draw the title with UiFactory.Label(parent, text, 0f, y, PageWidth, 18, true, UiFactory.TextColor), advance GroupTitleHeight, then for each option call TypedRows.Row(parent, option, y) and add the returned height. An empty tab draws a muted message and returns its height. Return y.

Create Integration/TypedRows.cs, internal static, with `internal static float Row(Transform parent, RegistrationRegistry.RegisteredOption option, float y)` switching on option.Kind. In this task implement the four numeric kinds and, for any kind not yet handled, a muted one-line label naming the kind (Task 2 replaces that fallback; it must exist so a Key option registered after Task 1 cannot crash the page). Numeric rows reuse the InstalledModsPage geometry: label at 16f with LabelWidth, field at ControlX with FieldWidth; ranged kinds additionally get UiFactory.Slider at ControlX with ControlWidth and the field at ControlX + ControlWidth + 12f, wholeNumbers true for IntRange. Heights: RowHeight for plain, SliderRowHeight for ranged. Reads and writes go only through TryReadNumber/TryWriteNumber, are clamped to Min/Max, and on end-edit parse failures restore the last readable value and log a warning. Use a private static syncing flag in this class (the legacy page's flag guards a different control set; the two never render on the same page because the GUID branch is exclusive) so the slider-to-field write-back does not feed a second set through.

Edit Integration/InstalledModsPage.cs: after the metadata rows and the `y += 8f`, insert the branch that calls RegistrationRegistry.TryGet(info.Metadata.GUID, out registered) and, when it returns true with at least one tab, returns RegisteredPage.Build(parent, registered, y). Place it before ReadEntries so a registering mod with an empty config never shows the "no setting" message. Change the constants TypedRows and RegisteredPage need from private to internal const (PageWidth, RowHeight, SliderRowHeight, LabelWidth, ControlX, ControlWidth, FieldWidth, TextFieldWidth) and make TryParse, FormatNumber and ShowNumber internal static. Do not touch any row renderer, the sort, Write, ToDisplay, Serialized, GetOptions or TryGetRange: the legacy path must stay identical (R3, R7).

Edit Integration/OptionTabBuilder.cs: change `private const float Padding = 8f` to `internal const float Padding = 8f` with a one-line comment that the registered page reuses it to reflow the scroll content after a tab click. Nothing else in that file changes.
  </action>
  <verify>
    <automated>dotnet build</automated>
    <automated>grep -n "RegisteredPage.Build" Integration/InstalledModsPage.cs</automated>
    <automated>grep -n "internal const float Padding" Integration/OptionTabBuilder.cs</automated>
  </verify>
  <done>R1, R3, R4 (tab strip + first tab + click swap), R5 (group titles + padding) and the numeric half of R2 are implemented; `dotnet build` reports 0 errors and 0 warnings; the GUID branch sits before ReadEntries and the legacy methods are unchanged; tab clicks resize the scroll content to the same formula OptionTabBuilder uses.</done>
</task>

<task type="auto">
  <name>Task 2: Text, selection, key and keyCombination rows, with key-capture cleanup</name>
  <files>Integration/TypedRows.cs, Integration/KeyCaptureBehaviour.cs</files>
  <action>
Replace the "kind not handled" fallback in Integration/TypedRows.cs with the remaining four renderers, and add the input-polling component.

Text: UiFactory.TextField at ControlX with TextFieldWidth and the current value from TryReadText (empty when unreadable); on end-edit call TryWriteText with the raw text, then re-read and write the normalised value back into the field.

Selection: reuse the cycle control exactly as CycleRow does — UiFactory.Button at ControlX with ControlWidth showing the current value, and on click find the current value in option.Options with OrdinalIgnoreCase, take the next entry modulo length (index -1 means start at 0), call TryWriteText, then set the caption from a fresh TryReadText. An empty or null options array draws a muted label instead. Selection values are strings, not config entries, so nothing here touches ConfigEntryBase.

Key and KeyCombination share one row: a button showing the current string, or an em dash when TryReadText returns null or empty, plus a KeyCaptureBehaviour attached to that SAME button GameObject. Click calls Arm(option, combination: Kind == KeyCombination, caption). Both return RowHeight.

Create Integration/KeyCaptureBehaviour.cs, internal sealed, deriving from MonoBehaviour. Fields: a static self-reference to the single armed instance, a lazily built static KeyCode[] from Enum.GetValues(typeof(KeyCode)) filtered to drop KeyCode.None (built with a for loop, no LINQ), the target RegisteredOption, the caption Text, an armed flag, a combination flag and the frame the control was armed on.

Arm(RegisteredOption option, bool combination, Text caption) cancels any other armed instance first, stores the target, records Time.frameCount, and sets the caption to "Press a key... (Esc cancels)". Update() returns immediately unless armed. This is the exact risk to handle: a MonoBehaviour that keeps running after its page is destroyed would keep polling Input and could steal or write keystrokes for the rest of the session, so the component must live on the row button (destroyed with the page by OptionTabBuilder.Select) and must never be attached to the plugin GameObject or any scene-persistent object. Concretely: skip polling while Time.frameCount == the armed frame (the click that armed the control also registers as a key/mouse event and would otherwise be captured instantly); require Input.anyKeyDown; treat KeyCode.Escape as cancel with no write; scan the cached KeyCode array for the first Input.GetKeyDown hit; for a combination, skip modifier keys (LeftControl, RightControl, LeftShift, RightShift, LeftAlt, RightAlt, LeftCommand, RightCommand) so the real key is the one captured, and prefix the result with Ctrl, Alt, Shift in that order for whichever of Input.GetKey(LeftControl/RightControl), GetKey(LeftAlt/RightAlt), GetKey(LeftShift/RightShift) is true; for a plain key store key.ToString(). Write once through option.TryWriteText, refresh the caption from a fresh TryReadText (em dash when empty), then disarm. Every path that touches the caption checks it for null first, because Unity defers Destroy to the end of the frame and one final Update can run after the page starts tearing down.

OnDestroy must call the same cancel routine: clear the armed flag, null the option and caption, and clear the static active reference when it is this instance — that is the required cleanup, and it is what guarantees no polling survives a mod switch or a tab switch. The cancel routine restores the button caption from the option's current value only when the caption is still alive.

Do not add temporary logging that runs per frame; a single Log.LogInfo when a capture lands is enough.
  </action>
  <verify>
    <automated>dotnet build</automated>
    <automated>grep -n "OnDestroy" Integration/KeyCaptureBehaviour.cs</automated>
    <automated>grep -n "TryWriteText" Integration/KeyCaptureBehaviour.cs</automated>
    <automated>grep -n "Escape" Integration/KeyCaptureBehaviour.cs</automated>
  </verify>
  <done>R2 is complete (all eight kinds render and write through their setter); R6 is met, with a single keystroke stored as a KeyCode name and a combination stored as Ctrl+Alt+Shift+KeyCode name in that order; the capture component disarms in OnDestroy, ignores the arming click's own frame, cancels on Escape, and only one instance can be armed at a time; `dotnet build` is clean.</done>
</task>

<task type="auto">
  <name>Task 3: Document the API in README and audit the legacy path</name>
  <files>README.md</files>
  <action>
Add a section to README.md, after "How the tab is injected", titled "Explicit registration API". It must cover:

- Who it is for and that it is optional: a mod that registers nothing keeps the config-section grouping described at the top of the README.
- How to consume it: reference DSP_mod_settings.dll at compile time and declare [BepInDependency(ManifesteInfos.GUID)] so BepInEx loads and orders this mod first; a compile-time reference without that attribute is a load-order hazard because the type is only resolvable once this assembly is loaded.
- A short worked example: call ModSettingsApi.RegisterTab(ManifesteInfos.GUID own GUID, "Gameplay", 0).Group("Movement", 0) then chain Int/Float/IntRange/FloatRange/Text/Selection/Key/KeyCombination, all in the consuming plugin's Awake. Use the register call in a form that survives a null-safe chain.
- A table of the eight types: kind, control, value type, what gets stored. Int and Float are plain numeric fields; the ranged variants add a slider and clamp; Text is a free-text field written on end-edit; Selection cycles the supplied string array; Key and KeyCombination use the capture button.
- The stored string formats, which the consuming mod parses: Key is the UnityEngine.KeyCode name (F5, Space, Alpha1); KeyCombination is zero or more of Ctrl, Alt, Shift in that order, joined with '+', followed by the KeyCode name (Ctrl+A, Ctrl+Shift+F5). An empty or null current value is displayed as an em dash. Escape cancels a capture without writing.
- Idempotency and ordering rules: registering the same tab title for the same GUID, the same group title inside a tab, or the same option label inside a group reuses or replaces that entry, so a repeated Awake cannot duplicate the page; tabs and groups are ordered by the order argument then registration sequence; the lowest-order tab is selected first and the registry is read when the page is built, so a registration made after the window has opened shows up the next time that mod's page is built.
- Two known limits: capturing a key still delivers that keystroke to the game for that frame, and the page is rebuilt from the config file only for mods that register nothing.

Then audit, without changing anything unless it is actually broken: run git diff on Integration/InstalledModsPage.cs and confirm every hunk is either the new GUID branch or a visibility change (private to internal) on a constant or helper; there must be no edit inside BoolRow, RangedRow, NumberRow, CycleRow, TextRow, EntryRow, CompareEntries, Write, GetOptions, TryGetRange, ToDisplay or Serialized.
  </action>
  <verify>
    <automated>dotnet build</automated>
    <automated>grep -n "ModSettingsApi" README.md</automated>
    <automated>grep -n "KeyCombination" README.md</automated>
    <automated>git diff -U0 -- Integration/InstalledModsPage.cs</automated>
  </verify>
  <done>R8 is met: README documents the API, the eight types, the stored formats, idempotency, ordering and the known limits; the diff of InstalledModsPage.cs contains only the GUID branch and private-to-internal visibility changes; `dotnet build` still reports 0 errors and 0 warnings.</done>
</task>

</tasks>

<threat_model>
## Trust Boundaries

| Boundary | Description |
|----------|-------------|
| another mod's Awake → ModSettingsApi | arbitrary in-process code registers delegates this assembly later invokes during a UI build |
| another mod's getter/setter → page render / value write | code we do not own runs inside our build and click paths |
| UnityEngine.Input → key capture | every keystroke in the game passes through the polling component, including after its page is gone |

## STRIDE Threat Register

| Threat ID | Category | Component | Severity | Disposition | Mitigation Plan |
|-----------|----------|-----------|----------|-------------|-----------------|
| T-quick-01 | Tampering | RegistrationRegistry.RegisteredOption.TryReadNumber/TryReadText/TryWriteNumber/TryWriteText | high | mitigate | The four delegate call sites are the only place a foreign getter or setter runs, each in try/catch that logs the label and returns a fallback, so a throwing mod cannot abort a page build or leave a half-built page |
| T-quick-02 | Denial of service | KeyCaptureBehaviour.Update | high | mitigate | Component attached to the row button so page destruction takes it with it; OnDestroy disarms and clears the static active reference; Update returns unless armed; one armed instance globally; caption null-checked on every path because Destroy is deferred a frame |
| T-quick-03 | Tampering | ModSettingsApi.RegisterTab(guid, ...) | medium | accept | Any loaded mod can register a tab under another mod's GUID and inject rows into that mod's page. BepInEx runs all mods with full trust in one process, so a permission check would be theatre; the GUID is a layout key, not a security principal |
| T-quick-04 | Denial of service | RegistrationRegistry list mutation during render | medium | mitigate | Renderers copy each list before iterating and every registry method is no-throw, so a late registration cannot raise a collection-modified exception mid-build |
| T-quick-05 | Information disclosure | key and keyCombination values | low | accept | Captured strings are non-secret key names shown in the mod's own page and stored by that mod's own setter; the door into that data is the same door that already exposes every config entry |
| T-quick-SC | Tampering | package-manager installs | high | mitigate | No package is added: the csproj keeps its existing BepInEx/Unity references and the pinned Microsoft.NETFramework.ReferenceAssemblies for non-Windows builds; any new PackageReference is a scope violation for this task |
</threat_model>

<verification>
Run from the repository root, in order:

1. `dotnet build` — must end with 0 warning(s) and 0 error(s). This is the only automated gate the project has; there is no test project and none is to be added.
2. Legacy non-regression, by inspection of the diff: `git diff -U0 -- Integration/InstalledModsPage.cs` shows only the GUID branch and private-to-internal visibility changes, and `git diff --name-only` lists only the files in this plan's frontmatter.
3. Static presence checks: the GUID branch in InstalledModsPage, `internal const float Padding` in OptionTabBuilder, and OnDestroy / TryWriteText / Escape in KeyCaptureBehaviour.
4. Manual smoke test if the game is available (not a gate): with no other mod registering anything, the page must look identical to the previous build; with one registering mod, tabs and groups appear and a key capture writes through the setter, and switching mods then switching back must leave no armed capture (the log shows no repeated capture writes).
</verification>

<success_criteria>
- A mod can register tabs, groups and typed options from its Awake through a public API, and a mod that registers nothing renders exactly what it renders today.
- All eight kinds are selectable and each writes through the registered setter.
- Tabs render as a button strip, the lowest-order tab is active when the mod is selected, and clicking a tab swaps only the group area while the scroll content resizes to fit.
- Each group has a visible title and a gap above it.
- Key capture polls Input only while armed on a live page, and page destruction disarms it.
- README documents the API, the types, the stored string formats and the limits.
- `dotnet build` is clean with no new dependency.
</success_criteria>

<output>
Create `.planning/quick/261126-jid-explicit-exposure-api-tabs-groups-typed-/261126-jid-SUMMARY.md` when done
</output>
