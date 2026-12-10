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
        public void Draw(IInventoryUiRenderer renderer, InventoryUiController controller,
            InventoryContainer player, InventoryContainer context, ItemCatalog catalog, InventoryUiInput input)
        {
            if (renderer == null || controller == null || !controller.IsOpen) return;
            if (player == null || context == null || catalog == null) return;

            var scale = input == null || input.UiScale <= 0 ? 1f : Math.Max(0.6f, Math.Min(1.1f, input.UiScale));
            var dark = input == null || input.DarkTheme;
            var backdrop = dark ? new UiColor(7, 10, 15, 225) : new UiColor(18, 26, 34, 155);
            var panel = dark ? new UiColor(17, 23, 32, 245) : new UiColor(239, 244, 249, 248);
            var header = dark ? new UiColor(28, 38, 51, 255) : new UiColor(218, 228, 237, 255);
            var slot = dark ? new UiColor(35, 45, 58, 230) : new UiColor(255, 255, 255, 235);
            var border = dark ? new UiColor(74, 91, 111, 255) : new UiColor(151, 166, 181, 255);
            var accent = dark ? new UiColor(62, 170, 145, 255) : new UiColor(26, 139, 116, 255);
            var text = dark ? new UiColor(235, 241, 247, 255) : new UiColor(28, 39, 50, 255);
            var muted = dark ? new UiColor(155, 170, 185, 255) : new UiColor(91, 107, 122, 255);

            var layout = InventoryUiLayout.Create(16f / 9f, controller.VisibleSlots, controller.Columns, scale);
            renderer.FillRectangle(new UiRect(0, 0, 1, 1), backdrop);
            DrawPanel(renderer, layout.Player, "PLAYER INVENTORY", player, controller, catalog,
                InventorySide.Player, scale, panel, header, slot, border, accent, text, muted);
            DrawPanel(renderer, layout.Context, controller.ContextTitle ?? "STORAGE", context, controller, catalog,
                InventorySide.Context, scale, panel, header, slot, border, accent, text, muted);

            renderer.DrawText("1-5: QUICK SLOTS  |  DOUBLE-CLICK: USE  |  RIGHT-CLICK: BAG EVIDENCE  |  DRAG: TRANSFER  |  ESC: CLOSE",
                layout.Player.Bounds.X, layout.Player.Bounds.Y - 0.055f * scale, 0.011f * scale, muted);
            if (!string.IsNullOrWhiteSpace(controller.StatusMessage))
                renderer.DrawText(controller.StatusMessage, layout.Player.Bounds.X,
                    layout.Player.Bounds.Y + layout.Player.Bounds.Height + 0.02f * scale, 0.014f * scale, muted);
            if (input != null && input.MouseInteractionEnabled)
            {
                renderer.FillRectangle(new UiRect(input.MouseX, input.MouseY, 0.0035f * scale, 0.018f * scale), text);
                renderer.FillRectangle(new UiRect(input.MouseX, input.MouseY, 0.014f * scale, 0.0035f * scale), text);
            }
        }

        private static void DrawPanel(IInventoryUiRenderer renderer, InventoryPanelLayout layout,
            string title, InventoryContainer container, InventoryUiController controller,
            ItemCatalog catalog, InventorySide side, float scale, UiColor panel, UiColor header,
            UiColor slot, UiColor border, UiColor accent, UiColor text, UiColor muted)
        {
            renderer.FillRectangle(layout.Bounds, panel);
            renderer.FillRectangle(new UiRect(layout.Bounds.X, layout.Bounds.Y,
                layout.Bounds.Width, 0.045f * scale), header);
            renderer.DrawText(title, layout.Bounds.X + 0.018f * scale,
                layout.Bounds.Y + 0.014f * scale, 0.018f * scale, text);
            renderer.DrawText(controller.SearchText.Length == 0 ? "SEARCH ITEMS" : controller.SearchText,
                layout.SearchBounds.X, layout.SearchBounds.Y, 0.012f * scale, muted);

            var visible = container.Items.Where(controller.IsItemVisible)
                .Take(controller.VisibleSlots).ToList();

            for (var i = 0; i < layout.Slots.Count; i++)
            {
                var itemSlot = layout.Slots[i];
                var selected = controller.GetSelectedSide() == side && i < visible.Count &&
                    controller.GetSelectedInstanceId() == visible[i].InstanceId;
                renderer.FillRectangle(itemSlot.Bounds, selected ? accent : slot);
                renderer.DrawRectangle(itemSlot.Bounds, border, 0.001f * scale);
                if (i >= visible.Count) continue;

                var stack = visible[i];
                ItemDefinition definition;
                string displayName;
                var label = stack.Metadata != null && stack.Metadata.TryGetValue("displayName", out displayName)
                    ? displayName
                    : (catalog.TryGet(stack.DefinitionId, out definition) ? definition.Label : stack.DefinitionId);
                renderer.DrawText(Shorten(label, 16), itemSlot.Bounds.X + 0.006f * scale,
                    itemSlot.Bounds.Y + 0.025f * scale, 0.0105f * scale, text);
                string ammo;
                string loadedAmmo;
                if (stack.Metadata != null && stack.Metadata.TryGetValue("ammo", out ammo))
                {
                    var ammoLabel = "AMMO " + ammo;
                    if (stack.Metadata.TryGetValue("loadedAmmo", out loadedAmmo))
                        ammoLabel += "  |  CLIP " + loadedAmmo;
                    renderer.DrawText(ammoLabel, itemSlot.Bounds.X + 0.006f * scale,
                        itemSlot.Bounds.Y + itemSlot.Bounds.Height - 0.027f * scale, 0.009f * scale, muted);
                }
                else
                {
                    renderer.DrawText("x" + stack.Quantity, itemSlot.Bounds.X + 0.006f * scale,
                        itemSlot.Bounds.Y + itemSlot.Bounds.Height - 0.027f * scale, 0.010f * scale, muted);
                }
            }

            var weight = container.GetCurrentWeight(catalog.Items);
            var ratio = container.MaxWeight <= 0 ? 0 : Math.Min(1, weight / container.MaxWeight);
            renderer.FillRectangle(layout.WeightBounds, slot);
            renderer.FillRectangle(new UiRect(layout.WeightBounds.X, layout.WeightBounds.Y,
                layout.WeightBounds.Width * (float)ratio, layout.WeightBounds.Height), accent);
            renderer.DrawText(weight.ToString("0.0") + " / " + container.MaxWeight.ToString("0.0") + " KG",
                layout.Bounds.X + 0.018f * scale,
                layout.Bounds.Y + layout.Bounds.Height - 0.045f * scale, 0.011f * scale, muted);
        }

        private static string Shorten(string value, int max)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= max) return value;
            return value.Substring(0, max - 1) + "…";
        }
    }
}
