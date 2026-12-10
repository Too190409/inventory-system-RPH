using System;
using System.Linq;
using AdvancedInventory.Core.Domain;
using AdvancedInventory.Core.Services;
using AdvancedInventory.UI.Input;
using AdvancedInventory.UI.Layout;

namespace AdvancedInventory.UI
{
    public enum InventorySide { Player, Context }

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
        public string StatusMessage { get; private set; }

        public InventoryUiController(int visibleSlots = 20, int columns = 5)
        {
            if (visibleSlots < 1 || columns < 1) throw new ArgumentOutOfRangeException();
            _visibleSlots = visibleSlots;
            _columns = columns;
        }

        public void Open() { IsOpen = true; StatusMessage = null; }
        public void Close() { IsOpen = false; _selectedInstanceId = null; _search = string.Empty; }
        public void Toggle() { if (IsOpen) Close(); else Open(); }

        public void Update(InventoryUiInput input, InventoryContainer player, InventoryContainer context,
            InventoryTransactionService transactions)
        {
            if (input == null) return;
            if (input.TogglePressed) { Toggle(); return; }
            if (!IsOpen) return;
            if (input.ClosePressed) { Close(); return; }

            if (_searchFocused && input.BackspacePressed && _search.Length > 0)
                _search = _search.Substring(0, _search.Length - 1);
            if (_searchFocused && !string.IsNullOrEmpty(input.TextInput))
                _search += new string(input.TextInput.Where(c => !char.IsControl(c)).ToArray());

            if (input.LeftClickPressed)
            {
                var layout = InventoryUiLayout.Create(16f / 9f, _visibleSlots, _columns);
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
                _selectedInstanceId = stack == null ? null : stack.InstanceId;
                StatusMessage = stack == null ? null : "Selected " + stack.DefinitionId + " x" + stack.Quantity;
                return;
            }

            var source = _selectedSide == InventorySide.Player ? other : clicked;
            var destination = _selectedSide == InventorySide.Player ? clicked : other;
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

            var result = transactions.Transfer(source, destination, selected.InstanceId, selected.Quantity);
            StatusMessage = result.Message;
            if (result.Succeeded) _selectedInstanceId = null;
        }

        private bool IsVisible(ItemStack stack)
        {
            return string.IsNullOrWhiteSpace(_search) ||
                   (stack.DefinitionId ?? string.Empty).IndexOf(_search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public string GetSelectedInstanceId() { return _selectedInstanceId; }
        public InventorySide? GetSelectedSide() { return _selectedInstanceId == null ? (InventorySide?)null : _selectedSide; }
        public int VisibleSlots { get { return _visibleSlots; } }
        public int Columns { get { return _columns; } }
    }
}
