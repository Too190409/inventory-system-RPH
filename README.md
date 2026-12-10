# Advanced Inventory for GTA V / RAGE Plugin Hook

Standalone C# inventory plugin for GTA V Legacy and LSPDFR, inspired by ox_inventory's interaction patterns and the LCPDFR Expanded Inventory feature set. This is an original implementation; it does not use FiveM APIs or source code from the reference mod.

> **Development status: Stage 1 — architecture and SDK boundary.** This repository is being built incrementally. A feature is not considered implemented until its runtime behavior is coded and tested in GTA V/RPH. This initial commit is design/configuration foundation, not a finished DLL.

## Target environment

- GTA V Legacy (not Enhanced), RAGE Plugin Hook, LSPDFR.
- Build-specific RPH SDK references supplied by the user's local installation. Do not redistribute proprietary game/RPH binaries.
- C# plugin loaded by RPH; runtime rendering/input use RPH facilities. A browser-style NUI is not assumed to exist in single-player RPH.
- Optional RAGENativeUI integration may be added for menu affordances; core logic should not require it.
- JSON configuration and persistence; no network service and no FiveM dependency.

## Architecture plan

- **Plugin host**: lifecycle, RPH game-thread scheduling, logging, safe shutdown.
- **Inventory domain**: immutable item definitions, stack instances/metadata, capacity checks, transactional operations.
- **Persistence**: validated JSON snapshots, atomic temp-file replace, rotating backup, recovery on malformed save.
- **Input**: INI configurable controls, conflict checks, text-input/menu gating.
- **UI**: RPH native rendering and mouse/input routing (custom overlay); separate UI state from inventory operations.
- **Targeting**: hold-to-target raycast and distance-gated option providers; options must avoid hijacking LSPDFR controls.
- **Armories**: JSON coordinate locations plus in-game editor commands; department/rank access is capability-gated and configurable.
- **Weapons/ammo**: adapter around GTA weapon natives, reconcile player weapon state before committing inventory mutations; avoid granting weapon/ammo twice.
- **Vehicle storage**: vehicle identity/model-based storage, distance validation, persistence where stable identity can be obtained.

## API boundary / limitations to validate

RPH exposes game-thread events, keyboard state, graphics draw calls, and native invocation (see [RPH Graphics](https://docs.ragepluginhook.net/html/T_Rage_Graphics.htm), [FrameRender](https://docs.ragepluginhook.net/html/E_Rage_Game_FrameRender.htm), [keyboard state](https://docs.ragepluginhook.net/html/M_Rage_Game_GetKeyboardState.htm), and [native invocation](https://docs.ragepluginhook.net/html/T_Rage_Native_NativeFunction.htm)). A full custom inventory grid with mouse drag/drop can be drawn and handled through these facilities, but there is no FiveM NUI runtime in RPH. The exact raycast, cursor, native hash, and LSPDFR compatibility behavior must be tested against the installed SDK/game build before claiming it works.

RPH SDK and LSPDFR assemblies are not committed. Reference them from the local GTA V/RPH/LSPDFR installation in the project file. Build/compile verification requires those assemblies and the target game environment.

## Staged delivery

1. Architecture, RPH references and constraints.
2. Inventory core, operation safety, JSON persistence.
3. UI overlay and keybind handling.
4. Armory location manager/editor.
5. Third Eye targeting.
6. Weapon/ammunition and vehicle storage adapters.
7. Compatibility/debugging.
8. In-game testing and packaging.

## Configuration

- `Configuration/Config.ini`: user-facing controls and tuning.
- `Data/Items.json`: item catalog (example starter definitions).
- `Data/Armories.json`: armory coordinates (example location only; replace coordinates for your MLO).
- Save data is intended to live in the plugin's user data directory, not alongside immutable item definitions.

## Build / install (planned)

1. Install GTA V Legacy, RAGE Plugin Hook and LSPDFR.
2. Install Visual Studio with .NET Framework desktop development.
3. Set local assembly paths for RPH and LSPDFR references in the project file.
4. Build the plugin against the SDK corresponding to your GTA build.
5. Copy the output DLL and plugin data folder into the RPH plugins location.
6. Verify startup log first, then enable inventory controls in-game.

No compiled DLL is included in this architecture-only commit.