using System;
using System.Linq;
using AdvancedInventory.Core.Catalog;
using AdvancedInventory.Core.Domain;
namespace AdvancedInventory.Core.Services
{
    public enum InventoryOperationStatus
    {
        Success, InvalidRequest, SourceItemNotFound, UnknownItemDefinition,
        DestinationFull, DestinationOverweight, StackLimitExceeded, SameContainer
    }

    public sealed class InventoryOperationResult
    {
        public InventoryOperationStatus Status { get; private set; }
        public string Message { get; private set; }
        public bool Succeeded { get { return Status == InventoryOperationStatus.Success; } }
        private InventoryOperationResult(InventoryOperationStatus status, string message) { Status = status; Message = message; }
        public static InventoryOperationResult Ok() { return new InventoryOperationResult(InventoryOperationStatus.Success, "Transfer completed."); }
        public static InventoryOperationResult Fail(InventoryOperationStatus status, string message) { return new InventoryOperationResult(status, message); }
    }

    /// <summary>Serializes domain mutations. External game adapters must reconcile their state separately.</summary>
    public sealed class InventoryTransactionService
    {
        private readonly object _gate = new object();
        private readonly ItemCatalog _catalog;
        public InventoryTransactionService(ItemCatalog catalog) { _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog)); }

        public InventoryOperationResult Transfer(InventoryContainer source, InventoryContainer destination, string sourceInstanceId, int quantity)
        {
            if (source == null || destination == null || string.IsNullOrWhiteSpace(sourceInstanceId) || quantity < 1)
                return InventoryOperationResult.Fail(InventoryOperationStatus.InvalidRequest, "Transfer request is invalid.");
            if (ReferenceEquals(source, destination) || string.Equals(source.ContainerId, destination.ContainerId, StringComparison.Ordinal))
                return InventoryOperationResult.Fail(InventoryOperationStatus.SameContainer, "Source and destination must differ.");

            lock (_gate)
            {
                try
                {
                    source.ValidateStructure();
                    destination.ValidateStructure();
                    var sourceStack = source.Items.FirstOrDefault(x => string.Equals(x.InstanceId, sourceInstanceId, StringComparison.Ordinal));
                    if (sourceStack == null || sourceStack.Quantity < quantity)
                        return InventoryOperationResult.Fail(InventoryOperationStatus.SourceItemNotFound, "Requested quantity is unavailable.");

                    ItemDefinition definition;
                    if (!_catalog.TryGet(sourceStack.DefinitionId, out definition))
                        return InventoryOperationResult.Fail(InventoryOperationStatus.UnknownItemDefinition, "Unknown item definition: " + sourceStack.DefinitionId);

                    var moving = sourceStack.Clone();
                    moving.Quantity = quantity;
                    var destinationAfter = destination.Clone();
                    if (destinationAfter.GetCurrentWeight(_catalog.Items) + definition.Weight * quantity > destinationAfter.MaxWeight + 0.000001)
                        return InventoryOperationResult.Fail(InventoryOperationStatus.DestinationOverweight, "Destination weight limit would be exceeded.");
                    var remaining = quantity;

                    // Fill every compatible stack before allocating new slots.
                    foreach (var matching in destinationAfter.Items.Where(x => x.CanMergeWith(moving)))
                    {
                        var room = Math.Max(0, definition.StackLimit - matching.Quantity);
                        var mergeAmount = Math.Min(remaining, room);
                        matching.Quantity += mergeAmount;
                        remaining -= mergeAmount;
                        if (remaining == 0) break;
                    }

                    var newStacks = remaining == 0 ? 0 : (int)Math.Ceiling((double)remaining / definition.StackLimit);
                    if (destinationAfter.Items.Count + newStacks > destinationAfter.MaxSlots)
                        return InventoryOperationResult.Fail(InventoryOperationStatus.DestinationFull, "Destination has no free slot.");

                    while (remaining > 0)
                    {
                        var amount = Math.Min(remaining, definition.StackLimit);
                        var newStack = moving.Clone();
                        newStack.InstanceId = Guid.NewGuid().ToString("N");
                        newStack.Quantity = amount;
                        destinationAfter.Items.Add(newStack);
                        remaining -= amount;
                    }

                    var sourceAfter = source.Clone();
                    var sourceAfterStack = sourceAfter.Items.First(x => string.Equals(x.InstanceId, sourceInstanceId, StringComparison.Ordinal));
                    sourceAfterStack.Quantity -= quantity;
                    if (sourceAfterStack.Quantity == 0) sourceAfter.Items.Remove(sourceAfterStack);

                    source.ReplaceItems(sourceAfter.Items);
                    destination.ReplaceItems(destinationAfter.Items);
                    source.Revision++;
                    destination.Revision++;
                    return InventoryOperationResult.Ok();
                }
                catch (Exception ex)
                {
                    return InventoryOperationResult.Fail(InventoryOperationStatus.InvalidRequest, "Transfer aborted: " + ex.Message);
                }
            }
        }

        public InventoryOperationResult Add(InventoryContainer destination, string definitionId, int quantity)
        {
            if (destination == null || string.IsNullOrWhiteSpace(definitionId) || quantity < 1)
                return InventoryOperationResult.Fail(InventoryOperationStatus.InvalidRequest, "Add request is invalid.");
            lock (_gate)
            {
                ItemDefinition definition;
                if (!_catalog.TryGet(definitionId, out definition))
                    return InventoryOperationResult.Fail(InventoryOperationStatus.UnknownItemDefinition, "Unknown item: " + definitionId);
                destination.ValidateStructure();
                var clone = destination.Clone();
                if (clone.GetCurrentWeight(_catalog.Items) + definition.Weight * quantity > clone.MaxWeight + 0.000001)
                    return InventoryOperationResult.Fail(InventoryOperationStatus.DestinationOverweight, "Destination weight limit would be exceeded.");
                var remaining = quantity;
                foreach (var stack in clone.Items.Where(x => string.Equals(x.DefinitionId, definitionId, StringComparison.Ordinal)))
                {
                    var amount = Math.Min(remaining, Math.Max(0, definition.StackLimit - stack.Quantity));
                    stack.Quantity += amount;
                    remaining -= amount;
                    if (remaining == 0) break;
                }
                var newStacks = remaining == 0 ? 0 : (int)Math.Ceiling((double)remaining / definition.StackLimit);
                if (clone.Items.Count + newStacks > clone.MaxSlots)
                    return InventoryOperationResult.Fail(InventoryOperationStatus.DestinationFull, "Destination has no free slot.");
                while (remaining > 0)
                {
                    var amount = Math.Min(remaining, definition.StackLimit);
                    clone.Items.Add(new ItemStack(definitionId, amount));
                    remaining -= amount;
                }
                destination.ReplaceItems(clone.Items);
                destination.Revision++;
                return InventoryOperationResult.Ok();
            }
        }
    }
}
