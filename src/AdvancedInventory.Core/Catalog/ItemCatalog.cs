using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using AdvancedInventory.Core.Domain;

namespace AdvancedInventory.Core.Catalog
{
    public sealed class ItemCatalogDocument
    {
        public int SchemaVersion { get; set; }
        public List<ItemDefinition> Items { get; set; }
    }

    public sealed class ItemCatalog
    {
        private readonly Dictionary<string, ItemDefinition> _items;
        private ItemCatalog(Dictionary<string, ItemDefinition> items) { _items = items; }
        public IReadOnlyDictionary<string, ItemDefinition> Items { get { return _items; } }

        public bool TryGet(string id, out ItemDefinition definition)
        {
            return _items.TryGetValue(id ?? string.Empty, out definition);
        }

        public ItemDefinition GetRequired(string id)
        {
            ItemDefinition definition;
            if (!TryGet(id, out definition)) throw new KeyNotFoundException("Item definition not found: " + id);
            return definition;
        }

        public bool AddRuntimeDefinition(ItemDefinition definition)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            definition.Validate();
            if (_items.ContainsKey(definition.Id)) return false;
            _items.Add(definition.Id, definition);
            return true;
        }

        public static ItemCatalog FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new ArgumentException("Item catalog JSON is empty.", nameof(json));
            var document = JsonConvert.DeserializeObject<ItemCatalogDocument>(json);
            if (document == null || document.SchemaVersion != 1 || document.Items == null)
                throw new InvalidOperationException("Unsupported or invalid item catalog document.");

            var map = new Dictionary<string, ItemDefinition>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in document.Items)
            {
                if (item == null) throw new InvalidOperationException("Catalog contains a null item.");
                item.Validate();
                if (map.ContainsKey(item.Id)) throw new InvalidOperationException("Duplicate item ID: " + item.Id);
                map.Add(item.Id, item);
            }
            return new ItemCatalog(map);
        }

        // INI catalog format: [Category] followed by stable-id = display name.
        // Optional future-compatible keys can be added without changing item IDs.
        public static ItemCatalog FromIni(string ini)
        {
            if (string.IsNullOrWhiteSpace(ini)) throw new ArgumentException("Item catalog INI is empty.", nameof(ini));
            var map = new Dictionary<string, ItemDefinition>(StringComparer.OrdinalIgnoreCase);
            var category = "Miscellaneous";
            using (var reader = new StringReader(ini))
            {
                string line;
                var lineNumber = 0;
                while ((line = reader.ReadLine()) != null)
                {
                    lineNumber++;
                    var value = line.Trim();
                    if (value.Length == 0 || value.StartsWith(";") || value.StartsWith("#")) continue;
                    if (value.StartsWith("[") && value.EndsWith("]"))
                    {
                        category = value.Substring(1, value.Length - 2).Trim();
                        if (category.Length == 0) category = "Miscellaneous";
                        continue;
                    }

                    var separator = value.IndexOf('=');
                    if (separator <= 0)
                        throw new FormatException("Invalid item catalog entry at line " + lineNumber + ".");

                    var id = value.Substring(0, separator).Trim();
                    var label = value.Substring(separator + 1).Trim();
                    if (id.Length == 0 || label.Length == 0)
                        throw new FormatException("Item ID and display name are required at line " + lineNumber + ".");
                    if (map.ContainsKey(id))
                        throw new FormatException("Duplicate item ID at line " + lineNumber + ": " + id);

                    var prefixSeparator = id.IndexOf(':');
                    var prefix = prefixSeparator > 0 ? id.Substring(0, prefixSeparator).ToLowerInvariant() : string.Empty;
                    var weaponModel = prefix == "weapon" && prefixSeparator >= 0
                        ? id.Substring(prefixSeparator + 1).ToUpperInvariant()
                        : null;
                    var isWeapon = prefix == "weapon";
                    var definition = new ItemDefinition
                    {
                        Id = id,
                        Label = label,
                        Description = string.Empty,
                        Icon = ResolveIconPath(id, weaponModel),
                        Category = category,
                        Weight = isWeapon ? 1.0 : 0.1,
                        StackLimit = isWeapon ? 1 : 50,
                        Usable = true,
                        Equippable = isWeapon,
                        WeaponModel = weaponModel
                    };
                    definition.Validate();
                    map.Add(id, definition);
                }
            }

            if (map.Count == 0) throw new InvalidOperationException("Item catalog contains no entries.");
            return new ItemCatalog(map);
        }

        private static string ResolveIconPath(string id, string weaponModel)
        {
            if (!string.IsNullOrWhiteSpace(weaponModel))
                return "images/" + weaponModel + ".png";

            switch ((id ?? string.Empty).ToLowerInvariant())
            {
                case "item:radio": return "images/radio.png";
                case "item:carkey": return "images/carkey.png";
                case "item:money": return "images/money.png";
                case "item:bodyarmor": return "images/bodyarmor.png";
                case "item:evidencebag": return "images/evidence_bag.png";
                case "item:medkit": return "images/medikit.png";
                case "item:bandage": return "images/bandage.png";
                case "item:driver_license": return "images/driver_license.png";
                case "item:smartphone": return "images/smartphone.png";
                case "attachment:pistol_suppressor":
                case "attachment:rifle_suppressor": return "images/at_suppressor.png";
                case "attachment:pistol_flashlight":
                case "attachment:rifle_flashlight": return "images/at_flashlight.png";
                case "attachment:rifle_grip": return "images/at_grip.png";
                case "attachment:scope_small": return "images/at_scope_small.png";
                case "attachment:scope_medium": return "images/at_scope_medium.png";
                case "attachment:scope_large": return "images/at_scope_large.png";
                default: return "images/placeholder.png";
            }
        }

        private static string SafeFileName(string value)
        {
            foreach (var invalid in Path.GetInvalidFileNameChars()) value = value.Replace(invalid, '_');
            return value.Replace(':', '_').Replace('/', '_').Replace('\\', '_');
        }    }
}
