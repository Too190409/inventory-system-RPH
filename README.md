# GTA V RPH Inventory System

An original C# inventory plugin for **GTA V Legacy + RAGE Plugin Hook**. This is not a FiveM resource.

Only two modes are supported:

- `Standalone` — does not require LSPDFR or Policing Redefined.
- `PolicingRedefined` — reserved for the verified PR adapter. It currently fails safely at startup because that adapter is not connected yet.

Immersive Inventory files committed in this repository are reference-only. They are not runtime dependencies and are never copied into the release package.

## Mode selection

Edit `plugin/AdvancedInventory/settings.ini`:

```ini
mode=Standalone
; Standalone or PolicingRedefined
```

The `[PolicingRedefined]` section is below the `PR MODE ONLY` divider. Do not select PR mode until the adapter is implemented.

## Standalone features currently implemented

- Persistent player inventory at `Saves/player.json`, periodic autosave, and backup recovery.
- Persistent local storage at `Saves/storage.json`.
- Separate persistent vehicle **trunk** and **glovebox** containers, keyed by vehicle model hash and license plate.
- Manual armory locations in `Armory.ini`; each armory has persistent stock.
- Optional first-run player items in `StartingInventory.ini`; entries are seeded only when the player save is first created.
- Supported GTA weapons are imported from the player's RPH weapon inventory and their ammo values are synchronized. Weapon transfers to/from storage call the GTA weapon inventory API and roll back the inventory transaction if the game operation fails.
- Standalone Third Eye: hold `ALT` and press the configured `thirdEyeInteractKey` (default `E`) near a suspect or the rear of a vehicle. Suspect search currently exposes supported weapons; vehicle rear interaction opens the trunk. While viewing a suspect's weapon search, select a weapon and press the configured `evidenceKey` (default `B`) while carrying an `item:evidencebag` to remove it from the suspect and save a timestamped evidence record with source and location in `Saves/Evidence/records.json`.
- Press the configured `vehicleStorageKey` (default `F7`) while seated in a vehicle to open its glovebox. Outside a vehicle, this key opens local storage.
- Press the configured `armoryInteractKey` (default `F6`) within an armory's configured radius.
- Basic item use: food, water/coffee, medkits/large medical packs, body armor, compatible ammo packs, and common pistol/rifle suppressors, flashlights, grips, and scopes. Default use key is `U`.
- Five persistent quick slots: select a player item and press `F1`–`F5` while inventory is open to assign; press the assigned key while inventory is closed to use it. Current quick-slot actions are limited to supported consumables/ammo.
- Two-panel inventory UI with item search, click-to-transfer, drag-and-drop, mouse interaction toggle, configurable dark/light theme, and bounded UI scaling.

## Not implemented yet

Ground-item drops/pickups, separate door/seat compartments, advanced weapon-component management, magazine swapping, general-purpose item animations/actions, evidence review/processing, and the full PR adapter are still pending. Basic suspect-weapon evidence bagging and persistent records are implemented. The current suspect search is weapon-only, and vehicle storage currently covers trunk and glovebox only.

The code has passed CI build/test/package checks on intermediate commits, but the latest changes must pass CI and the plugin still requires in-game verification. No fully playable release is claimed until those checks and in-game tests are complete.

## Package layout

```text
GTA V/
├── plugin/
│   ├── advancedinventory.dll
│   └── AdvancedInventory/
│       ├── settings.ini
│       ├── items.ini
│       ├── StartingInventory.ini
│       ├── Armory.ini
│       ├── images/
│       ├── Saves/                    (created at runtime)
│       ├── AdvancedInventory.Core.dll
│       └── AdvancedInventory.UI.dll
├── RAGENativeUI.dll
└── Newtonsoft.Json.dll
```

RAGE Plugin Hook must already be installed. The release package keeps `RAGENativeUI.dll` and `Newtonsoft.Json.dll` in the GTA V root, with plugin-specific assemblies inside `plugin/AdvancedInventory`.

See [API research](docs/API-RESEARCH.md), [architecture](docs/ARCHITECTURE.md), and [RPH host notes](docs/RPH-HOST.md).
