# GTA V RPH Inventory System

An original C# inventory plugin for **GTA V Legacy + RAGE Plugin Hook**. This is not a FiveM resource.

Only two modes are supported:

- `Standalone` — does not require LSPDFR or Policing Redefined.
- `PolicingRedefined` — optional integration through reflection with Policing Redefined's documented search APIs. Standalone remains independent of PR assemblies.

Immersive Inventory files committed in this repository are reference-only. They are not runtime dependencies and are never copied into the release package.

## Mode selection

Edit `plugin/AdvancedInventory/settings.ini`:

```ini
mode=Standalone
; Standalone or PolicingRedefined
```

The `[PolicingRedefined]` section is below the `PR MODE ONLY` divider. PR search entries are read through its documented API; ped firearm/weapon transfers use documented remove/give methods. Generic and vehicle search entries remain read-only.

## Item catalog

The editable catalog in `Data/items.ini` contains **417 unique item definitions**, synchronized one-to-one with `Data/items.json`. It covers police equipment, medical supplies, evidence/forensics, tools, personal items, food and drinks, magazines, ammunition, weapon attachments, melee weapons, and GTA weapon classes. Icons are referenced by generated filenames under `images/`; the icon artwork itself is a separate asset task. A catalog entry being present does not mean its gameplay action is implemented.

## Standalone features currently implemented

- Persistent player inventory at `Saves/player.json`, periodic autosave, and backup recovery.
- Persistent local storage at `Saves/storage.json`.
- Separate persistent vehicle **trunk** and **glovebox** containers, keyed by vehicle model hash and license plate.
- Manual armory locations in `Armory.ini`; each armory has persistent stock.
- Optional first-run player items in `StartingInventory.ini`; entries are seeded only when the player save is first created.
- Supported GTA weapons are imported from the player's RPH weapon inventory and their ammo values are synchronized. Weapon transfers to/from storage call the GTA weapon inventory API and roll back the inventory transaction if the game operation fails.
- Standalone targeting: hold `RightAlt` to show a mouse-driven target list, then click a nearby suspect, vehicle trunk, or configured armory NPC. Release `RightAlt` to close targeting. Suspect search currently exposes supported weapons; vehicle targeting opens the trunk.
- Vehicle storage is selected automatically when opening inventory: while seated in a vehicle the second panel is its glovebox; when standing near a vehicle's rear it is that vehicle's trunk; otherwise it is local storage. No F7/storage hotkey is needed.
- Armories spawn a configurable NPC from `Armory.ini`. Set `interaction=PressE` to show `PRESS E TO OPEN <name> ARMORY`, or `interaction=ThirdEye` to add that NPC to the RightAlt target list. `npcModel` selects the GTA V ped model.
- Items can be used by double-clicking them in the player inventory. No separate U/use key is required. Right-click a supported suspect weapon while carrying an `item:evidencebag` to bag it and save a timestamped evidence record in `Saves/Evidence/records.json`.
- Five persistent quick slots use number keys `1`–`5`: select a player item and press its number while inventory is open to assign; press the same number while inventory is closed to use it. Current quick-slot actions are limited to supported consumables/ammo.
- Two-panel inventory UI with item search, click-to-transfer, drag-and-drop, mouse interaction toggle, configurable dark/light theme, and bounded UI scaling.

## Not implemented yet

Ground-item drops/pickups, separate door/seat compartments, advanced weapon-component management, magazine swapping, general-purpose item animations/actions, and evidence review/processing are still pending. PR mode now reads documented ped/vehicle search items and events; taking PR ped firearms/weapons uses the documented PR API, while PR vehicle items and generic/drug entries remain read-only. Basic standalone suspect-weapon evidence bagging and persistent records are implemented. Vehicle storage currently covers trunk and glovebox only.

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
