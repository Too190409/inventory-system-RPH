using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Rage;
using Rage.Attributes;
using AdvancedInventory.Core.Catalog;
using AdvancedInventory.Core.Domain;
using AdvancedInventory.Core.Services;
using AdvancedInventory.UI;
using AdvancedInventory.UI.Input;

[assembly: Plugin("Advanced Inventory", EntryPoint = "AdvancedInventory.RphHost.PluginEntry.Main", ExitPoint = "AdvancedInventory.RphHost.PluginEntry.OnUnload")]

namespace AdvancedInventory.RphHost
{
    public static class PluginEntry
    {
        private static InventoryUiController _controller;
        private static InventoryUiScreen _screen;
        private static InventoryUiInput _input;
        private static InventoryContainer _player;
        private static InventoryContainer _context;
        private static InventoryTransactionService _transactions;
        private static ItemCatalog _catalog;
        private static RageInventoryRenderer _renderer;
        private static GameFiber _inputFiber;
        private static volatile bool _running;
        private static bool _previousToggle;
        private static bool _previousClose;
        private static bool _previousClick;

        public static void Main()
        {
            try
            {
                var pluginDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                var catalogPath = Path.Combine(pluginDirectory ?? string.Empty, "Data", "items.json");
                if (!File.Exists(catalogPath))
                {
                    Game.LogTrivial("[AdvancedInventory] Data/items.json not found: " + catalogPath);
                    return;
                }

                _catalog = ItemCatalog.FromJson(File.ReadAllText(catalogPath));
                _transactions = new InventoryTransactionService(_catalog);
                _player = new InventoryContainer { ContainerId = "player-local", Kind = "Player", OwnerId = "local-player", MaxWeight = 30, MaxSlots = 40 };
                _context = new InventoryContainer { ContainerId = "context-local", Kind = "Storage", OwnerId = "local-storage", MaxWeight = 100, MaxSlots = 40 };
                _controller = new InventoryUiController(20, 5);
                _screen = new InventoryUiScreen();
                _input = new InventoryUiInput();
                _renderer = new RageInventoryRenderer();

                Game.FrameRender += OnFrameRender;
                _running = true;
                _inputFiber = GameFiber.StartNew(InputLoop, "AdvancedInventory.Input");
                Game.LogTrivial("[AdvancedInventory] RPH host loaded. Press TAB to toggle inventory. The default weapon wheel is replaced.");
            }
            catch (Exception ex)
            {
                Game.LogTrivial("[AdvancedInventory] Startup failed: " + ex);
            }
        }

        private static void InputLoop()
        {
            while (_running)
            {
                try
                {
                    var keyboard = Game.GetKeyboardState();
                    var mouse = Game.GetMouseState();
                    var resolution = Game.Resolution;
                    // Replace GTA weapon-wheel control with the inventory. Disable it every game tick.
                    Game.DisableControlAction(0, GameControl.SelectWeapon, true);
                    Game.DisableControlAction(0, GameControl.WeaponWheelUpDown, true);
                    Game.DisableControlAction(0, GameControl.WeaponWheelLeftRight, true);
                    Game.DisableControlAction(0, GameControl.WeaponWheelNext, true);
                    Game.DisableControlAction(0, GameControl.WeaponWheelPrev, true);

                    var toggle = keyboard.IsDown(Keys.Tab);
                    var close = keyboard.IsDown(Keys.Escape);
                    var click = mouse.IsLeftButtonDown;

                    _input.TogglePressed = toggle && !_previousToggle;
                    _input.ClosePressed = close && !_previousClose;
                    _input.LeftClickPressed = click && !_previousClick;
                    _input.MouseX = resolution.Width <= 0 ? 0 : (float)mouse.X / resolution.Width;
                    _input.MouseY = resolution.Height <= 0 ? 0 : (float)mouse.Y / resolution.Height;
                    _input.TextInput = null;

                    _controller.Update(_input, _player, _context, _transactions);

                    _previousToggle = toggle;
                    _previousClose = close;
                    _previousClick = click;
                }
                catch (Exception ex)
                {
                    Game.LogTrivial("[AdvancedInventory] Input loop error: " + ex.Message);
                }
                GameFiber.Sleep(10);
            }
        }

        private static void OnFrameRender(object sender, GraphicsEventArgs e)
        {
            if (!_running || _controller == null || !_controller.IsOpen) return;
            try
            {
                _renderer.BeginFrame(e.Graphics);
                _screen.Draw(_renderer, _controller, _player, _context, _catalog, _input);
            }
            catch (Exception ex)
            {
                Game.LogTrivial("[AdvancedInventory] Render error: " + ex.Message);
            }
        }

        public static void OnUnload(bool isTerminating)
        {
            _running = false;
            try { Game.FrameRender -= OnFrameRender; } catch { }
            Game.LogTrivial("[AdvancedInventory] RPH host unloaded.");
        }
    }
}
