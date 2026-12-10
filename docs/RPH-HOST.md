# RPH host integration

The optional `AdvancedInventory.RphHost` project is the GTA V Legacy / RAGE Plugin Hook entry assembly.

## SDK inputs

- `SDK/RagePluginHookSDK.dll` and `SDK/RagePluginHookSDK.xml` are the committed RPH SDK reference and API documentation. The host references that SDK assembly directly.
- `RAGENativeUI.dll` is referenced as a local assembly from the repository root.
- The host targets .NET Framework 4.7.2 (`net472`), matching the RPH package asset.

The host uses the RPH frame-render event and RPH keyboard/mouse polling. The inventory UI remains normalized and renderer-independent in `AdvancedInventory.UI`; this host maps those primitives to RPH graphics.

## Build

Build on Windows with the .NET Framework 4.7.2 targeting pack (the project also restores the reference assemblies package):

```powershell
dotnet restore AdvancedInventory.sln
dotnet build AdvancedInventory.sln -c Release
```

The project uses the SDK DLL already present in the repository; it does not need to download the RPH NuGet package to compile.

## Current runtime scope

- Press **F5** to toggle the inventory overlay.
- Press **Esc** to close it.
- The host currently creates in-memory player and context containers for the UI wiring smoke test. Persistent player identity, GTA ped/weapon synchronization, storage discovery, text-entry capture, drag/drop, and Policing Redefined data mutation are not yet connected.
- The local RAGENativeUI assembly is referenced for the next menu/context-action milestone; the first grid renderer is deliberately implemented through RPH graphics so the existing custom two-panel inventory layout is preserved.
- This host has not yet been compiled against the user's local GTA installation. CI/build verification is required before treating the assembly as runtime-ready.
