using System;
using System.Collections.Generic;
using System.Linq;
namespace AdvancedInventory.Core.Domain
{
    public sealed class ItemStack
    {
        public string InstanceId { get; set; }
        public string DefinitionId { get; set; }
        public int Quantity { get; set; }
        public Dictionary<string, string> Metadata { get; set; }
        public double? Durability { get; set; }

        public ItemStack()
        {
            InstanceId = Guid.NewGuid().ToString("N");
            Metadata = new Dictionary<string, string>(StringComparer.Ordinal);
        }

        public ItemStack(string definitionId, int quantity) : this()
        {
            DefinitionId = definitionId;
            Quantity = quantity;
        }

        public ItemStack Clone()
        {
            return new ItemStack
            {
                InstanceId = InstanceId,
                DefinitionId = DefinitionId,
                Quantity = Quantity,
                Durability = Durability,
                Metadata = Metadata == null
                    ? new Dictionary<string, string>(StringComparer.Ordinal)
                    : new Dictionary<string, string>(Metadata, StringComparer.Ordinal)
            };
        }

        public bool CanMergeWith(ItemStack other)
        {
            if (other == null || !string.Equals(DefinitionId, other.DefinitionId, StringComparison.Ordinal) || Durability != other.Durability)
                return false;
            var left = Metadata ?? new Dictionary<string, string>();
            var right = other.Metadata ?? new Dictionary<string, string>();
            return left.Count == right.Count && left.All(p => right.ContainsKey(p.Key) &&
                string.Equals(p.Value, right[p.Key], StringComparison.Ordinal));
        }
    }
}
