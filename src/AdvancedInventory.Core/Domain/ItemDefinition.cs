using System;
namespace AdvancedInventory.Core.Domain
{
    public sealed class ItemDefinition
    {
        public string Id { get; set; }
        public string Label { get; set; }
        public string Description { get; set; }
        public string Icon { get; set; }
        public string Category { get; set; }
        public double Weight { get; set; }
        public int StackLimit { get; set; }
        public bool Usable { get; set; }
        public bool Equippable { get; set; }
        public string WeaponModel { get; set; }

        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(Id)) throw new InvalidOperationException("Item ID is required.");
            if (string.IsNullOrWhiteSpace(Label)) throw new InvalidOperationException("Item label is required: " + Id);
            if (double.IsNaN(Weight) || double.IsInfinity(Weight) || Weight < 0)
                throw new InvalidOperationException("Item weight must be finite and non-negative: " + Id);
            if (StackLimit < 1) throw new InvalidOperationException("Item StackLimit must be at least 1: " + Id);
            if (Equippable && !string.IsNullOrWhiteSpace(WeaponModel) && StackLimit != 1)
                throw new InvalidOperationException("Weapon items with a model must have StackLimit=1: " + Id);
        }
    }
}
