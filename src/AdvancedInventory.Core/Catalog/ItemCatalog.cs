using System;
using System.Collections.Generic;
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
    }
}
