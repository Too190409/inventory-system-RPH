using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Rage;

namespace AdvancedInventory.RphHost
{
    internal sealed class PrModeAdapter : IDisposable
    {
        private readonly Assembly _assembly;
        private readonly MethodInfo _getPedSearchItems;
        private readonly MethodInfo _getVehicleSearchItems;
        private readonly MethodInfo _getPedHasBeenPatDown;
        private readonly MethodInfo _getVehicleHasBeenSearched;
        private readonly MethodInfo _removeFirearmFromPed;
        private readonly MethodInfo _giveFirearmToPed;
        private readonly MethodInfo _removeWeaponFromPed;
        private readonly MethodInfo _giveWeaponToPed;
        private readonly List<Tuple<EventInfo, Delegate>> _subscriptions = new List<Tuple<EventInfo, Delegate>>();
        private readonly Action<string> _log;

        private PrModeAdapter(Assembly assembly, Action<string> log)
        {
            _assembly = assembly;
            _log = log;
            var types = GetTypesSafe(assembly);
            var searchApi = types.FirstOrDefault(x => x.Name == "SearchItemsAPI" || x.Name == "SearchItemAPI");
            var pedApi = types.FirstOrDefault(x => x.Name == "PedAPI");
            if (searchApi == null || pedApi == null)
                throw new InvalidOperationException("Policing Redefined SearchItemsAPI or PedAPI type was not found.");

            var firearmType = types.FirstOrDefault(x => x.Name == "FirearmItem");
            var weaponType = types.FirstOrDefault(x => x.Name == "WeaponItem");
            _getPedSearchItems = FindStaticMethod(searchApi, "GetPedSearchItems", typeof(Ped));
            _getVehicleSearchItems = FindStaticMethod(searchApi, "GetVehicleSearchItems", typeof(Vehicle));
            _getPedHasBeenPatDown = FindStaticMethod(pedApi, "GetPedHasBeenPatDown", typeof(Ped));
            _getVehicleHasBeenSearched = FindStaticMethod(types, "GetHasVehicleBeenSearched", typeof(Vehicle));
            _removeFirearmFromPed = firearmType == null ? null : FindStaticMethod(pedApi, "RemoveFirearmFromPed", typeof(Ped), firearmType);
            _giveFirearmToPed = firearmType == null ? null : FindStaticMethod(pedApi, "GiveFirearmToPed", typeof(Ped), firearmType, typeof(short), typeof(bool));
            _removeWeaponFromPed = weaponType == null ? null : FindStaticMethod(pedApi, "RemoveWeaponFromPed", typeof(Ped), weaponType);
            _giveWeaponToPed = weaponType == null ? null : FindStaticMethod(pedApi, "GiveWeaponToPed", typeof(Ped), weaponType, typeof(short), typeof(bool));

            if (_getPedSearchItems == null || _getVehicleSearchItems == null)
                throw new InvalidOperationException("Policing Redefined search item getter methods were not found.");
            if (_getPedHasBeenPatDown == null)
                _log("[AdvancedInventory] PR ped searched-state API is missing; arrest-triggered searches will stay closed.");
            if (_getVehicleHasBeenSearched == null)
                _log("[AdvancedInventory] PR vehicle searched-state API is missing; vehicle auto-search will stay closed.");
            if (_removeFirearmFromPed == null || _giveFirearmToPed == null)
                _log("[AdvancedInventory] PR firearm transfer API is incomplete; FirearmItem entries will be read-only.");
            if (_removeWeaponFromPed == null || _giveWeaponToPed == null)
                _log("[AdvancedInventory] PR weapon transfer API is incomplete; WeaponItem entries will be read-only.");
        }

        public static PrModeAdapter Create(string gameDirectory, Action<Ped> pedSearchRequested,
            Action<Vehicle> vehicleSearchRequested, Action<string> log)
        {
            var assembly = FindAssembly(gameDirectory, log);
            if (assembly == null) throw new FileNotFoundException("PolicingRedefined.dll was not found or loaded.");
            var adapter = new PrModeAdapter(assembly, log);
            var types = GetTypesSafe(assembly);
            adapter.Subscribe(types, "OnPedPatDown", (Action<Ped>)pedSearchRequested);
            adapter.Subscribe(types, "OnDeadPedSearched", (Action<Ped>)pedSearchRequested);
            adapter.Subscribe(types, "OnPedArrested", new Action<Ped, Ped, bool>((ped, officer, frontCuffs) =>
            {
                pedSearchRequested(ped);
            }));
            adapter.Subscribe(types, "OnVehicleStopped", (Action<Vehicle>)(vehicle =>
            {
                vehicleSearchRequested(vehicle);
            }));
            return adapter;
        }

        public IList<object> GetPedSearchItems(Ped ped)
        {
            return InvokeItems(_getPedSearchItems, ped);
        }

        public IList<object> GetVehicleSearchItems(Vehicle vehicle)
        {
            return InvokeItems(_getVehicleSearchItems, vehicle);
        }

        public bool HasPedBeenPatDown(Ped ped)
        {
            if (_getPedHasBeenPatDown == null || ped == null) return false;
            try { return Convert.ToBoolean(_getPedHasBeenPatDown.Invoke(null, new object[] { ped })); }
            catch { return false; }
        }

