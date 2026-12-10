# Architecture — Advanced RPH Inventory

## Non-negotiable design

Exactly two configuration modes:

- `Standalone`
- `PolicingRedefined`

The mode is selected once during startup. No hidden third mode and no automatic fallback that silently changes semantics.

## Layering

```
RPH Plugin Host
  ├── Configuration + Mode Selector
  ├── Input / Keybind / Weapon Wheel Controller
  ├── UI Overlay (render + mouse interaction)
  ├── Targeting (raycast + option providers)
  └── Inventory Application Services
       ├── Item Catalog
       ├── Inventory Domain + Atomic Operations
       ├── Persistence
       ├── Weapon / Ammo Synchronization
       ├── Armory Manager
       └── Storage Manager
            ├── Standalone Adapter (GTA/RPH only)
            └── Policing Redefined Adapter (PR APIs)
```

### Assembly isolation

The core, UI, item catalog, persistence, armory, and standalone code must not reference `LSPD_First_Response.dll`, `PolicingRedefined.dll`, or CDF assemblies.

PR-specific types belong in a separate integration assembly/project that is loaded only when `InventoryMode=PolicingRedefined`. This prevents standalone mode from requiring LSPDFR or PR assemblies. If a single DLL is ultimately required, use reflection/late binding for optional PR loading and keep PR types out of core public signatures; verify this approach against RPH's loader.

## Domain model

- `ItemDefinition`: immutable catalog data (identifier, label, description, icon, category, weight, stack limit, use/equip behavior key, optional weapon model/hash).
- `ItemStack`: unique instance ID, definition ID, quantity, metadata, durability and weapon state where applicable.
- `InventoryContainer`: stable container ID, kind, owner/context identity, capacity, ordered stacks, revision.
- `InventoryTransaction`: validates source/destination, item definition, quantity, capacity, stack limits and access before applying changes.
- `QuickSlotBinding`: slot 1–5 to item instance/definition policy; persistent and revalidated on use.
- `ArmoryLocation`: stable ID, display name, department, position, heading, radius, enabled, access rules and stock/loadout.
- `StorageIdentity`: vehicle model plus available stable identifier; do not rely solely on transient entity handles across sessions.

## Atomic operation policy

1. Snapshot source and destination container revisions/state.
2. Validate all constraints before mutation.
3. Apply both sides as one in-memory transaction.
4. If any adapter/native action fails, restore domain snapshots and reconcile GTA state.
5. Persist via temp file + flush + replace; retain a previous valid backup.
6. Never report a transfer as complete before both domain and external adapter actions succeed.

External GTA weapon operations cannot be made truly transactional by JSON alone. Weapon adapter operations need a prepare/commit/reconcile strategy and explicit failure recovery. PR operations must use verified PR APIs only.

## UI and controls

- One UI shell for player + context container.
- Context provider labels the actual source: armory, standalone trunk/storage, PR ped search, PR vehicle search.
- Read-only contexts are visibly read-only; unsupported transfers are disabled, not simulated.
- TAB opens/closes; ESC closes; 1–5 trigger assigned quick slots only when no inventory/text/menu focus blocks them; LEFT ALT is hold-to-target.
- Weapon wheel suppression is an actual control suppression layer, configurable. It must be tested against PR/LSPDFR and have a safe re-enable option.
- The custom overlay is an RPH rendering/input surface, not browser NUI. Keep rendering and native polling separated according to RPH's FrameRender restrictions.

## PR adapter contract

The adapter exposes capability flags, for example:

- `CanReadPedSearchItems`
- `CanMutatePedSearchItems`
- `CanReadVehicleSearchItems`
- `CanMutateVehicleSearchItems`
- `CanAccessTrunkInventory`

These are determined from verified API behavior, not guessed. Current documentation supports search item getters and list-level add/overwrite/clear methods; list-level clear must never be used to fake per-item transfer. If per-item mutation cannot be safely implemented, report a read-only view.

## Persistence layout

```
Plugins/AdvancedInventory/
  AdvancedInventory.dll
  Configuration/config.json
  Data/items.json
  Data/armories.json
  Saves/player.json
  Saves/containers/*.json
  Saves/backups/
  Logs/
```

Definitions/configuration are separate from mutable save state. Writes are serialized through a single persistence queue. Corrupt files are quarantined and restored from the newest validated backup.

## Milestones and acceptance gates

1. **API research and architecture** — documented RPH rendering/input constraints and PR APIs; no claims of runtime functionality.
2. **Core and persistence** — item catalog validation, stack operations, capacity checks, atomic transfer tests, backup/recovery tests.
3. **UI and input** — functional mouse grid, drag/drop, context menu, search, focus gating, ESC/TAB behavior.
4. **Weapon wheel and quick slots** — actual GTA control suppression, five saved quick slots, no activation while typing/UI open.
5. **Armory manager** — JSON CRUD, coordinate capture, editor validation, access rules and stock.
6. **Third Eye** — raycast targeting, distance/validity checks, provider-driven options.
7. **Standalone mode** — inventory, weapons, armories, trunk/storage, persistence without LSPDFR/PR loaded.
8. **PR mode** — read real PR suspect/vehicle search results; add writable actions only after installed API verification.
9. **Hardening and packaging** — low-end performance, error recovery, clean shutdown, compatibility and in-game tests.

No stage is marked complete until its acceptance tests pass.