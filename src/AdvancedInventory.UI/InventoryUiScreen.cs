using System;
using System.Linq;
using AdvancedInventory.Core.Catalog;
using AdvancedInventory.Core.Domain;
using AdvancedInventory.UI.Layout;
using AdvancedInventory.UI.Input;
using AdvancedInventory.UI.Rendering;

namespace AdvancedInventory.UI
{
    public sealed class InventoryUiScreen
    {
        private static readonly UiColor Backdrop = new UiColor(7, 10, 15, 225);
        private static readonly UiColor Panel = new UiColor(17, 23, 32, 245);
        private static readonly UiColor Header = new UiColor(28, 38, 51, 255);
        private static readonly UiColor Slot = new UiColor(35, 45, 58, 230);
        private static readonly UiColor Border = new UiColor(74, 91, 111, 255);
        private static readonly UiColor Accent = new UiColor(62, 170, 145, 255);
        private static readonly UiColor Text = new UiColor(235, 241, 247, 255);
        private static readonly UiColor Muted = new UiColor(155, 170, 185, 255);
        public void Draw(IInventoryUiRenderer renderer, InventoryUiController controller,
            InventoryContainer player, InventoryContainer context, ItemCatalog catalog, InventoryUiInput input)
        {
            if (renderer == null || controller == null || !controller.IsOpen) return;
            if (player == null || context == null || catalog == null) return;

            var layout = InventoryUiLayout.Create(16f / 9f, controller.VisibleSlots, controller.Columns);
            renderer.FillRectangle(new UiRect(0, 0, 1, 1), Backdrop);
            DrawPanel(renderer, layout.Player, "PLAYER INVENTORY", player, controller, catalog, InventorySide.Player);
            DrawPanel(renderer, layout.Context, controller.ContextTitle ?? "STORAGE", context, controller, catalog, InventorySide.Context);
            renderer.DrawText("F1-F5: ASSIGN / USE  |  U: USE  |  DRAG: TRANSFER  |  ESC: CLOSE",
                0.055f, 0.115f, 0.011f, Muted);
            if (!string.IsNullOrWhiteSpace(controller.StatusMessage))
                renderer.DrawText(controller.StatusMessage, 0.055f, 0.875f, 0.014f, Muted);
            if (input != null && input.MouseInteractionEnabled)
            {
                // Draw an in-game cursor so the UI does not depend on a Windows desktop cursor.
                renderer.FillRectangle(new UiRect(input.MouseX, input.MouseY, 0.0035f, 0.018f), Text);
                renderer.FillRectangle(new UiRect(input.MouseX, input.MouseY, 0.014f, 0.0035f), Text);
            }
        }

        private static void DrawPanel(IInventoryUiRenderer renderer, InventoryPanelLayout layout,
            string title, InventoryContainer container, InventoryUiController controller,
            ItemCatalog catalog, InventorySide side)
        {
            renderer.FillRectangle(layout.Bounds, Panel);
            renderer.FillRectangle(new UiRect(layout.Bounds.X, layout.Bounds.Y, layout.Bounds.Width, 0.045f), Header);
            renderer.DrawText(title, layout.Bounds.X + 0.018f, layout.Bounds.Y + 0.014f, 0.018f, Text);
            renderer.DrawText(controller.SearchText.Length == 0 ? "SEARCH ITEMS" : controller.SearchText,
                layout.SearchBounds.X, layout.SearchBounds.Y, 0.012f, Muted);

            var visible = container.Items.Where(x => string.IsNullOrWhiteSpace(controller.SearchText) ||
                (x.DefinitionId ?? string.Empty).IndexOf(controller.SearchText, StringComparison.OrdinalIgnoreCase) >= 0)
                .Take(controller.VisibleSlots).ToList();

            for (var i = 0; i < layout.Slots.Count; i++)
            {
                var slot = layout.Slots[i];
                var selected = controller.GetSelectedSide() == side && i < visible.Count &&
                    controller.GetSelectedInstanceId() == visible[i].InstanceId;
                renderer.FillRectangle(slot.Bounds, selected ? Accent : Slot);
                renderer.DrawRectangle(slot.Bounds, Border, 0.001f);
                if (i >= visible.Count) continue;

                var stack = visible[i];
                ItemDefinition definition;
                var label = catalog.TryGet(stack.DefinitionId, out definition) ? definition.Label : stack.DefinitionId;
                renderer.DrawText(Shorten(label, 16), slot.Bounds.X + 0.006f, slot.Bounds.Y + 0.025f, 0.0105f, Text);
                string ammo;
                string loadedAmmo;
                if (stack.Metadata != null && stack.Metadata.TryGetValue("ammo", out ammo))
                {
                    var ammoLabel = "AMMO " + ammo;
                    if (stack.Metadata.TryGetValue("loadedAmmo", out loadedAmmo))
                        ammoLabel += "  |  CLIP " + loadedAmmo;
                    renderer.DrawText(ammoLabel, slot.Bounds.X + 0.006f,
                        slot.Bounds.Y + slot.Bounds.Height - 0.027f, 0.009f, Muted);
                }
                else
                {
                    renderer.DrawText("x" + stack.Quantity, slot.Bounds.X + 0.006f,
                        slot.Bounds.Y + slot.Bounds.Height - 0.027f, 0.010f, Muted);
                }
            }

            var weight = container.GetCurrentWeight(catalog.Items);
            var ratio = container.MaxWeight <= 0 ? 0 : Math.Min(1, weight / container.MaxWeight);
            renderer.FillRectangle(layout.WeightBounds, Slot);
            renderer.FillRectangle(new UiRect(layout.WeightBounds.X, layout.WeightBounds.Y,
                layout.WeightBounds.Width * (float)ratio, layout.WeightBounds.Height), Accent);
            renderer.DrawText(weight.ToString("0.0") + " / " + container.MaxWeight.ToString("0.0") + " KG",
                layout.Bounds.X + 0.018f, layout.Bounds.Y + layout.Bounds.Height - 0.045f, 0.011f, Muted);
        }

        private static string Shorten(string value, int max)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= max) return value;
            return value.Substring(0, max - 1) + "…";
        }
    }
}
