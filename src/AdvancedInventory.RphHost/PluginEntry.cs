using System;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;
using Rage;
using Rage.Attributes;
using AdvancedInventory.Core.Catalog;
using AdvancedInventory.Core.Domain;
using AdvancedInventory.Core.Services;
using AdvancedInventory.Core.Persistence;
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
        private static bool _previousRightClick;
        private static bool _previousArmoryPrompt;
        private static ArmoryLocation _nearbyArmoryPrompt;
        private static bool _targetModeActive;
        private static List<TargetOption> _targetOptions = new List<TargetOption>();
        private static readonly Dictionary<string, Ped> _armoryNpcs = new Dictionary<string, Ped>(StringComparer.OrdinalIgnoreCase);
        private static Ped _targetPed;
        private static Vehicle _targetVehicle;
        private static PrModeAdapter _prAdapter;
        private static readonly object PendingPrSearchGate = new object();
        private static Ped _pendingPrPed;
        private static Vehicle _pendingPrVehicle;
        private static DateTime _pendingPrVehicleSinceUtc;
        private static DateTime _nextPrVehicleSearchPollUtc;
        private static readonly Dictionary<string, object> PrSearchItemsByInstanceId = new Dictionary<string, object>(StringComparer.Ordinal);
        private static InventoryContainer _suspendedContext;
        private static string _suspendedContextSavePath;
        private static string _suspendedContextTitle;
                private static List<ArmoryLocation> _armories = new List<ArmoryLocation>();
        private static string _dataDirectory;
        private static string _gameDirectory;
        private static PluginSettings _settings;
        private static JsonInventoryStore _inventoryStore;
        private static string _playerSavePath;
        private static string _contextSavePath;
        private static long _lastSavedContextRevision = -1;
        private static bool _newPlayerSave;
        private static bool _initialWeaponImportComplete;
        private static DateTime _nextWeaponSyncUtc;
        private static long _lastSavedRevision = -1;
        private static DateTime _nextAutosaveUtc;
        private static JsonQuickSlotStore _quickSlotStore;
        private static JsonEvidenceStore _evidenceStore;
        private static List<EvidenceRecord> _evidenceRecords = new List<EvidenceRecord>();
        private static string _evidenceSavePath;
                private static QuickSlotBindings _quickSlots;
        private static string _quickSlotSavePath;
        private static readonly Keys[] QuickSlotKeys = { Keys.D1, Keys.D2, Keys.D3, Keys.D4, Keys.D5 };
        private static readonly bool[] PreviousQuickSlotKeys = new bool[5];
        private static readonly HashSet<Keys> PreviousTextKeys = new HashSet<Keys>();
        private static bool _previousBackspace;

        public static void Main()
        {
            try
            {
                var pluginDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                _gameDirectory = Directory.GetParent(pluginDirectory ?? string.Empty).FullName;
                _dataDirectory = Path.Combine(pluginDirectory ?? string.Empty, "AdvancedInventory");
                AppDomain.CurrentDomain.AssemblyResolve += ResolveDependency;

                _settings = PluginSettings.Load(Path.Combine(_dataDirectory, "settings.ini"));
                if (!_settings.Enabled)
                {
                    Game.LogTrivial("[AdvancedInventory] Disabled by settings.ini.");
                    return;
                }

                Game.LogTrivial("[AdvancedInventory] Selected mode: " + _settings.Mode);
                if (_settings.Mode == InventoryMode.PolicingRedefined)
                {
                    if (!_settings.PrEnabled)
                    {
                        Game.LogTrivial("[AdvancedInventory] PR mode is selected but [PolicingRedefined] enabled=false. Startup cancelled.");
                        return;
                    }

                 }

                var catalogPath = Path.Combine(_dataDirectory, "items.ini");
                if (!File.Exists(catalogPath))
                {
                    Game.LogTrivial("[AdvancedInventory] AdvancedInventory/items.ini not found: " + catalogPath);
                    return;
                }

                _catalog = ItemCatalog.FromIni(File.ReadAllText(catalogPath));
                _armories = LoadArmories(Path.Combine(_dataDirectory, "Armory.ini"));
                SpawnArmoryNpcs();
                Game.LogTrivial("[AdvancedInventory] Loaded " + _armories.Count + " configured armory location(s).");
                _transactions = new InventoryTransactionService(_catalog);
                _playerSavePath = Path.Combine(_dataDirectory, "Saves", "player.json");
                _inventoryStore = new JsonInventoryStore();
                _quickSlotStore = new JsonQuickSlotStore();
                _evidenceStore = new JsonEvidenceStore();
                _evidenceSavePath = Path.Combine(_dataDirectory, "Saves", "Evidence", "records.json");
                _evidenceRecords = SafeLoadEvidence(_evidenceSavePath);
                _quickSlotSavePath = Path.Combine(_dataDirectory, "Saves", "quickslots.json");
                _quickSlots = SafeLoadQuickSlots(_quickSlotSavePath);
                _player = SafeLoadContainer(_playerSavePath, "player");
                if (_player == null)
                {
                    _newPlayerSave = true;
                    _player = new InventoryContainer
                    {
                        ContainerId = "player-local", Kind = "Player", OwnerId = "local-player",
                        MaxWeight = _settings.MaxWeight, MaxSlots = _settings.MaxSlots
                    };
                    Game.LogTrivial("[AdvancedInventory] Created a new player inventory save.");
                }
                else
                {
                    _player.MaxWeight = _settings.MaxWeight;
                    _player.MaxSlots = _settings.MaxSlots;
                    Game.LogTrivial("[AdvancedInventory] Player inventory save loaded (" + _player.Items.Count + " stacks).");
                }
                _lastSavedRevision = _player.Revision;
                if (_newPlayerSave)
                    SeedStartingInventory(Path.Combine(_dataDirectory, "StartingInventory.ini"));
                _contextSavePath = Path.Combine(_dataDirectory, "Saves", "storage.json");
                _context = SafeLoadContainer(_contextSavePath, "local storage");
                if (_context == null)
                {
                    _context = new InventoryContainer
                    {
                        ContainerId = "context-local", Kind = "Storage", OwnerId = "local-storage",
                        MaxWeight = 100, MaxSlots = 40
                    };
                }
                else
                {
                    _context.MaxWeight = 100;
                    _context.MaxSlots = 40;
                    Game.LogTrivial("[AdvancedInventory] Local storage save loaded (" + _context.Items.Count + " stacks).");
                }
                _lastSavedContextRevision = _context.Revision;
                _nextAutosaveUtc = DateTime.UtcNow.AddSeconds(_settings.AutosaveSeconds);
                _controller = new InventoryUiController(20, 5);
                _controller.SearchMatcher = (stack, query) =>
                {
                    ItemDefinition definition;
                    string metadataValue;
                    if ((stack.DefinitionId ?? string.Empty).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                    if (stack.Metadata != null &&
                        (stack.Metadata.TryGetValue("displayName", out metadataValue) && metadataValue.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                         stack.Metadata.TryGetValue("location", out metadataValue) && metadataValue.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                         stack.Metadata.TryGetValue("prType", out metadataValue) && metadataValue.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                        return true;
                    return _catalog.TryGet(stack.DefinitionId, out definition) &&
                        ((definition.Label ?? string.Empty).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                         (definition.Category ?? string.Empty).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                         (definition.Description ?? string.Empty).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
                };
                _controller.TransferCommitted = OnInventoryTransferCommitted;
                _controller.ItemUseRequested = OnItemUseRequested;
                _controller.EvidenceRequested = OnEvidenceRequested;
                _screen = new InventoryUiScreen();
                _input = new InventoryUiInput();
                _renderer = new RageInventoryRenderer();
                if (_settings.Mode == InventoryMode.PolicingRedefined)
                {
                    try
                    {
                        _prAdapter = PrModeAdapter.Create(_gameDirectory, OnPrPedSearchEvent,
                            OnPrVehicleSearchEvent, Game.LogTrivial);
                        Game.LogTrivial("[AdvancedInventory] Policing Redefined adapter initialized. PR search transfers are limited to documented weapon/firearm APIs.");
                    }
                    catch (Exception ex)
                    {
                        Game.LogTrivial("[AdvancedInventory] Could not initialize Policing Redefined adapter: " + ex);
                        return;
                    }
                }
                SavePlayerInventory(true);

                Game.FrameRender += OnFrameRender;
                _running = true;
                _inputFiber = GameFiber.StartNew(InputLoop, "AdvancedInventory.Input");
                Game.LogTrivial("[AdvancedInventory] Loaded. Press " + _settings.InventoryKey + " to toggle inventory.");
            }
            catch (Exception ex)
            {
                Game.LogTrivial("[AdvancedInventory] Startup failed: " + ex);
            }
        }

        private static Assembly ResolveDependency(object sender, ResolveEventArgs args)
        {
            try
            {
                var name = new AssemblyName(args.Name).Name + ".dll";
                var candidate = Path.Combine(_dataDirectory ?? string.Empty, name);
                if (File.Exists(candidate)) return Assembly.LoadFrom(candidate);

                // Newtonsoft.Json.dll is intentionally packaged in the GTA V root.
                candidate = Path.Combine(_gameDirectory ?? string.Empty, name);
                return File.Exists(candidate) ? Assembly.LoadFrom(candidate) : null;
            }
            catch { return null; }
        }

        private static void InputLoop()
        {
            while (_running)
            {
                try
                {
                    if (_newPlayerSave && !_initialWeaponImportComplete)
                    {
                        ImportCurrentPlayerWeapons();
                        if (_initialWeaponImportComplete) SavePlayerInventory(true);
                    }
                    if (DateTime.UtcNow >= _nextWeaponSyncUtc)
                    {
                        SyncPlayerWeapons();
                        _nextWeaponSyncUtc = DateTime.UtcNow.AddSeconds(2);
                    }
                    var keyboard = Game.GetKeyboardState();
                    var mouse = Game.GetMouseState();
                    var resolution = Game.Resolution;
                    if (_settings.ReplaceWeaponWheel && _controller.IsOpen)
                    {
                        Game.DisableControlAction(0, GameControl.SelectWeapon, true);
                        Game.DisableControlAction(0, GameControl.WeaponWheelUpDown, true);
                        Game.DisableControlAction(0, GameControl.WeaponWheelLeftRight, true);
                        Game.DisableControlAction(0, GameControl.WeaponWheelNext, true);
                        Game.DisableControlAction(0, GameControl.WeaponWheelPrev, true);
                    }

                    var rightAlt = keyboard.IsDown(Keys.RMenu);
                    _targetModeActive = _settings.Mode == InventoryMode.Standalone &&
                        _settings.StandaloneThirdEye && rightAlt && !_controller.IsOpen;
                    if (_targetModeActive) UpdateTargetOptions();

                    ProcessArmoryPrompt(keyboard);
                    ProcessQuickSlots(keyboard);

                    var toggle = keyboard.IsDown(_settings.InventoryKey);
                    var close = keyboard.IsDown(_settings.CancelKey);
                    var click = _settings.MouseInteraction && mouse.IsLeftButtonDown;
                    var rightClick = _settings.MouseInteraction && mouse.IsRightButtonDown;
                    var targetingClick = _targetModeActive && click && !_previousClick;
                    if (targetingClick) SelectTargetOption(mouse.X, mouse.Y);
                    var inventoryClick = click && !_previousClick && !targetingClick;
                    _input.RightClickPressed = rightClick && !_previousRightClick;
                    _previousRightClick = rightClick;
                    _input.TogglePressed = toggle && !_previousToggle;
                    _input.ClosePressed = close && !_previousClose;
                    _input.LeftClickPressed = inventoryClick;
                    _input.LeftClickReleased = !click && _previousClick;
                    _input.LeftButtonDown = click && !targetingClick;
                    _input.MouseInteractionEnabled = _settings.MouseInteraction;
                    _input.DarkTheme = _settings.DarkTheme;
                    _input.UiScale = (float)_settings.UiScale;
                    _input.MouseX = resolution.Width <= 0 ? 0 : (float)mouse.X / resolution.Width;
                    _input.MouseY = resolution.Height <= 0 ? 0 : (float)mouse.Y / resolution.Height;
                    _input.TextInput = BuildTextInput(keyboard);
                    var backspace = keyboard.IsDown(Keys.Back);
                    _input.BackspacePressed = backspace && !_previousBackspace;
                    _previousBackspace = backspace;
                    var wasOpen = _controller.IsOpen;
                    if (toggle && !_previousToggle && !wasOpen && _settings.Mode == InventoryMode.Standalone)
                        PrepareAutomaticInventoryContext();
                    _controller.Update(_input, _player, _context, _transactions);
                    if (wasOpen && !_controller.IsOpen) RestoreSuspendedContext();
                    if (_settings.AutosaveSeconds > 0 && DateTime.UtcNow >= _nextAutosaveUtc)
                    {
                        SavePlayerInventory(false);
                        _nextAutosaveUtc = DateTime.UtcNow.AddSeconds(_settings.AutosaveSeconds);
                    }
                    _previousToggle = toggle;
                    _previousClose = close;
                    _previousClick = click;
                }
                catch (Exception ex) { Game.LogTrivial("[AdvancedInventory] Input loop error: " + ex.Message); }
                GameFiber.Sleep(10);
            }
        }

        private static void OnFrameRender(object sender, GraphicsEventArgs e)
        {
            if (!_running || _controller == null) return;
            try
            {
                _renderer.BeginFrame(e.Graphics);
                if (_controller.IsOpen)
                    _screen.Draw(_renderer, _controller, _player, _context, _catalog, _input);
                if (_targetModeActive) DrawTargetOptions();
                DrawArmoryPrompt();
            }
            catch (Exception ex) { Game.LogTrivial("[AdvancedInventory] Render error: " + ex.Message); }
        }

        private static void SeedStartingInventory(string path)
        {
            if (!File.Exists(path)) return;
            var inSection = false;
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    inSection = string.Equals(line.Substring(1, line.Length - 2).Trim(),
                        "StartingInventory", StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                if (!inSection) continue;

                var separator = line.LastIndexOf('=');
                if (separator <= 0)
                {
                    Game.LogTrivial("[AdvancedInventory] Ignoring invalid StartingInventory.ini line: " + line);
                    continue;
                }

                var definitionId = line.Substring(0, separator).Trim();
                int quantity;
                if (!int.TryParse(line.Substring(separator + 1).Trim(),
                    System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out quantity) || quantity < 1)
                {
                    Game.LogTrivial("[AdvancedInventory] Ignoring invalid starter quantity for " + definitionId + ".");
                    continue;
                }

                ItemDefinition definition;
                if (!_catalog.TryGet(definitionId, out definition))
                {
                    Game.LogTrivial("[AdvancedInventory] Unknown starter item ID: " + definitionId);
                    continue;
                }

                var result = _transactions.Add(_player, definitionId, quantity);
                if (!result.Succeeded)
                    Game.LogTrivial("[AdvancedInventory] Could not seed " + definitionId + ": " + result.Message);
            }
        }

        private static List<ArmoryLocation> LoadArmories(string path)
        {
            var result = new List<ArmoryLocation>();
            if (!File.Exists(path)) return result;

            var sections = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            string currentId = null;
            var generalEnabled = true;
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    var section = line.Substring(1, line.Length - 2).Trim();
                    currentId = section.StartsWith("Armory:", StringComparison.OrdinalIgnoreCase)
                        ? section.Substring("Armory:".Length).Trim() : null;
                    if (currentId != null)
                    {
                        if (currentId.Length == 0) throw new FormatException("Armory section requires an ID.");
                        if (sections.ContainsKey(currentId)) throw new FormatException("Duplicate armory ID: " + currentId);
                        sections[currentId] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    }
                    continue;
                }
                var separator = line.IndexOf('=');
                if (currentId == null)
                {
                    if (separator > 0 && string.Equals(line.Substring(0, separator).Trim(), "enabled", StringComparison.OrdinalIgnoreCase) &&
                        line.Substring(separator + 1).Trim().Equals("false", StringComparison.OrdinalIgnoreCase))
                        generalEnabled = false;
                    continue;
                }
                if (separator <= 0) throw new FormatException("Invalid Armory.ini entry: " + line);
                sections[currentId][line.Substring(0, separator).Trim()] = line.Substring(separator + 1).Trim();
            }

            if (!generalEnabled) return result;

            foreach (var section in sections)
            {
                var values = section.Value;
                bool enabled;
                if (!TryGetBool(values, "enabled", true, out enabled)) throw new FormatException("Invalid enabled value for armory " + section.Key);
                if (!enabled) continue;

                double x, y, z, heading, radius, maxWeight;
                int maxSlots;
                if (!TryGetDouble(values, "x", double.NaN, out x) ||
                    !TryGetDouble(values, "y", double.NaN, out y) ||
                    !TryGetDouble(values, "z", double.NaN, out z) ||
                    double.IsNaN(x) || double.IsNaN(y) || double.IsNaN(z))
                {
                    Game.LogTrivial("[AdvancedInventory] Skipping armory " + section.Key + ": valid x, y and z coordinates are required.");
                    continue;
                }
                if (!TryGetDouble(values, "heading", 0, out heading) ||
                    !TryGetDouble(values, "radius", 2.0, out radius) ||
                    !TryGetDouble(values, "maxWeight", 300.0, out maxWeight) ||
                    !TryGetInt(values, "maxSlots", 80, out maxSlots) ||
                    radius <= 0 || maxWeight <= 0 || maxSlots < 1)
                {
                    Game.LogTrivial("[AdvancedInventory] Skipping armory " + section.Key + ": invalid numeric settings.");
                    continue;
                }

                string name;
                values.TryGetValue("name", out name);
                string npcModel;
                values.TryGetValue("npcModel", out npcModel);
                string interaction;
                values.TryGetValue("interaction", out interaction);
                bool spawnNpc;
                if (!TryGetBool(values, "spawnNpc", true, out spawnNpc)) spawnNpc = true;
                result.Add(new ArmoryLocation
                {
                    Id = section.Key, Name = string.IsNullOrWhiteSpace(name) ? section.Key : name,
                    X = x, Y = y, Z = z, Heading = heading, Radius = radius,
                    MaxWeight = maxWeight, MaxSlots = maxSlots,
                    NpcModel = string.IsNullOrWhiteSpace(npcModel) ? "s_m_y_cop_01" : npcModel,
                    Interaction = string.Equals(interaction, "ThirdEye", StringComparison.OrdinalIgnoreCase) ? "ThirdEye" : "PressE",
                    SpawnNpc = spawnNpc
                });
            }
            return result;
        }

        private static bool TryGetDouble(Dictionary<string, string> values, string key, double fallback, out double result)
        {
            string text;
            if (!values.TryGetValue(key, out text)) { result = fallback; return true; }
            return double.TryParse(text, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out result);
        }

        private static bool TryGetInt(Dictionary<string, string> values, string key, int fallback, out int result)
        {
            string text;
            if (!values.TryGetValue(key, out text)) { result = fallback; return true; }
            return int.TryParse(text, System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out result);
        }

        private static bool TryGetBool(Dictionary<string, string> values, string key, bool fallback, out bool result)
        {
            string text;
            if (!values.TryGetValue(key, out text)) { result = fallback; return true; }
            return bool.TryParse(text, out result);
        }

        private static void TryOpenNearbyArmory()
        {
            try
            {
                var position = Game.LocalPlayer.Character.Position;
                ArmoryLocation nearest = null;
                var nearestDistance = double.MaxValue;
                foreach (var armory in _armories)
                {
                    var dx = position.X - armory.X;
                    var dy = position.Y - armory.Y;
                    var dz = position.Z - armory.Z;
                    var distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (distance <= armory.Radius && distance < nearestDistance)
                    {
                        nearest = armory;
                        nearestDistance = distance;
                    }
                }

                if (nearest == null)
                {
                    Game.LogTrivial("[AdvancedInventory] No configured armory is within interaction range.");
                    return;
                }

                var safeId = SanitizeFilePart(nearest.Id);
                var savePath = Path.Combine(_dataDirectory, "Saves", "Armories", safeId + ".json");
                SwitchContextStorage(savePath, "armory-" + safeId, "Armory", nearest.Id,
                    nearest.Name.ToUpperInvariant(), nearest.MaxWeight, nearest.MaxSlots);
                _controller.Open();
                Game.LogTrivial("[AdvancedInventory] Opened armory " + nearest.Name + ".");
            }
            catch (Exception ex)
            {
                Game.LogTrivial("[AdvancedInventory] Armory interaction failed: " + ex);
            }
        }

        private static void OnPrPedSearchEvent(Ped ped)
        {
            if (_settings == null || !_settings.PrAutoOpenPedSearch || ped == null) return;
            lock (PendingPrSearchGate)
            {
                _pendingPrPed = ped;
                _pendingPrVehicle = null;
            }
        }

        private static void OnPrVehicleSearchEvent(Vehicle vehicle)
        {
            if (_settings == null || !_settings.PrAutoOpenVehicleSearch || vehicle == null) return;
            lock (PendingPrSearchGate)
            {
                _pendingPrVehicle = vehicle;
                _pendingPrVehicleSinceUtc = DateTime.UtcNow;
                _pendingPrPed = null;
            }
        }

        private static void ProcessPendingPrSearches()
        {
            if (_settings.Mode != InventoryMode.PolicingRedefined || _controller.IsOpen) return;
            Ped ped = null;
            Vehicle vehicle = null;
            lock (PendingPrSearchGate)
            {
                ped = _pendingPrPed;
                vehicle = _pendingPrVehicle;
                _pendingPrPed = null;
            }

            if (ped != null && ped.IsValid())
            {
                OpenPrPedSearch(ped);
                return;
            }
            if (vehicle == null) return;
            if (!vehicle.IsValid())
            {
                lock (PendingPrSearchGate) _pendingPrVehicle = null;
                return;
            }
            if (DateTime.UtcNow < _nextPrVehicleSearchPollUtc) return;
            _nextPrVehicleSearchPollUtc = DateTime.UtcNow.AddMilliseconds(250);
            if (_prAdapter.HasVehicleBeenSearched(vehicle))
            {
                lock (PendingPrSearchGate) _pendingPrVehicle = null;
                OpenPrVehicleSearch(vehicle);
            }
            else if (DateTime.UtcNow - _pendingPrVehicleSinceUtc > TimeSpan.FromMinutes(2))
            {
                lock (PendingPrSearchGate) _pendingPrVehicle = null;
            }
        }

        private static void PrepareAutomaticInventoryContext()
        {
            if (!_settings.StandaloneVehicleStorage) return;
            var player = Game.LocalPlayer.Character;
            var occupiedVehicle = player.CurrentVehicle;
            if (occupiedVehicle != null)
            {
                OpenVehicleStorage(occupiedVehicle, false);
                return;
            }

            Vehicle nearest = null;
            var nearestDistance = double.MaxValue;
            foreach (var vehicle in player.GetNearbyVehicles(16))
            {
                if (vehicle == null || !vehicle.IsValid()) continue;
                var distance = player.DistanceTo(vehicle.RearPosition);
                if (distance <= 2.75 && distance < nearestDistance)
                {
                    nearest = vehicle;
                    nearestDistance = distance;
                }
            }

            if (nearest != null) OpenVehicleStorage(nearest, true);
            else
            {
                SwitchContextStorage(Path.Combine(_dataDirectory, "Saves", "storage.json"),
                    "context-local", "Storage", "local-storage", "LOCAL STORAGE", 100, 40);
            }
        }

        private static void ProcessArmoryPrompt(KeyboardState keyboard)
        {
            if (_settings.Mode != InventoryMode.Standalone || !_settings.StandaloneArmory || _controller.IsOpen)
            {
                _nearbyArmoryPrompt = null;
                _previousArmoryPrompt = false;
                return;
            }

            var position = Game.LocalPlayer.Character.Position;
            ArmoryLocation nearest = null;
            var nearestDistance = double.MaxValue;
            foreach (var armory in _armories)
            {
                if (!string.Equals(armory.Interaction, "PressE", StringComparison.OrdinalIgnoreCase)) continue;
                var dx = position.X - armory.X;
                var dy = position.Y - armory.Y;
                var dz = position.Z - armory.Z;
                var distance = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (distance <= armory.Radius && distance < nearestDistance)
                {
                    nearest = armory;
                    nearestDistance = distance;
                }
            }

            _nearbyArmoryPrompt = nearest;
            var pressed = keyboard.IsDown(Keys.E);
            if (nearest != null && pressed && !_previousArmoryPrompt)
                OpenArmoryStorage(nearest);
            _previousArmoryPrompt = pressed;
        }

        private static void DrawArmoryPrompt()
        {
            if (_nearbyArmoryPrompt == null || _controller.IsOpen || _targetModeActive) return;
            var resolution = Game.Resolution;
            _renderer.FillRectangle(new AdvancedInventory.UI.Rendering.UiRect(0.32f, 0.84f, 0.36f, 0.055f),
                new AdvancedInventory.UI.Rendering.UiColor(10, 15, 22, 220));
            _renderer.DrawText("PRESS E TO OPEN " + _nearbyArmoryPrompt.Name.ToUpperInvariant() + " ARMORY",
                0.34f, 0.858f, 0.015f, new AdvancedInventory.UI.Rendering.UiColor(245, 248, 252, 255));
        }

        private static void OpenArmoryStorage(ArmoryLocation armory)
        {
            if (armory == null) return;
            var safeId = SanitizeFilePart(armory.Id);
            var savePath = Path.Combine(_dataDirectory, "Saves", "Armories", safeId + ".json");
            SwitchContextStorage(savePath, "armory-" + safeId, "Armory", armory.Id,
                armory.Name.ToUpperInvariant(), armory.MaxWeight, armory.MaxSlots);
            _controller.Open();
            Game.LogTrivial("[AdvancedInventory] Opened armory " + armory.Name + ".");
        }

        private static void SpawnArmoryNpcs()
        {
            _armoryNpcs.Clear();
            foreach (var armory in _armories)
            {
                if (!armory.SpawnNpc) continue;
                try
                {
                    var assembly = typeof(Ped).Assembly;
                    var modelType = assembly.GetType("Rage.Model");
                    var worldType = assembly.GetType("Rage.World");
                    var vectorType = assembly.GetType("Rage.Vector3");
                    if (modelType == null || worldType == null || vectorType == null)
                        throw new InvalidOperationException("RPH Model/World/Vector3 types were not found.");
                    var model = Activator.CreateInstance(modelType, new object[] { armory.NpcModel });
                    var load = modelType.GetMethod("LoadAndWait", Type.EmptyTypes);
                    if (load != null) load.Invoke(model, null);
                    var position = Activator.CreateInstance(vectorType,
                        new object[] { (float)armory.X, (float)armory.Y, (float)armory.Z });
                    var create = worldType.GetMethods(BindingFlags.Public | BindingFlags.Static)
                        .FirstOrDefault(x => x.Name == "CreatePed" && x.GetParameters().Length == 3 &&
                            x.GetParameters()[0].ParameterType.IsAssignableFrom(modelType) &&
                            x.GetParameters()[1].ParameterType == vectorType &&
                            x.GetParameters()[2].ParameterType == typeof(float));
                    if (create == null) throw new MissingMethodException("Rage.World.CreatePed(Model, Vector3, float) was not found.");
                    var npc = create.Invoke(null, new object[] { model, position, (float)armory.Heading }) as Ped;
                    if (npc == null || !npc.IsValid()) throw new InvalidOperationException("RPH did not create the armory NPC.");
                    SetBooleanProperty(npc, "IsPersistent", true);
                    SetBooleanProperty(npc, "BlockPermanentEvents", true);
                    try
                    {
                        var tasksProperty = npc.GetType().GetProperty("Tasks", BindingFlags.Public | BindingFlags.Instance);
                        var tasks = tasksProperty == null ? null : tasksProperty.GetValue(npc, null);
                        if (tasks != null)
                        {
                            var standStill = tasks.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                                .FirstOrDefault(x => x.Name == "StandStill" && x.GetParameters().Length == 1);
                            if (standStill != null) standStill.Invoke(tasks, new object[] { -1 });
                        }
                    }
                    catch { }
                    _armoryNpcs[armory.Id] = npc;
                    Game.LogTrivial("[AdvancedInventory] Spawned armory NPC '" + armory.NpcModel + "' for " + armory.Name + ".");
                    var dispose = modelType.GetMethod("Dispose", Type.EmptyTypes);
                    if (dispose != null) dispose.Invoke(model, null);
                }
                catch (Exception ex)
                {
                    Game.LogTrivial("[AdvancedInventory] Could not spawn NPC for armory " + armory.Name + ": " + ex.Message);
                }
            }
        }

        private static void SetBooleanProperty(object target, string name, bool value)
        {
            var property = target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (property != null && property.CanWrite && property.PropertyType == typeof(bool))
                property.SetValue(target, value, null);
        }

        private static void UpdateTargetOptions()
        {
            var options = new List<TargetOption>();
            var player = Game.LocalPlayer.Character;
            var pedCandidates = player.GetNearbyPeds(16)
                 .Where(x => x != null && x.IsValid() && x.Handle != player.Handle && x.CurrentVehicle == null &&
                    !_armoryNpcs.Values.Any(npc => npc != null && npc.Handle == x.Handle))
                .Select(x => new { Ped = x, Distance = player.DistanceTo(x) })
                .Where(x => x.Distance <= _settings.ThirdEyeRange)
                .OrderBy(x => x.Distance).Take(4);
            foreach (var candidate in pedCandidates)
            {
                var target = candidate.Ped;
                options.Add(new TargetOption("Search nearby person (" + candidate.Distance.ToString("0.0") + "m)",
                    () => { if (_settings.Mode == InventoryMode.PolicingRedefined) OpenPrPedSearch(target); else OpenPedSearch(target); }));
            }

            var vehicleCandidates = player.GetNearbyVehicles(16)
                .Where(x => x != null && x.IsValid())
                .Select(x => new { Vehicle = x, Distance = player.DistanceTo(x.RearPosition) })
                .Where(x => x.Distance <= _settings.ThirdEyeRange)
                .OrderBy(x => x.Distance).Take(3);
            foreach (var candidate in vehicleCandidates)
            {
                var target = candidate.Vehicle;
                options.Add(new TargetOption("Open " + (target.LicensePlate ?? "vehicle") + " trunk",
                    () => { if (_settings.Mode == InventoryMode.PolicingRedefined) OpenPrVehicleSearch(target); else OpenVehicleStorage(target, true); }));
            }

            foreach (var armory in _armories.Where(x => string.Equals(x.Interaction, "ThirdEye", StringComparison.OrdinalIgnoreCase)))
            {
                Ped npc;
                if (!_armoryNpcs.TryGetValue(armory.Id, out npc) || npc == null || !npc.IsValid()) continue;
                if (player.DistanceTo(npc) > _settings.ThirdEyeRange) continue;
                var selectedArmory = armory;
                options.Add(new TargetOption("Open " + armory.Name + " armory", () => OpenArmoryStorage(selectedArmory)));
            }

            _targetOptions = options.Take(7).ToList();
        }

        private static void DrawTargetOptions()
        {
            var x = 0.32f;
            var y = 0.31f;
            var width = 0.36f;
            var height = 0.052f;
            _renderer.FillRectangle(new AdvancedInventory.UI.Rendering.UiRect(x, y - 0.06f, width, 0.05f),
                new AdvancedInventory.UI.Rendering.UiColor(8, 14, 21, 235));
            _renderer.DrawText("TARGETING  |  RELEASE RIGHT ALT TO CLOSE", x + 0.015f, y - 0.044f, 0.012f,
                new AdvancedInventory.UI.Rendering.UiColor(120, 220, 195, 255));
            if (_targetOptions.Count == 0)
            {
                _renderer.FillRectangle(new AdvancedInventory.UI.Rendering.UiRect(x, y, width, height),
                    new AdvancedInventory.UI.Rendering.UiColor(12, 18, 26, 220));
                _renderer.DrawText("No targets in range", x + 0.015f, y + 0.016f, 0.012f,
                    new AdvancedInventory.UI.Rendering.UiColor(235, 240, 245, 255));
            }
            for (var i = 0; i < _targetOptions.Count; i++)
            {
                var optionY = y + i * (height + 0.006f);
                _renderer.FillRectangle(new AdvancedInventory.UI.Rendering.UiRect(x, optionY, width, height),
                    new AdvancedInventory.UI.Rendering.UiColor(12, 18, 26, 230));
                _renderer.DrawRectangle(new AdvancedInventory.UI.Rendering.UiRect(x, optionY, width, height),
                    new AdvancedInventory.UI.Rendering.UiColor(70, 95, 115, 255), 0.001f);
                _renderer.DrawText(_targetOptions[i].Label, x + 0.015f, optionY + 0.016f, 0.012f,
                    new AdvancedInventory.UI.Rendering.UiColor(245, 248, 252, 255));
            }
            var mouse = Game.GetMouseState();
            var resolution = Game.Resolution;
            var mx = resolution.Width <= 0 ? 0 : (float)mouse.X / resolution.Width;
            var my = resolution.Height <= 0 ? 0 : (float)mouse.Y / resolution.Height;
            _renderer.FillRectangle(new AdvancedInventory.UI.Rendering.UiRect(mx, my, 0.004f, 0.018f),
                new AdvancedInventory.UI.Rendering.UiColor(255, 255, 255, 255));
        }

        private static void SelectTargetOption(int pixelX, int pixelY)
        {
            var resolution = Game.Resolution;
            if (resolution.Width <= 0 || resolution.Height <= 0) return;
            var x = (float)pixelX / resolution.Width;
            var y = (float)pixelY / resolution.Height;
            var index = (int)Math.Floor((y - 0.31f) / 0.058f);
            if (x < 0.32f || x > 0.68f || index < 0 || index >= _targetOptions.Count) return;
            var optionY = 0.31f + index * 0.058f;
            if (y < optionY || y > optionY + 0.052f) return;
            var action = _targetOptions[index].Action;
            _targetModeActive = false;
            _targetOptions.Clear();
            if (action != null) action();
        }

        private static void TryThirdEyeInteract()
        {
            try
            {
                var player = Game.LocalPlayer.Character;
                Vehicle nearestVehicle = null;
                var nearestVehicleDistance = double.MaxValue;
                foreach (var vehicle in player.GetNearbyVehicles(16))
                {
                    if (vehicle == null) continue;
                    var distance = player.DistanceTo(vehicle.RearPosition);
                    if (distance <= _settings.ThirdEyeRange && distance < nearestVehicleDistance)
                    {
                        nearestVehicle = vehicle;
                        nearestVehicleDistance = distance;
                    }
                }

                if (nearestVehicle != null)
                {
                    if (_settings.Mode == InventoryMode.PolicingRedefined) OpenPrVehicleSearch(nearestVehicle);
                    else OpenVehicleStorage(nearestVehicle, true);
                    return;
                }

                Ped nearestPed = null;
                var nearestPedDistance = double.MaxValue;
                foreach (var ped in player.GetNearbyPeds(16))
                {
                    if (ped == null || !ped.IsValid() || ped.Handle == player.Handle || ped.CurrentVehicle != null)
                        continue;
                    var distance = player.DistanceTo(ped);
                    if (distance > _settings.ThirdEyeRange || distance >= nearestPedDistance) continue;

                    var dx = ped.Position.X - player.Position.X;
                    var dy = ped.Position.Y - player.Position.Y;
                    var dz = ped.Position.Z - player.Position.Z;
                    var forward = player.ForwardVector;
                    var dot = dx * forward.X + dy * forward.Y + dz * forward.Z;
                    if (distance > 0.001 && dot / distance < 0.35) continue;
                    nearestPed = ped;
                    nearestPedDistance = distance;
                }

                if (nearestPed != null)
                {
                    if (_settings.Mode == InventoryMode.PolicingRedefined) OpenPrPedSearch(nearestPed);
                    else OpenPedSearch(nearestPed);
                }
                else Game.LogTrivial("[AdvancedInventory] Third Eye found no nearby ped or vehicle trunk.");
            }
            catch (Exception ex)
            {
                Game.LogTrivial("[AdvancedInventory] Third Eye targeting failed: " + ex.Message);
            }
        }

        private static void SuspendCurrentContext()
        {
            SavePlayerInventory(true);
            _suspendedContext = _context;
            _suspendedContextSavePath = _contextSavePath;
            _suspendedContextTitle = _controller.ContextTitle;
        }

        private static void OpenPrPedSearch(Ped ped)
        {
            if (_prAdapter == null || ped == null || !ped.IsValid()) return;
            var items = _settings.PrShowPedSearchItems ? _prAdapter.GetPedSearchItems(ped) : new List<object>();
            SuspendCurrentContext();
            _targetPed = ped;
            _targetVehicle = null;
            _context = BuildPrSearchContainer(items, "PrPedSearch", ped.Handle.ToString(), "PR SUSPECT SEARCH");
            _contextSavePath = null;
            _lastSavedContextRevision = -1;
            _controller.ContextTitle = "PR SUSPECT SEARCH";
            _controller.Open();
            Game.LogTrivial("[AdvancedInventory] Opened Policing Redefined ped search (" + items.Count + " entries).");
        }

        private static void OpenPrVehicleSearch(Vehicle vehicle)
        {
            if (_prAdapter == null || vehicle == null) return;
            var items = _settings.PrShowVehicleSearchItems ? _prAdapter.GetVehicleSearchItems(vehicle) : new List<object>();
            SuspendCurrentContext();
            _targetPed = null;
            _targetVehicle = vehicle;
            _context = BuildPrSearchContainer(items, "PrVehicleSearch", vehicle.Handle.ToString(), "PR VEHICLE SEARCH");
            _contextSavePath = null;
            _lastSavedContextRevision = -1;
            _controller.ContextTitle = "PR VEHICLE SEARCH";
            _controller.Open();
            Game.LogTrivial("[AdvancedInventory] Opened Policing Redefined vehicle search (" + items.Count + " entries).");
        }

        private static InventoryContainer BuildPrSearchContainer(IList<object> searchItems,
            string kind, string ownerId, string title)
        {
            PrSearchItemsByInstanceId.Clear();
            var container = new InventoryContainer
            {
                ContainerId = kind.ToLowerInvariant() + "-" + Guid.NewGuid().ToString("N"),
                Kind = kind,
                OwnerId = ownerId,
                MaxWeight = 100,
                MaxSlots = Math.Max(40, searchItems == null ? 0 : searchItems.Count)
            };

            if (searchItems == null) return container;
            foreach (var searchItem in searchItems)
            {
                if (searchItem == null) continue;
                var typeName = searchItem.GetType().Name;
                var value = ReadPrMember(searchItem, "Value") ?? ReadPrMember(searchItem, "Name");
                var weaponModelId = ReadPrMember(searchItem, "WeaponModelId");
                var displayName = value == null ? typeName : Convert.ToString(value);
                if (string.IsNullOrWhiteSpace(displayName)) displayName = typeName;

                string definitionId = null;
                if ((typeName == "FirearmItem" || typeName == "WeaponItem") && weaponModelId != null)
                {
                    var model = Convert.ToString(weaponModelId);
                    if (model.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase))
                        model = model.Substring("WEAPON_".Length);
                    WeaponHash hash;
                    ItemDefinition weaponDefinition;
                    if (TryParseWeaponHash(model, out hash) && TryGetWeaponDefinition(hash, out weaponDefinition))
                        definitionId = weaponDefinition.Id;
                }

                if (definitionId == null)
                {
                    definitionId = "pr:" + Guid.NewGuid().ToString("N");
                    _catalog.AddRuntimeDefinition(new ItemDefinition
                    {
                        Id = definitionId,
                        Label = displayName,
                        Description = "Policing Redefined search result",
                        Category = "PR Search",
                        Weight = 0,
                        StackLimit = 1,
                        Usable = false,
                        Equippable = false
                    });
                }

                var stack = new ItemStack(definitionId, 1);
                stack.Metadata["displayName"] = displayName;
                stack.Metadata["prType"] = typeName;
                stack.Metadata["prObjectKey"] = Guid.NewGuid().ToString("N");
                if (weaponModelId != null) stack.Metadata["weaponModelId"] = Convert.ToString(weaponModelId);
                AddPrMetadata(searchItem, stack, "Chance", "chance");
                AddPrMetadata(searchItem, stack, "Location", "location");
                AddPrMetadata(searchItem, stack, "IsStolen", "isStolen");
                AddPrMetadata(searchItem, stack, "IsVisible", "isVisible");
                AddPrMetadata(searchItem, stack, "FirearmState", "firearmState");
                AddPrMetadata(searchItem, stack, "DrugType", "drugType");
                container.Items.Add(stack);
                PrSearchItemsByInstanceId[stack.InstanceId] = searchItem;
            }
            return container;
        }

        private static object ReadPrMember(object source, string name)
        {
            if (source == null) return null;
            var type = source.GetType();
            var property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (property != null) return property.GetValue(source, null);
            var field = type.GetField(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            return field == null ? null : field.GetValue(source);
        }

        private static void AddPrMetadata(object source, ItemStack stack, string member, string key)
        {
            var value = ReadPrMember(source, member);
            if (value != null) stack.Metadata[key] = Convert.ToString(value);
        }

        private static bool TryTransferPrPedItem(InventoryTransferEventArgs transfer)
        {
            if (!_settings.PrAllowTakePedSearchItems || _prAdapter == null ||
                transfer.SourceSide != InventorySide.Context || transfer.DestinationSide != InventorySide.Player ||
                _targetPed == null || !_targetPed.IsValid()) return false;

            object searchItem;
            if (!PrSearchItemsByInstanceId.TryGetValue(transfer.Item.InstanceId, out searchItem)) return false;
            var typeName = searchItem.GetType().Name;
            if (typeName != "FirearmItem" && typeName != "WeaponItem") return false;

            string model;
            if (transfer.Item.Metadata == null || !transfer.Item.Metadata.TryGetValue("weaponModelId", out model))
                return false;
            if (model.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase))
                model = model.Substring("WEAPON_".Length);
            WeaponHash hash;
            if (!TryParseWeaponHash(model, out hash)) return false;
            var playerInventory = Game.LocalPlayer.Character.Inventory;
            if (playerInventory.Weapons.Contains(hash)) return false;

            short ammo = typeName == "WeaponItem" ? (short)1 : (short)0;
            foreach (var weapon in _targetPed.Inventory.Weapons)
            {
                if (weapon.Hash == hash) { ammo = weapon.Ammo; break; }
            }

            string error;
            var success = _prAdapter.TryTakePedItem(_targetPed, Game.LocalPlayer.Character,
                searchItem, ammo, out error);
            if (success) PrSearchItemsByInstanceId.Remove(transfer.Item.InstanceId);
            else Game.LogTrivial("[AdvancedInventory] PR search item remains in suspect inventory: " + error);
            return success;
        }

        private static void OpenPedSearch(Ped ped)
        {
            if (ped == null || !ped.IsValid()) return;
            SuspendCurrentContext();
            _targetPed = ped;

            var search = new InventoryContainer
            {
                ContainerId = "ped-search-" + ped.Handle,
                Kind = "PedSearch",
                OwnerId = ped.Handle.ToString(),
                MaxWeight = 100,
                MaxSlots = 40
            };

            foreach (var weapon in ped.Inventory.Weapons)
            {
                ItemDefinition definition;
                if (!TryGetWeaponDefinition(weapon.Hash, out definition)) continue;
                var stack = new ItemStack(definition.Id, 1);
                stack.Metadata["ammo"] = Math.Max(0, (int)weapon.Ammo).ToString(System.Globalization.CultureInfo.InvariantCulture);
                stack.Metadata["loadedAmmo"] = Math.Max(0, (int)weapon.LoadedAmmo).ToString(System.Globalization.CultureInfo.InvariantCulture);
                search.Items.Add(stack);
            }

            _context = search;
            _contextSavePath = null;
            _lastSavedContextRevision = -1;
            _controller.ContextTitle = "SUSPECT SEARCH";
            _controller.Open();
            Game.LogTrivial("[AdvancedInventory] Opened standalone suspect search.");
        }

        private static void RestoreSuspendedContext()
        {
            if (_suspendedContext == null) return;
            _context = _suspendedContext;
            _contextSavePath = _suspendedContextSavePath;
            _lastSavedContextRevision = _context.Revision;
            _controller.ContextTitle = _suspendedContextTitle ?? "LOCAL STORAGE";
            _suspendedContext = null;
            _suspendedContextSavePath = null;
            _suspendedContextTitle = null;
            _targetPed = null;
            _targetVehicle = null;
            PrSearchItemsByInstanceId.Clear();
        }

        private static void OpenVehicleOrLocalStorage()
        {
            try
            {
                var vehicle = Game.LocalPlayer.Character.CurrentVehicle;
                if (vehicle == null)
                {
                    SwitchContextStorage(
                        Path.Combine(_dataDirectory, "Saves", "storage.json"),
                        "context-local", "Storage", "local-storage", "LOCAL STORAGE", 100, 40);
                    _controller.Open();
                    return;
                }
                OpenVehicleStorage(vehicle, false);
            }
            catch (Exception ex)
            {
                Game.LogTrivial("[AdvancedInventory] Could not open storage: " + ex);
            }
        }

        private static void OpenVehicleStorage(Vehicle vehicle, bool trunk)
        {
            try
            {
                if (vehicle == null) return;
                var plate = (vehicle.LicensePlate ?? string.Empty).Trim();
                if (plate.Length == 0)
                {
                    Game.LogTrivial("[AdvancedInventory] Vehicle storage requires a non-empty license plate.");
                    return;
                }

                var modelHash = vehicle.Model.Hash.ToString("X8", System.Globalization.CultureInfo.InvariantCulture);
                var safePlate = SanitizeFilePart(plate);
                var vehicleId = modelHash + "_" + safePlate;
                var compartment = trunk ? "trunk" : "glovebox";
                var savePath = Path.Combine(_dataDirectory, "Saves", "Vehicles", vehicleId + "_" + compartment + ".json");
                var title = (trunk ? "TRUNK - " : "GLOVEBOX - ") + plate;
                SwitchContextStorage(savePath, "vehicle-" + vehicleId + "-" + compartment,
                    trunk ? "VehicleTrunk" : "VehicleGlovebox", plate, title,
                    trunk ? 80 : 25, trunk ? 60 : 20);
                _controller.Open();
                Game.LogTrivial("[AdvancedInventory] Opened persistent " + compartment + " storage for vehicle " + plate + ".");
            }
            catch (Exception ex)
            {
                Game.LogTrivial("[AdvancedInventory] Could not open vehicle storage: " + ex);
            }
        }

        private static void SwitchContextStorage(string savePath, string containerId, string kind,
            string ownerId, string title, double maxWeight, int maxSlots)
        {
            if (string.Equals(_contextSavePath, savePath, StringComparison.OrdinalIgnoreCase))
            {
                _controller.ContextTitle = title;
                return;
            }

            SavePlayerInventory(true);
            var loaded = SafeLoadContainer(savePath, title);
            if (loaded == null)
            {
                loaded = new InventoryContainer
                {
                    ContainerId = containerId, Kind = kind, OwnerId = ownerId,
                    MaxWeight = maxWeight, MaxSlots = maxSlots
                };
            }
            else
            {
                loaded.MaxWeight = maxWeight;
                loaded.MaxSlots = maxSlots;
            }

            _context = loaded;
            _contextSavePath = savePath;
            _lastSavedContextRevision = _context.Revision;
            _controller.ContextTitle = title;
        }

        private static string SanitizeFilePart(string value)
        {
            var chars = (value ?? string.Empty).ToCharArray();
            for (var i = 0; i < chars.Length; i++)
            {
                if (!char.IsLetterOrDigit(chars[i]) && chars[i] != '-' && chars[i] != '_')
                    chars[i] = '_';
            }
            return new string(chars);
        }

        private static void ImportCurrentPlayerWeapons()
        {
            try
            {
                var weapons = Game.LocalPlayer.Character.Inventory.Weapons;
                foreach (var weapon in weapons)
                {
                    ItemDefinition definition;
                    if (!TryGetWeaponDefinition(weapon.Hash, out definition)) continue;
                    var definitionId = definition.Id;
                    if (_player.Items.Any(x => string.Equals(x.DefinitionId, definitionId, StringComparison.OrdinalIgnoreCase))) continue;

                    var result = _transactions.Add(_player, definitionId, 1);
                    if (!result.Succeeded) continue;
                    var stack = _player.Items.Last(x => string.Equals(x.DefinitionId, definitionId, StringComparison.OrdinalIgnoreCase));
                    stack.Metadata["ammo"] = Math.Max(0, (int)weapon.Ammo).ToString(System.Globalization.CultureInfo.InvariantCulture);
                    stack.Metadata["loadedAmmo"] = Math.Max(0, (int)weapon.LoadedAmmo).ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
                Game.LogTrivial("[AdvancedInventory] Imported supported weapons from the current player loadout.");
                _initialWeaponImportComplete = true;
            }
            catch (Exception ex)
            {
                Game.LogTrivial("[AdvancedInventory] Initial weapon import will be retried: " + ex.Message);
                _initialWeaponImportComplete = false;
            }
        }

        private static void SyncPlayerWeapons()
        {
            try
            {
                var weapons = Game.LocalPlayer.Character.Inventory.Weapons;
                var changed = false;
                foreach (var weapon in weapons)
                {
                    ItemDefinition definition;
                    if (!TryGetWeaponDefinition(weapon.Hash, out definition)) continue;
                    var definitionId = definition.Id;

                    var stack = _player.Items.FirstOrDefault(x =>
                        string.Equals(x.DefinitionId, definitionId, StringComparison.OrdinalIgnoreCase));
                    if (stack == null)
                    {
                        var addResult = _transactions.Add(_player, definitionId, 1);
                        if (!addResult.Succeeded) continue;
                        stack = _player.Items.Last(x =>
                            string.Equals(x.DefinitionId, definitionId, StringComparison.OrdinalIgnoreCase));
                        changed = true;
                    }

                    if (stack.Metadata == null)
                    {
                        stack.Metadata = new System.Collections.Generic.Dictionary<string, string>(StringComparer.Ordinal);
                        changed = true;
                    }
                    var ammo = Math.Max(0, (int)weapon.Ammo).ToString(System.Globalization.CultureInfo.InvariantCulture);
                    var loadedAmmo = Math.Max(0, (int)weapon.LoadedAmmo).ToString(System.Globalization.CultureInfo.InvariantCulture);
                    string current;
                    if (!stack.Metadata.TryGetValue("ammo", out current) || current != ammo)
                    {
                        stack.Metadata["ammo"] = ammo;
                        changed = true;
                    }
                    if (!stack.Metadata.TryGetValue("loadedAmmo", out current) || current != loadedAmmo)
                    {
                        stack.Metadata["loadedAmmo"] = loadedAmmo;
                        changed = true;
                    }
                }
                if (changed) _player.Revision++;
            }
            catch (Exception ex)
            {
                Game.LogTrivial("[AdvancedInventory] Weapon synchronization failed: " + ex.Message);
            }
        }

        private static string BuildTextInput(KeyboardState keyboard)
        {
            var builder = new StringBuilder();
            var currentKeys = new HashSet<Keys>(keyboard.PressedKeys);
            foreach (var key in currentKeys)
            {
                if (PreviousTextKeys.Contains(key)) continue;
                char value;
                var keyCode = (int)key;
                if (keyCode >= (int)Keys.A && keyCode <= (int)Keys.Z)
                {
                    value = (char)('a' + (keyCode - (int)Keys.A));
                    if (keyboard.IsShiftDown) value = char.ToUpperInvariant(value);
                    builder.Append(value);
                }
                else if (keyCode >= (int)Keys.D0 && keyCode <= (int)Keys.D9)
                {
                    value = (char)('0' + (keyCode - (int)Keys.D0));
                    builder.Append(value);
                }
                else if (key == Keys.Space) builder.Append(' ');
                else if (key == Keys.OemPeriod) builder.Append('.');
                else if (key == Keys.OemMinus) builder.Append('-');
                else if (key == Keys.Oemcomma) builder.Append(',');
            }

            PreviousTextKeys.Clear();
            foreach (var key in currentKeys) PreviousTextKeys.Add(key);
            return builder.ToString();
        }

        private static void ProcessQuickSlots(KeyboardState keyboard)
        {
            for (var i = 0; i < QuickSlotKeys.Length; i++)
            {
                var down = keyboard.IsDown(QuickSlotKeys[i]);
                if (down && !PreviousQuickSlotKeys[i])
                {
                    if (_controller.IsOpen && !_controller.IsSearchFocused && _controller.GetSelectedSide() == InventorySide.Player)
                    {
                        var selectedId = _controller.GetSelectedInstanceId();
                        var selected = _player.Items.FirstOrDefault(x => x.InstanceId == selectedId);
                        if (selected != null)
                        {
                            _quickSlots.Set(i, selected.DefinitionId);
                            try
                            {
                                _quickSlotStore.Save(_quickSlotSavePath, _quickSlots);
                                _controller.Notify("Quick slot " + (i + 1) + " assigned: " + selected.DefinitionId);
                            }
                            catch (Exception ex)
                            {
                                Game.LogTrivial("[AdvancedInventory] Quick-slot save failed: " + ex.Message);
                                _controller.Notify("Quick-slot save failed.");
                            }
                        }
                    }
                    else if (!_controller.IsOpen && !_targetModeActive)
                    {
                        UseQuickSlot(i);
                    }
                }
                PreviousQuickSlotKeys[i] = down;
            }
        }

        private static void UseQuickSlot(int index)
        {
            var definitionId = _quickSlots.Get(index);
            if (string.IsNullOrWhiteSpace(definitionId)) return;
            var stack = _player.Items.FirstOrDefault(x =>
                string.Equals(x.DefinitionId, definitionId, StringComparison.OrdinalIgnoreCase));
            if (stack == null)
            {
                Game.LogTrivial("[AdvancedInventory] Quick slot " + (index + 1) + " item is not in player inventory.");
                return;
            }

            if (!OnItemUseRequested(stack.Clone())) return;
            stack.Quantity--;
            if (stack.Quantity <= 0) _player.Items.Remove(stack);
            _player.Revision++;
            SavePlayerInventory(false);
        }

        private static bool TryApplyWeaponAttachment(string itemId)
        {
            string componentName;
            switch (itemId)
            {
                case "attachment:pistol_suppressor": componentName = "COMPONENT_AT_PI_SUPP"; break;
                case "attachment:pistol_flashlight": componentName = "COMPONENT_AT_PI_FLSH"; break;
                case "attachment:rifle_suppressor": componentName = "COMPONENT_AT_AR_SUPP"; break;
                case "attachment:rifle_grip": componentName = "COMPONENT_AT_AR_AFGRIP"; break;
                case "attachment:rifle_flashlight": componentName = "COMPONENT_AT_AR_FLSH"; break;
                case "attachment:scope_small": componentName = "COMPONENT_AT_SCOPE_SMALL"; break;
                case "attachment:scope_medium": componentName = "COMPONENT_AT_SCOPE_MEDIUM"; break;
                case "attachment:scope_large": componentName = "COMPONENT_AT_SCOPE_LARGE"; break;
                default: return false;
            }

            var inventory = Game.LocalPlayer.Character.Inventory;
            var equipped = inventory.EquippedWeapon;
            if (equipped != null && WeaponMatchesAttachment(equipped.Hash.ToString(), itemId))
            {
                inventory.AddComponentToWeapon(equipped.Asset, componentName);
                RecordWeaponComponent(equipped.Hash, componentName);
                return true;
            }

            foreach (var weapon in inventory.Weapons)
            {
                if (equipped != null && weapon.Hash == equipped.Hash) continue;
                if (!WeaponMatchesAttachment(weapon.Hash.ToString(), itemId)) continue;
                inventory.AddComponentToWeapon(weapon.Asset, componentName);
                RecordWeaponComponent(weapon.Hash, componentName);
                return true;
            }
            return false;
        }

        private static void RecordWeaponComponent(WeaponHash hash, string componentName)
        {
            ItemDefinition definition;
            if (!TryGetWeaponDefinition(hash, out definition)) return;
            var stack = _player.Items.FirstOrDefault(x =>
                string.Equals(x.DefinitionId, definition.Id, StringComparison.OrdinalIgnoreCase));
            if (stack == null)
            {
                var addResult = _transactions.Add(_player, definition.Id, 1);
                if (!addResult.Succeeded) return;
                stack = _player.Items.Last(x =>
                    string.Equals(x.DefinitionId, definition.Id, StringComparison.OrdinalIgnoreCase));
            }
            if (stack.Metadata == null)
                stack.Metadata = new System.Collections.Generic.Dictionary<string, string>(StringComparer.Ordinal);
            string existing;
            stack.Metadata.TryGetValue("components", out existing);
            var components = (existing ?? string.Empty).Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            if (components.Contains(componentName, StringComparer.OrdinalIgnoreCase)) return;
            components.Add(componentName);
            stack.Metadata["components"] = string.Join("|", components);
            _player.Revision++;
        }

        private static bool ApplyStoredWeaponComponents(PedInventory inventory, WeaponDescriptor weapon, ItemStack stack)
        {
            if (inventory == null || weapon == null || stack == null || stack.Metadata == null) return true;
            string stored;
            if (!stack.Metadata.TryGetValue("components", out stored) || string.IsNullOrWhiteSpace(stored)) return true;
            try
            {
                foreach (var component in stored.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
                    inventory.AddComponentToWeapon(weapon.Asset, component);
                return true;
            }
            catch (Exception ex)
            {
                Game.LogTrivial("[AdvancedInventory] Could not restore weapon attachment: " + ex.Message);
                return false;
            }
        }

        private static bool WeaponMatchesAttachment(string weaponName, string attachmentId)
        {
            var name = NormalizeWeaponName(weaponName);
            switch (attachmentId)
            {
                case "attachment:pistol_suppressor":
                case "attachment:pistol_flashlight":
                    return name.Contains("PISTOL") || name.Contains("REVOLVER");
                case "attachment:rifle_suppressor":
                case "attachment:rifle_grip":
                case "attachment:rifle_flashlight":
                    return name.Contains("RIFLE") || name.Contains("CARBINE") ||
                        name.Contains("SMG") || name.Contains("COMBATMG") || name == "MG";
                case "attachment:scope_small":
                    return name.Contains("RIFLE") || name.Contains("CARBINE") || name.Contains("SMG");
                case "attachment:scope_medium":
                    return name.Contains("RIFLE") || name.Contains("CARBINE") || name.Contains("SNIPER");
                case "attachment:scope_large":
                    return name.Contains("SNIPER") || name.Contains("MARKSMANRIFLE") ||
                        name.Contains("PRECISIONRIFLE");
                default: return false;
            }
        }

        private static bool TryApplyAmmoPack(string itemId)
        {
            var packSize = 0;
            if (itemId == "ammo:pistol") packSize = 24;
            else if (itemId == "ammo:smg") packSize = 48;
            else if (itemId == "ammo:rifle") packSize = 60;
            else if (itemId == "ammo:mg") packSize = 100;
            else if (itemId == "ammo:shotgun") packSize = 12;
            else if (itemId == "ammo:beanbag") packSize = 8;
            else if (itemId == "ammo:taser") packSize = 2;
            else if (itemId == "ammo:sniper") packSize = 10;
            else if (itemId == "ammo:grenade") packSize = 5;
            else if (itemId == "ammo:rocket") packSize = 2;
            else if (itemId == "ammo:firework") packSize = 5;
            else if (itemId == "ammo:flare") packSize = 5;
            else if (itemId == "ammo:railgun") packSize = 1;
            if (packSize <= 0) return false;

            var inventory = Game.LocalPlayer.Character.Inventory;
            var equipped = inventory.EquippedWeapon;
            if (equipped != null && WeaponMatchesAmmoType(equipped.Hash.ToString(), itemId) &&
                TryAddAmmoToWeapon(equipped, packSize)) return true;

            foreach (var weapon in inventory.Weapons)
            {
                if (equipped != null && weapon.Hash == equipped.Hash) continue;
                if (!WeaponMatchesAmmoType(weapon.Hash.ToString(), itemId)) continue;
                if (TryAddAmmoToWeapon(weapon, packSize)) return true;
            }
            return false;
        }

        private static bool TryAddAmmoToWeapon(WeaponDescriptor weapon, int packSize)
        {
            var currentAmmo = (int)weapon.Ammo;
            var maximumAmmo = (int)weapon.MaximumAmmo;
            if (maximumAmmo <= currentAmmo) return false;
            var newAmmo = Math.Min(maximumAmmo, currentAmmo + packSize);
            if (newAmmo <= currentAmmo) return false;
            weapon.Ammo = (short)Math.Min(short.MaxValue, newAmmo);
            return true;
        }

        private static bool WeaponMatchesAmmoType(string weaponName, string ammoType)
        {
            var name = NormalizeWeaponName(weaponName);
            switch (ammoType)
            {
                case "ammo:pistol": return name.Contains("PISTOL") || name.Contains("REVOLVER");
                case "ammo:smg": return name.Contains("SMG") || name.Contains("MACHINEPISTOL") ||
                    name.Contains("COMBATPDW") || name.Contains("TECPISTOL");
                case "ammo:rifle": return (name.Contains("RIFLE") || name.Contains("CARBINE")) &&
                    !name.Contains("SNIPER") && !name.Contains("MARKSMAN") && !name.Contains("PRECISION");
                case "ammo:mg": return name == "MG" || name.Contains("COMBATMG") ||
                    name.Contains("GUSENBERG") || name.Contains("MINIGUN");
                case "ammo:shotgun": return name.Contains("SHOTGUN") && name != "SAWEDOFFSHOTGUN";
                case "ammo:beanbag": return name == "SAWEDOFFSHOTGUN";
                case "ammo:taser": return name == "STUNGUN";
                case "ammo:sniper": return name.Contains("SNIPER") || name.Contains("MARKSMANRIFLE") ||
                    name.Contains("PRECISIONRIFLE");
                case "ammo:grenade": return name.Contains("GRENADELAUNCHER") || name.Contains("EMP");
                case "ammo:rocket": return name == "RPG" || name.Contains("HOMINGLAUNCHER");
                case "ammo:railgun": return name.Contains("RAILGUN");
                case "ammo:firework": return name == "FIREWORK";
                case "ammo:flare": return name == "FLAREGUN";
                default: return false;
            }
        }

        private static bool OnItemUseRequested(ItemStack item)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.DefinitionId)) return false;
            try
            {
                var ped = Game.LocalPlayer.Character;
                if (!ped.IsAlive) return false;
                var id = item.DefinitionId.ToLowerInvariant();
                if (id.StartsWith("ammo:", StringComparison.Ordinal)) return TryApplyAmmoPack(id);
                if (id.StartsWith("attachment:", StringComparison.Ordinal)) return TryApplyWeaponAttachment(id);
                if (id == "item:bodyarmor")
                {
                    if (ped.Armor >= 100) return false;
                    ped.Armor = 100;
                    return true;
                }

                int healing = 0;
                if (id == "item:medkit") healing = 50;
                else if (id == "item:largemedicalpack") healing = 100;
                else if (id.StartsWith("food:", StringComparison.Ordinal)) healing = 10;
                else if (id == "drink:water" || id == "drink:coffee") healing = 5;

                if (healing <= 0 || ped.Health >= ped.MaxHealth) return false;
                ped.Health = Math.Min(ped.MaxHealth, ped.Health + healing);
                return true;
            }
            catch (Exception ex)
            {
                Game.LogTrivial("[AdvancedInventory] Item use failed: " + ex.Message);
                return false;
            }
        }

        private static string NormalizeWeaponName(string value)
        {
            var normalized = new string((value ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
            if (normalized == "KNUCKLE") return "KNUCKLEDUSTER";
            if (normalized == "SAWNOFFSHOTGUN") return "SAWEDOFFSHOTGUN";
            return normalized;
        }

        private static bool TryGetWeaponDefinition(WeaponHash hash, out ItemDefinition definition)
        {
            var normalized = NormalizeWeaponName(hash.ToString());
            foreach (var entry in _catalog.Items)
            {
                var candidate = entry.Value;
                if (string.IsNullOrWhiteSpace(candidate.WeaponModel)) continue;
                var model = candidate.WeaponModel;
                if (model.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase))
                    model = model.Substring("WEAPON_".Length);
                if (NormalizeWeaponName(model) == normalized)
                {
                    definition = candidate;
                    return true;
                }
            }
            definition = null;
            return false;
        }

        private static bool TryParseWeaponHash(string model, out WeaponHash hash)
        {
            var normalized = NormalizeWeaponName(model);
            foreach (var name in Enum.GetNames(typeof(WeaponHash)))
            {
                if (NormalizeWeaponName(name) != normalized) continue;
                hash = (WeaponHash)Enum.Parse(typeof(WeaponHash), name);
                return true;
            }
            hash = default(WeaponHash);
            return false;
        }

        private static bool OnInventoryTransferCommitted(InventoryTransferEventArgs transfer)
        {
            if (transfer == null || transfer.Item == null) return false;
            if (_context != null && string.Equals(_context.Kind, "PrPedSearch", StringComparison.OrdinalIgnoreCase))
                return TryTransferPrPedItem(transfer);
            if (_context != null && string.Equals(_context.Kind, "PrVehicleSearch", StringComparison.OrdinalIgnoreCase))
                return false;
            ItemDefinition definition;
            if (!_catalog.TryGet(transfer.Item.DefinitionId, out definition)) return false;
            if (string.IsNullOrWhiteSpace(definition.WeaponModel)) return true;

            var model = definition.WeaponModel;
            if (model.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase))
                model = model.Substring("WEAPON_".Length);
            WeaponHash hash;
            if (!TryParseWeaponHash(model, out hash))
            {
                Game.LogTrivial("[AdvancedInventory] Unsupported weapon model for GTA transfer: " + definition.WeaponModel);
                return false;
            }

            try
            {
                var playerInventory = Game.LocalPlayer.Character.Inventory;
                var ammo = GetStackAmmo(transfer.Item);

                if (_context != null && string.Equals(_context.Kind, "PedSearch", StringComparison.OrdinalIgnoreCase))
                {
                    if (_targetPed == null || !_targetPed.IsValid()) return false;
                    var suspectInventory = _targetPed.Inventory;

                    // Standalone suspect search is a take-only context. Do not give weapons to suspects.
                    if (transfer.SourceSide != InventorySide.Context || transfer.DestinationSide != InventorySide.Player)
                        return false;
                    if (playerInventory.Weapons.Contains(hash)) return false;
                    if (!suspectInventory.Weapons.Remove(hash)) return false;

                    try
                    {
                        if (playerInventory.GiveNewWeapon(hash, ammo, false) != null) return true;
                    }
                    catch { }
                    try { suspectInventory.GiveNewWeapon(hash, ammo, false); } catch { }
                    return false;
                }

                if (transfer.SourceSide == InventorySide.Player && transfer.DestinationSide == InventorySide.Context)
                    return playerInventory.Weapons.Remove(hash);

                if (transfer.SourceSide == InventorySide.Context && transfer.DestinationSide == InventorySide.Player)
                {
                    if (playerInventory.Weapons.Contains(hash)) return false;
                    var addedWeapon = playerInventory.GiveNewWeapon(hash, ammo, false);
                    if (addedWeapon == null) return false;
                    if (ApplyStoredWeaponComponents(playerInventory, addedWeapon, transfer.Item)) return true;
                    playerInventory.Weapons.Remove(hash);
                    return false;
                }
                return false;
            }
            catch (Exception ex)
            {
                Game.LogTrivial("[AdvancedInventory] GTA weapon transfer failed: " + ex.Message);
                return false;
            }
        }

        private static short GetStackAmmo(ItemStack stack)
        {
            short ammo = 0;
            string ammoText;
            int parsed;
            if (stack != null && stack.Metadata != null &&
                stack.Metadata.TryGetValue("ammo", out ammoText) &&
                int.TryParse(ammoText, out parsed))
                ammo = (short)Math.Max(0, Math.Min(short.MaxValue, parsed));
            return ammo;
        }

        private static InventoryContainer SafeLoadContainer(string path, string label)
        {
            try { return _inventoryStore.Load(path); }
            catch (Exception ex)
            {
                Game.LogTrivial("[AdvancedInventory] Could not load " + label + " save; starting an empty container. The invalid save was preserved/quarantined: " + ex.Message);
                return null;
            }
        }

        private static List<EvidenceRecord> SafeLoadEvidence(string path)
        {
            try { return _evidenceStore.Load(path); }
            catch (Exception ex)
            {
                Game.LogTrivial("[AdvancedInventory] Evidence records could not be loaded: " + ex.Message);
                return new List<EvidenceRecord>();
            }
        }

        private static bool OnEvidenceRequested(InventorySide side, ItemStack item)
        {
            if (side != InventorySide.Context || item == null || _context == null ||
                !string.Equals(_context.Kind, "PedSearch", StringComparison.OrdinalIgnoreCase) ||
                _targetPed == null || !_targetPed.IsValid()) return false;

            var evidenceBag = _player.Items.FirstOrDefault(x =>
                string.Equals(x.DefinitionId, "item:evidencebag", StringComparison.OrdinalIgnoreCase));
            if (evidenceBag == null || evidenceBag.Quantity < 1) return false;

            ItemDefinition definition;
            if (!_catalog.TryGet(item.DefinitionId, out definition) ||
                string.IsNullOrWhiteSpace(definition.WeaponModel)) return false;

            var model = definition.WeaponModel.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase)
                ? definition.WeaponModel.Substring("WEAPON_".Length) : definition.WeaponModel;
            WeaponHash hash;
            if (!TryParseWeaponHash(model, out hash)) return false;

            var suspectInventory = _targetPed.Inventory;
            if (!suspectInventory.Weapons.Remove(hash)) return false;

            var position = _targetPed.Position;
            var record = new EvidenceRecord
            {
                EvidenceId = Guid.NewGuid().ToString("N"),
                ItemDefinitionId = item.DefinitionId,
                Metadata = item.Metadata == null
                    ? new Dictionary<string, string>(StringComparer.Ordinal)
                    : new Dictionary<string, string>(item.Metadata, StringComparer.Ordinal),
                SourceType = "PedSearch",
                SourceId = _targetPed.Handle.ToString(),
                CapturedUtc = DateTime.UtcNow,
                X = position.X,
                Y = position.Y,
                Z = position.Z
            };

            _evidenceRecords.Add(record);
            try
            {
                _evidenceStore.Save(_evidenceSavePath, _evidenceRecords);
            }
            catch (Exception ex)
            {
                _evidenceRecords.Remove(record);
                try
                {
                    var restored = suspectInventory.GiveNewWeapon(hash, GetStackAmmo(item), false);
                    if (restored != null) ApplyStoredWeaponComponents(suspectInventory, restored, item);
                }
                catch { }
                Game.LogTrivial("[AdvancedInventory] Evidence save failed; suspect weapon was restored when possible: " + ex.Message);
                return false;
            }

            evidenceBag.Quantity--;
            if (evidenceBag.Quantity <= 0) _player.Items.Remove(evidenceBag);
            _player.Revision++;
            SavePlayerInventory(false);
            Game.LogTrivial("[AdvancedInventory] Evidence record created: " + record.EvidenceId);
            return true;
        }

        private static QuickSlotBindings SafeLoadQuickSlots(string path)
        {
            try { return _quickSlotStore.Load(path); }
            catch (Exception ex)
            {
                Game.LogTrivial("[AdvancedInventory] Quick-slot save could not be loaded; using empty slots: " + ex.Message);
                return new QuickSlotBindings();
            }
        }

        private static void SavePlayerInventory(bool force)
        {
            if (_inventoryStore == null) return;
            if (_player != null && !string.IsNullOrEmpty(_playerSavePath) &&
                (force || _player.Revision != _lastSavedRevision))
            {
                try
                {
                    _inventoryStore.Save(_playerSavePath, _player);
                    _lastSavedRevision = _player.Revision;
                    Game.LogTrivial("[AdvancedInventory] Player inventory saved.");
                }
                catch (Exception ex) { Game.LogTrivial("[AdvancedInventory] Player inventory save failed: " + ex); }
            }
            if (_context != null && !string.IsNullOrEmpty(_contextSavePath) &&
                (force || _context.Revision != _lastSavedContextRevision))
            {
                try
                {
                    _inventoryStore.Save(_contextSavePath, _context);
                    _lastSavedContextRevision = _context.Revision;
                    Game.LogTrivial("[AdvancedInventory] Local storage saved.");
                }
                catch (Exception ex) { Game.LogTrivial("[AdvancedInventory] Local storage save failed: " + ex); }
            }
        }

        public static void OnUnload(bool isTerminating)
        {
            _running = false;
            try { SavePlayerInventory(true); } catch { }
            try { Game.FrameRender -= OnFrameRender; } catch { }
            try { if (_prAdapter != null) _prAdapter.Dispose(); } catch { }
            foreach (var npc in _armoryNpcs.Values)
            {
                try
                {
                    if (npc != null && npc.IsValid())
                    {
                        var delete = npc.GetType().GetMethod("Delete", Type.EmptyTypes);
                        if (delete != null) delete.Invoke(npc, null);
                    }
                }
                catch { }
            }
            _armoryNpcs.Clear();
            try { AppDomain.CurrentDomain.AssemblyResolve -= ResolveDependency; } catch { }
            Game.LogTrivial("[AdvancedInventory] RPH host unloaded.");
        }
    }

    internal sealed class ArmoryLocation
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
        public double Heading { get; set; }
        public double Radius { get; set; }
        public double MaxWeight { get; set; }
        public int MaxSlots { get; set; }
        public string NpcModel { get; set; }
        public string Interaction { get; set; }
        public bool SpawnNpc { get; set; }
    }

    internal sealed class TargetOption
    {
        public string Label { get; private set; }
        public Action Action { get; private set; }
        public TargetOption(string label, Action action) { Label = label; Action = action; }
    }
}
