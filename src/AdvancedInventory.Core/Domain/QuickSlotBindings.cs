using System;

namespace AdvancedInventory.Core.Domain
{
    public sealed class QuickSlotBindings
    {
        public int SchemaVersion { get; set; } = 1;
        public string[] Slots { get; set; } = new string[5];

        public string Get(int index)
        {
            ValidateIndex(index);
            if (Slots == null || Slots.Length != 5) Slots = new string[5];
            return Slots[index];
        }

        public void Set(int index, string definitionId)
        {
            ValidateIndex(index);
            if (Slots == null || Slots.Length != 5) Slots = new string[5];
            Slots[index] = string.IsNullOrWhiteSpace(definitionId) ? null : definitionId.Trim();
        }

        public void Validate()
        {
            if (SchemaVersion != 1) throw new InvalidOperationException("Unsupported quick-slot schema.");
            if (Slots == null || Slots.Length != 5) throw new InvalidOperationException("Exactly five quick slots are required.");
        }

        private static void ValidateIndex(int index)
        {
            if (index < 0 || index >= 5) throw new ArgumentOutOfRangeException(nameof(index));
        }
    }
}