        public bool HasVehicleBeenSearched(Vehicle vehicle)
        {
            if (_getVehicleHasBeenSearched == null || vehicle == null) return false;
            try { return Convert.ToBoolean(_getVehicleHasBeenSearched.Invoke(null, new object[] { vehicle })); }
            catch { return true; }
        }

        public bool TryTakePedItem(Ped ped, Ped player, object searchItem, short ammo, out string error)
        {
            error = null;
            if (ped == null || player == null || searchItem == null)
            {
                error = "Missing ped or search item.";
                return false;
            }

            var typeName = searchItem.GetType().Name;
            var remove = typeName == "FirearmItem" ? _removeFirearmFromPed :
                typeName == "WeaponItem" ? _removeWeaponFromPed : null;
            var give = typeName == "FirearmItem" ? _giveFirearmToPed :
                typeName == "WeaponItem" ? _giveWeaponToPed : null;
            if (remove == null || give == null)
            {
                error = "Only Policing Redefined FirearmItem and WeaponItem entries support taking.";
                return false;
            }

            var removed = false;
            try
            {
                remove.Invoke(null, new object[] { ped, searchItem });
                removed = true;
                give.Invoke(null, new object[] { player, searchItem, ammo, false });
                return true;
            }
            catch (Exception ex)
            {
                if (removed)
                {
                    try { give.Invoke(null, new object[] { ped, searchItem, ammo, false }); }
                    catch (Exception restoreError)
                    {
                        _log("[AdvancedInventory] PR rollback failed after take error: " + restoreError.Message);
                    }
                }
                error = Unwrap(ex).Message;
                _log("[AdvancedInventory] PR item transfer failed: " + error);
                return false;
            }
        }

        private IList<object> InvokeItems(MethodInfo method, object entity)
        {
            try
            {
                var value = method.Invoke(null, new[] { entity }) as IEnumerable;
                if (value == null) return new List<object>();
                return value.Cast<object>().Where(x => x != null).ToList();
            }
            catch (Exception ex)
            {
                _log("[AdvancedInventory] PR search item query failed: " + Unwrap(ex).Message);
                return new List<object>();
            }
        }

        private void Subscribe(Type[] types, string eventName, Delegate callback)
        {
            foreach (var type in types)
            {
                var eventInfo = type.GetEvent(eventName, BindingFlags.Public | BindingFlags.Static);
                if (eventInfo == null || eventInfo.EventHandlerType == null) continue;
                try
                {
                    var handler = Delegate.CreateDelegate(eventInfo.EventHandlerType, callback.Target, callback.Method);
                    eventInfo.AddEventHandler(null, handler);
                    _subscriptions.Add(Tuple.Create(eventInfo, handler));
                    _log("[AdvancedInventory] Subscribed to PR event " + eventName + ".");
                    return;
                }
                catch (Exception ex)
                {
                    _log("[AdvancedInventory] Could not subscribe to PR event " + eventName + ": " + ex.Message);
                }
            }
            _log("[AdvancedInventory] PR event not found: " + eventName);
        }

        public void Dispose()
        {
            foreach (var subscription in _subscriptions)
            {
                try { subscription.Item1.RemoveEventHandler(null, subscription.Item2); }
                catch { }
            }
            _subscriptions.Clear();
        }

        private static Assembly FindAssembly(string gameDirectory, Action<string> log)
        {
            var loaded = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(x => string.Equals(x.GetName().Name, "PolicingRedefined", StringComparison.OrdinalIgnoreCase));
            if (loaded != null) return loaded;

            var candidates = new[]
            {
                Path.Combine(gameDirectory, "Plugins", "LSPDFR", "PolicingRedefined.dll"),
                Path.Combine(gameDirectory, "plugins", "LSPDFR", "PolicingRedefined.dll"),
                Path.Combine(gameDirectory, "Plugins", "LSPDFR", "PolicingRedefined", "PolicingRedefined.dll"),
                Path.Combine(gameDirectory, "plugins", "LSPDFR", "PolicingRedefined", "PolicingRedefined.dll")
            };
            foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!File.Exists(candidate)) continue;
                try { return Assembly.LoadFrom(candidate); }
                catch (Exception ex) { log("[AdvancedInventory] Could not load PR assembly from " + candidate + ": " + ex.Message); }
            }
            return null;
        }

        private static Type[] GetTypesSafe(Assembly assembly)
        {
            try { return assembly.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { return ex.Types.Where(x => x != null).ToArray(); }
        }

        private static MethodInfo FindStaticMethod(Type type, string name, params Type[] parameterTypes)
        {
            if (type == null) return null;
            return type.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .FirstOrDefault(method =>
                {
                    if (method.Name != name) return false;
                    var parameters = method.GetParameters();
                    if (parameters.Length != parameterTypes.Length) return false;
                    for (var i = 0; i < parameters.Length; i++)
                        if (parameters[i].ParameterType != parameterTypes[i]) return false;
                    return true;
                });
        }

        private static MethodInfo FindStaticMethod(Type[] types, string name, params Type[] parameterTypes)
        {
            foreach (var type in types)
            {
                var method = FindStaticMethod(type, name, parameterTypes);
                if (method != null) return method;
            }
            return null;
        }

        private static Exception Unwrap(Exception exception)
        {
            var target = exception as TargetInvocationException;
            return target != null && target.InnerException != null ? target.InnerException : exception;
        }
    }
}
