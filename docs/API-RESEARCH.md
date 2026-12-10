# API Research & Feasibility — Milestone 1

Research date: 2026-12-10. This document distinguishes documented capability from implementation assumptions that still require local SDK/runtime verification.

## RAGE Plugin Hook

### Confirmed from RPH documentation

- `Rage.GameFiber` provides fibers and scheduling helpers. RPH documents that native calls must be invoked from a fiber. See [GameFiber](https://docs.ragepluginhook.net/html/T_Rage_GameFiber.htm).
- `Game.GetKeyboardState()` exposes keyboard state. See [GetKeyboardState](https://docs.ragepluginhook.net/html/M_Rage_Game_GetKeyboardState.htm).
- `Game.FrameRender` is called on each game tick to gather draw calls; native calls are allowed there, but flicker can occur because it is not every frame. [FrameRender](https://docs.ragepluginhook.net/html/E_Rage_Game_FrameRender.htm).
- `Game.RawFrameRender` runs every frame, but native calls are not allowed there and may crash the game. [RawFrameRender](https://docs.ragepluginhook.net/html/E_Rage_Game_RawFrameRender.htm).
- RPH documents a Graphics object through `GraphicsEventArgs.Graphics`. [GraphicsEventArgs](https://docs.ragepluginhook.net/html/T_Rage_GraphicsEventArgs.htm).

### Consequences for this project

1. Game/native work and raycast polling must run on a valid RPH game fiber.
2. Rendering must respect the FrameRender vs RawFrameRender distinction. Never invoke GTA natives from RawFrameRender.
3. The overlay should use RPH-supported graphics/input primitives rather than assume a Chromium/FiveM NUI host.
4. A mouse-driven inventory is feasible in principle as a custom overlay, but cursor visibility, mouse capture, click edge detection, scaling, and focus behavior need a prototype against the exact installed RPH build.
5. GTA control suppression/weapon-wheel behavior must be validated with the actual control natives and conflicts with LSPDFR/PR; merely hiding the wheel is insufficient.
6. Raycast entity targeting, model/handle validation, and addon weapon support require in-game tests against the target GTA build.

The RPH documentation pages identify themselves as preliminary and show a specific documentation SDK version. Therefore the plugin must compile against the user's installed RPH SDK; this repository does not pin a universal binary version.

## Policing Redefined (PR)

### Confirmed documented integration points

- PR explicitly provides a developer API and describes search items as an integration area. [Developer introduction](https://policing-redefined.netlify.app/docs/developer-docs/intro/).
- PR instructs developers to reference `PolicingRedefined.dll`; its XML documentation can be placed beside the DLL for IntelliSense. [Install/reference PR](https://policing-redefined.netlify.app/docs/developer-docs/pr/how-to-install-pr/).
- PR's `SearchItemsAPI` documents:
  - `GetPedSearchItems(Ped)`
  - `AddCustomPedSearchItem(SearchItem)`
  - `OverwritePedSearchItems(Ped, params SearchItem[])`
  - `ClearPedSearchItems(Ped)`
  - Vehicle equivalents: `GetVehicleSearchItems(Vehicle)`, `AddCustomVehicleSearchItem(SearchItem)`, `OverwriteVehicleSearchItems(Vehicle, params SearchItem[])`, `ClearVehicleSearchItems(Vehicle)`.
  - Search item subclasses include weapon/firearm and drug representations.
  [PR Ped Inventory API](https://policing-redefined.netlify.app/docs/developer-docs/pr/ped-api/ped-inventory/) · [PR Vehicle API](https://policing-redefined.netlify.app/docs/developer-docs/pr/vehicle-api/).
- PR documents methods that give/remove firearm and weapon items to/from a ped and synchronizes those operations with GTA inventory and search items:
  - `PedAPI.GiveFirearmToPed`
  - `PedAPI.RemoveFirearmFromPed`
  - `PedAPI.GiveWeaponToPed`
  - `PedAPI.RemoveWeaponFromPed`
  [PR Ped Inventory API](https://policing-redefined.netlify.app/docs/developer-docs/pr/ped-api/ped-inventory/).
- PR exposes events including `OnPedPatDown`, `OnDeadPedSearched`, `OnPedArrested`, `OnVehicleStopped`, plus traffic-stop and dispatch-related events. These events are useful for observing lifecycle, not proof of a writable trunk container. [PR Events API](https://policing-redefined.netlify.app/docs/developer-docs/pr/pr-events/).
- PR's Common Data Framework (CDF) provides shared ped/vehicle records such as ped persona details and vehicle VIN/registration/insurance. It is not documented as a general-purpose item container. [CDF overview](https://policing-redefined.netlify.app/docs/developer-docs/cdf/what-is-it/).

### Important integration boundary

The documented search-item API proves that PR search data can be read and, in some cases, added/overwritten/cleared. It does **not** establish that arbitrary items can be removed from a searched suspect or vehicle as a player-facing loot transfer, that a PR trunk inventory exists as a writable container, or that PR has a public evidence-transfer transaction API.

Therefore:

- Do not invent a PR trunk API.
- Do not show generated/fake suspect or vehicle search contents.
- PR-mode suspect/vehicle context can display the exact results returned by PR's documented getters.
- The documented `RemoveFirearmFromPed` / `RemoveWeaponFromPed` and matching `Give*ToPed` methods provide a supported take operation for those exact item classes. The current adapter enables only those documented ped weapon/firearm transfers. Generic `SearchItem`, `DrugItem`, and vehicle search results remain read-only.
- Do not call `ClearPedSearchItems` or `ClearVehicleSearchItems` as a shortcut for taking one item; those clear the entire search list and are not a safe per-item transfer.
- Do not replace PR's pat-down, traffic stop, arrest, restraint, or vehicle inspection flow. Subscribe to documented events and open the inventory UI only when safe and non-invasive.
- Runtime PR dependency checks and assembly loading must happen only in PolicingRedefined mode. Standalone mode must not load or reference PR/LSPDFR types at runtime.

### Runtime validation still required

- The current reflection adapter resolves the documented public methods by exact parameter types and subscribes to documented search lifecycle events without adding a PR assembly reference to Standalone.
- Verify against the user's installed `PolicingRedefined.dll` version; online documentation does not guarantee every installed build has identical signatures.
- Test event timing, ped/vehicle handles, weapon transfer and rollback in-game. Vehicle search contents intentionally remain read-only because no per-item vehicle removal operation is documented.
- The standalone RightAlt selector is a nearby-entity mouse menu, not a raycast/highlight implementation; validate cursor capture and entity selection in-game.

## Feasibility summary

| Feature | Current assessment | Required validation |
|---|---|---|
| C# RPH plugin host | Supported | Compile against local SDK |
| Fiber-based input and game logic | Supported | Verify event lifecycle |
| Custom drawn inventory UI | Feasible; not FiveM NUI | Mouse/cursor/focus prototype |
| Standalone mode | Feasible | GTA native behavior and persistence |
| PR suspect search read | Documented | Installed PR version and lifecycle |
| PR vehicle search read | Documented | Installed PR version and lifecycle |
| PR ped firearm/weapon take | Documented `Remove*FromPed` + `Give*ToPed` pair; wired for exact item classes | Installed DLL, in-game rollback and weapon sync |
| PR trunk integration | Not established by docs reviewed | Separate compatible trunk fallback |
| Weapon wheel suppression | Likely feasible via GTA controls | Test conflicts with LSPDFR/PR |
| RightAlt nearby target selector | Implemented as a mouse-driven nearby-entity menu | Validate cursor capture and target choice in-game |
| Persistent custom vehicle storage | Feasible with stable identity strategy | Validate vehicle identity and despawn behavior |

## Source links

- [RPH GameFiber](https://docs.ragepluginhook.net/html/T_Rage_GameFiber.htm)
- [RPH FrameRender](https://docs.ragepluginhook.net/html/E_Rage_Game_FrameRender.htm)
- [RPH RawFrameRender](https://docs.ragepluginhook.net/html/E_Rage_Game_RawFrameRender.htm)
- [RPH keyboard state](https://docs.ragepluginhook.net/html/M_Rage_Game_GetKeyboardState.htm)
- [PR developer introduction](https://policing-redefined.netlify.app/docs/developer-docs/intro/)
- [PR API install/reference](https://policing-redefined.netlify.app/docs/developer-docs/pr/how-to-install-pr/)
- [PR Ped Inventory](https://policing-redefined.netlify.app/docs/developer-docs/pr/ped-api/ped-inventory/)
- [PR Vehicle API](https://policing-redefined.netlify.app/docs/developer-docs/pr/vehicle-api/)
- [PR Events API](https://policing-redefined.netlify.app/docs/developer-docs/pr/pr-events/)
- [CDF overview](https://policing-redefined.netlify.app/docs/developer-docs/cdf/what-is-it/)
