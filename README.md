# GTA V RPH Inventory System

An original ox_inventory-inspired single-player inventory plugin for **GTA V Legacy + RAGE Plugin Hook**, with two mutually exclusive modes:

- `Standalone` — must operate without LSPDFR or Policing Redefined assemblies/APIs.
- `PolicingRedefined` — requires LSPDFR and Policing Redefined, and uses only documented PR APIs where available.

This is **not** a FiveM resource. It does not use FiveM Lua, ox_lib, ox_target, or assume FiveM NUI exists. Reference mods are feature inspiration only; no proprietary source is copied.

## Current status

**Milestone 4 — RPH host scaffold committed; build and in-game verification pending.** The repository includes item catalog validation, inventory transactions, JSON persistence, a two-panel UI controller, an RPH plugin entrypoint, Tab toggle input polling and weapon-wheel suppression, and an RPH graphics renderer. The host currently creates temporary in-memory containers only; persistence, real GTA item/weapon integration, text input, drag/drop, and Policing Redefined integration are not yet connected. No playable release DLL is claimed.

## Read first

- [API feasibility and research](docs/API-RESEARCH.md)
- [Architecture and milestone plan](docs/ARCHITECTURE.md)
- [Configuration example](Configuration/config.json)
- [Item catalog example](Data/items.json)
- [Armory locations example](Data/armories.json)\n- [Milestone 2 implementation notes](docs/MILESTONE-2.md)\n- [Milestone 3 UI notes](docs/MILESTONE-3.md)\n- [RPH host integration](docs/RPH-HOST.md)\n- [Core project](src/AdvancedInventory.Core/AdvancedInventory.Core.csproj)\n- [UI project](src/AdvancedInventory.UI/AdvancedInventory.UI.csproj)\n- [RPH host project](src/AdvancedInventory.RphHost/AdvancedInventory.RphHost.csproj)\n- [Test project](tests/AdvancedInventory.Core.Tests/AdvancedInventory.Core.Tests.csproj)

## Core design

The inventory domain and UI are independent of game integration. A mode-specific adapter provides capabilities:

- Standalone adapter: GTA/RPH-only operations.
- Policing Redefined adapter: PR SearchItemsAPI and supported events; no fabricated PR inventory data.
- Mode selection happens at startup. Only the selected adapter is initialized.

One consistent UI will show player inventory at left and the actual context inventory at right. Context may be armory, supported PR suspect/vehicle search, standalone storage, or vehicle trunk. If an integration cannot supply writable data, the UI must be read-only or expose only explicitly supported actions rather than pretending transfers succeeded.

## Build requirements

The inventory core and UI logic libraries build and test without proprietary game assemblies. The RPH host targets .NET Framework 4.7.2 and references the RagePluginHook 1.124.0 NuGet package plus the committed RAGENativeUI.dll. Build and in-game verification still require a Windows environment with GTA V Legacy and a matching RPH installation. LSPDFR and Policing Redefined references must remain optional and mode-specific; proprietary assemblies are not committed.

## Milestones

1. API research, feasibility and architecture.
2. Inventory core, transactions and JSON persistence.
3. UI layout/controller logic — committed and CI-tested; RPH overlay/input host remains in progress.
4. Weapon-wheel suppression and quick slots.
5. Custom armory manager and in-game editor.
6. Third Eye targeting.
7. Standalone integration.
8. Policing Redefined integration for supported suspect/vehicle search workflows.
9. Vehicle storage, compatibility, testing and packaging.

Every milestone must compile where local references permit. A feature is described as implemented only after code exists and runtime behavior is verified in-game.
