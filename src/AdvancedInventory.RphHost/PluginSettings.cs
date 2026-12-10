using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace AdvancedInventory.RphHost
{
    internal enum InventoryMode
    {
        Standalone,
        PolicingRedefined
    }

    internal sealed class PluginSettings
    {
        public InventoryMode Mode { get; private set; }
        public bool Enabled { get; private set; }
        public Keys InventoryKey { get; private set; }
        public Keys UseItemKey { get; private set; }
        public Keys EvidenceKey { get; private set; }
        public Keys CancelKey { get; private set; }
        public bool ReplaceWeaponWheel { get; private set; }
        public double MaxWeight { get; private set; }
        public int MaxSlots { get; private set; }
        public int AutosaveSeconds { get; private set; }
        public float UiScale { get; private set; }
        public bool DarkTheme { get; private set; }
        public bool MouseInteraction { get; private set; }
        public bool StandaloneVehicleStorage { get; private set; }
        public bool StandaloneGroundItems { get; private set; }
        public bool StandaloneArmory { get; private set; }
        public Keys VehicleStorageKey { get; private set; }
        public Keys ArmoryInteractKey { get; private set; }
        public bool StandaloneThirdEye { get; private set; }
        public Keys ThirdEyeInteractKey { get; private set; }
        public double ThirdEyeRange { get; private set; }

        // PR-only preferences. These do not load PR assemblies by themselves.
        public bool PrEnabled { get; private set; }
        public bool PrAutoOpenPedSearch { get; private set; }
        public bool PrAutoOpenVehicleSearch { get; private set; }
        public bool PrShowPedSearchItems { get; private set; }
        public bool PrShowVehicleSearchItems { get; private set; }
        public bool PrAllowTakePedSearchItems { get; private set; }
        public bool PrAllowTakeVehicleSearchItems { get; private set; }

        private PluginSettings()
        {
            Mode = InventoryMode.Standalone;
            Enabled = true;
            InventoryKey = Keys.Tab;
            UseItemKey = Keys.U;
            EvidenceKey = Keys.B;
            CancelKey = Keys.Escape;
            ReplaceWeaponWheel = true;
            MaxWeight = 30;
            MaxSlots = 40;
            AutosaveSeconds = 30;
            UiScale = 1.0f;
            DarkTheme = true;
            MouseInteraction = true;
            StandaloneVehicleStorage = true;
            StandaloneGroundItems = false;
            StandaloneArmory = true;
            VehicleStorageKey = Keys.F7;
            ArmoryInteractKey = Keys.F6;
            StandaloneThirdEye = true;
            ThirdEyeInteractKey = Keys.E;
            ThirdEyeRange = 2.5;
            PrEnabled = true;
            PrAutoOpenPedSearch = true;
            PrAutoOpenVehicleSearch = true;
            PrShowPedSearchItems = true;
            PrShowVehicleSearchItems = true;
            PrAllowTakePedSearchItems = false;
            PrAllowTakeVehicleSearchItems = false;
        }

        public static PluginSettings Load(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException("settings.ini was not found.", path);

            var values = Parse(File.ReadAllLines(path));
            var result = new PluginSettings();
            string modeText = Get(values, "", "mode", "Standalone");
            if (string.Equals(modeText, "Standalone", StringComparison.OrdinalIgnoreCase))
                result.Mode = InventoryMode.Standalone;
            else if (string.Equals(modeText, "PolicingRedefined", StringComparison.OrdinalIgnoreCase))
                result.Mode = InventoryMode.PolicingRedefined;
            else
                throw new FormatException("Invalid mode '" + modeText + "'. Use Standalone or PolicingRedefined.");

            result.Enabled = GetBool(values, "General", "enabled", true);
            result.InventoryKey = GetKey(values, "General", "inventoryKey", Keys.Tab);
            result.UseItemKey = GetKey(values, "General", "useItemKey", Keys.U);
            result.EvidenceKey = GetKey(values, "General", "evidenceKey", Keys.B);
            result.CancelKey = GetKey(values, "General", "cancelKey", Keys.Escape);
            result.ReplaceWeaponWheel = GetBool(values, "General", "replaceWeaponWheel", true);
            result.MaxWeight = GetDouble(values, "Inventory", "maxWeight", 30);
            result.MaxSlots = GetInt(values, "Inventory", "maxSlots", 40);
            result.AutosaveSeconds = GetInt(values, "Inventory", "autosaveSeconds", 30);
            result.UiScale = (float)GetDouble(values, "UI", "scale", 1.0);
            result.DarkTheme = GetBool(values, "UI", "darkTheme", true);
            result.MouseInteraction = GetBool(values, "UI", "mouseInteraction", true);

            result.StandaloneVehicleStorage = GetBool(values, "Standalone", "enableVehicleStorage", true);
            result.StandaloneGroundItems = GetBool(values, "Standalone", "enableGroundItems", false);
            result.StandaloneArmory = GetBool(values, "Standalone", "enableArmory", true);
            result.VehicleStorageKey = GetKey(values, "Standalone", "vehicleStorageKey", Keys.F7);
            result.ArmoryInteractKey = GetKey(values, "Standalone", "armoryInteractKey", Keys.F6);
            result.StandaloneThirdEye = GetBool(values, "Standalone", "enableThirdEye", true);
            result.ThirdEyeInteractKey = GetKey(values, "Standalone", "thirdEyeInteractKey", Keys.E);
            result.ThirdEyeRange = GetDouble(values, "Standalone", "thirdEyeRange", 2.5);

            result.PrEnabled = GetBool(values, "PolicingRedefined", "enabled", true);
            result.PrAutoOpenPedSearch = GetBool(values, "PolicingRedefined", "autoOpenPedSearch", true);
            result.PrAutoOpenVehicleSearch = GetBool(values, "PolicingRedefined", "autoOpenVehicleSearch", true);
            result.PrShowPedSearchItems = GetBool(values, "PolicingRedefined", "showPedSearchItems", true);
            result.PrShowVehicleSearchItems = GetBool(values, "PolicingRedefined", "showVehicleSearchItems", true);
            result.PrAllowTakePedSearchItems = GetBool(values, "PolicingRedefined", "allowTakePedSearchItems", false);
            result.PrAllowTakeVehicleSearchItems = GetBool(values, "PolicingRedefined", "allowTakeVehicleSearchItems", false);

            if (result.MaxWeight <= 0) throw new FormatException("[Inventory] maxWeight must be greater than zero.");
            if (result.MaxSlots < 1) throw new FormatException("[Inventory] maxSlots must be at least 1.");
            if (result.AutosaveSeconds < 0) throw new FormatException("[Inventory] autosaveSeconds cannot be negative.");
            if (result.UiScale < 0.6 || result.UiScale > 1.1) throw new FormatException("[UI] scale must be between 0.6 and 1.1.");
            if (result.ThirdEyeRange < 1 || result.ThirdEyeRange > 10) throw new FormatException("[Standalone] thirdEyeRange must be between 1 and 10 meters.");
            return result;
        }

        private static Dictionary<string, Dictionary<string, string>> Parse(string[] lines)
        {
            var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            string section = "";
            result[section] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    section = line.Substring(1, line.Length - 2).Trim();
                    if (!result.ContainsKey(section))
                        result[section] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    continue;
                }

                int comment = line.IndexOf(';');
                if (comment >= 0) line = line.Substring(0, comment).Trim();
                int separator = line.IndexOf('=');
                if (separator <= 0)
                    throw new FormatException("Invalid settings.ini entry at line " + (i + 1) + ".");
                string key = line.Substring(0, separator).Trim();
                string value = line.Substring(separator + 1).Trim();
                result[section][key] = value;
            }
            return result;
        }

        private static string Get(Dictionary<string, Dictionary<string, string>> values, string section, string key, string fallback)
        {
            Dictionary<string, string> entries;
            string value;
            return values.TryGetValue(section, out entries) && entries.TryGetValue(key, out value) ? value : fallback;
        }

        private static bool GetBool(Dictionary<string, Dictionary<string, string>> values, string section, string key, bool fallback)
        {
            string value = Get(values, section, key, fallback.ToString());
            bool parsed;
            if (!bool.TryParse(value, out parsed)) throw new FormatException("Invalid boolean for [" + section + "] " + key + ": " + value);
            return parsed;
        }

        private static int GetInt(Dictionary<string, Dictionary<string, string>> values, string section, string key, int fallback)
        {
            int parsed;
            string value = Get(values, section, key, fallback.ToString(CultureInfo.InvariantCulture));
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                throw new FormatException("Invalid integer for [" + section + "] " + key + ": " + value);
            return parsed;
        }

        private static double GetDouble(Dictionary<string, Dictionary<string, string>> values, string section, string key, double fallback)
        {
            double parsed;
            string value = Get(values, section, key, fallback.ToString(CultureInfo.InvariantCulture));
            if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                throw new FormatException("Invalid number for [" + section + "] " + key + ": " + value);
            return parsed;
        }

        private static Keys GetKey(Dictionary<string, Dictionary<string, string>> values, string section, string key, Keys fallback)
        {
            string value = Get(values, section, key, fallback.ToString());
            Keys parsed;
            if (!Enum.TryParse<Keys>(value, true, out parsed))
                throw new FormatException("Invalid keyboard key for [" + section + "] " + key + ": " + value);
            return parsed;
        }
    }
}
