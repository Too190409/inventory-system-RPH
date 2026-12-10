# Milestone 3 — Inventory UI Core

## Implemented in this milestone
- Responsive two-panel layout: player inventory left, context storage right.
- Normalized screen coordinates and slot hit-testing.
- Click-to-select and click-opposite-panel-to-transfer through core transactions.
- Search-field focus, text entry and backspace handling.
- Weight bars, item labels, stack quantities and selection highlighting.
- Renderer interface isolating UI logic from the RPH graphics assembly.
- Drawn in-game cursor primitive, independent of the Windows desktop cursor.
- Automated tests for open/close state, bidirectional transfers, search-field focus, multi-stack merge behavior, and corrupt-save recovery.

## RPH rendering/input research
The RPH documentation exposes Game.FrameRender and GraphicsEventArgs.Graphics, plus Graphics.DrawRectangle and Graphics.DrawText. FrameRender is called on each game tick, not every frame, and queued drawing may flicker. RawFrameRender is per-frame, but native calls are forbidden there and may crash the game. Mouse input can be sampled with Game.GetMouseState; MouseState exposes X/Y and button states.

References:
- https://docs.ragepluginhook.net/html/E_Rage_Game_FrameRender.htm
- https://docs.ragepluginhook.net/html/E_Rage_Game_RawFrameRender.htm
- https://docs.ragepluginhook.net/html/T_Rage_Graphics.htm
- https://docs.ragepluginhook.net/html/M_Rage_Game_GetMouseState.htm
- https://docs.ragepluginhook.net/html/T_Rage_MouseState.htm

## Explicitly not claimed yet
This milestone is the tested UI logic/layout library, not a complete in-game RPH overlay. The repository does not contain the user's local RagePluginHook.dll SDK assembly, so the concrete RPH host adapter, screen-coordinate calibration, cursor capture/focus behavior and TAB/ESC event hookup have not yet been compiled or tested in GTA V. The renderer interface is the adapter boundary, not a finished game integration.

The UI currently implements basic item selection and whole-stack transfer. Drag-and-drop, split-stack, context menus, icons, scrolling/paging and RPH text-input capture remain later UI tasks. No mock item data is generated.

## Build and test
Run:

    dotnet restore AdvancedInventory.sln
    dotnet build AdvancedInventory.sln -c Release
    dotnet test AdvancedInventory.sln -c Release

The test project references UI and core. GitHub Actions builds the solution and runs the tests.
