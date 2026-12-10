using System;
using System.Linq;
using AdvancedInventory.Core.Domain;
using AdvancedInventory.Core.Services;
using AdvancedInventory.UI.Input;
using AdvancedInventory.UI.Layout;

namespace AdvancedInventory.UI
{
    public enum InventorySide { Player, Context }

    public sealed class InventoryTransferEventArgs
    {
        public InventorySide SourceSide { get; private set; }
        public InventorySide DestinationSide { get; private set; }
        public ItemStack Item { get; private set; }

        public InventoryTransferEventArgs(InventorySide sourceSide, InventorySide destinationSide, ItemStack item)
        {
            SourceSide = sourceSide;
            DestinationSide = destinationSide;
            Item = item == null ? null : item.Clone();
        }
    }

    public sealed class InventoryUiController
    {
        private readonly int _visibleSlots;
        private readonly int _columns;
        private string _search = string.Empty;
        private bool _searchFocused;
        private string _selectedInstanceId;
        private InventorySide _selectedSide;

        public bool IsOpen { get; private set; }
        public string ContextTitle { get; set; } = "STORAGE";
        public string SearchText { get { return _search; } }
        public bool IsSearchFocused { get { return _searchFocused; } }
        public string StatusMessage { get; private set; }
        public Func<InventoryTransferEventArgs, bool> TransferCommitted { get; set; }
        public Func<ItemStack, bool> ItemUseRequested { get; set; }
        public Func<InventorySide, ItemStack, bool> EvidenceRequested { get; set; }
        public Func<ItemStack, string, bool> SearchMatcher { get; set; }

        public InventoryUiController(int visibleSlots = 20, int columns = 5)
        {
            if (visibleSlots < 1 || columns < 1) throw new ArgumentOutOfRangeException();
            _visibleSlots = visibleSlots;
            _columns = columns;
        }

        public void Open() { IsOpen = true; StatusMessage = null; }
        public void Notify(string message) { StatusMessage = message; }
        public void Close() { IsOpen = false; _selectedInstanceId = null; _search = string.Empty; _searchFocused = false; }
        public void Toggle() { if (IsOpen) Close(); else Open(); }

        public void Update(InventoryUiInput input, InventoryContainer player, InventoryContainer context,
            InventoryTransactionService transactions)
        {
            if (input == null) return;
            if (input.TogglePressed) { Toggle(); return; }
            if (!IsOpen) return;
            if (input.ClosePressed) { Close(); return; }

            if (input.BagEvidencePressed && _selectedInstanceId != null && EvidenceRequested != null)
            {
                var evidenceContainer = _selectedSide == InventorySide.Player ? player : context;
                var evidenceItem = evidenceContainer.Items.FirstOrDefault(x => x.InstanceId == _selectedInstanceId);
                if (evidenceItem != null && EvidenceRequested(_selectedSide, evidenceItem.Clone()))
                {
                    evidenceContainer.Items.Remove(evidenceItem);
                    evidenceContainer.Revision++;
                    _selectedInstanceId = null;
                    StatusMessage = "Evidence bagged.";
                    return;
                }
                StatusMessage = "Evidence bagging failed. Select a searchable item and carry an evidence bag.";
            }

            if (input.RightClickPressed && _selectedInstanceId != null && _selectedSide == InventorySide.Context &&
                EvidenceRequested != null)
            {
                var evidenceItem = context.Items.FirstOrDefault(x => x.InstanceId == _selectedInstanceId);
                if (evidenceItem != null && EvidenceRequested(InventorySide.Context, evidenceItem.Clone()))
                {
                    context.Items.Remove(evidenceItem);
                    context.Revision++;
                    _selectedInstanceId = null;
                    StatusMessage = "Evidence bagged.";
                    return;
                }
                StatusMessage = "Evidence bagging failed. Carry an evidence bag and select a supported weapon.";
            }

            if (input.UsePressed && _selectedInstanceId != null && _selectedSide == InventorySide.Player)
            {
                var selectedItem = player.Items.FirstOrDefault(x => x.InstanceId == _selectedInstanceId);
                if (selectedItem != null && ItemUseRequested != null && ItemUseRequested(selectedItem.Clone()))
                {
                    selectedItem.Quantity--;
                    if (selectedItem.Quantity <= 0) player.Items.Remove(selectedItem);
                    player.Revision++;
                    StatusMessage = "Item used: " + selectedItem.DefinitionId;
                    _selectedInstanceId = null;
                    return;
                }
                StatusMessage = "This item cannot be used here.";
            }

            if (_searchFocused && input.BackspacePressed && _search.Length > 0)
                _search = _search.Substring(0, _search.Length - 1);
            if (_searchFocused && !string.IsNullOrEmpty(input.TextInput))
                _search += new string(input.TextInput.Where(c => !char.IsControl(c)).ToArray());

            var layout = InventoryUiLayout.Create(16f / 9f, _visibleSlots, _columns, input.UiScale);
            if (input.LeftClickReleased && _selectedInstanceId != null)
            {
                var playerDropSlot = layout.Player.HitTest(input.MouseX, input.MouseY);
                var contextDropSlot = layout.Context.HitTest(input.MouseX, input.MouseY);
                if (_selectedSide == InventorySide.Player && contextDropSlot >= 0)
                {
                    HandleSlotClick(context, player, InventorySide.Context, contextDropSlot, transactions);
                    return;
                }
                if (_selectedSide == InventorySide.Context && playerDropSlot >= 0)
                {
                    HandleSlotClick(player, context, InventorySide.Player, playerDropSlot, transactions);
                    return;
                }
            }

            if (input.LeftClickPressed)
            {
                if (layout.Player.SearchBounds.Contains(input.MouseX, input.MouseY) ||
                    layout.Context.SearchBounds.Contains(input.MouseX, input.MouseY))
                {
                    _searchFocused = true;
                    return;
                }

                _searchFocused = false;
                var playerSlot = layout.Player.HitTest(input.MouseX, input.MouseY);
                var contextSlot = layout.Context.HitTest(input.MouseX, input.MouseY);

                if (playerSlot >= 0)
                    HandleSlotClick(player, context, InventorySide.Player, playerSlot, transactions);
                else if (contextSlot >= 0)
                    HandleSlotClick(context, player, InventorySide.Context, contextSlot, transactions);
                else
                    _selectedInstanceId = null;
            }
        }

