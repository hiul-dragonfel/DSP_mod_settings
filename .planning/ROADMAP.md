# Roadmap: DSP_mod_settings

## Overview

The mod already injects an "Installed Mods" tab and renders every plugin's
BepInEx config entries. The remaining work is an explicit registration API that
lets a mod declare a tab/group/option hierarchy with typed controls, while the
config-derived page stays the default.

## Phases

- [x] **Phase 1: Installed Mods tab** - Inject the tab, list plugins, render and
  write their config entries.
- [ ] **Phase 2: Explicit exposure API** - Register tabs, groups, and typed
  variables with key/key-combination capture.

## Phase Details

### Phase 1: Installed Mods tab
**Goal**: A working "Installed Mods" tab listing every loaded plugin with
editable settings.
**Depends on**: Nothing (first phase)
**Success Criteria** (what must be TRUE):
  1. The options window shows an "Installed Mods" tab.
  2. Selecting a mod shows its metadata and editable config entries.
  3. Writing a value persists it through BepInEx.
**Plans**: 1 plan

Plans:
- [x] 01-01: Extract and complete the tab, registry, and page rendering.

### Phase 2: Explicit exposure API
**Goal**: Mods can explicitly register tabs, groups, and typed variables;
the page renders a tab strip, titled groups, and the requested control types.
**Depends on**: Phase 1
**Success Criteria** (what must be TRUE):
  1. A mod that registers nothing still sees its config sections as groups.
  2. A mod that registers tabs gets tab buttons at the top of its page and the
     first tab is selected automatically.
  3. Each group shows its title and is separated from the next by top padding.
  4. `int`, `float`, `range(int)`, `range(float)`, `text`, `selection`, `key`,
     and `keyCombination` controls render and write values.
  5. A key combination such as Ctrl+A is captured and stored as a string.
**Plans**: 1 plan

Plans:
- [ ] 02-01: Add the registration API, store, tab strip, grouped rendering, and
  key capture.

## Progress

**Execution Order:**
Phases execute in numeric order: 1 → 2

| Phase | Plans Complete | Status | Completed |
|-------|----------------|--------|-----------|
| 1. Installed Mods tab | 1/1 | Complete | 2026-11-26 |
| 2. Explicit exposure API | 0/1 | Not started | - |
