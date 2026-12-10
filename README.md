# GTA V RPH Inventory System

An original inventory plugin for **GTA V Legacy + RAGE Plugin Hook** with two mutually exclusive modes:

- `Standalone` — works without LSPDFR or Policing Redefined.
- `PolicingRedefined` — intended to integrate with documented PR search APIs and events.

This is not a FiveM resource. Immersive Inventory files in this repository are feature/configuration references only; they are not runtime dependencies and are not copied into the release package.

## Mode selection

Edit `plugin/AdvancedInventory/settings.ini`:

```ini
mode=Standalone
```

Use `mode=PolicingRedefined` to select PR mode. PR-only options are located below the `PR MODE ONLY` divider in the `[PolicingRedefined]` section. In the current build, selecting PR mode is recognized and logged, but the PR adapter is not yet connected. It will not invent suspect/vehicle search contents or enable item transfers without verified PR API semantics.

## Current implementation status

The repository currently contains the inventory core, transaction logic, JSON persistence, a two-panel UI controller, and an RPH host with configurable mode, key bindings, capacity, and weapon-wheel suppression. The Standalone player container now loads from and saves to `plugin/AdvancedInventory/Saves/player.json`, with periodic autosave and a backup-recovery path. The visible context container is still temporary. Real GTA weapon synchronization, usable item actions, drag/drop, armory operations, vehicle storage, and the PR adapter remain under development. PR mode fails safely instead of displaying fabricated search results. CI build/test/package success is not a substitute for in-game verification; no fully playable release is claimed yet.

## Packaging layout

```text
GTA V/
├── plugin/
│   ├── advancedinventory.dll
│   └── AdvancedInventory/
│       ├── settings.ini
│       ├── items.ini
│       ├── Armory.ini
│       ├── images/
│       ├── AdvancedInventory.Core.dll
│       └── AdvancedInventory.UI.dll
├── RAGENativeUI.dll
└── Newtonsoft.Json.dll
```

RAGE Plugin Hook must already be installed. Immersive Inventory and its assets are not required.

## PR integration boundary

Documented PR getters/events may be used to show the exact search results returned by PR. The public API research so far does not establish a safe per-item removal/transfer API or a writable PR trunk inventory. Those actions remain disabled until verified against the installed PR XML/DLL and tested in-game.

See [API research](docs/API-RESEARCH.md), [architecture](docs/ARCHITECTURE.md), and [RPH host notes](docs/RPH-HOST.md).