        private void HandleSlotClick(InventoryContainer clicked, InventoryContainer other,
            InventorySide clickedSide, int slotIndex, InventoryTransactionService transactions)
        {
            if (clicked == null || other == null) return;
            var visible = clicked.Items
                .Where(IsVisible)
                .Take(_visibleSlots)
                .ToList();
            var stack = slotIndex < visible.Count ? visible[slotIndex] : null;

            if (_selectedInstanceId == null)
            {
                if (stack != null)
                {
                    _selectedInstanceId = stack.InstanceId;
                    _selectedSide = clickedSide;
                    StatusMessage = "Selected " + stack.DefinitionId + " x" + stack.Quantity;
                }
                return;
            }

            if (_selectedSide == clickedSide)
            {
                if (stack != null && stack.InstanceId == _selectedInstanceId && clickedSide == InventorySide.Player)
                {
                    if (ItemUseRequested != null && ItemUseRequested(stack.Clone()))
                    {
                        stack.Quantity--;
                        if (stack.Quantity <= 0) clicked.Items.Remove(stack);
                        clicked.Revision++;
                        _selectedInstanceId = null;
                        StatusMessage = "Item used: " + stack.DefinitionId;
                    }
                    else StatusMessage = "This item cannot be used here.";
                    return;
                }
                _selectedInstanceId = stack == null ? null : stack.InstanceId;
                StatusMessage = stack == null ? null : "Selected " + stack.DefinitionId + " x" + stack.Quantity;
                return;
            }

            var source = other;
            var destination = clicked;
            var selected = source.Items.FirstOrDefault(x => x.InstanceId == _selectedInstanceId);
            if (selected == null)
            {
                _selectedInstanceId = null;
                StatusMessage = "Selected item no longer exists.";
                return;
            }

            if (stack != null && stack.DefinitionId != selected.DefinitionId)
            {
                StatusMessage = "Choose an empty slot or a matching stack.";
                return;
            }

            if (transactions == null)
            {
                StatusMessage = "Inventory transaction service is unavailable.";
                return;
            }

            var moving = selected.Clone();
            var result = transactions.Transfer(source, destination, selected.InstanceId, selected.Quantity);
            StatusMessage = result.Message;
            if (!result.Succeeded) return;

            var destinationStack = destination.Items.LastOrDefault(x =>
                x.DefinitionId == moving.DefinitionId && MetadataEquals(x, moving));
            var externalResult = TransferCommitted == null ||
                TransferCommitted(new InventoryTransferEventArgs(_selectedSide, clickedSide, moving));

            if (!externalResult)
            {
                if (destinationStack != null)
                    transactions.Transfer(destination, source, destinationStack.InstanceId, moving.Quantity);
                StatusMessage = "The game rejected this item transfer; inventory was restored.";
                _selectedInstanceId = null;
                return;
            }

            _selectedInstanceId = null;
        }

        private static bool MetadataEquals(ItemStack left, ItemStack right)
        {
            var a = left.Metadata ?? new System.Collections.Generic.Dictionary<string, string>();
            var b = right.Metadata ?? new System.Collections.Generic.Dictionary<string, string>();
            return a.Count == b.Count && a.All(p => b.ContainsKey(p.Key) &&
                string.Equals(p.Value, b[p.Key], StringComparison.Ordinal));
        }

        private bool IsVisible(ItemStack stack)
        {
            if (string.IsNullOrWhiteSpace(_search)) return true;
            return SearchMatcher != null
                ? SearchMatcher(stack, _search)
                : (stack.DefinitionId ?? string.Empty).IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public bool IsItemVisible(ItemStack stack) { return IsVisible(stack); }

        public string GetSelectedInstanceId() { return _selectedInstanceId; }
        public InventorySide? GetSelectedSide() { return _selectedInstanceId == null ? (InventorySide?)null : _selectedSide; }
        public int VisibleSlots { get { return _visibleSlots; } }
        public int Columns { get { return _columns; } }
    }
}
