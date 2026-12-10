# Milestone 2 — Inventory Core and JSON Persistence

## Included
- .NET Standard 2.0 core assembly with no GTA, RPH, LSPDFR or Policing Redefined references.
- Item definition validation and JSON catalog loading.
- Item stacks with instance IDs, metadata and durability.
- Inventory containers with slot, weight and revision tracking.
- Serialized add and transfer operations.
- Transfer checks for item existence, stack limits, destination slots and weight.
- JSON save/load with temporary writes, backup rotation and corrupt-save quarantine/recovery.

## Boundaries
- Domain logic only: no GTA native calls, weapon/ammo synchronization, UI, or Policing Redefined search integration yet.
- A successful domain transfer does not prove an external GTA/PR action succeeded. Later adapters must reconcile external state before reporting game-side completion.
- PR remains an optional adapter boundary; no PR assemblies are referenced by this project.
- Microsoft lists .NET Framework 4.8 as supporting .NET Standard 2.0. The final RPH host combination still requires a local build and in-game test.

## Build
Run from the repository root:

    dotnet restore src/AdvancedInventory.Core/AdvancedInventory.Core.csproj
    dotnet build src/AdvancedInventory.Core/AdvancedInventory.Core.csproj -c Release

The project uses Newtonsoft.Json 13.0.3 from NuGet. No proprietary game assemblies are needed for this core library.

## Acceptance checks still required
- Compile with the intended SDK/toolchain.
- Test valid and invalid item catalogs.
- Test add/transfer edge cases, including partial stack merges.
- Test save/load, backup creation, corrupt primary recovery and missing backup behavior.
- Verify the intended RPH host can load an assembly that references this core library.
