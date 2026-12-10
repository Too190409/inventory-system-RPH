using System;
using System.Collections.Generic;
using AdvancedInventory.UI.Rendering;

namespace AdvancedInventory.UI.Layout
{
    public sealed class InventorySlotLayout
    {
        public int Index { get; private set; }
        public UiRect Bounds { get; private set; }
        public InventorySlotLayout(int index, UiRect bounds) { Index = index; Bounds = bounds; }
    }

    public sealed class InventoryPanelLayout
    {
        public UiRect Bounds { get; private set; }
        public UiRect SearchBounds { get; private set; }
        public UiRect WeightBounds { get; private set; }
        public IReadOnlyList<InventorySlotLayout> Slots { get; private set; }

        public InventoryPanelLayout(UiRect bounds, UiRect search, UiRect weight, IReadOnlyList<InventorySlotLayout> slots)
        {
            Bounds = bounds; SearchBounds = search; WeightBounds = weight; Slots = slots;
        }

        public int HitTest(float x, float y)
        {
            foreach (var slot in Slots)
                if (slot.Bounds.Contains(x, y)) return slot.Index;
            return -1;
        }
    }

    public sealed class InventoryUiLayout
    {
        public InventoryPanelLayout Player { get; private set; }
        public InventoryPanelLayout Context { get; private set; }

        public static InventoryUiLayout Create(float aspectRatio, int visibleSlots, int columns, float scale = 1f)
        {
            if (aspectRatio <= 0 || visibleSlots < 1 || columns < 1 || scale <= 0)
                throw new ArgumentOutOfRangeException("Invalid UI layout dimensions.");
            scale = Math.Max(0.6f, Math.Min(1.1f, scale));

            var rows = (int)Math.Ceiling((double)visibleSlots / columns);
            var panelY = (1f - 0.68f * scale) / 2f;
            var panelHeight = 0.68f * scale;
            var panelWidth = 0.425f * scale;
            var panelGap = 0.025f * scale;
            var leftX = (1f - (panelWidth * 2f + panelGap)) / 2f;
            var innerPad = 0.018f * scale;
            var headerHeight = 0.105f * scale;
            var footerHeight = 0.075f * scale;
            var gridTopGap = 0.012f * scale;
            var gridBottomGap = 0.012f * scale;
            var slotGapX = 0.009f * scale;
            var slotGapY = 0.012f * scale;

            var player = BuildPanel(leftX, panelY, panelWidth, panelHeight, visibleSlots, columns, rows,
                innerPad, headerHeight, footerHeight, gridTopGap, gridBottomGap, slotGapX, slotGapY, scale);
            var context = BuildPanel(leftX + panelWidth + panelGap, panelY, panelWidth, panelHeight, visibleSlots, columns, rows,
                innerPad, headerHeight, footerHeight, gridTopGap, gridBottomGap, slotGapX, slotGapY, scale);
            return new InventoryUiLayout { Player = player, Context = context };
        }

        private static InventoryPanelLayout BuildPanel(float x, float y, float width, float height,
            int visibleSlots, int columns, int rows, float pad, float header, float footer,
            float topGap, float bottomGap, float gapX, float gapY, float scale)
        {
            var contentWidth = width - pad * 2;
            var slotWidth = (contentWidth - gapX * (columns - 1)) / columns;
            var gridY = y + header + topGap;
            var gridHeight = height - header - footer - topGap - bottomGap;
            var slotHeight = (gridHeight - gapY * (rows - 1)) / rows;
            var slots = new List<InventorySlotLayout>();
            for (var i = 0; i < visibleSlots; i++)
            {
                var col = i % columns;
                var row = i / columns;
                slots.Add(new InventorySlotLayout(i, new UiRect(
                    x + pad + col * (slotWidth + gapX),
                    gridY + row * (slotHeight + gapY),
                    slotWidth, slotHeight)));
            }

            return new InventoryPanelLayout(
                new UiRect(x, y, width, height),
                new UiRect(x + pad, y + 0.055f * scale, contentWidth, 0.035f * scale),
                new UiRect(x + pad, y + height - footer + 0.015f * scale, contentWidth, 0.018f * scale),
                slots);
        }
    }
}
