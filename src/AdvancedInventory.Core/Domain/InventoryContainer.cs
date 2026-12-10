using System;
using System.Collections.Generic;
using System.Linq;
namespace AdvancedInventory.Core.Domain
{
    public sealed class InventoryContainer
    {
        public string ContainerId { get; set; }
        public string Kind { get; set; }
        public string OwnerId { get; set; }
        public double MaxWeight { get; set; }
        public int MaxSlots { get; set; }
        public long Revision { get; set; }
        public List<ItemStack> Items { get; set; }

        public InventoryContainer()
        {
            ContainerId = Guid.NewGuid().ToString("N");
            Kind = "Player";
            MaxWeight = 30.0;
            MaxSlots = 40;
            Items = new List<ItemStack>();
        }

        public double GetCurrentWeight(IReadOnlyDictionary<string, ItemDefinition> catalog)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            return (Items ?? new List<ItemStack>()).Where(x => x != null).Sum(stack =>
            {
                ItemDefinition definition;
                if (!catalog.TryGetValue(stack.DefinitionId ?? string.Empty, out definition))
                    throw new InvalidOperationException("Unknown item definition: " + stack.DefinitionId);
                return definition.Weight * stack.Quantity;
            });
        }

        public InventoryContainer Clone()
        {
            return new InventoryContainer
            {
                ContainerId = ContainerId, Kind = Kind, OwnerId = OwnerId,
                MaxWeight = MaxWeight, MaxSlots = MaxSlots, Revision = Revision,
                Items = (Items ?? new List<ItemStack>()).Where(x => x != null).Select(x => x.Clone()).ToList()
            };
        }

        internal void ReplaceItems(IEnumerable<ItemStack> items)
        {
            Items = items.Select(x => x.Clone()).ToList();
        }

        public void ValidateStructure()
        {
            if (string.IsNullOrWhiteSpace(ContainerId)) throw new InvalidOperationException("ContainerId is required.");
            if (double.IsNaN(MaxWeight) || double.IsInfinity(MaxWeight) || MaxWeight < 0)
                throw new InvalidOperationException("Container MaxWeight must be finite and non-negative.");
            if (MaxSlots < 0) throw new InvalidOperationException("Container MaxSlots cannot be negative.");
            if (Items == null) Items = new List<ItemStack>();
            if (Items.Any(x => x == null)) throw new InvalidOperationException("Container cannot contain null stacks.");
            if (Items.Any(x => string.IsNullOrWhiteSpace(x.InstanceId) || string.IsNullOrWhiteSpace(x.DefinitionId) || x.Quantity < 1))
                throw new InvalidOperationException("Container contains an invalid item stack.");
        }
    }
}
