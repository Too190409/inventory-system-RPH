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

        public static InventoryUiLayout Create(float aspectRatio, int visibleSlots, int columns)
        {
            if (aspectRatio <= 0 || visibleSlots < 1 || columns < 1)
                throw new ArgumentOutOfRangeException("Invalid UI layout dimensions.");

            var rows = (int)Math.Ceiling((double)visibleSlots / columns);
            const float panelY = 0.17f;
            const float panelHeight = 0.68f;
            const float panelWidth = 0.425f;
            const float panelGap = 0.025f;
            const float leftX = 0.055f;
            const float innerPad = 0.018f;
            const float headerHeight = 0.105f;
            const float footerHeight = 0.075f;
            const float gridTopGap = 0.012f;
            const float gridBottomGap = 0.012f;
            const float slotGapX = 0.009f;
            const float slotGapY = 0.012f;

            var player = BuildPanel(leftX, panelY, panelWidth, panelHeight, visibleSlots, columns, rows,
                innerPad, headerHeight, footerHeight, gridTopGap, gridBottomGap, slotGapX, slotGapY);
            var context = BuildPanel(leftX + panelWidth + panelGap, panelY, panelWidth, panelHeight, visibleSlots, columns, rows,
                innerPad, headerHeight, footerHeight, gridTopGap, gridBottomGap, slotGapX, slotGapY);
            return new InventoryUiLayout { Player = player, Context = context };
        }

        private static InventoryPanelLayout BuildPanel(float x, float y, float width, float height,
            int visibleSlots, int columns, int rows, float pad, float header, float footer,
            float topGap, float bottomGap, float gapX, float gapY)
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
                new UiRect(x + pad, y + 0.055f, contentWidth, 0.035f),
                new UiRect(x + pad, y + height - footer + 0.015f, contentWidth, 0.018f),
                slots);
        }
    }
}
